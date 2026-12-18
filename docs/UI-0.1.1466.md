# UI 重做版 0.1.1466 维护与兼容记录

- 日期（UTC+8）：2026-12-18
- 状态：已完成卫月（Dalamud）背景模糊残影修复与全套卫月全局外观/窗口设置隔离加固、回归测试、Release 构建、开发版部署，准备发布到 `ui-purple` 分支并同步更新卫月 `repo.json`。
- 上游基线：`0.1.1464`（基于 UI 版 `0.1.1465` 增量修复）。
- UI 版本号：`0.1.1466`。

## 一、问题根因与修复

1. **子窗口展开/收回时出现错位毛玻璃模糊块（并导致切主题波纹动画失效）**：
   - **成因**：Dalamud 的 `Window` 基类默认 `AllowBackgroundBlur = true`。当用户开启卫月「窗口背景模糊」时，卫月会在每个允许模糊的窗口 `DrawList` 头部插入一条 `UserCallback`（`BlurCallbackData`，`ElemCount == 0`），按未缩放前的原始窗口位置与尺寸执行毛玻璃着色器。此前仅主页、迷你条、过渡窗（`MainPanel.cs`）与设置窗（`OptionsPages.cs`）显式设置了 `AllowBackgroundBlur = false`，基类 `PanelWindow` 遗漏了该设置，导致 `DpsWindow`、`DpsConfigWindow`、`StatsWindow`、`GposeWindow` 等 15 个子窗口均携带背景模糊回调。
   - **表现**：窗口静止时被近乎不透明的主题底色（Alpha `252/255`）遮盖；在 `UiWindowMotion` 缩放/淡出动画期间，顶点与普通裁剪区已缩放淡出，但 `UserCallback` 不受顶点变换与透明度控制，原地残留原尺寸毛玻璃块并覆盖下层窗口；同时 `UiRevealMesh.Apply` 检测到 `cmd.UserCallback != null` 触发 `overflow = true`，导致这些子窗口点击小猫切换主题时失去圆形扩散换色波纹。
   - **修复**：在 `source/PanelWindow.cs` 构造函数统一设置 `AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;`。

## 二、全面排查并防护的其他卫月（Dalamud）设置

1. **多视口（Multi-Viewport）与窗口模式/副屏非零主视口坐标**：
   - `source/PanelWindow.cs` 与 `source/MainPanel.cs`（`SettingsWindow`、`MiniWindow`、`TransitionWindow`）统一设置 `ForceMainWindow = true;`。
   - `source/UiTheme.cs` 新增 `MainViewportRect()` 与 `PinToMainViewport()`（仅当 `ImGuiConfigFlags.ViewportsEnable` 开启时调用 `ImGui.SetNextWindowViewport(ImGui.GetMainViewport().ID)`，保持无头测试 `tests/WindowMotion` 零外部依赖）。
   - 所有依赖 `ImGui.Begin(...)` 的独立 UI 窗口与浮条（`UiSideTabs.cs`、`Actors.cs`、`UiControls.cs`、`MainPanel.cs` 右键命中层、`Kiss.cs`、`ConsentPrompt.cs`、`Phone.cs`、`PhoneLight.cs`、`Expressions.cs`、`HandSigns.cs`、`FightDraw.cs`、`ClimaxHeart.cs`）在 `ImGui.Begin` 前统一调用 `UiTheme.PinToMainViewport()`。
   - `source/UiAnimations.cs` 为 `ComboPopupAnimation.Open/CurrentPopupRect`、`WindowModeTransition.DefaultMiniRect/DefaultMainRect`、`SecondaryOverlayAnimation.PositionNearCursor`、`PopupWindowAnimation`（`AnimatedPopupAnimation.UpdateMeasuredSize`）增加默认值为 `0`/`default` 的 `displayMin` 可选参数；`UiControls.cs` 与 `MainPanel.cs` 统一传入 `MainViewportRect()` 的起点与尺寸（含 `##apop_backdrop` 起点由 `Vector2.Zero` 改为 `vp.Min`）。
