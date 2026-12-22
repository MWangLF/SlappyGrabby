# UI 重做版 0.1.1717 同步与维护记录

- 日期：2026-12-22（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1716`（相对 `0.1.1660` 增量同步）

## 一、从 `main` 0.1.1716 同步的新增与修复内容

1. **手机系统全面升级（`SelfieStick.cs`、`StickArm.cs`、`LeashFiles/m8146b0001_stick.mdl`、`PhoneToolbar.cs`、`PhoneFraming.cs`、`PhoneStick.cs`、`PhonePoses.cs`、`PhoneArmSolver.cs`、`PhoneGrip.cs`、`PhoneHeadSolver.cs`、`PhoneTurn.cs`、`PhoneGlide.cs`、`Phone.cs`、`PhoneCamera.cs`、`PhoneFlipCamera.cs`、`PhonePose.cs`、`PhoneLight.cs`）**：
   - 新增自拍杆（支持滚轮伸缩 `PhoneStickLength`）与配套握持手臂求解器；重做悬浮工具条与变焦条、新增构图弹窗（`PhoneFraming`）、横竖屏切换（`PhonePortrait`）与瞄准摇杆（`PhoneStick`）。
   - 新增手机内手势与表情快捷切换，并支持命令行按名切换：`/slappy face <名称>`、`/slappy sign|pose|emote <名称>`（输入 `none` / `off` / `clear` / `stop` / `无` 清除）。
   - 举手机时按任意手键改由空闲手抓取（`Interaction.cs`、`Kiss.cs`）；`ApplyPhones` 移至 `ApplySigns` 之前执行（`Leash.cs`）。
2. **手势扩充与双人动作（`CharacterSigns.cs`、`SocialSigns.cs`、`SignEditDefaults.cs`、`PairEmotes.cs`、`PairEmoteMotion.cs`、`HandSigns.cs`、`SignEdit.cs`、`SignFaces.cs`）**：
   - 新增 25 种单/双手社交与姿态手势及其默认位置/手指关键帧，支持「保持手势」（`PreserveSign`）与 `Point` 指向模式（前方 / 目标 / 点选地面）。
   - 新增双人动作系统（击掌 / 握手 / 碰拳 / 石头剪刀布 / 掰拇指 / 拉钩 / 半边比心 / 镜像模仿等），支持本地演员预览、配对邀请与 `duoSent` 发包时间戳防时钟偏差，以及全局默认与单配对独立的「双人动作」权限策略（`Settings.EmotePolicy`：`Allow / Ask / Deny`）。
3. **待机表情进阶与舌头左右摆动（`IdleFace.cs`、`IdleExpressions.cs`、`Faces.cs`、`ExpressionStyles.cs`、`Drool.cs`、`DroolPick.cs`、`DpsPresets.cs`、`DpsReset.cs`）**：
   - 新增 26+ 种待机表情；支持眼部/嘴部组合（`IdleFaceCombine` / `IdleFaceMouth`）、收藏预设（`IdleFaceFavorites` / `IdleFacePreset`）、上半张脸/嘴部/脸颊分部位强度与联动开关（`IdleFaceLinked` / `IdleMouthStrength` / `IdleCheekStrength`）、「保持表情」（`PreserveEmotion`）与「在情感动作中保持」（`IdleFaceInEmotes` / `idfe`，关闭时自动向自带表情的情感动作让位）。
   - 待机表情与 DPS 反应表情均新增「舌头左右」摆动（`IdleFaceTongueSide` / `FaceTongueSide` / `idts` / `fmts`，已纳入 `DpsPresets` 与 `DpsReset`）。
4. **物理、渲染顺序与稳定性修复**：
   - 新增歪头垂发物理（`HairFall.cs`）与 Customize+ 渲染顺序自动前置（`RenderOrder.cs`）。
   - 改进 GPose / Brio 替身兼容（`GPose.cs`、`Actors.cs`、`LeashActor.cs` `StandInKindsBack()`）与 `PairCopies.cs`（不覆写本体渲染标志）。
   - 修复动画播放速度在控制器复用时叠加问题（`DpsSpeed.cs`、`LineUp.cs`、`TimelineRec.cs`、`TimelineSequence.cs`）。
   - 支持 `Shift + 左键` 点击服务器信息栏直达设置（`ServerInfoBar.cs`）；授权弹窗新增 token 校验与双人动作支持（`ConsentPrompt.cs`）。

## 二、UI 分支专属适配与兼容修复

- **双主题与既有 UI 零回归**：
  - 跳过上游普通版专属 UI 外壳（`SettingsBrowser.cs`、`SettingsCatalog.cs`、`SettingsControls.cs`、`SettingsOverview.cs`、`PairAudioUi.cs`、`SyncToolbar.cs`、`UiToggle.cs`、`DpsSearch.cs`），完整保留 UI 版雾紫暗色 / 白桃粉亮色双主题、B 布局与 C 迷你条过渡动画、侧边停靠标签、顶部图标分组设置页与卡片式同步页。
  - 将新增与升级的窗口及组件（`IdleFace.cs` `CharacterListWindow`/`IdleFaceWindow`、`CharacterSigns.cs` `SignsWindow`、`PairEmotes.cs`、`SocialSigns.cs`、`PhoneToolbar.cs`、`PhoneFraming.cs`、`PhoneStick.cs`、`PhonePoses.cs`、`PairSettingsMenu.cs`、`PairContextMenu.cs`、`OptionsPages.cs`、`Sync.cs`）全面适配至 `PanelWindow` / `ZoomWindow`、`UiTheme`（`ActionTile` / `SoftButton` / `Segments` / `BeginScrollArea` / `BeginAnimatedCombo` / `ToolButton`）与 `DrawSubSectionHeading` / `DrawNoticeBanner` 双主题体系；修正 `CharacterListWindow` 不覆写 `PanelWindow.PreDraw`/`PostDraw`，保留窗口动画与样式隔离。
  - 在主窗活动条、`MainPanel.cs`、`SettingsWindow.cs` 与「设置 → 授权」中集成 `PairEmotes` 三态策略开关、`PreserveEmotion`/`PreserveSign` 停止保护与 `/slappy faces` 命令入口。
- **共享存档权限校验修复（`SharedConfigStore.cs`、`SharedConfigStore.Json.cs`）**：
  - 将 `PairEmotes` 纳入 `IsAccess` 与 `AccessValue`（默认 `1` 即 `Ask`），确保跨版迁移时「双人动作」权限差异会正确触发冲突确认而不静默覆盖。
  - 修复 `ValidateMain` 与 `ValidatePairs`：允许顶层 `PairEmotes` 为 `0..2` 整数、单配对 `SyncPair.PairEmotes` / `AutoPairPref.PairEmotes` 为 `null` 或 `0..2` 整数，拒绝非法类型或越界值，并保留全部 `0.1.1716` 新字段与 `IdleFacePreset` 在普通版与 UI 版之间的无损往返。
- **Corruption Exposure v1 冻结边界确认**：
  - 静态扫描与源码审计确认：`0.1.1716` 全部新增与修改文件零调用 `ObserveExposure*`、`NoteSkinContact` 或 Corruption 接口；`HandSigns.cs` 与 `RemoteHands.cs` 完整保留 `autoReplaying || directReplaying` 防重放守卫；未新增 Exposure 网络字段、未修改旧 IPC 或 Corruption 接收端。

## 三、Corruption 联动候选排查

> 已更新至 [Corruption联动候选.md](Corruption联动候选.md)（本次未自行实现任何新联动）：
> - 在既有 **F-06 / F-07** 中补充 `0.1.1716` 新增的 `fmts` / `idts`（舌头左右摆动）、`idfe`（情感动作中保持）与眼/嘴组合备注。
> - 在第四节归档确认：手机自拍杆与新版构图/工具条/摇杆瞄准、25 种单人手势与 SFW 双人动作、歪头垂发物理、Customize+ 渲染顺序前置、GPose/Brio 替身兼容与动画速度修复均不涉及高潮/精液/受孕或 Exposure v1 边界。

## 四、验证结果

- **Release 构建**：
  - `GrabbySlappy.csproj`（`0.1.1717`）Release 构建通过：**0 错误、26 既有警告**（零新增警告）。
- **全量 12 套离线回归测试全部通过（13/13）**：
  - `Alignment`：PASS（适配 `DpsSpeed.cs` `ConcurrentDictionary` 与 `(Actor, Binding)` 校验）
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（91/91）
  - `RoundTrip`：PASS（129/129 对照 `main/source 0.1.1716`，覆盖全部 `0.1.1716` 新字段、`PairEmotes` 与 `IdleFacePreset` 往返；`--simulate-normal` 129/129 通过）
  - `SharedConfig`：PASS（44/44，新增 5 项 `PairEmotes` 冲突检测、越界/类型拒绝与单配对往返用例）
  - `SkinExposure`：PASS（40/40）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例，适配 `SendHands` `duoSent` 时间戳拼接，验证旧版互通无回归）
- **本地开发版部署与卫月核验**：
  - 已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（清单 `GrabbySlappyUI.json`：`InternalName=GrabbySlappyUI`、`AssemblyVersion=0.1.1717.0`、`DalamudApiLevel=15`，构建 MVID：`98b5d6be-bbe4-44a8-b788-04406b61160b`）。
  - 卫月 MCP 核验：检测到运行中的国服卫月当前启用了同名仓库版 `GrabbySlappyUI`（`0.1.1611`），且国服卫月环境不支持 MCP 的 `disable_repository_plugin`（报错 `missing Dalamud.Configuration.ThirdPartyRepoSettings`），因此 `load_dev_plugin` 按安全策略阻止同名冲突、未强制双开；在 `/xlplugins` 中停用仓库版并启用开发版 `GrabbySlappyUI` 后即可加载 `0.1.1717.0`。
  - 已核实 `D:\Gongjv\AI\ZC\Slappy\main` 未被本次会话改动。

## 五、建议实机确认项

1. **切换并加载开发版**：在 `/xlplugins` 停用旧仓库版 `GrabbySlappyUI`（`0.1.1611`），启用开发版 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（`0.1.1717.0`），确认 `/xllog` 无报错且共享存档正常载入。
2. **双主题下的待机表情与手势窗口**：分别在雾紫暗色与白桃粉亮色下打开 `/slappy face` 与 `/slappy signs`，检查窗口缩放、滚动条、眼/嘴组合（左键眼/右键嘴）、收藏保存与右键删除、折叠分区（表情混合联动滑条 / 吐舌与口水圆开关及舌头上下左右滑块）、保持表情/保持手势在「全部停止」时保留生效，以及 `/slappy face <名称>`、`/slappy sign <名称>` 命令。
3. **双人动作与权限设置**：在手势窗口切换「双人动作」页签，分别用本地演员预览与配对玩家邀请测试击掌 / 石头剪刀布 / 掰拇指等动作；核对「设置 → 授权」、同步页单配对设置与游戏内右键菜单中的「双人动作（允许 / 询问 / 拒绝）」三态切换。
4. **手机自拍杆与新版界面**：开启 `/slappy phone`，测试自拍杆开关与滚轮伸缩、新版悬浮工具条/变焦条、构图弹窗（横竖屏切换）、摇杆瞄准、手机内切换手势/表情，以及举手机时用空闲手抓取。
5. **歪头垂发物理与兼容性**：测试歪头时的垂发物理、Customize+ 开启时的渲染兼容、GPose/Brio 替身兼容，以及 `Shift + 左键` 点击服务器信息栏打开设置。
