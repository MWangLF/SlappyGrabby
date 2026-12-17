# UI 重做版 0.1.1439 维护与兼容记录

- 日期（UTC+8）：2026-12-17
- 状态：已同步普通版 0.1.1438、适配 UI 窗口、重做演员侧边栏并修复国服演员识别，已完成离线回归、独立 Release 构建与打包，准备发布到 `ui-purple` 分支与 Release。
- 普通版同步基线：`68986d2`（0.1.1385）→ `e68795e`（0.1.1438，源码 `3323a8f`）。
- UI 版本号：`0.1.1439`（基于上游 0.1.1438，沿用 UI 分支 +1 命名惯例）。

## 一、同步的普通版 0.1.1438 新功能

1. **本地演员系统**（新增 `source/Actors.cs`）：
   - 生成自己的克隆体或从 MCDF 文件载入外观（读取/复制外观、动画、Glamourer/Penumbra/Customize+ 联动所需信息）；每个演员独立控制、动画复制/释放、注视你、重新应用当前外观、偏移/下蹲。
   - 「控制演员」让选中演员接管鼠标抓取/拍打/亲吻及高潮心形（`ActorHands`、`ActorControlOn`、`GposeActorClimax`）。
   - 演员专属 DPS 设置可随演员保存/编辑；演员同步在 GPose 中以目标角色呈现。
2. **GPose 场景与动作增强**（新增 `GposeActions.cs`、`GposeScene.cs`、`GposeStance.cs`）：
   - 动作扩展：阴部/后庭/口部、左右手撸动、左右手阴部指交、左右手后庭指交、舔后庭、乳交、抱起、牵手、牵引绳、气球。
   - `sceneCarries`（抱起）、`GposeHandHolds`（牵手）、`poseLeashes`（牵引绳/气球）场景行；行内可切换方式/手/外观、调整绳长/缩放/远离身体/扣回原位/位置与旋转、独立结束。
   - `DpsPoseAddRim`（舔后庭）、`DpsPoseAddHand`、`DpsPoseAdd`、自动对齐调用 `SceneAlignAsk`；`GposeSelfMirror`、进入/退出 GPose 的场景保存与恢复、GPose 配对名映射（`gposePairs`/`GposePairsFind`）。
3. **场景自动对齐**（新增 `source/SceneAlign.cs`）：
   - 添加阴部/后庭动作时自动移动可移动的一方（演员/GPose 角色）并转向，使柱体骨骼对准目标部位；在对齐结果上保留微调偏移（`ScenePlace`、`ScenePlaceApply`、`SceneAlignRender` 在骨骼更新中测量）。
4. **设置分区/单项重置**（新增 `source/DpsReset.cs`）：
   - `DpsSectionResets` 为各 DPS 分区提供整组恢复默认，`ResetIcon`/`ResetArrow` 为单项滑条/下拉提供重置箭头（由设置所有者决定：本人/编辑中的演员/本地全局设置 `mainConfig`）。
   - 涵盖手部、音效、晃动、隆起、口交、舔穴、乳交、后庭/阴部、表情、卡点、布娃娃、射精、柱体、高潮、DPS 场景等；新增 `SettingsDefaults` 反射默认值判断。
5. **口交距离与玩法细节**：
   - `Settings.OralLickGap` / `OralRimGap`（-20..20 厘米），分别调整舔阴部/舔后庭时嘴与部位距离；`mo` 同步数组末尾追加这两项；`RemotePlayer.LickGap` 支持按远程设置的读取。
   - 乳交/晃动/高潮等沿用上版范围与新增字段；`Dps.cs` 对演员和场景模式支持、`Tits` 多对同时、`PenisSettings` 随编辑演员切换等。
6. **其他**：GPose 角色选择/配对设置/演员列表合并到场景窗口逻辑；`GposeWindow` 精简为集体动作场景相关；`OptionsWindow` 增加各分区重置按钮与新增设置；`SettingsWindow` 增加演员/场景行和口交距离等行。

## 二、UI 分支适配与冲突处理（保留 UI 自有修改）

