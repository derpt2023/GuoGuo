# 开发和验证

锅锅是一个 Windows Forms 桌面应用。启动器使用本地 HTML、CSS 和 JavaScript。播放网页由另一个 WebView2 实例负责。所有 C# 文件使用系统 .NET Framework 的 C# 5 编译器，程序不依赖本地 HTTP 服务。

## 构建

在 Windows 10 或 11 的 64 位 PowerShell 中进入仓库根目录，安装 .NET Framework 4.8 及 WebView2 运行时。首次运行脚本时需要访问 NuGet。

```powershell
.\build.ps1                                  # 构建 x64
.\build.ps1 -Test -Pack                      # 运行检查，生成便携包
.\build.ps1 -TestMaps                        # 通过启动器联网下载地图，校验并测试定位
.\build.ps1 -TestUpdates                     # 通过偏好设置向 GitHub 查询最新正式版
.\build.ps1 -Preview                         # 打开测试窗口并生成启动器截图
.\build.ps1 -Arch x86 -Test -Pack
.\build.ps1 -Arch arm64 -Pack                # 在 ARM64 电脑上另行验证
```

脚本使用 Windows 自带的 WinRT 元数据调用 OCR，从 Microsoft.Web.WebView2 1.0.3537.50 中取 WinForms 组件和对应架构的加载器。`.cache/webview2` 是开发依赖缓存。程序和归档文件输出到 `dist`。本地发布前请确认没有运行中的同一份程序，以免 DLL 写入失败。

## 模块

| 路径 | 负责的功能 |
| --- | --- |
| [Program.cs](../src/Program.cs) | 单实例、运行时检测与入口 |
| [UI](../src/UI) | 首页、攻略库、偏好设置、快捷键和校准画布 |
| [Shell](../src/Shell) | 窗口生命周期、消息分发、播放会话和屏幕投影 |
| [Player](../src/Player) | 网址白名单、网页播放、字幕、UP 主头像、弹幕与浮窗外观 |
| [Maps](../src/Maps) | 提瓦特地图清单、按需下载、离线导入和增量修复 |
| [Updates](../src/Updates) | 查询正式版本、选择同架构的发布包、校验更新文件 |
| [ApplyUpdate.cs](../tools/ApplyUpdate.cs) | 等待锅锅退出，替换应用文件并重启 |
| [Vision](../src/Vision) | 小地图图像处理、方向解析、地形匹配与指示器 |
| [Input](../src/Input) | 键鼠、手柄、前台游戏检测和自动对话 |
| [PlaybackKeys.cs](../tools/PlaybackKeys.cs) | 可选的独立游戏热键组件，仅处理播放、沉浸和小窗弹幕的键盘绑定 |
| [Core](../src/Core) | JSON 攻略库、文件迁移、画面字幕识别、战斗规则与弹幕排布 |

### 数据流

