# UI 重做版 0.1.1607 同步与维护记录

- 日期：2026-12-20（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1606`（相对 `0.1.1519` 增量同步）

## 一、从 `main` 0.1.1606 同步的新增与改进功能

1. **玩具遥控与每设备通道路由（`RemoteToy.cs`、`RemoteToyProps.cs`、`ToyLink.cs`、`ToyMixer.cs`、`Toys.cs`）**：
   - 新增 `/slappy remote`（及 `remote stop`）手机玩具遥控：支持震动棒、肛塞、锁精环、乳夹 4 种穿戴玩具（自带模型或指定穿戴装备）与 6 种模式（持续 / 脉冲 / 波浪 / 渐强 / 挑逗 / 心跳），遥控时自动切换持机姿势并同步抖动、表情与真实玩具反馈。
   - Buttplug / Intiface Central 玩具列表新增每设备独立通道路由（`ToysRoutes`：撞击 / 深度 / 拍打 / 遥控 / 伸缩），伸缩器支持按插入深度驱动。
2. **贞操锁与锁内喷液（`Cages.cs`、`Climax.cs`、`FluidTest.cs`、`DpsPresets.cs`、`OptionsWindow.cs`）**：
   - 支持将指定装备配置为贞操锁（`CageSetup` / `CageWindow`），穿戴时按软态柱体处理并从配置的锁孔位置射精与滴落；支持「锁内喷液」（`CageSquirt` / `CageSquirtStyle`：水柱或喷溅），并通过 `"cg"` 同步给配对玩家；DPS 预设同步保存已启用的贞操锁列表（`CagesOn`）。
3. **反应表情、吐舌与口水丝（`Faces.cs`、`FaceDynamics.cs`、`ExpressionStyles.cs`、`ExpressionPreviews.cs`、`ExpressionCapture.cs`、`TongueRig.cs`、`Drool.cs`、`DroolMesh.cs`、`DroolPick.cs` 及 `LeashFiles` 新资源）**：
   - DPS 攻受双方分别支持 8 种反应表情风格与吐舌开关，并新增口水丝模型与嘴唇/舌尖附着点点击选取（`FaceLipRest` / `FaceTongueRest`）。
4. **抓尾与牵尾拖动（`TailDrag.cs`、`TailFit.cs`、`Carry.cs`、`RemoteHands.cs`）**：
   - 新增 `/slappy tail` 命令及 `TailDragKey` 按键绑定，支持抓取并牵引配对玩家或 NPC 的尾巴移动（复用抱起授权确认），并通过 `"td"` 同步。
5. **软态柱体拍弄（`PenisPat.cs`、`HandDps.cs`、`Hands.cs`、`RemoteHands.cs`）**：
   - 手部 DPS 菜单新增软态柱体「拍弄」模式与偏移旋转调节，通过 `"pk"` / `"pt"` 同步给配对玩家。
6. **3 种新抱姿与步长迁移（`CarryData.cs`、`Carry.cs`）**：
   - 抱姿由 12 种扩展至 15 种，新增正面托举、单手托举与倒立 69（含拉拉肥限制 `CarryKindOk`）；`CarryStrideOf` 自动兼容旧 9 抱姿与 12 抱姿的偏移/旋转存档，新增按住 Shift/Alt 调速的 `CarryDragStep`。
7. **动态叫声与单配对音频静音（`MoanDynamics.cs`、`PairAudio.cs`、`Moans.cs`、`Sounds.cs`、`DpsSounds.cs`）**：
   - 叫声频率随节奏动态变化；支持按角色、全部/直连/自动配对与单配对覆盖静音（`Settings.PairAudio`），全部音频播放接口统一透传来源角色指针。
8. **手部/肘部平滑、骨骼渲染管线重排与拉出残留修正（`StrokeFollow.cs`、`ElbowSwing.cs`、`ArmJitter.cs`、`Climax.cs`、`CumPullOut.cs`、`Plugin.cs`）**：
   - 新增手部跟随、肘部摆动与手臂微抖细节；`OnRenderBones` 将 `ApplyReceiverClimax`、`LiftHeldShafts` 与 `PoseClimaxShafts` 前移至手指与握持跟随之前，避免柱体与手部姿态错位；`CumPullOut.MessPiece` 显式写入 `p.From = pullGiver`。
9. **可拖动按键状态提示、覆盖游戏按键与游戏内右键配对菜单（`StatusNotes.cs`、`PairContextMenu.cs`、`PairSettingsMenu.cs`、`KeyCombos.cs`）**：
   - 新增 `/slappy move` 与 `StatusNoteWays` / `NotesLocked` / `NoteX` / `NoteY`，支持屏幕悬浮条、Toast、服务器信息栏展示状态并自由拖动；新增 `OverrideGameKeybinds` 拦截游戏按键；新增游戏内右键菜单快速暂停/恢复与打开独立 `PairPermissionsWindow`。

## 二、UI 分支专属适配与既有能力保留

- **UI 风格适配（活力雾紫 / 白桃粉双主题）**：
  - 新增窗口与面板（`CageWindow`、`RemoteToyWindow`、`PairPermissionsWindow`、`StatusNotes`、`PluginTip`、`Faces` 设置与预览）均已接入 `PanelWindow` 与 `UiTheme` 控件，刻意跳过普通版 `SyncToolbar.cs` 与 `PairAudioUi.cs`，保留 UI 版专属的顶部卡片式同步页、主窗/迷你工具条平滑缩放、侧边停靠标签与双主题波纹切换。
  - 主面板活动列表接入牵尾拖动、玩具遥控等进行中状态显示与快捷停止；`OptionsWindow` 贞操锁、表情、状态提示与覆盖游戏按键区域均统一使用 `UiTheme.SwitchRow` / `Combo` / `SoftButton` / `Hint`。
  - 完整保留国服演员识别修复、卫月毛玻璃禁用与副屏样式隔离、全页面垂直居中排版与既有心形面板防裁切修复。
- **既有兼容与 Corruption Exposure v1 冻结契约保留**：
  - 完整保留全部 Corruption Exposure v1 契约、授权门槛与防重放逻辑；开启「锁内喷液」（`CageSquirt`）时 `EmitPulse` 跳过精液发射，不产生精液 `layer`/`creampie`；`PoseClimaxShafts` / `ApplyClimax` 分离后所有真实命中与 `OtherClimax.Exposure` 链路保持完整。
  - 共享存档：`Cages`、`PairAudio`、`ToysRoutes`、`RemoteToys`、`OverrideGameKeybinds`、`StatusNoteWays`、`Faces*` 等 0.1.1606 新增配置均随普通版公共存档双向往返；`PurpleTheme` 与 4 项 `Corruption*` 开关继续独立保存在 `GrabbySlappyUI/ui-settings.json`。
  - 离线测试适配：`CarryRotation` 更新为 15 抱姿（含 9/12 抱姿步长迁移）；`RoundTrip` 补全 `CageSetup`/`PairAudioSettings`/`ToyRoute`/`RemoteToyGear` 模型与 0.1.1606 字段校验；`SkinExposure` 接入 `PoseClimaxShafts` 与 `Cage*`/`pullGiver` 桩；`WireExposure` 纳入上游 0.1.1606 原生字段（`td`、`pk`、`pt`、`RemoteToyState`、`CageState`）与 `JsonNumbers.cs` 并保持全版本 3993 包互通验证。

## 三、Corruption 联动候选排查

> 已追加记录至 [Corruption联动候选.md](Corruption联动候选.md)（本次未实现任何新联动）：
> - 新增候选：`C-05` 玩具遥控（`/slappy remote`）、`C-06` 软态柱体拍弄、`F-05` 贞操锁高潮与锁内喷液、`F-06` 反应表情/吐舌/口水丝。
> - 已归档无需联动项：抓尾与牵尾拖动、3 种新抱姿、多玩具通道路由与伸缩器深度联动、动态叫声与单配对静音、手部/肘部/手臂平滑与骨骼渲染重排、状态提示条与覆盖游戏按键、游戏内右键配对菜单。

## 四、验证结果

- **全量 12 套离线回归测试全部通过**：
  - `Alignment`：PASS
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS（15 抱姿与 9/12 抱姿旧存档迁移、编辑重置、网络往返与旋转数学）
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（87/87）
  - `RoundTrip`：PASS（104/104 对照 `main/source 0.1.1606`，且 `--simulate-normal` 104/104 通过）
  - `SharedConfig`：PASS（39/39）
  - `SkinExposure`：PASS（40/40）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 112 边界用例）
- **Release 构建与本地部署**：
  - `GrabbySlappy.csproj` Release 构建通过（0 错误、25 既有警告），已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（清单 `GrabbySlappyUI.json` 版本 `0.1.1607.0`、`DalamudApiLevel: 15`）。
  - 卫月 MCP 核验：本次调用 `wait_for_dev_plugin` / `get_dev_plugin_state` 返回 `session_not_found`（当前未连接到运行中的卫月客户端），待进入游戏并连接开发版插件后自动加载/确认即可。

## 五、建议实机确认项

1. **雾紫 / 白桃粉双主题下新窗口视觉**：依次打开 `/slappy remote`（玩具遥控）、DPS 设置 → 柱体 →「配置贞操锁」、DPS 设置 → 表情（8 种风格预览、吐舌、口水丝选点）、游戏内右键配对玩家的「权限」独立窗与 `/slappy move` 拖动状态提示，确认双主题下配色、圆角、停靠/缩放与文字清晰无裁切。
2. **新互动功能实机表现**：测试抓尾与 `/slappy tail` 牵尾拖动、手部 DPS「拍弄」软态柱体、3 种新抱姿（正面托举 / 单手托举 / 倒立 69）及抱姿微调迁移、单配对音频静音与右键菜单暂停/恢复。
3. **贞操锁与 Corruption 联动隔离**：穿戴配置的贞操锁并开启/关闭「锁内喷液」触发高潮，确认开启锁内喷液时仅喷透明液体且不向 Corruption 误报精液层；关闭时锁孔射精仍按真实皮肤命中正常联动。
4. **共享存档与按键覆盖**：开启/关闭 `覆盖游戏按键`、配置贞操锁 / 玩具路由 / 单配对静音后重启插件或与普通版切换，确认设置与配对权限正常保留。
