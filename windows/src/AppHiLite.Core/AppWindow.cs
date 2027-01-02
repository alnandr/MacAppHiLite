namespace AppHiLite;

public sealed record AppWindow
{
    public long Handle { get; init; }
    /// <summary>Content window of a UWP frame, which a taskbar button may reference instead.</summary>
    public long AlternateHandle { get; init; }
    /// <summary>Top-level owner for dialogs, or 0.</summary>
    public long RootOwner { get; init; }
    public uint ProcessId { get; init; }
    public PixelRect WindowRect { get; init; }
    public PixelRect FrameBounds { get; init; }
    public bool Visible { get; init; }
    public bool Minimized { get; init; }
    public bool Maximized { get; init; }
    public bool SquareCorners { get; init; }
    public bool Cloaked { get; init; }
    public bool OnCurrentDesktop { get; init; } = true;
    public bool ToolWindow { get; init; }
    public bool AppWindowStyle { get; init; }
    public bool HasOwner { get; init; }
    public bool HasCaption { get; init; }
    public bool Passive { get; init; }
    public bool Transparent { get; init; }
    public string ClassName { get; init; } = "";
    public string Title { get; init; } = "";
    /// <summary>The ID the taskbar groups this window under.</summary>
    public string? AppUserModelId { get; init; }
    /// <summary>True when <see cref="AppUserModelId"/> came from the shell resolver the taskbar uses.</summary>
    public bool AppIdAuthoritative { get; init; }
    public string? ExecutablePath { get; init; }
    public string? AppName { get; init; }

    public PixelRect Bounds => FrameBounds.IsEmpty ? WindowRect : FrameBounds;
}
