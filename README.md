<div align="center">

<img src="src/UI/logo.svg" alt="锅锅" width="100">

# 锅锅 GuoGuo

跟着视频跑图。攻略悬浮在游戏上方，暂停、回看、找方向都不用切屏。

![Preview](https://img.shields.io/badge/preview-0.1.0-00977b?style=flat-square&labelColor=203139)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-2384cf?style=flat-square&labelColor=203139)
![WebView2](https://img.shields.io/badge/player-WebView2-149583?style=flat-square&labelColor=203139)

简体中文 | [English](README.en.md)

[快速开始](#快速开始) · [快捷键](#默认快捷键) · [源码构建](#从源码构建) · [功能说明](#功能说明)

</div>

<img src="docs/assets/home.png" alt="锅锅首页，可粘贴视频地址或选择本地文件" width="900">

## 功能

### 在游戏里看攻略

- **悬浮播放器** — 打开 B 站视频、直播或本地文件。拖动、缩放、置顶和调节透明度，按星标收藏，下次从上次的位置继续。
- **沉浸模式** — 隐藏网页和窗口边框，点击穿透到游戏。可让圆孔跟随光标，或让浮窗跳到屏幕对角。遇到清怪字幕，窗口会暂时变淡。
- **字幕自动暂停** — 识别到清怪提示后，三分钟内再出现开宝箱或拿奖励的提示就暂停。支持网页字幕、SRT、WebVTT、B 站 JSON 和 Windows 中文 OCR。

### 跟上视频里的路线

- **方向提醒** — 读取小地图中心箭头和镜头朝向。字幕说“左转”时，地图圆周上的 55° 弧光会指向相应方向。
- **主播雷达** — 匹配视频与游戏小地图，在屏幕边缘显示头像和方向箭头。接近时出现波纹，无法可靠匹配时隐藏。
- **弹幕投射** — 把直播网页中出现的文字投射到游戏画面。可调位置、字号、速度和透明度，经过浮窗、小地图和雷达时自动避让。
- **自动对话** — 在原神和崩坏：星穹铁道中识别对白并发送鼠标点击。自动选择普通选项需要单独开启。

> [!WARNING]
> 自动对话默认关闭。开启后会产生真实输入，可能误点、改变剧情选择或带来账号风险。请先了解游戏规则，使用时留意画面。切走游戏会停止，默认按 `Ctrl + Shift + F12` 可紧急停止。

## 快速开始

1. 在 Windows 10 / 11 上完整解压便携包，双击 `GuoGuo.exe`。请保留同目录的 `UI` 和 DLL 文件。需要 .NET Framework 4.8 或更高版本及 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。
2. 粘贴视频链接、BV 号或直播间地址，点 **开始跑图**。也可点 **本地视频** 选择文件。推荐 H.264 MP4。
3. 启动原神，使用窗口化或无边框模式。也可以在 **偏好设置** 选择 `YuanShen.exe` 或 `GenshinImpact.exe`，之后从首页手动启动。
4. 让游戏和攻略都显示北向固定的小地图。打开 **跑图辅助 → 方向与雷达**，用 **投影预览** 检查位置。视频中有黑边或裁剪时，在 **校准视频小地图** 中从圆心拖到圆周。
5. 回到游戏，按 `0` 切换沉浸。需要登录 B 站、选分 P 或调整画质时，先退出沉浸，点浮窗上的 **网页**。

| 便携包 | 适用环境 | 本版验证 |
| --- | --- | --- |
| `GuoGuo_0.1.0_windows-x64.zip` | 大多数 Intel 和 AMD 电脑 | 启动器、投影、本地视频、B 站视频 |
| `GuoGuo_0.1.0_windows-x86.zip` | 32 位环境或兼容需求 | 本机 32 位进程与本地视频 |
| `GuoGuo_0.1.0_windows-arm64.zip` | Windows on Arm，需原生 .NET Framework 4.8.1 | 已编译，待 ARM64 实机验证 |

当前是未签名的本地预览版。仓库中保留源码，便携包由构建脚本生成在 `dist`。

## 默认快捷键

| 功能 | 键盘 | 鼠标 / XInput 手柄 |
| --- | --- | --- |
| 播放或暂停 | `~` | X1 / LB + A |
| 快退或快进 5 秒 | `5` / `6` | LB + 左 / 右 |
| 切换倍速 | `=` | LB + 上 |
| 显示或隐藏浮窗 | `9` | X2 / LB + Y |
| 沉浸穿透 | `0` | LB + X |
| 自动对话 | `-` | LB + 下 |
| 静音 | `Ctrl + M` | LB + B |
| 紧急停止 | `Ctrl + Shift + F12` | Back + Start |

默认在游戏或浮窗处于前台时响应。要在其他程序里控制播放，请在 **快捷键** 页开启全局范围。快捷键会继续传给游戏，绑定时请避开已占用的按键。

## 配置与隐私

| 数据 | 默认位置或用途 |
| --- | --- |
| 配置、攻略库、雷达头像 | `%LOCALAPPDATA%\GuoGuo\Data\library.json`，保留上一版 `.bak` |
| 浏览器缓存与登录会话 | 数据目录内的 `Browser` 和 `Launcher` 两个独立目录 |
| 目录位置 | 更改路径后记在 `%LOCALAPPDATA%\GuoGuo\location.txt` |
| 本地视频和字幕 | 原文件留在原处，历史记录含文件路径或网页地址 |
| 识别画面 | 在内存中处理小地图、播放器画面和对话区域，锅锅不保存截图、不上传游戏画面 |

在 **偏好设置 → 存储位置** 修改路径。选择新目录时会拷贝当前攻略库，选择已有攻略库时可切换到该库。旧目录会保留，重启后生效。浏览器登录状态不随库迁移。请勿公开上传个人数据目录。

锅锅使用系统 WebView2，播放 B 站内容时由网页直接连接站点及其内容服务。自动对话通过 Windows 输入接口工作，程序不读取游戏进程内存。

## 从源码构建

使用 Windows PowerShell 5.1 或 PowerShell 7。首次构建从 NuGet 获取固定版本的 WebView2 SDK，并校验下载文件。编译使用系统 .NET Framework 编译器，不需要安装 Node、Visual Studio 或单独的 .NET SDK。

```powershell
git clone https://github.com/derpt2023/GuoGuo.git
Set-Location GuoGuo
.\build.ps1 -Test -Pack
.\dist\win-x64\GuoGuo.exe
```

在已有本地工作区中可直接从 `.\build.ps1` 开始。使用 `-Arch x86` 或 `-Arch arm64` 更改架构。交互检查、取帧测试和布局预览见[开发说明](docs/development.md)。

## 已知限制

- 小地图识别采用轻量的视觉模板和地形梯度匹配。双方需处于相近位置，画面比例、镜头、缩放、遮挡和低画质都会影响结果。不能跨地图定位或估算准确米数。
- 独占全屏可能遮挡投影。自动对话和实时导航已做静态截图与合成测试，仍待实际游戏验证。
- 直播投射依赖页面提供聊天文本。已验证模拟消息和弹幕避让，尚未确认公开直播间的真实消息接收。网站改版、登录要求、网络和系统解码器会影响播放与字幕。
- 画面字幕需要 Windows 中文 OCR 包。识别不准时可导入时间轴匹配的字幕文件。

## 功能说明

<img src="docs/assets/tools.png" alt="方向提醒、主播雷达和小地图校准设置" width="840">

| 主题 | 文档 |
| --- | --- |
| 播放与字幕 | [悬浮播放器](docs/player.md) |
| 地图与方向 | [小地图校准、方向提醒和主播雷达](docs/vision.md) |
| 输入 | [键位、手柄与自动对话](docs/input.md) |
| 开发 | [模块、构建和测试](docs/development.md) |

## 参考

功能范围参考[懒人妈宝](https://www.bilibili.com/toy/mabao)和[演示视频](https://www.bilibili.com/video/BV1ssmozgE9k/)，启动流程参考 [BetterGI](https://www.bettergi.com/quickstart.html)，文档和提交格式参考 [MailX](https://github.com/GuqierMcl/MailX)。锅锅是独立开发的非官方工具。
