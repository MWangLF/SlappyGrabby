# Corruption 联动候选汇总（持续维护）

本文件汇总自 `0.1.1385` 起历次从上游同步到 `ui-purple` 分支时，**具备后续接入 Corruption 联动价值、但尚未实现**的候选功能与边界说明，供未来双方扩展契约时统一评估与排期。

> **既有冻结边界（变更前必须严格遵守）**
> - 当前已冻结的 **Exposure v1** 契约：`Corruption.ApiVersion = 2`、`Corruption.ExposureApiVersion = 1`、`Corruption.ReportExposure(string json) -> string`（仅框架线程调用），9 字段 JSON（`v, plugin, eventId, kind, sourceName, sourceWorld, part, remainingSeconds, allowBreed`），`kind` 仅限 `layer | creampie | drip-end | clean | reset`。
> - 任何新增联动都必须通过**独立默认关闭开关**与**显式角色级授权**接入，不得复用或污染现有精液 `layer` / `creampie` 语义，不得放宽真实命中与合法唯一授权边界，不得在同步网络协议中擅自新增 Exposure 字段。

---

## 一、高潮与兴奋度类候选

| 编号 | 候选功能 | 来源版本 | 相关代码 / 字段 | 当前状态与边界 | 后续联动方向与注意事项 |
| --- | --- | --- | --- | --- | --- |
| C-01 | **自慰高潮（阴部 / 后庭指交、撸动积蓄）** | `0.1.1385` (`UI-0.1.1386`) | `SoloClimax.cs` (`ssq` / `rc`) | 仅视觉表现与本地统计（`CountClimax`），未接入 `NoteLocalClimaxStart` 或 Exposure | 可评估接入「同步本人高潮」；需明确仅限本人非 GPose/非克隆体真实触发，不产生他人来源的 `creampie`/`Breed` |
| C-02 | **无柱体高潮 / 喷液高潮与独立「喷奶」** | `0.1.1464` (`UI-0.1.1465`) | `ClimaxHeart.cs`、`FluidTest.cs` | 无柱体走正常高潮路径时仍走既有 `NoteLocalClimaxStart`；单独点击心形旁「喷奶」仅视觉泌乳，不上报 | 可评估为喷液高潮或独立喷奶增加可选兴奋度联动 |
| C-03 | **抓胸（Grab Tits）持续揉捏 / 晃动** | `0.1.1514` (`UI-0.1.1515`) | `GrabTits.cs` (`GrabbedTitsNow` / `gt`) | 仅视觉、表情、叫声与配对同步，未接入兴奋度 | 当本人处于已授权配对（或自身）的 `GrabbedTitsNow(me)` 时，可评估纳入既有 5 秒节流窗口缓慢累计兴奋度 |
| C-04 | **抓胸高潮（对方按心形触发你高潮）** | `0.1.1514` (`UI-0.1.1515`) | `GrabTits.cs` (`GrabTitsClimax` → `SoloSeqStart`) | 对方按心形通过 `"gt"` 计数在己方触发 `SoloSeqStart()`，走自慰积蓄路径，未上报 Corr | 后续若纳入「同步本人高潮」，需严格区分合法配对来源与 GPose / 测试克隆体，并防重放 |

---

## 二、体液、部位与接触类候选

| 编号 | 候选功能 | 来源版本 | 相关代码 / 字段 | 当前状态与边界 | 后续联动方向与注意事项 |
| --- | --- | --- | --- | --- | --- |
| F-01 | **后庭指交 / 舔后庭** | `0.1.1385` (`UI-0.1.1386`) | `HandDps.cs` (`HandHold.FingerWhich`)、`Oral.cs` (`OralRimGoal`)、`dpa` / `fa` | 仅动作、音效与同步，尚无 Exposure 关联 | 后续若接入兴奋度或部位接触事件，需按真实皮肤/部位命中判定，不触发精液 `layer`/`creampie` |
| F-02 | **液体系统（喷液 / 泌乳 / 持续滴奶 / 阴部滴液 / 水坑）** | `0.1.1464` (`UI-0.1.1465`) | `FluidTest.cs`、`FluidSync.cs`、`FluidPick.cs` (`lq` / `pd`) | 8 米内配对可见的纯视觉效果，不产生 Exposure 事件、不触发受孕、不改 `cl`/`cx` | 若未来 Corruption 兼容版新增乳汁/喷液/湿润类 Exposure kind 或状态，应使用**新协议版本 / 新 kind + 独立开关**，绝不复用精液 `layer` |
| F-03 | **挤奶按键（手挤单/双侧泌乳）** | `0.1.1514` (`UI-0.1.1515`) | `MilkKey.cs` (`mk`、`lq` 第 21 位 `MilkByHand`) | 仅按侧触发视觉泌乳并同步配对，不上报 Corr | 与 F-02 合并评估；需区分自己手挤与已授权配对手挤，且受对方液体开关约束 |
| F-04 | **`/sweep` 地面打扫** | `0.1.1464` (`UI-0.1.1465`) | `SweepCum.cs` (`SweepFloor`) | 明确跳过角色身上的痕迹（`group.Owner != 0`），仅清理地面精液/拉丝/水坑，不触发 `clean` | 符合「仅本人身上清理上报 `clean`」的既有契约；若未来 Corr 扩展环境/地面卫生状态可作候选（注意远端扫地仅凭表情判定，无互动授权） |

