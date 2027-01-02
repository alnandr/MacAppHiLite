namespace AppHiLite;

public static class Geometry
{
    /// <summary>Index of the taskbar under the pointer, or -1.</summary>
    public static int TaskbarAt(int x, int y, IReadOnlyList<PixelRect> taskbars)
    {
        for (var i = 0; i < taskbars.Count; i++)
        {
            if (taskbars[i].Contains(x, y)) return i;
        }
        return -1;
    }

    /// <summary>
    /// The rounded plate Windows 11 draws behind a taskbar button. Square buttons get a
    /// centered square; labelled buttons on an uncombined taskbar get the full width.
    /// </summary>
    public static PixelRect IconFrame(PixelRect button, uint dpi = DpiMath.DefaultDpi)
    {
        var inset = DpiMath.DipToPx(4, dpi);
        var side = Math.Min(button.Width, button.Height);
        if (side - 2 * inset < 8) return button;

        if (button.Width > button.Height * 1.6f)
            return new PixelRect(button.Left + inset / 2, button.Top + inset, button.Right - inset / 2, button.Bottom - inset);

        var plate = Math.Min(side - inset, DpiMath.DipToPx(40, dpi));
        if (button.Height - plate < inset) plate = button.Height - inset;
        return PixelRect.FromSize(button.Left + (button.Width - plate) / 2, button.Top + (button.Height - plate) / 2, plate, plate);
    }

    /// <summary>
    /// Visible bounds to outline. Parts that hang off the desktop, or past the work area
    /// for a maximized window, are trimmed so the whole stroke stays on screen.
    /// </summary>
    public static PixelRect VisibleBounds(PixelRect bounds, bool maximized, IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0) return bounds;
        var clip = DpiMath.ClipFor(bounds, monitors);
        if (clip.IsEmpty) return default;
        if (maximized)
        {
            var monitor = monitors[DpiMath.MonitorIndex(bounds, monitors)];
            var work = monitor.WorkArea.IsEmpty ? monitor.Bounds : monitor.WorkArea;
            return bounds.Intersect(work);
        }
        return bounds.Intersect(clip);
    }
}
