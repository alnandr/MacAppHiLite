using System.Globalization;
using System.Text.RegularExpressions;

namespace AppHiLite;

public sealed class TaskbarItem
{
    public string Name { get; init; } = "";
    public string AutomationId { get; init; } = "";
    public string ClassName { get; init; } = "";
    public PixelRect Frame { get; init; }
    public string? AppUserModelId { get; init; }
    public long WindowHandle { get; init; }

    public PixelRect IconFrame => Geometry.IconFrame(Frame);
}

public static partial class TaskbarIdentity
{
    private static readonly HashSet<string> SystemIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartButton", "SearchButton", "TaskViewButton", "WidgetsButton",
        "ShowDesktop", "SystemTrayIcon", "NotifyItemIcon"
    };

    public static bool IsAppButton(string? className, string? automationId, string? name)
    {
        if (IsSystemButton(automationId, name)) return false;
        if (string.Equals(className, "Taskbar.TaskListButtonAutomationPeer", StringComparison.OrdinalIgnoreCase))
            return true;
        if (TryParseAutomationId(automationId, out _, out _)) return true;
        return false;
    }

    public static bool IsSystemButton(string? automationId, string? name)
    {
        if (!string.IsNullOrEmpty(automationId) && SystemIds.Contains(automationId)) return true;
        if (string.Equals(name, "Start", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(name, "Search", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(name, "Task view", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(name, "Widgets", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool TryParseAutomationId(string? automationId, out string? aumid, out long hwnd)
    {
        aumid = null;
        hwnd = 0;
        if (string.IsNullOrWhiteSpace(automationId)) return false;
        var id = automationId.Trim();
        if (id.StartsWith("Appid:", StringComparison.OrdinalIgnoreCase))
        {
            aumid = id[6..].Trim();
            return aumid.Length > 0;
        }
        if (id.StartsWith("Window:", StringComparison.OrdinalIgnoreCase))
        {
            var token = id[7..].Trim();
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) token = token[2..];
            return long.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hwnd) && hwnd != 0;
        }
        return false;
    }

    /// <summary>
    /// English Windows appends " - N running windows" and "pinned". Other
    /// languages keep the app name first, so take the leading segment.
    /// </summary>
    public static string DisplayName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var trimmed = RunningSuffix().Replace(name.Trim(), "");
        trimmed = PinnedSuffix().Replace(trimmed, "");
        var dash = trimmed.IndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 ? trimmed[..dash].Trim() : trimmed.Trim();
    }

    [GeneratedRegex(@"\s+-\s+\d+\s+running windows?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunningSuffix();

    [GeneratedRegex(@"\s+pinned$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PinnedSuffix();
}
