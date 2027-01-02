using System.Globalization;
using System.Text.RegularExpressions;

namespace AppHiLite;

public sealed record TaskbarItem
{
    public string Name { get; init; } = "";
    public string AutomationId { get; init; } = "";
    public string ClassName { get; init; } = "";
    public PixelRect Frame { get; init; }
    public string? AppUserModelId { get; init; }
    public long WindowHandle { get; init; }

    /// <summary>Stable across label changes such as "1 running window" becoming "2 running windows".</summary>
    public string Key => AutomationId.Length > 0 ? AutomationId : Name;

    public static TaskbarItem Create(string? name, string? automationId, string? className, PixelRect frame)
    {
        TaskbarIdentity.TryParseAutomationId(automationId, out var aumid, out var hwnd);
        // Older builds expose the bare app ID.
        if (aumid == null && hwnd == 0 && !string.IsNullOrWhiteSpace(automationId) &&
            TaskbarIdentity.IsTaskListClass(className))
            aumid = automationId.Trim();
        return new TaskbarItem
        {
            Name = name ?? "",
            AutomationId = automationId ?? "",
            ClassName = className ?? "",
            Frame = frame,
            AppUserModelId = aumid,
            WindowHandle = hwnd
        };
    }
}

public static partial class TaskbarIdentity
{
    public const string ButtonClass = "Taskbar.TaskListButtonAutomationPeer";

    private static readonly HashSet<string> SystemIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartButton", "SearchButton", "TaskViewButton", "WidgetsButton",
        "ShowDesktopStack", "ShowDesktop", "SystemTrayIcon", "NotifyItemIcon", "OverflowButton"
    };

    public static bool IsTaskListClass(string? className) =>
        string.Equals(className, ButtonClass, StringComparison.OrdinalIgnoreCase);

    public static bool IsAppButton(string? className, string? automationId)
    {
        if (!string.IsNullOrEmpty(automationId) && SystemIds.Contains(automationId)) return false;
        return IsTaskListClass(className) || TryParseAutomationId(automationId, out _, out _);
    }

    public static bool TryParseAutomationId(string? automationId, out string? aumid, out long hwnd)
    {
        aumid = null;
        hwnd = 0;
        if (string.IsNullOrWhiteSpace(automationId)) return false;
        var id = automationId.Trim();
        if (id.StartsWith("Appid:", StringComparison.OrdinalIgnoreCase))
        {
            var value = id[6..].Trim();
            if (value.Length == 0) return false;
            aumid = value;
            return true;
        }
        if (id.StartsWith("Window:", StringComparison.OrdinalIgnoreCase))
        {
            var token = id[7..].Trim();
            var parsed = token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? long.TryParse(token[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out hwnd)
                : long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out hwnd);
            if (parsed && hwnd != 0) return true;
            hwnd = 0;
        }
        return false;
    }

    /// <summary>"Profile 6 - Edge - 2 running windows pinned" becomes "Profile 6 - Edge".</summary>
    public static string DisplayName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var text = name.Trim();
        var match = RunningSuffix().Match(text);
        if (match.Success) return text[..match.Index].Trim();
        return PinnedSuffix().Replace(text, "").Trim();
    }

    /// <summary>
    /// True when the label says the app has open windows ("Grok Bot - 1 running window").
    /// Other languages keep the same " - N ..." shape.
    /// </summary>
    public static bool ReportsRunningWindows(string? name) =>
        !string.IsNullOrEmpty(name) && (RunningSuffix().IsMatch(name) || CountSuffix().IsMatch(name));

    /// <summary>Electron apps that set no ID of their own are grouped as "electron.app.&lt;Name&gt;".</summary>
    public static string? ElectronAppName(string? appId)
    {
        const string prefix = "electron.app.";
        return appId != null && appId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && appId.Length > prefix.Length
            ? appId[prefix.Length..].Trim() : null;
    }

    /// <summary>Candidate app names inside a label, most specific first.</summary>
    public static IReadOnlyList<string> NameCandidates(string? name)
    {
        var display = DisplayName(name);
        if (display.Length == 0) return [];
        var candidates = new List<string> { display };
        var parts = display.Split([" - ", " — ", " – "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
        {
            // Localized builds keep the count in the last segment.
            candidates.Add(string.Join(" - ", parts[..^1]));
            candidates.Add(parts[0]);
            candidates.Add(parts[^1]);
        }
        return candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Expands a path-style app ID such as "{GUID}\Vendor\app.exe".</summary>
    public static string? PathFromAppId(string? appId, Func<Guid, string?> knownFolder)
    {
        if (string.IsNullOrWhiteSpace(appId) || !appId.Contains('\\')) return null;
        if (appId[0] == '{')
        {
            var end = appId.IndexOf('}');
            if (end < 0 || !Guid.TryParse(appId[..(end + 1)], out var folder)) return null;
            var root = knownFolder(folder);
            return string.IsNullOrEmpty(root) ? null : root.TrimEnd('\\') + "\\" + appId[(end + 1)..].TrimStart('\\');
        }
        return appId.Length > 2 && (appId[1] == ':' || appId.StartsWith(@"\\")) ? appId : null;
    }

    public static string FileStem(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var file = path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
        var dot = file.LastIndexOf('.');
        return dot > 0 ? file[..dot] : file;
    }

    [GeneratedRegex(@"\s+[-—–]\s+\d+\s+running windows?\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunningSuffix();

    [GeneratedRegex(@"\s+[-—–]\s+\d+\s+[^\d]+$", RegexOptions.CultureInvariant)]
    private static partial Regex CountSuffix();

    [GeneratedRegex(@"\s+pinned$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PinnedSuffix();
}
