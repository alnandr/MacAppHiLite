using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace AppHiLite.Windows;

/// <summary>On-demand report of what AppHiLite sees. Window titles are left out.</summary>
internal static class Diagnostics
{
    public static string Report(HoverLookup lookup)
    {
        var text = new StringBuilder();
        var monitors = MonitorCatalog.Capture();
        text.AppendLine($"AppHiLite for Windows {Application.ProductVersion}");
        text.AppendLine($"OS {Environment.OSVersion.Version} {RuntimeInformation.OSArchitecture}, .NET {Environment.Version}");
        text.AppendLine($"Per-monitor DPI v2: {NativeMethods.AreDpiAwarenessContextsEqual(NativeMethods.GetThreadDpiAwarenessContext(), NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)}");
        text.AppendLine($"Animation effects: {MonitorCatalog.AnimationsEnabled()}");
        text.AppendLine($"Shell app resolver: {lookup.Windows.ResolverAvailable} (0x{lookup.Windows.ResolverResult:X8})");
        text.AppendLine($"Virtual desktop manager: {lookup.Windows.DesktopsAvailable}");

        text.AppendLine().AppendLine("Displays");
        foreach (var m in monitors)
            text.AppendLine($"  {m.Bounds} work {m.WorkArea} {m.Dpi} dpi ({DpiMath.ScaleFromDpi(m.Dpi) * 100:0}%)");

        var start = Clock.Now;
        var snapshot = lookup.Windows.Snapshot();
        text.AppendLine().AppendLine($"Windows ({snapshot.Count}, read in {(Clock.Now - start) * 1000:0} ms)");
        foreach (var w in snapshot)
        {
            var state = w.Minimized ? "minimized" : w.Cloaked ? "cloaked" : !w.OnCurrentDesktop ? "other desktop" :
                w.Transparent ? "transparent" : w.Maximized ? "maximized" : "visible";
            text.AppendLine($"  0x{w.Handle:X} {w.ClassName} {state} {w.Bounds} exe={Path.GetFileName(w.ExecutablePath ?? "?")} " +
                            $"id={w.AppUserModelId ?? "-"}{(w.AppIdAuthoritative ? "" : " (fallback)")}" +
                            (w.RootOwner != 0 ? $" owner=0x{w.RootOwner:X}" : ""));
        }

        foreach (var bar in TaskbarReader.Taskbars())
        {
            start = Clock.Now;
            var items = lookup.Taskbar.Scan(bar.Handle);
            text.AppendLine().AppendLine($"Taskbar {NativeMethods.ClassName(bar.Handle)} {bar.Bounds}: {items.Count} app buttons ({(Clock.Now - start) * 1000:0} ms)");
            foreach (var item in items)
            {
                var (match, visible) = lookup.Resolve(item, items, snapshot, monitors);
                // Labelled buttons carry the window title, so only grouped buttons show their label.
                var label = item.WindowHandle != 0 ? "(window button)" : item.Name;
                text.AppendLine($"  {item.Frame} {item.AutomationId} \"{label}\" -> {match.Kind}: " +
                                $"{match.Windows.Count} matched, {visible.Count} outlined " +
                                string.Join(" ", match.Windows.Select(w => $"0x{w.Handle:X}")));
                if (visible.Count == 0 && item.AppUserModelId != null)
                    text.AppendLine($"      shortcut target: {lookup.Windows.ExecutableFor(item.AppUserModelId) ?? "-"}");
            }
            if (items.Count == 0)
            {
                foreach (var other in lookup.Taskbar.ScanAll(bar.Handle))
                    text.AppendLine($"  unrecognized {other.Frame} class={other.ClassName} id={other.AutomationId}");
            }
        }
        var history = HoverHistory.Snapshot();
        if (history.Length > 0)
        {
            text.AppendLine().AppendLine("Recent hovers");
            foreach (var entry in history) text.AppendLine("  " + entry);
        }

        text.AppendLine().AppendLine("All visible top-level windows");
        foreach (var line in lookup.Windows.Inspect()) text.AppendLine(line);
        return text.ToString();
    }
}
