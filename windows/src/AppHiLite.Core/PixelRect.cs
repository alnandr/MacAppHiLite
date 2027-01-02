namespace AppHiLite;

/// <summary>Axis-aligned rectangle in physical screen pixels. Right and bottom are exclusive.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public int MidX => Left + Width / 2;
    public int MidY => Top + Height / 2;
    public bool IsEmpty => Width <= 0 || Height <= 0;
    public long Area => IsEmpty ? 0 : (long)Width * Height;

    public static PixelRect FromSize(int x, int y, int width, int height) =>
        new(x, y, x + width, y + height);

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    public bool Contains(PixelRect other) =>
        other.Left >= Left && other.Top >= Top && other.Right <= Right && other.Bottom <= Bottom;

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

    public PixelRect Union(PixelRect other)
    {
        if (IsEmpty) return other;
        if (other.IsEmpty) return this;
        return new(Math.Min(Left, other.Left), Math.Min(Top, other.Top),
            Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
    }

    public PixelRect Offset(int dx, int dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);

    public override string ToString() => $"({Left},{Top} {Width}x{Height})";
}

/// <summary>One display in physical pixels.</summary>
public readonly record struct MonitorInfo(PixelRect Bounds, PixelRect WorkArea, uint Dpi)
{
    public MonitorInfo(PixelRect bounds, uint dpi = DpiMath.DefaultDpi) : this(bounds, bounds, dpi) { }
}