- 启动器只加载打包目录中的 `index.html`。`Actions.cs` 接受来自该文档的消息。播放器使用独立的用户数据目录，远程网页报告播放状态和文字，不能调用启动器的文件、配置或输入命令。
- 登录窗和播放器通过 `BiliProfile` 使用同一个 WebView2 常规配置。登录页关闭网页消息和密码自动保存。播放器脚本从站内控件设置弹幕与清晰度。
- `Tracking.cs` 每 160 毫秒尝试采样，上一帧还在处理时直接跳过。只有游戏处于前台、浮窗可见并启用雷达时才读取游戏小地图。方向提醒只需要攻略视频像素。默认地图布局下，单独读图时仅传输包含左上角的窄条，OCR、校准和自定义区域使用完整视频帧。
- `Navigator.Observe` 快速更新视频箭头。独立的后台任务调用 `Navigator.Match`，根据双方在全图、城镇或附近地下图层中的坐标计算距离，必要时尝试多种缩放比例匹配重叠地形。截图保存在 `RadarFrames`，可单独关闭。详见[视觉模块](vision.md)。
- [RadarBadge.cs](../src/Vision/RadarBadge.cs) 共用一套绘制逻辑生成预览和游戏内徽章。`MapMatch.Nearby` 决定采用哪一档不透明度。半透明时先将头像、标记和距离绘制到可复用的小位图，再整体合成。[badge.js](../src/UI/badge.js) 通过 CSS 实时调整预览，松开滑块后保存偏好。
- [DialogCadence.cs](../src/Input/DialogCadence.cs) 分开管理继续标记与选项的点击间隔。每次点击后重新采样两帧，计时器延迟时不会补发点击。[DialogReader.cs](../src/Input/DialogReader.cs) 在一次自动对话期间复用对白区和选项区的位图。
- `Playback.cs` 把文字交给 `Cues.Accept`。3 秒内没有文字字幕时，启用 OCR 可按至少 400 毫秒的间隔识别画面下部约 29%。玩家恢复播放时清除清怪暂停的淡化效果，沉浸状态保持不变。
- [FloatingWindow.cs](../src/Player/FloatingWindow.cs) 的 `DisplayOpacity` 每次从已保存的不透明度重新计算显示值。沉浸模式乘以 0.24，清怪暂停且开启淡化时再乘以 0.5，最低为 0.07。退出任一模式只解除对应效果。沉浸时浮窗同时启用鼠标穿透和禁止激活的窗口样式。
- `PlayerChrome.cs` 根据窗口宽度和 DPI 计算标题栏、按钮和进度条的位置。`FloatingWindow.cs` 处理按下和拖动，松开进度条时发送一次跳转指令。
- `Projection.cs` 每 500 毫秒检查播放和前台状态。游戏上方的透明窗口不获取焦点。方向提醒单独运行时只更新小地图周围。雷达和弹幕共用投影窗口。[Danmaku.cs](../src/Core/Danmaku.cs) 只在入场时分配轨道，绘制前裁掉圆形小地图和浮窗范围。遮挡时继续更新横坐标，随后在弹幕之上绘制雷达和方向弧光。双开投射和站内弹幕时，`bridge.js` 隐藏当前播放器的弹幕层，保留弹幕观察、字幕和控件。关闭投射时移除隐藏标记。
- 收藏和历史共用一条记录。最近的 150 条未收藏记录和全部收藏保留在本地。播放中约每 12 秒写入进度，正常关闭时也会保存。配置写入使用同目录临时文件和替换操作。

### 应用内更新

[SoftwareUpdate.cs](../src/Shell/SoftwareUpdate.cs) 处理「偏好设置 → 软件更新」中的自动检查开关、手动检查和安装确认。启动时是否检查由 `Preferences.autoUpdate` 控制，默认开启。检查和下载期间可以取消，准备替换阶段会停用取消按钮。地图下载或导入期间请先完成或取消地图任务。

