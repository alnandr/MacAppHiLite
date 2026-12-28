<img align="right" width="108" alt="AppHiLite icon" src="docs/app-icon.png">

# MacAppHiLite

Find an app’s windows on a crowded desktop. Hold the pointer over its Dock icon for half a second and AppHiLite outlines the icon and every matching window on the current desktop, including those on other monitors. Nothing moves or takes focus.

**[Download Beta 0.9 for macOS](https://github.com/davepl/MacAppHiLite/releases/download/v0.9-beta/MacAppHiLite-0.9-beta.zip)** · macOS 13 or later · Apple silicon and Intel

This repository is a fork of [davepl/MacAppHiLite](https://github.com/davepl/MacAppHiLite). The macOS app remains the upstream project. This fork adds display handling for a 34″ 3440×1440 ultrawide OLED and a native Windows 11 tray app with the same hover-to-highlight behavior. Upstream copyright and [license.md](license.md) stay in force.

## Install

1. Download **MacAppHiLite-0.9-beta.zip** from [Releases](https://github.com/davepl/MacAppHiLite/releases/tag/v0.9-beta). The app is signed with Developer ID and notarized by Apple.
2. Open the ZIP, move **AppHiLite** to **Applications**, and launch it from there. If you installed the earlier DMG, quit the old copy and replace it.
3. Choose **Open System Settings**. In **Privacy & Security → Accessibility**, enable **AppHiLite**. If you dismissed the prompt, choose **Enable Accessibility…** from the overlapping-windows icon in the menu bar.
4. Open two Finder windows and hover over Finder in the Dock. Both outlines should appear together.

AppHiLite runs in the menu bar. It doesn’t add an icon to the Dock or start automatically at login. To uninstall, choose **Quit AppHiLite** in the menu bar and move the app to the Trash. You can also remove its entry from Accessibility.

## Using AppHiLite

- **Browse quickly.** After the first highlight, move between icons to see each app’s windows immediately. Leave the Dock to clear the outlines. Return within a second to skip the delay.
- **Find covered windows.** The outlines draw above other apps. They ignore clicks and leave the original stacking order intact. Hidden, minimized and other-Space windows are excluded. Windows with the same bounds share one outline.
- **Spot apps with no windows.** A faint, steady border around the icon means there are no matching on-screen windows.
- **Pick a color.** Choose **Highlight Color → Red** or **Blue** from the menu bar. Red is the default. Your choice is saved.
- **Control motion.** The outer glow pulses every 1.3 seconds. Turn on **System Settings → Accessibility → Display → Reduce Motion** for a steady glow, or use **Highlight on Hover** in the menu bar to pause the utility. The steady glow is slightly dimmer so a static outline is less likely to linger on an OLED panel.
- **Ultrawide and mixed-scale displays.** Outlines follow WindowServer bounds on a 3440×1440 panel at native 1x or scaled HiDPI, pick the backing scale of the display that owns the window, and snap strokes to that pixel grid. Overlay colors stay in sRGB so HDR does not blow out the red or blue edge.

## Privacy and limitations

Accessibility lets AppHiLite identify the Dock item under the pointer. It matches the app to on-screen window positions using macOS window metadata. It does not take screenshots, read window titles, record activity, or transmit data. It does not need Screen Recording permission.

The icon outline approximates a rounded square. Apps with unusual icon shapes or nonstandard window levels may look different. If **Enable Accessibility…** remains in the menu with the switch on, quit older copies, remove the old entry with the minus button, and add the copy in Applications with the plus button.

## Build

The Xcode project, app icon and license are included. For a private build, open `AppHiLite.xcodeproj` and select your Apple Development team under **Signing & Capabilities**. The default team is the publisher’s. If you regenerate the project with XcodeGen, update `project.yml` first.

With Xcode installed in Applications, use `make` to build, `make run` to launch the local build and `make test` for the XCTest suite (macOS 14 or later). Quit any running copy before replacing it. Use a consistent signing identity across builds to preserve Accessibility access. Development and public builds have separate bundle identifiers. Hosted GitHub macOS runners were not assigned for this fork, so run `make test` on a Mac.

Publisher packaging instructions are in [docs/releasing.md](docs/releasing.md).

## Windows 11

A native Windows 11 implementation lives in [`windows/`](windows/README.md). It runs in the system tray, watches taskbar icon hover through UI Automation, and draws click-through outlines using DWM extended frame bounds and Per-Monitor DPI v2.

```powershell
dotnet test windows\AppHiLite.sln -c Release
dotnet publish windows\src\AppHiLite.Windows\AppHiLite.Windows.csproj -c Release -r win-x64 --self-contained false -o windows\publish
```

See [windows/README.md](windows/README.md) for install and usage. Runtime hover, tray, and multi-monitor outline behavior still need a check on Windows 11 hardware, including a 3440×1440 ultrawide.

## License

Copyright © 2026 Plummers' Software LLC. All rights reserved.

Personal, noncommercial use and private builds are permitted under [license.md](license.md). Commercial use and redistribution require written permission, subject to the exceptions in the license. Share the official release link with others.
