**UI 重做版 0.1.1466** 基于上游 0.1.1464，仅限 18 岁及以上用户。

- **修复子窗口展开/收回毛玻璃模糊残影**：在 `PanelWindow` 基类统一关闭 `AllowBackgroundBlur`（同时关闭 `AllowPinning` / `AllowClickthrough`），解决卫月开启「窗口背景模糊」时子页面（如 DPS、部位设置、统计、集体动作等）在缩放动画期间原地残留原尺寸毛玻璃块的问题，并恢复这些子窗口点击小猫切主题时的圆形扩散换色波纹动画。
- **全面隔离卫月全局外观与窗口设置影响**：
  - **多视口与副屏坐标防护**：主窗、迷你条、过渡窗、全部 `PanelWindow` 子窗以及侧边标签、演员抽屉、自定义下拉/弹窗、亲吻窗、居中授权弹窗与浮条统一锁定在主视口，所有悬浮提示/菜单/变形限位均改按主视口起点与尺寸计算，避免开启卫月多视口或在窗口模式/副屏下出现错位或断连。
  - **防止意外停靠**：所有插件窗口统一加上 `ImGuiWindowFlags.NoDocking`，防止误停靠破坏无标题栏头、耳翼与抽屉动效。
  - **样式隔离加固**：补全 `UiTheme.PushWindow` 遗漏的 `ImGuiStyleVar`（`Alpha`、`DisabledAlpha`、`WindowMinSize`、`CellPadding`、`IndentSpacing`、`GrabMinSize`、`ButtonTextAlign`、`SelectableTextAlign`、`WindowTitleAlign`）与 `ImGuiCol`（`NavHighlight`、`ModalWindowDimBg`、`Plot*` 等），并为独立前景叠加层 `EndFrameOverlays` 隔离 `Alpha` 与 `ItemSpacing`，防止卫月样式编辑器或第三方主题污染界面间距、透明度和无缝耳翼贴边。
- **兼容与既有功能**：完整保留 0.1.1465 全部功能（液体系统、通用授权提示、`/sweep` 打扫、多悬浮窗排队过渡动画、国服演员识别修复、共享存档与 Corruption Exposure v1 冻结契约）。

在卫月刷新仓库，更新 **Slappy & Grabby（中文版 · UI重做版）**。普通版与 UI 版共用存档，请只启用其中一版。Corruption 联动默认关闭。

此发布页仅保留当前 UI 版的 `latest.zip`。旧版安装包可从 [UI 分支文件历史](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple/latest.zip) 获取。
