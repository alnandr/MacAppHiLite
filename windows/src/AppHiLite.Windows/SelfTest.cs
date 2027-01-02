using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AppHiLite.Windows;

/// <summary>
/// Command-line checks.
///   --diagnose [file]   Write the diagnostic report.
///   --self-test [file]  Exercise interop, window enumeration, rendering and the hover loop.
///   --require-taskbar   With --self-test, fail unless a live taskbar hover works.
/// </summary>
internal static class SelfTest
{
    private const string TestAppId = "AppHiLite.SelfTest";

    public static int RunCommand(string[] args)
    {
        var file = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null;
        var output = new StringBuilder();
        var code = 0;
        try
        {
            switch (args[0])
            {
                case "--diagnose":
                    using (var worker = new Worker<HoverLookup>(() => new HoverLookup()))
                        output.Append(worker.Run(Diagnostics.Report).GetAwaiter().GetResult());
                    break;
                case "--self-test":
                    code = Run(output, args.Contains("--require-taskbar")) ? 0 : 1;
                    break;
                default:
                    output.AppendLine("Usage: AppHiLite.exe [--diagnose [file] | --self-test [file]]");
                    code = 2;
                    break;
            }
        }
        catch (Exception e)
        {
            output.AppendLine("FAIL " + e);
            code = 1;
        }

        file ??= Path.Combine(SettingsStore.Folder, "diagnostics.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllText(file, output.ToString());
        return code;
    }

    private static bool Run(StringBuilder output, bool requireTaskbar)
    {
        var ok = true;
        void Check(string name, bool pass, string detail = "")
        {
            ok &= pass;
            output.AppendLine($"{(pass ? "PASS" : "FAIL")} {name} {detail}".TrimEnd());
        }

        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        Check("PROPVARIANT size", Marshal.SizeOf<NativeMethods.PROPVARIANT>() == 24);
        Check("WNDCLASSEX size", Marshal.SizeOf<NativeMethods.WNDCLASSEX>() == 80);
        Check("Per-monitor DPI v2", NativeMethods.AreDpiAwarenessContextsEqual(
            NativeMethods.GetThreadDpiAwarenessContext(), NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2));
        using (var icon = TrayApplication.LoadIcon()) Check("Tray icon", icon.Width > 0);

        var monitors = MonitorCatalog.Capture();
        Check("Displays found", monitors.Count > 0, string.Join(" ", monitors.Select(m => $"{m.Bounds}@{m.Dpi}")));
        if (monitors.Count == 0) return false;
        var work = monitors[0].WorkArea;

        using var first = MakeForm("AppHiLite test 1", work.Left + 60, work.Top + 60);
        using var second = MakeForm("AppHiLite test 2", work.Left + 160, work.Top + 120);
        using var minimized = MakeForm("AppHiLite test 3", work.Left + 200, work.Top + 160);
        using var plain = MakeForm("AppHiLite test 4", work.Left + 100, work.Top + 200);
        foreach (var form in new[] { first, second, minimized, plain })
        {
            if (form != plain) AppResolver.SetWindowAppId(form.Handle, TestAppId);
            form.Show();
        }
        minimized.WindowState = FormWindowState.Minimized;
        Pump(0.5);
        long h1 = first.Handle.ToInt64(), h2 = second.Handle.ToInt64(), h3 = minimized.Handle.ToInt64(), h4 = plain.Handle.ToInt64();

        Check("Explicit app ID round trip", AppResolver.WindowAppId(first.Handle) == TestAppId);

        using var worker = new Worker<HoverLookup>(() => new HoverLookup(selfPid: 0));
        T Await<T>(Func<HoverLookup, T> job)
        {
            var task = worker.Run(job);
            var limit = Clock.Now + 20;
            while (!task.IsCompleted && Clock.Now < limit) Pump(0.02);
            if (!task.IsCompleted) throw new TimeoutException("Lookup worker did not answer.");
            return task.GetAwaiter().GetResult();
        }

        var item = TaskbarItem.Create("Self test - 3 running windows", "Appid: " + TestAppId, TaskbarIdentity.ButtonClass, default);
        var (match, visible) = Await(l => l.Resolve(item, [item], l.Windows.Snapshot(), monitors));
        Check("Match by app ID", match.Kind == MatchKind.AppId && match.Windows.Select(w => w.Handle).ToHashSet().SetEquals([h1, h2, h3]),
            $"{match.Kind} {match.Windows.Count}");
        Check("Minimized window excluded", visible.Select(w => w.Handle).ToHashSet().SetEquals([h1, h2]));
        var w1 = visible.FirstOrDefault(w => w.Handle == h1);
        if (w1 != null)
            Check("DWM frame inside window rect", w1.WindowRect.Contains(w1.FrameBounds), $"{w1.FrameBounds} in {w1.WindowRect}");

        var (available, hr, snapshot) = Await(l => (l.Windows.ResolverAvailable, l.Windows.ResolverResult, l.Windows.Snapshot()));
        var w4 = snapshot.FirstOrDefault(w => w.Handle == h4);
        Check("Shell app resolver", available && w4 is { AppIdAuthoritative: true }, $"0x{hr:X8} {w4?.AppUserModelId}");

        // Overlay behavior.
        using (var overlay = new OverlayWindow())
        {
            var target = w1?.Bounds ?? PixelRect.FromSize(100, 100, 300, 200);
            var layout = OutlineLayout.Create(target, OutlineStyle.Window, monitors[0].Dpi, monitors[0].Bounds);
            overlay.Show(layout, HighlightColor.Red, 0.3f, false);
            overlay.Show(layout, HighlightColor.Red, 0.5f, false);
            Pump(0.1);
            NativeMethods.GetWindowRect(overlay.Handle, out var placed);
            Check("Overlay placed", NativeMethods.IsWindowVisible(overlay.Handle) && placed.ToPixelRect() == layout.Surface, placed.ToPixelRect().ToString());
            Check("Overlay keeps focus", NativeMethods.GetForegroundWindow() != overlay.Handle);
            var hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = target.Left + 3, Y = target.MidY });
            Check("Overlay is click-through", hit != overlay.Handle);

            var big = OutlineLayout.Create(PixelRect.FromSize(100, 100, 3200, 1200), OutlineStyle.Window, 96);
            overlay.Show(big, HighlightColor.Blue, 0, false);
            var start = Clock.Now;
            for (var i = 0; i < 20; i++) overlay.Show(big, HighlightColor.Blue, i / 20f, false);
            output.AppendLine($"INFO ultrawide overlay frame: {(Clock.Now - start) * 50:0.0} ms");
            overlay.Hide();
            Check("Overlay hides", !NativeMethods.IsWindowVisible(overlay.Handle));
        }

