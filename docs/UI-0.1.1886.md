# UI 重做版 0.1.1886 同步与维护记录

- 日期：2026-12-25（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1885`（commit `202f97a`，相对 `0.1.1824` `2aa00ed` 增量同步）

## 一、从 `main` 0.1.1885 同步的新增与修复内容

1. **子模块升级与外置道具包架构（`.gitmodules`、`Aftertouch/`、`Ape/`、`source/GrabbySlappy.csproj`）**：
   - `Aftertouch` 升级至 commit `0fa4df3fa78632f2b1d2ee7a4928a4cc2cd3bcd9`。
   - 新增 `Ape` 子模块（`https://github.com/link-0402/AnatomyPhysicsPosingEngine.git`，commit `58c96190a5a0b1105c1fcb01b1122b0f92e71ccf`），产出 `Ape.dll` 与 `Ape.Game.dll`。
   - `source/RpProps/*.zip` 改为外置旁路文件 `GrabbySlappy.RpProps.zip`（`CopyToOutputDirectory="PreserveNewest"`），不再嵌入 DLL 常驻内存；新增 438 个 `source/PropUi/*.png` 图标资源嵌入构建。
2. **悬浮快捷栏（`QuickBar.cs`、`QuickBarCatalog.cs`、`QuickBarData.cs`、`QuickBarWindow.cs`、`/slappy bar`、`/slappy bar settings`）**：
   - 支持 1–2 行（5 / 10 槽位）、横竖布局、缩放（支持 `Ctrl+滚轮`）、空闲透明度、锁定位置、战斗中显示开关，以及直接从主窗口、DPS 部位与 RP 道具按钮拖放动作到快捷栏，或打开「选动作」窗口按分类搜索填充。
   - 主窗口导航栏新增快捷栏快捷按钮（左键开关、右键打开快捷栏设置）。
3. **Plappy 双人动画同步与 Live DPS IPC（`AnimSync.cs`、`AnimStatus.cs`、`IpcLive.cs`、`IpcAlign.cs`、`IpcFields.cs`、`IpcGpose.cs`）**：
   - 支持与配对玩家通过 Plappy 协同播放双人同步动画与自动对齐；在「设置 → 授权」与单配对设置中新增「动画同步」三态权限（允许 / 询问 / 拒绝，`Settings.AnimSync` / `SyncPair.AnimSync` / `AutoPairPref.AnimSync`）。
   - 主窗口「进行中」列表接入动画同步请求与进行中状态行，空闲横幅显示可用同步提示；DPS 选项卡与完整 DPS 设置条补充 Plappy 快捷入口与「同步动画」按钮。
4. **APE 体型测量与精确表面命中（`MeasuredBody.cs`、`ShotHits.cs`、`BoneName.cs`、`ArmCores.cs`）**：
   - 基于 APE 对各体型角色的胸部、臀部、乳头、孔位、柱体、尾巴与耳朵进行实时测量并优化抓取与射精落点表面命中。
   - 「设置 → 抓取」新增「体型适配」开关（`MeasuredSpots`，随 `Version = 50 / 51` 迁移默认开启）。
5. **RP 道具扩展、调酒配方、微醺状态与手持气泡（`RpWindow.cs`、`PropBubble.cs`、`PropOver.cs`、`RpMake.cs`、`RpMaking.cs`、`RpDrunk.cs`、`RpMood.cs`、`RpTipsy*.cs`、`RpScreen.cs`、`RpWeapon.cs`、`RpPlaced*.cs`、`RpAtTheBar.cs`）**：
   - RP 道具窗口重构为 5 标签 14 组（饮品/吧台、咖啡厅、抽烟、配件、已放置），新增吧台与咖啡厅完整饮品菜单、自定义调酒配方保存（`RpMixes`）、加冰/配料装饰（`RpIce`）、饮酒微醺与手卷烟抽嗨（身体摇晃、步态、眼皮与本机屏幕滤镜，可调强度/消退与防眩晕模式）以及一键清醒。
   - 新增手持道具悬浮气泡（`PropBubble`、`RpBubble` / `RpBubbleScale` / `RpBubbleOpacity` / `RpBubbleAt`）与场景道具放置/共享（`RpLoose` / `RpShare`），可在「设置 → 通用 → RP 道具」统一调节；新增开发者调试子命令 `prop dev`。
6. **手搭物体表面、腿部/脚部 3D 句柄与手锁拍打回位（`SurfaceHands.cs`、`SurfaceBody.cs`、`LegHandle.cs`、`LeanAgain.cs`、`SlapBack.cs`）**：
   - 支持用手撑靠墙面、桌面等场景表面（「设置 → 抓取 → 手搭物体」，`GrabObjects = true`），提供撑靠手部与双脚 3D 拖动手柄微调姿态（支持 `Ctrl` 镜像另一条腿）；手锁状态下拍打后可自动回位。
