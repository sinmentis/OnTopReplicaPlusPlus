# OnTopReplicaPlusPlus – send any window to a second screen or TV, or keep it on top

![OnTopReplicaPlusPlus: any window on another screen with its own sound, or in an always-on-top picture-in-picture window](docs/images/social-preview.png)

[![License: MS-RL](https://img.shields.io/badge/license-MS--RL-blue)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
[![Download](https://img.shields.io/badge/download-releases-2ea44f)](https://github.com/sinmentis/OnTopReplicaPlusPlus/releases)

**OnTopReplicaPlusPlus** is a free, open-source Windows app that shows any window somewhere else while
you keep working:

- **On another screen** – play a browser video full screen on a **TV, projector or second monitor**
  connected over HDMI, **with that program's sound on the TV only**, and control it with your mouse from
  a live picture on your own screen. The TV never shows your pointer or your other windows.
- **In a small window** – a live, borderless, **always-on-top picture-in-picture** copy of any window
  (not just videos): a meeting, a livestream, a build or download progress bar, a chat. Crop it to one
  area, or let it rotate between several windows.

For Windows 10 and 11 (requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).

<p align="center"><img src="docs/images/main-window.png" width="356" alt="OnTopReplicaPlusPlus main window: pick a window, then choose Another screen or Small window"></p>

## Features
- Extended-display "TV mode": borderless full screen on the chosen screen at its native resolution, no
  screen capture or re-encoding, restored exactly when you stop.
- Per-app audio routing: only the chosen program plays on the TV's HDMI audio (or any other output);
  everything else stays on your speakers or headset.
- Remote control from a live replica: click, double-click, scroll and type into the TV window without
  moving your real pointer onto the TV; the mouse is kept off the TV while it plays.
- Always-on-top picture-in-picture for any window, with opacity, region cropping and multi-window rotation.
- Built on the Windows DWM thumbnail API: live, GPU-composited, low CPU, works with any app.
- Tray app with global shortcuts, light/dark theme, and an English, 简体中文 and 繁體中文 interface
  (plus partial translations inherited from OnTopReplica).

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

## FAQ
**How do I play a video on my TV while I keep working on my PC monitor?**
Connect the TV as an extended display (Windows + P > *Extend*), pick the browser window in
OnTopReplicaPlusPlus, choose **Another screen**, select the TV and its HDMI sound output, and click
**Show on that screen**. The video fills the TV; you keep your own screen and control the TV from the
live picture.

**Can I send only one app's audio to the HDMI TV and keep the rest on my headphones?**
Yes. TV mode switches the sound of the chosen program to the output you pick and puts it back when
you stop. It works per program, so use a separate browser for the TV.

**How do I keep a window always on top in Windows 10 or 11?**
Choose **Small window**: you get a live, always-on-top, picture-in-picture copy of any window, which
you can move, resize, crop to one area and make semi-transparent.

**Is it a screen recorder or a streaming tool?**
No. Nothing is captured or encoded: Windows draws the real window on the TV, and the small window is a
live DWM thumbnail, so there is no lag and very little CPU use.

**How is it different from OnTopReplica?**
It keeps OnTopReplica's live always-on-top replica and adds TV mode (borderless full screen on another
display, per-app audio routing, control without a pointer on the TV), a redesigned tray-based Fluent
interface and a .NET 10 code base.

## 中文简介
OnTopReplicaPlusPlus 是一款免费开源的 Windows 10/11 工具：
- **投到另一块屏幕**：把浏览器视频等任意窗口无边框铺满电视、投影仪或副屏（HDMI 扩展屏），
  **只把这个程序的声音切到电视**，其他声音留在耳机或音箱；在自己屏幕上的实时画面里用鼠标操作电视上的内容，电视上看不到你的鼠标和其他窗口。
- **置顶小窗（画中画）**：把任意窗口变成始终置顶的实时小窗，边工作边看视频、直播、会议、下载或编译进度，可裁剪区域、调透明度、多个窗口轮换。

界面支持简体中文和繁體中文，在 *⋯ > 设置* 中切换。

## License
Licensed under the [MS-RL](LICENSE), like OnTopReplica and OnTopReplicaPlus. Original work copyright Lorenz Cuno Klopfenstein; see LICENSE. Not affiliated with or endorsed by Lorenz Cuno Klopfenstein or K1tsune12.
