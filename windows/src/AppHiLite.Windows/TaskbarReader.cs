using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace AppHiLite.Windows;

internal readonly record struct Taskbar(IntPtr Handle, PixelRect Bounds);

/// <summary>
/// Reads app buttons straight from the taskbar's UI Automation tree, so our own overlays
/// and the thumbnail flyout never take part in the hit test.
/// </summary>
internal sealed class TaskbarReader
{
    private const double CacheSeconds = 0.75;
    private const double MissRetrySeconds = 0.25;

    private static readonly Condition AppButtons =
        new PropertyCondition(AutomationElement.ClassNameProperty, TaskbarIdentity.ButtonClass);
    private static readonly Condition AnyButton = new OrCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem));

    private readonly CacheRequest cache = new() { AutomationElementMode = AutomationElementMode.None };
    private readonly Dictionary<IntPtr, (List<TaskbarItem> Items, double ReadAt)> cached = [];

    public TaskbarReader()
    {
        cache.Add(AutomationElement.NameProperty);
        cache.Add(AutomationElement.AutomationIdProperty);
        cache.Add(AutomationElement.ClassNameProperty);
        cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);
    }

    public static List<Taskbar> Taskbars()
    {
        var bars = new List<Taskbar>();
        foreach (var className in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            var hwnd = IntPtr.Zero;
            while ((hwnd = NativeMethods.FindWindowExW(IntPtr.Zero, hwnd, className, null)) != IntPtr.Zero)
            {
                if (NativeMethods.IsWindowVisible(hwnd) && NativeMethods.GetWindowRect(hwnd, out var rect))
                    bars.Add(new Taskbar(hwnd, rect.ToPixelRect()));
            }
        }
        return bars;
    }

    /// <summary>False when another window, such as a full-screen game, covers the taskbar here.</summary>
    public static bool IsExposed(Taskbar bar, int x, int y)
    {
        var hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = x, Y = y });
        if (hit == IntPtr.Zero) return false;
        var root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
        return root == bar.Handle || hit == bar.Handle;
    }

    public static string CoveringClass(int x, int y)
    {
        var hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = x, Y = y });
        return hit == IntPtr.Zero ? "nothing" : NativeMethods.ClassName(NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT));
    }

    public (TaskbarItem? Item, IReadOnlyList<TaskbarItem> Siblings) ItemAt(Taskbar bar, int x, int y)
    {
        var now = Clock.Now;
        var fresh = cached.TryGetValue(bar.Handle, out var entry) && now - entry.ReadAt < CacheSeconds;
        if (fresh)
        {
            var hit = Find(entry.Items, x, y);
            if (hit != null || now - entry.ReadAt < MissRetrySeconds) return (hit, entry.Items);
        }
        var items = Scan(bar.Handle);
        if (cached.Count > 8) cached.Clear();
        cached[bar.Handle] = (items, now);
        return (Find(items, x, y), items);
    }

    private static TaskbarItem? Find(List<TaskbarItem> items, int x, int y) =>
        items.FirstOrDefault(item => item.Frame.Contains(x, y));

    public List<TaskbarItem> Scan(IntPtr taskbar)
    {
        var items = Query(taskbar, AppButtons, appOnly: true);
        if (items.Count > 0) return items;

        var bridge = IntPtr.Zero;
        while ((bridge = NativeMethods.FindWindowExW(taskbar, bridge, "Windows.UI.Composition.DesktopWindowContentBridge", null)) != IntPtr.Zero)
        {
            items.AddRange(Query(bridge, AppButtons, appOnly: true));
            if (items.Count > 0) return items;
        }
        // A future build may rename the class but keep the "Appid:" identifiers.
        return Query(taskbar, AnyButton, appOnly: true);
    }

    public List<TaskbarItem> ScanAll(IntPtr taskbar) => Query(taskbar, AnyButton, appOnly: false);

    private List<TaskbarItem> Query(IntPtr root, Condition condition, bool appOnly)
    {
        var items = new List<TaskbarItem>();
        try
        {
            var element = AutomationElement.FromHandle(root);
            AutomationElementCollection found;
            using (cache.Activate()) found = element.FindAll(TreeScope.Descendants, condition);
            foreach (AutomationElement child in found)
            {
                var info = child.Cached;
                var r = info.BoundingRectangle;
                if (info.IsOffscreen || r.IsEmpty || double.IsInfinity(r.Width) || r.Width < 8 || r.Height < 8) continue;
                if (appOnly && !TaskbarIdentity.IsAppButton(info.ClassName, info.AutomationId)) continue;
                var frame = new PixelRect((int)Math.Round(r.Left), (int)Math.Round(r.Top),
                    (int)Math.Round(r.Right), (int)Math.Round(r.Bottom));
                items.Add(TaskbarItem.Create(info.Name, info.AutomationId, info.ClassName, frame));
            }
        }
        catch (Exception e) when (e is ElementNotAvailableException or COMException or ArgumentException or InvalidOperationException)
        {
            // Explorer restarted or the taskbar changed mid-scan. The next poll retries.
            Log.Error("Taskbar scan", e);
        }
        return items;
    }
}
