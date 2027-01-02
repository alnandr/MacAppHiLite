namespace AppHiLite.Windows;

/// <summary>The last few hover outcomes, kept in memory for the diagnostic report.</summary>
internal static class HoverHistory
{
    private static readonly Queue<string> Entries = new();
    private static string? last;

    public static void Note(string entry)
    {
        lock (Entries)
        {
            if (entry == last) return;
            last = entry;
            Entries.Enqueue($"{DateTime.Now:HH:mm:ss} {entry}");
            if (Entries.Count > 20) Entries.Dequeue();
        }
    }

    public static string[] Snapshot()
    {
        lock (Entries) return [.. Entries];
    }
}

internal sealed class HoverLookup(uint? selfPid = null) : IDisposable
{
    private const double RefreshSeconds = 0.2;
    private string? lastKey;
    private IReadOnlyList<OutlineTarget> lastWindows = [];
    private double refreshAt;

    public TaskbarReader Taskbar { get; } = new();
    public WindowEnumerator Windows { get; } = new(selfPid);

    public Highlight? Lookup(Taskbar bar, int x, int y)
    {
        var (item, siblings) = Taskbar.ItemAt(bar, x, y);
        if (item == null)
        {
            if (siblings.Count == 0) HoverHistory.Note("No app buttons found on the taskbar");
            lastKey = null;
            return null;
        }
        if (item.Key == lastKey && Clock.Now < refreshAt) return new Highlight(item, lastWindows);

        var (match, visible) = Resolve(item, siblings, Windows.Snapshot(), MonitorCatalog.Capture());
        HoverHistory.Note($"{item.Key} -> {match.Kind}, {match.Windows.Count} matched, {visible.Count} outlined " +
                          string.Join(" ", visible.Select(w => w.Bounds.ToString())));
        lastWindows = visible.Select(w => new OutlineTarget(w.Bounds, w.SquareCorners)).ToList();
        lastKey = item.Key;
        refreshAt = Clock.Now + RefreshSeconds;
        return new Highlight(item, lastWindows);
    }

    public (AppMatch Match, IReadOnlyList<AppWindow> Visible) Resolve(TaskbarItem item, IReadOnlyList<TaskbarItem> siblings,
        IReadOnlyList<AppWindow> snapshot, IReadOnlyList<MonitorInfo> monitors)
    {
        var match = AppMatcher.Match(item, snapshot, siblings, Windows.ExecutableFor);
        return (match, WindowFilter.Highlightable(match.Windows, Windows.SelfPid, monitors));
    }

    public void Dispose() => Windows.Dispose();
}

internal sealed class HoverMonitor : IDisposable
{
    private readonly Worker<HoverLookup> worker;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    private readonly SynchronizationContext ui;
    private readonly HoverSession session = new();
    private readonly List<OverlayWindow> outlines = [];
    private OverlayWindow? icon;
    private List<Taskbar> taskbars = [];
    private List<PixelRect> taskbarBounds = [];
    private IReadOnlyList<MonitorInfo> monitors = [];
    private bool animations = true;
    private double environmentAt = double.NegativeInfinity;
    private Settings settings = new();
    private bool running, busy;
    private int generation;
    private (int X, int Y) lastPoint = (int.MinValue, 0);
    private double trackUntil, nextPoll, nextFrame, nextRaise, nextEdgeCheck;

    public HoverMonitor(uint? selfPid = null)
    {
        ui = SynchronizationContext.Current as WindowsFormsSynchronizationContext ?? new WindowsFormsSynchronizationContext();
        worker = new Worker<HoverLookup>(() => new HoverLookup(selfPid));
        timer.Tick += (_, _) => Guard(Tick);
    }

    public Highlight? Current => session.Visible;
    public IEnumerable<OverlayWindow> Overlays => icon == null ? outlines : outlines.Append(icon);

    public void Apply(Settings next)
    {
        if (next.Color != settings.Color || next.SteadyGlow != settings.SteadyGlow) Clear();
        settings = next;
        if (settings.Enabled) Start(); else Stop();
    }

    public Task<string> Diagnose() => worker.Run(Diagnostics.Report);

    public void Invalidate()
    {
        environmentAt = double.NegativeInfinity;
        generation++;
        session.Reset();
        HideAll();
    }

    private void Start()
    {
        if (running) return;
        running = true;
        nextPoll = 0;
        timer.Start();
        // Warm up the shell resolver so the first hover is prompt.
        _ = worker.Run(l => l.Windows.Snapshot().Count).ContinueWith(
            t => Log.Error("Warm-up", t.Exception!.GetBaseException()), TaskContinuationOptions.OnlyOnFaulted);
    }

    private void Stop()
    {
        running = false;
        timer.Stop();
        generation++;
        session.Reset();
        HideAll();
    }

