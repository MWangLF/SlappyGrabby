# UI 重做版 0.1.1661 同步与维护记录

- 日期：2026-12-21（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1660`（相对 `0.1.1610` 增量同步）

## 一、从 `main` 0.1.1660 同步的新增与修复内容

1. **身上保留精液跨端同步（`CumKeepSync.cs`、`CumKeep.cs`、`RemoteHands.cs`）**：
   - 将本人角色身上已沉淀的精液点、拉丝与糊眼状态按小端二进制分页编码（Base64），通过 `"kcp"`（分页数据）、`"kcv"`（当前版本）、`"kcr"`（请求重发）同步给配对玩家（含后进场玩家）；`SendHands` 在 `MaxStateLength` 余量内附带分页发送。
   - 保留换装映射兼容（`KeptAnchor` 新增默认参数 `bool Sent = false`），配对收到后仅在视觉层恢复其身上的痕迹。
2. **待机表情与舌头上下倾角（`IdleFace.cs`、`IdleExpressions.cs`、`IdleFacePoses.cs`、`Faces.cs`、`FaceDynamics.cs`、`TongueRig.cs`、`Drool.cs`、`DroolPick.cs`）**：
   - 新增 `/slappy face`（或 `faces`）待机表情窗口，支持「日常表情 / 更多表情」、强度（5%–500%）、吐舌、舌头上下倾角（±30°）、口水与附着点点选，非 DPS 状态下保持并同步给附近配对玩家（`"idf"` / `"fmtl"`），进入 DPS 时自动让位给 DPS 动态表情、结束后恢复。
   - DPS 动态表情同样新增「舌头上下」倾角调节（同步写入 `DpsPresets` 与 `DpsReset`），并新增 `EyesOnTarget`（选中目标时眼睛自然注视目标，翻白眼/阿黑颜除外）。
3. **手势面板与 3D 拖动编辑（`CharacterSigns.cs`、`SignEdit.cs`、`SignFaces.cs`、`HandSigns.cs`、`HandDpsEdit.cs`）**：
   - 新增 `/slappy signs` / `/slappy signs off` 手势窗口，支持单手、双手与挑逗手势（手指进出 / 嘴边撸动 / 轻触下唇 / 框住嘴唇，挑逗手势支持联动表情与吐舌），并通过 `"hsg"` / `"hsga"` 同步给附近配对玩家。
   - 支持勾选「编辑」在屏幕手部与手肘显示 3D 拖动手柄（左键移动、右键旋转、Shift 翻滚、滚轮前后推拉、Ctrl 镜像同步另一只手），按手势与左右手分别保存至 `Settings.SignEdits`。
   - 同步引入手部 DPS 3D 拖动编辑基础模块（`HandDpsEdit.cs`，提示文案已汉化）与 `HandStroke.ElbowStroke / ElbowFinger / ElbowPat` 字段。
4. **同步列表「可见配对」、整组静音与同步插件状态（`AutoPair.cs`、`Sync.cs`）**：
   - `AutoReport` 区分已响应与活跃同步插件；同步页新增「可见配对」分组（汇总附近在线的直连与自动配对）与整组静音按钮（仅修改当前列表玩家的个人音效覆写，受搜索筛选影响）。
   - 直接配对列表改为未暂停优先、已暂停靠后的稳定分区排序（不改变保存顺序），同步提供「直接配对」整组静音按钮。
5. **69 双向口交、音效细化与防抖改进**：
   - **69 双向口交共存（`Dps.cs`）**：允许与同一对象同时互相口交（不再互斥终止另一方）。
   - **授权请求提示音（`ConsentPrompt.cs`、`OptionsPages.cs`）**：收到新授权请求时播放游戏聊天提示音 `<se.1>–<se.16>`（`Settings.ConsentSound`，默认 5，可设为「无」静音）。
   - **牵引绳链条音效细化（`Sounds.cs`、`OptionsPages.cs`）**：新增「移动时的链条碰撞声」开关（`SoundChainMoving`）与「牵引绳音量」独立滑块（`SoundLeashVolume`，0–200%）。
   - **晃动防抖与骨骼追踪（`Jiggle.cs`、`Bodies.cs`、`Hands.cs`、`SkinPoints.cs`、`SkinTrack.cs`、`LeashActor.cs`、`Dangle.cs`）**：`JiggleWrite` 同步登记到 `body.Jiggled` / `handBodies.Jiggled` 避免未重新动画化的骨骼被误判为新姿势；布娃娃在手势激活时自动避让对应手臂。
   - **开发者工具**：新增 `/slappy face capture`（`FaceCapture.cs`）与 `/slappy hand demo`（`HandDemo.cs`）。

## 二、UI 分支专属适配与兼容确认

- **双主题与既有 UI 零回归**：
  - 跳过上游普通版的绿开关（`UiToggle.cs`）、侧栏设置浏览器外壳（`SettingsBrowser.cs` / `SettingsCatalog.cs` / `SettingsControls.cs` / `SettingsOverview.cs`）与 `PairAudioUi.cs` / `SyncToolbar.cs`，完整保留 UI 版雾紫 / 白桃粉双主题、`PanelWindow` / `ZoomWindow`、主窗与迷你条平滑过渡、卡片式同步页、侧边停靠标签与顶部图标分组设置页。
  - 将新增的 `IdleFaceWindow`、`SignsWindow`、`FaceCaptureWindow`、`HandDemoWindow` 统一适配至 `ZoomWindow` / `UiTheme` 双主题控件与图标，并在主窗「互动」页新增「角色」操作组（待机表情 / 手势）以及活动条状态显示与一键关闭。
  - 将「授权提示音」「移动时的链条碰撞声」「牵引绳音量」以 `UiTheme.Combo` / `UiTheme.SwitchRow` / 自定义滑块融入现有「授权」与「音效」设置卡片。
  - 保留 `MainLayout.cs`（`MainSection`）及上游 `0.1.1660` 全部新增 `Settings` 字段，确保普通版与 UI 版共享存档无损往返。
- **Corruption Exposure v1 冻结边界确认**：
  - 静态扫描与源码审计确认：`CumKeepSync.cs`、`IdleFace.cs`、`CharacterSigns.cs`、`SignEdit.cs`、`HandDpsEdit.cs` 零调用 `ObserveExposure*`、`NoteSkinContact` 或 Corruption 接口；`CumKeepSync` 仅同步视觉层 `keptGroups` / `eyeCovers`，不触发或伪造 `layer` / `creampie` / `clean`。
  - 完整保留 `AutoPair.OnFrameworkUpdate` 中的 `RuntimeReady()` / `UpdateCorruption()` 调度与既有防重放守卫。

## 三、Corruption 联动候选排查

> 已追加记录至 [Corruption联动候选.md](Corruption联动候选.md)（本次未自行实现任何新联动）：
> - **C-07**：挑逗手势与联动表情（`/slappy signs`，`hsg`/`hsga`）——低优先级轻度兴奋度候选。
> - **F-07**：待机表情、吐舌与口水（`/slappy face`，`idf`/`fmtl`）——与 F-06 同属唾液/表情类候选，未来若接入须走新 kind + 独立开关，绝不复用精液 `layer`。
> - **第四节归档**：身上保留精液跨端同步（纯视觉，天然隔离 Exposure v1）、常规/双手手势与 3D 拖动编辑、69 双向口交、授权提示音与牵引绳链条音效、可见配对列表、晃动防抖与开发者工具。

## 四、验证结果

- **全量 12 套离线回归测试全部通过（13/13）**：
  - `Alignment`：PASS
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（91/91）
  - `RoundTrip`：PASS（104/104 对照 `main/source 0.1.1660`，含 0.1.1660 全部新字段与 `HandStroke.Elbow*` 往返；`--simulate-normal` 104/104 通过）
  - `SharedConfig`：PASS（39/39）
  - `SkinExposure`：PASS（40/40）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例，验证 `IdleFaceState`/`KeptSyncSaysState` 与分页 `SendHands` 兼容旧版互通）
- **Release 构建与本地部署**：
  - `GrabbySlappy.csproj` Release 构建通过（0 错误、26 既有警告），已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（清单 `GrabbySlappyUI.json`：`InternalName=GrabbySlappyUI`、`AssemblyVersion=0.1.1661.0`、`DalamudApiLevel=15`）。
  - 卫月 MCP 核验：本次调用 `get_dev_plugin_state` 返回 `session_not_found`（未连接到运行中的卫月客户端），待启动游戏后可验证热加载与日志。
  - 已核实 `D:\Gongjv\AI\ZC\Slappy\main` 工作树完全干净，未受任何改动。

## 五、建议实机确认项

1. **待机表情与手势双主题窗口**：分别在雾紫（暗色）与白桃粉（亮色）主题下打开主窗「互动 → 角色」中的「待机表情（`/slappy face`）」与「手势（`/slappy signs`）」，检查卡片配色、选中高亮、3D 拖动手柄交互、挑逗手势联动表情/吐舌以及主窗活动条一键清除/放下效果。
2. **身上保留精液跨端同步**：与配对玩家测试身上保留精液在换装后及另一名配对玩家后进场时是否正常同步显示，且开启 Corruption 联动时不会因此重复上报或误触发 `layer`/`clean`。
3. **同步页「可见配对」与整组静音**：确认附近在线配对归入「可见配对」卡片组、直连配对按未暂停优先排序、点击分组喇叭可静音/恢复当前可见列表或直接配对组，且搜索筛选下无 ImGui ID 冲突。
4. **音效与 69 双向口交**：在「设置 → 授权」试听授权提示音、在「设置 → 音效」切换牵引绳移动链条声与牵引绳独立音量；测试同一配对目标下 69 双向口交可同时进行。
