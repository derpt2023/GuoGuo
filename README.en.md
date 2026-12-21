<div align="center">

<img src="src/UI/logo.svg" alt="GuoGuo" width="100">

# GuoGuo

Keep a video guide in the lower-left corner, follow its minimap arrow and pause for combat.

![Preview](https://img.shields.io/badge/preview-0.2.3-00977b?style=flat-square&labelColor=203139)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)
![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)

[简体中文](README.md) | English

[Quick start](#quick-start) · [Shortcuts](#default-shortcuts) · [Build](#build-from-source) · [Documentation](#documentation)

</div>

<img src="docs/assets/home.png" alt="GuoGuo launcher with Bilibili sign-in and video controls" width="900">

## Features

### Watch a guide while playing

- **Floating player** — Play Bilibili videos, livestreams and local files. Click or drag the progress bar below the title to seek in a video. Sign in before playing, bookmark a guide and resume later. GuoGuo enables available Chinese subtitles, turns off scrolling video comments and selects the highest quality available to your account by default.
- **Immersive mode** — Press `0` for click-through at 24% of your normal opacity. Press it again to restore the window. You can also add a cutout around the pointer. Undock the window to let it jump to the opposite corner when the pointer enters.
- **Combat pause** — Chinese caption cues such as “暂停” or “清怪” pause playback and dim the window. Press `~` or your custom play key when ready to resume and restore opacity.
- **Comment overlay** — Enable both **弹幕投射** and the Bilibili comment switch. Comments scroll only over the game, avoiding the minimap, radar and player. Turn off **弹幕投射** to show them in the player again. Adjust their position, size, speed and opacity.

<img src="docs/assets/player.png" alt="Playback controls and seek bar in the floating player" width="560">

### Follow the route

- **Direction indicator** — A 30° arc around your in-game minimap follows the player arrow in the upper-left corner of the video. Only the arrow in the video determines the arc’s heading.
- **Guide radar** — Locate both players on a full map of Teyvat. A badge with the uploader’s avatar shows direction and approximate distance, then pulses when you get close. An amber **异层** label indicates different map layers. If the full map is unavailable or a position cannot be located, GuoGuo looks for overlapping terrain on the two minimaps.
- **Dialogue assistance** — Recognize dialogue and send mouse clicks in Genshin Impact or Honkai: Star Rail. Selecting ordinary dialogue options requires a separate opt-in.

> [!WARNING]
> Dialogue assistance is off by default. It sends real clicks, which could affect story choices or carry account risks. Check the game’s rules and watch the screen. Switching away from the game stops automatic dialogue. Press `Ctrl + Shift + F12` for an emergency stop.

## Quick start

The launcher uses Simplified Chinese. Labels below match the interface.

1. **Extract the complete archive** and run `GuoGuo.exe`. Keep the `UI` folder and DLLs beside it. You need Windows 10 or 11, .NET Framework 4.8 or newer and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. **Open a guide**. Click **登录 B 站** to sign in on Bilibili’s official page, then select **完成并关闭**. Paste a video URL, BV code or livestream link and click **开始跑图**. For local videos, click **本地视频**. H.264 MP4 is recommended.
3. **Start the game**. Use windowed or borderless mode at 1920 × 1080 for best results. You can select `YuanShen.exe` or `GenshinImpact.exe` under **偏好设置** to launch Genshin Impact manually from the home page. To move or resize the player, turn off **固定在左下角** under **跑图辅助 → 悬浮窗**.
4. **Calibrate the minimaps**. Set both minimaps north-up. Under **跑图辅助 → 方向与雷达**, select **键鼠布局** for keyboard and mouse or **手柄布局** for a controller. If the video is cropped or letterboxed, select **画面校准** and drag from the minimap’s center to its edge.
5. **Enable guide radar if needed**. Under **定位地图**, select **下载地图**. The base map, city and underground layers come from [BetterGI’s asset repository](https://github.com/babalae/bettergi-libraries) and [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28). They take about 45 MB and work offline without installing BetterGI. Use **自动检测** or **选择全图** for existing maps, or **导入离线包** to [import a local package](docs/vision.md#定位地图).
6. **Return to the game** with the player visible. Press `0` to enter or exit immersive mode. For video parts, subtitles or manual quality selection, exit immersive mode and click **网页** on the player.

| Portable archive | Target |
| --- | --- |
| `GuoGuo_0.2.3_windows-x64.zip` | Recommended for most Intel and AMD PCs |
| `GuoGuo_0.2.3_windows-x86.zip` | 32-bit Windows or compatibility needs |
| `GuoGuo_0.2.3_windows-arm64.zip` | Windows on Arm with native .NET Framework 4.8.1, pending hardware validation |

This preview is unsigned. The build script writes the portable archives to `dist`.

## Default shortcuts

**When Genshin runs as administrator**, click **快捷键 → 启用游戏热键** and verify the prompt for the bundled `GuoGuo.Keys.exe`. Only this small receiver requests elevation. Enable it again after reopening GuoGuo or changing the keyboard binding for playback or immersive mode.

| Action | Keyboard | Mouse / XInput controller |
| --- | --- | --- |
| Play or pause | `~` | X1 / LB + A |
| Seek back or forward 5 seconds | `5` / `6` | LB + Left / Right |
| Cycle speed | `=` | LB + Up |
| Show or hide player | `9` | X2 / LB + Y |
| Immersive mode | `0` | LB + X |
| Automatic dialogue | `-` | LB + Down |
| Mute | `Ctrl + M` | LB + B |
| Emergency stop | `Ctrl + Shift + F12` | Back + Start |

On a US keyboard, press the key below Esc without Shift for `~`. When a player is open and the game has focus, GuoGuo tries to register the play key as a Windows hotkey. This can reserve that key. If it conflicts with the game, rebind it under **快捷键** or use mouse button X1. Enable **在其他应用中启用** to control playback from other applications.

## Settings and privacy

| Data | Default location or use |
| --- | --- |
| Preferences, video library and fallback avatar | `%LOCALAPPDATA%\GuoGuo\Data\library.json` with a `library.json.bak` backup |
| Browser session and cache | Sign-in and playback share `Browser`. The launcher uses `Launcher` separately |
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

## Limitations

- Direction and radar require the game in the foreground and the player visible. Exclusive fullscreen, obstructions, low resolution or rotating minimaps can interfere with detection. Indicators hide when readings are unreliable.
- The full map covers only the regions shown in that file. Distance is a horizontal estimate that ignores elevation and detours. Underground or layered terrain can produce false matches.
- Combat pause accepts webpage captions, SRT, WebVTT and Bilibili JSON. Burned-in subtitles require Windows Chinese OCR. Duplicated, obscured or missing text may produce false or missed pauses.
- Video quality, account sessions and comments depend on site permissions, page structure and connectivity. Public uploader avatars are fetched from Bilibili for the current player. With a canvas renderer, the public comments for that episode may differ from your personal filters.

## Documentation

<img src="docs/assets/tools.png" alt="Direction, radar, full map and minimap calibration settings" width="840">

| Topic | Guides in Simplified Chinese |
| --- | --- |
| Playback and captions | [Floating player](docs/player.md) · [Combat pause](docs/cues.md) |
| Navigation | [Calibration and guide radar](docs/vision.md) |
| Input | [Shortcuts, controllers and automatic dialogue](docs/input.md) |
| Development | [Modules, build and tests](docs/development.md) |

## References

The feature set draws on [Lanren Mabao](https://www.bilibili.com/toy/mabao) and its [video demonstration](https://www.bilibili.com/video/BV1ssmozgE9k/). [BetterGI](https://www.bettergi.com/quickstart.html) informed the launcher and map positioning. [MailX](https://github.com/GuqierMcl/MailX) inspired the documentation and commit style. GuoGuo is an independent, unofficial tool.
