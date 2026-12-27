using AppHiLite;
using Xunit;

namespace AppHiLite.Core.Tests;

public class HoverTimingTests
{
    [Fact]
    public void SwitchingBeforeFirstHighlightRestartsDelay()
    {
        var hover = new HoverTiming();
        hover.Enter(0);
        Assert.False(hover.ShouldHighlight(0.499));
        hover.Enter(0.5);
        Assert.False(hover.ShouldHighlight(0.999));
        Assert.True(hover.ShouldHighlight(1));
    }

    [Fact]
    public void LeavingEarlyCancelsPendingHighlight()
    {
        var hover = new HoverTiming();
        hover.Enter(0);
        hover.Leave(0.3);
        Assert.False(hover.ShouldHighlight(0.51));
        hover.Enter(0.6);
        Assert.False(hover.ShouldHighlight(0.61));
    }

    [Fact]
    public void ContinuousSwitchingAndShortGapsStayInstant()
    {
        var hover = new HoverTiming();
        hover.Enter(0);
        Assert.True(hover.ShouldHighlight(0.5));
        hover.Enter(0.6);
        Assert.True(hover.ShouldHighlight(0.6));
        hover.Enter(5);
        Assert.True(hover.ShouldHighlight(5));
        hover.Leave(6);
        Assert.False(hover.ShouldHighlight(6.4));
        hover.Enter(6.999);
        Assert.True(hover.ShouldHighlight(6.999));
        hover.Leave(7);
        hover.Enter(7.8);
        Assert.True(hover.ShouldHighlight(7.8));
    }

    [Fact]
    public void FullSecondAwayResetsEvenAfterRepeatedMisses()
    {
        var hover = new HoverTiming();
        hover.Enter(0);
        Assert.True(hover.ShouldHighlight(0.5));
        hover.Leave(1);
        hover.Leave(1.9);
        hover.Enter(2);
        Assert.False(hover.ShouldHighlight(2.499));
        Assert.True(hover.ShouldHighlight(2.5));
    }

    [Fact]
    public void HoverStartsAtHalfASecondEvenWithOnlyAnIcon()
    {
        var hover = new HoverTiming();
        hover.Enter(0);
        Assert.False(hover.ShouldHighlight(0));
        Assert.False(hover.ShouldHighlight(0.499));
        Assert.True(hover.ShouldHighlight(0.5));
        hover.Enter(0.6);
        Assert.True(hover.ShouldHighlight(0.6));
    }
}