        // Live taskbar round trip.
        List<TaskbarItem> items = [];
        TaskbarItem? button = null;
        var deadline = Clock.Now + (requireTaskbar ? 15 : 3);
        while (button == null && Clock.Now < deadline)
        {
            foreach (var candidate in TaskbarReader.Taskbars())
            {
                items = Await(l => l.Taskbar.Scan(candidate.Handle));
                button = items.FirstOrDefault(i => string.Equals(i.AppUserModelId, TestAppId, StringComparison.OrdinalIgnoreCase) ||
                                                   i.WindowHandle == h1 || i.WindowHandle == h2);
                if (button != null) break;
            }
            if (button == null) Pump(0.5);
        }

        if (button == null)
        {
            if (requireTaskbar) Check("Taskbar button found", false);
            else output.AppendLine("SKIP live taskbar hover: no Windows 11 taskbar button found");
        }
        else
        {
            Check("Taskbar button found", true, $"{button.AutomationId} {button.Frame}");
            var plainItem = items.FirstOrDefault(i => i.WindowHandle == h4 ||
                (i.AppUserModelId != null && string.Equals(i.AppUserModelId, w4?.AppUserModelId, StringComparison.OrdinalIgnoreCase)));
            Check("Resolved app ID matches taskbar", plainItem != null, plainItem?.AutomationId ?? "");

            NativeMethods.GetCursorPos(out var saved);
            using var monitor = new HoverMonitor(selfPid: 0);
            NativeMethods.SetCursorPos(work.MidX, work.MidY);
            monitor.Apply(new Settings());
            Pump(0.3);
            var entered = Clock.Now;
            NativeMethods.SetCursorPos(button.Frame.MidX, button.Frame.MidY);
            Pump(0.25);
            if (Clock.Now - entered < HoverTiming.DelaySeconds) Check("No outline before the delay", monitor.Current == null);
            var limit = Clock.Now + 5;
            while (monitor.Current == null && Clock.Now < limit) Pump(0.05);
            Check("Hover outlines both windows", monitor.Current?.Windows.Count == 2, $"{monitor.Current?.Windows.Count ?? 0}");
            Pump(0.6);
            Check("Overlays above taskbar", monitor.Overlays.All(o => !o.IsCovered()));
            NativeMethods.SetCursorPos(work.MidX, work.MidY);
            Pump(0.2);
            Check("Leaving clears outlines", monitor.Current == null && monitor.Overlays.All(o => !o.Visible));
            NativeMethods.SetCursorPos(saved.X, saved.Y);
        }

        using (var app = new TrayApplication(interactive: false))
        {
            Pump(0.3);
            app.ExitThread();
            Check("Tray app starts and exits", true);
        }

        output.AppendLine().Append(Await(Diagnostics.Report));
        return ok;
    }

    private static Form MakeForm(string title, int x, int y) => new()
    {
        Text = title,
        StartPosition = FormStartPosition.Manual,
        AutoScaleMode = AutoScaleMode.None,
        Bounds = new Rectangle(x, y, 420, 280)
    };

    private static void Pump(double seconds)
    {
        var end = Clock.Now + seconds;
        do
        {
            Application.DoEvents();
            Thread.Sleep(10);
        } while (Clock.Now < end);
    }
}
