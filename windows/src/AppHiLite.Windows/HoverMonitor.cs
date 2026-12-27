namespace AppHiLite.Windows;

internal sealed class HoverLookup
{
    private readonly TaskbarReader taskbar = new();
    private readonly WindowEnumerator windows = new();
    private TaskbarItem? lastItem;
    private List<PixelRect> lastWindows = [];
    private double refreshAt;

    public Highlight? Lookup(int x, int y)
    {
        var item = taskbar.ItemAt(x, y);
        if (item == null)
        {
            lastItem = null;
            return null;
        }

        var now = Environment.TickCount64 / 1000.0;
        if (lastItem != null && now < refreshAt &&
            lastItem.AutomationId == item.AutomationId && lastItem.Name == item.Name)
        {
            return new Highlight(item, lastWindows);
        }

        var monitors = MonitorCatalog.Capture();
        var snapshot = windows.Snapshot(monitors);
        var matched = AppMatcher.Match(item, snapshot);
        var highlightable = WindowFilter.Highlightable(matched, (uint)Environment.ProcessId);
        lastWindows = highlightable.Select(window => window.Bounds).ToList();
        lastItem = item;
        refreshAt = now + 0.15;
        return new Highlight(item, lastWindows);
    }

}

internal readonly record struct Highlight(TaskbarItem Item, IReadOnlyList<PixelRect> Windows);

internal sealed class HoverMonitor : IDisposable
{
    private readonly object lookupGate = new();
    private HoverLookup? lookup;
    private readonly TaskbarReader taskbars = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    private readonly List<OverlayWindow> outlines = [];
    private OverlayWindow? icon;
    private HoverTiming timing = new();
    private TaskbarItem? hovered;
    private IReadOnlyList<PixelRect> lastWindows = [];
    private bool busy;
    private NativeMethods.POINT lastPoint;
    private double trackUntil;
    private double nextPoll;
    private double pulseStart;
    private HighlightColor color = HighlightColor.Red;

    public bool Enabled { get; set; } = true;
    public HighlightColor Color
    {
        get => color;
        set
        {
            if (color == value) return;
            color = value;
            Clear();
        }
    }

    public HoverMonitor()
    {
        timer.Tick += (_, _) => Tick();
    }

    public void Start() => timer.Start();

    public void Stop()
    {
        timer.Stop();
        Clear();
        timing = new HoverTiming();
    }

    public void Dispose()
    {
        Stop();
        timer.Dispose();
        icon?.Dispose();
        foreach (var outline in outlines) outline.Dispose();
        outlines.Clear();
    }

    private void Tick()
    {
        if (!Enabled || busy) return;
        if (!NativeMethods.GetCursorPos(out var mouse)) return;
        var now = Environment.TickCount64 / 1000.0;
        if (mouse.X != lastPoint.X || mouse.Y != lastPoint.Y)
        {
            lastPoint = mouse;
            trackUntil = now + 0.4;
        }
        else if (now < nextPoll)
        {
            if (hovered != null) Redraw(now);
            return;
        }

        nextPoll = now < trackUntil ? now : now + 0.16;
        var monitors = MonitorCatalog.Capture();
        var bars = taskbars.TaskbarRects();
        var buttonsDown = (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0 ||
                          (NativeMethods.GetAsyncKeyState(0x02) & 0x8000) != 0;
        if (buttonsDown || !Geometry.NearTaskbar(mouse.X, mouse.Y, bars, monitors.Bounds, TaskbarReader.AutoHideEnabled()))
        {
            Clear();
            return;
        }

        busy = true;
        var x = mouse.X;
        var y = mouse.Y;
        Task.Run(() =>
        {
            // UI Automation and the virtual-desktop COM objects must live on an
            // MTA worker, not the WinForms STA thread.
            NativeMethods.CoInitializeEx(IntPtr.Zero, NativeMethods.COINIT_MULTITHREADED);
            Highlight? result = null;
            try { result = Lookup().Lookup(x, y); }
            catch (Exception) { result = null; }
            return result;
        }).ContinueWith(task =>
        {
            busy = false;
            if (!Enabled) return;
            NativeMethods.GetCursorPos(out var current);
            var highlight = task.Result;
            var sampledAt = Environment.TickCount64 / 1000.0;
            if (highlight == null || !highlight.Value.Item.Frame.Inflate(2).Contains(current.X, current.Y) ||
                (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0)
            {
                Clear();
                return;
            }
            Show(highlight.Value, sampledAt);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private HoverLookup Lookup()
    {
        lock (lookupGate) return lookup ??= new HoverLookup();
    }

    private void Show(Highlight result, double now)
    {
        var changed = hovered == null ||
                      hovered.AutomationId != result.Item.AutomationId ||
                      hovered.Name != result.Item.Name;
        if (changed)
        {
            hovered = result.Item;
            timing.Enter(now);
        }
        if (!timing.ShouldHighlight(now))
        {
            if (timing.IsWaiting) nextPoll = Math.Min(nextPoll, timing.WaitingDeadline);
            return;
        }

        if (changed || icon == null || (result.Windows.Count == 0) != (outlines.Count == 0))
            pulseStart = now;

        lastWindows = result.Windows;
        Draw(result.Item, lastWindows, pulseStart);
    }

    private void Redraw(double now)
    {
        if (hovered == null || icon == null) return;
        if (!timing.ShouldHighlight(now)) return;
        Draw(hovered, lastWindows, pulseStart);
    }

    private void Draw(TaskbarItem item, IReadOnlyList<PixelRect> windows, double start)
    {
        var reduceMotion = MotionSettings.ReduceMotion;
        var monitors = MonitorCatalog.Capture();
        icon ??= new OverlayWindow();
        var iconFrame = item.IconFrame;
        icon.Show(iconFrame, windows.Count == 0 ? OutlineStyle.FaintIcon : OutlineStyle.Icon,
            Color, monitors.DpiFor(iconFrame), start, reduceMotion);

        while (outlines.Count > windows.Count)
        {
            outlines[^1].Dispose();
            outlines.RemoveAt(outlines.Count - 1);
        }
        for (var i = 0; i < windows.Count; i++)
        {
            if (i == outlines.Count) outlines.Add(new OverlayWindow());
            var frame = windows[i];
            outlines[i].Show(frame, OutlineStyle.Window, Color, monitors.DpiFor(frame), start, reduceMotion);
        }
    }

    private void Clear()
    {
        if (hovered == null && icon == null && outlines.Count == 0) return;
        timing.Leave(Environment.TickCount64 / 1000.0);
        icon?.Hide();
        foreach (var outline in outlines) outline.Hide();
        hovered = null;
        lastWindows = [];
    }
}
