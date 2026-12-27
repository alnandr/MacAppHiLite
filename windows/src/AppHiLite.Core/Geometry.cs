namespace AppHiLite;

public static class Geometry
{
    public const int TaskbarProximityPx = 8;

    /// <summary>
    /// The pointer is over a taskbar, or within a few pixels of a monitor edge
    /// that hosts an auto-hidden taskbar.
    /// </summary>
    public static bool NearTaskbar(int x, int y, IReadOnlyList<PixelRect> taskbars,
                                   IReadOnlyList<PixelRect> monitors, bool autoHide)
    {
        foreach (var bar in taskbars)
        {
            if (bar.Inflate(TaskbarProximityPx).Contains(x, y)) return true;
        }

        if (!autoHide) return false;
        foreach (var monitor in monitors)
        {
            if (!monitor.Contains(x, y) && !monitor.Inflate(2).Contains(x, y)) continue;
            var edge = Math.Min(Math.Min(x - monitor.Left, monitor.Right - 1 - x),
                                Math.Min(y - monitor.Top, monitor.Bottom - 1 - y));
            if (edge <= TaskbarProximityPx) return true;
        }
        return false;
    }

    /// <summary>Windows 11 taskbar buttons include padding around the artwork.</summary>
    public static PixelRect IconFrame(PixelRect button)
    {
        var side = (int)Math.Round(Math.Min(button.Width, button.Height) * 0.72);
        if (side < 8) side = Math.Min(button.Width, button.Height);
        var left = button.MidX - side / 2;
        var top = button.MidY - side / 2;
        return PixelRect.FromSize(left, top, side, side);
    }

    public static bool SameBounds(PixelRect a, PixelRect b) => a.Equals(b);
}
