# WindowRelay

![WindowRelay](Docs/images/social-preview.png)

[![License: MS-RL](https://img.shields.io/badge/license-MS--RL-blue)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows)
[![Download](https://img.shields.io/badge/download-releases-2ea44f)](https://github.com/sinmentis/WindowRelay/releases)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-support-FF5E5B?logo=kofi&logoColor=white)](https://ko-fi.com/sinmentis)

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
window's sound to the TV. The bundled browser extension sends only the tab you choose; the rest of
the browser keeps playing on your PC.

**One-time setup (per browser).** Tray menu → **Browser tab audio...** (or the **Set up tab
sound...** button while casting a browser) opens a guide that checks each step live:
1. *Install the extension*: **Get from Chrome Web Store** opens the
   [WindowRelay tab audio](https://chromewebstore.google.com/detail/pincbjilcflkjbklinjlleemmddhojhb)
   page in that browser (Edge can install from there too); click *Add to Chrome*. Without the store,
   **Install manually** opens `chrome://extensions` and copies the bundled extension folder path:
   turn on *Developer mode*, click *Load unpacked* and paste the path.
   If you install the extension first, its setup page links to the WindowRelay download and detects the app once it runs.
2. *Let it see audio outputs*: the guide opens the extension's site settings; set *Microphone* to
   *Allow*. Browsers only reveal audio output names after this. Nothing is recorded, and it works
   without a microphone.
3. *Keyboard shortcut*: the extension's shortcut (default Alt+Shift+Y) is how WindowRelay starts a
   tab capture, since browsers require a user action. If the browser left it empty because another
   extension uses it, set any shortcut in `chrome://extensions/shortcuts`.

**Every day, only WindowRelay.** While casting a Chrome/Edge window with TV sound, click
**Only this tab's sound** in the casting toolbar: the tab shown in that window goes to the TV.
Click **Stop tab sound** (or stop casting) to undo. Clicking the extension icon on a tab still works too.

Fullscreen video on a captured tab makes the whole browser window fullscreen, so the TV shows just the video.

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
声音按程序切换，所以投一个 Chrome 窗口时，所有 Chrome 窗口的声音都会到电视上。
用自带的浏览器扩展可以只送一个标签页，浏览器其他声音仍在电脑上播放：

- **首次设置（每个浏览器一次）**：托盘菜单 →“浏览器标签页声音...”（或投屏浏览器时工具栏上的“设置标签页声音...”）
  打开设置向导，每一步完成后会自动打勾：
  1. 安装扩展：点“从 Chrome 应用商店安装”，在该浏览器里打开
     [WindowRelay tab audio](https://chromewebstore.google.com/detail/pincbjilcflkjbklinjlleemmddhojhb)
     商店页（Edge 也能从这里装），点“添加至 Chrome”。无法访问商店时点“手动安装”：向导打开 `chrome://extensions`
     并把扩展文件夹路径复制到剪贴板，开启“开发者模式”→“加载已解压的扩展程序”→ 粘贴路径。
     如果先装了扩展，扩展的设置页会给出 WindowRelay 下载链接，App 启动后自动检测到。
  2. 允许看到声音输出：向导打开扩展的网站设置，把“麦克风”设为“允许”。浏览器只有这样才会告诉扩展声音输出的名称；
     不会录音，没有麦克风也可以。
  3. 快捷键：WindowRelay 通过扩展快捷键（默认 Alt+Shift+Y）启动标签页声音，因为浏览器要求由用户操作触发。
     如果被其他扩展占用而留空，在 `chrome://extensions/shortcuts` 随便设一个。
- **日常只用 WindowRelay**：投屏 Chrome/Edge 窗口并选择电视声音后，点工具栏上的“只送此标签页声音”，
  窗口里当前显示的标签页声音就会送到电视；点“停止标签页声音”或停止投屏即可恢复。
- 正在送声音的标签页里视频全屏时，整个浏览器窗口会一起全屏，电视上只显示视频。

WindowRelay 免费开源。觉得好用的话，欢迎在 [Ko-fi](https://ko-fi.com/sinmentis) 请我喝杯咖啡。

## Support
WindowRelay is free and open source. If it's useful to you, you can
[buy me a coffee on Ko-fi](https://ko-fi.com/sinmentis).

[![Support me on Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/sinmentis)

## Credits & license
Based on [OnTopReplica](https://github.com/LorenzCK/OnTopReplica) by Lorenz Cuno Klopfenstein and
[OnTopReplicaPlus](https://github.com/K1tsune12/OnTopReplicaPlus) by K1tsune12. Not affiliated with or
endorsed by them. Licensed under [MS-RL](LICENSE).