2. **窗口停靠（ImGui Docking）**：
   - `source/PanelWindow.cs`（向基类追加 `ImGuiWindowFlags.NoDocking`）、`source/MainPanel.cs`（主窗与迷你条）以及上述所有独立浮窗补齐 `ImGuiWindowFlags.NoDocking`，避免意外停靠破坏自定义无标题栏头、耳翼与抽屉动效。
3. **卫月样式编辑器 / 第三方卫月主题属性泄露**：
   - `source/UiTheme.cs` 在 `PushWindow` 补全原本遗漏的 9 个 `ImGuiStyleVar`：`Alpha` (`1f`)、`DisabledAlpha` (`0.60f`)、`WindowMinSize` (`16*s`)、`WindowTitleAlign` (`(0, 0.5)`)、`CellPadding` (`(4, 2)*s`)、`IndentSpacing` (`18*s`)、`GrabMinSize` (`12*s`)、`ButtonTextAlign` (`(0.5, 0.5)`)、`SelectableTextAlign` (`(0, 0)`)，防止全局低透明度造成耳翼/抽屉 1.5px 无缝覆盖区叠加暗缝，以及极端内边距/对齐/最小尺寸破坏控件与动画。
   - `source/UiTheme.cs` 在 `PushColors` 补全 `PlotLines`、`PlotLinesHovered`、`PlotHistogram`、`PlotHistogramHovered`、`DragDropTarget`、`NavHighlight`、`NavWindowingHighlight`、`NavWindowingDimBg`、`ModalWindowDimBg`。
   - `source/UiControls.cs` 与 `source/MainPanel.cs` 为动画下拉/弹窗/右键命中层（`##acombo_`、`##acust_`、`##apopw_`、`##slappy_bind_menu_hit`）压入 `ImGuiStyleVar.WindowMinSize = Vector2.One`；在 `EndFrameOverlays` 外层以 `try/finally` 隔离 `Alpha = 1f` 与主题 `ItemSpacing`，防止独立前景悬浮提示与右键菜单吃入卫月全局透明度或行距。
4. **保持尊重卫月的设置边界**：
   - 全局 UI 缩放（`GlobalScale`）、字体与字号、锁定窗口位置/大小、Esc 关闭窗口、界面隐藏（ScrollLock）仍遵循用户卫月全局习惯。
   - 既有 `DisableFadeInFadeOut = true` 与自定义 `UiTheme.DragHandle`（`StartMouseMovingWindow`，不受「仅允许从标题栏拖动」影响）保持不变。

## 三、验证与构建记录

1. **回归测试**：
   - 在 `tests/WindowMotion/Program.cs` 新增 `TestDalamudStyleIsolation()`，覆盖极端自定义 `ImGuiStyle`（低 `Alpha`、极小 `DisabledAlpha`、大 `WindowMinSize`、大 `CellPadding`、大 `ItemSpacing`、左对齐 `ButtonTextAlign`）在 `UiTheme.PushWindow` 与 `EndFrameOverlays` 中的隔离与栈平衡验证，以及副屏偏移视口 `(1920, 120) + (1280, 720)` 下的弹窗/下拉/提示/迷你条限位断言。
   - `dotnet run --project tests/WindowMotion/WindowMotion.csproj` 全套通过（含 `PASS Dalamud style isolation and offset-viewport bounds`）。
2. **Release 构建与打包**：
   - `dotnet build source/GrabbySlappy.csproj --no-restore -c Release -o artifacts/build-0.1.1466`：`0 个错误，21 个警告`（零新增警告）。
   - `latest.zip` 内含 3 段版本号 `AssemblyVersion: "0.1.1466"`，无 `GrabbySlappy.dll`，通过 `.github/publish-ui.py` `prepare()` 校验。
   - 未改动共享存档结构与 Corruption Exposure v1 契约。
