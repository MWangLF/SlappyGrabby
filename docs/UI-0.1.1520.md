# UI 重做版 0.1.1520 同步与维护记录

- 日期：2026-12-19（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1519`（相对 `0.1.1514` 增量同步）

## 一、从 `main` 0.1.1519 同步的新增与改进功能

1. **换装保留精液（`SkinPoints.cs`、`CumKeep.cs`、`Climax.cs`、`CumStrands.cs`）**：
   - `SkinVertex` 新增 `OwnSkin`（按身体/面部皮肤材质判定）与 `Model`（按文件与网格标识区分具体穿着部件）；`SkinCloud` 新增 `Read`（每次重读递增序号）、`Worn`（按 1cm 网格记录未抽稀的衣物覆盖部件）与 `RestGrid`（2.5cm 静止空间索引）。
   - `LoadSkin` 跳过被局部脱衣属性完全隐藏的网格（`mesh.Hidden`），并在建完顶点后生成 `RestGrid` 与 `Worn`。
   - `CumKeep.cs` 新增 `KeptAnchor` 与换装重映射逻辑（`KeptRemapBlob` / `KeptRemapStrand` / `KeptPlace` / `KeptWornOver` / `KeptRemapFrame`）：角色换装重读模型后，依据首次落点时的静止姿态锚点将皮肤或原穿着部件上的精液贴回对应位置；如果原皮肤点被新衣物覆盖则暂隐藏且不占用替身槽位，脱掉衣物后重新恢复显示；更换种族或附近无匹配皮肤时暂隐藏；无独立 EntityId 的摆拍演员/克隆体沿用原点数校验逻辑。
   - `Climax.cs` 与 `CumStrands.cs` 新增 `OnRead` / `OnAnchor` / `CumSticksTo` / `SkinPointStill`，尚未归档到 `CumKeep` 的粘附液滴与拉丝在换装后也会自动尝试重映射到新皮肤读数，且 `SkinAround` 升级为基于 `RestGrid` 的邻域查询。
2. **「我有柱体 / 我有阴部」手动覆盖开关（`Plugin.cs`、`PenisMode.cs`、`HandDps.cs`、`DpsReset.cs`、`OptionsWindow.cs`）**：
   - `Settings` 新增共享字段 `IHavePussy` 与 `IHavePenis`（两项互斥）；在 DPS 设置的「柱体」与「阴部」分区分别提供「我有柱体 / 该演员有柱体」与「我有阴部 / 该演员有阴部」开关及单行/分区重置支持。
   - `PenisModeOf` 优先遵循 `SaysHasPussy` / `SaysHasPenis`（区分本人与 GPose/演员独立设置）；`HandDps.Fingered` 在皮肤读取完成前即可识别 `SaysHasPussy`。
3. **DPS 预设完整保存与还原（`DpsPresets.cs`）**：
   - `DpsPresetFields` 补全全部 DPS 配置项（涵盖音效开关/音量、`ClimaxUi`/心形缩放透明度、液体开关/厚度/瞄准、始终柔软、保持布娃娃、抓胸模式与速度、测试玩具速度与大小；仍排除听距与身体选点）。
   - `DpsPresetLoad` 载入旧预设或缺失/无法解析字段时，通过 `ResetPut(target, SettingsDefaults, name)` 恢复默认值，不再残留当前页面的旧值。
4. **泌乳方向与登出防崩修复（`FluidTest.cs`、`LineUp.cs`、`Plugin.cs`）**：
   - `FluidTest.cs` 计算泌乳发射方向时读取胸骨 `j_sebo_c` 当前相对静止姿态的朝向（`chestModel`），修正身体旋转/前倾/扭身时乳汁朝向偏离胸部朝向的问题。
   - `LineUp.cs` 新增 `ClearDpsWatch()` 并在 `Plugin.OnLogout` 中调用；`WatchDpsStarts()` 开头增加 `WorldSteady()` 检查，并改为遍历当前 `Objects` 对象表且每个角色仅检查一次，避免跨区或登出瞬间访问过期对象指针。

## 二、UI 分支专属适配与既有能力保留

- **UI 风格适配**：
  - `OptionsWindow.cs`：新增的「我有柱体 / 我有阴部」开关采用 `UiTheme.SwitchRow(..., reset: ...)` 与 `UiTheme.Hint` / `Tip`，完整融入雾紫/白桃粉双主题与单行重置交互。
  - 完整保留 `0.1.1515` 的全部 UI 定制：双主题换色波纹、迷你条淡入淡出、侧边停靠标签、心形面板防裁切与药丸标签避让、DPS 二级菜单防空白、6 部位点击停止/切换统一、`DpsAutoOpen`（含抓胸联动）、全页面垂直居中排版、卫月毛玻璃禁用与副屏样式隔离、国服演员识别修复。
- **既有兼容与 Corruption Exposure v1 冻结契约保留**：
  - 选择性合入 `CumKeep.cs`、`CumStrands.cs`、`Climax.cs` 时，完整保留全部 Corruption Exposure v1 钩子与边界：
    - `CleanUpCum()` / `CleanSelfCum()` 的 `ObserveExposureState(LinkKind.Clean)`、`CumJustHidden()` 视觉隐藏隔离（关闭「显示精液」不误报 `clean`）；
    - `StrandPoint.TouchedFloor`、`CumStrand.Exposure`、`ShotPiece.Exposure`、`NoteSkinContact`、`TakeExposureStart`、`ObserveRemoteClimax`、`NoteActionOrigins`、`LiveSlapOrigin`、`FreeShotPieceIndex` 等全部既有防重放与真实命中逻辑；
    - 换装重映射（`KeptRemap*` / `SkinPointStill`）仅更新本地视觉落点，不重复触发 `NoteSkinContact`（`layer`），衣物遮挡隐藏也不触发 `clean`。
  - 共享存档：`IHavePussy` 与 `IHavePenis` 随普通版公共配置往返，主题与 4 项 Corruption 开关继续独立保存在 `GrabbySlappyUI/ui-settings.json`。
  - 测试桩适配：`tests/SkinExposure/Fixture.cs` 补齐 `SkinCloud.Read/RestGrid`、`KeptAnchor`、`RestNear`、`SkinAnchorOf`、`SkinPointStill`；`tests/RoundTrip/run.py` 提取 `DpsReset.cs` 的 `ResetPut` / `SettingsDefaults` 辅助方法；`tests/RoundTrip/Program.cs` 更新缺失预设字段回退默认值的断言并新增 `IHavePussy`/`IHavePenis` 往返与缺失字段用例。

## 三、Corruption 联动候选排查

> 已追加归档至 [Corruption联动候选.md](Corruption联动候选.md) 第四节（本次未实现任何新联动）：
> - 本次 `0.1.1519` 新增的换装保留精液/衣物遮挡（`KeptWornOver`）、柱体/阴部覆盖开关、完整 DPS 预设、胸骨泌乳方向与登出防崩修复均属于本地渲染、模型检测覆盖或稳定性改进，不改动既有 Exposure v1 契约与授权门槛。

## 四、验证结果

- **Release 构建与卫月热重载**：
  - `GrabbySlappy.csproj` 构建通过（0 错误、21 既有警告），已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`。
  - 卫月开发版已自动热重载并就绪（`state: Loaded`、`buildMatches: true`、`buildVerified: true`、MVID `5ea0f6f1-6edc-484b-8b06-6610b1a39255`），日志无警告/报错。
