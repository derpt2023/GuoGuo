# 方向提醒与主播雷达

**弧光表示主播面向哪里，徽章表示主播在哪里。** 比如主播在你的东边，正向北跑，你的镜头朝南，弧光就会亮在小地图上方，徽章则出现在屏幕左侧。

## 跑图前

1. 推荐用 1920 × 1080 窗口化或无边框模式，游戏和攻略的小地图都固定北向。浮窗默认停在左下角。
2. 进入「跑图辅助 → 方向与雷达」。为游戏选择键鼠或手柄布局。点「投影预览」检查小地图圆周，预览中的方向和距离是示例。
3. 打开「主播雷达」。锅锅会查找本机 BetterGI 常用安装目录中的 `Assets\Map\Teyvat\Teyvat_0_256.png`。找不到时，可点「选择全图」指定该文件。锅锅只读取图片，使用时不需要运行 BetterGI。安装包不含地图。

   城镇的小地图可能放大三倍。请保留同目录下的 `city*_info.json`、`template_match_studio_cities.json` 和 `City_*_gray.webp`。锅锅使用 Windows 图像组件读取城镇图层，缺少 WebP 解码支持时会尝试普通全图和局部匹配。

   进入洞穴时，锅锅会根据最近定位按需读取附近的地下图层。请保留 `layer_map*info*.json`、`template_match_studio_layers.json` 和 `LayeredMap_*_gray.webp`。若双方都在地下且首次定位困难，可在入口附近先取得一次地表定位。
4. 播放到攻略中的大世界画面。默认先尝试键鼠和手柄布局，再根据青色箭头寻找剪辑时放大或移位的小地图。若视频有黑边或自动识别不准，点「画面校准」，从小地图圆心拖到圆周。手动区域优先。若换了攻略或镜头后无法识别箭头，锅锅会重新搜索并校正圆心，保留原来的手动设置。
5. 切回游戏并保持浮窗可见。小地图附近的 **30° 弧光** 跟随视频中的角色箭头。正北为 0°，正东为 90°。箭头连续约 650 毫秒无法辨认后，弧光隐藏。

手动校准可以分别设置双方小地图。X 为画面宽度的百分比，Y 和直径为画面高度的百分比。下表列出 16∶9 的初值，预设在宽屏中按画面高度等比计算。

| 布局 | 圆心 X | 圆心 Y | 直径 |
| --- | ---: | ---: | ---: |
| 键鼠 | 8.75% | 11.57% | 19.80% |
| 手柄 | 10.83% | 12.59% | 16.48% |

## 怎样看距离

雷达优先使用当前 B 站稿件或直播间的公开头像。换视频后自动更新，拖动进度或切换同一稿件的分 P 仍保留。可在「雷达头像」为本地视频或头像加载失败的情况选择备用图片。

- 双方在同一张提瓦特全图中定位成功时，可以估算相隔较远的两个位置。距离是水平直线距离，无法表示高差、地形遮挡或实际路程。
- 全图缺失或有一侧定位失败时，锅锅尝试对齐两张小地图的重叠地形。此时最好让角色回到攻略附近的道路或岸边。
- 画面直接在内存中分析，磁盘截图只用于回看。忙碌时仅保留最新一对待处理的小地图。距离从采集起最多显示 750 毫秒，初次加载地图或重新搜索时可能暂时没有徽章。识别结果是估算，无法保证所有场景都达到 1 米精度。
- 白色指针表示相对方位，优先根据游戏镜头计算，镜头不清时使用游戏角色朝向。两者都不可见时以正北为上并标注「北向」。靠近时，徽章出现在下方并显示波纹。
- 如果徽章没有出现，先看方向与雷达页中的定位状态。独占全屏、地图旋转、视频遮挡、模糊画面、开阔水域、地下分层和游戏地图更新均可能引起漏检或误判。可以换高画质攻略或重新校准。

## 截图保留

