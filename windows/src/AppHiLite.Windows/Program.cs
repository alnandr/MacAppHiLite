namespace AppHiLite.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Length > 0) return SelfTest.RunCommand(args);

        using var mutex = new Mutex(true, @"Local\AppHiLite.Windows", out var created);
        if (!created)
        {
            MessageBox.Show("AppHiLite is already running. Look for its icon in the system tray.", "AppHiLite");
            return 0;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Error("UI", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) Log.Error("Fatal", error);
        };

        using var app = new TrayApplication();
        Application.Run(app);
        return 0;
    }
}
