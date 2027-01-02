namespace AppHiLite;

public readonly record struct OutlineTarget(PixelRect Bounds, bool SquareCorners = false);

public sealed record Highlight(TaskbarItem Item, IReadOnlyList<OutlineTarget> Windows);

/// <summary>Turns successive lookup results into what should be on screen.</summary>
public sealed class HoverSession
{
    private HoverTiming timing = new();

    public TaskbarItem? Hovered { get; private set; }
    public Highlight? Visible { get; private set; }
    public double PulseStart { get; private set; }
    public double? WakeAt => timing.IsWaiting ? timing.WaitingDeadline : null;

    public void Update(Highlight? result, double now)
    {
        if (result == null)
        {
            Clear(now);
            return;
        }

        var changed = Hovered == null || Hovered.Key != result.Item.Key;
        Hovered = result.Item;
        if (changed) timing.Enter(now);
        if (!timing.ShouldHighlight(now))
        {
            Visible = null;
            return;
        }

        if (changed || Visible == null || (Visible.Windows.Count == 0) != (result.Windows.Count == 0))
            PulseStart = now;
        Visible = result;
    }

    public void Clear(double now)
    {
        if (Hovered == null) return;
        timing.Leave(now);
        Hovered = null;
        Visible = null;
    }

    public void Reset()
    {
        timing = new HoverTiming();
        Hovered = null;
        Visible = null;
    }
}
