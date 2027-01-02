using Xunit;

namespace AppHiLite.Core.Tests;

public class WindowFilterTests
{
    [Fact]
    public void KeepsVisibleDesktopWindowsAndDropsNoise()
    {
        var windows = new[]
        {
            Window(20),
            Window(5) with { ProcessId = 2 },
            Window(30) with { Cloaked = true },
            Window(40) with { Minimized = true },
            Window(50) with { Visible = false },
            Window(60) with { OnCurrentDesktop = false },
            Window(70, 4, 4),
            Window(80) with { ToolWindow = true },
            Window(90) with { ClassName = "Shell_TrayWnd" },
            Window(20),
            Window(-1200),
            Window(3000) with { ProcessId = 99 },
            Window(100) with { Passive = true },
            Window(110) with { Transparent = true },
            Window(120) with { HasOwner = true },
            Window(130) with { HasOwner = true, HasCaption = true },
            Window(140) with { ToolWindow = true, AppWindowStyle = true }
        };

        var kept = WindowFilter.Highlightable(windows, selfProcessId: 99);
        Assert.Equal([20, 5, -1200, 130, 140], kept.Select(window => window.Bounds.Left));
    }

    [Fact]
    public void MinimizedWindowsStillCountForMatching() =>
        Assert.True(WindowFilter.IsAppWindow(Window(0) with { Minimized = true }, 99));

    [Fact]
    public void PrefersDwmFrameBoundsOverWindowRect()
    {
        var window = new AppWindow
        {
            WindowRect = PixelRect.FromSize(0, 0, 1294, 1031),
            FrameBounds = PixelRect.FromSize(7, 0, 1280, 1024)
        };
        Assert.Equal(PixelRect.FromSize(7, 0, 1280, 1024), window.Bounds);
        Assert.Equal(window.WindowRect, (window with { FrameBounds = default }).Bounds);
    }

    [Fact]
    public void ClampsMaximizedWindowsAndDropsOffscreenOnes()
    {
        var work = PixelRect.FromSize(0, 0, 3440, 1392);
        MonitorInfo[] monitors = [new(PixelRect.FromSize(0, 0, 3440, 1440), work, 96)];
        var a = Window(0) with { Maximized = true, FrameBounds = new PixelRect(-8, -8, 3448, 1400) };
        var b = Window(1) with { Maximized = true, FrameBounds = work };
        var kept = WindowFilter.Highlightable([a, b, Window(9000)], 99, monitors);
        Assert.Equal(work, Assert.Single(kept).Bounds);
    }

    private static AppWindow Window(int x, int w = 500, int h = 300) => new()
    {
        Handle = x + 10000,
        ProcessId = 1,
        Visible = true,
        ClassName = "Chrome_WidgetWin_1",
        FrameBounds = PixelRect.FromSize(x, 10, w, h),
        WindowRect = PixelRect.FromSize(x - 7, 10, w + 14, h + 7)
    };
}
