namespace AppHiLite;

public static class WindowFilter
{
    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "ForegroundStaging",
        "ApplicationManager_DesktopShellWindow",
        "Windows.UI.Core.CoreWindow",
        "DummyDWMListenerWindow",
        "EdgeUiInputTopWndClass",
        "NativeHWNDHost",
        "Windows.Internal.Shell.TabProxyWindow",
        "XamlExplorerHostIslandWindow",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland"
    };

    public static bool IsHighlightable(AppWindow window, uint selfProcessId)
    {
        if (window.ProcessId == selfProcessId) return false;
        if (!window.Visible || window.Minimized || window.Cloaked || !window.OnCurrentDesktop) return false;
        if (window.Bounds.Width <= 8 || window.Bounds.Height <= 8) return false;
        if (ExcludedClasses.Contains(window.ClassName)) return false;
        if (window.ToolWindow && !window.AppWindowStyle) return false;
        return true;
    }

    public static IReadOnlyList<AppWindow> Highlightable(IEnumerable<AppWindow> windows, uint selfProcessId)
    {
        var seen = new HashSet<PixelRect>();
        var result = new List<AppWindow>();
        foreach (var window in windows)
        {
            if (!IsHighlightable(window, selfProcessId)) continue;
            if (!seen.Add(window.Bounds)) continue;
            result.Add(window);
        }
        return result;
    }

    public static IReadOnlyList<PixelRect> Deduplicate(IEnumerable<PixelRect> bounds)
    {
        var seen = new HashSet<PixelRect>();
        var result = new List<PixelRect>();
        foreach (var rect in bounds)
        {
            if (rect.Width <= 8 || rect.Height <= 8) continue;
            if (seen.Add(rect)) result.Add(rect);
        }
        return result;
    }
}
