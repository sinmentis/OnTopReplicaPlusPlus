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
Watch a window on a TV connected as an extended display while you keep working on your own screen,
and control it from your own screen without the TV ever showing your pointer.

OnTopReplicaPlusPlus starts in the notification area (system tray). Click its icon to open the
**TV remote**:

1. Pick the window to send (usually a browser playing a video), the TV display and, optionally, the
   TV's sound output (remembered per display).
2. Click **Send to TV**. The window loses its borders and fills the whole TV, and that program's sound
   plays only on the chosen output.
3. The remote now shows a live picture of the whole TV. Move the mouse into the picture to control the
   TV: click, double-click, scroll and type as usual (tabs, buttons and keyboard shortcuts all work).
   Move it out of the picture to get your own screen back. No pointer is ever drawn on the TV, and the
   real mouse cannot wander onto it.
4. Click **Stop** (or *Stop sending to TV* in the tray menu) to restore the window, its sound and the
   mouse. Closing the window or disconnecting the TV stops automatically.

The classic always-on-top clone window is still available from the tray menu (*Classic clone window*)
or by starting OnTopReplicaPlusPlus with command-line options. Changing the language in its settings
applies immediately everywhere, without a restart.

The TV shows the real window at the display's native resolution and refresh rate: Windows drives it
directly, nothing is captured and re-sent, and OnTopReplicaPlusPlus never changes display modes.

Limitations:
- Sound is switched per program (executable), not per window: every window of that browser plays on
  the TV. Use a separate browser just for the TV. A program that has not produced sound yet is routed
  as soon as it does.
- Sound switching relies on an undocumented Windows interface (the one behind *Settings > Sound >
  Volume mixer*) and may stop working after a Windows update; TV mode then still works without it.
  Switches left behind by a crash are undone on the next start.
- While you control the TV, the real pointer briefly moves onto the TV for each click; it is hidden
  there, but pointers drawn by the page itself (custom CSS cursors) may still appear.
- DRM-protected video (Netflix etc.) may appear black in the remote's picture; the TV itself is
  unaffected.
- Windows running as administrator cannot be moved or controlled by a non-elevated
  OnTopReplicaPlusPlus.
- Tip: in Windows 11, *Settings > Personalization > Taskbar > Taskbar behaviors > Show my taskbar on all
  displays* (off) keeps the taskbar off the TV.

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
