<div align="center">

<img src="src/UI/logo.svg" alt="锅锅" width="100">

# 锅锅 GuoGuo

在原神里跟着视频跑图。看小地图上的弧光辨方向，看主播头像找位置，遇到清怪提示自动暂停。

[![Release](https://img.shields.io/github/v/release/derpt2023/GuoGuo?sort=semver&style=flat-square&labelColor=203139&color=00977b)](https://github.com/derpt2023/GuoGuo/releases/latest)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)](https://github.com/derpt2023/GuoGuo/releases)
[![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)](https://developer.microsoft.com/microsoft-edge/webview2/)

简体中文 | [English](README.en.md)

[下载](#下载) · [快速开始](#快速开始) · [快捷键](#默认快捷键) · [文档](#文档) · [发布版本](https://github.com/derpt2023/GuoGuo/releases)

</div>

<img src="docs/assets/home.png" alt="锅锅首页，登录 B 站、打开视频和切换跑图辅助" width="900">

## 特性

### 一边玩，一边看攻略

- **悬浮播放** — 支持 B 站视频、直播和本地文件。点播时可点击或拖动标题栏下方的进度条，攻略库支持收藏和续播。可提前登录 B 站，默认开启可用的中文字幕、关闭视频弹幕，并优先选择账号可用的最高画质。
- **沉浸模式** — 按 `0` 隐藏边框，让点击穿透到游戏。不透明度降至原来的 24%，再按一次恢复。可让圆孔跟随光标，解除左下角固定后还能让浮窗跳到屏幕对角。
- **清怪暂停** — 读到「暂停」「清怪」「击败这里的魔物」等字幕就暂停并淡化浮窗。打完怪按 `~` 或自定义播放键继续，浮窗恢复原不透明度。
- **弹幕投射** — 按 `8` 开关当前 B 站视频或直播的弹幕。开启投射后，弹幕只在游戏中滚动，沿原轨道从小地图、雷达和浮窗下方穿过。关闭投射，弹幕回到浮窗。

<img src="docs/assets/player.png" alt="悬浮窗的播放、静音、倍速和进度控制" width="560">

### 跟上视频里的路线

- **方向提醒** — 读取攻略视频左上角小地图的玩家箭头，在游戏小地图圆周上用 30° 弧光标出朝向。方向只取自视频箭头。
- **主播雷达** — 在提瓦特全图上定位双方，用 UP 主头像标出方位和水平距离。靠近时，波纹指向主播。距离取整为 0 或 1 米时隐藏徽章。遇到不同地下图层时，可在「方向与雷达」查看异层提示。
- **[主播徽章](docs/vision.md#主播徽章)** — 在「跑图辅助 → 方向与雷达」拖动滑块，实时对比两档不透明度。常规默认 100%，约 23 米内默认 75%。点「近距离投影」可在屏幕上预览 8 秒。
- **[自动对话](docs/input.md#自动对话)** — 在原神或崩坏：星穹铁道中，连续两帧识别到继续标记后快速点击，最快间隔 70 毫秒。自动选择普通选项需单独开启，同一选项持续显示时只点一次。

> [!WARNING]
> 自动对话默认关闭。启用后会发送真实点击，可能误选、影响剧情或带来账号风险。请先了解游戏规则，使用时留意画面。切走游戏会停止自动对话，按 `Ctrl + Shift + F12` 可紧急停止。

## 下载

当前正式版为 **v0.2.4**。如需体验徽章不透明度调节和快速连点，请[从源码构建 v0.2.5](#从源码构建)。

| 便携包 | 适用环境 |
| --- | --- |
| [`GuoGuo_0.2.4_windows-x64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.4/GuoGuo_0.2.4_windows-x64.zip) | 推荐给大多数 Intel 和 AMD 电脑 |
| [`GuoGuo_0.2.4_windows-x86.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.4/GuoGuo_0.2.4_windows-x86.zip) | 32 位 Windows 或需要运行 32 位程序的电脑 |
| [`GuoGuo_0.2.4_windows-arm64.zip`](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.4/GuoGuo_0.2.4_windows-arm64.zip) | Windows on Arm，需原生 .NET Framework 4.8.1，待实机验证 |

需要 Windows 10 / 11、.NET Framework 4.8 或更高版本和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。以上程序尚未签名。请从 [GitHub Releases](https://github.com/derpt2023/GuoGuo/releases) 下载，手动校验时可对照 [SHA256SUMS.txt](https://github.com/derpt2023/GuoGuo/releases/download/v0.2.4/SHA256SUMS.txt)。

### 软件更新

锅锅默认在启动时查询 GitHub 上的最新正式版。在 **偏好设置 → 软件更新** 可以关闭自动检查，或随时点 **检查更新**。有新版时，点 **下载并更新** 并确认。锅锅会下载与当前程序架构相同的便携包，核对 SHA-256，校验通过后退出，在原目录更新并重新启动。攻略库、偏好设置和地图都会保留。

## 快速开始

1. **完整解压**。选择自己有写入权限的目录，保留 `UI` 文件夹、DLL 和随包附带的程序，双击 `GuoGuo.exe`。
2. **打开攻略**。首页点 **登录 B 站**，在官方网页完成登录后点 **完成并关闭**。粘贴视频链接、BV 号或直播间地址，点 **开始跑图**。也可点 **本地视频**，推荐 H.264 MP4。
3. **进入游戏**。推荐 1920 × 1080 窗口化或无边框模式。可在 **偏好设置** 选择 `YuanShen.exe` 或 `GenshinImpact.exe`，之后从首页手动启动原神。浮窗默认固定在左下角，在 **跑图辅助 → 悬浮窗** 关闭固定后可拖动和缩放。
4. **校准方向**。保持两侧小地图北向固定。打开 **跑图辅助 → 方向与雷达**，按游戏操作方式选择 **键鼠布局** 或 **手柄布局**。换攻略后，若原校准位置读不到箭头，锅锅会重新寻找小地图。若攻略画面有黑边或识别不准，点视频小地图的 **画面校准**，从圆心拖到圆周。
5. **按需启用主播雷达**。在同一页面的 **定位地图** 点 **下载地图**，无需安装 BetterGI。全图、城镇和地下图层来自 [BetterGI 资源仓库](https://github.com/babalae/bettergi-libraries)和 [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28)，安装后约 45 MB，可离线定位。已有地图可点 **自动检测** 或 **选择全图**。网络受限时可[导入离线包](docs/vision.md#定位地图)。
6. **切回游戏**。保持浮窗可见，按 `0` 进入或退出沉浸。要查看分 P、字幕或手动画质选项，退出沉浸后点浮窗上的 **网页**。

## 默认快捷键

**原神以管理员身份运行时**，在「快捷键 → 启用游戏热键」启动随包附带的 `GuoGuo.Keys.exe`，核对 Windows 提示后确认。仅该组件需要管理员权限，每次重开锅锅或修改播放、沉浸、小窗弹幕的键盘绑定后需重新启用。

| 功能 | 键盘 | 鼠标 / XInput 手柄 |
| --- | --- | --- |
| 播放或暂停 | `~` | X1 / LB + A |
| 快退或快进 5 秒 | `5` / `6` | LB + 左 / 右 |
| 切换倍速 | `=` | LB + 上 |
| 小窗弹幕 | `8` | |
| 显示或隐藏浮窗 | `9` | X2 / LB + Y |
| 沉浸穿透 | `0` | LB + X |
| 自动对话 | `-` | LB + 下 |
| 静音 | `Ctrl + M` | LB + B |
| 紧急停止 | `Ctrl + Shift + F12` | Back + Start |

`~` 是常见键盘上 Esc 下方的按键，直接按即可。游戏在前台且有播放器时，锅锅会尝试把播放、沉浸和小窗弹幕的键盘绑定注册为 Windows 热键，可能占用这些按键。遇到冲突，可在 **快捷键** 页改绑。要在其他程序中控制播放，开启 **在其他应用中启用**。

## 隐私与数据

| 数据 | 默认位置或用途 |
| --- | --- |
| 配置、攻略库、备用头像 | `%LOCALAPPDATA%\GuoGuo\Data\library.json`，备份在同目录的 `library.json.bak` |
| B 站登录与网页缓存 | 登录窗和播放器共用 `Browser`，启动器单独使用 `Launcher` |
| 版本检查 | 连接 GitHub 获取发布信息。自动检查可在 **偏好设置 → 软件更新** 关闭 |
| 雷达定位截图 | 数据目录下的 `RadarFrames`，仅保存游戏和视频小地图的 JPEG 裁剪图 |
| 定位地图 | 按需下载或导入到数据目录下的 `Maps\Teyvat-1.0.28`，可在 **定位地图 → 更改位置** 单独指定下载目录 |
| 存储位置 | 更改后记录在 `%LOCALAPPDATA%\GuoGuo\location.txt` |
| 本地视频、字幕与手动选择的全图 | 原文件留在原处。历史记录含视频路径或网页地址 |

**播放链接不会自动下载视频文件。** WebView2 可能保留网页和媒体缓存。点攻略库中的 **×** 并确认后会移除那条记录、播放进度及对应收藏，保留本地原文件和浏览器缓存。

**截图保留时长**可在 **偏好设置 → 本地数据** 调整。雷达工作时每秒最多写入一对小地图，默认保留 30 秒，最长 120 秒。设为 0 可关闭保存，仍可实时定位。程序运行时定期清理过期截图，并按 120 对、32 MiB 的上限淘汰旧图。文件占用可能延迟清理。

**更改存储位置**后，重启锅锅生效。选择新目录会拷贝攻略库，选择已有攻略库可以切换到该库。旧目录保留，浏览器登录状态不随库迁移。请勿公开分享个人数据目录。

锅锅在本机处理画面，不上传游戏截图。播放 B 站内容时，WebView2 直接连接站点及其内容服务。登录有效期由站点决定。

## 从源码构建

在 Windows PowerShell 5.1 或 PowerShell 7 中进入源码目录。首次构建从 NuGet 获取固定版本的 WebView2 SDK 并校验下载文件。编译使用系统 .NET Framework 编译器，无需安装 Node、Visual Studio 或独立 .NET SDK。

```powershell
.\build.ps1 -Test -Pack
.\dist\win-x64\GuoGuo.exe
```

使用 `-Arch x86` 或 `-Arch arm64` 更改架构。交互检查、取帧测试和布局预览见[开发说明](docs/development.md)。

## 已知限制

- 方向提醒和雷达需要游戏在前台、攻略浮窗可见。独占全屏、遮挡、低画质和小地图旋转都可能影响结果。无法可靠识别时提示会隐藏。
- 全图定位适用于所选地图覆盖的区域。距离为平面估算值，无法反映高差和绕行路线。地下或分层地图可能出现误判。
- 清怪暂停支持网页字幕、SRT、WebVTT 和 B 站 JSON。画面内嵌字幕需安装 Windows 中文 OCR 包。重复、缺失或遮挡的文字可能导致误停或漏停。
- 站内画质、登录状态和弹幕受账号权限、页面结构及网络影响。锅锅按需从 B 站图片服务器读取 UP 主公开头像，仅在当前播放器中使用。画布模式下可能采用当前分 P 的公开弹幕列表，内容可能与账号过滤设置不同。

## 文档

<img src="docs/assets/tools.png" alt="方向与雷达设置，常规与近距离主播徽章的不透明度对比预览" width="840">

| 主题 | 文档 |
| --- | --- |
| 播放与字幕 | [悬浮播放器](docs/player.md) · [清怪暂停](docs/cues.md) |
| 地图与方向 | [小地图校准与主播雷达](docs/vision.md) |
| 输入 | [键位、手柄与自动对话](docs/input.md) |
| 开发 | [从源码构建](#从源码构建) · [模块、构建和测试](docs/development.md) |

## 参考

功能范围参考[懒人妈宝](https://www.bilibili.com/toy/mabao)和[演示视频](https://www.bilibili.com/video/BV1ssmozgE9k/)，启动流程和地图定位参考 [BetterGI](https://www.bettergi.com/quickstart.html)，文档和提交格式参考 [MailX](https://github.com/GuqierMcl/MailX)。锅锅是独立开发的非官方工具。