1. **保留的 UI 专属实现**：雾紫/白桃粉双主题与 `UiTheme` 控件、顶部导航、主面板/迷你条淡入淡出、侧边柔弧磨砂标签与拖动换位、窗口停靠/开关动画、自定义 `PanelWindow`、`GposeWindow` 双标签与停靠、`DpsWindow`/`DpsConfigWindow`/`ZoomWindow` 样式、原有「对齐微调」`DpsAlignment` 入口与 `LineUp` 对齐逻辑；未移植普通版 `DrawAlignDrawer`，避免与 UI 既有对齐面板重复。
2. **冲突解决**：
   - `GPose.cs`：保留 UI 的 `GposeTick` 窗口自动打开/关闭与 `GposeTabs`/`PageScroll` 双标签；接入 `GposeSceneEnter/Leave`、`codex sceneCarries/sceneHoldPicks` 清理、GPose 时演员面板调用；退出 GPose 保留 UI 的 `CancelHolePick`、`CleanUpCum` 等逻辑。
   - `GposeProfiles.cs`：保留 UI 的渲染与 Combo 样式、编辑中演员提示与“恢复与我相同”；新增 `gposePairs`/`GposePairsFind` 合并；退出时只清理非演员/消失的配置与配对。
   - `DpsWindows.cs`：保留 UI `DpsWindow : PanelWindow` 与 `DrawPanel` 滚动；非 GPose 时在面板旁调用 `DrawActorDrawer`。
   - `ClimaxHeart.cs`：保留 UI 的 `NoteLiveSequence`/`NoteLocalClimaxStart` 观测钩子，同时接纳普通版的受控演员高潮分支（`GposeActorClimax`）与 `OpenDps(true, UiPanelState.ButtonCenter)`。
   - `CumAim.cs`、`Dangle.cs`、`HandDps.cs`、`Moans.cs`、`Carry.cs`、`Plugin.cs`：合并普通版演员/重置/口交距离/监听挂钩，保留 UI 的 `UiTheme.Hint`、`UiTheme.Combo`、`UiTheme.SoftButton`、`button` 传递和窗口入口。
   - `OptionsWindow.cs`：`DpsSection` 使用 UI `SoftButton` 在分区标题右侧显示重置按钮；新增 `OralLickGap/OralRimGap` 采用 UI 左侧标签 + 同列滑条排版；新增 `ResetIcon` 覆盖音效/晃动/射精/柱体/乳交等；`DpsPose` 扩展为动作下拉（含手部/舔后庭/抱起/牵手/牵引绳/气球）与场景列表清理，保留 UI 主题颜色和自动对齐开关。
   - `SettingsWindow.cs`：`DpsWindowBody` 增加 GPose 场景行（抱起/牵手/牵引绳/气球），采用 UI `UiTheme.Combo` picker 与 `UiTheme.BeginPopup/EndPopup` 齿轮设置，保留 UI 的卡片配色、速度滑块、提示和现有行布局；`DpsComboStyle`/`DpsSwitch`/`DpsPill` 调整为 `internal static` 供新窗口复用。
   - `Actors.cs` / `UiSideTabs.cs`：重新设计演员侧边栏与展开抽屉以同步现有 UI 风格——侧边把手复用 `UiSideTabs` 的柔弧耳翼 + 磨砂玻璃圆形徽章（无缝贴合父窗口/抽屉外沿、双主题配色、hover 缓动、控制中状态点、收起时人数角标、统一 `UiTheme.CursorHint` 提示）；展开抽屉使用 `UiTheme.PushWindow`、`DrawSoftShadow`、自适应高度与 `BeginScrollArea` 平滑滚动，内部全面改用 `UiTheme.Card`、`SoftButton`、`ToolButton`、`BeginPopup`、`SwitchRow`、`Combo`、`Collapsible` 与左标签右滑条排版（最新 DLL MVID `7b822d98-9ec7-498c-b555-7a1ca11c4575`）。
4. **修复合并重复事件注册**：`Plugin.cs` 合并时误留下两份 `Interface.UiBuilder.Draw += OnDraw;` 与 `Client.Logout += OnLogout;`，导致 `OnDraw` 每帧执行两次、所有页面被完整绘制两份且第二份无法交互；已移除重复注册并重新构建部署（新 DLL MVID `2edcd644-999d-4e58-b1da-7eb259c4f408`）。
   - 另行修复演员外观应用（Glamourer 未接受该外观（2）/Customize+ ActorNotFound）：`ActorNames` 必须通过客户端原生 `UIGlobals.IsValidPlayerCharacterName` 校验；国服客户端拒绝拉丁名字（`Slappy Actor` 等返回 false），改用合法中文名 `演员甲/乙/丙/丁/戊/己`，并在生成演员槽位后调用 `Penumbra.SetCutsceneParentIndex.V5(index, -1)` 清除 200+ 槽位的过场父级映射（UI 版与 fork 主线源同步修正，最新 DLL MVID `71b88d5a-c501-4bb3-85a5-8fa088ea3d57`）。
