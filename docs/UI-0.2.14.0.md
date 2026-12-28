# UI 重做版 0.2.14.0 同步与维护记录

- 日期（UTC+8）：2026-12-29
- 分支：`ui-purple`
- 上游基线：`0.2.13.0`（基于 `main` `9450e5f`，从 `0.1.1933` 增量同步至 UI 版 `0.1.1934` `d7cf71c`）
- UI 版本号：`0.2.14.0`（规范为四段版本号，与上游及主分支格式保持一致）

## 一、同步上游 `0.2.13.0` 内容

1. **子模块与资源同步**：
   - `Aftertouch` 子模块升级至 `602639a3cc0ad5f41931c1cd561a9191c7b9a8ff`，`Ape` 子模块升级至 `4653b42cc428eb03266942c23ae109c5d3fce257`。
   - 同步 `source/RpProps/RpProps.pack`（替代旧 `.zip`，以 `GrabbySlappy.RpProps.pack` 随包分发）、`source/Ears/SlappyEars.dll`、`source/Sounds/*` 与 `source/PropUi/*` 资源。
2. **源码模块化重构与新功能合入**：
   - 完整同步上游 `0.2.13.0` 的模块化拆分底座（`SyncToolbar`/`PairListView`/`PairSettingsMenu`/`PairAudioUi`/`PairContextMenu`、`Frames`/`Frame`/`Unload`、`GamesWindow`/`GameMenus` 等）。
   - 新增小游戏中心（`/slappy games`：卡丁车赛车、8 球台球、德州扑克、21 点、轮盘、国际象棋、跳棋、球类/飞镖与打斗）、烟花道具（仙女棒/冲天炮/礼花筒）、演员预设（Penumbra/Glamourer/Customize+）、18+ 选项全局显隐开关（`ShowNsfwOptions`）、投掷物与 18+ 液体独立权限、DPS 空闲手自动搭放，以及诊断信息与支持日志（`/slappy mark`）。

## 二、UI 双主题风格保持、回归修复与兼容性保障

1. **动态小猫与圆形扩散换色动画恢复**：
   - 恢复 `source/HeartUi/mascots.png` 与 `source/HeartUi/peach_violet.png` 嵌入资源；在 `Frames.cs` 恢复成对的 `UiTheme.BeginThemeFrame(config.PurpleTheme)` / `UiTheme.EndThemeFrame()`，并在 `Unload.cs` 补回 `UiTheme.CancelAllOverlays(clear: true)`。
2. **同步页全面还原 `ui-purple` 风格并修复权限弹窗挤压**：
   - 重构 `SyncToolbar.cs`、`PairListView.cs` 与 `MainPanel.cs` 底部栏，恢复顶部状态卡片、5 秒重连冷却、底部栏自动配对开关、带图标搜索栏与折叠添加配对卡片、分组与配对卡片及行内展开授权面板（含 `0.2.13.0` 全部新增权限项与发声指示器）。
   - 为 `##syncPermissions` 弹窗改为 `UiTheme.BeginPopup` 并设置宽敞宽度与自适应滚动，在 `OptionsPages.cs` 中将授权行改为自适应 `ConsentSegmentRow`，彻底解决按钮挤压问题。
3. **小游戏中心与全窗口亮色主题可读性排查修复**：
   - 修复 `GamesWindow.cs`、`GameMenus.cs`、`DpsPanel.cs`、`DpsWindows.cs`、`StatsWindow.cs`、`QuickBarWindow.cs`、`QuickBar.cs`、`HonorificPage.cs`、`PluginLinks.cs`、`KeyConditions.cs`、`SettingsKeys.cs`、`CharacterStatus.cs`、`PairContextMenu.cs`、`PairSettingsMenu.cs`、`PairAudioUi.cs`、`LeashWindow.cs`、`HoldHandsWindow.cs`、`RemoteToyWindow.cs`、`IdleFace.cs`、`RpWindow.cs`、`ToyWindow.cs`、`OptionsWindow.cs`、`ActorsPanel.cs`、`ActorPresetsWindow.cs` 在白桃粉亮色主题下的字体/边框/底色对比度，保持全站统一 `ui-purple` 卡片风格。
4. **共享存档与 Corruption 联动兼容**：
   - 接入 `SharedConfigStore`/`SharedStartup`/`SettingsStore`（完整兼容 `bool?` 权限字段 `ThrowOk`/`FluidsOk`），严格守护 Corruption Exposure v1 冻结契约，外射曝光守卫适配 `PairFluidsAllowed` 独立液体权限；更新 `docs/Corruption联动候选.md` 与 `README.md`。
5. **版本号四段规范化**：
   - 统一 `version.txt`、`source/GrabbySlappy.csproj`、包内 `GrabbySlappyUI.json`、`repo.json` 及 `.github/publish-ui.py` 为四段版本号 `0.2.14.0`，与上游及主分支格式保持一致。

## 三、验证结果

- **构建与打包**：
  - `GrabbySlappy.csproj`（`0.2.14.0`）Release 构建 0 错误通过；`GrabbySlappyUI.dll` 已确认内嵌 `GrabbySlappy.Ui.mascots.png` 与 `GrabbySlappy.Ui.peach_violet.png`。
  - `latest.zip` 包含全部 16 个平铺运行文件，包内 `GrabbySlappyUI.json` 的 `AssemblyVersion` 为四段 `0.2.14.0`，通过 `.github/publish-ui.py` 本地预检。
- **离线回归测试与卫月核验**：
  - `WindowMotion`、`SharedConfig`（60/60）、`Startup`（10/10）、`Counts`、`CorruptionEvents`（13/13）、`Bridge`（25/25）、`Link`（93/93）、`RoundTrip --simulate-normal`、`ExposureContract`、`WireExposure`（11 版本 / 121 组 / 3993 包 + 115 边界用例）、`SkinExposure`（42/42）全数通过。
  - 卫月开发版热重载核验 `buildVerified: true`、`state: Loaded`，错误级日志 0 条。
