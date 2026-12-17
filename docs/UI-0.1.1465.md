# UI 重做版 0.1.1465 维护与兼容记录

- 日期（UTC+8）：2026-12-18
- 状态：已同步普通版 0.1.1464、完成 UI 风格适配、文字对齐与多悬浮窗排序过渡动画优化、全量离线回归、独立 Release 构建、开发版热重载与打包，发布到 `ui-purple` 分支与 Release。
- 普通版同步基线：`f8adf92`（0.1.1438）→ `f0df755`（0.1.1464）。
- UI 版本号：`0.1.1465`（基于上游 0.1.1464，沿用 UI 分支 +1 命名惯例）。

## 一、同步的普通版 0.1.1464 新功能

1. **液体系统**（新增 `source/FluidTest.cs`、`source/FluidPick.cs`、`source/FluidSync.cs`、`source/FluidActors.cs`、`source/LeashFiles/m8146b0001_milk.mdl`、`source/LeashFiles/m8146b0001_squirt.mdl`）：
   - 支持阴部喷液（`squirt`）与双侧乳头泌乳（`milk`），含高潮延迟喷发、乳交/插入 30 秒持续滴奶、阴部指交 30 秒持续滴液，以及插入物占用时的喷溅模式。
   - 新增「选择乳头位置（另一侧自动镜像）」与「选择阴部液体位置」皮肤点位拾取（`FluidPick.cs`），未设置时回退乳尖或配置穴阴部位置；支持自定义粗细、上下/左右角度与喷射力度。
   - 8 米内配对玩家通过 `lq`（20 项液体状态与外观）与 `pd`（滴落水坑）字段同步可见（`FluidSync.cs`）；本地演员在 GPose / 演员控制下可按各自液体设置触发（`FluidActors.cs`）。
   - 新增命令 `/slappy squirt [loop]`、`/slappy milk [loop]`（或 `lactate [loop]`）、`/slappy fluids stop`。
2. **心形悬浮菜单扩展**（`ClimaxHeart.cs`、`GposeHeart.cs`）：
   - 无柱体但有阴部时，左上角按钮切换为「喷液」；开启「高潮时喷奶」后悬停高潮/喷液按钮旁挂出「喷奶」按钮（单独触发高潮或喷液不带出乳汁）。
3. **`/sweep` 地面打扫**（新增 `source/SweepCum.cs`）：
   - 自己、配对玩家或本地演员使用 `/sweep` 表情时，清理脚边 1 米范围内的地面精液团、拉丝与水坑（不清理任何人身上的痕迹），并在 300 秒内忽略该位置重发的远端水坑。
4. **通用授权提示**（新增 `source/ConsentPrompt.cs`）：
   - 牵手、牵引绳、抱起、亲吻、脱衣、打斗、DPS 的授权弹窗统一为 `ConsentPrompt`，可在「设置 → 授权」切换 **Dalamud 弹出提示（Toast）** 或 **居中窗口**；新增退出/登出自动关闭待处理 Toast。
5. **DPS 速度链同步改进**（`DpsSpeed.cs`、`RemoteHands.cs`）：
   - `DpsSpeedState` 始终发送 `dsp`（含 100%）与 `dsq`；`RemotePlayer` 新增 `DpsSpeedChangedAt`，旁观整条 DPS 链时 `ChainSpeed` 取最近变更者的速度；旧插件/未计数配对兼容逻辑保留。
6. **设置重置与交互细节**（`DpsReset.cs`、`OptionsWindow.cs`、`DpsSounds.cs`、`Faces.cs`、`MainPanel.cs`、`ServerInfoBar.cs`、`Dps.cs`）：
   - DPS 设置新增分区 `[18] 液体`，并扩展大量开关/滑块/下拉的单项重置箭头与精液颜色重置。
   - 亲吻支持目标唇吻独立的按住/切换模式（`LipKissToggle`）；服务器信息栏悬停提示列出附近配对名字/UID；`Dps.cs` 支持同一根柱体与手/嘴针对不同部位并存。

## 二、UI 分支适配与冲突处理（保留 UI 自有修改）

1. **保留的 UI 专属实现**：
   - 完整保留雾紫/白桃粉双主题与 `UiTheme` 控件、顶部导航、主面板/迷你条淡入淡出、侧边柔弧磨砂标签与跟窗动画、自定义 `PanelWindow`/`DpsWindow`/`DpsConfigWindow`/`ZoomWindow`、`LineUp` 对齐微调、演员侧边栏与国服中文演员名（`演员甲`~`己`）及过场父级解绑修复。
   - `SettingsWindow.cs` 保留 UI 分支自有实现，未套用普通版旧主窗口的自适应重构（UI 主窗口由 `MainPanel.cs` 独立实现）。
