namespace AppHiLite;

public enum OutlineStyle { Window, Icon, FaintIcon }

/// <summary>Geometry of one outline. The stroke centerline is in surface-local pixels.</summary>
public readonly record struct OutlineLayout(
    PixelRect Surface, float Left, float Top, float Right, float Bottom,
    float Radius, float Stroke, float Reach, float Scale, OutlineStyle Style)
{
    public bool IsEmpty => Surface.IsEmpty;

    public static OutlineLayout Create(PixelRect target, OutlineStyle style, uint dpi, PixelRect clip = default,
        bool squareCorners = false)
    {
        var scale = DpiMath.ScaleFromDpi(dpi);
        var icon = style != OutlineStyle.Window;
        var sideDip = Math.Min(target.Width, target.Height) / scale;
        var reach = style switch
        {
            OutlineStyle.Window => GlowRenderer.WindowReachDip * scale,
            OutlineStyle.Icon => Math.Min(40f, sideDip * 0.6f) * scale,
            _ => 0f
        };
        // Whole-pixel strokes keep straight edges crisp on a 1x panel.
        var stroke = icon
            ? Math.Max(2f, MathF.Round(Math.Min(3f, sideDip * 0.075f) * scale))
            : Math.Max(3f, MathF.Round(5f * scale));
        var padding = (int)MathF.Ceiling(Math.Max(reach, 8 * scale) + (icon ? stroke : 0));
        var surface = target.Inflate(padding);
        if (!clip.IsEmpty) surface = surface.Intersect(clip);
        if (surface.IsEmpty || target.IsEmpty) return default;

        // Keep the entire solid stroke inside the window so it stays visible at screen edges.
        var inset = icon ? (stroke % 2 == 0 ? 0f : 0.5f) : stroke / 2 + MathF.Round(scale);
        var left = target.Left - surface.Left + inset;
        var top = target.Top - surface.Top + inset;
        var right = target.Right - surface.Left - inset;
        var bottom = target.Bottom - surface.Top - inset;
        var limit = Math.Max(0, Math.Min(right - left, bottom - top) / 2);
        var radius = icon ? sideDip * 0.24f * scale : squareCorners ? 0f : 8f * scale;
        return new OutlineLayout(surface, left, top, right, bottom, Math.Min(radius, limit), stroke, reach, scale, style);
    }
}

/// <summary>
/// Software port of the macOS outline: a moving band of light around the perimeter under a
/// three-layer stroke. Every pixel's color depends only on its distance from the stroke, so
/// each frame fills a small lookup table and touches only the perimeter.
/// </summary>
public sealed class GlowRenderer
{
    public const double PulseSeconds = 1.30;
    public const float WindowReachDip = 70f;
    public const float SteadyOpacity = 0.68f;

    private static readonly float[] SteadyStops = [0, 0.05f, 0.19f, 0.34f, 0.54f, 0.76f];
    private static readonly float[] FromStops = [0, 0.015f, 0.07f, 0.20f, 0.40f, 0.60f];
    private static readonly float[] ToStops = [0.08f, 0.36f, 0.68f, 0.81f, 0.94f, 1f];
    private static readonly float[] FadeTimes = [0, 0.12f, 0.42f, 0.74f, 1f];
    private static readonly float[] FadeValues = [0, 1, 0.95f, 0.48f, 0];

    private const int StepsPerPixel = 4;

    private readonly OutlineLayout layout;
    private readonly HighlightPalette palette;
    private readonly float inner;
    private readonly float outer;
    private readonly uint[] table;
    private readonly float[] stops = new float[6];
    private readonly int[] cornerIndex;
    private readonly int cornerSize;

    public GlowRenderer(OutlineLayout layout, HighlightColor color)
    {
        this.layout = layout;
        palette = HighlightPalette.For(color);
        var shadow = ShadowRadius * 2.5f;
        inner = layout.Stroke + shadow;
        outer = Math.Max(layout.Reach, layout.Stroke + shadow);
        table = new uint[(int)((inner + outer) * StepsPerPixel) + 2];

        // Corner distances never change, so index them once.
        cornerSize = (int)MathF.Ceiling(layout.Radius + outer) + 1;
        cornerIndex = new int[cornerSize * cornerSize];
        for (var y = 0; y < cornerSize; y++)
        for (var x = 0; x < cornerSize; x++)
        {
            float dx = x + 0.5f, dy = y + 0.5f;
            cornerIndex[y * cornerSize + x] = Index(MathF.Sqrt(dx * dx + dy * dy) - layout.Radius);
        }
    }

    private float ShadowRadius => layout.Style == OutlineStyle.Window ? 5f * layout.Scale : 2.5f * layout.Scale;

    public static float Phase(double elapsed)
    {
        var phase = elapsed % PulseSeconds / PulseSeconds;
        return (float)(phase < 0 ? phase + 1 : phase);
    }

    public static float PulseOpacity(float phase)
    {
        for (var i = 1; i < FadeTimes.Length; i++)
        {
            if (phase <= FadeTimes[i])
            {
                var t = (phase - FadeTimes[i - 1]) / (FadeTimes[i] - FadeTimes[i - 1]);
                return FadeValues[i - 1] + (FadeValues[i] - FadeValues[i - 1]) * Math.Clamp(t, 0, 1);
            }
        }
        return 0;
    }