5. **依赖与兼容**：`GrabbySlappy.csproj` 保持 UI 版元信息与资源嵌入规则；版本更新为 `0.1.1439`。共享存档仍由 `SharedConfigStore` 管理，新增 `OralLickGap/OralRimGap` 随普通 `Settings` JSON 自动保存/读取；UI 独立字段（`PurpleTheme`、`CorruptionClimax`、`CorruptionBreed`、`CorruptionArousal`、`CorruptionExposure`）白名单未变。**未修改 `CorruptionLink.cs`、`Exposure.cs`、`ExposureSkin.cs`、`CorruptionEvents.cs`、`CorruptionBridge.cs`、`SharedConfigStore*.cs` 的相对 UI 基线逻辑**；Exposure v1 冻结契约、真实命中与授权门槛未放宽，未新增网络 Exposure 字段。旧版同步兼容（`fa`/`rk`/`rw` 及 `mo` 追加 `OralLickGap/OralRimGap`）已在Wire测试逐包核对。

## 三、留待后续兼容记录（本次未实现新兼容）

以下 0.1.1438 新内容具备后续接入 Corruption/联动的可能性，但按要求本次只做基础功能与既有兼容，**未添加新的联动逻辑或上报字段**：

- **本地演员**（`Actors.cs`、`ActorHands`、`ClimaxHeart` 受控演员分支）：目前演员交互、抓取/拍打/亲吻、心形高潮、定向射精、清理均由演员在本地执行（`GposeActorClimax`/`ActorHands`），没有产生 Exposure 事件或额外授权；后续若要让演员高潮/命中参与固定联动，需要明确演员身份与授权边界，不能改变既有 v1 网络结构和真实命中门槛。
- **GPose 场景动作**（`GposeActions.cs`、`GposeScene.cs`、`GposeStance.cs`）：抱/牵手/牵引绳/气球、手部/舔后庭/乳交的摆放与姿态仅影响本地场景；无 Exposure 上报。后续若接入需按部位皮肤/场景合法性判定，且不得自动冒充玩家互动授权。
- **场景自动对齐**（`SceneAlign.cs`）：仅移动演员/GPose 角色到目标部位（骨骼测量），不构成接触/命中事件。
- **口交距离**（`OralLickGap`/`OralRimGap`）：只是嘴部视觉距离偏移，不改变已有真实命中判定；若后续接入接触判定需单独核对。
- **GPose 配对名映射**（`GposePairsFind`）：按名字把远端配对映射到本地 GPose 角色以显示其独立设置，仅用于本地设置/显示，不提供授权或身份证明。
- **DPS 设置重置**（`DpsReset.cs`）：纯本地配置恢复默认，不涉及网络/联动。
- **同步字段 `mo` 的 `OralLickGap/OralRimGap`**：属于普通设置同步扩展，未附带 Exposure 数据；后续若要新增 Corr 相关字段应作为新协议版本单独设计，避免改动已冻结的 Exposure v1 语义。

## 四、离线回归结果

- `WireExposure`：11 版本 / 121 有序对 / 3993 包 + 112 边界通过；`NewUI` 的 `mo` 新增两个 gap 值仅对 NewUI 放行，旧版本基线未变。
- `SkinExposure`：40 场景通过；`Link`：87 项通过；`ExposureContract`：36/36 + 10 通过；`CorruptionEvents`：13/13 通过；`Bridge`：25 项通过。
- `WindowMotion`：全套通过（拖动/弹窗、标题栏、侧边标签、停靠、主题换色、淡入淡出）。
- `RoundTrip`：88/88 通过（含普通版 0.1.1438 ↔ UI 0.1.1439 共享存档往返、旧版缺字段与迁移）。
- `SharedConfig`：39/39 通过；`Startup`：10/10 通过；`Alignment`、`CarryRotation` 通过。
- 测试适配仅修改 `tests/WireExposure/{run.py,Fixture.cs,Program.cs}` 与 `tests/SkinExposure/{run.py,Fixture.cs}`：加入 NewUI gap 字段条件、初始化 fixture 字段、`mo` 追加逻辑、新 `ShotTargets` 所需桩与 TimelineSequence 新锚点；既有断言未被删除或放宽。
- 独立 Release 构建：`0 个错误，21 个警告`（旧 18 项 + `SceneAlign.cs` 两个未赋值字段字段警告与 `GPose.cs` 未使用的 `gposeDrawerShown` 警告）；`GrabbySlappyUI.dll` AssemblyVersion `0.1.1439.0`。

> 以上为离线测试与编译结果；游戏内演员面板、GPose 场景行、自动对齐、口交距离、重置按钮与 UI 主题/布局的实机观感与手感需用户自行确认。
