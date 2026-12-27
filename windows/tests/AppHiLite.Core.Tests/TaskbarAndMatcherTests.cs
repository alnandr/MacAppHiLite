using AppHiLite;
using Xunit;

namespace AppHiLite.Core.Tests;

public class TaskbarAndMatcherTests
{
    [Fact]
    public void ParsesWindows11AutomationIds()
    {
        Assert.True(TaskbarIdentity.TryParseAutomationId("Appid: Microsoft.Windows.Explorer", out var explorer, out var hwnd));
        Assert.Equal("Microsoft.Windows.Explorer", explorer);
        Assert.Equal(0, hwnd);

        Assert.True(TaskbarIdentity.TryParseAutomationId("Window: 0x1f114a", out var aumid, out hwnd));
        Assert.Null(aumid);
        Assert.Equal(0x1f114a, hwnd);
    }

    [Fact]
    public void RecognizesAppButtonsAndIgnoresSystemButtons()
    {
        Assert.True(TaskbarIdentity.IsAppButton("Taskbar.TaskListButtonAutomationPeer",
            "Appid: Chrome", "Google Chrome - 2 running windows"));
        Assert.False(TaskbarIdentity.IsAppButton("ToggleButton", "StartButton", "Start"));
        Assert.True(TaskbarIdentity.IsSystemButton("SearchButton", "Search"));
        Assert.Equal("File Explorer", TaskbarIdentity.DisplayName("File Explorer - 2 running windows pinned"));
        Assert.Equal("Notepad", TaskbarIdentity.DisplayName("Notepad - 1 running window"));
    }

    [Fact]
    public void MatchesByAumidAndExpandsSiblingWindows()
    {
        var item = new TaskbarItem
        {
            Name = "Google Chrome - 2 running windows",
            AutomationId = "Appid: Chrome",
            AppUserModelId = "Chrome",
            Frame = PixelRect.FromSize(800, 1392, 44, 48)
        };
        var windows = new[]
        {
            App(1, 10, "Chrome", @"C:\Chrome\chrome.exe", 100),
            App(2, 11, "Chrome", @"C:\Chrome\chrome.exe", 900),
            App(3, 12, "Microsoft.Windows.Explorer", @"C:\Windows\explorer.exe", 200)
        };
        var matched = AppMatcher.Match(item, windows);
        Assert.Equal(new long[] { 1, 2 }, matched.Select(window => window.Handle));
    }

    [Fact]
    public void MatchesByWindowHandleThenAppIdentity()
    {
        var item = new TaskbarItem
        {
            Name = "Untitled - Notepad - 1 running window",
            AutomationId = "Window: 0x2a",
            WindowHandle = 0x2a,
            Frame = PixelRect.FromSize(100, 1392, 44, 48)
        };
        var windows = new[]
        {
            App(0x2a, 20, null, @"C:\Windows\notepad.exe", 40),
            App(0x2b, 20, null, @"C:\Windows\notepad.exe", 400)
        };
        Assert.Equal(2, AppMatcher.Match(item, windows).Count);
    }

    [Fact]
    public void NameFallbackRequiresAUniqueApp()
    {
        var item = new TaskbarItem { Name = "Test", Frame = PixelRect.FromSize(0, 0, 44, 48) };
        var unique = new[] { App(1, 4, null, @"C:\Apps\Test.exe", 10) };
        Assert.Single(AppMatcher.Match(item, unique));

        var ambiguous = new[]
        {
            App(1, 4, "One", @"C:\Apps\Test.exe", 10),
            App(2, 5, "Two", @"C:\Other\Test.exe", 80)
        };
        Assert.Empty(AppMatcher.Match(item, ambiguous));
    }

    [Fact]
    public void NearTaskbarCoversUltrawideAndSecondaryBars()
    {
        var monitors = new[] { PixelRect.FromSize(0, 0, 3440, 1440), PixelRect.FromSize(3440, 180, 1920, 1080) };
        var taskbars = new[] { PixelRect.FromSize(0, 1392, 3440, 48), PixelRect.FromSize(3440, 1212, 1920, 48) };
        Assert.True(Geometry.NearTaskbar(1720, 1410, taskbars, monitors, autoHide: false));
        Assert.True(Geometry.NearTaskbar(4000, 1230, taskbars, monitors, autoHide: false));
        Assert.False(Geometry.NearTaskbar(1720, 700, taskbars, monitors, autoHide: false));
        Assert.True(Geometry.NearTaskbar(100, 1438, [], monitors, autoHide: true));
    }

    [Fact]
    public void IconFrameSitsInsideTaskbarButton()
    {
        var button = PixelRect.FromSize(800, 1392, 44, 48);
        var icon = Geometry.IconFrame(button);
        Assert.True(icon.Width == icon.Height);
        Assert.True(icon.Left >= button.Left && icon.Right <= button.Right);
        Assert.True(icon.Top >= button.Top && icon.Bottom <= button.Bottom);
    }

    private static AppWindow App(long handle, uint pid, string? aumid, string exe, int x) => new()
    {
        Handle = handle,
        ProcessId = pid,
        Visible = true,
        AppUserModelId = aumid,
        ExecutablePath = exe,
        Title = Path.GetFileNameWithoutExtension(exe),
        FrameBounds = PixelRect.FromSize(x, 40, 500, 300)
    };
}
