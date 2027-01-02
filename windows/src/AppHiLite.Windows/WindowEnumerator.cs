using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace AppHiLite.Windows;

/// <summary>Lists app windows with their taskbar identity. Confined to one STA thread.</summary>
internal sealed class WindowEnumerator : IDisposable
{
    private const double IdentityLifetime = 10;
    private const string FrameClass = "ApplicationFrameWindow";

    private readonly AppResolver resolver = new();
    private readonly IVirtualDesktopManager? desktops;
    private readonly uint selfPid;
    private readonly Dictionary<IntPtr, Identity> identities = [];
    private readonly Dictionary<string, string?> descriptions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string? Path, double ReadAt)> targets = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Identity(uint Pid, uint AppPid, long Alternate, string? AppId, bool Authoritative,
        string? Path, string? Name, double ReadAt);

    public WindowEnumerator(uint? selfPid = null)
    {
        this.selfPid = selfPid ?? (uint)Environment.ProcessId;
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A"));
            if (type != null) desktops = Activator.CreateInstance(type) as IVirtualDesktopManager;
        }
        catch (COMException e) { Log.Error("Virtual desktop manager", e); }
    }

    public uint SelfPid => selfPid;
    public bool ResolverAvailable => resolver.Available;
    public int ResolverResult => resolver.CreateResult;
    public bool DesktopsAvailable => desktops != null;

    public string? ExecutableFor(string appId)
    {
        // Apps rewrite their shortcuts after updates, so misses and hits both expire.
        if (targets.TryGetValue(appId, out var hit) && Clock.Now - hit.ReadAt < 60) return hit.Path;
        var path = AppResolver.ExecutableFor(appId);
        targets[appId] = (path, Clock.Now);
        return path;
    }

    public List<AppWindow> Snapshot()
    {
        var handles = new List<IntPtr>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (NativeMethods.IsWindowVisible(hwnd)) handles.Add(hwnd);
            return true;
        }, IntPtr.Zero);

        var now = Clock.Now;
        var windows = new List<AppWindow>();
        var live = new HashSet<IntPtr>();
        foreach (var hwnd in handles)
        {
            var window = Read(hwnd, now);
            if (window == null) continue;
            live.Add(hwnd);
            windows.Add(window);
        }
        foreach (var stale in identities.Keys.Where(k => !live.Contains(k)).ToList()) identities.Remove(stale);
        return windows;
    }

    /// <summary>Raw facts for every visible top-level window, including ones filtered out.</summary>
    public List<string> Inspect()
    {
        var lines = new List<string>();
        var handles = new List<IntPtr>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (NativeMethods.IsWindowVisible(hwnd)) handles.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        foreach (var hwnd in handles)
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == selfPid) continue;
            var className = NativeMethods.ClassName(hwnd);
            if (WindowFilter.IsExcludedClass(className)) continue;
            NativeMethods.GetWindowRect(hwnd, out var rect);
            var (path, packageId) = AppResolver.ProcessIdentity(pid);
            var owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
            NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out int cloak, sizeof(int));
            var deskHr = -1;
            var onDesk = -1;
            if (desktops != null) deskHr = desktops.IsWindowOnCurrentVirtualDesktop(hwnd, out onDesk);
            var layered = NativeMethods.GetLayeredWindowAttributes(hwnd, out _, out var alpha, out var flags) ? $"{alpha}/{flags}" : "-";
            var resolved = resolver.AppIdFor(hwnd, out var detail);
            var kept = Read(hwnd, Clock.Now) != null;
            lines.Add($"  0x{hwnd.ToInt64():X} {(kept ? "kept" : "skipped")} {className} exe={Path.GetFileName(path ?? "?")} {rect.ToPixelRect()} " +
                      $"style=0x{NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_STYLE):X8} ex=0x{NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE):X8} " +
                      $"owner={(owner == IntPtr.Zero ? "-" : $"0x{owner.ToInt64():X}/{NativeMethods.ClassName(owner)}/{(NativeMethods.IsWindowVisible(owner) ? "visible" : "hidden")}")} " +
                      $"cloak={cloak} desktop={onDesk}/0x{deskHr:X8} alpha={layered}");
            lines.Add($"      resolver={resolved ?? "-"} ({detail}) process={resolver.AppIdForProcess(pid) ?? "-"} " +
                      $"window={AppResolver.WindowAppId(hwnd) ?? "-"} package={packageId ?? "-"} name={Describe(path) ?? "-"}");
        }
        return lines;
    }

    private AppWindow? Read(IntPtr hwnd, double now)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || pid == selfPid) return null;

        var ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        var style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_STYLE);
        var appStyle = (ex & NativeMethods.WS_EX_APPWINDOW) != 0;
        var layered = (ex & NativeMethods.WS_EX_LAYERED) != 0;
        var owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
        var root = owner == IntPtr.Zero ? IntPtr.Zero : NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOTOWNER);
        // Some frameworks parent real windows to a hidden owner.
        var owned = root != IntPtr.Zero && root != hwnd && NativeMethods.IsWindowVisible(root) && !appStyle;

        var window = new AppWindow
        {
            Handle = hwnd.ToInt64(),
            ProcessId = pid,
            Visible = true,
            ClassName = NativeMethods.ClassName(hwnd),
            ToolWindow = (ex & NativeMethods.WS_EX_TOOLWINDOW) != 0,
            AppWindowStyle = appStyle,
            Passive = (ex & NativeMethods.WS_EX_NOACTIVATE) != 0 || (layered && (ex & NativeMethods.WS_EX_TRANSPARENT) != 0),
            HasOwner = owned,
            HasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION,
            RootOwner = owned ? root.ToInt64() : 0
        };
        if (!WindowFilter.IsAppWindow(window, selfPid)) return null;
        if (!NativeMethods.GetWindowRect(hwnd, out var rect)) return null;

        var minimized = NativeMethods.IsIconic(hwnd);
        var cloaked = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out int cloak, sizeof(int)) == 0 && cloak != 0;
        var onDesktop = desktops == null || desktops.IsWindowOnCurrentVirtualDesktop(hwnd, out var current) != 0 || current != 0;
        var frame = NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
            out NativeMethods.RECT dwm, 16) == 0 ? dwm.ToPixelRect() : rect.ToPixelRect();
        var transparent = layered && NativeMethods.GetLayeredWindowAttributes(hwnd, out _, out var alpha, out var flags) &&
                          (flags & NativeMethods.LWA_ALPHA) != 0 && alpha == 0;
        var maximized = NativeMethods.IsZoomed(hwnd);

        var identity = owned ? null : IdentityOf(hwnd, pid, window.ClassName, now);
        return window with
        {
            AlternateHandle = identity?.Alternate ?? 0,
            ProcessId = identity?.AppPid ?? pid,
            AppUserModelId = identity?.AppId,
            AppIdAuthoritative = identity?.Authoritative ?? false,
            ExecutablePath = identity?.Path,
            AppName = identity?.Name,
            WindowRect = rect.ToPixelRect(),
            FrameBounds = frame,
            Minimized = minimized,
            Maximized = maximized,
            SquareCorners = maximized || HasSquareCorners(hwnd, style),
            Cloaked = cloaked,
            OnCurrentDesktop = onDesktop,
            Transparent = transparent,
            Title = NativeMethods.WindowTitle(hwnd)
        };
    }

    private static bool HasSquareCorners(IntPtr hwnd, int style)
    {
        const int doNotRound = 1, round = 2, roundSmall = 3;
        const int thickFrame = 0x00040000;
        if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, out int pref, sizeof(int)) == 0)
        {
            if (pref == doNotRound) return true;
            if (pref is round or roundSmall) return false;
        }
        return (style & NativeMethods.WS_CAPTION) != NativeMethods.WS_CAPTION && (style & thickFrame) == 0;
    }

    private Identity IdentityOf(IntPtr hwnd, uint pid, string className, double now)
    {
        if (identities.TryGetValue(hwnd, out var cached) && cached.Pid == pid && now - cached.ReadAt < IdentityLifetime &&
            (cached.Alternate != 0 || className != FrameClass || cached.AppId != null))
            return cached;

        var appPid = pid;
        var core = IntPtr.Zero;
        if (className == FrameClass)
        {
            core = NativeMethods.FindWindowExW(hwnd, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
            if (core != IntPtr.Zero) NativeMethods.GetWindowThreadProcessId(core, out appPid);
        }

        var (path, packageId) = AppResolver.ProcessIdentity(appPid);
        var appId = resolver.AppIdFor(hwnd);
        // For a UWP frame the resolver can answer with the host's own path.
        if (className == FrameClass && appId != null && appId.Contains("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
            appId = core != IntPtr.Zero ? resolver.AppIdFor(core) : null;
        var authoritative = appId != null;
        appId ??= AppResolver.WindowAppId(hwnd) ?? packageId;

        return identities[hwnd] = new Identity(pid, appPid, core.ToInt64(), appId, authoritative, path, Describe(path), now);
    }

    private string? Describe(string? path)
    {
        if (path == null) return null;
        if (descriptions.TryGetValue(path, out var name)) return name;
        try
        {
            name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { name = null; }
        return descriptions[path] = string.IsNullOrEmpty(name) ? null : name;
    }

    public void Dispose()
    {
        resolver.Dispose();
        if (desktops != null) Marshal.ReleaseComObject(desktops);
    }
}
