using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace AppHiLite.Windows;

internal enum OutlineStyle { Window, Icon, FaintIcon }

internal static class GlowRenderer
{
    public const float PulseSeconds = 1.30f;

    public static Bitmap Render(int width, int height, RectangleF target, OutlineStyle style,
                                HighlightPalette palette, float stroke, float reach,
                                float phase, bool reduceMotion)
    {
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.Clear(Color.Transparent);

        var faint = style == OutlineStyle.FaintIcon;
        var radius = style == OutlineStyle.Window
            ? Math.Min(13f * (stroke / 5f), Math.Min(target.Width, target.Height) / 2f)
            : Math.Min(target.Width * 0.24f, Math.Min(target.Width, target.Height) / 2f);

        if (!faint)
            DrawGlow(graphics, target, radius, reach, palette, phase, reduceMotion);

        using var path = RoundedRect(target, radius);
        if (!faint)
        {
            using var halo = new Pen(ToColor(palette.Halo), stroke + (style == OutlineStyle.Icon ? 1 : 2))
            {
                LineJoin = LineJoin.Round
            };
            graphics.DrawPath(halo, path);
        }

        var edgeAlpha = faint ? (byte)102 : palette.Edge.A;
        using (var edge = new Pen(Color.FromArgb(edgeAlpha, palette.Edge.R, palette.Edge.G, palette.Edge.B),
                   faint ? stroke * 0.7f : stroke)
               { LineJoin = LineJoin.Round })
        {
            graphics.DrawPath(edge, path);
        }

        if (!faint)
        {
            using var core = new Pen(ToColor(palette.Core), stroke * 0.38f) { LineJoin = LineJoin.Round };
            graphics.DrawPath(core, path);
        }

        return bitmap;
    }

    private static void DrawGlow(Graphics graphics, RectangleF target, float radius, float reach,
                                 HighlightPalette palette, float phase, bool reduceMotion)
    {
        var opacity = reduceMotion ? 0.68f : PulseOpacity(phase);
        if (opacity <= 0.01f) return;

        var steps = 6;
        for (var i = steps; i >= 1; i--)
        {
            var t = i / (float)steps;
            var inflate = reach * t;
            var wave = SampleWave(palette.Wave, reduceMotion ? 0.34f : phase);
            var alpha = (byte)Math.Clamp(wave.A * opacity * (1f - t) * 1.15f, 0, 180);
            if (alpha == 0) continue;
            var glowRect = RectangleF.Inflate(target, inflate, inflate);
            using var path = RoundedRect(glowRect, radius + inflate * 0.35f);
            using var pen = new Pen(Color.FromArgb(alpha, wave.R, wave.G, wave.B), Math.Max(2f, reach / steps))
            {
                LineJoin = LineJoin.Round
            };
            graphics.DrawPath(pen, path);
        }
    }

    private static float PulseOpacity(float phase)
    {
        // Match the macOS keyframes: fade in, hold, then fade out across 1.3s.
        if (phase < 0.12f) return phase / 0.12f;
        if (phase < 0.42f) return 1f - (phase - 0.12f) / 0.30f * 0.05f;
        if (phase < 0.74f) return 0.95f - (phase - 0.42f) / 0.32f * 0.47f;
        return Math.Max(0, 0.48f * (1f - (phase - 0.74f) / 0.26f));
    }

    private static Rgba SampleWave(Rgba[] wave, float phase)
    {
        if (wave.Length == 0) return new Rgba(255, 0, 0);
        var scaled = Math.Clamp(phase, 0, 1) * (wave.Length - 1);
        var index = Math.Min(wave.Length - 2, (int)scaled);
        var t = scaled - index;
        var a = wave[index];
        var b = wave[index + 1];
        return new Rgba(
            Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t), Lerp(a.A, b.A, t));
    }

    private static byte Lerp(byte a, byte b, float t) => (byte)Math.Clamp(a + (b - a) * t, 0, 255);

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Max(0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
        if (r < 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        var d = r * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color ToColor(Rgba color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
