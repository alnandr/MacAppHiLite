using System.Runtime.InteropServices;

namespace AppHiLite.Windows;

internal static class MonitorCatalog
{
    public static IReadOnlyList<MonitorInfo> Capture()
    {
        var monitors = new List<MonitorInfo>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            var info = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfoW(monitor, ref info)) return true;
            var dpi = NativeMethods.GetDpiForMonitor(monitor, 0, out var x, out _) == 0 && x != 0 ? x : DpiMath.DefaultDpi;
            monitors.Add(new MonitorInfo(info.rcMonitor.ToPixelRect(), info.rcWork.ToPixelRect(), dpi));
            return true;
        }, IntPtr.Zero);
        return monitors;
    }

    /// <summary>Settings → Accessibility → Visual effects → Animation effects.</summary>
    public static bool AnimationsEnabled()
    {
        var enabled = 1;
        return !NativeMethods.SystemParametersInfoW(NativeMethods.SPI_GETCLIENTAREAANIMATION, 0, ref enabled, 0) || enabled != 0;
    }
}
