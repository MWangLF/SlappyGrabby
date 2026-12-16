# UI 重做版 0.1.1357 维护与兼容记录

- 日期（UTC+8）：2026-12-16
- 状态：已完成离线回归、卫月开发版热重载实机确认，并发布至 `ui-purple` 分支与滚动 Release。
- 上游 / 普通版同步基线：`39d02ab`（0.1.1297）→ `103b0ac`（0.1.1356）。

## 一、同步的主线 0.1.1356 功能

1. **射精表现与模型升级**：
   - 替换 `source/LeashFiles/m8146b0001_cumshot.mdl`、`skl_m8146b0001_cum.sklb`，新增飞溅模型 `m8146b0001_cumsplat.mdl`。
   - 扩容单 stand-in 节点与骨骼上限（`ShotPerStandIn=128`、`StrandTubes=24`、`CumBones=248`），新增 `CumSplats`（飞溅/平滑切换，同步键 `csp`）与 `PenisDefaults` 8→9 迁移（默认 `CumAmount` 从 1 调整为 2）。
2. **定向射精与射精分组**：
   - 新增 `CumAim.cs`（心形菜单悬停「射精」旁挂定向按钮，支持瞄准地面或皮肤局部坐标，同步键 `cla`）与 `CumGroup.cs`（`/slappy group`、`group clear`，30 米内最多 16 人，同步键 `cg`）。
   - 心形菜单悬停「清理」新增旁挂「全部清理」按钮。
3. **乳交（第六部位）与体验扩展**：
   - 新增 `Tits.cs`、`TitsData.cs`，加入 `DpsTits=5` 部位、独立移动/上下摆动/深度/镜像参数（同步键 `tj`）以及高潮前 1.6s 加速延迟触发。
   - 新增 `HoleFit.cs`（穴自动适配粗细 `HolesFit`）、`ShaftCollide.cs`（保持上游 `CollideBuilt=false` 隐藏状态，不暴露碰撞/弯曲控件）。
   - `DpsSpeed` 上限由 200% 提高至 400%，同步与预设（`DpsPresets`、`GposeProfiles`）同步适配。
   - 开发者工具窗新增复制体偏移/旋转/锁定动画/冻结等调试控件。

## 二、UI 分支自有体验与新增改动

1. **保留原有 UI 特性**：雾紫/白桃粉双主题与圆形扩散换色、猫咪表情动画、按钮固定布局、右键绑定菜单、标题栏双击、侧边标签（`UiSideTabs`）、子窗口开关/停靠动画（`UiWindowMotion` / `UiPanelState`）、以及 `LineUp` 退出自动回收 Heels 偏移。
2. **新增主窗口 ↔ 迷你条内部元素淡入淡出**：
   - 在 `TransitionWindow` 中以主页原排版宽度渲染当前导航栏与标签页内容，通过 `WindowModeTransition.ContentAlpha` 与 `UiWindowMotion.ApplyFadeAndClip` 在缩放/展开过程中对子窗口顶点做统一透明度淡入淡出和边界裁切，并将共享浮层控件绘制在主体之上，消除切换时内部元素突然消失/突然出现的问题。
3. **侧边栏外观升级（柔弧折耳 + 磨砂圆徽章）与细节修复**：
   - 侧边标签改为柔弧折耳与主窗口 `1px` 边框中心线（`±0.5px`）切线无缝衔接，内部加入多层磨砂质感圆形徽章，拖动浮标同步适配全圆角胶囊外观。
   - `UiTheme.DropShadow` 改为 `Pair(...)` 参与主题换色波浪映射，修复双主题切换时圆徽章阴影变深问题。
   - 侧边栏图标改用字形真实可见边界（`FindGlyphNoFallback`）几何居中，修复牵引绳等图标偏左问题；统一选绳与气球窗口左上角和侧边栏图标。

## 三、共享存档、协议与 Corruption Exposure v1 兼容加固

1. **不扩大权限、不破坏冻结契约**：
   - 保持 `Corruption.ApiVersion=2`、`ExposureApiVersion=1` 与 `ReportExposure` 9 字段 JSON 契约不变，不在网络协议中为 Exposure 额外加字段。
   - `CumGroup` 仅影响视觉命中列表，不授予额外触碰或 Exposure 权限；修复主线 `UpdateCumGroup` 误用连接 UID 与角色标识比对的键错配，并补充 16 人上限保护。
   - `CumAim` 仅控制视觉弹道与落点；限定仅在明确授权的真实场景中产生合法外部皮肤接触才上报 `layer`，定向与内射（`inside=1`）互斥，新序列号未携带瞄准时清除旧缓存，切图/登出/停用时通过 `ResetShotSession()` 清理全部临时状态。
   - 乳交（`DpsTits=5`）按外部部位处理：可因真实皮肤接触上报实际命中部位的 `layer`，绝不触发内射（`creampie`）、受孕（`Breed`）或内部滴落（`drip-end`）。
   - `TitsComeLater` 延迟回调捕获发起时的角色、场景、区域、GPose 与复制体快照，场景变化即取消。
   - `ReceiveClimaxSync` 与 `ReceiveDps` 强化非法 `cl` / 角色位校验，并在收包当帧捕获匹配的 DPS 关系快照，防止同帧多包覆盖或绕过校验。

## 四、离线回归验证结果

全部 12 套合成离线测试均在当前工作树通过：

- `WindowMotion`：60 拖动 + 40 弹窗（7120 帧）、957 标题栏场景、侧边标签、开关/停靠动画、新增主页 ↔ 迷你条淡入淡出与裁切隔离、生命周期、128 菜单过渡 + 50 淡出 + 主题换色
- `RoundTrip`：88/88（含普通版 0.1.1356 ↔ UI 0.1.1357 往返、缺失字段与 `PenisDefaults` 迁移）
- `WireExposure`：11 版本、121 有序对、3993 包 + 112 边界用例
- `SkinExposure`：40 项皮肤命中、定向、分组、延迟取消、乳交、积液与清理场景
- `Link`：87 项框架与授权场景
- `ExposureContract`：36/36 + 10 项端到端场景
- `Alignment`、`CarryRotation`、`Bridge`（25 项）、`CorruptionEvents`（13/13）、`SharedConfig`（39/39）、`Startup`（10/10）

> 注：以上为离线合成测试与编译/加载验证，游戏内实际观感、动画手感与多人联机表现需由用户实机确认。
