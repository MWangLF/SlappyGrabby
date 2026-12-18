# UI 重做版 0.1.1515 同步与维护记录

- 日期：2026-12-19（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1514`（相对 `0.1.1464` / `f0df755` 增量同步）

## 一、从 `main` 0.1.1514 同步的新增与改进功能

1. **抓胸模式（Grab Tits，`GrabTits.cs`）**：
   - 支持 `/slappy grabtits`（或 `grab tits`）以及在 DPS 面板点击「乳交 / 胸部」块弹出菜单选择「抓胸」或「乳交」。
   - 支持循环 / 揉捏 / 揉转 / 拉扯 / 晃动 5 种模式、独立手部速度滑块（25%–300%，支持滚轮微调与右键恢复 100%）、表情/叫声联动、配对同步（`"gt"`）以及心形高潮联动（抓他人胸部按心形触发对方积蓄高潮，被抓时按心形进入自身积蓄高潮）。
2. **挤奶按键（Milk Key，`MilkKey.cs`）**：
   - 在「设置 → 按键 → DPS」新增按键 `22`「挤奶」（`Settings.MilkKey`）；手抓在自己或他人胸部时按住持续挤压并按侧触发单/双侧泌乳，支持配对同步（`"mk"` 与 `"lq"` 第 21 位 `MilkByHand`）。
3. **POV+ 调整（第一人称隐藏头部，`PovHead.cs`）**：
   - 在「设置 → 通用 → 界面与功能」卡片新增开关与「头部下移」（-50..100 厘米，默认 15）、「头部大小」（1..100%，默认 1%）滑条（均支持右键恢复默认），并在卸载 `StopRuntime()` 时通过 `PovHeadBack()` 恢复骨骼。
4. **口交、手部、蹲姿与稳定性改进**：
   - 口交与手部可同时作用于同一对象（边口边撸 / 边舔边指交），`HandDps.cs` 新增 `StrokeUnderLips` 使手部行程自动避让嘴唇。
   - `Dps.cs` 平滑化柱体长度采样，`Kiss.cs` 增加嘴唇局部坐标稳定滤波 `KissLipsSteady` 与 `HeadWatch.cs` 诊断追踪，`TimelineSequence.cs` 同步口交起伏速度。
   - `Crouch.cs` / `KissLegs.cs` / `Actors.cs` 改进蹲姿/跪姿与 Customize+ 适配，演员下蹲滑条仅在拖动/右键时写入，避免覆盖滚轮跪起状态。
   - `PenisSoft.cs` 新增动态柱体对触碰/拍打的物理响应；`FluidPick.cs` / `FluidSync.cs` / `FluidTest.cs` / `Interaction.cs` 补齐液体 C+ 采样与按侧手挤同步。

## 二、UI 分支专属适配与既有能力保留

- **UI 风格适配**：
  - `MainPanel.cs`：`DpsActive()` 纳入 `plugin.GrabbingTits`，抓胸进行中时主窗 DPS 导航图标同步点亮。
  - `OptionsPages.cs`：POV+ 调整接入「界面与功能」卡片，使用 `UiTheme.SwitchRow` 与自定义圆角轨道 `Slider`（支持右键重置）。
  - `SettingsKeys.cs` / `SettingsWindow.cs` / `OptionsWindow.cs` / `UiControls.cs`：挤奶按键接入 DPS 按键分组；胸部弹窗菜单与抓胸模式下拉全部使用 `UiTheme.BeginPopup` / `UiTheme.Combo` / `UiTheme.Hint`；保留 UI 响应式「全部停止」布局；修复主页 DPS 卡片「进行中的 DPS」中 `NowRow` 取消按钮（`×`）错位并在主页卡片中显示进行中的「抓胸」行；修复设置页 DPS 面板因「攻 / 受」两行同帧重复调用 `DpsPartPicker` 导致的二级菜单空白问题（`UiControls.BeginPopup` 增加同帧防重入、`DrawDpsSpots` 拆分单次绘制并按宿主窗口作用域绑定）；统一主页 DPS 页与完整 DPS 窗的「乳交」部位名为「胸部」；在「胸部」二级菜单中补齐启用抓胸/乳交后的「停止」选项；在 `UiControls.cs` 新增 `CenterTextY` / `SameLineCenteredText` / `CenteredTextAt` / `InlineSwitch` 辅助方法并统一各页面（设置页 DPS、脱衣页、授权页、同步页、布娃娃、牵引绳、集体动作、玩具、命令弹窗、新手引导等）文字与同行按钮/开关的垂直居中排版。
  - `GrabTits.cs` / `Dps.cs` / `DpsWindows.cs` / `SettingsWindow.cs`：保留完整 DPS 窗口内「自动打开」（`Settings.DpsAutoOpen`）开关及自动弹出机制，并将「胸部」按钮的「抓胸」一并纳入 `DpsAutoOpen` 开关控制；统一全部 6 个 DPS 部位按钮及其二级菜单（口部 / 胸部 / 左手 / 右手）的交互行为——再次点击已启用项或点击底部「停止」均可直接停止（即使中途取消选中目标也能正常停止），点击同组另一项则直接切换。
  - `Interaction.cs`：修复 `AddTargets(..., everything: true)`（供 `TargetFor` 调用）在部位超出屏幕画面或位于镜头后方时因 `WorldToScreen` 返回 `false` 而丢弃 3D 目标的问题——非鼠标命中查询不再要求部位在画面内，从而修复镜头未照到胸部时「抓胸」启动失败或切走视角时暂停的问题（鼠标点击命中与拍打圈仍保持 `pixels > 0` 屏幕过滤）。
  - `ClimaxHeart.cs`：完整保留 `0.1.1467` 心形面板防裁切窗口尺寸、二级按钮悬停半径与前景药丸标签自动避让；抓胸高潮冷却环遵循雾紫/白桃粉双主题配色。
  - 完整保留 `0.1.1466` 卫月背景模糊禁用、多视口/副屏坐标与样式隔离、国服演员识别修复与全部双主题动效。
- **既有兼容与测试修复**：
  - 共享存档：`Settings` 新增 9 个公开字段与 `main` 0.1.1514 完全一致，`RoundTrip`（88/88）和 `SharedConfig`（39/39）全部通过。
  - 协议兼容：`tests/WireExposure/Fixture.cs` 与 `Program.cs` 适配 `0.1.1514` 的 `FluidSyncState`（21 位 `lq`）及 `GrabTitsState`/`MilkKeyState` 桩，11 个版本 121 组交叉收发全部通过，未改动任何 `cl`/`cx` 或 Exposure 协议边界。
  - Corruption 冻结契约：`ExposureContract`（36/36 + 10 场景）、`CorruptionEvents`（13/13）、`Link`（87/87）、`SkinExposure`（40/40）全部通过。

## 三、新增 Corruption 联动候选（仅记录，本次未实现）

> 已统一汇总至 [Corruption联动候选.md](Corruption联动候选.md)（编号 `C-03`、`C-04`、`F-03`），**本次不改动现有 Exposure v1 契约与授权逻辑**：

1. **抓胸（Grab Tits）持续揉捏 / 晃动 → 兴奋度（Arousal）**：
   - 当已授权配对或本人处于 `GrabbedTitsNow(me)` 状态时，可考虑按既有的 5 秒节流窗口（与拍打/撞击共用或独立限频）缓慢累计兴奋度。
2. **抓胸高潮（`GrabTitsClimax` → 对方触发 `SoloSeqStart`）→ 本人高潮（Climax）联动**：
   - 目前通过抓胸触发的 `SoloSeqStart()` 走自慰积蓄高潮路径，未自动触发 Corruption 本人高潮事件；后续如要接入，需确认是否纳入「同步本人高潮」并区分合法配对来源与 GPose/测试克隆体。
3. **挤奶按键（`MilkKey`）触发的手挤泌乳**：
   - 与 `UI-0.1.1465.md` 中的泌乳/喷液候选一致，若未来 Corruption 兼容版新增乳汁/喷液类 Exposure kind，可一并评估是否上报（需先扩展双方冻结契约与独立授权开关，不可复用现有精液 `layer`）。

## 四、验证结果

- 12 套离线回归测试全部通过：`Alignment`、`Bridge`（25/25）、`CarryRotation`、`CorruptionEvents`（13/13）、`ExposureContract`（36/36 + 10 场景）、`Link`（87/87）、`RoundTrip`（88/88，对照 `main/source 0.1.1514`）、`SharedConfig`（39/39）、`SkinExposure`（40/40）、`Startup`（10/10）、`WindowMotion`、`WireExposure`（11 版本 121 组 3993 包）；本次 UI 修复后复跑 `RoundTrip`（88/88）、`SharedConfig`（39/39）、`WindowMotion`、`Startup`（10/10）全部通过。
- Release 构建 0 错误、21 既有警告，已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\` 并在卫月热重载生效（`Loaded`，无警告/报错）。