    public void Dispose()
    {
        Stop();
        timer.Dispose();
        icon?.Dispose();
        foreach (var outline in outlines) outline.Dispose();
        outlines.Clear();
        worker.Dispose();
    }

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            Log.Error("Hover", e);
            Clear();
            nextPoll = Clock.Now + 1;
        }
    }

    private void Tick()
    {
        if (!running) return;
        var now = Clock.Now;
        if (!NativeMethods.GetCursorPos(out var mouse))
        {
            Clear(); // Locked or secure desktop.
            return;
        }
        if (now >= environmentAt) RefreshEnvironment(now);

        var index = Geometry.TaskbarAt(mouse.X, mouse.Y, taskbarBounds);
        if (index < 0 || NativeMethods.AnyMouseButtonDown())
        {
            if (session.Hovered != null || busy) Clear();
            lastPoint = (mouse.X, mouse.Y);
            // An auto-hidden taskbar slides in under a pointer resting at the screen edge.
            if (index < 0 && now >= nextEdgeCheck && NearEdge(mouse.X, mouse.Y))
            {
                nextEdgeCheck = now + 0.1;
                RefreshTaskbars();
            }
            return;
        }

        if ((mouse.X, mouse.Y) != lastPoint)
        {
            lastPoint = (mouse.X, mouse.Y);
            trackUntil = now + 0.4;
            nextPoll = Math.Min(nextPoll, now);
        }

        if (!busy && now >= nextPoll)
        {
            nextPoll = now < trackUntil ? now + 0.03 : now + 0.2;
            var bar = taskbars[index];
            if (TaskbarReader.IsExposed(bar, mouse.X, mouse.Y)) BeginLookup(bar, mouse.X, mouse.Y);
            else
            {
                HoverHistory.Note($"Taskbar covered at ({mouse.X},{mouse.Y}) by {TaskbarReader.CoveringClass(mouse.X, mouse.Y)}");
                Clear();
            }
        }

        if (session.Visible != null && now >= nextFrame) Draw(now);
    }

    private bool NearEdge(int x, int y) =>
        monitors.Any(m => m.Bounds.Contains(x, y) && !m.Bounds.Inflate(-4).Contains(x, y));

    private void RefreshEnvironment(double now)
    {
        RefreshTaskbars();
        monitors = MonitorCatalog.Capture();
        animations = MonitorCatalog.AnimationsEnabled();
        environmentAt = now + 1;
    }

    private void RefreshTaskbars()
    {
        taskbars = TaskbarReader.Taskbars();
        taskbarBounds = taskbars.Select(t => t.Bounds).ToList();
    }

    private void BeginLookup(Taskbar bar, int x, int y)
    {
        busy = true;
        var started = generation;
        worker.Run(l => l.Lookup(bar, x, y)).ContinueWith(task => ui.Post(_ => Guard(() =>
        {
            busy = false;
            if (task.IsFaulted)
            {
                Log.Error("Lookup", task.Exception!.GetBaseException());
                Clear();
                return;
            }
            if (!running || started != generation) return;
            var result = task.Result;
            if (result != null && (!NativeMethods.GetCursorPos(out var p) || !result.Item.Frame.Contains(p.X, p.Y)))
            {
                // The pointer moved on during the lookup. Ask again for the new position.
                nextPoll = 0;
                return;
            }
            var now = Clock.Now;
            session.Update(result, now);
            if (session.WakeAt is { } wake) nextPoll = Math.Min(nextPoll, wake);
            if (session.Visible == null) HideAll();
            else Draw(now);
        }), null), TaskScheduler.Default);
    }

    private void Draw(double now)
    {
        var shown = session.Visible!;
        var steady = settings.ReduceMotion(animations);
        var phase = GlowRenderer.Phase(now - session.PulseStart);
        nextFrame = now + 1.0 / 40;

        var raised = false;
        for (var i = 0; i < shown.Windows.Count; i++)
        {
            if (i == outlines.Count) outlines.Add(new OverlayWindow());
            var target = shown.Windows[i];
            var layout = OutlineLayout.Create(target.Bounds, OutlineStyle.Window, DpiMath.DpiFor(target.Bounds, monitors),
                DpiMath.ClipFor(target.Bounds, monitors), target.SquareCorners);
            raised |= !outlines[i].Visible;
            outlines[i].Show(layout, settings.Color, phase, steady);
        }
        for (var i = shown.Windows.Count; i < outlines.Count; i++) outlines[i].Hide();

        icon ??= new OverlayWindow();
        var dpi = DpiMath.DpiFor(shown.Item.Frame, monitors);
        var frame = Geometry.IconFrame(shown.Item.Frame, dpi);
        var style = shown.Windows.Count == 0 ? OutlineStyle.FaintIcon : OutlineStyle.Icon;
        icon.Show(OutlineLayout.Create(frame, style, dpi, DpiMath.ClipFor(frame, monitors)), settings.Color, phase, steady);

        // The taskbar is topmost too and can climb back above us.
        if (raised || now >= nextRaise)
        {
            nextRaise = now + 0.25;
            if (raised || icon.IsCovered())
            {
                foreach (var outline in outlines) outline.Raise();
                icon.Raise();
            }
        }
    }

    private void Clear()
    {
        generation++;
        session.Clear(Clock.Now);
        HideAll();
    }

    private void HideAll()
    {
        icon?.Hide();
        foreach (var outline in outlines) outline.Hide();
    }
}
