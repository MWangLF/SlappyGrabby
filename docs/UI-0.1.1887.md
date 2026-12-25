# UI 重做版 0.1.1887 代码审查修复与维护记录

- 日期（UTC+8）：2026-12-26
- 分支：`ui-purple`
- 上游基线：`0.1.1885`（基于 UI 版 `0.1.1886` `fc15feb` 全面代码审查后增量修复）
- UI 版本号：`0.1.1887`

## 一、高危问题修复（6 项）

1. **卸载 / 热重载期间统计计数丢盘**（`source/Interaction.cs`、`source/Plugin.cs`）：
   - `SaveStats(bool now = false, bool unloading = false)` 放宽卸载期守卫，并在 `StopRuntime()` 显式以 `unloading: true` 刷盘，避免因提前置空 `runtimeStarted` 跳过统计持久化。
2. **APE 落点 Corruption Exposure v1 部位与法线精度**（`source/ExposureSkin.cs`、`source/Climax.cs`、`source/CumStrands.cs`）：
   - 当 `cloud.Patches` 无法定位骨骼时按权重回退取主骨骼名，并从 `Climax.cs` / `CumStrands.cs` 传入 `hit.Own?.RestNormal` 判定朝向；未改变 `SkinPoints.cs` `PartBone` 语义，严格保持 Exposure v1 冻结契约。
3. **主窗 / 迷你条过渡动画 `Activity.End` 判空**（`source/MainPanel.cs`）：
   - `ComputeMainSharedLayout` 与 `DrawTransitionBody` 仅在 `End != null && Release != null` 时布局和绘制结束按钮，消除无结束动作条目在过渡期触发空引用的风险。
4. **旧 UI 共享存档迁移、`known_codes.json` 与孤立侧车文件防护**（`source/SharedConfigStore.cs`、`source/Plugin.cs`）：
   - 新增只读 `ReadKnownCodesSnapshot()`、`MergedCodePins()` 与迁移成功后的 `RetireKnownCodes()`（保留 `.pre-migration-<guid>.bak` 备份），且不将 `known_codes.json` 纳入 `observed` 避免异步写回误报。
   - `Migrate()` 将 `orphanLegacy`（旧主配置已删但 `GrabbySlappyUI/sync/*.json` 仍存在）并入冲突判定，防止静默导入残留角色文件；`InitializeRuntime()` 在旧配置迁移后补齐 `GiveAutoPrefsCodes()` 再加载已知码。
5. **`AnimSync` 换码权限隔离**（`source/CodeTrust.cs`）：
   - `OnlyRefusals` 同步收窄 `AnimSync == Allow` 为 `null`，`AutoPrefAs` 补全 `AnimSync` 字段映射，确保配对换码后不再遗留旧的动画同步放行状态。
6. **GPose 内高潮防线上计数广播**（`source/Climax.cs`、`source/ClimaxHeart.cs`、`source/ReceiverClimax.cs`、`source/CumAim.cs`）：
   - 线上同步计数器与 `climaxAim*` 广播字段统一加 `if(!Client.IsGPosing)` 守卫，保留 GPose 本地高潮/射精/定向表现的同时避免污染线上同步状态。

## 二、中 / 低危 UI 交互与协议边界修复

7. **停靠侧栏显式唤醒与状态语义拆分**（`source/PanelWindow.cs`、`source/QuickBar.cs`、`source/QuickBarWindow.cs`、`source/RpWindow.cs`、`source/SignEdit.cs`、`source/ToyBox.cs`、`source/HandDemo.cs`、`source/RemoteToy.cs`、`source/Expressions.cs`、`source/FluidTest.cs`、`source/SettingsWindow.cs`、`source/MainPanel.cs`、`source/Plugin.cs`）：
   - 新增 `PanelActive => IsOpen && !Panel.Docked`，与 `PanelVisible` 分工明确；显式打开窗口统一改用 `ShowPanel()`，句柄、预览、草稿和高亮统一改判 `PanelActive`。
8. **`IconText` 缩放与 `SharpFonts` 光学居中**（`source/UiControls.cs`、`source/SettingsWindow.cs`）：
   - `DrawBalloonIcon` / `DrawIcon` 支持可选 `scale` 参数；在 `SettingsWindow.IconText` 恢复 `SharpFonts` 图标字形光学居中绘制，同时保持 `UiControls.cs` 与 `tests/WindowMotion` 零耦合。
9. **右键绑定菜单拦截层、同帧 `Esc` 与按键录制清理**（`source/MainPanel.cs`、`source/SettingsWindow.cs`、`source/SettingsKeys.cs`、`source/Phone.cs`）：
   - 右键绑定弹窗增加透明全屏 `##slappy_bind_menu_backdrop` 与 `captureCancelledFrame` 同帧防误关；所有录制退出路径统一调用 `CancelCapture()` 清零 `capturingSoFar`；`PutPhoneAway` 改判 `!settingsWindow.CaptureVisible`。
10. **「选动作」重算截断与「关联插件」提示样式**（`source/QuickBarWindow.cs`、`source/PluginLinks.cs`）：
    - `QuickPickWindow` 在窗口宽度变化时重算截断与标签；`PluginLinks` 版本提示统一改用 `UiTheme.CursorHint`。
11. **线协议 UTF-8 精确字节计数**（`source/RemoteHands.cs`、`source/CumKeepSync.cs`、`source/RpTold.cs`、`source/AnimSync.cs`）：
    - 发送端 8 KB 预算校验改为精确 UTF-8 字节计数，避免中文内容超限截断异常。
12. **`LineUp` / `IpcLive` / `CountsFile` / `KnownCodes` 边界加固**（`source/LineUp.cs`、`source/IpcLive.cs`、`source/CountsFile.cs`、`source/KnownCodes.cs`）：
    - `AlignInDps` 宽限改为 `DpsGraceSeconds`，进 GPose / `NoFollowHere` 立即取消对齐且禁止启动大世界 `myDps`；`IpcLive` 拒绝写入 20 秒冷却；`CountsFile` 与 `KnownCodes` 落盘前与磁盘有效文件合并并采用 GUID 唯一临时文件，防止多写者回退或临时文件碰撞。
13. **细节修正**（`source/OptionsWindow.cs`、`source/SettingsWindow.cs`、`source/GPose.cs`、`source/Dps.cs`、`source/GposeScene.cs`）：
    - GPose「自动对齐」切换立即持久化；`NowRow` 左列按文本动态留宽；退出 GPose 不再误关用户手动打开的 `dpsWindow`；`DpsPoseAdd` 与 `GposeSceneLeave` 保持 `dpsPoseKinds` 一致。

## 三、兼容核对与验证结果

- **兼容性边界**：未修改 `main` 分支与上游 `0.1.1885` 共享配置结构、线协议字段名、IPC 签名与 Corruption Exposure v1 冻结契约，完整保留双主题与既有 UI 样式。
- **新增离线回归用例**：
  - `tests/SkinExposure`：新增 APE 无 Patch 顶点部位回退与法线覆盖测试（42/42）。
  - `tests/SharedConfig`：新增旧 `known_codes.json` 迁移与孤立旧侧车冲突拦截测试（57/57）。
  - `tests/Counts`：新增旧写入方不回退更高磁盘计数与无残留 `.tmp` 校验。
- **全量回归与构建**：
  - `GrabbySlappy.csproj`（`0.1.1887`）Release 构建通过（0 错误）。
  - 全部 14 套离线回归测试与 `RoundTrip --simulate-normal`（194/194）全数通过。
