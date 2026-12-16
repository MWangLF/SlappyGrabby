# UI 重做版 0.1.1386 维护与兼容记录

- 日期（UTC+8）：2026-12-17
- 状态：本地工作树已同步主分支 0.1.1385、适配 UI 窗口并完成离线回归；已确认后发布至 `ui-purple` 分支与滚动 Release。
- 普通版同步基线：`103b0ac`（0.1.1356）→ `68986d2`（0.1.1385）。
- UI 版本号：`0.1.1386`（基于上游 0.1.1385）。

## 一、同步的普通版 0.1.1385 新功能

1. **DPS 音效**（`DpsSounds.cs`、`SoundDemo.cs`、`Sounds.cs`、新增 `Sounds/dps_*.ogg/.txt` 5 组音效）：
   - 撸动、指交、乳交、湿润水声、高潮脉动、心跳六类音效，独立开关/音量/可听距离；撞击声、叫声、口交声也可分别调可听距离与房间混响。
   - 音效仅在近距镜头范围内播放，湿润度随抽送累积并随时间变干；新增 `Snd*` / `*Far` 设置字段与 `PenisDefaults`/`Version` 迁移（36、37）。
2. **后庭玩法**：
   - 口部和左右手可切换对准前方（阴部/柱体）或「后庭」（舔肛、指交后庭）；新增 `HandHold.FingerWhich`、`HandDps` 后庭定位与身体姿态、`Oral` 后庭舔舐目标、Dangle 左右侧独立、皮肤/表情/叫声/时间轴联动；同步字段 `fa`（手部后庭标志）与 `dpa`（DPS 后庭列表）。
3. **自慰高潮**（`SoloClimax.cs`）：
   - 手指自慰时按心形/快捷键进入约 9 秒积蓄（加速、身体起伏、弓背仰头、表情/叫声渐变），随后进入高潮与余韵；同步字段 `ssq`（自身高潮进度）与 `rc`（接收方高潮计数）。
4. **实时速度调节**（`DpsRates.cs`）：
   - DPS 窗口进行中的手部、口交行内速度滑块，拖动立即生效，双方可调；通过 `rk`（支持标志）与 `rw`（请求列表）同步；设置值的修改仍重置实时值。
5. **其他**：
   - 新快捷键「DPS 高潮 / 单独高潮 / 定向射精」（`ClimaxKey`/`CumKey`/`CumAimKey`），`/slappy dps climax`、`/slappy cum aim` 命令，心形/射精/定向射精按钮右键绑定弹窗。
   - 乳交「下蹲贴近柱体」（`TitsCrouch`，默认开启）、乳交深度范围扩大至 -10..+4 厘米；高潮按钮「随游戏界面隐藏」（`HeartHideWithUi`）；`/slappy soft log` 诊断；柱体/髋部物理小步长与帧时长修正；`KissLegs` 位置改用游戏坐标；`LeadSwap` 自由模式牵引绳修正；`LooseChains` 手指握持排除；`Faces`/`Moans`/`MouthFace`/`Plaps` 声音距离与叫声速度适配。

## 二、UI 分支适配与冲突处理（保留 UI 自有修改）

1. **保留 UI 自有实现**：`OptionsWindow.cs`、`SettingsWindow.cs`、`GposeWindow`（双标签页与停靠）、`Kiss` 窗口（面板停靠）、`ZoomWindow` 深度定制、`MainPanel`/`DpsWindows`/`DevWindow` 等未用普通版的窗口重构覆盖；`LineUp` 的按钮起点与 SimpleHeels 回收保持原样；`GposeWindow`/`Kiss` 保持 `PanelWindow` 侧边标签与动画。
2. **UI 窗口新入口**：
   - DPS 设置新增「音效」分组（17 号），含新六类音效、撞击/叫声/口交音效、可听距离与房间混响；乳交分组加入「下蹲贴近柱体」并扩大深度条；高潮分组加入「随游戏界面隐藏」。
   - DPS 窗口「进行中」行适配速度滑块（手部/口交，保留 UI 配色与布局）；`DpsSpotClicked`/`DpsPartPicker` 在 UI 风格弹窗中选择前方/后庭/停止。
   - 按键页新增 DPS 分组（DPS 高潮 / 单独高潮 / 定向射精），并在心形/射精/定向射精右键弹窗中支持绑定与复制命令；`CaptureKey` 支持编号 19/20/21。
   - `ClimaxHeart` 的 `HeartClimax` 合并时保留 UI 的 Corruption 观测钩子（`NoteLiveSequence` / `NoteLocalClimaxStart`）；`ReceiverClimax` 合并时保留 `ReceiverObservation`/`ReceiverStartReady` 流程并把完成通知移到 `ApplyReceiverClimax` 的 `ReceiverBody` 之后。
3. **依赖与兼容**：`GrabbySlappy.csproj` 保持 UI 版元信息与 `EmbeddedResource Include="Sounds\dps_*.txt"`；版本号更新为 `0.1.1386`。旧版 Corruption Exposure v1、共享存档、同步协议兼容逻辑均未改动结构；`WireExposure`/`SkinExposure` 测试仅补充新字段 `fa`、`RateState` 与测试 fixture 桩，未改变原断言。

## 三、留待后续兼容记录（本次未实现新兼容）

以下 0.1.1385 新内容适合以后按需接入 Corruption/联动，但按要求本次只做基础功能与既有兼容，**未添加新的联动逻辑**：

- 后庭指交/舔后庭（`dpa`、`HandHold.FingerWhich`、`OralRimGoal`）：后续如需接入需按真实皮肤/部位命中判定，尚无 Exposure 关联。
- 自慰高潮（`SoloClimax` / `ssq` / `rc`）：目前仅视觉与本地统计（`CountClimax` 仅在 `UpdateSoloSeq` 触发）；未接入 `NoteLocalClimaxStart`/Exposure，后续可考虑。
- 实时速度请求（`DpsRates` / `rk` / `rw`）：目前是视觉/动作速度同步，不含权限或曝光判定。
- DPS 音效与可听距离（`DpsSounds`/`SoundDemo`）：纯本地听觉设置，不参与联动。
- 新的 `TitsCrouch`、`HeartHideWithUi`、乳交深度 -0.10..0.04 均作为共享设置/同步字段适配到 UI 与 GPose 预设列表。

## 四、离线回归结果

- `WindowMotion`：全套通过（7120 帧拖动/弹窗、957 标题栏、侧边标签、窗口动画、主/迷你淡入淡出、菜单过渡、主题换色）。
- `RoundTrip`：88/88（含普通版 0.1.1385 ↔ UI 0.1.1386 共享存档往返、旧版缺字段与迁移）。
- `WireExposure`：11 版本 / 121 有序对 / 3993 包 + 112 边界通过（NewUI 新增 `fa` 与 `RateState` 已核对）。
- `SkinExposure`：40 项通过；`Link`：87 项通过；`ExposureContract`：36/36 + 10 通过。
- `Alignment`、`CarryRotation`、`Bridge` 25、`CorruptionEvents` 13/13、`SharedConfig` 39/39、`Startup` 10/10 通过。
- Release 构建：`0 个错误，18 个警告`（与 0.1.1357 基线警告数一致）。

> 以上为离线测试与编译结果；游戏内 DPS 音效、后庭交互、自慰高潮与实时滑块的实机观感/手感需用户自行确认。
