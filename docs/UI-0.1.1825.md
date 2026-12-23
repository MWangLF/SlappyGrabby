# UI 重做版 0.1.1825 同步与维护记录

- 日期：2026-12-23（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1824`（commit `2aa00ed`，相对 `0.1.1746` `48e9ae9` 增量同步）

## 一、从 `main` 0.1.1824 同步的新增与修复内容

1. **新增 `Aftertouch` 渲染子模块与依赖（`.gitmodules`、`Aftertouch/`、`source/GrabbySlappy.csproj`）**：
   - 引入 `https://github.com/AdysonLN/Aftertouch.git` 子模块（commit `d4d6648e522c76278df63aa6d93bcd337dd5caea`），接入 `Aftertouch.csproj` 与 `Aftertouch.Render.csproj`、`TerraFX.Interop.Windows.dll` 以及嵌入资源 `RpProps/*.zip`。
   - 开发部署与打包均同步携带 `Aftertouch.dll` 与 `Aftertouch.Render.dll`。
2. **RP 道具系统（`/slappy props`：`Rp*.cs`、`RpWindow.cs`、`RpProps/RpProps.zip`、`Sounds/rp_*.ogg`）**：
   - 支持饮品（威士忌杯、高球杯、马提尼杯、碟形香槟杯、红酒杯、酒瓶、醒酒器）及倒酒、液量、气泡效果；支持抽烟类道具（香烟、手卷烟、打火机、烟盒、电子烟笔）、自动抽吸循环、5 种持烟姿势、嘴唇位置偏移、GPU 烟雾渲染、3D 手部/手肘拖动微调与 RP 音效开关（`RpSounds`）。
   - 主窗口「角色」区新增「RP 道具」按钮（右键可复制 `/slappy props`），「进行中」列表与「全部停止」联动展示并收起道具。
3. **DPS 手持玩具箱与按摩棒通道（`ToyBox.cs`、`ToyWindow.cs`、`Toys.cs`、`LeashFiles/m8146b0001_toy1~6.mdl`、`Sounds/vibe_1~12.ogg`）**：
   - 支持左右手握持 6 种互动玩具（假阳具 / 双头阳具 / 触手 / 兽形阳具 / 飞机杯 / 按摩棒），自定义主体与点缀双色、长度/粗细/大小、7 种抽插节奏、速度与深度范围、快捷键 `ToyMotionKey`（按键 24，支持切换/按住）以及 3D 手部/手肘拖动。
   - 实体玩具（`Toys.cs`）支持将手持玩具箱深度/行程映射至持有人，并在「遥控」通道新增「按摩棒」行（`ToysWandTaken` / `ToysWandGiven` / `ToysWandStrength`）。
   - 主页「DPS」选项卡与完整 DPS 窗口均新增「玩具」入口按钮，主窗口「进行中」列表显示手持玩具并可一键收起。
4. **3D 实时手部预览、姿势高亮预览与独立手肘拖动（`HandPreview*.cs`、`HandleGhost.cs`、`ElbowHandle.cs`、`HoldElbow.cs`、`Arm*.cs`、`HandPlace*.cs`、`SkinSurface.cs`）**：
   - 新增 `ShowHandPreview` / `ShowPosePreview`（`Version = 49` 迁移默认双开）及 `HandPreviewColor` / `HandPreviewFarColor`（右键恢复默认），并在「设置 → 抓取」顶部提供独立「预览」卡片。
   - 抓取与手势/道具/玩具编辑支持自然手臂求解、贴肤优化与独立手肘拖动；同步更新抓取键提示与 `DevWindow` 开发预览选项。
5. **手机群像面板与快捷手势/表情下拉框（`PhoneCrowd.cs`、`PhoneCrowdUi.cs`、`PhonePick.cs`、`PhoneToolbar.cs`、`PhonePoses.cs`、`PhoneStick.cs`）**：
   - 手机镜头切换整合为单按钮循环（自拍 / 后置 / 自己）；新增「群像」悬浮面板支持 NPC/玩家筛选（`PhoneCrowdNpc` / `PhoneCrowdPc`）、1–25 米范围、逐人开关看镜头并单独设置手势与表情（仅本地生效，移除旧 `Settings.PhoneCrowd`）。
   - 手机工具条手势与表情选择升级为可搜索下拉框 + 左右切换箭头 + 内联强度/吐舌/口水微调。
