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
        "Shell_OOBEProxy",
        "Windows.UI.Core.CoreWindow",
        "Windows.UI.Composition.DesktopWindowContentBridge",
        "DummyDWMListenerWindow",
        "EdgeUiInputTopWndClass",
        "NativeHWNDHost",
        "Windows.Internal.Shell.TabProxyWindow",
        "XamlExplorerHostIslandWindow",
        "Xaml_WindowedPopupClass",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "TaskListThumbnailWnd",
        "MultitaskingViewFrame",
        "Shell_InputSwitchTopLevelWindow",
        "tooltips_class32",
        "SysShadow",
        "#32768",
        "IME",
        "MSCTFIME UI",
        "GDI+ Hook Window Class"
    };

    public static bool IsExcludedClass(string className) => ExcludedClasses.Contains(className);

    /// <summary>
    /// A window that belongs to an app's taskbar group, including minimized windows and
    /// windows on other desktops. Matching considers these so a button whose windows are
    /// all minimized is not guessed onto another app.
    /// </summary>
    public static bool IsAppWindow(AppWindow window, uint selfProcessId)
    {
        if (window.ProcessId == selfProcessId || !window.Visible) return false;
        if (ExcludedClasses.Contains(window.ClassName)) return false;
        if (window.AppWindowStyle) return true;
        if (window.ToolWindow || window.Passive) return false;
        // Owned windows count only as real dialogs, which keeps menus and popups out.
        return !window.HasOwner || window.HasCaption;
    }

    public static bool IsHighlightable(AppWindow window, uint selfProcessId) =>
        IsAppWindow(window, selfProcessId) &&
        !window.Minimized && !window.Cloaked && window.OnCurrentDesktop && !window.Transparent &&
        window.Bounds.Width > 8 && window.Bounds.Height > 8;

    public static IReadOnlyList<AppWindow> Highlightable(IEnumerable<AppWindow> windows, uint selfProcessId,
        IReadOnlyList<MonitorInfo>? monitors = null)
    {
        var seen = new HashSet<PixelRect>();
        var result = new List<AppWindow>();
        foreach (var window in windows)
        {
            if (!IsHighlightable(window, selfProcessId)) continue;
            var bounds = Geometry.VisibleBounds(window.Bounds, window.Maximized, monitors ?? []);
            if (bounds.Width <= 8 || bounds.Height <= 8 || !seen.Add(bounds)) continue;
            result.Add(bounds == window.Bounds ? window : window with { FrameBounds = bounds });
        }
        return result;
    }
}
