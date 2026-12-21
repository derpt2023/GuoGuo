<div align="center">

<img src="src/UI/logo.svg" alt="GuoGuo" width="100">

# GuoGuo

Follow video guides in Genshin Impact. A minimap arc shows the route heading, an avatar marks the guide’s position, and combat cues pause playback.

[![Release](https://img.shields.io/github/v/release/derpt2023/GuoGuo?sort=semver&style=flat-square&labelColor=203139&color=00977b)](https://github.com/derpt2023/GuoGuo/releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)](https://github.com/derpt2023/GuoGuo/releases)
[![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)](https://developer.microsoft.com/microsoft-edge/webview2/)

[简体中文](README.md) | English

[Download](#download) · [Quick start](#quick-start) · [Shortcuts](#default-shortcuts) · [Docs](#documentation) · [Releases](https://github.com/derpt2023/GuoGuo/releases)

</div>

<img src="docs/assets/home.png" alt="GuoGuo launcher with Bilibili sign-in and video controls" width="900">

## Features

### Watch a guide while playing

- **Floating player** — Play Bilibili videos, livestreams and local files. Click or drag the progress bar below the title to seek in a video. Sign in before playing, bookmark a guide and resume later. GuoGuo enables available Chinese subtitles, turns off scrolling video comments and selects the highest quality available to your account by default.
- **Immersive mode** — Press `0` for click-through at 24% of your normal opacity. Press it again to restore the window. You can also add a cutout around the pointer. Undock the window to let it jump to the opposite corner when the pointer enters.
- **[Combat pause](docs/cues.md)** — By default, caption cues such as “暂停” (pause), “清怪” (clear enemies) and “镇守” (guard) immediately pause playback and dim the window. Under **跑图辅助 → 清怪暂停**, set up to 10 keywords and a delay of 0–60 seconds. You can restore the default keywords without changing the delay. Press `~` or your custom play key to resume and restore opacity.
- **Comment overlay** — Press `8` to toggle comments for the current Bilibili video or livestream. With **弹幕投射** enabled, comments scroll only over the game. Each line passes behind the minimap, radar and player without changing lanes. Press `~` to pause the video and freeze comments in place. Press it again to resume scrolling from the same spot. Choose the top or bottom under **显示位置** and use **弹幕密度** to set the comment area to 5%–100% of the game window’s height (default 38%). Turn off **弹幕投射** to return comments to the player.

<img src="docs/assets/player.png" alt="Playback controls and seek bar in the floating player" width="560">

### Follow the route

- **Direction indicator** — A 30° arc around your in-game minimap follows the player arrow in the upper-left corner of the video. Only the arrow in the video determines the arc’s heading.
- **Guide radar** — Locate both players on a full map of Teyvat. The uploader’s avatar shows the relative direction and estimated horizontal distance. At close range, ripples point toward the guide. The badge hides when the distance rounds to 0 or 1 m. Check **方向与雷达** for a warning if the two players are on different map layers.
- **[Guide badge](docs/vision.md#主播徽章)** — Under **跑图辅助 → 方向与雷达**, drag the sliders to compare both opacity settings in real time. The badge defaults to 100% opacity at a distance and 75% within about 23 m. Select **近距离投影** for an eight-second on-screen preview.
- **[Dialogue assistance](docs/input.md#自动对话)** — In Genshin Impact and Honkai: Star Rail, GuoGuo checks for the continue prompt in two consecutive frames before each click. Regular dialogue clicks can be as little as 70 ms apart. On Genshin Impact’s black narration screens, GuoGuo clicks the gold diamond under **点击后继续** once.
- **Automatic choice selection** — Enable **自动选择普通选项** separately to press `F` for the game’s default response. GuoGuo retries while choices remain visible, checking two consecutive frames before each press and waiting at least 400 ms between presses. It stops pressing `F` when choices disappear and resumes clicking when the continue prompt returns. Reserve `F` for the game to avoid shortcut conflicts.

> [!WARNING]
> Dialogue assistance is off by default. Repeated keypresses may select a subsequent response you didn’t intend. Automated input can also carry account risks. Check the game’s rules and watch the screen. Switching away from the game stops automatic dialogue. Press `Ctrl + Shift + F12` for an emergency stop.

## Download

[**GuoGuo v0.2.6**](https://github.com/derpt2023/GuoGuo/releases/tag/v0.2.6) improves scrolling smoothness. Comments now pause with the video and resume from the same spot. You can also adjust the height of the comment area and customize the keywords and delay for combat pauses.

| Portable archive | Target |
| --- | --- |
| [`GuoGuo_0.2.6_windows-x64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x64.zip) | Recommended for most Intel and AMD PCs |
| [`GuoGuo_0.2.6_windows-x86.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x86.zip) | 32-bit Windows and PCs that require a 32-bit application |
| [`GuoGuo_0.2.6_windows-arm64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-arm64.zip) | Windows on Arm with native .NET Framework 4.8.1, pending hardware validation |

You need Windows 10 or 11, .NET Framework 4.8 or newer, and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The Windows binaries are unsigned. Download them from [GitHub Releases](https://github.com/derpt2023/GuoGuo/releases) and use [SHA256SUMS.txt](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/SHA256SUMS.txt) to verify the archive manually.

### In-app updates

GuoGuo checks GitHub for the latest stable release at startup by default. Under **偏好设置 → 软件更新**, disable automatic checks or click **检查更新** to check manually. When an update is available, click **下载并更新** and confirm. GuoGuo downloads the archive for your installed architecture, verifies its SHA-256 digest, exits, updates in place and restarts. Your library, preferences and maps stay in place.

If you use v0.2.4 or v0.2.5, you can update directly in the app. For earlier versions or manual updates, exit GuoGuo and extract the entire archive to the original folder so that `GuoGuo.exe` and `GuoGuo.Keys.exe` are updated together.

## Quick start

The launcher uses Simplified Chinese. Labels below match the interface.

1. **Extract the complete archive** to a folder you can write to and run `GuoGuo.exe`. Keep the `UI` folder, DLLs and bundled programs together.
2. **Open a guide**. Click **登录 B 站** to sign in on Bilibili’s official page, then select **完成并关闭**. Paste a video URL, BV code or livestream link and click **开始跑图**. For local videos, click **本地视频**. H.264 MP4 is recommended.
3. **Start the game**. Use windowed or borderless mode at 1920 × 1080 for best results. You can select `YuanShen.exe` or `GenshinImpact.exe` under **偏好设置** to launch Genshin Impact manually from the home page. To move or resize the player, turn off **固定在左下角** under **跑图辅助 → 悬浮窗**.
4. **Calibrate the minimaps**. Set both minimaps north-up. Under **跑图辅助 → 方向与雷达**, select **键鼠布局** for keyboard and mouse or **手柄布局** for a controller. If the video is cropped or letterboxed, select **画面校准** and drag from the minimap’s center to its edge.
5. **Enable guide radar if needed**. Under **定位地图**, select **下载地图**. The base map, city and underground layers come from [BetterGI’s asset repository](https://github.com/babalae/bettergi-libraries) and [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28). They take about 45 MB and work offline without installing BetterGI. Use **自动检测** or **选择全图** for existing maps, or **导入离线包** to [import a local package](docs/vision.md#定位地图).
6. **Return to the game** with the player visible. Press `0` to enter or exit immersive mode. For video parts, subtitles or manual quality selection, exit immersive mode and click **网页** on the player.
7. **Resume a guide** by clicking **继续播放** under **攻略库 → 播放历史**. GuoGuo updates the same entry with the current part’s URL and playback position about every 10 seconds. It saves again when you close the player or quit GuoGuo normally. After an unexpected exit, playback resumes from the last saved position.

## Default shortcuts

**Start GuoGuo normally**, open a guide and switch to the game. In-game shortcuts use standard privileges by default. You can leave **在其他应用中启用** off. Once you allow automatic dialogue under **跑图辅助 → 自动对话**, you can press `-` in the game to start or stop it even when the player is closed.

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
| Emergency stop | `Ctrl + Shift + F12` | Back + Start |

On a US keyboard, press the key below Esc without Shift for `~`. Windows may reserve the assigned keys while the game has focus. If they conflict with the game, rebind them under **快捷键**. To control playback from other applications, turn on **在其他应用中启用** on the same page.

**If the game runs as administrator and shortcuts or automatic dialogue still fail**, select **快捷键 → 启用游戏热键** and verify `GuoGuo.Keys.exe` in the Windows prompt before approving. Only this component requests elevation. It handles all ten in-game actions above, including custom bindings for the keyboard, X1 / X2 mouse buttons and XInput controllers. Changing a binding stops the component. Select **启用游戏热键** to start it again.

If you use the component regularly, turn on **快捷键 → 游戏热键兼容组件 → 随锅锅启动** (Start with GuoGuo, off by default). Starting with your next launch, GuoGuo will request Windows approval once each time it opens. If you cancel, regular shortcuts remain available and GuoGuo keeps your preference for the next launch. The switch leaves the current session unchanged and does not configure Windows startup.

Enabling the component leaves automatic dialogue off until you press `-` in the game. The component then analyzes the screen locally and clicks to continue. It presses `F` only if you also enable **自动选择普通选项**. Switching away from the game, closing the component or revoking dialogue permission stops automatic input. Press `-` again to resume.

## Privacy and data

| Data | Default location or use |
| --- | --- |
| Preferences, video library and fallback avatar | `%LOCALAPPDATA%\GuoGuo\Data\library.json` with a `library.json.bak` backup |
| Browser session and cache | Sign-in and playback share `Browser`. The launcher uses `Launcher` separately |
| Update checks | GuoGuo requests release information from GitHub. Turn off startup checks under **偏好设置 → 软件更新** |
| Radar captures | `RadarFrames` in the data folder holds JPEG crops of the game and video minimaps |
| Map files | Downloads and imports go to `Maps\Teyvat-1.0.28` in the data folder. Select **定位地图 → 更改位置** to choose a separate folder |
| Selected data location | `%LOCALAPPDATA%\GuoGuo\location.txt` after a change |
| Local videos, subtitles and manually selected maps | Original files stay in place. History contains paths or URLs |

**Opening a link does not automatically save a video file.** WebView2 may cache page content and media. Confirming **×** in the library removes the entry, its progress and any bookmark. Local files and browser caches stay in place.

**Capture retention** is under **偏好设置 → 本地数据**. Active radar saves at most one pair of minimap crops per second. The default retention period is 30 seconds, with a maximum of 120 seconds. Choose 0 to keep tracking without saving images. While running, GuoGuo regularly removes expired images and enforces limits of 120 pairs and 32 MiB. Locked files may take longer to clear.

**Storage changes** take effect on restart. Choosing a new directory copies the library. You can also switch to an existing library. The original folder remains intact and browser sessions stay with their original profile. Keep your personal data folder private.

GuoGuo processes images locally and does not upload game screenshots. WebView2 connects directly to Bilibili and its content services. Bilibili controls session expiry.

## Build from source

Open the source directory in Windows PowerShell 5.1 or PowerShell 7. The first build downloads and verifies a pinned WebView2 SDK from NuGet. The script uses the system .NET Framework compiler. No separate Node, Visual Studio or .NET SDK installation is required.

```powershell
.\build.ps1 -Test -Pack
.\dist\win-x64\GuoGuo.exe
```

Use `-Arch x86` or `-Arch arm64` to change targets. See [development notes](docs/development.md) for playback, frame capture and layout checks.

## Known limitations

- Direction and radar require the game in the foreground and the player visible. Exclusive fullscreen, obstructions, low resolution or rotating minimaps can interfere with detection. Indicators hide when readings are unreliable.
- The full map covers only the regions shown in that file. Distance is a horizontal estimate that ignores elevation and detours. Underground or layered terrain can produce false matches.
- Combat pause accepts webpage captions, SRT, WebVTT and Bilibili JSON. Burned-in subtitles require Windows Chinese OCR. Duplicated, obscured or missing text may produce false or missed pauses.
- Video quality, account sessions and comments depend on site permissions, page structure and connectivity. Public uploader avatars are fetched from Bilibili for the current player. With a canvas renderer, the public comments for that episode may differ from your personal filters.

## Documentation

<img src="docs/assets/tools.png" alt="Direction and radar settings with side-by-side opacity previews for normal and close-range guide badges" width="840">

| Topic | Guides in Simplified Chinese |
| --- | --- |
| Playback and captions | [Floating player](docs/player.md) · [Combat pause](docs/cues.md) |
| Navigation | [Calibration and guide radar](docs/vision.md) |
| Input | [Shortcuts, controllers and automatic dialogue](docs/input.md) |
| Development | [Build from source](#build-from-source) · [Modules, build and tests](docs/development.md) |

## References

The feature set draws on [Lanren Mabao](https://www.bilibili.com/toy/mabao) and its [video demonstration](https://www.bilibili.com/video/BV1ssmozgE9k/). [BetterGI](https://www.bettergi.com/quickstart.html) informed the launcher and map positioning. [MailX](https://github.com/GuqierMcl/MailX) inspired the documentation and commit style. GuoGuo is an independent, unofficial tool.
