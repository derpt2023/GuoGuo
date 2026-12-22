<div align="center">

<img src="src/UI/logo.svg" alt="GuoGuo" width="76">

# GuoGuo

**Follow video guides while playing Genshin Impact.** GuoGuo is an unofficial Windows companion that plays Bilibili videos, livestreams and local files in a floating window.

[![Release](https://img.shields.io/github/v/release/derpt2023/GuoGuo?sort=semver&style=flat-square&labelColor=203139&color=00977b)](https://github.com/derpt2023/GuoGuo/releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)](https://github.com/derpt2023/GuoGuo/releases)
[![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)](https://developer.microsoft.com/microsoft-edge/webview2/)

[简体中文](README.md) | English

[**Download for Windows x64**](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x64.zip) · [Other builds](#download) · [Quick start](#quick-start) · [Features](#features) · [Shortcuts](#default-shortcuts) · [Docs](#documentation)

</div>

<img src="docs/assets/guide.en.png" alt="Illustration of the minimap arc pointing northeast, the guide badge indicating a position about 6 m to your right, and playback pausing on the Chinese caption 清怪." width="960">

**The arc shows which way the guide is facing. The avatar shows where they are.** In this example, the guide is about 6 m to your right and facing northeast. Follow the avatar to catch up, then use the arc to stay on course.

## Quick start

The app uses Simplified Chinese. The labels below match the buttons on screen.

1. **Extract the [entire archive](#download)** to a writable folder and run `GuoGuo.exe`. Keep `GuoGuo.Keys.exe`, the `UI` folder and the DLLs together.
2. **Open a guide.** Paste a Bilibili link, BV code or livestream URL and click **开始跑图**. For a local file, click **本地视频**. H.264 MP4 works best.
3. **Switch to Genshin Impact** and keep the player visible. Press <kbd>~</kbd> to pause or resume, <kbd>5</kbd> to go back five seconds and <kbd>0</kbd> to click through the player. Press <kbd>0</kbd> again to restore it.

> [!TIP]
> Try **跑图辅助 → 方向与雷达 → 投影预览** for an eight-second preview of the arc, guide badge and scrolling comments. You can try it before opening a video or starting the game.

<img src="docs/assets/home.png" alt="GuoGuo home screen with a Bilibili link field, a local video button and six switches for gameplay features." width="900">

## Features

### Direction indicator and guide radar

- **Direction indicator** is on by default and needs no map download. A 30° arc around your minimap follows the character arrow in the video. Set both minimaps to north-up.
- **Guide radar** is optional. Turn on **主播雷达** on the home screen. A pointer next to the avatar shows the guide’s position relative to you. At close range, ripples replace the pointer. Distance is horizontal. Check the map layer if you see **异层**. The badge hides when the distance rounds to 0 or 1 m.
- **To find the guide farther away**, open **跑图辅助 → 方向与雷达 → 定位地图** and click **下载地图**. The maps take about 45 MB once installed and work offline without BetterGI. Without a full map, GuoGuo needs overlapping terrain on the two minimaps.

<details>
<summary>Radar settings, map imports and minimap calibration</summary>

For best results, use windowed or borderless mode at 1920 × 1080. Select **键鼠布局** for keyboard and mouse or **手柄布局** for a controller. GuoGuo looks for the minimap in the video automatically. If the video has black bars or the arc looks wrong, click **画面校准** and drag from the center of the video minimap to its edge.

Under **主播徽章**, adjust the two opacity sliders independently. The default is 100% at a distance and 75% within about 23 m. Click **近距离投影** for an eight-second preview.

<img src="docs/assets/tools.png" alt="Direction and radar settings with badge previews at 73 m and 6 m, map downloads and calibration controls." width="880">

For existing maps, use **自动检测** or **选择全图**. You can also [import an offline package](docs/vision.md#定位地图). The full map, city and underground layers come from [BetterGI’s asset repository](https://github.com/babalae/bettergi-libraries) and [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28).

</details>

### Floating player and saved progress

The player sits in the bottom-left corner by default. Click or drag the progress bar below the title to seek. Click **网页** to switch parts, subtitles or quality. To pick up where you left off, go to **攻略库 → 播放历史** and click **继续播放**. GuoGuo remembers both the part and the playback position.

<img src="docs/assets/player.png" alt="Floating player title bar with a seek bar, play, mute, playback speed and webpage controls." width="760">

**Is the player blocking a button?** Press `0` for immersive mode. The player fades to 24% of its usual opacity and lets clicks through to the game. Direction and radar keep working. Pressing `9` hides the player and suspends minimap tracking.

Under **跑图辅助 → 悬浮窗**, enable **光标挖孔** to leave a clear circle around your pointer. Turn off **固定在左下角** to move or resize the player. You can also enable **跳到对角** to move it to the opposite corner when the pointer enters in immersive mode.

<img src="docs/assets/floating.png" alt="Floating player settings for immersive mode, the pointer cutout and moving to the opposite corner." width="760">

<details>
<summary>Bilibili sign-in, saved progress and launching the game from GuoGuo</summary>

If a video requires an account, click **登录 B 站** on the home screen, sign in on Bilibili’s official page and click **完成并关闭**. Reopen the video if it was already playing. By default, GuoGuo enables available Chinese subtitles, turns off scrolling comments and selects the highest quality available to your account.

Bookmark videos in the library. GuoGuo saves the current part and position about every 10 seconds and again when you close the player or quit normally. Livestreams cannot resume from a saved position. See the [player guide](docs/player.md).

To launch Genshin Impact from the home screen, select `YuanShen.exe` or `GenshinImpact.exe` under **偏好设置 → 原神程序**.

</details>

### Combat pause

By default, when a caption says “先清怪再出发” (clear the enemies before moving on), GuoGuo pauses the video and dims the player. Press `~` to resume after the fight. To hear the rest of the sentence, try setting **暂停延迟** to `1.5` seconds under **跑图辅助 → 清怪暂停**.

<img src="docs/assets/cues.png" alt="Default pause keywords 暂停 (pause), 清怪 (clear enemies) and 镇守 (guard), with a delay of zero seconds." width="760">

Set up to 10 keywords and a delay of 0–60 seconds. GuoGuo reads webpage captions, SRT, WebVTT and Bilibili JSON. Burned-in subtitles require the Windows Chinese OCR pack. [Caption rules and examples](docs/cues.md)

### Scrolling comments

Enable **跑图辅助 → 弹幕投射**, then press `8` in the game to turn on Bilibili comments. They scroll across the game, passing behind the minimap, radar and player. When you pause the video, the comments freeze in place.

<img src="docs/assets/danmaku.png" alt="Comment overlay set to the top 20% of the game window." width="760">

Choose the top or bottom of the screen under **显示位置**. This example uses the top 20%. **弹幕密度** defaults to 38% and ranges from 5% to 100%. Turn off projection to return comments to the player. Press `8` again to hide them everywhere. [Comment settings](docs/player.md#字幕和弹幕投射)

### Dialogue assistance

Enable dialogue assistance under **跑图辅助 → 自动对话**, then press `-` in Genshin Impact or Honkai: Star Rail to start or stop. GuoGuo clicks when it detects the continue prompt, even with the player closed. It presses `F` to choose the default response only if you separately enable **自动选择普通选项**. [How detection works](docs/input.md#自动对话)

> [!WARNING]
> Dialogue assistance is off by default. Repeated keypresses can select unintended responses. Automated input can also carry account risks. Check the game’s rules and watch the screen. Switching away from the game stops automatic dialogue. Press `Ctrl + Shift + F12` for an emergency stop.

## Download

[**GuoGuo v0.2.6**](https://github.com/derpt2023/GuoGuo/releases/tag/v0.2.6) · [Release notes](docs/releases/0.2.6.md) · [All releases](https://github.com/derpt2023/GuoGuo/releases)

| Portable archive | Target |
| --- | --- |
| [`GuoGuo_0.2.6_windows-x64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x64.zip) | Recommended for most Intel and AMD PCs |
| [`GuoGuo_0.2.6_windows-x86.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x86.zip) | 32-bit Windows and PCs that require a 32-bit application |
| [`GuoGuo_0.2.6_windows-arm64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-arm64.zip) | Windows on Arm with native .NET Framework 4.8.1, pending hardware validation |

You need Windows 10 or 11, .NET Framework 4.8 or newer, and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The Windows binaries are unsigned. Download them from [GitHub Releases](https://github.com/derpt2023/GuoGuo/releases) and use [SHA256SUMS.txt](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/SHA256SUMS.txt) to verify the archive manually.

<details>
<summary>In-app and manual updates</summary>

GuoGuo checks GitHub for the latest stable release at startup by default. Under **偏好设置 → 软件更新**, disable automatic checks or click **检查更新** to check manually. When an update is available, click **下载并更新** and confirm. GuoGuo downloads the archive for your installed architecture, verifies its SHA-256 digest, exits, updates in place and restarts. Your library, preferences and maps stay in place.

If you use v0.2.4 or v0.2.5, you can update directly in the app. For earlier versions or manual updates, exit GuoGuo and extract the entire archive to the original folder so that `GuoGuo.exe` and `GuoGuo.Keys.exe` are updated together.

</details>

## Default shortcuts

Switch back to the game to use these shortcuts. Use the number row for digits. For `~`, press the key below Esc without Shift.

| Action | Keyboard | Mouse / XInput controller |
| --- | --- | --- |
| Play or pause | `~` | X1 / LB + A |
| Seek back or forward 5 seconds | `5` / `6` | LB + Left / Right |
| Cycle speed | `=` | LB + Up |
| Toggle Bilibili comments | `8` | |
| Show or hide player | `9` | X2 / LB + Y |
| Immersive mode | `0` | LB + X |
| Automatic dialogue | `-` | LB + Down |
| Mute | `Ctrl + M` | LB + B |
| Stop dialogue, pause playback and exit immersive mode | `Ctrl + Shift + F12` | Back + Start |

<details>
<summary>Rebinding controls and troubleshooting in-game shortcuts</summary>

Edit bindings under **快捷键** and click **保存绑定**. In-game shortcuts work with standard privileges by default. You can leave **在其他应用中启用** off. Rebind conflicting keys and reserve `F` for the game.

<img src="docs/assets/keys.png" alt="Shortcut editor showing keyboard, mouse and XInput controller bindings for each action and the save button." width="760">

If the game runs as administrator and shortcuts still fail, select **快捷键 → 启用游戏热键**. Check the name and path of `GuoGuo.Keys.exe` in the Windows prompt before approving. Only this component requests elevation. Restart it after changing a binding. [Compatibility and startup options](docs/input.md#游戏以管理员身份运行时)

</details>

## Privacy and data

GuoGuo processes images locally and does not upload game screenshots. By default, active radar keeps the last 30 seconds of minimap crops. Under **偏好设置 → 本地数据**, set retention to `0` to track in memory only.

Opening a link does not automatically download a video file. WebView2 connects directly to Bilibili and its content services and may cache pages and media. Keep your personal data folder private.

<details>
<summary>Data locations, cache cleanup and moving your library</summary>

| Data | Default location or use |
| --- | --- |
| Preferences, video library and fallback avatar | `%LOCALAPPDATA%\GuoGuo\Data\library.json` with a `library.json.bak` backup |
| Browser session and cache | Sign-in and playback share `Browser`. The launcher uses `Launcher` separately |
| Update checks | GuoGuo requests release information from GitHub. Turn off startup checks under **偏好设置 → 软件更新** |
| Radar captures | `RadarFrames` in the data folder holds JPEG crops of the game and video minimaps |
| Map files | Downloads and imports go to `Maps\Teyvat-1.0.28` in the data folder. Select **定位地图 → 更改位置** to choose a separate folder |
| Selected data location | `%LOCALAPPDATA%\GuoGuo\location.txt` after a change |
| Local videos, subtitles and manually selected maps | Original files stay in place. History contains paths or URLs |

Confirming **×** in the library removes the entry, its progress and any bookmark. Local files and browser caches stay in place.

Radar saves at most one pair of minimap crops per second. The longest retention setting is 120 seconds. While running, GuoGuo removes expired images and enforces limits of 120 pairs and 32 MiB. Locked files may take longer to clear.

**Storage changes** take effect on restart. Choosing a new directory copies the library. You can also switch to an existing library. The original folder remains intact and browser sessions stay with their original profile.

</details>

## Build from source

Open the source directory in Windows PowerShell 5.1 or PowerShell 7. The first build downloads and verifies a pinned WebView2 SDK from NuGet. The script uses the system .NET Framework compiler. No separate Node, Visual Studio or .NET SDK installation is required.

```powershell
.\build.ps1 -Test -Pack
.\dist\win-x64\GuoGuo.exe
```

Use `-Arch x86` or `-Arch arm64` to change targets. See [development notes](docs/development.md) for playback, frame capture and layout checks.

## Known limitations

- Direction and radar require the game in the foreground and the player visible. Exclusive fullscreen, obstructions, low resolution and rotating minimaps can interfere. Layered terrain can cause false matches. Distance ignores elevation and detours.
- Missing, obscured or repeated captions may cause missed or unwanted pauses. Livestream controls depend on the site’s player.
- Quality, sign-in and comments depend on site permissions, page structure and connectivity. GuoGuo fetches public uploader avatars as needed. Public comment lists may differ from your personal filters.

## Documentation

| Topic | Guides in Simplified Chinese |
| --- | --- |
| Getting started | [Quick start for the portable app](docs/QuickStart.txt) · [Download and updates](#download) |
| Playback and captions | [Floating player](docs/player.md) · [Combat pause](docs/cues.md) |
| Navigation | [Calibration and guide radar](docs/vision.md) |
| Input | [Shortcuts, controllers and automatic dialogue](docs/input.md) |
| Development | [Build from source](#build-from-source) · [Modules, build and tests](docs/development.md) |
