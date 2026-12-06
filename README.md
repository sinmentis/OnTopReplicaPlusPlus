# OnTopReplicaPlusPlus

Show any window somewhere else while you keep working: full screen on a TV connected as an extended
display (with its sound, controlled from your own screen), or in a small always-on-top window on your
own screen. For Windows 10 and 11 (requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

OnTopReplicaPlusPlus is a derivative work of [OnTopReplicaPlus](https://github.com/K1tsune12/OnTopReplicaPlus) by K1tsune12, which is itself a fork of [OnTopReplica](https://github.com/LorenzCK/OnTopReplica) by Lorenz Cuno Klopfenstein. All credit for the original app goes to its author, and for the OnTopReplicaPlus improvements (saved settings, dark theme, quality-of-life fixes) to K1tsune12. This project is not affiliated with or endorsed by either of them.

## Using it
OnTopReplicaPlusPlus runs from the notification area (system tray) and has a single window. Click the
tray icon to open it, pick a window from the list (type in the search box to filter it; the list
updates by itself as windows open and close) and click one of the two cards to choose where to show it:

- **Another screen** – a TV, projector or monitor; see *TV mode* below. Pick the screen and its sound
  output under the card. The lists follow screens and audio devices as they are plugged in or removed.
- **Small window** – a live copy of the window in a small borderless window that
  stays on top of everything (picture-in-picture).
  - Drag the picture to move it, drag its edges to resize it, double-click it to jump to the window
    and right-click it for the menu.
  - Hovering shows a toolbar with the window's title (kept up to date), a pin to turn always-on-top
    on or off, the **⋯** menu and a close button.
  - **Select area…** (in the **⋯** menu) crops the picture: drag over the part you want to keep;
    Esc cancels. **Show whole window** undoes it.
  - Ctrl+click several windows in the list before opening the small window and they take turns:
    the small window always shows the one you used least recently.
  - Browser videos keep playing in the small window when you switch to another window.

Click **Stop** in the window or in the tray menu to end either mode. The **⋯** menu also has:
- **Opacity** of the window while showing a TV picture or the small window.
- **Settings…** – interface language and light/dark theme (both apply immediately), and two global
  shortcuts: show/hide the window (default Ctrl+Shift+O) and put the current window into the small
  window (default Ctrl+Shift+C).
- **About…** and **Exit**.

Starting OnTopReplicaPlusPlus again while it is running just brings up its window.

## TV mode (added in OnTopReplicaPlusPlus)
Watch a window on a TV connected as an extended display while you keep working on your own screen,
and control it from your own screen without the TV ever showing your pointer.

Open OnTopReplicaPlusPlus from the notification area (system tray):

1. Pick the window to send (usually a browser playing a video), click the **Another screen** card and
   pick the TV and, optionally, its sound output (remembered per screen).
2. Click **Show on that screen**. The window loses its borders and fills the whole TV, and that
   program's sound plays only on the chosen output.
3. OnTopReplicaPlusPlus now shows a live picture of the whole TV. Move the mouse into the picture to control the
   TV: click, double-click, scroll and type as usual (tabs, buttons and keyboard shortcuts all work).
   Move it out of the picture to get your own screen back. No pointer is ever drawn on the TV, and the
   real mouse cannot wander onto it.
4. Click **Stop** (in the window or the tray menu) to restore the window, its sound and the
   mouse. Closing the window or disconnecting the TV stops automatically.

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
- DRM-protected video (Netflix etc.) may appear black in the live picture; the TV itself is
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

Or open `src/OnTopReplicaPlusPlus.sln` in Visual Studio 2022 (17.14+) or later. To produce the files shipped in a release, run `dotnet publish src/OnTopReplicaPlusPlus/OnTopReplicaPlusPlus.csproj -c Release -o publish`: it produces one framework-dependent, ReadyToRun-precompiled `OnTopReplicaPlusPlus.exe` (translations included) next to LICENSE and CREDITS.

Implementation notes: Win32 calls use source-generated `[LibraryImport]` P/Invoke; window, screen and
audio-device changes are picked up through WinEvent hooks, `SystemEvents.DisplaySettingsChanged` and
`IMMNotificationClient` instead of polling timers. Windows Forms does not support trimming or Native AOT,
so releases are a single framework-dependent ReadyToRun exe that needs the .NET 10 Desktop Runtime.

## License
Licensed under the [MS-RL](LICENSE), like OnTopReplica and OnTopReplicaPlus. Original work copyright Lorenz Cuno Klopfenstein; see LICENSE. Not affiliated with or endorsed by Lorenz Cuno Klopfenstein or K1tsune12.
