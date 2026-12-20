<div align="center">

<img src="src/UI/logo.svg" alt="GuoGuo" width="100">

# GuoGuo

Watch a guide over your game, follow the route, and pause without switching windows.

[简体中文](README.md) | English

[Player](docs/player.md) · [Navigation](docs/vision.md) · [Controls](docs/input.md) · [Development](docs/development.md)

</div>

<img src="docs/assets/home.png" alt="GuoGuo launcher" width="900">

## Features

- **Floating player** — Play Bilibili videos, livestreams or local files. Resize, pin, dim, bookmark and resume a guide.
- **Immersive mode** — Hide the controls and pass clicks through to the game. Enable a cursor cutout, move to the opposite corner or dim during combat.
- **Navigation** — Match overlapping minimaps, read the player arrow and camera direction, and interpret Chinese directions in captions. The compass shows a 55° arc. The radar uses an edge marker and pulses when the guide is close.
- **Captions and comments** — Pause when a combat instruction is followed by a reward cue. Import SRT, WebVTT or Bilibili JSON, or use Windows Chinese OCR. Project live chat around the minimap, player window and radar.
- **Dialogue assistance** — Optional on-screen dialogue recognition and clicks in Genshin Impact and Honkai: Star Rail. Choosing dialogue options requires a separate opt-in.

## Quick start

Extract the entire Windows portable archive and run `GuoGuo.exe`. Most PCs use x64. GuoGuo needs Windows 10 or 11, .NET Framework 4.8+ and [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/). The interface and caption rules are in Simplified Chinese.

Paste a Bilibili link or choose **本地视频**. Click **开始跑图**. Use windowed or borderless mode. Align both minimaps north-up and calibrate them under **跑图辅助**. Use `~` to pause, `5` / `6` to seek, `9` to hide the window and `0` for click-through.

> [!WARNING]
> Automatic dialogue is disabled by default. It sends real mouse clicks and may make unintended choices or carry account risks. Check the game's rules. Press `Ctrl + Shift + F12` to stop it, pause playback and exit immersive mode.

## Build and data

From a local checkout in Windows PowerShell, run `.\build.ps1 -Test -Pack`. Find the portable archive under `dist`. The first build downloads the pinned WebView2 SDK from NuGet.

The JSON library and browser profiles default to `%LOCALAPPDATA%\GuoGuo\Data`. Change the location in **偏好设置**. Browser sessions remain at the original location when you switch libraries. Frame analysis runs locally. Web playback connects to the selected service.

## Preview limitations

Unsigned preview. Live gameplay, automatic clicks, real chat delivery and ARM64 execution need further validation. Radar requires nearby, overlapping terrain. Exclusive fullscreen, compression and changes to the streaming site may affect results.
