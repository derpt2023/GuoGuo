# 方向提醒与主播雷达

**弧光表示主播面向哪里，徽章表示主播在哪里。** 比如主播在你的东边，正向北跑，你的镜头朝南，弧光就会亮在小地图上方，徽章则出现在屏幕左侧。

## 跑图前

1. 推荐用 1920 × 1080 窗口化或无边框模式，游戏和攻略的小地图都固定北向。浮窗默认停在左下角。
2. 进入「跑图辅助 → 方向与雷达」。为游戏选择键鼠或手柄布局。点「投影预览」检查小地图圆周，预览中的方向和距离是示例。
3. 按需打开「主播雷达」。在同页的「定位地图」点「下载地图」，或[使用已有地图](#定位地图)。方向提醒不需要全图。
4. 播放到攻略中的大世界画面。默认先尝试键鼠和手柄布局，再根据青色箭头寻找剪辑时放大或移位的小地图。若视频有黑边或自动识别不准，点「画面校准」，从小地图圆心拖到圆周。手动区域优先。若换了攻略或镜头后无法识别箭头，锅锅会重新搜索并校正圆心，保留原来的手动设置。
5. 切回游戏并保持浮窗可见。小地图附近的 **30° 弧光** 跟随视频中的角色箭头。正北为 0°，正东为 90°。箭头连续约 650 毫秒无法辨认后，弧光隐藏。

手动校准可以分别设置双方小地图。X 为画面宽度的百分比，Y 和直径为画面高度的百分比。下表列出 16∶9 的初值，预设在宽屏中按画面高度等比计算。

| 布局 | 圆心 X | 圆心 Y | 直径 |
| --- | ---: | ---: | ---: |
| 键鼠 | 8.75% | 11.57% | 19.80% |
| 手柄 | 10.83% | 12.59% | 16.48% |

## 定位地图

锅锅随包附带地图清单，地图资源按需获取，无需安装或运行 BetterGI。打开 **跑图辅助 → 方向与雷达 → 定位地图**，按电脑的网络和已有文件选择一种方式。

| 方式 | 操作 |
| --- | --- |
| 在线下载 | 点 **下载地图**。锅锅从 [BetterGI 资源仓库](https://github.com/babalae/bettergi-libraries/tree/ce20c2a94215607f915250bf088fcf74616f2860/BetterGI.Assets.Map/Assets/Map/Teyvat)和 [NuGet](https://www.nuget.org/packages/BetterGI.Assets.Map/1.0.28) 获取定位需要的文件，安装后约 45 MB。 |
| 离线导入 | 在联网电脑上下载 [BetterGI.Assets.Map 1.0.28 原始包](https://api.nuget.org/v3-flatcontainer/bettergi.assets.map/1.0.28/bettergi.assets.map.1.0.28.nupkg)（约 208 MB），复制到目标电脑。点 **导入离线包**，直接选择 `.nupkg` 文件，无需解压。 |
| 已有地图 | 点 **自动检测**，优先查找锅锅下载目录内的地图，再查找本机 BetterGI 的常用安装目录。也可点 **选择全图**，指定 `Assets\Map\Teyvat\Teyvat_0_256.png`。请保留同目录的图层和配置。 |

下载和导入默认使用数据目录下的 `Maps\Teyvat-1.0.28`。可先点 **更改位置** 指定上级目录，原地图保留在原处。取消后重试会复用校验通过的文件。全部文件就绪后自动切换，可离线使用。已安装的地图有损坏时，点 **校验并修复**，或再次导入离线包。

### 城镇和地下图层

1.0.28 版的定位文件包含一张全图、9 份配置、38 张城镇图层和 274 张地下或水下图层。锅锅按图层各自的比例和偏移还原水平位置。Windows 图像组件缺少 WebP 解码支持时，锅锅会尝试通过启动器的 WebView2 在本机读取图层。

- 城镇小地图可能放大三倍。手动选择全图时，请保留 `city*_info.json`、`template_match_studio_cities.json` 和 `City_*_gray.webp`。
- 地下和水下图层按附近的已知位置加载。请保留 `layer_map*info*.json`、`template_match_studio_layers.json` 和 `LayeredMap_*_gray.webp`。双方都在地下且首次定位困难时，可先在入口附近取得一次地表定位。相邻楼层地形相似时仍可能误判。

## 怎样看距离

雷达优先使用当前 B 站稿件或直播间的公开头像。换视频后自动更新，拖动进度或切换同一稿件的分 P 仍保留。可在「雷达头像」为本地视频或头像加载失败的情况选择备用图片。

- 双方在同一张提瓦特全图中定位成功时，可以估算相隔较远的两个位置。距离是水平直线距离，无法表示高差、地形遮挡或实际路程。
- 全图缺失或有一侧定位失败时，锅锅尝试对齐两张小地图的重叠地形。此时最好让角色回到攻略附近的道路或岸边。
- 画面直接在内存中分析，磁盘截图只用于回看。忙碌时仅保留最新一对待处理的小地图。距离从采集起最多显示 750 毫秒，初次加载地图或重新搜索时可能暂时没有徽章。识别结果是估算，无法保证所有场景都达到 1 米精度。
- 雷达优先按游戏镜头计算相对方位，镜头不清时使用你的角色朝向。两者都不可见时，徽章标注「北向」，以上方代表正北。
- 相距较远时，看头像旁的指针。靠近时，头像和波纹一起指向主播所在的方向。例如，主播在你镜头右侧约 6 米处，波纹就朝右扩散。转动镜头时，波纹方向会随之变化。
- 水平距离取整为 0 或 1 米时，雷达暂时隐藏。距离回到 2 米及以上时恢复。小地图上的方向弧光仍可单独显示。
- 双方分别位于地表和地下，或匹配到不同的地下图层时，琥珀色徽章会标注「异层」，仅指示水平方位，省略接近波纹。即使距离太近而隐藏徽章，也能在「跑图辅助 → 方向与雷达」查看异层提示。图层编号无法判断谁在上方。
- 如果徽章没有出现，先看方向与雷达页中的定位状态。独占全屏、地图旋转、视频遮挡、模糊画面、开阔水域、地下分层和游戏地图更新均可能引起漏检或误判。可以换高画质攻略或重新校准。

## 截图保留

识别直接使用内存中的画面。仅在启用雷达、游戏处于前台且浮窗可见时，每秒最多保存一对双方小地图区域的 JPEG，不保存整屏。文件放在所选数据目录的 `RadarFrames` 下。可在「偏好设置 → 本地数据」调整存储位置和保留时长，默认 30 秒，设为 0 时仅在内存中识别。

锅锅运行期间约每 2 秒检查一次过期文件，保存新图时也会清理。上限为 120 对或 32 MiB。只对带有锅锅文件名和内部标记的截图执行清理，正在被其他程序打开的图片可能延后删除。退出期间没有后台清理服务，重新打开后会继续检查。

## 识别模块

| 模块 | 用途 |
| --- | --- |
| [Tracking](../src/Shell/Tracking.cs) | 调度画面采集、地图搜索、OCR 和缓存清理。上一帧仍在处理时跳过采样。 |
| [MapLibrary](../src/Shell/MapLibrary.cs) 与 [Maps](../src/Maps) | 查找地图、选择存储位置、获取并校验全图和图层文件。切换地图时清除上一张地图的跟踪状态。 |
| [SourceCapture](../src/Player/SourceCapture.cs) | 优先读取解码后的攻略视频像素。受浏览器限制时回退到 WebView2 预览。 |
| [GuideLocator](../src/Vision/GuideLocator.cs) | 根据颜色和连通区域寻找箭头，验证形状并估计剪辑后的地图直径。 |
| [TeyvatCities](../src/Vision/TeyvatCities.cs) | 读取本机城镇及附近地下图层，按图层偏移与缩放系数还原全图坐标。 |
| [BrowserLayers](../src/Shell/BrowserLayers.cs) 与 [layers.js](../src/UI/layers.js) | 使用本地启动器页面解码 WebP 图层，向地图线程提供缩小后的灰度像素。 |
| [MapFrame](../src/Vision/MapFrame.cs) 与 [ArrowReader](../src/Vision/ArrowReader.cs) | 统一小地图比例，按中心青色轮廓与尾部亮点比较 72 个朝向，另行估算镜头方向。 |
| [TeyvatAtlas](../src/Vision/TeyvatAtlas.cs) | 屏蔽圆周、中心和明亮图标。在全图上先做低分辨率梯度搜索，再精确比较候选位置。连续帧优先搜索前次位置附近。 |
| [MapDetail](../src/Vision/MapDetail.cs) 与 [TeyvatPrecision](../src/Vision/TeyvatPrecision.cs) | 排除中心图标和视野边缘，联合细调比例与位置，保留小数坐标。 |
| [LocalAlignment](../src/Vision/LocalAlignment.cs) | 对重叠地形做亚像素配准，同时估计剪辑后的缩放比例。 |
| [MapMatch](../src/Vision/MapMatch.cs) | 换算距离。局部匹配比较多种比例的亮度和色差梯度，拒绝纹理不足或结果含糊的匹配。 |
| [Navigator](../src/Vision/Navigator.cs) 与 [Indicators](../src/Vision/Indicators.cs) | 分开更新方向和位置，绘制弧光、距离、头像和接近波纹。 |
| [FrameCache](../src/Core/FrameCache.cs) | 成对写入截图并按时间、数量和体积清理。 |

地图规格参考 BetterGI 的 [MapAssets](https://github.com/babalae/better-genshin-impact/blob/main/BetterGenshinImpact/GameTask/Common/Element/Assets/MapAssets.cs) 和 [MiniMapMatchConfig](https://github.com/babalae/better-genshin-impact/blob/main/BetterGenshinImpact/Core/Recognition/OpenCv/TemplateMatch/MiniMapMatchConfig.cs)。256 规格的地图每像素约为 4 米，常规小地图直径按约 357 米计算。

运行 `.\build.ps1 -Test` 可执行[方向测试](../tests/VisionTests.cs)、[全图定位测试](../tests/AtlasTests.cs)和[缓存测试](../tests/FrameCacheTests.cs)。离线抽查使用了 [4Gamer](https://www.4gamer.net/games/486/G048621/20201008053/screenshot.html)、[セカンドゲーマーズ](https://www.niche-gameinfo.com/entry/2020/10/04/185435) 和 [GameWith](https://gamewith.jp/genshin/article/show/518028) 的公开截图，截图未随项目分发。不同清晰度的同图匹配只用于检查缩放与压缩效果，实机表现取决于游戏和视频。
