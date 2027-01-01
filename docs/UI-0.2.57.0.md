# UI 重做版 0.2.57.0 维护记录

- **日期**：2027-01-01
- **分支**：`ui-purple`（版本 `0.2.50.0` → `0.2.57.0`）
- **同步基线**：`main` 分支 `0.2.49.0` → `0.2.56.0`（上游 `b9340100` / `6504e007`）
- **子模块与资源**：`Aftertouch`（`32b12bf`）、`Ape`（`ac84d5a`）、`SlappyEars.dll`、`source/Props/` 及 1,559 项嵌入资源均无变化。

## 一、同步 `0.2.56.0` 新增与更新内容

1. **新增 4 个核心逻辑文件**：
   - `source/HeldAlong.cs`：切换座位或移动时，搭在身上的手部随身体位置平滑跟随。
   - `source/MovedSights.cs`：为离位绘制的角色及大型道具扩展视野球，修复镜头裁切问题。
   - `source/SeatGaze.cs`：落座/躺卧/骑乘时将游戏原生头部与视线起点修正为实际绘制位置。
   - `source/SeatSlide.cs`：切换座位时的平滑缓动过渡。
2. **顶部操作栏拖拽缩放与姿势菜单防越界**：
   - 合并 `source/AroundHud.cs`（保留 `UiTheme.PinToMainViewport()` 与 `NoDocking`）并同步 `source/SeatPoseMenu.cs`、`source/GamePanels.cs`：座位/泳池/骑乘/手铐/篝火顶部操作栏支持拖拽移动、滚轮缩放、右键重置并保存至 `RpGameViews`；`SeatPoseMenu` 改用 `By(...)` + `pivot` 自动避让屏幕边界，沿用 `PluginTip.BeginPopup` 双主题样式。
3. **落座/游泳重绘保持、手肘朝向与持物修复**：
   - 同步 `Game.cs`、`GameHub.cs`、`HandPoser.cs`、`HeldLoop.cs`、`Kiss.cs`（合并 `KissBones` 改动）、`LoungeBodies.cs`、`PhoneHands.cs`、`Plugin.cs`、`PoolSide.cs`、`PosedArm.cs`、`PropBones.cs`、`RideBodies.cs`、`RpCarry.cs`、`RpTold.cs`（合并 `OutOfTheHand` 修复并保留 UTF-8 字节计数）、`SeatBodies.cs`、`SeatEmotes.cs`、`SeatFree.cs`、`SeatMotion.cs`、`Seats.cs`、`SitPose.cs`、`Swimmers.cs`、`Unload.cs`（加入 `seat gazes` 释放）、`WholeBody.cs`。

## 二、移除自建 Corruption 兼容层（回归原版/主分支核心）

由于 Corruption 插件上游（`RaylaPetal/corruption`）已原生适配 Slappy 原版，本次彻底移除 UI 分支此前自建的 Corruption 兼容层，使 `ui-purple` 相对 `main` 仅保留双主题 UI 与普通版共用存档：

1. **删除文件与测试**：
   - 源码：`CorruptionBridge.cs`、`CorruptionEvents.cs`、`CorruptionLink.cs`、`Exposure.cs`、`ExposureSkin.cs`。
   - 文档：`docs/Corruption联动候选.md`。
   - 纯 Corruption 测试套件：`tests/Bridge`、`tests/CorruptionEvents`、`tests/ExposureContract`、`tests/Link`、`tests/SkinExposure`。
2. **还原非 UI 核心文件与清理引用**：
   - 将 16 个非 UI 文件（`Climax.cs`、`CumFlood.cs`、`CumKeep.cs`、`CumStrands.cs`、`Dps.cs`、`DpsSpeed.cs`、`DpsSync.cs`、`DripTest.cs`、`Jiggle.cs`、`ReceiverClimax.cs`、`RemoteStates.cs`、`Services.cs`、`Shots.cs`、`SlapImpacts.cs`、`TimelineSequence.cs`、`Tits.cs`）完全还原为 `main` 实现。
   - 清理 `ClimaxHeart.cs`、`CumAim.cs`、`Sync.cs`、`Settings.cs`、`SharedStartup.cs`、`Plugin.cs`、`Frame.cs`、`Unload.cs` 与 `OptionsPages.cs` 中的全部 Corruption 引用与「Corruption 联动」设置卡片。
   - `SharedConfigStore.cs` 将 `UiFields` 精简为 `["PurpleTheme"]`，并将 4 个退役键移入 `RetiredUiFields`：老用户 `ui-settings.json` 中的旧开关会被安全忽略且永不写回普通版 `GrabbySlappy.json`。

## 三、构建与回归测试验证

- Release 构建：`dotnet build source/GrabbySlappy.csproj -c Release`（0 错误）。
- 保留的 9 套离线回归测试全部通过：`Alignment`、`CarryRotation`、`Counts`、`FilesAhead`、`RoundTrip`（对阵 `main` `0.2.56.0` 及 `--simulate-normal`）、`SharedConfig`（含退役 Corruption 键向后兼容用例）、`Startup`、`WindowMotion`、`WireExposure`（11 版本跨版本线协议互操作）。
- 已部署最新 Release 构建至 `Slappy-UI/devbuild/`（旧版 `0.2.50.0` 已备份）。