---

## 三、本地演员与 GPose 场景类候选（高边界风险）

| 编号 | 候选功能 | 来源版本 | 相关代码 / 字段 | 当前状态与边界 | 后续联动方向与注意事项 |
| --- | --- | --- | --- | --- | --- |
| A-01 | **本地演员互动（抓取 / 拍打 / 亲吻 / 高潮 / 液体）** | `0.1.1438` (`UI-0.1.1439`) / `0.1.1464` (`UI-0.1.1465`) | `Actors.cs`、`ActorHands.cs`、`FluidActors.cs`、`ClimaxHeart.cs` | 仅本地屏幕生效，`FluidActor` 明确排除本人与远端配对，不发网络包、不触发 Corr | 演员无真实玩家身份与对端授权；若未来需要联动，必须先定义独立的“本地虚拟来源”规则与独立开关，绝不可冒充真实玩家或改变 v1 真实命中门槛 |
| A-02 | **GPose 场景动作（抱起 / 牵手 / 牵引绳 / 气球 / 摆拍 DPS）** | `0.1.1438` (`UI-0.1.1439`) | `GposeActions.cs`、`GposeScene.cs`、`GposeStance.cs` | 仅本地摆拍，不产生 Exposure 上报（现有契约明确禁止 GPose 导出） | 默认保持隔离；如未来开放 GPose 预览模式需显式独立开关且不得冒充真实玩家互动授权 |

---

## 四、已排查但明确不适合 / 无需联动的功能（归档参考）

以下历次新增内容经核对均属于纯本地表现、纯辅助配置或既有状态机的 UI 优化，不纳入联动候选：

- `0.1.1385`：DPS 音效与可听距离（`DpsSounds`/`SoundDemo`）、实时速度请求（`DpsRates` `rk`/`rw`）、`TitsCrouch` / `HeartHideWithUi` / 乳交深度范围。
- `0.1.1438`：场景自动对齐（`SceneAlign.cs`）、口交距离视觉偏移（`OralLickGap`/`OralRimGap`）、GPose 配对名映射（`GposePairsFind`，仅本地设置显示、非授权证明）、DPS 设置重置（`DpsReset.cs`）。
- `0.1.1464`：通用授权提示（`ConsentPrompt.cs`，仅更换 Toast/弹窗展示）、DPS 速度链同步改进（`DpsSpeed.cs`）。
- `0.1.1514`：POV+ 第一人称隐藏头部（`PovHead.cs`，纯本地骨骼缩放）、`HeadWatch.cs` 诊断追踪、蹲姿/跪姿与柱体长度平滑滤波。
- `0.1.1519`（`UI-0.1.1520`）：
  - **换装保留精液与衣物遮挡暂隐藏**（`SkinPoints.cs`、`CumKeep.cs`、`Climax.cs`、`CumStrands.cs`：`KeptAnchor` / `KeptWornOver` / `SkinPointStill`）：换装重读皮肤后仅更新本地视觉落点，不重复触发 `NoteSkinContact`（`layer`），被新衣物遮挡隐藏也不触发 `CleanUpCum`（`clean`）；纯本地渲染优化，不纳入当前联动（仅若未来 Corruption 自身新增「被衣物遮挡 / 外露可见度」状态维度时再单独评估）。
  - **「我有柱体 / 我有阴部」覆盖开关**（`Plugin.cs` `IHavePenis`/`IHavePussy`、`PenisMode.cs`、`HandDps.cs`）：仅覆盖本地/演员模型部位检测，不改变 Corruption 受孕判定的「真实 0 号阴部孔位 + 唯一合法授权」门槛。
  - **完整 DPS 预设还原**（`DpsPresets.cs`）、**胸骨朝向泌乳修正**（`FluidTest.cs`）与 **登出清理防崩**（`LineUp.cs` `ClearDpsWatch` / `WorldSteady`）：均属本地设置、视觉方向或稳定性修复，不涉及联动。

---

## 维护约定

- 以后每次从上游 / `main` 同步新版本到 `ui-purple` 时，若出现适合接入 Corruption 联动的新功能，**统一追加到本文件对应分类表中**，并在当次版本记录 `docs/UI-<版本号>.md` 中链接至本文件即可。
