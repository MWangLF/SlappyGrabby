**UI 重做版 0.1.1934** 同步主线 `0.1.1933`（跨上游 `0.1.1885 → 0.1.1933`），保留雾紫/白桃粉双主题、B 布局主窗、C 迷你条、侧边停靠标签与顶部图标分组设置，以及共享存档和 Corruption Exposure v1 冻结契约，仅限 18 岁及以上用户。

- **同步上游 `0.1.1933` 核心新功能**：
  - **RP 道具大幅扩充**：新增零食标签（餐食/甜点/分享零食）、清酒、可燃尽烟具与弹丢、运动与游戏（篮球/篮筐/排球/飞镖/飞镖靶）、健身道具、折扇/肥皂泡泡/手枪及 4 区自定义染色；支持左/右/嘴/穿戴 4 槽位管理与道具计数。
  - **道具投掷、打碎与递交喂食**：新增 `/slappy throw`、`/slappy drop`、玻璃可打碎开关，以及递交道具、帮点烟、帮倒酒、亲手喂酒与喂烟互动。
  - **咖啡因、听觉滤镜与过量晕倒**：新增咖啡因系统（`/slappy caffeine`、调制饮品咖啡因、Aftertouch 视觉与症状提示）、原生醉酒/抽嗨听觉滤镜（新增旁路依赖 `SlappyEars.dll`），以及过量醉酒自动晕倒与起身气泡。
  - **角色名牌状态与 Honorific 联动**：新增 `/slappy status`（角色状态编辑浮窗与主界面快捷入口）以及「设置 → 统计」中的 Honorific 统计称号联动配置与实时预览。
  - **授权规则与交互重构**：同步 `AutoPairPref.Own` 独立覆写位掩码、`LewdOk` 权限细分、授权队列与拒绝收敛，改进 `ElbowHandle` 拖拽及 `UiTidy` 防绘制中断。
- **UI 重做版适配与兼容性保障**：
  - 全部新增面板与控件（`HonorificTitle`、`StatusWindow`、`RpWindow` 4 槽位/零食/运动/染色/症状、气泡/递交/计数浮窗等）均已按 `UiTheme` 双主题重构，并补齐 `UiTheme.PinToMainViewport()` 与 `NoDocking` 隔离。
  - `SharedConfigStore` 校验补齐 `Own`/`LewdOk` 字段类型约束；严格维持普通版共享存档往返、线协议与 Corruption Exposure v1 冻结契约（新功能联动候选已记录于 `docs/Corruption联动候选.md`，暂未启用新联动）。
  - 全部 14 套离线回归测试与 `RoundTrip --simulate-normal`（231/231）全数通过。

在卫月刷新仓库，更新 **Slappy & Grabby（中文版 · UI重做版）**。普通版与 UI 版共用存档，请只启用其中一版。Corruption 联动默认关闭。

此发布页仅保留当前 UI 版的 `latest.zip`。旧版安装包可从 [UI 分支文件历史](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple/latest.zip) 获取。
