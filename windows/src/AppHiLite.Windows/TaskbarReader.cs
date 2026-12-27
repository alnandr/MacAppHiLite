using System.Windows.Automation;

namespace AppHiLite.Windows;

internal sealed class TaskbarReader
{
    public TaskbarItem? ItemAt(int x, int y)
    {
        AutomationElement? element;
        try
        {
            element = AutomationElement.FromPoint(new System.Windows.Point(x, y));
        }
        catch (ElementNotAvailableException)
        {
            return null;
        }
        if (element == null) return null;

        var walker = TreeWalker.ControlViewWalker;
        for (var current = element; current != null; current = SafeParent(walker, current))
        {
            var item = ReadButton(current);
            if (item != null)
            {
                if (!item.Frame.Inflate(2).Contains(x, y)) return null;
                return item;
            }

            var className = SafeClass(current);
            if (className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") break;
        }
        return null;
    }

    public List<PixelRect> TaskbarRects()
    {
        var rects = new List<PixelRect>();
        AddTray("Shell_TrayWnd", rects);
        var secondary = IntPtr.Zero;
        while (true)
        {
            secondary = NativeMethods.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null);
            if (secondary == IntPtr.Zero) break;
            if (NativeMethods.GetWindowRect(secondary, out var rect))
                rects.Add(rect.ToPixelRect());
        }
        return rects;
    }

    public static bool AutoHideEnabled()
    {
        var data = new NativeMethods.APPBARDATA { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.APPBARDATA>() };
        var state = NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref data);
        return ((int)state & NativeMethods.ABS_AUTOHIDE) != 0;
    }

    private static void AddTray(string className, List<PixelRect> rects)
    {
        var hwnd = NativeMethods.FindWindow(className, null);
        if (hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(hwnd, out var rect))
            rects.Add(rect.ToPixelRect());
    }

    private static TaskbarItem? ReadButton(AutomationElement element)
    {
        string className, automationId, name;
        System.Windows.Rect bounds;
        try
        {
            className = element.Current.ClassName ?? "";
            automationId = element.Current.AutomationId ?? "";
            name = element.Current.Name ?? "";
            bounds = element.Current.BoundingRectangle;
        }
        catch (ElementNotAvailableException)
        {
            return null;
        }

        if (!TaskbarIdentity.IsAppButton(className, automationId, name)) return null;
        if (bounds.IsEmpty || bounds.Width < 8 || bounds.Height < 8) return null;

        TaskbarIdentity.TryParseAutomationId(automationId, out var aumid, out var hwnd);
        return new TaskbarItem
        {
            Name = name,
            AutomationId = automationId,
            ClassName = className,
            Frame = new PixelRect(
                (int)Math.Floor(bounds.Left),
                (int)Math.Floor(bounds.Top),
                (int)Math.Ceiling(bounds.Right),
                (int)Math.Ceiling(bounds.Bottom)),
            AppUserModelId = aumid,
            WindowHandle = hwnd
        };
    }

    private static AutomationElement? SafeParent(TreeWalker walker, AutomationElement element)
    {
        try { return walker.GetParent(element); }
        catch (ElementNotAvailableException) { return null; }
    }

    private static string SafeClass(AutomationElement element)
    {
        try { return element.Current.ClassName ?? ""; }
        catch (ElementNotAvailableException) { return ""; }
    }
}