6. **待机表情导出 `.pose`、遥控玩具微调、同步码变更确认与性能监控（`FacePose.cs`、`IdleFace.cs`、`RemoteToy.cs`、`RemoteToyProps.cs`、`CodeTrust.cs`、`Sync.cs`、`Warm.cs`、`Perf*.cs`、`Plugin.cs`）**：
   - 待机表情页脚新增「导出姿势」功能，可逐帧预览并导出 `.pose` 供 Brio / Anamnesis 载入（`FacePoseFolder`）。
   - 遥控玩具新增位置与旋转微调，并采用 `savePending` + `FlushChanges()` 延迟落盘。
   - 配对同步码变更时改为显式弹窗确认（`CodeTrust.cs`），`AutoPairPref` 新增 `Uid` 绑定同步码，首次迁移由 `GiveAutoPrefsCodes()` 自动归属既有 `CodePins`（`AutoPrefsHaveCodes`），同步页内联折叠权限区改用 `AutoPrefShown()`。
   - 新增后台预编译 `WarmUp()` / `CodeReady` 与 `/slappy perf` 性能分析窗口。

## 二、UI 分支专属适配与兼容修复

- **双主题、窗口基类与多视口/防停靠适配**：
  - `RpPropsWindow`（`RpWindow.cs`）继承 `CharacterListWindow`、`ToyboxWindow`（`ToyWindow.cs`）与 `PerfWindowView`（`PerfWindow.cs`）继承 `ZoomWindow`，统一接入雾紫暗色 / 白桃粉亮色双主题、圆角卡片、平滑开关动画及侧边停靠标签（`PanelWindow.cs` 配置简洁标签：`道具` / `玩具` / `性能`）。
  - `PhoneCrowdUi.cs`、`PhonePick.cs`、`PhoneToolbar.cs`、`PhoneStick.cs`、`CodeTrust.cs` 移除硬编码深紫与固定白色，全部改用 `UiTheme` 双主题调色板（含选中态 `UiTheme.OnAccent` 防亮色主题文字不可见），并补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
  - 3D 拖动句柄浮窗（`RpWindow.cs` `PoseHandle`、`ElbowHandle.cs`、`ToyBox.cs`）补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
  - `RemoteToyWindow` 保留 `PanelWindow.DrawPanel()` 动画外壳并在其中合入 `savePending` 与 `FlushChanges()`；`SettingsWindow.cs`、`MainPanel.cs`、`SettingsKeys.cs`、`OptionsPages.cs`、`IdleFace.cs`、`CharacterSigns.cs`、`Toys.cs` 均按 UI 版卡片与双主题规范接入新入口与设置项。
- **修复 `SharedConfigStore` 对 `AutoPairPref.Uid` 与 `AutoPrefsHaveCodes` 的兼容缺陷**：
  - `0.1.1824` 为 `AutoPairPref` 新增 `Uid` 字段（默认 `""`），导致 `SharedConfigStore.Json.cs` 的 `Preserve` 原先优先按 `o["Uid"] != null` 匹配数组元素时，会错误地按 `Uid`（而非 `Ident`）匹配 `AutoPairPrefs`，引发多条 `Uid=""` 条目的未知字段串位或丢失。已修复为优先按 `Ident` 匹配、再按 `Uid` 匹配（`SyncPairs` 无 `Ident` 仍按 `Uid`），并在 `ValidatePairs` 校验 `Uid` 必须为字符串类型。
  - `SharedConfigStore.cs` 在 `Migrate` 选择旧 UI 版覆盖权限字段时同步覆盖/清除 `AutoPrefsHaveCodes`，避免遗留普通版的 `true` 导致导入的旧 `AutoPairPrefs` 跳过 `GiveAutoPrefsCodes()` 迁移，同时不把 `AutoPrefsHaveCodes` 放入 `IsAccess` 以防空列表旧存档误报冲突。
  - `Plugin.cs` 将 `Version < 49` 与 `GiveAutoPrefsCodes()` 迁移置于 `if(migrationDirty) store.Save(PersistentSettings())` 之前，保持延迟落盘秩序。
- **既有兼容与 Corruption Exposure v1 边界核查**：
  - `Climax.cs` 保留 `DrawnLalafell` + `!ObjectAlive`、`NoteActionOrigins`、`remoteClimaxes` 4 元组及 `autoReplaying || directReplaying` 防重放守卫并合入队列上限 `< 32`。
  - `LineUp.cs` 与 `Dps.cs` 完整保留全部 DPS 退出自动重置 SimpleHeels 保护及多段 DPS 偏移承接。
  - 源码审计与 `WireExposure` / `SkinExposure` / `ExposureContract` / `Link` 回归测试确认 `0.1.1824` 全部改动未触碰 Exposure v1 冻结契约与 `cl`/`cx` 边界。

## 三、Corruption 联动候选排查