识别直接使用内存中的画面。仅在启用雷达、游戏处于前台且浮窗可见时，每秒最多保存一对双方小地图区域的 JPEG，不保存整屏。文件放在所选数据目录的 `RadarFrames` 下。可在「偏好设置 → 本地数据」调整存储位置和保留时长，默认 30 秒，设为 0 时仅在内存中识别。

锅锅运行期间约每 2 秒检查一次过期文件，保存新图时也会清理。上限为 120 对或 32 MiB。只对带有锅锅文件名和内部标记的截图执行清理，正在被其他程序打开的图片可能延后删除。退出期间没有后台清理服务，重新打开后会继续检查。

## 识别模块

| 模块 | 用途 |
| --- | --- |
| [Tracking](../src/Shell/Tracking.cs) | 调度画面采集、地图搜索、OCR 和缓存清理。上一帧仍在处理时跳过采样。 |
| [SourceCapture](../src/Player/SourceCapture.cs) | 优先读取解码后的攻略视频像素。受浏览器限制时回退到 WebView2 预览。 |
| [GuideLocator](../src/Vision/GuideLocator.cs) | 根据颜色和连通区域寻找箭头，验证形状并估计剪辑后的地图直径。 |
| [TeyvatCities](../src/Vision/TeyvatCities.cs) | 读取本机城镇及附近地下图层，按图层偏移与缩放系数还原全图坐标。 |
| [MapFrame](../src/Vision/MapFrame.cs) 与 [ArrowReader](../src/Vision/ArrowReader.cs) | 统一小地图比例，按中心青色轮廓与尾部亮点比较 72 个朝向，另行估算镜头方向。 |
| [TeyvatAtlas](../src/Vision/TeyvatAtlas.cs) | 屏蔽圆周、中心和明亮图标。在全图上先做低分辨率梯度搜索，再精确比较候选位置。连续帧优先搜索前次位置附近。 |
| [MapDetail](../src/Vision/MapDetail.cs) 与 [TeyvatPrecision](../src/Vision/TeyvatPrecision.cs) | 排除中心图标和视野边缘，联合细调比例与位置，保留小数坐标。 |
| [LocalAlignment](../src/Vision/LocalAlignment.cs) | 对重叠地形做亚像素配准，同时估计剪辑后的缩放比例。 |
| [MapMatch](../src/Vision/MapMatch.cs) | 换算距离。局部匹配比较多种比例的亮度和色差梯度，拒绝纹理不足或结果含糊的匹配。 |
| [Navigator](../src/Vision/Navigator.cs) 与 [Indicators](../src/Vision/Indicators.cs) | 分开更新方向和位置，绘制弧光、距离、头像和接近波纹。 |
| [FrameCache](../src/Core/FrameCache.cs) | 成对写入截图并按时间、数量和体积清理。 |

地图规格参考 BetterGI 的 [MapAssets](https://github.com/babalae/better-genshin-impact/blob/main/BetterGenshinImpact/GameTask/Common/Element/Assets/MapAssets.cs) 和 [MiniMapMatchConfig](https://github.com/babalae/better-genshin-impact/blob/main/BetterGenshinImpact/Core/Recognition/OpenCv/TemplateMatch/MiniMapMatchConfig.cs)。256 规格的地图每像素约为 4 米，常规小地图直径按约 357 米计算。

运行 `.\build.ps1 -Test` 可执行[方向测试](../tests/VisionTests.cs)、[全图定位测试](../tests/AtlasTests.cs)和[缓存测试](../tests/FrameCacheTests.cs)。离线抽查使用了 [4Gamer](https://www.4gamer.net/games/486/G048621/20201008053/screenshot.html)、[セカンドゲーマーズ](https://www.niche-gameinfo.com/entry/2020/10/04/185435) 和 [GameWith](https://gamewith.jp/genshin/article/show/518028) 的公开截图，截图未随项目分发。不同清晰度的同图匹配只用于检查缩放与压缩效果，实机表现取决于游戏和视频。
