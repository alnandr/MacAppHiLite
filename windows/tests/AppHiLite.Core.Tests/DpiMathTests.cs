using AppHiLite;
using Xunit;

namespace AppHiLite.Core.Tests;

public class DpiMathTests
{
    [Fact]
    public void UltrawideNativeAndScaledDpi()
    {
        Assert.Equal(1f, DpiMath.ScaleFromDpi(96));
        Assert.Equal(5, DpiMath.WindowStrokePx(96));
        Assert.Equal(70, DpiMath.WindowGlowReachPx(96));
        Assert.Equal(6, DpiMath.WindowStrokePx(120)); // 125%
        Assert.Equal(10, DpiMath.WindowStrokePx(192)); // 200%
        Assert.Equal(140, DpiMath.WindowGlowReachPx(192));
    }

    [Fact]
    public void OverlayPaddingCoversGlowOn3440Panel()
    {
        var window = PixelRect.FromSize(0, 0, 3440, 1440);
        var padding = DpiMath.OverlayPaddingPx(DpiMath.WindowGlowReachPx(96));
        var overlay = DpiMath.OverlayBounds(window, padding);
        Assert.Equal(-70, overlay.Left);
        Assert.Equal(3510, overlay.Right);
        Assert.True(overlay.Width > window.Width);
    }

    [Fact]
    public void MonitorOwnershipPrefersLargestOverlap()
    {
        var monitors = new[]
        {
            PixelRect.FromSize(0, 0, 3440, 1440),
            PixelRect.FromSize(-1920, 200, 1920, 1080)
        };
        var dpis = new uint[] { 96, 144 };
        Assert.Equal(0, DpiMath.MonitorIndex(PixelRect.FromSize(100, 100, 800, 600), monitors));
        Assert.Equal(1, DpiMath.MonitorIndex(PixelRect.FromSize(-1800, 300, 640, 400), monitors));
        Assert.Equal(96u, DpiMath.DpiForWindow(PixelRect.FromSize(2000, 40, 1200, 800), monitors, dpis));
        Assert.Equal(144u, DpiMath.DpiForWindow(PixelRect.FromSize(-1600, 240, 500, 400), monitors, dpis));
    }

    [Fact]
    public void IconStrokeScalesWithButtonSize()
    {
        Assert.True(DpiMath.IconStrokePx(96, 44) >= 2);
        Assert.True(DpiMath.IconGlowReachPx(96, 44) <= 40);
    }
}
