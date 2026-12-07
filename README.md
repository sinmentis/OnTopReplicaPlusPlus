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

### Sound from just one browser tab (Chrome / Edge)
Windows switches sound per app, so casting one Chrome window would normally send *every* Chrome
window's sound to the TV. The bundled browser extension fixes that:
1. Tray menu → **Browser tab audio...** opens the `BrowserExtension` folder.
2. In `chrome://extensions` (or `edge://extensions`) turn on *Developer mode*, click
   *Load unpacked* and pick that folder. In the extension's options click **Allow** once so it can
   see your audio devices.
3. While casting, click the extension icon (or press Alt+Shift+T) on the tab you want on the TV.
   Only that tab plays on the TV; the rest of the browser stays on your PC. Click again to stop.

## Good to know
- Sound is switched per app, not per window. Use the browser extension above, or a separate browser just for the TV.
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
声音按程序切换；如果只想让 Chrome/Edge 的某一个标签页的声音走电视，用自带的浏览器扩展：
托盘菜单 →“浏览器标签页声音...”打开扩展文件夹，在 `chrome://extensions` 开启开发者模式并
“加载已解压的扩展程序”，在扩展选项里点一次“允许”。投屏时在目标标签页点扩展图标（或 Alt+Shift+T）即可。

## Credits & license
Based on [OnTopReplica](https://github.com/LorenzCK/OnTopReplica) by Lorenz Cuno Klopfenstein and
[OnTopReplicaPlus](https://github.com/K1tsune12/OnTopReplicaPlus) by K1tsune12. Not affiliated with or
endorsed by them. Licensed under [MS-RL](LICENSE).
