namespace AppHiLite;

/// <summary>Axis-aligned rectangle in physical screen pixels. Right and bottom are exclusive.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public int MidX => Left + Width / 2;
    public int MidY => Top + Height / 2;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static PixelRect FromSize(int x, int y, int width, int height) =>
        new(x, y, x + width, y + height);

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    public PixelRect Inflate(int padding) =>
        new(Left - padding, Top - padding, Right + padding, Bottom + padding);

    public PixelRect Intersect(PixelRect other)
    {
        var left = Math.Max(Left, other.Left);
        var top = Math.Max(Top, other.Top);
        var right = Math.Min(Right, other.Right);
        var bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top ? new PixelRect(left, top, right, bottom) : default;
    }

    public long Area => IsEmpty ? 0 : (long)Width * Height;

    public PixelRect Offset(int dx, int dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
}
