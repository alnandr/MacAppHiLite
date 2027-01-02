using Xunit;

namespace AppHiLite.Core.Tests;

public class SessionAndRenderTests
{
    private static Highlight Hover(string id, int windows = 1) => new(
        TaskbarItem.Create(id, "Appid: " + id, TaskbarIdentity.ButtonClass, default),
        Enumerable.Range(0, windows).Select(i => new OutlineTarget(PixelRect.FromSize(i * 50, 0, 400, 300))).ToList());

    [Fact]
    public void SessionDelaysBrowsesAndRemembers()
    {
        var session = new HoverSession();
        session.Update(Hover("a"), 0);
        Assert.Null(session.Visible);
        Assert.Equal(0.5, session.WakeAt);
        session.Update(Hover("a"), 0.5);
        Assert.NotNull(session.Visible);
        Assert.Equal(0.5, session.PulseStart);

        session.Update(Hover("a", 2), 0.7);
        Assert.Equal(0.5, session.PulseStart);
        session.Update(Hover("b", 0), 0.8);
        Assert.Empty(session.Visible!.Windows);
        Assert.Equal(0.8, session.PulseStart);

        session.Update(null, 1);
        Assert.Null(session.Visible);
        session.Update(Hover("a"), 1.5);
        Assert.NotNull(session.Visible);

        session.Reset();
        session.Update(Hover("a"), 1.6);
        Assert.Null(session.Visible);
    }

    [Fact]
    public void SettingsRoundTripAndTolerateGarbage()
    {
        var settings = new Settings { Enabled = false, Color = HighlightColor.Blue, SteadyGlow = true };
        Assert.Equal(settings, Settings.FromJson(settings.ToJson()));
        Assert.Equal(new Settings(), Settings.FromJson("{oops"));
        Assert.Equal(HighlightColor.Red, Settings.FromJson("{\"Color\":\"42\"}").Color);
        Assert.True(new Settings().ReduceMotion(systemAnimationsEnabled: false));
        Assert.False(new Settings().ReduceMotion(systemAnimationsEnabled: true));
    }

    private static (OutlineLayout Layout, uint[] Pixels) Render(OutlineStyle style, float phase = 0.3f, bool steady = false,
        HighlightColor color = HighlightColor.Red, bool square = false)
    {
        var target = style == OutlineStyle.Window ? PixelRect.FromSize(300, 300, 400, 300) : PixelRect.FromSize(300, 300, 40, 40);
        var layout = OutlineLayout.Create(target, style, 96, squareCorners: square);
        var pixels = new uint[layout.Surface.Width * layout.Surface.Height];
        new GlowRenderer(layout, color).Render(pixels, phase, steady);
        return (layout, pixels);
    }

    private static uint At((OutlineLayout Layout, uint[] Pixels) r, int x, int y) => r.Pixels[y * r.Layout.Surface.Width + x];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WindowOutlineIsOpaqueSymmetricAndHollow(bool square)
    {
        var r = Render(OutlineStyle.Window, square: square);
        int w = r.Layout.Surface.Width, h = r.Layout.Surface.Height;
        var edge = (int)r.Layout.Left;
        Assert.Equal(0u, At(r, w / 2, h / 2));
        Assert.Equal(255u, At(r, edge, h / 2) >> 24);
        Assert.Equal(At(r, edge, h / 2), At(r, w - 1 - edge, h / 2));
        Assert.Equal(At(r, edge, h / 2), At(r, w / 2, edge));
        Assert.Equal(At(r, edge, h / 2), At(r, w / 2, h - 1 - edge));
        Assert.True(At(r, edge - 15, h / 2) >> 24 > 0);
        Assert.Equal(At(r, edge - 5, edge - 5), At(r, w - 1 - (edge - 5), h - 1 - (edge - 5)));
    }

    [Fact]
    public void PixelsArePremultipliedAndFollowTheColor()
    {
        var red = Render(OutlineStyle.Window).Pixels;
        var blue = Render(OutlineStyle.Window, color: HighlightColor.Blue).Pixels;
        foreach (var p in red.Concat(blue))
        {
            var a = p >> 24;
            Assert.True(((p >> 16) & 255) <= a && ((p >> 8) & 255) <= a && (p & 255) <= a);
        }
        Assert.True(red.Sum(p => (long)((p >> 16) & 255)) > red.Sum(p => (long)(p & 255)));
        Assert.True(blue.Sum(p => (long)(p & 255)) > blue.Sum(p => (long)((p >> 16) & 255)));
    }

    [Fact]
    public void GlowMovesOutwardAndSteadyIgnoresPhase()
    {
        Assert.Equal(0, GlowRenderer.PulseOpacity(0));
        Assert.Equal(1, GlowRenderer.PulseOpacity(0.12f));
        Assert.Equal(0, GlowRenderer.PulseOpacity(1));
        Assert.Equal(0.5f, GlowRenderer.Phase(1.95), 0.001);
        Assert.NotEqual(Render(OutlineStyle.Window, 0.2f).Pixels, Render(OutlineStyle.Window, 0.6f).Pixels);
        Assert.Equal(Render(OutlineStyle.Window, 0.2f, true).Pixels, Render(OutlineStyle.Window, 0.6f, true).Pixels);
    }

    [Fact]
    public void FaintIconIsSubtle()
    {
        var faint = Render(OutlineStyle.FaintIcon).Pixels.Max(p => p >> 24);
        Assert.InRange(faint, 60u, 110u);
        Assert.Equal(255u, Render(OutlineStyle.Icon).Pixels.Max(p => p >> 24));
    }

    [Fact]
    public void TinyAndClippedTargetsRender()
    {
        var clip = PixelRect.FromSize(0, 0, 200, 200);
        foreach (var target in new[] { PixelRect.FromSize(50, 50, 9, 9), PixelRect.FromSize(-100, -100, 500, 500), PixelRect.FromSize(190, 10, 300, 100) })
        {
            var layout = OutlineLayout.Create(target, OutlineStyle.Window, 144, clip);
            new GlowRenderer(layout, HighlightColor.Red).Render(new uint[layout.Surface.Area], 0.4f, false);
        }
        Assert.True(OutlineLayout.Create(PixelRect.FromSize(900, 900, 50, 50), OutlineStyle.Window, 96, clip).IsEmpty);
    }
}