2. **文件级适配与细节修复**：
   - `OptionsWindow.cs` & `UiControls.cs`：新增 `DpsSection(18, "液体###dpsliquids", ...)` 并将 `DpsSectionNames` 扩展到 19 项；`UiTheme.SwitchRow` 增加可选 `reset` 回调以兼容单项重置箭头，并统一 `SwitchRow`、`DpsSounds`、`Knot`、`PenisSettings` 文本与重置按钮/滑块的垂直居中对齐；`UiTheme.CursorHint` / `EndFrameOverlays` 升级为多悬浮窗按顺序竖直排队（自动去重、独立圆角卡片、6px 间距、边缘防裁切），`DpsReset` / `DpsSounds` / `Knot` / `Dangle` / `SettingsWindow` 悬浮提示统一接入主题气泡，同时把 `OptionsWindow` 多处紧跟在 `ResetIcon` 后的 `Tip(...)` 放回对应滑块/下拉控件后；液体分区悬浮提示统一改用 `Tip(...)`（`UiTheme.Hint`）；`DpsSoundsBody` 同步 `PlapOn/PlapSound`、`BjSucks/BjSuckSound`、`BjGags/BjGagSound` 与 `RoomEcho` 重置。
   - `OptionsPages.cs`：授权页顶部新增 `opt_consent_mode` 卡片提供「授权请求方式」下拉（Dalamud 弹出提示 / 居中窗口）；**修复合并后 `opt_consent` 卡片首行用 `=` 覆盖 `changed` 导致切换提示方式不触发 `Save()` 的问题**（改为 `|=`）。
   - `ConsentPrompt.cs`：居中窗口分支接入 `UiTheme.PushWindow(config.PurpleTheme, floating: true)`，请求者名字使用 `UiTheme.Violet`。
   - `DpsDev.cs`：保持 `PanelWindow` 双卡片布局，在液体卡片内接入喷液/泌乳控制、选点预览与 3 列自适应 `FluidSliders`；**修复「停止##fluids」按钮紧跟满行滑块后使用 `SameLine(96 * s)` 导致的重叠问题**（改为新行缩进 `SetCursorPosX`），并统一 `UiTheme.Hint` 提示。
   - `MainPanel.cs`：右键亲吻卡片绑定菜单新增「目标唇吻模式：按住 / 切换」（`LipKissToggle`）。
   - `ClimaxHeart.cs` & `CumAim.cs`：合并 `fromHeartButton` 与无柱体高潮分支，同时完整保留 UI 的 `RequestObservedReceiver`、`NoteLocalClimaxStart` 观测钩子与 `OpenDps(true, UiPanelState.ButtonCenter)`。
   - `Sync.cs`：保留 UI 配对布局并补齐 `ToCardEdge()` 供 `AutoPair.cs` 使用；`ServerInfoBar.cs` 保留 UI DTR 点击行为并接入附近配对列表 tooltip。
   - `Plugin.cs`：合并 `UpdateFluidPick`、`ApplyFluidTest`、`CloseConsentToasts`（帧末/登出/卸载）与液体命令，保留 UI 的 `DrawSideTabs`/`DrawQueuedActorDrawer`/`StopRuntime`。
3. **共享存档与 Corruption 既有兼容核验**：
   - 未修改 `CorruptionLink.cs`、`CorruptionEvents.cs`、`CorruptionBridge.cs`、`Exposure.cs`、`ExposureSkin.cs`、`SharedConfigStore*.cs`、`SharedStartup.cs`；Exposure v1 冻结契约（`ApiVersion=2`、`ExposureApiVersion=1`、9 字段 JSON、`layer|creampie|drip-end|clean|reset`）、真实命中门槛与授权边界未改变，未新增网络 Exposure 字段。
   - 新增配置字段（`ConsentNotifications`、`Squirt*`、`Milk*`、`PussyDrips`、`LactateOnClimax`）随普通版公共 `Settings` JSON 自动往返保存；UI 独立白名单字段未变。

## 三、留待后续 Corruption 联动兼容的新内容记录（本次未实现新兼容）

以下 0.1.1464 新内容具备后续接入 Corruption 联动的候选价值，按要求**本次仅作记录、不实现任何新的联动逻辑或契约改动**：

