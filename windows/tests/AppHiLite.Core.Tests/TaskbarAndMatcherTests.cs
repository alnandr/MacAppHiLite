using Xunit;

namespace AppHiLite.Core.Tests;

public class TaskbarAndMatcherTests
{
    [Fact]
    public void ParsesWindows11AutomationIds()
    {
        Assert.Equal("Microsoft.Windows.Explorer", Button("Appid: Microsoft.Windows.Explorer").AppUserModelId);
        Assert.Equal(0x1f114a, Button("Window: 0x1f114a").WindowHandle);
        Assert.Equal(460520, Button("Window: 460520").WindowHandle);
        Assert.Equal("Chrome", Button("Chrome").AppUserModelId);
        Assert.False(TaskbarIdentity.TryParseAutomationId("Window: nope", out _, out _));
        Assert.False(TaskbarIdentity.TryParseAutomationId("Appid: ", out _, out _));
    }

    [Fact]
    public void RecognizesAppButtonsAndIgnoresSystemButtons()
    {
        Assert.True(TaskbarIdentity.IsAppButton(TaskbarIdentity.ButtonClass, "Appid: Chrome"));
        Assert.True(TaskbarIdentity.IsAppButton("FutureClass", "Appid: Chrome"));
        Assert.False(TaskbarIdentity.IsAppButton("ToggleButton", "StartButton"));
        Assert.False(TaskbarIdentity.IsAppButton("SystemTray.NormalButton", "SystemTrayIcon"));
    }

    [Theory]
    [InlineData("File Explorer - 2 running windows pinned", "File Explorer")]
    [InlineData("Notepad - 1 running window", "Notepad")]
    [InlineData("Profile 6 - Edge - 2 running windows", "Profile 6 - Edge")]
    [InlineData("Calculator pinned", "Calculator")]
    [InlineData("Calculator", "Calculator")]
    public void StripsStatusFromLabels(string raw, string expected) =>
        Assert.Equal(expected, TaskbarIdentity.DisplayName(raw));

    [Fact]
    public void KeyIgnoresLabelChanges() =>
        Assert.Equal(Button("Appid: Chrome", "Chrome - 1 running window").Key, Button("Appid: Chrome", "Chrome - 2 running windows").Key);

    [Fact]
    public void MatchesByAppIdWithoutMergingOtherGroupsInTheSameProcess()
    {
        AppWindow[] windows =
        [
            App(1, 10, "Chrome", @"C:\Chrome\chrome.exe"),
            App(2, 10, "chrome", @"C:\Chrome\chrome.exe"),
            App(3, 10, "Chrome._crx_mail", @"C:\Chrome\chrome.exe"),
            App(4, 10, null, null) with { RootOwner = 1 }
        ];
        var match = AppMatcher.Match(Button("Appid: Chrome"), windows);
        Assert.Equal(MatchKind.AppId, match.Kind);
        Assert.Equal([1L, 2, 4], match.Windows.Select(w => w.Handle));
    }

    [Fact]
    public void WindowHandleExpandsToTheSameApp()
    {
        AppWindow[] windows =
        [
            App(0x2a, 20, null, @"C:\Apps\notepad.exe"),
            App(0x2b, 21, null, @"C:\Apps\notepad.exe"),
            App(0x2c, 22, null, @"C:\Apps\other.exe")
        ];
        Assert.Equal(2, AppMatcher.Match(Button("Window: 0x2a"), windows).Windows.Count);
        Assert.Equal(MatchKind.None, AppMatcher.Match(Button("Window: 0x99", "notepad"), windows).Kind);
    }

    [Fact]
    public void FileExplorerFallsBackToItsWindowClass()
    {
        AppWindow[] windows =
        [
            App(1, 5, null, @"C:\Windows\explorer.exe") with { ClassName = "CabinetWClass" },
            App(2, 5, null, @"C:\Windows\explorer.exe") with { ClassName = "CabinetWClass" },
            App(3, 5, null, @"C:\Windows\explorer.exe") with { ClassName = "OperationStatusWindow" }
        ];
        var match = AppMatcher.Match(Button("Appid: Microsoft.Windows.Explorer", "File Explorer - 2 running windows"), windows);
        Assert.Equal([1L, 2], match.Windows.Select(w => w.Handle));
    }

    [Fact]
    public void PathStyleIdsResolveThroughKnownFolders()
    {
        const string id = @"{6D809377-6AF0-444B-8957-A3773F02200E}\Vendor\tool.exe";
        string? Resolve(string appId) => TaskbarIdentity.PathFromAppId(appId, _ => @"C:\Program Files");
        Assert.Equal(@"C:\Program Files\Vendor\tool.exe", Resolve(id));
        Assert.Equal(@"D:\tool.exe", Resolve(@"D:\tool.exe"));
        Assert.Null(Resolve("MSEdge"));

        var match = AppMatcher.Match(Button("Appid: " + id), [App(1, 5, null, @"c:\program files\vendor\tool.exe")], null, Resolve);
        Assert.Equal(MatchKind.ExecutablePath, match.Kind);
    }

    [Fact]
    public void PathFallbackLeavesClaimedWindowsAlone()
    {
        var browser = Button("Appid: Chrome");
        var webApp = Button("Appid: Chrome._crx_mail");
        AppWindow[] windows = [App(1, 5, "Chrome", @"C:\chrome.exe")];
        Assert.Empty(AppMatcher.Match(webApp, windows, [browser, webApp], _ => @"C:\chrome.exe").Windows);
    }

