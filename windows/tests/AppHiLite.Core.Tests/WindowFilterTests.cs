using AppHiLite;
using Xunit;

namespace AppHiLite.Core.Tests;

public class WindowFilterTests
{
    [Fact]
    public void KeepsVisibleDesktopWindowsAndDropsNoise()
    {
        var windows = new[]
        {
            Window(1, 20, 10, 500, 300),
            Window(2, 5, 10, 500, 300, pid: 2),
            Window(3, 30, 10, 500, 300, cloaked: true),
            Window(4, 40, 10, 500, 300, minimized: true),
            Window(5, 50, 10, 500, 300, visible: false),
            Window(6, 60, 10, 500, 300, desktop: false),
            Window(7, 70, 10, 4, 4),
            Window(8, 80, 10, 500, 300, tool: true),
            Window(9, 90, 10, 500, 300, className: "Shell_TrayWnd"),
            Window(10, 20, 10, 500, 300),
            Window(11, -1200, 40, 800, 600),
            Window(12, 3000, 80, 400, 300, pid: 3),
            Window(13, 120, 80, 420, 260, owned: true)
        };

        var kept = WindowFilter.Highlightable(windows, selfProcessId: 99);
        Assert.Equal(new[] { 20, 5, -1200, 3000, 120 }, kept.Select(window => window.Bounds.Left));
    }

    [Fact]
    public void DeduplicatesIdenticalBounds()
    {
        var bounds = new[]
        {
            PixelRect.FromSize(10, 10, 100, 80),
            PixelRect.FromSize(10, 10, 100, 80),
            PixelRect.FromSize(40, 10, 100, 80),
            PixelRect.FromSize(0, 0, 4, 4)
        };
        Assert.Equal(2, WindowFilter.Deduplicate(bounds).Count);
    }

    [Fact]
    public void PrefersDwmFrameBoundsOverWindowRect()
    {
        var window = new AppWindow
        {
            Handle = 1,
            ProcessId = 7,
            Visible = true,
            WindowRect = PixelRect.FromSize(0, 0, 1294, 1031),
            FrameBounds = PixelRect.FromSize(7, 0, 1280, 1024)
        };
        Assert.Equal(PixelRect.FromSize(7, 0, 1280, 1024), window.Bounds);
        Assert.True(WindowFilter.IsHighlightable(window, 1));
    }

    private static AppWindow Window(long handle, int x, int y, int w, int h, uint pid = 1,
        bool visible = true, bool minimized = false, bool cloaked = false, bool desktop = true,
        bool tool = false, bool owned = false, string className = "Chrome_WidgetWin_1") => new()
    {
        Handle = handle,
        ProcessId = pid,
        Visible = visible,
        Minimized = minimized,
        Cloaked = cloaked,
        OnCurrentDesktop = desktop,
        ToolWindow = tool,
        HasOwner = owned,
        ClassName = className,
        FrameBounds = PixelRect.FromSize(x, y, w, h),
        WindowRect = PixelRect.FromSize(x - 7, y, w + 14, h + 7)
    };
}