7. **关联插件页、配置分拆与异步落盘队列（`PluginLinks.cs`、`KnownCodes.cs`、`CountsFile.cs`、`FilesAhead.cs`）**：
   - 「设置」新增「关联插件」页（Penumbra / Glamourer / Customize+ / Simple Heels / Plappy 状态检测与快捷打开/查找/管理）。
   - 配对已知码拆分为 `sync/known_codes.json`（`KnownCodes.cs` + `Settings.CodesApart`），统计计数拆分为独立 `stats.json`（`CountsFile.cs` + `CountsReset`），统一经异步写队列 `FilesAhead.cs` 顺序安全落盘。

## 二、UI 分支专属适配与兼容修复

- **双主题、圆角卡片与防停靠/多视口适配**：
  - `QuickBarWindow` 改为继承 `PanelWindow`、`QuickPickWindow` 适配 `CharacterListWindow`、`RpPropsWindow` 保持 `CharacterListWindow` 风格，全部接入雾紫暗色 / 白桃粉亮色双主题、立体圆角卡片、柔和按钮与滚轮滚动区。
  - `PanelWindow.cs` 侧边停靠标签映射新增 `QuickBarWindow => ("快捷栏", FontAwesomeIcon.GripHorizontal)` 与 `QuickPickWindow => ("选动作", FontAwesomeIcon.PlusSquare)`。
  - `OptionsWindow.DependenciesPage()`（`PluginLinks.cs`）重写为 UI 版圆角卡片、状态圆点（`Success`/`Warning`/`TextMuted`）与 `UiTheme.SoftButton`；`OptionsPages.cs` 在「通用」「抓取」「授权」页补齐 RP 道具、手搭物体、体型适配与动画同步分段控件。
  - `QuickBar.cs`、`PropBubble.cs`、`LegHandle.cs` 与 `RpWindow.cs`（`PoseHandle`）全部补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`，防止多视口偏移或意外停靠。
  - `MainPanel.cs` 迷你条兼容可空 `Activity.End / Release` 回调，主窗口导航栏适配新快捷栏按钮并防拖拽误触。
- **共享存档、权限与既有兼容加固**：
  - `SharedConfigStore.cs` 与 `SharedConfigStore.Json.cs` 补全 `AnimSync` 权限冲突识别与枚举合法性校验；`KnownCodes.cs` 与 `CountsFile.cs` 均指向共享配置目录 `SharedConfigDir`，保障普通版与 UI 版共用同步码与统计存档。
  - `LineUp.cs` 清理重复字段并完整保留 UI 版全部 DPS 退出自动重置 SimpleHeels 保护及多段 DPS 偏移承接；`ClimaxHeart.cs` 统一 `milkSide` 读取当前编辑角色设置。
  - 源码审计与 `WireExposure` / `SkinExposure` / `ExposureContract` / `Link` 回归验证确认，本次同步全部未触碰 Exposure v1 冻结契约与 `cl`/`cx` 边界。

## 三、Corruption 联动候选排查

> 已更新至 [Corruption联动候选.md](Corruption联动候选.md)（本次未自行实现任何新联动）：
> - 新增候选 **C-09**：**Plappy 双人动画同步（`AnimSync`）**——仅作为后续观察候选，因第三方动画可能为任意 SFW/NSFW 内容，未来若评估联动须结合独立默认关闭开关、显式角色级授权与动画分类信号，不得放宽 `creampie`/`Breed` 与 Exposure v1 边界。
> - 新增候选 **C-10**：**RP 饮品微醺/醉酒与手卷烟抽嗨状态（`RpDrunk` / `RpTipsy` / `rpt`）**——未来若 Corruption 侧支持微醺/迷离状态联动，可通过独立默认关闭开关评估，绝不复用精液 `layer`/`creampie`。
> - 其余 `0.1.1885` 新功能（悬浮快捷栏、APE 体型测量与表面命中、RP 道具/调酒/气泡/放置、手搭物体与脚部句柄、关联插件页、配置分拆与异步文件队列）已逐项核对并归档至第四节。

## 四、验证结果

- **Release 构建**：
  - `GrabbySlappy.csproj`（`0.1.1886`）Release 构建通过：**0 错误、34 警告**（均为上游既有告警，`Ape.dll`、`Ape.Game.dll`、`Aftertouch.dll`、`Aftertouch.Render.dll` 与外置 `GrabbySlappy.RpProps.zip` 均已正确输出）。
- **全量 14 套离线回归测试全部通过**：
  - `Alignment`：PASS（更新适配 `AnimHeld`/`LineUpShift`/`TimedByIpc`/`dpsPose`）
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `Counts`：PASS（14/14，新增独立统计文件分拆与清零计数测试）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `FilesAhead`：PASS（11/11，新增异步文件写队列顺序与异常隔离测试）
  - `Link`：PASS（91/91）
  - `RoundTrip`：PASS（**194/194** 对照 `main/source 0.1.1885`，覆盖全部 `0.1.1885` 新增 23 项配置字段、`QuickBarSettings`、`RpKeptMix`、`SyncPair`/`AutoPairPref.AnimSync`、`Version = 51` 默认值与逐项缺失升级；`--simulate-normal` **194/194** 通过）
  - `SharedConfig`：PASS（53/53，新增 `AnimSync` 默认值、单配对/自动配对权限冲突迁移与 3 条非法类型/枚举拦截用例）
  - `SkinExposure`：PASS（40/40，更新适配 `OwnPoint`/`ShotHit`/`DropLeftOut`/`CumEyeHit`）
  - `Startup`：PASS（10/10，更新适配 `GetPluginConfigDirectory()` 与 `Settings.CodesApart`）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例，更新适配 `HandsState` `['g', 'td']` 键序与 6 个新增状态构造器白名单）
- **本地开发版部署与卫月核验**：
  - 已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\`（含 `GrabbySlappyUI.dll`、`GrabbySlappy.RpProps.zip`、`Ape.dll`、`Ape.Game.dll`、`Aftertouch.dll`、`Aftertouch.Render.dll` 及全部依赖与 `GrabbySlappyUI/latest.zip`）。
  - 清单核对：`InternalName=GrabbySlappyUI`、`AssemblyVersion=0.1.1886.0`、`DalamudApiLevel=15`。
  - 文件一致性核对（与 `source/bin/Release/` 完全一致）：
    - `GrabbySlappyUI.dll`：`45,793,792` 字节，SHA-256 `5f44145b59979676080c674dc978830454a521ec3b94f1bfb619ddb3c68c9c16`
    - `GrabbySlappy.RpProps.zip`：`52,252,125` 字节，SHA-256 `6db613d6d7aad8115850afcbdb6042df6c6509c50a29c559c20e8f23a1d1a54e`
    - `GrabbySlappyUI/latest.zip`：`79,104,822` 字节，SHA-256 `1798fa9077473ea0ce0730b6b96259931c12e7de0895d594b6a3a2639c947196`
  - 卫月 MCP 状态：部署前后调用 `list_dev_plugins` 均返回 `Error POSTing to endpoint: {"error":"session_not_found"}`（卫月 MCP 当前不可达），请在游戏启动后在 `/xlplugins` 启用开发版（确保未同时启用同名仓库版）并在 `/xllog` 核验加载日志。
  - 已确认 `D:\Gongjv\AI\ZC\Slappy\main` 工作树零改动且无临时残留文件。

## 五、建议实机确认项

1. **开发版加载与新依赖初始化**：在 `/xlplugins` 停用仓库版并启用开发版 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（`0.1.1886.0`），确认 `/xllog` 无报错，`Ape.dll` / `Ape.Game.dll` / `Aftertouch*.dll` 与旁路包 `GrabbySlappy.RpProps.zip` 均加载正常，配置平滑迁移至 `Version = 51` 且分拆生成 `sync/known_codes.json` 与 `stats.json`。
2. **悬浮快捷栏与双主题**：从主窗口导航栏按钮或 `/slappy bar` 开关快捷栏，右键进入 `/slappy bar settings`，分别在雾紫暗色与白桃粉亮色下测试从主窗口/DPS/RP 道具拖放动作、「选动作」窗口分类搜索、侧边停靠标签（「快捷栏」「选动作」）、`Ctrl+滚轮` 缩放与防停靠效果。
3. **RP 道具 5 标签、调酒微醺与手持气泡**：打开 `/slappy props`，检查 5 个标签与 14 个折叠分组的双主题渲染，测试吧台/咖啡厅配方调酒、自定义混调保存、加冰/配料、饮酒微醺与手卷烟抽嗨（身体摇晃/屏幕效果/一键清醒）、手持悬浮气泡缩放透明度与道具放置共享。
4. **手搭物体、腿脚 3D 句柄与 APE 体型适配**：在「设置 → 抓取」核对「手搭物体」与「体型适配」卡片，实机测试手撑墙面/桌面与双脚 3D 拖动句柄（含 `Ctrl` 镜像）及手锁拍打回位。
5. **关联插件页与 Plappy 动画同步**：检查「设置 → 关联插件」各插件状态圆点与按钮；在「设置 → 授权」与单配对设置核对「动画同步」三态开关，若已安装 Plappy 则核验主窗口「进行中」与 DPS 入口的同步动画联动。
6. **既有核心兼容复核**：验证普通版与 UI 版共享存档互通（含 `AnimSync` 与 `known_codes.json` / `stats.json`）、全部 DPS 退出自动重置 SimpleHeels、既有 Corruption 联动开关与 Exposure v1 行为不受影响。
