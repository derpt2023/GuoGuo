<div align="center">

<img src="src/UI/logo.svg" alt="锅锅" width="76">

# 锅锅 GuoGuo

**边玩原神，边看攻略。** 锅锅是 Windows 上的非官方跑图助手，支持悬浮播放 B 站视频、直播和本地文件。

[![Release](https://img.shields.io/github/v/release/derpt2023/GuoGuo?sort=semver&style=flat-square&labelColor=203139&color=00977b)](https://github.com/derpt2023/GuoGuo/releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)](https://github.com/derpt2023/GuoGuo/releases)
[![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)](https://developer.microsoft.com/microsoft-edge/webview2/)

简体中文 | [English](README.en.md)

[**下载 Windows x64**](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x64.zip) · [其他版本](#下载) · [快速开始](#快速开始) · [功能图解](#功能图解) · [快捷键](#默认快捷键) · [文档](#文档)

</div>

<img src="docs/assets/guide.png" alt="功能示意图。小地图右上方的弧光表示视频角色面向东北，头像右侧的波纹表示主播在你右边约 6 米。字幕出现「清怪」时攻略暂停。" width="960">

**看弧光辨方向，看头像找位置。** 图中的主播在你右侧约 6 米，面朝东北。跟丢时先看头像追上去，再跟着小地图边缘的弧光走。

## 快速开始

1. **解压运行**。将[便携包](#下载)完整解压到可写目录，双击 `GuoGuo.exe`。保留同目录的 `GuoGuo.Keys.exe`、`UI` 文件夹和 DLL。
2. **打开攻略**。在首页粘贴 B 站链接、BV 号或直播间地址，点 **开始跑图**。也可点 **本地视频** 打开文件，推荐 H.264 MP4。
3. **切回原神**，保持浮窗可见。按 <kbd>~</kbd> 暂停或继续，按 <kbd>5</kbd> 快退 5 秒。浮窗挡住操作时，按 <kbd>0</kbd> 让鼠标穿透，再按一次恢复。

> [!TIP]
> 想先看看效果？点 **跑图辅助 → 方向与雷达 → 投影预览**。不用开游戏或视频，就能看到 8 秒的方向弧光、主播徽章和弹幕示例。

<img src="docs/assets/home.png" alt="跑图首页。上方可粘贴链接或打开本地视频，下方可切换方向提醒、主播雷达、沉浸模式、清怪暂停、弹幕投射和自动对话。" width="900">

## 功能图解

### 方向提醒与主播雷达

- **方向提醒**默认开启，无需下载地图。游戏小地图边缘的 30° 弧光跟随攻略里角色箭头的朝向。请把两边的小地图都设为北向固定。
- **主播雷达**可在首页单独开启。头像旁的指针指向主播，靠近时换成波纹。距离只算水平直线，看到「异层」时请核对楼层。距离取整为 0 或 1 米时，徽章暂时隐藏。
- **相隔较远时**，在 **跑图辅助 → 方向与雷达 → 定位地图** 点 **下载地图**。安装后约 45 MB，可离线定位，无需安装 BetterGI。没有全图时，两张小地图需要有重叠地形才能匹配。

<details>
<summary>查看方向与雷达设置、地图导入和小地图校准</summary>

推荐使用 1920 × 1080 窗口化或无边框模式。按游戏操作方式选择 **键鼠布局** 或 **手柄布局**。锅锅会自动寻找视频小地图。画面有黑边或识别不准时，点 **画面校准**，从视频小地图圆心拖到圆周。

在 **主播徽章** 拖动滑块，分别设置常规和近距离的不透明度。常规默认 100%，约 23 米内默认 75%。点 **近距离投影** 可以预览 8 秒。

<img src="docs/assets/tools.png" alt="方向与雷达设置。上方可对比 73 米和 6 米的徽章，下方可下载地图或校准两侧小地图。" width="880">

已有地图可点 **自动检测** 或 **选择全图**。网络受限时可[导入离线包](docs/vision.md#定位地图)。全图、城镇和地下图层来自 [BetterGI 资源仓库](https://github.com/babalae/bettergi-libraries)和 [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28)。

</details>

### 悬浮播放与续播

浮窗默认固定在左下角。点击或拖动标题栏下方的进度条就能跳转。点 **网页** 可切换分 P、字幕和画质。下次在 **攻略库 → 播放历史** 点 **继续播放**，就能回到上次保存的分 P 和进度。

<img src="docs/assets/player.png" alt="悬浮播放器标题栏显示进度、播放、静音、倍速和网页入口。" width="760">

**浮窗挡住了地图或按钮？** 按 `0` 进入沉浸模式，浮窗不透明度降至原来的 24%，点击会落到游戏里，方向和雷达仍可用。按 `9` 会完全隐藏浮窗，同时暂停小地图识别。

在 **跑图辅助 → 悬浮窗** 可让光标周围留出一个圆孔。关闭 **固定在左下角** 后，还可以拖动、缩放浮窗，或让它在沉浸时跳到对角。

<img src="docs/assets/floating.png" alt="悬浮窗设置中的沉浸模式、光标挖孔和跳到对角。" width="760">

<details>
<summary>登录 B 站、保存进度与从首页启动原神</summary>

需要账号权限时，在首页点 **登录 B 站**，在官方网页完成登录后点 **完成并关闭**。若已打开攻略，请重新打开视频。锅锅默认开启可用的中文字幕、关闭视频弹幕，并优先选择账号可用的最高画质。

可在攻略库收藏视频。锅锅约每 10 秒记录当前分 P 和播放进度，正常关闭浮窗或退出时再保存一次。直播无法续播。详见[悬浮播放器](docs/player.md)。

想从首页启动原神，可在 **偏好设置 → 原神程序** 选择 `YuanShen.exe` 或 `GenshinImpact.exe`。

</details>

### 清怪暂停

默认情况下，读到「先清怪再出发」这样的字幕，锅锅就会暂停视频并淡化浮窗。打完按 `~` 继续。想听完后半句，可以在 **跑图辅助 → 清怪暂停** 把 **暂停延迟** 设为 `1.5` 秒。

<img src="docs/assets/cues.png" alt="默认触发关键词是暂停、清怪、镇守，暂停延迟为 0 秒。" width="760">

最多可设 10 个关键词，延迟范围为 0–60 秒。支持网页字幕、SRT、WebVTT 和 B 站 JSON。字幕直接压在画面里时，需要安装 Windows 中文 OCR 包。[查看字幕规则和测试示例](docs/cues.md)

### 弹幕投射

在 **跑图辅助 → 弹幕投射** 开启投射，切回游戏按 `8` 打开 B 站弹幕。弹幕会在游戏里滚动，经过小地图、雷达和浮窗时从下方穿过。视频暂停时，弹幕也停在原处。

<img src="docs/assets/danmaku.png" alt="弹幕投射示例。选择屏幕上方，弹幕区占画面高度的 20%。" width="760">

弹幕可放在屏幕上方或下方。图中的弹幕区占画面高度的 20%，**弹幕密度**默认 38%，可调至 5%–100%。关掉投射，弹幕回到浮窗。再按 `8`，两边都不显示。[查看弹幕设置](docs/player.md#字幕和弹幕投射)

### 自动对话

在 **跑图辅助 → 自动对话** 允许启用后，切回原神或崩坏：星穹铁道，按 `-` 开始或停止。锅锅识别到继续标记后会点击推进对白，无需打开播放器。只有单独开启 **自动选择普通选项** 后，锅锅才会按 `F` 选择默认选项。[查看识别条件](docs/input.md#自动对话)

> [!WARNING]
> 自动对话默认关闭。连续按键可能误选后续选项，自动输入也可能带来账号风险。请先了解游戏规则，使用时留意画面。切出游戏会停止自动对话，按 `Ctrl + Shift + F12` 可紧急停止。

## 下载

[**正式版 v0.2.6**](https://github.com/derpt2023/GuoGuo/releases/tag/v0.2.6) · [更新内容](docs/releases/0.2.6.md) · [所有版本](https://github.com/derpt2023/GuoGuo/releases)

| 便携包 | 适用环境 |
| --- | --- |
| [`GuoGuo_0.2.6_windows-x64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x64.zip) | 推荐给大多数 Intel 和 AMD 电脑 |
| [`GuoGuo_0.2.6_windows-x86.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-x86.zip) | 32 位 Windows 或需要运行 32 位程序的电脑 |
| [`GuoGuo_0.2.6_windows-arm64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/GuoGuo_0.2.6_windows-arm64.zip) | Windows on Arm，需原生 .NET Framework 4.8.1，待实机验证 |

需要 Windows 10 / 11、.NET Framework 4.8 或更高版本和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。以上程序尚未签名。请从 [GitHub Releases](https://github.com/derpt2023/GuoGuo/releases) 下载，手动校验时可对照 [SHA256SUMS.txt](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.6/SHA256SUMS.txt)。

<details>
<summary>软件更新与手动升级</summary>

锅锅默认在启动时查询 GitHub 上的最新正式版。在 **偏好设置 → 软件更新** 可以关闭自动检查，或随时点 **检查更新**。有新版时，点 **下载并更新** 并确认。锅锅会下载与当前程序架构相同的便携包，核对 SHA-256，校验通过后退出，在原目录更新并重新启动。攻略库、偏好设置和地图都会保留。

使用 v0.2.4 或 v0.2.5 的玩家可直接在锅锅内更新。从更早版本升级或手动更新时，请先退出锅锅，将完整便携包解压到原目录，确保 `GuoGuo.exe` 和 `GuoGuo.Keys.exe` 一起更新。

</details>

## 默认快捷键

切回游戏即可使用。数字键用键盘顶排，`~` 是 Esc 下方的按键，不用按 Shift。

| 功能 | 键盘 | 鼠标 / XInput 手柄 |
| --- | --- | --- |
| 播放或暂停 | `~` | X1 / LB + A |
| 快退或快进 5 秒 | `5` / `6` | LB + 左 / 右 |
| 切换倍速 | `=` | LB + 上 |
| 开关 B 站弹幕 | `8` | |
| 显示或隐藏浮窗 | `9` | X2 / LB + Y |
| 沉浸穿透 | `0` | LB + X |
| 自动对话 | `-` | LB + 下 |
| 静音 | `Ctrl + M` | LB + B |
| 紧急停止对话、暂停视频并退出沉浸 | `Ctrl + Shift + F12` | Back + Start |

<details>
<summary>如何改绑快捷键？游戏里按键没反应怎么办？</summary>

在 **快捷键** 页修改后点 **保存绑定**。游戏内默认使用普通权限，无需开启 **在其他应用中启用**。若按键与游戏冲突，请换一个组合键，并为游戏保留单键 `F`。

<img src="docs/assets/keys.png" alt="快捷键绑定页。一个动作可以同时绑定键盘、鼠标侧键和 XInput 手柄，修改后点保存绑定。" width="760">

若游戏以管理员身份运行且按键仍无效，可点 **快捷键 → 启用游戏热键**，核对 Windows 提示中的 `GuoGuo.Keys.exe` 和解压路径后确认。只有该组件请求管理员权限，修改绑定后需重新启用。[查看兼容组件与随锅锅启动设置](docs/input.md#游戏以管理员身份运行时)

</details>

## 隐私与数据

锅锅在本机处理画面，不上传游戏截图。雷达工作时默认保留最近 30 秒的小地图裁剪图。在 **偏好设置 → 本地数据** 把截图保留时长设为 `0`，即可只在内存中识别。

打开链接不会自动下载视频文件。WebView2 会直接连接 B 站及其内容服务，可能保留网页和媒体缓存。请勿公开分享个人数据目录。

<details>
<summary>查看数据位置、缓存清理与攻略库迁移</summary>

| 数据 | 默认位置或用途 |
| --- | --- |
| 配置、攻略库、备用头像 | `%LOCALAPPDATA%\GuoGuo\Data\library.json`，备份在同目录的 `library.json.bak` |
| B 站登录与网页缓存 | 登录窗和播放器共用 `Browser`，启动器单独使用 `Launcher` |
| 版本检查 | 连接 GitHub 获取发布信息。自动检查可在 **偏好设置 → 软件更新** 关闭 |
| 雷达定位截图 | 数据目录下的 `RadarFrames`，仅保存游戏和视频小地图的 JPEG 裁剪图 |
| 定位地图 | 按需下载或导入到数据目录下的 `Maps\Teyvat-1.0.28`，可在 **定位地图 → 更改位置** 单独指定下载目录 |
| 存储位置 | 更改后记录在 `%LOCALAPPDATA%\GuoGuo\location.txt` |
| 本地视频、字幕与手动选择的全图 | 原文件留在原处。历史记录含视频路径或网页地址 |

在攻略库点 **×** 并确认后，会移除该条记录、进度和收藏，保留本地原文件和浏览器缓存。

雷达每秒最多保存一对小地图，保留时长最多可设为 120 秒。程序运行时定期清理过期截图，并按 120 对、32 MiB 的上限淘汰旧图。文件占用可能延迟清理。

**更改存储位置**后，重启锅锅生效。选择新目录会拷贝攻略库，选择已有攻略库可以切换到该库。旧目录保留，浏览器登录状态不随库迁移。

</details>

## 从源码构建

在 Windows PowerShell 5.1 或 PowerShell 7 中进入源码目录。首次构建从 NuGet 获取固定版本的 WebView2 SDK 并校验下载文件。编译使用系统 .NET Framework 编译器，无需安装 Node、Visual Studio 或独立 .NET SDK。

```powershell
.\build.ps1 -Test -Pack
.\dist\win-x64\GuoGuo.exe
```

使用 `-Arch x86` 或 `-Arch arm64` 更改架构。交互检查、取帧测试和布局预览见[开发说明](docs/development.md)。

## 已知限制

- 方向和雷达需要游戏在前台、浮窗可见。独占全屏、遮挡、低画质或旋转的小地图可能影响识别。地下或分层地图可能误判，距离不含高差和绕行路程。
- 字幕缺失、遮挡或重复可能导致漏停或误停。直播能否暂停、快进和变速取决于站点播放器。
- 站内画质、登录和弹幕受账号权限、页面结构及网络影响。锅锅按需读取 UP 主公开头像。使用公开弹幕列表时，内容可能与账号过滤设置不同。

## 文档

| 主题 | 使用指南 |
| --- | --- |
| 初次使用 | [便携包快速入门](docs/QuickStart.txt) · [下载与更新](#下载) |
| 播放与字幕 | [悬浮播放器](docs/player.md) · [清怪暂停](docs/cues.md) |
| 地图与方向 | [小地图校准与主播雷达](docs/vision.md) |
| 输入 | [键位、手柄与自动对话](docs/input.md) |
| 开发 | [从源码构建](#从源码构建) · [模块、构建和测试](docs/development.md) |
