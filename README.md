# WindowRelay

![WindowRelay](Docs/images/social-preview.png)

[![License: MS-RL](https://img.shields.io/badge/license-MS--RL-blue)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows)
[![Download](https://img.shields.io/badge/download-releases-2ea44f)](https://github.com/sinmentis/WindowRelay/releases)

Watch something on your TV while you keep working on your PC.

WindowRelay puts any window (say, a browser playing a video) full screen on your TV or second
monitor. Only that app's sound goes to the TV. You control it from a small live preview on your own
screen, and your mouse pointer never shows up on the TV.

It can also keep a small always-on-top copy of any window on your screen (picture-in-picture).

## Download
Get it from [Releases](https://github.com/sinmentis/WindowRelay/releases): the installer, or the
portable zip (just unzip and run). Needs Windows 10/11 and the
[.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
After that, the app checks for new versions itself and updates with one click
(tray menu → Check for updates).

## How to use
1. Connect the TV and choose *Extend* (Win + P).
2. Open WindowRelay from the tray, pick a window, choose **Another screen**, pick the TV and its sound
   output, and press start.
3. Move your mouse into the preview to control the TV. Move it out to get back to your screen.
4. Press **Stop** to put everything back.

For picture-in-picture, choose **Small window** instead. Hover it for the toolbar; you can crop it,
change opacity, or Ctrl+click several windows to rotate between them.

To start WindowRelay when you sign in, turn on the option in Settings.

## Good to know
- Sound is switched per app, not per window. Using a separate browser just for the TV works best.
- Sound switching uses an undocumented Windows feature and could break after a Windows update.
- DRM video (Netflix etc.) may show black in the preview. The TV itself is fine.
- Admin windows can't be controlled unless WindowRelay also runs as admin.

## Build
```
dotnet build src\WindowRelay\WindowRelay.csproj -c Release
```

## 中文
在电视上放视频，同时在电脑上干自己的事。选一个窗口投到电视（无边框铺满），只有这个程序的声音走电视；
在自己屏幕的预览画面里用鼠标操作电视，电视上看不到鼠标。也可以把任意窗口变成置顶小窗。
声音按程序切换，建议电视专用一个浏览器。

## Credits & license
Based on [OnTopReplica](https://github.com/LorenzCK/OnTopReplica) by Lorenz Cuno Klopfenstein and
[OnTopReplicaPlus](https://github.com/K1tsune12/OnTopReplicaPlus) by K1tsune12. Not affiliated with or
endorsed by them. Licensed under [MS-RL](LICENSE).