- **全量 12 套离线回归测试全部通过**：
  - `Alignment`：PASS
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（87/87）
  - `RoundTrip`：PASS（90/90 对照 `main/source 0.1.1519`，且 `--simulate-normal` 90/90 通过）
  - `SharedConfig`：PASS（39/39）
  - `SkinExposure`：PASS（40/40）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 112 边界用例）

## 五、建议实机确认项

1. **换装保留精液**：在身上有保留精液（液滴/拉丝）时换装（穿脱上衣或局部脱衣），确认未被遮挡部位保持贴合、被新衣物盖住的部位自动隐藏且脱回后重新显现，且开启 Corruption 联动时不会因此重复加层或误触发清理。
2. **「我有柱体 / 我有阴部」开关**：在 DPS 设置的「柱体」与「阴部」分组切换开关，确认两项互斥、单行重置与分区重置正常，以及在 GPose / 演员编辑模式下显示「该演员有柱体 / 该演员有阴部」。
3. **DPS 预设还原**：保存一套包含音效/液体/抓胸设置的 DPS 预设，修改多项设置后载入旧预设与新预设，确认缺失字段恢复默认值、已保存项完整还原。
4. **弯腰/转身泌乳方向**：在俯身或上身旋转姿势下触发泌乳/挤奶，确认喷出方向与胸部朝向一致。
