namespace AppHiLite;

public static class DpiMath
{
    public const uint DefaultDpi = 96;

    public static float ScaleFromDpi(uint dpi) => dpi == 0 ? 1f : dpi / (float)DefaultDpi;

    public static int DipToPx(float dip, uint dpi) =>
        (int)Math.Round(dip * ScaleFromDpi(dpi), MidpointRounding.AwayFromZero);

    public static float PxToDip(int px, uint dpi) => px / ScaleFromDpi(dpi);

    /// <summary>Stroke widths stay readable on 1x 3440x1440 and on 125–200% scaling.</summary>
    public static int WindowStrokePx(uint dpi) => Math.Max(3, DipToPx(5, dpi));

    public static int IconStrokePx(uint dpi, int iconWidthPx)
    {
        var dipWidth = PxToDip(iconWidthPx, dpi);
        return Math.Max(2, DipToPx(Math.Min(3f, dipWidth * 0.07f), dpi));
    }

    public static int WindowGlowReachPx(uint dpi) => DipToPx(70, dpi);

    public static int IconGlowReachPx(uint dpi, int iconWidthPx)
    {
        var dipWidth = PxToDip(iconWidthPx, dpi);
        return DipToPx(Math.Min(40f, dipWidth * 0.60f), dpi);
    }

    public static int OverlayPaddingPx(int reachPx) => Math.Max(DipToPx(16, DefaultDpi), reachPx);

    public static PixelRect OverlayBounds(PixelRect target, int paddingPx) => target.Inflate(paddingPx);

    /// <summary>Monitor that owns the largest share of the window, including ultrawide layouts.</summary>
    public static int MonitorIndex(PixelRect window, IReadOnlyList<PixelRect> monitors)
    {
        var bestIndex = 0;
        long bestArea = -1;
        for (var i = 0; i < monitors.Count; i++)
        {
            var area = window.Intersect(monitors[i]).Area;
            if (area > bestArea)
            {
                bestArea = area;
                bestIndex = i;
            }
        }
        return monitors.Count == 0 ? -1 : bestIndex;
    }

    public static uint DpiForWindow(PixelRect window, IReadOnlyList<PixelRect> monitors, IReadOnlyList<uint> dpis)
    {
        var index = MonitorIndex(window, monitors);
        if (index < 0 || index >= dpis.Count) return DefaultDpi;
        return dpis[index] == 0 ? DefaultDpi : dpis[index];
    }
}