> 已更新至 [Corruption联动候选.md](Corruption联动候选.md)（本次未自行实现任何新联动）：
> - 新增候选 **C-08**：**DPS 手持玩具箱（ToyBox：假阳具 / 双头阳具 / 触手 / 兽形阳具 / 飞机杯 / 按摩棒）**——后续可评估在本人被合法已授权配对（或自身）持玩具抽插或贴按摩棒时，通过独立默认关闭开关纳入既有 5 秒节流兴奋度累计，绝不复用精液 `layer`/`creampie` 或 `Breed`。
> - 其余 `0.1.1824` 新功能（RP 道具、3D 手部/姿势预览与手肘拖动、手机群像面板与下拉框、待机表情导出 `.pose`、遥控玩具微调、同步码确认、后台预编译与 `/slappy perf`）已全部排查归档至第四节。

## 四、验证结果

- **Release 构建**：
  - `GrabbySlappy.csproj`（`0.1.1825`）Release 构建通过：**0 错误、32 警告**（均为上游既有告警，`Aftertouch.dll` 与 `Aftertouch.Render.dll` 一并编出）。
- **全量 12 套离线回归测试全部通过**：
  - `Alignment`：PASS（更新适配 `DpsSpeed.cs` 离线宽限期判断）
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（91/91）
  - `RoundTrip`：PASS（171/171 对照 `main/source 0.1.1824`，覆盖全部 `0.1.1824` 新字段、`AutoPairPref.Uid`、`Version = 49` 默认值与逐项缺失升级；`--simulate-normal` 171/171 通过）
  - `SharedConfig`：PASS（48/48，新增 4 项 `AutoPairPref.Uid` 未知字段保留、非法类型拦截与 `AutoPrefsHaveCodes` 冲突迁移用例）
  - `SkinExposure`：PASS（40/40，更新适配 `ForgetGoneFluid` / `JsonNumbers` / `KeptGroup.Add`）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例，更新适配 `StringBuilder HandsState()`、`ToyboxState`/`RpState` 及 `PickedAt`/`handsUntickTaken`）
- **本地开发版部署与卫月核验**：
  - 已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\`（包含 `GrabbySlappyUI.dll`、`Aftertouch.dll`、`Aftertouch.Render.dll` 及全部依赖与 `GrabbySlappyUI/latest.zip`）。
  - 清单核对：`InternalName=GrabbySlappyUI`、`AssemblyVersion=0.1.1825.0`、`DalamudApiLevel=15`，DLL 大小 `58,342,400` 字节（SHA-256 前 16 位：`fef9ba37e3692f87`）。
  - 卫月 MCP 状态：部署前 `list_dev_plugins` 已确认该 `devbuild` 路径已注册且 `autoReload=true`（当时为 `Unloaded`）；部署后调用卫月 MCP 核验返回 `fetch failed`（游戏客户端/卫月 MCP 连接当前不可达），请在游戏启动后在 `/xlplugins` 启用开发版（同时确保未启用同名仓库版）并在 `/xllog` 核验加载日志。
  - 已清理根目录 3 个临时分析文件，并确认 `D:\Gongjv\AI\ZC\Slappy\main` 工作树零改动。

## 五、建议实机确认项

1. **开发版加载与 `Aftertouch` 渲染初始化**：在 `/xlplugins` 停用仓库版并启用开发版 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（`0.1.1825.0`），确认 `/xllog` 无报错、共享存档平滑升级至 `Version = 49` 且 `Aftertouch.dll` / `Aftertouch.Render.dll` 正常加载。
2. **RP 道具（`/slappy props`）与双主题**：在雾紫暗色与白桃粉亮色下打开主页「角色 → RP 道具」，测试拿取饮品/倒酒、香烟/打火机自动抽吸、持烟姿势与嘴唇位置滑块、烟雾效果、RP 音效开关（「设置 → 音效」）、3D 拖动手部/手肘及侧边停靠标签（「道具」）。
3. **DPS 手持玩具箱与按摩棒**：从主页「DPS」或完整 DPS 窗口点击「玩具」，测试 6 种玩具双色/长粗/7 种节奏/深度范围/快捷键（按键 24）、「设置 → 玩具」按摩棒行与侧边停靠标签（「玩具」）。
4. **3D 实时手部预览与手肘拖动**：在「设置 → 抓取 → 预览」核对开关与颜色（含右键重置），实机测试抓取/拍打与手势/道具/玩具悬停手部预览和手肘拖动。
5. **手机群像、快捷下拉框与待机表情导出 `.pose`**：打开 `/slappy phone` 分别在双主题下检查单钮镜头切换、「群像」面板筛选与单人手势/表情、手势/表情下拉搜索框；在 `/slappy face` 测试「导出姿势」预览与保存 `.pose`。
6. **遥控玩具微调、同步码确认与既有兼容**：检查 `/slappy remote` 位置/旋转微调延迟保存；验证普通版与 UI 版共享存档互通（含 `AutoPairPref.Uid`）、全部 DPS 退出重置 SimpleHeels 以及既有 Corruption 联动开关不受影响。
