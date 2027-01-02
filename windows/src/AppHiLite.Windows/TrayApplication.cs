using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace AppHiLite.Windows;

internal sealed class TrayApplication : ApplicationContext
{
    private readonly NotifyIcon tray;
    private readonly Icon icon;
    private readonly ContextMenuStrip menu = new();
    private readonly HoverMonitor monitor;
    private readonly MessageWindow host;
    private readonly ToolStripMenuItem toggle, steady;
    private readonly Dictionary<HighlightColor, ToolStripMenuItem> colors = [];
    private Settings settings;

    public TrayApplication(bool interactive = true)
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        var firstRun = !SettingsStore.Exists;
        settings = interactive ? SettingsStore.Load() : new Settings();
        monitor = new HoverMonitor();

        toggle = new ToolStripMenuItem("Highlight on Hover", null, (_, _) => Change(settings with { Enabled = !settings.Enabled }));
        steady = new ToolStripMenuItem("Steady Glow (OLED)", null, (_, _) => Change(settings with { SteadyGlow = !settings.SteadyGlow }));
        var colorMenu = new ToolStripMenuItem("Highlight Color");
        foreach (var color in Enum.GetValues<HighlightColor>())
        {
            colors[color] = new ToolStripMenuItem(color.ToString(), null, (_, _) => Change(settings with { Color = color }));
            colorMenu.DropDownItems.Add(colors[color]);
        }

        menu.Items.Add(new ToolStripMenuItem("AppHiLite Beta 0.9") { Enabled = false });
        menu.Items.Add(toggle);
        menu.Items.Add(colorMenu);
        menu.Items.Add(steady);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Show Diagnostic Report", null, (_, _) => ShowReport()));
        menu.Items.Add(new ToolStripMenuItem("Quit AppHiLite", null, (_, _) => ExitThread()));
        menu.Opening += (_, _) => Refresh();

        icon = LoadIcon();
        tray = new NotifyIcon { Icon = icon, Text = "AppHiLite", ContextMenuStrip = menu, Visible = true };
        tray.MouseUp += (_, e) =>
        {
            // NotifyIcon only opens its menu on right click.
            if (e.Button == MouseButtons.Left)
                typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(tray, null);
        };

        host = new MessageWindow(monitor.Invalidate);
        Refresh();
        monitor.Apply(settings);

        if (interactive && firstRun)
        {
            SettingsStore.Save(settings);
            tray.ShowBalloonTip(5000, "AppHiLite is running",
                "Rest the pointer on a taskbar icon to outline that app's windows. Find AppHiLite in the system tray.",
                ToolTipIcon.None);
        }
    }

    private void Change(Settings next)
    {
        settings = next;
        SettingsStore.Save(settings);
        monitor.Apply(settings);
        Refresh();
    }

    private void Refresh()
    {
        toggle.Checked = settings.Enabled;
        foreach (var (color, item) in colors) item.Checked = color == settings.Color;
        var systemOff = !MonitorCatalog.AnimationsEnabled();
        steady.Checked = settings.ReduceMotion(!systemOff);
        steady.Enabled = !systemOff;
        steady.Text = systemOff ? "Steady Glow (Windows animations are off)" : "Steady Glow (OLED)";
        tray.Text = settings.Enabled ? "AppHiLite" : "AppHiLite paused";
    }

    private async void ShowReport()
    {
        try
        {
            var report = await monitor.Diagnose();
            Directory.CreateDirectory(SettingsStore.Folder);
            var path = Path.Combine(SettingsStore.Folder, "diagnostics.txt");
            File.WriteAllText(path, report);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e)
        {
            Log.Error("Diagnostics", e);
            MessageBox.Show($"Could not create the report. Details are in {Log.FilePath}", "AppHiLite");
        }
    }

    protected override void ExitThreadCore()
    {
        tray.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            monitor.Dispose();
            host.DestroyHandle();
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }

    internal static Icon LoadIcon()
    {
        using var stream = typeof(TrayApplication).Assembly.GetManifestResourceStream("AppHiLite.ico")!;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    /// <summary>Hidden top-level window that receives display and power broadcasts.</summary>
    private sealed class MessageWindow : NativeWindow
    {
        private readonly Action changed;

        public MessageWindow(Action changed)
        {
            this.changed = changed;
            CreateHandle(new CreateParams { ExStyle = NativeMethods.WS_EX_TOOLWINDOW, Caption = "AppHiLite" });
        }

        protected override void WndProc(ref Message m)
        {
            const int resumeAutomatic = 0x12;
            if (m.Msg == NativeMethods.WM_DISPLAYCHANGE ||
                (m.Msg == NativeMethods.WM_POWERBROADCAST && m.WParam.ToInt32() == resumeAutomatic))
                changed();
            base.WndProc(ref m);
        }
    }
}
