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
