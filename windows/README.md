# AppHiLite for Windows 11

Native Windows 11 companion to MacAppHiLite. Hold the pointer over a taskbar app icon for half a second and AppHiLite outlines that icon and every matching window on the current virtual desktop, including windows on other monitors. Nothing moves or takes focus.

## Requirements

- Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build from source
- The .NET 8 Desktop Runtime, unless you publish a self-contained build

## Build

From the repository root:

```powershell
dotnet test windows\AppHiLite.sln -c Release
dotnet publish windows\src\AppHiLite.Windows\AppHiLite.Windows.csproj -c Release -r win-x64 --self-contained false -o windows\publish
```

That build needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0). For a single-file copy that does not need a separate runtime:

```powershell
dotnet publish windows\src\AppHiLite.Windows\AppHiLite.Windows.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o windows\publish
```

The app is `windows\publish\AppHiLite.exe`.

## Install and run

1. Copy `AppHiLite.exe` to a folder you control, such as `%LOCALAPPDATA%\AppHiLite`.
2. Start it. AppHiLite appears in the notification area (system tray). It does not add a taskbar button and does not take focus.
3. Open two File Explorer windows and hover the File Explorer taskbar icon. Both outlines should appear together.

To start with Windows, place a shortcut to `AppHiLite.exe` in `shell:startup`.

To uninstall, choose **Quit AppHiLite** from the tray menu and delete the executable. Settings live in `%LOCALAPPDATA%\AppHiLite\settings.json`.

## Using AppHiLite

- **Browse quickly.** After the first highlight, move between taskbar icons to see each app’s windows immediately. Leave the taskbar to clear the outlines. Return within a second to skip the delay.
- **Find covered windows.** The outlines draw above other apps. They ignore clicks and leave the original stacking order intact. Hidden, minimized, cloaked, and other-virtual-desktop windows are excluded. Windows with the same bounds share one outline.
- **Spot apps with no windows.** A faint, steady border around the taskbar icon means there are no matching on-screen windows.
- **Pick a color.** Choose **Highlight Color → Red** or **Blue** from the tray menu. Red is the default. Your choice is saved.
- **Control motion.** The outer glow pulses every 1.3 seconds. Turn off **Settings → Accessibility → Visual effects → Animation effects** for a steady glow, or use **Highlight on Hover** to pause the utility.

Outlines use DWM extended frame bounds so they hug the visible window edge rather than the invisible drop-shadow margin. Per-monitor DPI v2 keeps the stroke aligned on a 3440×1440 ultrawide and on mixed-scale multi-monitor layouts.

## Privacy

AppHiLite uses UI Automation to identify the taskbar button under the pointer and Win32/DWM APIs to read window geometry. It does not take screenshots, record activity, or transmit data.

## License

Copyright © 2026 Plummers' Software LLC. All rights reserved.

This Windows port is part of the MacAppHiLite fork and remains under [license.md](../license.md). Keep the copyright notice and license with your copies.