1. **液体系统与 8 米配对同步**（`FluidTest.cs`、`FluidSync.cs`、`FluidPick.cs`，字段 `lq` / `pd`）：
   - 喷液（squirt）、泌乳（milk）、乳交/插入持续滴奶、阴部持续滴液与地面水坑同步目前均为纯视觉表现，不产生 Exposure `layer`/`creampie`/`drip-end` 事件，不触发受孕判定，也不修改既有 `cl`/`cx` 协议。
   - 后续若要与 Corruption 联动（例如喷液/泌乳影响兴奋度、湿润/体液状态或专属外观层），应通过独立开关与新的协议/事件类型实现，**不得复用或污染 Exposure v1 的精液 `layer`/`creampie` 语义，也不得放宽真实互动与显式授权边界**。
2. **本地演员液体**（`FluidActors.cs`）：
   - 仅在 GPose / 演员控制模式下作用于本地演员（`FluidActor` 明确排除本人与远端配对玩家），不发送网络数据，也不触发 Corr；后续若考虑演员联动需遵循 0.1.1439 已记录的本地演员边界。
3. **`/sweep` 地面打扫**（`SweepCum.cs`）：
   - `SweepFloor` 明确跳过角色身上的痕迹（`if(group.Owner != 0) continue;`），只清理地面精液团、拉丝与水坑，因此不触发 Exposure `clean` 上报，符合「仅本人身上清理上报 `clean`」的既有契约。
   - 后续若 Corruption 扩展环境/地面卫生相关状态，可将此作为候选观测点（注意远端玩家扫地仅凭本地可见表情判定，不携带互动授权）。
4. **无柱体高潮与心形「喷液 / 喷奶」入口**（`ClimaxHeart.cs`）：
   - 本人无柱体但通过正常高潮路径触发时，仍走既有的 `NoteLocalClimaxStart` 观测；单独点击心形旁「喷奶」仅启动视觉泌乳，不触发高潮与 Corr 上报。后续可按需评估是否为喷液高潮或独立喷奶增加可选兴奋度联动。
5. **通用授权提示（`ConsentPrompt.cs`）与 DPS 速度链同步改进（`DpsSpeed.cs`）**：
   - 仅改善提示展示形式与旁观速度同步，不改变互动授权状态机与 Corr 边界。

## 四、离线回归、Release 构建与开发版核验结果

1. **离线回归（12 项全通过）**：
   - `WireExposure`：`PASS 11 versions, 121 ordered pairs, 3993 packets + 112 edge cases`（适配 `NewUI` 的 `FluidSyncState`/`ReceiveFluidSync`、`lq` 数组与始终输出 `dsp`；旧版基线断言未放宽）。
   - `SkinExposure`：`PASS 40 synthetic skin, pool and cleanup scenarios`（补 `ActorFluidsOnClimax` 空桩）。
   - `Alignment`：`PASS`（提取 `ChainSpeed` 并按 0.1.1464 `DpsSpeedNow` 对已计数新协议配对不重复回退旧速的行为更新预期）。
   - `CarryRotation`：`PASS`。
   - `RoundTrip`：`Total: 88/88 passed`（普通版 `fork/source 0.1.1464` ↔ UI `0.1.1465` 共享存档往返、旧版缺字段与迁移全通过）。
   - `ExposureContract`：`36/36 passed` + `PASS 10 sender -> receiver engine scenarios`。
   - `SharedConfig`：`39/39 passed`；`Bridge`：`PASS 25 adapter checks`；`CorruptionEvents`：`13/13 passed`；`Link`：`PASS 87 framework and authorization scenarios`；`Startup`：`10/10 passed`；`WindowMotion`：全套通过。
2. **Release 构建与产物核验**：
   - 命令：`dotnet build source/GrabbySlappy.csproj --no-restore -c Release -o artifacts/build-0.1.1465`
   - 结果：`0 个错误，21 个警告`（与 0.1.1439 持平，零新增警告）。
   - 清单与程序集：`InternalName=GrabbySlappyUI`，`AssemblyVersion=0.1.1465.0`，最新 MVID=`1e3e6356-ae0b-4e7f-91b0-9ff432817bce`；已核验 `GrabbySlappy.Leash.m8146b0001_milk.mdl` 与 `GrabbySlappy.Leash.m8146b0001_squirt.mdl` 嵌入 DLL。
3. **本地开发目录部署与热重载核验**：
   - 已将最新 `GrabbySlappyUI.dll`、`.pdb`、`.deps.json`、`.json` 部署到 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\`，并在卫月完成自动热重载核验（`state=Loaded`，`buildMatches=true`，`loadedBuildMvid=1e3e6356-ae0b-4e7f-91b0-9ff432817bce`）。
