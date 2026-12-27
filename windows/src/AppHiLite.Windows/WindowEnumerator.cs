using System.Runtime.InteropServices;
using System.Text;

namespace AppHiLite.Windows;

internal sealed class WindowEnumerator
{
    private readonly uint selfPid = (uint)Environment.ProcessId;
    private IVirtualDesktopManager? desktops;

    public WindowEnumerator()
    {
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A"));
            if (type != null) desktops = (IVirtualDesktopManager?)Activator.CreateInstance(type);
        }
        catch (COMException)
        {
            desktops = null;
        }
    }

    public List<AppWindow> Snapshot(MonitorCatalog monitors)
    {
        var windows = new List<AppWindow>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            var window = Read(hwnd, monitors);
            if (window != null) windows.Add(window);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    private AppWindow? Read(IntPtr hwnd, MonitorCatalog monitors)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return null;

        if (!NativeMethods.GetWindowRect(hwnd, out var windowRect)) return null;
        var frame = windowRect;
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out NativeMethods.RECT dwm, Marshal.SizeOf<NativeMethods.RECT>()) == 0)
        {
            frame = dwm;
        }

        var cloaked = false;
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out int cloak, sizeof(int)) == 0)
            cloaked = cloak != 0;

        var onDesktop = true;
        if (desktops != null && desktops.IsWindowOnCurrentVirtualDesktop(hwnd, out var current) == 0)
            onDesktop = current != 0;

        var ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        var className = NativeMethods.ClassName(hwnd);
        var identityHwnd = hwnd;
        if (className.Equals("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase))
        {
            var core = FindCoreWindow(hwnd);
            if (core != IntPtr.Zero)
            {
                identityHwnd = core;
                NativeMethods.GetWindowThreadProcessId(core, out pid);
            }
        }

        var bounds = frame.ToPixelRect();
        return new AppWindow
        {
            Handle = hwnd.ToInt64(),
            ProcessId = pid,
            WindowRect = windowRect.ToPixelRect(),
            FrameBounds = bounds,
            Visible = NativeMethods.IsWindowVisible(hwnd),
            Minimized = NativeMethods.IsIconic(hwnd),
            Cloaked = cloaked,
            OnCurrentDesktop = onDesktop,
            ToolWindow = (ex & NativeMethods.WS_EX_TOOLWINDOW) != 0,
            AppWindowStyle = (ex & NativeMethods.WS_EX_APPWINDOW) != 0,
            HasOwner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER) != IntPtr.Zero,
            ClassName = className,
            Title = NativeMethods.WindowTitle(hwnd),
            AppUserModelId = ReadAumid(identityHwnd, pid),
            ExecutablePath = ReadExecutable(pid),
            Dpi = monitors.DpiFor(bounds.IsEmpty ? windowRect.ToPixelRect() : bounds)
        };
    }

    private static IntPtr FindCoreWindow(IntPtr frame)
    {
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumChildWindows(frame, (child, _) =>
        {
            if (NativeMethods.ClassName(child).Equals("Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase))
            {
                found = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static string? ReadAumid(IntPtr hwnd, uint pid)
    {
        var fromWindow = ReadWindowAumid(hwnd);
        if (!string.IsNullOrEmpty(fromWindow)) return fromWindow;
        return ReadProcessAumid(pid);
    }

    private static string? ReadWindowAumid(IntPtr hwnd)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (NativeMethods.SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) != 0 || store == null)
            return null;
        try
        {
            var key = NativeMethods.PKEY_AppUserModel_ID;
            if (store.GetValue(ref key, out var value) != 0) return null;
            try
            {
                const ushort vtLpwstr = 31;
                const ushort vtBstr = 8;
                if ((value.vt == vtLpwstr || value.vt == vtBstr) && value.pointerValue != IntPtr.Zero)
                    return Marshal.PtrToStringUni(value.pointerValue);
                return null;
            }
            finally
            {
                NativeMethods.PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    private static string? ReadProcessAumid(uint pid)
    {
        var process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return null;
        try
        {
            uint length = 0;
            NativeMethods.GetApplicationUserModelId(process, ref length, null);
            if (length == 0) return null;
            var buffer = new StringBuilder((int)length);
            return NativeMethods.GetApplicationUserModelId(process, ref length, buffer) == 0
                ? buffer.ToString()
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }

    private static string? ReadExecutable(uint pid)
    {
        var process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero) return null;
        try
        {
            var size = 1024;
            var buffer = new StringBuilder(size);
            return NativeMethods.QueryFullProcessImageName(process, 0, buffer, ref size) ? buffer.ToString() : null;
        }
        finally
        {
            NativeMethods.CloseHandle(process);
        }
    }
}
