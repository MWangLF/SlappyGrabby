**UI 重做版 0.2.26.0** 同步主线 `0.2.25.0`（含 `0.2.13.0` 汉化补齐与赛车大字中文回退渲染、小游戏模块化重构与多项桌游增强、底层镜头与下蹲平滑改进），并完整保留雾紫与白桃粉双主题、圆形波纹扩散换色动画、动态小猫、B 布局主窗、C 迷你条、侧边停靠标签、顶部图标分组设置、共享存档与 Corruption Exposure v1 冻结契约，仅限 18 岁及以上用户。

- **同步上游 `0.2.25.0` 核心更新**：
  - **小游戏中心全面重构与玩法升级**：
    - 牌桌（德州扑克 / 21 点 / 轮盘）新增中场休息（离座保留座位与筹码）、大冒险彩头（支持无金币局）、牌桌节奏、21 点投降与保险、对局中随时修改规则、按桌分记账目，以及牌桌/棋盘最高 2 倍缩放与落座身高适配。
    - 8 球台球新增近距旁观实时球杆与滚球同步；统一小游戏 HUD / 窗口缩放与右键重置位置菜单；赛车大字新增中文回退渲染并优化 `GrabbySlappy.RpProps.pack` 体积。
    - 烟花着色器后台预编译与独立配置菜单窗。
  - **动作、镜头与稳定性改进**：
    - 升级 `Ape` 子模块至 `1f8bd377`，滚轮下蹲/跪姿时臀部、膝盖与双脚平滑过渡。
    - 新增牵手/跟随/小游戏/手机/打斗期间「镜头自动回正」保护与恢复（`CameraFollowWas`），优化过场动画与第一人称头部恢复、嘴部道具面部定位及渲染崩溃保护提示。
    - 补齐 `0.2.13.0` 遗漏汉化（`左键/右键`、手肘拖动、饮品小酌、牵引绳与饮品分类等）。
- **UI 重做版双主题适配与兼容性保障**：
  - 全部新增/重构小游戏菜单窗（`FitWindow` 体系：`GamesWindow`、`CardMenuWindow`、`BoardMenuWindow`、`OwedWindow`、`RaceMenuWindow`、`FireMenuWindow`）自动适配雾紫/白桃粉双主题；修复 `RaceMenuWindow` 成绩榜与选车边框、`FireMenuWindow` 配色选中框及 `HandPreviewNative` 警告文字在亮色主题下的可读性。
  - 为重命名后的全屏小游戏 HUD（`CardHud`、`BoardHud`、`PoolHud`、`RaceHud`）、`FightDraw`、`PhoneBarParts` 与 `PropHandles` 完整保持主视口隔离与防停靠。
  - 完整兼容普通版共享存档（含新增 `CameraFollowWas`、牌桌新配置项与 `CardOwe.Table`）、线协议与 Corruption Exposure v1 冻结契约，全部离线回归测试与 `RoundTrip --simulate-normal` 全数通过。

在卫月刷新仓库，更新 **Slappy & Grabby（中文版 · UI重做版）**。普通版与 UI 版共用存档，请只启用其中一版。Corruption 联动默认关闭。

此发布页仅保留当前 UI 版的 `latest.zip`。旧版安装包可从 [UI 分支文件历史](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple/latest.zip) 获取。
