using System.Runtime.InteropServices;

namespace AppHiLite.Windows;

internal sealed class MonitorCatalog
{
    public List<PixelRect> Bounds { get; } = [];
    public List<uint> Dpis { get; } = [];

    public static MonitorCatalog Capture()
    {
        var catalog = new MonitorCatalog();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            var info = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return true;
            catalog.Bounds.Add(info.rcMonitor.ToPixelRect());
            uint dpi = DpiMath.DefaultDpi;
            if (NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MDT_EFFECTIVE_DPI, out var dpiX, out _) == 0 && dpiX != 0)
                dpi = dpiX;
            catalog.Dpis.Add(dpi);
            return true;
        }, IntPtr.Zero);
        return catalog;
    }

    public uint DpiFor(PixelRect window) => DpiMath.DpiForWindow(window, Bounds, Dpis);
}
