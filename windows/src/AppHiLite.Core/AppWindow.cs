namespace AppHiLite;

public sealed class AppWindow
{
    public long Handle { get; init; }
    public uint ProcessId { get; init; }
    public PixelRect WindowRect { get; init; }
    public PixelRect FrameBounds { get; init; }
    public bool Visible { get; init; }
    public bool Minimized { get; init; }
    public bool Cloaked { get; init; }
    public bool OnCurrentDesktop { get; init; } = true;
    public bool ToolWindow { get; init; }
    public bool AppWindowStyle { get; init; }
    public bool HasOwner { get; init; }
    public string ClassName { get; init; } = "";
    public string Title { get; init; } = "";
    public string? AppUserModelId { get; init; }
    public string? ExecutablePath { get; init; }
    public uint Dpi { get; init; } = DpiMath.DefaultDpi;

    public PixelRect Bounds => FrameBounds.IsEmpty ? WindowRect : FrameBounds;
}
