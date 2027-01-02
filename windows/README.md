# AppHiLite for Windows 11

An unofficial Windows 11 port of [MacAppHiLite](https://github.com/davepl/MacAppHiLite). Hold the pointer over a taskbar app icon for half a second and AppHiLite outlines that icon and every matching window on the current virtual desktop, including windows on other monitors. Nothing moves or takes focus.

## Quick start

You need Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.SDK.10`).

Double-click `run.cmd` in this folder, or run one of these in PowerShell:

```powershell
.\run.cmd              # Build and start
.\run.cmd -Test        # Run the unit tests and a live self-test, then start
.\run.cmd -Install     # Copy to %LOCALAPPDATA%\Programs\AppHiLite and add a Start menu shortcut
.\run.cmd -Diagnose    # Write a report of what AppHiLite sees
```

AppHiLite lives in the system tray. Windows 11 may tuck new icons behind the **^** arrow. Click the icon to open its menu. It adds no taskbar button and needs no administrator rights.

Open two File Explorer windows and rest the pointer on the File Explorer taskbar icon. Both outlines should appear together.

## Using AppHiLite

- **Browse quickly.** After the first highlight, move between taskbar icons to see each app’s windows immediately. Leave the taskbar to clear the outlines. Return within a second to skip the delay.
- **Find covered windows.** The outlines draw above other apps. They ignore clicks and leave the original stacking order intact. Hidden, minimized, cloaked, and other-virtual-desktop windows are excluded. Windows with the same bounds share one outline.
- **Spot apps with no windows.** A faint, steady border around the taskbar icon means there are no matching on-screen windows.
- **Pick a color.** Choose **Highlight Color → Red** or **Blue** from the tray menu. Red is the default.
- **Control motion.** The outer glow pulses every 1.3 seconds. Choose **Steady Glow (OLED)** for a calmer, dimmer outline. Turning off **Settings → Accessibility → Visual effects → Animation effects** does the same. **Highlight on Hover** pauses the utility.

Your choices are saved in `%LOCALAPPDATA%\AppHiLite\settings.json`.

## Start with Windows and uninstall

To start with Windows, run `.\run.cmd -Install`, open `shell:startup`, and put a shortcut to `%LOCALAPPDATA%\Programs\AppHiLite\AppHiLite.exe` there.

To uninstall, choose **Quit AppHiLite**, then delete `%LOCALAPPDATA%\Programs\AppHiLite`, `%LOCALAPPDATA%\AppHiLite`, and the **AppHiLite** Start menu shortcut.

## Troubleshooting

Hover the icon that misbehaves, then choose **Show Diagnostic Report** in the tray menu. The report lists your displays and scaling, each taskbar button, which windows it matched, your recent hovers, and the raw details of every visible window. It includes app names and executable paths, and leaves out window titles. Unexpected errors go to `%LOCALAPPDATA%\AppHiLite\errors.log`.

`AppHiLite.exe --self-test report.txt` opens a few test windows and checks matching, rendering, and hovering. It moves the pointer briefly when it finds a Windows 11 taskbar.

## How it works

- **Taskbar buttons** come from UI Automation on each taskbar. Their `Appid:` or `Window:` identifier ties a button to its windows.
- **App identity** comes from the same shell resolver the taskbar uses. That interface is undocumented. If that ID doesn't line up with the taskbar, or a Windows update removes the interface, AppHiLite falls back to documented app IDs, the executable behind the app's shortcut, and finally an unambiguous app name.
- **Grouped and ungrouped taskbars** both work. On an ungrouped taskbar, hovering one button outlines every window of that app, as on macOS.
- **Outlines** follow the DWM extended frame bounds in physical pixels under Per-Monitor DPI v2. Stroke width and glow scale with each display’s DPI, and the glow stays on the displays the window touches.
- **Windows 11 thumbnail previews** still appear above the taskbar while you hover.

## Manual build

```powershell
dotnet test windows\AppHiLite.sln -c Release
dotnet publish windows\src\AppHiLite.Windows\AppHiLite.Windows.csproj -c Release -r win-x64 --self-contained false -o windows\publish
```

Use `win-arm64` on Arm PCs. Keep every file in the output folder together. For a copy that runs without .NET installed, add `--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`.

## Privacy

AppHiLite reads taskbar button identifiers and window geometry. It reads window titles only in memory, to match apps whose identity is otherwise unknown. It does not take screenshots, record activity, or transmit data. Diagnostic reports are written locally and only when you ask.

## License

Copyright © 2026 Plummers' Software LLC. All rights reserved.

This is an unofficial port for personal use and is not endorsed by the original author. [license.md](../license.md) applies. Keep the copyright notice and license with your copies, and do not redistribute builds.
