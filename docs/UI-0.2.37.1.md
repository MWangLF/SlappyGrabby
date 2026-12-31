# UI 重做版 0.2.37.1 维护记录

- 日期（UTC+8）：2026-12-31
- 分支：`ui-purple`
- 上游 / 主分支基线：`0.2.36.0`（`0061a6d8`）
- UI 版本号：`0.2.37.1`

## 修复内容

1. **恢复演员面板（`ActorsPanel.cs`）与美化演员预设（`ActorPresetsWindow.cs`）**：
   - 修复自 `0.2.13.0` 拆分 `ActorsPanel.cs` 后丢失的 `ui-purple` 定制样式：恢复无缝凹肩贝塞尔外壳（`DrawDrawerShell`）、柔和外阴影、磨砂侧耳按钮（悬停升温、数量角标、`控制中` 红色指示点）、标题胶囊徽章、自定义滚动区域、立体卡片与选中竖条、自定义折叠头（`演员偏移` 与 `DPS 场景`）及自定义下拉框。
   - 完整保留并美化新增的演员预设功能：「生成演员」弹出菜单中展示本地预设、Plappy / Instant Edit 外部预设与「编辑预设…」入口，「演员预设」编辑窗口同步采用 `UiTheme.Card` / `SoftButton` / `ToolButton` 双主题布局。
2. **统一对齐微调（`DpsWindows.cs`）与集体动作抽屉（`GPose.cs`）**：
   - 将 `DpsWindow.DrawAlignDrawer` 与 `GposeWindow.DrawGposeDrawer` 统一改造为共用 `ActorsPanel.DrawDrawerShell` 与 `UiSideTabs` 磨砂侧耳的无缝滑出抽屉，与演员面板共享侧边方向、垂直防重叠排布、点击置顶 DPS 窗口以及 `Frame.cs` 中 `dps drawers` 的平滑淡入/拖拽联动（`ManageFrontOrder = true` + `ApplyMotionToAttached`）。
3. **修复 `FetchMarks.cs` 亮色遮罩属性**：
   - 修正 `FetchMarks.Mark` 亮色主题遮罩为 `UiTheme.WindowBg`，使白桃粉亮色主题下未下载道具标记生效。

## 验证结果

- `GrabbySlappy.csproj`（`0.2.37.1`）Release 构建 0 错误；`GrabbySlappyUI.json` 的 `AssemblyVersion` 为 `0.2.37.1`。
- 离线回归测试 `Alignment`、`WindowMotion`、`ExposureContract`（36/36 + 10 组引擎场景）、`RoundTrip --simulate-normal`（263/263）全部通过。
- `latest.zip`（18 项，含 `Props/catalog.json`、`Props/props.list`、`Props/smoke.r8`）通过 `.github/publish-ui.py` 本地预检，并同步更新本地 `devbuild`。
