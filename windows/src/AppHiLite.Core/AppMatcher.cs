namespace AppHiLite;

public static class AppMatcher
{
    public static IReadOnlyList<AppWindow> Match(TaskbarItem item, IReadOnlyList<AppWindow> windows)
    {
        if (item.WindowHandle != 0)
        {
            var hit = windows.FirstOrDefault(window => window.Handle == item.WindowHandle);
            if (hit != null) return SameApp(hit, windows);
        }

        if (!string.IsNullOrEmpty(item.AppUserModelId))
        {
            var byId = windows.Where(window => IdsEqual(window.AppUserModelId, item.AppUserModelId)).ToList();
            if (byId.Count > 0) return Expand(byId, windows);
        }

        var label = TaskbarIdentity.DisplayName(item.Name);
        if (label.Length == 0) return [];

        var byName = windows.Where(window => NameMatches(window, label)).ToList();
        if (byName.Count == 0) return [];

        var groups = byName
            .GroupBy(IdentityKey, StringComparer.OrdinalIgnoreCase)
            .ToList();
        // Only use the displayed name when it identifies a single app, matching macOS.
        return groups.Count == 1 ? Expand(groups[0].ToList(), windows) : [];
    }

    private static IReadOnlyList<AppWindow> SameApp(AppWindow seed, IReadOnlyList<AppWindow> windows)
    {
        return Expand([seed], windows);
    }

    private static IReadOnlyList<AppWindow> Expand(IReadOnlyList<AppWindow> seeds, IReadOnlyList<AppWindow> windows)
    {
        var ids = seeds.Select(window => window.AppUserModelId)
            .Where(id => !string.IsNullOrEmpty(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var paths = seeds.Select(window => window.ExecutablePath)
            .Where(path => !string.IsNullOrEmpty(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pids = seeds.Select(window => window.ProcessId).ToHashSet();

        return windows.Where(window =>
            pids.Contains(window.ProcessId) ||
            (!string.IsNullOrEmpty(window.AppUserModelId) && ids.Contains(window.AppUserModelId)) ||
            (!string.IsNullOrEmpty(window.ExecutablePath) && paths.Contains(window.ExecutablePath)))
            .ToList();
    }

    private static bool NameMatches(AppWindow window, string label)
    {
        if (window.Title.Contains(label, StringComparison.OrdinalIgnoreCase)) return true;
        var exe = Path.GetFileNameWithoutExtension(window.ExecutablePath ?? "");
        if (exe.Equals(label, StringComparison.OrdinalIgnoreCase)) return true;
        if (!string.IsNullOrEmpty(window.AppUserModelId) &&
            window.AppUserModelId.Contains(label, StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private static string IdentityKey(AppWindow window) =>
        window.AppUserModelId
        ?? window.ExecutablePath
        ?? window.ProcessId.ToString();

    private static bool IdsEqual(string? left, string? right) =>
        !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) &&
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