    [Fact]
    public void SharedUwpHostDoesNotMergeApps()
    {
        const string host = @"C:\Windows\System32\ApplicationFrameHost.exe";
        AppWindow[] windows =
        [
            App(1, 7, null, host) with { AlternateHandle = 11 },
            App(2, 7, null, host)
        ];
        Assert.Equal(1, Assert.Single(AppMatcher.Match(Button("Window: 0xb"), windows).Windows).Handle);
    }

    [Fact]
    public void NameFallbackRequiresAUniqueApp()
    {
        var item = Button("", "Test");
        Assert.Single(AppMatcher.Match(item, [App(1, 4, null, @"C:\Apps\Test.exe")]).Windows);
        Assert.Empty(AppMatcher.Match(item, [App(1, 4, "One", @"C:\Apps\Test.exe"), App(2, 5, "Two", @"C:\Other\Test.exe")]).Windows);

        var titled = App(3, 6, null, @"C:\Apps\code.exe") with { Title = "main.cs - Visual Studio Code" };
        Assert.Equal(MatchKind.Name, AppMatcher.Match(Button("", "Visual Studio Code - 1 running window"), [titled]).Kind);
        Assert.Empty(AppMatcher.Match(Button("", "Studio"), [titled]).Windows);
    }

    [Fact]
    public void ResolvedIdsAreTrustedOverNames()
    {
        var item = Button("Appid: Pinned.App", "Notes pinned");
        var other = Button("Appid: Other");
        AppWindow[] windows =
        [
            App(1, 4, "Other", @"C:\other.exe") with { AppIdAuthoritative = true },
            App(2, 5, "Something", @"C:\Notes.exe") with { AppIdAuthoritative = true }
        ];
        Assert.Empty(AppMatcher.Match(item, windows, [item, other]).Windows);
    }

    [Theory]
    [InlineData("com.anysphere.sand", "electron.app.Grok Bot", "Grok Bot - 1 running window pinned")]
    [InlineData("electron.app.Grok Bot", "com.anysphere.sand", "Grok Bot - 1 running window")]
    [InlineData("com.anysphere.sand", "electron.app.Grok Bot", "Grok Bot - 1 ausgeführtes Fenster")]
    public void RunningButtonSurvivesMismatchedIds(string buttonId, string windowId, string label)
    {
        var item = Button("Appid: " + buttonId, label);
        var other = Button("Appid: Other", "Other - 1 running window");
        AppWindow[] windows =
        [
            App(1, 4, "Other", @"C:\other.exe") with { AppIdAuthoritative = true },
            App(2, 5, windowId, @"C:\Apps\Grok Bot\Grok Bot.exe") with { AppIdAuthoritative = true }
        ];
        var match = AppMatcher.Match(item, windows, [item, other], _ => null);
        Assert.Equal(2, Assert.Single(match.Windows).Handle);
    }

    [Fact]
    public void RunningFallbackStaysOffClaimedAndAmbiguousWindows()
    {
        var item = Button("Appid: Chrome.Profile2", "Chrome - 1 running window");
        var other = Button("Appid: Chrome", "Chrome - 1 running window");
        var claimed = App(1, 4, "Chrome", @"C:\chrome.exe") with { AppIdAuthoritative = true };
        Assert.Empty(AppMatcher.Match(item, [claimed], [item, other], _ => null).Windows);

        AppWindow[] two = [claimed, claimed with { Handle = 2, AppUserModelId = "Chrome.B" }];
        Assert.Empty(AppMatcher.Match(item, two, [item], _ => null).Windows);
    }

    [Fact]
    public void FindsTheTaskbarUnderThePointer()
    {
        PixelRect[] bars = [PixelRect.FromSize(0, 1392, 3440, 48), PixelRect.FromSize(3440, 1212, 1920, 48)];
        Assert.Equal(0, Geometry.TaskbarAt(1720, 1439, bars));
        Assert.Equal(1, Geometry.TaskbarAt(4000, 1230, bars));
        Assert.Equal(-1, Geometry.TaskbarAt(1720, 700, bars));
    }

    [Theory]
    [InlineData(44, 48, 96u)]
    [InlineData(66, 72, 144u)]
    [InlineData(88, 96, 192u)]
    public void IconFrameIsCenteredInTheButton(int w, int h, uint dpi)
    {
        var button = PixelRect.FromSize(800, 1000, w, h);
        var icon = Geometry.IconFrame(button, dpi);
        Assert.Equal(DpiMath.DipToPx(40, dpi), icon.Width);
        Assert.Equal(icon.Width, icon.Height);
        Assert.True(button.Contains(icon));
        Assert.Equal(button.MidX, icon.MidX);
    }

    [Fact]
    public void LabelledButtonsGetAWideFrame()
    {
        var button = PixelRect.FromSize(800, 1392, 180, 48);
        var icon = Geometry.IconFrame(button);
        Assert.True(button.Contains(icon));
        Assert.True(icon.Width > 160);
    }

    private static TaskbarItem Button(string id, string name = "App") =>
        TaskbarItem.Create(name, id, TaskbarIdentity.ButtonClass, PixelRect.FromSize(800, 1392, 44, 48));

    private static AppWindow App(long handle, uint pid, string? id, string? exe) => new()
    {
        Handle = handle,
        ProcessId = pid,
        Visible = true,
        AppUserModelId = id,
        ExecutablePath = exe,
        FrameBounds = PixelRect.FromSize((int)handle * 10, 40, 500, 300)
    };
}
