using Xunit;

namespace AppHiLite.Core.Tests;

public class DpiMathTests
{
    private static readonly PixelRect Ultrawide = PixelRect.FromSize(0, 0, 3440, 1440);
    private static readonly PixelRect Left = PixelRect.FromSize(-1920, 200, 1920, 1080);
    private static readonly MonitorInfo[] Monitors = [new(Ultrawide, 96), new(Left, 144)];

    [Theory]
    [InlineData(96, 5, 70)]
    [InlineData(120, 6, 87.5)]
    [InlineData(144, 8, 105)]
    [InlineData(192, 10, 140)]
    public void StrokeAndGlowFollowDpi(uint dpi, float stroke, float reach)
    {
        var layout = OutlineLayout.Create(PixelRect.FromSize(200, 200, 800, 600), OutlineStyle.Window, dpi);
        Assert.Equal(stroke, layout.Stroke);
        Assert.Equal(reach, layout.Reach, 0.01);
    }

    [Fact]
    public void MonitorOwnershipPrefersLargestOverlap()
    {
        Assert.Equal(0, DpiMath.MonitorIndex(PixelRect.FromSize(100, 100, 800, 600), Monitors));
        Assert.Equal(1, DpiMath.MonitorIndex(PixelRect.FromSize(-1800, 300, 640, 400), Monitors));
        Assert.Equal(144u, DpiMath.DpiFor(PixelRect.FromSize(-1600, 240, 500, 400), Monitors));
        Assert.Equal(1, DpiMath.MonitorIndex(PixelRect.FromSize(-5000, 300, 100, 100), Monitors));
        Assert.Equal(-1, DpiMath.MonitorIndex(Ultrawide, []));
        Assert.Equal(96u, DpiMath.DpiFor(Ultrawide, []));
    }

    [Fact]
    public void GlowStaysOnTheDisplaysTheWindowTouches()
    {
        var maximized = PixelRect.FromSize(0, 0, 3440, 1392);
        var layout = OutlineLayout.Create(maximized, OutlineStyle.Window, 96, DpiMath.ClipFor(maximized, Monitors));
        Assert.Equal(Ultrawide, layout.Surface);
        Assert.True(layout.Left - layout.Stroke / 2 >= 0);

        var straddling = PixelRect.FromSize(-300, 400, 600, 400);
        Assert.Equal(Left.Union(Ultrawide), DpiMath.ClipFor(straddling, Monitors));
    }

    [Fact]
    public void ClippedLayoutKeepsScreenPosition()
    {
        var target = PixelRect.FromSize(-1900, 220, 400, 300);
        var layout = OutlineLayout.Create(target, OutlineStyle.Window, 96, DpiMath.ClipFor(target, Monitors));
        Assert.Equal(-1920, layout.Surface.Left);
        Assert.Equal(target.Left + 3.5f, layout.Surface.Left + layout.Left);
    }
}
