namespace AppHiLite;

public enum HighlightColor
{
    Red,
    Blue
}

public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    public static Rgba FromFloat(float r, float g, float b, float a = 1f) =>
        new(ToByte(r), ToByte(g), ToByte(b), ToByte(a));

    private static byte ToByte(float value) => (byte)Math.Clamp((int)Math.Round(value * 255f), 0, 255);
}

public sealed class HighlightPalette
{
    public required Rgba Halo { get; init; }
    public required Rgba Edge { get; init; }
    public required Rgba Core { get; init; }
    public required Rgba[] Wave { get; init; }

    public static HighlightPalette For(HighlightColor color) => color switch
    {
        HighlightColor.Blue => new HighlightPalette
        {
            Halo = Rgba.FromFloat(0, 0.13f, 0.66f, 0.75f),
            Edge = Rgba.FromFloat(0, 0.35f, 1),
            Core = Rgba.FromFloat(0.22f, 0.89f, 1),
            Wave =
            [
                Rgba.FromFloat(0.02f, 0.20f, 1, 0),
                Rgba.FromFloat(0.01f, 0.26f, 1, 0.32f),
                Rgba.FromFloat(0.06f, 0.52f, 1, 0.86f),
                Rgba.FromFloat(0.24f, 0.18f, 1, 0.64f),
                Rgba.FromFloat(0.38f, 0.04f, 1, 0.19f),
                Rgba.FromFloat(0.38f, 0.04f, 1, 0)
            ]
        },
        _ => new HighlightPalette
        {
            Halo = Rgba.FromFloat(0.66f, 0, 0.03f, 0.75f),
            Edge = Rgba.FromFloat(1, 0.02f, 0.04f),
            Core = Rgba.FromFloat(1, 0.55f, 0.44f),
            Wave =
            [
                Rgba.FromFloat(1, 0, 0.02f, 0),
                Rgba.FromFloat(1, 0.02f, 0.02f, 0.32f),
                Rgba.FromFloat(1, 0.12f, 0.04f, 0.86f),
                Rgba.FromFloat(1, 0, 0.08f, 0.64f),
                Rgba.FromFloat(1, 0, 0.16f, 0.19f),
                Rgba.FromFloat(1, 0, 0.16f, 0)
            ]
        }
    };
}
