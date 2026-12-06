# OnTopReplicaPlusPlus

A real-time, always-on-top clone of any window you choose. For Windows 10 and 11 (requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

OnTopReplicaPlusPlus is a derivative work of [OnTopReplicaPlus](https://github.com/K1tsune12/OnTopReplicaPlus) by K1tsune12, which is itself a fork of [OnTopReplica](https://github.com/LorenzCK/OnTopReplica) by Lorenz Cuno Klopfenstein. All credit for the original app goes to its author, and for the OnTopReplicaPlus improvements (saved settings, dark theme, quality-of-life fixes) to K1tsune12. This project is not affiliated with or endorsed by either of them.

## What it does
Pick any window and OnTopReplicaPlusPlus shows a live, always-on-top copy of it. Handy for watching a video or a background task while you work.

## Features
- Clone any window and keep it always on top.
- Crop to a region, and save regions for later.
- Auto-resize and lock to any screen corner.
- Adjustable opacity.
- Click-forwarding (interact with the clone) and click-through (use it as an overlay).
- Group-switch mode that cycles through a set of windows.

## Added in OnTopReplicaPlus
- Settings saved automatically and kept between sessions.
- Light and dark theme.
- Optional system tray icon.
- Keeps cloned browser videos playing instead of freezing when you switch windows.
- Cycle saved regions with a hotkey (Ctrl+Shift+R), double-click to jump to the source window.
- Launch on a chosen monitor with /screen=N.
- Full Brazilian Portuguese translation.

## TV mode (added in OnTopReplicaPlusPlus)
Watch a window on a TV connected as an extended display while you keep working on your own screen.

1. Clone the window you want on the TV (usually a browser playing a video).
2. Open the menu and choose **Send to TV…**.
3. Pick the TV display and, optionally, the TV's audio output (remembered per display).
4. Click **Send to TV**. The window loses its borders and fills the whole TV; the clone on your screen
   forwards clicks and mouse wheel to it; the mouse cannot move onto the TV; the application's sound
   plays only on the chosen output.
5. Press **Esc** in the clone or choose **Exit TV mode** to restore the window, its audio and the mouse.

The TV shows the real window at the display's native resolution and refresh rate: Windows drives it
directly, nothing is captured and re-sent, and OnTopReplicaPlusPlus never changes display modes.

Limitations:
- Audio is redirected per application (executable), not per window: every window of that browser plays
  on the TV. Use a separate browser just for the TV. A program that has not produced sound yet is routed
  as soon as it does.
- Audio routing relies on an undocumented Windows interface (the one behind *Settings > Sound > Volume
  mixer*) and may stop working after a Windows update; TV mode then still works without audio routing.
  Routings left behind by a crash are undone on the next start.
- Only clicks and the mouse wheel are forwarded, not the keyboard.
- DRM-protected video (Netflix etc.) may appear black in the clone; the TV itself is unaffected.
- Windows running as administrator cannot be moved by a non-elevated OnTopReplicaPlusPlus.
- Tip: in Windows 11, *Settings > Personalization > Taskbar > Taskbar behaviors > Show my taskbar on all
  displays* (off) keeps the taskbar off the TV.

Planned: sending a whole display to the TV with a live preview. Window previews use DWM thumbnails
(composited by Windows, practically free, in sync with the source); whole-display previews will need
Windows.Graphics.Capture, which costs GPU time proportional to the display's resolution and refresh
rate, adds 1-2 frames of latency, and shows protected content as black.

## Install
Download the latest release from the [Releases page](https://github.com/sinmentis/OnTopReplicaPlusPlus/releases):
- Setup.zip - run the installer.
- portable.zip - extract and run the .exe, no installation needed.

## Build
Requires the .NET 10 SDK.

```
dotnet build src/OnTopReplicaPlusPlus/OnTopReplicaPlusPlus.csproj -c Release
```

Or open `src/OnTopReplicaPlusPlus.sln` in Visual Studio 2022 (17.14+) or later. To produce the files shipped in a release, run `dotnet publish src/OnTopReplicaPlusPlus/OnTopReplicaPlusPlus.csproj -c Release -r win-x64 --self-contained false -o publish`.

## License
Licensed under the [MS-RL](LICENSE), like OnTopReplica and OnTopReplicaPlus. Original work copyright Lorenz Cuno Klopfenstein; see LICENSE. Not affiliated with or endorsed by Lorenz Cuno Klopfenstein or K1tsune12.
