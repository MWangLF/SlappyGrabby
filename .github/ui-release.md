**UI 重做版 0.1.1887** 基于 `0.1.1886`（上游基线 `0.1.1885`），为全面代码审查后的稳定性与兼容修复版，仅限 18 岁及以上用户。

- **核心与兼容性修复**：
  - **卸载 / 热重载统计刷盘**：修复 `StopRuntime()` 先清运行态导致 `SaveStats` 跳过落盘的问题，确保卸载和热重载时统计计数完整保存。
  - **APE 落点 Corruption Exposure v1 部位与法线**：修复无 Patch 顶点的主骨骼回退，并透传实际命中点法线，保证 APE 表面命中部位判定准确且严格遵守 Exposure v1 冻结契约。
  - **旧 UI 共享存档迁移加固**：补全旧 `sync/known_codes.json` 迁移与 `AutoPrefsHaveCodes` 补齐，并在 `GrabbySlappyUI.json` 已删除但旧 `GrabbySlappyUI/sync/*.json` 残留时触发冲突确认而非静默导入。
  - **动画同步权限换码隔离与 GPose 隔离**：配对换码收窄拒绝项时不再保留 `AnimSync = Allow`；GPose 内的本地高潮、射精与定向瞄准不再累加或广播线上同步计数。
  - **线协议 UTF-8 预算与文件落盘安全**：联机包大小裁剪改为精确 UTF-8 字节计数；`stats.json` 与 `known_codes.json` 写入前与磁盘合并并使用唯一临时文件，防止多写者并发覆盖或回退计数；修复 `LineUp` 宽限、GPose 回退、`IpcLive` 拒绝冷却与 `dpsPoseKinds` 重映射。
- **UI 交互与细节修复（保持双主题与既有样式）**：
  - 修复主窗与迷你条过渡动画期间无结束动作时潜在空引用；区分窗口活跃态 `PanelActive` 与可见态 `PanelVisible`，修复停靠侧栏后打开「快捷栏」「选动作」「RP 道具」「手势」「表情」等子窗不自动弹出的问题。
  - 恢复主界面 `IconText` 结合 `SharpFonts` 的光学居中与缩放支持；为右键绑定菜单增加透明全屏拦截层与同帧 `Esc` 防误关，统一按键录制取消清理并避免手机拍照与录制冲突。
  - 修复「选动作」窗口缩放后文本截断不重算、主界面状态行左列窄宽挤压、「关联插件」版本提示样式，以及 GPose「自动对齐」未保存与退出 GPose 误关 DPS 窗口的问题。
- **回归验证**：全部 14 套离线回归测试与 `RoundTrip --simulate-normal` 全数通过（含新增 APE 落点、旧版 `known_codes` / 孤立侧车迁移与统计防回退用例）。

在卫月刷新仓库，更新 **Slappy & Grabby（中文版 · UI重做版）**。普通版与 UI 版共用存档，请只启用其中一版。Corruption 联动默认关闭。

此发布页仅保留当前 UI 版的 `latest.zip`。旧版安装包可从 [UI 分支文件历史](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple/latest.zip) 获取。