    /// <summary>Fills premultiplied 0xAARRGGBB pixels. The interior is left untouched and must start clear.</summary>
    public void Render(Span<uint> pixels, float phase, bool steady)
    {
        int width = layout.Surface.Width, height = layout.Surface.Height;
        if (pixels.Length < width * height) throw new ArgumentException("Surface is too small.", nameof(pixels));
        BuildTable(phase, steady);

        var r = layout.Radius;
        float coreLeft = layout.Left + r, coreRight = layout.Right - r;
        float coreTop = layout.Top + r, coreBottom = layout.Bottom - r;
        var band = r + inner;

        var x0 = Math.Clamp((int)MathF.Floor(layout.Left - outer), 0, width);
        var x1 = Math.Clamp((int)MathF.Ceiling(layout.Right + outer), 0, width);
        var y0 = Math.Clamp((int)MathF.Floor(layout.Top - outer), 0, height);
        var y1 = Math.Clamp((int)MathF.Ceiling(layout.Bottom + outer), 0, height);
        var holeLeft = Math.Clamp((int)MathF.Ceiling(layout.Left + band), x0, x1);
        var holeRight = Math.Clamp((int)MathF.Floor(layout.Right - band), holeLeft, x1);
        var midLeft = Math.Clamp((int)MathF.Round(coreLeft), x0, x1);
        var midRight = Math.Clamp((int)MathF.Round(coreRight), midLeft, x1);

        for (var y = y0; y < y1; y++)
        {
            var row = pixels.Slice(y * width, width);
            var py = y + 0.5f;
            var dy = Math.Max(coreTop - py, py - coreBottom);
            if (dy >= 0)
            {
                var cy = Math.Min((int)dy, cornerSize - 1) * cornerSize;
                row[midLeft..midRight].Fill(table[Index(dy - r)]);
                for (var x = x0; x < midLeft; x++)
                    row[x] = table[cornerIndex[cy + Math.Clamp((int)(coreLeft - (x + 0.5f)), 0, cornerSize - 1)]];
                for (var x = midRight; x < x1; x++)
                    row[x] = table[cornerIndex[cy + Math.Clamp((int)(x + 0.5f - coreRight), 0, cornerSize - 1)]];
            }
            else
            {
                var edge = -r + dy;
                for (var x = x0; x < holeLeft; x++)
                {
                    var dx = coreLeft - (x + 0.5f);
                    row[x] = table[Index(dx > 0 ? dx - r : Math.Max(edge, dx - r))];
                }
                for (var x = holeRight; x < x1; x++)
                {
                    var dx = x + 0.5f - coreRight;
                    row[x] = table[Index(dx > 0 ? dx - r : Math.Max(edge, dx - r))];
                }
            }
        }
    }

    private int Index(float distance) =>
        Math.Clamp((int)((distance + inner) * StepsPerPixel), 0, table.Length - 1);

    private void BuildTable(float phase, bool steady)
    {
        var faint = layout.Style == OutlineStyle.FaintIcon;
        var opacity = steady ? SteadyOpacity : PulseOpacity(phase);
        for (var i = 0; i < stops.Length; i++)
            stops[i] = steady ? SteadyStops[i] : FromStops[i] + (ToStops[i] - FromStops[i]) * phase;

        var stroke = layout.Stroke;
        var halo = stroke + (layout.Style == OutlineStyle.Window ? 2f : 1f) * layout.Scale;
        var sigma = ShadowRadius;

        for (var i = 0; i < table.Length; i++)
        {
            var d = i / (float)StepsPerPixel - inner;
            var color = default(Premul);
            if (faint)
            {
                color = color.Over(palette.Edge, 0.4f * Coverage(d, stroke * 0.7f));
            }
            else
            {
                if (d >= 0 && d < layout.Reach && opacity > 0)
                    color = Wave(d / layout.Reach, opacity);
                var beyond = Math.Max(0, MathF.Abs(d) - halo / 2);
                if (beyond < sigma * 2.5f)
                    color = color.Over(palette.Edge, 0.55f * MathF.Exp(-beyond * beyond / (2 * sigma * sigma * 0.5f)));
                color = color.Over(palette.Halo, Coverage(d, halo));
                color = color.Over(palette.Edge, Coverage(d, stroke));
                color = color.Over(palette.Core, Coverage(d, stroke * 0.38f));
            }
            table[i] = color.Pack();
        }
        table[0] = 0;
        table[^1] = 0;
    }

    private static float Coverage(float distance, float width)
    {
        var half = width / 2;
        return Math.Clamp(Math.Min(distance + 0.5f, half) - Math.Max(distance - 0.5f, -half), 0, 1);
    }

    private Premul Wave(float t, float opacity)
    {
        var wave = palette.Wave;
        if (t <= stops[0]) return Premul.From(wave[0], opacity);
        for (var i = 1; i < stops.Length; i++)
        {
            if (t <= stops[i])
            {
                var span = stops[i] - stops[i - 1];
                var f = span <= 0 ? 1 : (t - stops[i - 1]) / span;
                return Premul.Lerp(Premul.From(wave[i - 1], opacity), Premul.From(wave[i], opacity), f);
            }
        }
        return Premul.From(wave[^1], opacity);
    }

    private readonly record struct Premul(float R, float G, float B, float A)
    {
        public static Premul From(Rgba c, float opacity)
        {
            var a = c.A / 255f * opacity;
            return new Premul(c.R / 255f * a, c.G / 255f * a, c.B / 255f * a, a);
        }

        public static Premul Lerp(Premul a, Premul b, float t) =>
            new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);

        public Premul Over(Rgba c, float coverage)
        {
            if (coverage <= 0) return this;
            var top = From(c, coverage);
            var keep = 1 - top.A;
            return new Premul(top.R + R * keep, top.G + G * keep, top.B + B * keep, top.A + A * keep);
        }

        public uint Pack() => (Byte(A) << 24) | (Byte(R) << 16) | (Byte(G) << 8) | Byte(B);

        private static uint Byte(float v) => (uint)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
    }
}
