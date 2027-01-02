namespace AppHiLite;

public enum MatchKind { None, WindowHandle, AppId, ExecutablePath, ShellClass, Name }

public sealed record AppMatch(MatchKind Kind, IReadOnlyList<AppWindow> Windows)
{
    public static readonly AppMatch None = new(MatchKind.None, []);
}

public static class AppMatcher
{
    public const string ExplorerAppId = "Microsoft.Windows.Explorer";

    // Hosts that run many unrelated apps from one executable.
    private static readonly HashSet<string> SharedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "ApplicationFrameHost", "mmc", "rundll32", "dllhost", "svchost", "javaw", "java",
        "python", "pythonw", "mshta", "wwahost", "control", "Update"
    };

    /// <param name="item">The hovered button.</param>
    /// <param name="windows">All app windows, including minimized ones.</param>
    /// <param name="siblings">Every button on the same taskbar, used to keep fallbacks off windows another button owns.</param>
    /// <param name="resolvePath">Maps an app ID to the executable it launches, when known.</param>
    public static AppMatch Match(TaskbarItem item, IReadOnlyList<AppWindow> windows,
        IReadOnlyList<TaskbarItem>? siblings = null, Func<string, string?>? resolvePath = null)
    {
        var primary = windows.Where(w => w.RootOwner == 0).ToList();
        var match = MatchPrimary(item, primary, windows, siblings ?? [], resolvePath);
        return match.Windows.Count == 0 ? AppMatch.None : match with { Windows = WithOwned(match.Windows, windows) };
    }

    private static AppMatch MatchPrimary(TaskbarItem item, List<AppWindow> primary, IReadOnlyList<AppWindow> all,
        IReadOnlyList<TaskbarItem> siblings, Func<string, string?>? resolvePath)
    {
        if (item.WindowHandle != 0)
        {
            var hit = FindByHandle(item.WindowHandle, all);
            if (hit == null) return AppMatch.None;
            if (hit.RootOwner != 0) hit = FindByHandle(hit.RootOwner, primary) ?? hit;
            var key = GroupKey(hit);
            return new AppMatch(MatchKind.WindowHandle, primary.Where(w => Same(GroupKey(w), key)).DefaultIfEmpty(hit).ToList());
        }

        var appId = item.AppUserModelId;
        if (!string.IsNullOrEmpty(appId))
        {
            var exact = primary.Where(w => Same(w.AppUserModelId, appId)).ToList();
            if (exact.Count > 0) return new AppMatch(MatchKind.AppId, exact);
        }

        // Windows that another button on this taskbar claims exactly are off limits.
        var claimedIds = siblings.Where(s => s.Key != item.Key && s.AppUserModelId != null)
            .Select(s => s.AppUserModelId!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var claimedHandles = siblings.Where(s => s.Key != item.Key && s.WindowHandle != 0)
            .Select(s => s.WindowHandle).ToHashSet();
        var free = primary.Where(w =>
            (w.AppUserModelId == null || !claimedIds.Contains(w.AppUserModelId)) &&
            !claimedHandles.Contains(w.Handle)).ToList();

        if (!string.IsNullOrEmpty(appId))
        {
            if (Same(appId, ExplorerAppId))
            {
                var explorer = free.Where(w => Same(w.ClassName, "CabinetWClass") || Same(w.ClassName, "ExploreWClass")).ToList();
                return new AppMatch(MatchKind.ShellClass, explorer);
            }

            var path = resolvePath?.Invoke(appId) ?? TaskbarIdentity.PathFromAppId(appId, _ => null);
            if (!string.IsNullOrEmpty(path) && !SharedHosts.Contains(TaskbarIdentity.FileStem(path)))
            {
                var byPath = free.Where(w => Same(w.ExecutablePath, path)).ToList();
                if (byPath.Count > 0) return new AppMatch(MatchKind.ExecutablePath, byPath);
            }

            // Packaged apps: the resolver and the package can disagree on a suffix after ':'.
            var family = Family(appId);
            if (family != null)
            {
                var byFamily = free.Where(w => Same(Family(w.AppUserModelId), family)).ToList();
                if (byFamily.Count > 0 && byFamily.Select(GroupKey).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1)
                    return new AppMatch(MatchKind.AppId, byFamily);
            }
        }

        var electron = TaskbarIdentity.ElectronAppName(appId);
        if (electron != null)
        {
            var byElectron = UniqueGroup(free, w => HasAppName(w, electron));
            if (byElectron != null) return new AppMatch(MatchKind.Name, byElectron);
        }

        // The taskbar and the resolver can disagree about one app's ID. Grok Bot, for example,
        // can run as "electron.app.Grok Bot" while the taskbar files it under its shortcut's ID.
        // When the button itself reports open windows, some unclaimed window must be that app.
        if (!string.IsNullOrEmpty(appId) && TaskbarIdentity.ReportsRunningWindows(item.Name))
        {
            var label = TaskbarIdentity.NameCandidates(item.Name);
            foreach (var candidate in label.Take(2))
            {
                var byName = UniqueGroup(free, w => HasAppName(w, candidate));
                if (byName != null) return new AppMatch(MatchKind.Name, byName);
            }
        }

        // Otherwise an unmatched resolved ID means the app has no windows, so guessing by name
        // is reserved for windows whose ID is unknown.
        var unknown = string.IsNullOrEmpty(appId) ? free : free.Where(w => !w.AppIdAuthoritative).ToList();
        return MatchByName(item.Name, unknown);
    }

    private static bool HasAppName(AppWindow w, string name) =>
        Same(w.AppName, name) || Same(TaskbarIdentity.FileStem(w.ExecutablePath), name) ||
        Same(TaskbarIdentity.ElectronAppName(w.AppUserModelId), name);

    private static List<AppWindow>? UniqueGroup(List<AppWindow> candidates, Func<AppWindow, bool> rule)
    {
        var groups = candidates.Where(rule).Select(GroupKey).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToList();
        return groups.Count == 1 ? candidates.Where(w => Same(GroupKey(w), groups[0])).ToList() : null;
    }

    private static AppMatch MatchByName(string name, List<AppWindow> candidates)
    {
        if (candidates.Count == 0) return AppMatch.None;
        var labels = TaskbarIdentity.NameCandidates(name);
        Func<AppWindow, string, bool>[] rules =
        [
            HasAppName,
            (w, label) => Same(w.Title, label),
            (w, label) => TitleSegments(w.Title).Any(segment => Same(segment, label))
        ];
        foreach (var rule in rules)
        {
            foreach (var label in labels)
            {
                var groups = candidates.Where(w => rule(w, label))
                    .Select(GroupKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                // Only use the displayed name when it identifies a single app, as on macOS.
                if (groups.Count > 1) return AppMatch.None;
                if (groups.Count == 1)
                    return new AppMatch(MatchKind.Name, candidates.Where(w => Same(GroupKey(w), groups[0])).ToList());
            }
        }
        return AppMatch.None;
    }

    private static IEnumerable<string> TitleSegments(string title) =>
        title.Split([" - ", " — ", " – ", " | "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static AppWindow? FindByHandle(long handle, IEnumerable<AppWindow> windows) =>
        windows.FirstOrDefault(w => w.Handle == handle || (w.AlternateHandle != 0 && w.AlternateHandle == handle));

    private static List<AppWindow> WithOwned(IReadOnlyList<AppWindow> matched, IReadOnlyList<AppWindow> all)
    {
        var handles = matched.Select(w => w.Handle).ToHashSet();
        return all.Where(w => handles.Contains(w.Handle) || (w.RootOwner != 0 && handles.Contains(w.RootOwner))).ToList();
    }

    /// <summary>Windows sharing a key belong to one app. Distinct IDs stay apart even inside one process.</summary>
    public static string GroupKey(AppWindow window)
    {
        if (!string.IsNullOrEmpty(window.AppUserModelId)) return "id:" + window.AppUserModelId;
        if (!string.IsNullOrEmpty(window.ExecutablePath) && !SharedHosts.Contains(TaskbarIdentity.FileStem(window.ExecutablePath)))
            return "exe:" + window.ExecutablePath;
        if (Same(window.ClassName, "CabinetWClass")) return "id:" + ExplorerAppId;
        return Same(TaskbarIdentity.FileStem(window.ExecutablePath), "ApplicationFrameHost")
            ? "hwnd:" + window.Handle
            : "pid:" + window.ProcessId;
    }

    private static string? Family(string? appId)
    {
        if (string.IsNullOrEmpty(appId) || !appId.Contains('!')) return null;
        var colon = appId.IndexOf(':');
        return colon > 0 ? appId[..colon] : appId;
    }

    private static bool Same(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
