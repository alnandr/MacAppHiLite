namespace AppHiLite;

public static class DpiMath
{
    public const uint DefaultDpi = 96;

    public static float ScaleFromDpi(uint dpi) => dpi == 0 ? 1f : dpi / (float)DefaultDpi;

    public static int DipToPx(float dip, uint dpi) =>
        (int)MathF.Round(dip * ScaleFromDpi(dpi), MidpointRounding.AwayFromZero);

    public static float PxToDip(int px, uint dpi) => px / ScaleFromDpi(dpi);

    /// <summary>Monitor that owns the largest share of the window, or -1 when there are no monitors.</summary>
    public static int MonitorIndex(PixelRect window, IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0) return -1;
        var best = 0;
        long bestArea = 0;
        long bestDistance = long.MaxValue;
        for (var i = 0; i < monitors.Count; i++)
        {
            var bounds = monitors[i].Bounds;
            var area = window.Intersect(bounds).Area;
            if (area > bestArea)
            {
                bestArea = area;
                best = i;
            }
            else if (bestArea == 0)
            {
                long dx = Math.Max(0, Math.Max(bounds.Left - window.MidX, window.MidX - bounds.Right));
                long dy = Math.Max(0, Math.Max(bounds.Top - window.MidY, window.MidY - bounds.Bottom));
                var distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
        }
        return best;
    }

    public static uint DpiFor(PixelRect window, IReadOnlyList<MonitorInfo> monitors)
    {
        var index = MonitorIndex(window, monitors);
        return index < 0 || monitors[index].Dpi == 0 ? DefaultDpi : monitors[index].Dpi;
    }

    /// <summary>
    /// The area an outline may paint in: the displays its target actually touches.
    /// A maximized window's glow therefore stays off the neighbouring display.
    /// </summary>
    public static PixelRect ClipFor(PixelRect target, IReadOnlyList<MonitorInfo> monitors)
    {
        var clip = default(PixelRect);
        foreach (var monitor in monitors)
        {
            if (!monitor.Bounds.Intersect(target).IsEmpty) clip = clip.Union(monitor.Bounds);
        }
        return clip;
    }
}