[ReleaseClient.cs](../src/Updates/ReleaseClient.cs) 读取 [GitHub 最新正式版](https://github.com/derpt2023/GuoGuo/releases/latest) 的发布信息，只接受 `v主版本.次版本.修订号` 标签。比较版本时使用数字。草稿、预发布版和版本号不高于当前程序的发布均不会触发安装。

更新按当前程序的架构选择附件。例如，64 位系统上运行 x86 版时仍下载 x86 包。ARM64 构建使用 `GG_ARM64` 条件符号。下载地址由仓库、标签和文件名组合，必须与 GitHub 给出的地址一致。用户确认后核对包长度及 GitHub 返回的 SHA-256 摘要。`SHA256SUMS.txt` 也随版本发布，供手动核对。

[UpdateSession.cs](../src/Updates/UpdateSession.cs) 将更新包和主程序内嵌的更新组件写入应用目录下的 `.guoguo-update-<标识>`。组件先调用 [UpdatePackage.cs](../src/Updates/UpdatePackage.cs) 将程序文件解压到 `new`，只接受便携包根目录的指定文件和 `UI` 目录下允许的资源，并校验主程序的程序集名称、版本和架构。准备完成后，组件发送 `READY`。只有收到启动器发来的 `APPLY` 且原进程已退出，才会替换文件。

更新组件将待替换的文件备份到 `old`，先安装依赖，再安装主程序。替换或启动进程失败时，按相反顺序尝试恢复。恢复不完整时请保留报错中的备份目录。新程序启动后按会话标识清理临时文件。

### 发布版本

1. 更新 [Program.cs](../src/Program.cs) 的程序集版本和文件版本，同步快速入门、双语 README 的下载链接，并在 `docs/releases/<版本>.md` 编写本次发行说明。版本号示例为 `0.2.4`，对应的 Git 标签为 `v0.2.4`。
2. 检查三种架构的构建。`-Pack` 用程序集版本的前三段生成 `GuoGuo_<版本>_windows-<架构>.zip`。调整发布包目录或依赖时，先检查已发布版本的 `UpdatePackage` 能否接受新版文件清单。
3. 在 `main` 上提交变更，确认工作区干净。在仓库根目录运行 [Publish.ps1](../tools/Publish.ps1) 的 `-PrepareOnly` 模式即可仅在本机准备发布文件。脚本构建三种架构，运行 x64、x86 测试，核对归档内的文件，生成 `dist/SHA256SUMS.txt` 并记录本次提交和各包摘要。这一步不会推送或创建远程标签。

```powershell
.\tools\Publish.ps1 -PrepareOnly
```

确认发布后，用具备仓库发布权限的 GitHub CLI 登录。首次使用可运行 `gh auth login`。若 `gh` 不在 PATH 中，给脚本传入 `-Gh` 指定其完整路径。

```powershell
.\tools\Publish.ps1 -UsePrepared
```

`-UsePrepared` 会检查提交和安装包摘要是否仍与本机准备时一致。也可以在确认发布后直接运行 `.\tools\Publish.ps1`，在一次调用中完成构建、测试和发布。脚本将提交和版本标签一并推送至 `derpt2023/GuoGuo`，在草稿中逐项校验三份便携包和校验清单，全部通过后公开发布。完成后请核对[发布页](https://github.com/derpt2023/GuoGuo/releases/latest)及「偏好设置 → 软件更新」中的版本。

### 地图清单

[MapLibrary.cs](../src/Shell/MapLibrary.cs) 管理目录和地图切换。自动检测只查本地文件。点击下载后，`MapSource` 优先从 [BetterGI 资源仓库](https://github.com/babalae/bettergi-libraries)的固定提交读取全图，按字节范围从 [NuGet 1.0.28](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28) 分组读取图层。两处来源互为备用。离线导入复用相同的偏移索引和文件校验。

构建时嵌入 [teyvat.tsv](../src/Maps/teyvat.tsv)。清单记录文件名、规范化长度和 SHA-256、压缩数据偏移、压缩长度与解压长度。JSON 的换行统一为 LF。`MapInstaller` 只写入清单内校验通过的文件，全部就绪后标记完成。普通构建无需安装 Python 或下载地图。

如需重新生成清单，将 NuGet 原始包保存到下列位置后，用 Python 3 运行[生成脚本](../tools/map_catalog.py)。脚本会先核对整个包的 SHA-256。更新上游版本时，同步核对脚本中的摘要、`MapCatalog` 中的版本、包大小和 GitHub 提交，以及测试中的图层数量。

```powershell
python tools/map_catalog.py .cache/bettergi.assets.map.1.0.28.nupkg
.\build.ps1 -Test -TestMaps
```

### 独立游戏热键组件

`build.ps1` 将 [PlaybackKeys](../tools/PlaybackKeys.cs) 和必要的输入模块编译为 `GuoGuo.Keys.exe`。用户点击「启用游戏热键」时，[GameKeySession](../src/Shell/GameKeySession.cs) 通过 `runas` 请求 Windows 管理员权限。组件不引用 WebView2，不向游戏发送输入。启动器、浏览器、自动对话和文件操作保留原权限。用户取消授权或组件退出时，主程序继续使用普通快捷键。

启动参数依次为父进程 PID、32 位十六进制会话标识和键盘绑定。[MediaBindings.cs](../src/Input/MediaBindings.cs) 按 `播放:沉浸:小窗弹幕` 分组，同组多个十进制 `Chord.Identity` 用逗号隔开。默认值 `192,704:48:56` 对应 `~`、`Shift+~`、顶排 `0` 和顶排 `8`。空组保留占位，末尾空组会省略。

组件程序集主版本 3 支持三组绑定。主程序遇到版本 2 时只传前两组，更早版本只传播放组，其余动作仍由主程序处理。新版组件也接受旧版启动器的参数。读取没有 `chatToggle` 的旧偏好时，若 `8` 已被占用，则保留原有键位并将新动作留空。

两个进程通过本次会话的 `Local\GuoGuo-<标识>-<名称>` 命名事件通信。主程序创建事件，组件仅以所需的等待或修改权限打开。

| 事件 | 复位方式 | 用途 |
| --- | --- | --- |
| `ready` | 手动 | 组件完成初始化，主程序停止重复接收已移交的游戏内键盘动作 |
| `active` | 手动 | 主程序确认组件就绪且播放器存在，允许组件检查游戏前台状态 |
| `stop` | 手动 | 主程序要求组件退出，关闭组件、退出锅锅或改变任一组键盘绑定时触发 |
| `toggle`、`immersive`、`chatToggle` | 自动 | 组件通知主程序切换播放、沉浸或小窗弹幕，主程序复核前台游戏后调用 `Shortcut` |

组件只请求父进程的 `SYNCHRONIZE` 权限，父进程结束时自动退出。只有 `active` 有效、支持的游戏位于前台且未检测到正在编辑时才接收键盘绑定。一个 [GameMediaKeys](../src/Input/GameMediaKeys.cs) 消息窗口共用 Raw Input、`WM_HOTKEY` 和约 25 毫秒一次的按键状态轮询。物理扫描码 `0x29` 兼容常见键盘 Esc 下方的按键。各通道检测按下边沿，再按键位合并 120 毫秒内来自不同通道的同次按键，同一通道的下一次独立按下仍可触发。程序不记录输入文字。

如需排查，可在应用目录放一个空的 `diagnostics.enabled` 文件。启动时若文件修改时间不超过 20 分钟，会将前台状态、播放器时间、匹配读数和热键事件写入当前数据目录的 `playback-test.log`。可通过 `toggle game component`、`immersive game component` 和 `chatToggle game component` 区分三个组件通知。窗口期结束后自动停写，普通运行不创建日志。诊断后可移除上述文件。

### 添加功能

新增开关时，在 `Preferences` 给出默认值和校验，再接入 `src/UI/app.js` 和 `Launcher.Configure`。对新的键盘动作同步更新 `Hotkeys.Defaults`、`keyNames` 和快捷键测试。不要将需要可信来源的命令加到播放器消息通道中。

## 测试

`-Test` 运行合成小地图匹配、地图清单、浮窗布局、记录移除提示、字幕解析、清怪暂停、沉浸与清怪淡化叠加、热键校验、对话标志、弹幕遮挡、存储迁移和损坏恢复测试。有中文识别包时同时核对 OCR 结果。`-Preview` 会短暂打开启动器和投影，检查布局和开关持久化，更新 `docs/assets` 中的截图。

[UpdateTests.cs](../tests/UpdateTests.cs) 使用模拟的发布信息与临时目录，覆盖版本号比较、架构选择、自动检查偏好、文件校验和异常路径拒绝。测试还会模拟重启失败，检查旧程序能否还原、用户文件能否保留。`-Test` 还会从 [UpdateFixture.cs](../tests/UpdateFixture.cs) 编译两个测试程序，在临时目录中执行一次从 0.0.1 到 0.0.2 的升级，验证原程序退出、替换、新程序启动及临时目录清理。运行这些测试无需 GitHub 发布权限。

[ProjectionTests.cs](../tests/ProjectionTests.cs) 对比有遮挡和无遮挡的两组画面，检查小地图圆角外是否可见、整行被盖住后是否继续移动、重新出现时的坐标和字形是否一致。还会检查不同图层上的近距离隐藏条件和相对方位。

[UpdateTests.cs](../tests/UpdateTests.cs) 校验版本比较、文件摘要、路径限制和失败回滚。在临时目录运行两个不同版本的测试启动器，通过真实的内嵌更新组件完成进程退出、替换、重启及清理，原有安装和玩家数据保持不变。

`-Test` 检测到 `.cache/bettergi.assets.map.1.0.28.nupkg` 时，还会验证离线导入、取消后续传和损坏修复。`-TestMaps` 使用临时数据目录，禁用本机 BetterGI 自动检测，点击启动器中的下载按钮，校验 322 个文件并用已知坐标验证定位。此项测试需要联网。

播放集成检查使用临时目录和独立 WebView2 配置，不会启用自动对话。选择正常播放、前十秒有明显画面变化的本地 MP4，时长至少 12 秒。测试会生成临时 SRT，检查左下角固定、自动暂停、手动恢复播放与不透明度、取帧、快进、倍速、穿透和进度保存。B 站测试先打开登录页，核对播放器是否沿用相同的持久配置。全程使用临时数据，不需要账号。

```powershell
.\build.ps1 -TestVideo 'D:\Videos\sample.mp4'
.\build.ps1 -TestVideo 'https://www.bilibili.com/video/BV1ssmozgE9k/'
```

传入直播间网址时，测试最多等待约 20 秒，只统计读取到的消息数量。未收到消息可能是房间安静、未开播、网页要求登录或聊天结构变化。测试不发送弹幕。

### 验证边界

自动化测试不会启动游戏，也不会向游戏发送输入。热键测试向测试窗口投递 Windows 热键消息，覆盖物理扫描码、重复注册、跨通道去重、失焦释放和轮询回退。合成全图测试覆盖两个没有重叠地形的位置。若检测到支持抽查的本地全图版本，还会验证已知坐标的远距离匹配。生成 ARM64 便携包后需在对应硬件上验证。

### 首次实机检查建议

1. 在窗口化游戏中确认左下角浮窗置顶。分别测试普通模式与独立组件下的 `~`、`Shift+~` 和自定义播放键。将不透明度设为 100%，按 `0` 后应降至 24% 且鼠标点击穿透。若此时触发清怪暂停并开启半透明，应降至 12%。恢复播放后应回到 24%，再按 `0` 回到 100%。按 `8` 切换 B 站弹幕，确认投射和默认偏好保持不变。换绑后重新启用组件，确认三个动作独立生效，按住不连发。用 `9` 验证隐藏和恢复。
2. 保持双方小地图固定北向，从相同传送点附近开始。先核对箭头、镜头方向、圆周和地形匹配，再测试远离及接近。在同层相距数米时旋转镜头，核对波纹方位。确认距离取整至 1 米时徽章隐藏，回到 2 米时恢复。检查过期截图清理，设为 0 后确认不再写入新图。
3. 使用已知时间轴的攻略试验暂停、继续和进度条点击与拖动。双开投射和站内弹幕后，确认弹幕只在游戏中滚动。观察弹幕经过小地图、雷达和浮窗时的遮挡，移出后应保持原轨道与速度。关闭投射时确认浮窗恢复弹幕，再次投射后关闭站内弹幕，确认两边清空。
4. 自动对话需单独评估输入风险。先保持选项选择关闭，确认停止键和失焦处理有效。不要在有不可逆选择的剧情中试验。
