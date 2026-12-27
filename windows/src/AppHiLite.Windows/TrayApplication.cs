using System.Drawing;
using System.Reflection;

namespace AppHiLite.Windows;

internal sealed class TrayApplication : ApplicationContext
{
    private readonly NotifyIcon tray;
    private readonly HoverMonitor monitor = new();
    private readonly SettingsStore settings = new();
    private readonly ToolStripMenuItem toggle;
    private readonly ToolStripMenuItem red;
    private readonly ToolStripMenuItem blue;
    private readonly HiddenHost host;

    public TrayApplication()
    {
        monitor.Enabled = settings.Enabled;
        monitor.Color = settings.Color;

        toggle = new ToolStripMenuItem("Highlight on Hover", null, (_, _) => Toggle())
        {
            Checked = settings.Enabled,
            CheckOnClick = false
        };
        red = new ToolStripMenuItem("Red", null, (_, _) => SelectColor(HighlightColor.Red));
        blue = new ToolStripMenuItem("Blue", null, (_, _) => SelectColor(HighlightColor.Blue));
        var colors = new ToolStripMenuItem("Highlight Color");
        colors.DropDownItems.Add(red);
        colors.DropDownItems.Add(blue);

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("AppHiLite Beta 0.9") { Enabled = false });
        menu.Items.Add(toggle);
        menu.Items.Add(colors);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Quit AppHiLite", null, (_, _) => Quit()));

        tray = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "AppHiLite",
            Visible = true,
            ContextMenuStrip = menu
        };

        host = new HiddenHost(this);
        _ = host.Handle;
        UpdateChecks();
        if (settings.Enabled) monitor.Start();
    }

    internal void HandleSystemChange()
    {
        monitor.Stop();
        if (settings.Enabled) monitor.Start();
    }

    private void Toggle()
    {
        settings.Enabled = !settings.Enabled;
        settings.Save();
        monitor.Enabled = settings.Enabled;
        if (settings.Enabled) monitor.Start();
        else monitor.Stop();
        UpdateChecks();
    }

    private void SelectColor(HighlightColor color)
    {
        settings.Color = color;
        settings.Save();
        monitor.Color = color;
        UpdateChecks();
    }

    private void UpdateChecks()
    {
        toggle.Checked = settings.Enabled;
        red.Checked = settings.Color == HighlightColor.Red;
        blue.Checked = settings.Color == HighlightColor.Blue;
        tray.Text = settings.Enabled ? "AppHiLite" : "AppHiLite paused";
    }

    private void Quit()
    {
        tray.Visible = false;
        monitor.Dispose();
        tray.Dispose();
        host.Close();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            monitor.Dispose();
            tray.Dispose();
            host.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Icon LoadIcon()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("AppHiLite.Windows.app_icon.png")
                           ?? assembly.GetManifestResourceStream("AppHiLite.Windows.app-icon.png");
        if (stream == null) return SystemIcons.Application;
        using var bitmap = new Bitmap(stream);
        var handle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }

    private sealed class HiddenHost : Form
    {
        private readonly TrayApplication app;

        public HiddenHost(TrayApplication app)
        {
            this.app = app;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(0, 0);
            Opacity = 0;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg is NativeMethods.WM_SETTINGCHANGE or NativeMethods.WM_DISPLAYCHANGE or NativeMethods.WM_DPICHANGED)
                app.HandleSystemChange();
            base.WndProc(ref m);
        }
    }
}
