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
| C-05 | **玩具遥控（Remote Toy，`/slappy remote`）** | `0.1.1606` (`UI-0.1.1607`) | `RemoteToy.cs`、`RemoteToyProps.cs` (`rt` / `RemoteToyState`) | 配对玩家通过手机界面遥控你穿戴的震动棒 / 肛塞 / 锁精环 / 乳夹（6 种模式与强度）并驱动身体抖动与真实玩具，当前未接入兴奋度 | 可评估在「本人穿戴遥控玩具 + 合法已授权配对遥控」时纳入既有 5 秒节流窗口按强度累计兴奋度；需严格区分本地自测与远端已授权遥控 |
| C-06 | **软态柱体拍弄（Penis Pat）** | `0.1.1606` (`UI-0.1.1607`) | `PenisPat.cs`、`HandDps.cs` (`pk` / `pt`) | 在手部 DPS 菜单对软态柱体进行拍弄，当前仅视觉摆动与同步，未接入兴奋度 | 可评估作为轻度持续触碰纳入既有 5 秒节流兴奋度窗口，不触发精液或受孕 |
| C-07 | **挑逗手势与联动表情（Suggestive Signs，`/slappy signs`）** | `0.1.1660` (`UI-0.1.1661`) | `CharacterSigns.cs`、`SignFaces.cs`、`SignEdit.cs` (`hsg` / `hsga`) | 4 种挑逗手势（手指进出 / 嘴边撸动 / 轻触下唇 / 框住嘴唇）与可选联动表情/吐舌，当前纯视觉与同步，未接入兴奋度 | 低优先级候选；若未来评估接入轻度兴奋度，须使用独立开关且仅作为自发表现，不触发高潮、精液或受孕 |
| C-08 | **DPS 手持玩具箱（ToyBox：假阳具 / 双头阳具 / 触手 / 兽形阳具 / 飞机杯 / 按摩棒）** | `0.1.1824` (`UI-0.1.1825`) | `ToyBox.cs`、`ToyWindow.cs`、`Toys.cs` (`tbx` / `ToyMotionOn` / `wandToyTaken` / `wandToyGiven`) | 手持 6 种互动玩具抽插（7 种节奏与深度范围）及贴身按摩棒震动（驱动身体颤抖与本机 Buttplug 实体玩具），当前纯视觉/硬件联动，不触发精液、受孕或 Corr 上报 | 可评估在「本人被已授权配对（或自身）持玩具抽插/贴按摩棒」时通过**独立默认关闭开关**纳入既有 5 秒节流兴奋度窗口；须严格区分本地手持自用与远端合法授权配对，绝不复用精液 `layer` / `creampie` 或 `Breed` |
| C-09 | **Plappy 双人动画同步（AnimSync）** | `0.1.1885` (`UI-0.1.1886`) | `AnimSync.cs`、`AnimStatus.cs`、`IpcLive.cs` (`animOn` / `anim` / `animNo` / `animSent`、`Settings.AnimSync`) | 通过 Plappy 与配对玩家协调双人同步动画播放及对齐，支持默认与单配对「允许 / 询问 / 拒绝」授权；当前纯动画同步与对齐，不触发兴奋度、高潮或 Exposure 上报 | 同步的第三方动画可能为任意 SFW 或 NSFW 内容，不可仅凭播放事件直接视为性行为；未来若评估联动，必须结合独立默认关闭开关、显式角色级授权与明确动画分类信号，绝不借此放宽 `creampie` / `Breed` 或 Exposure v1 边界 |
| C-10 | **RP 饮品微醺/醉酒与手卷烟抽嗨状态** | `0.1.1885` (`UI-0.1.1886`) | `RpDrunk.cs`、`RpMood.cs`、`RpTipsy.cs`、`RpTipsyBody.cs`、`RpTipsyWalk.cs`、`RpScreen.cs` (`rpt`、`RpHead` / `RpWears` / `RpTipsyBody` / `RpTipsyWalk` / `RpScreenDrunk` / `RpScreenHigh`) | 饮用含酒精饮品或吸食手卷烟后累计微醺/抽嗨值，表现为身体摇晃、醉酒步态、厚重眼皮与本机屏幕滤镜，并同步视觉摇晃给配对玩家；当前纯角色扮演表现，不上报 Corr | 若未来 Corruption 侧新增微醺/醉酒/迷离状态联动兴奋度或易受影响度，可作为独立默认关闭开关的候选评估；须明确区分纯本地饮酒与配对互动来源，绝不复用精液 `layer` / `creampie` |
| C-11 | **过量醉酒自动晕倒（Pass Out）** | `0.1.1933` (`UI-0.1.1934`) | `RpPassOut.cs`、`RpSleepy.cs`、`RpOutPose.cs`、`RpOutBubble.cs`、`Bodies.cs` (`out` / `outCold` / `outColdMe` / `RpPassOut` / `RpScreenOut`) | 饮酒过量触发倒地晕倒 1 分钟（同步晕倒姿态，需玩家主动点击气泡起身），晕倒期间已由 `LalaGuard` 强制屏蔽全部 18+ 互动并拒绝请求，当前不上报 Corr | 若未来 Corruption 侧考虑引入「醉酒昏迷 / 失能」状态联动，可作为独立默认关闭开关的候选评估；**严禁削弱晕倒期间屏蔽 18+ 互动与拒绝请求的保护屏障**，绝不放宽授权门槛或复用 `layer` / `creampie` |
| C-12 | **RP 亲手喂酒/喂烟与咖啡因过量状态** | `0.1.1933` (`UI-0.1.1934`) | `RpFeed.cs`、`RpFeeding.cs`、`RpCaffeine.cs`、`RpJittery.cs` (`rph` / `RpFed` / `RpScreenCaffeine` / `RpCaffeineBody`) | 配对玩家经对方允许后举杯/举烟亲手喂喝或喂抽，酒精度/咖啡因作用于被喂方自身（咖啡因另带手抖、抖腿与画面效果）；当前纯角色扮演与视觉表现，不上报 Corr | 可与 C-10 一并评估为角色扮演生理/迷离状态扩展；须使用独立默认关闭开关并区分本人自饮与配对亲手喂食来源，绝不复用精液 `layer` / `creampie` |
| C-13 | **RP 手铐束缚（Handcuffs，预览门控中）** | `0.2.36.0` (`UI-0.2.37.0`) | `Cuffs.cs`、`Around.cs`、`AroundHud.cs`、`Settings.RpCuffUp/Out/Apart` (`cuff`) | 玩家可将手铐戴在自己身前或身后并占满双手（拉拉菲尔不可用），当前仍受 `PropNames.RpNotReady` (`RpDevOnly`) 门控且仅限本人自戴、纯角色扮演束缚表现，不上报 Corr | 待上游正式开放后，若未来 Corruption 侧新增「被束缚 / 戴手铐」情绪或易受影响度状态，可作为独立默认关闭开关候选评估；须明确区分本人自戴与未来可能出现的他人施戴，绝不复用 `layer` / `creampie` / `Breed` |
| C-14 | **掐颈互动与呼吸值（Choke / Breath）** | `0.2.49.0` (`UI-0.2.50.0`) | `Chokes.cs`、`ChokeRules.cs`、`ChokeSaid.cs`、`ChokeDial.cs`、`Breath.cs`、`SyncPair.ChokeOk` / `AutoPairPref.ChokeOk` (`sq` / `chk` / `chn` / `brt`) | 18+ 互动，按单配对显式授权（无全局默认允许，受 `ShowNsfwOptions` 门控与晕倒/拉拉菲尔保护），随收紧力度降低呼吸值并显示心形气息转盘、可随时点击挣脱；当前仅姿势/语音/画面表现与配对同步，不上报 Corr | 高价值候选：具备明确的合法单配对显式授权（`ChokeRules.Accepted`）与连续呼吸/收紧强度信号；未来若接入兴奋度或窒息/迷离状态，须使用**独立默认关闭开关**、严格校验已授权真实配对来源与非 GPose/非克隆体边界，并严禁复用 `layer` / `creampie` / `Breed` |

---

## 二、体液、部位与接触类候选

| 编号 | 候选功能 | 来源版本 | 相关代码 / 字段 | 当前状态与边界 | 后续联动方向与注意事项 |
| --- | --- | --- | --- | --- | --- |
| F-01 | **后庭指交 / 舔后庭** | `0.1.1385` (`UI-0.1.1386`) | `HandDps.cs` (`HandHold.FingerWhich`)、`Oral.cs` (`OralRimGoal`)、`dpa` / `fa` | 仅动作、音效与同步，尚无 Exposure 关联 | 后续若接入兴奋度或部位接触事件，需按真实皮肤/部位命中判定，不触发精液 `layer`/`creampie` |
| F-02 | **液体系统（喷液 / 泌乳 / 持续滴奶 / 阴部滴液 / 水坑）** | `0.1.1464` (`UI-0.1.1465`) | `FluidTest.cs`、`FluidSync.cs`、`FluidPick.cs` (`lq` / `pd`) | 8 米内配对可见的纯视觉效果，不产生 Exposure 事件、不触发受孕、不改 `cl`/`cx` | 若未来 Corruption 兼容版新增乳汁/喷液/湿润类 Exposure kind 或状态，应使用**新协议版本 / 新 kind + 独立开关**，绝不复用精液 `layer` |
| F-03 | **挤奶按键（手挤单/双侧泌乳）** | `0.1.1514` (`UI-0.1.1515`) | `MilkKey.cs` (`mk`、`lq` 第 21 位 `MilkByHand`) | 仅按侧触发视觉泌乳并同步配对，不上报 Corr | 与 F-02 合并评估；需区分自己手挤与已授权配对手挤，且受对方液体开关约束 |
| F-04 | **`/sweep` 地面打扫** | `0.1.1464` (`UI-0.1.1465`) | `SweepCum.cs` (`SweepFloor`) | 明确跳过角色身上的痕迹（`group.Owner != 0`），仅清理地面精液/拉丝/水坑，不触发 `clean` | 符合「仅本人身上清理上报 `clean`」的既有契约；若未来 Corr 扩展环境/地面卫生状态可作候选（注意远端扫地仅凭表情判定，无互动授权） |
| F-05 | **贞操锁高潮与锁内喷液（Chastity Cage & Cage Squirt）** | `0.1.1606` (`UI-0.1.1607`) | `Cages.cs`、`Climax.cs` (`CageSquirt` / `CageSquirtMode` / `cg`)、`FluidTest.cs` | 穿戴配置为贞操锁的装备时从锁孔射精/滴落；开启「锁内喷液」后 `EmitPulse` 跳过精液发射改喷透明液体，不产生精液 `layer`/`creampie`；普通锁孔射精仍走既有真实皮肤命中 | 既有 Exposure v1 边界天然保持一致；若未来 Corruption 扩展贞操锁约束状态或非精液液体 kind，可按新 kind + 独立开关评估，绝不复用精液 `layer`/`creampie` |
| F-06 | **反应表情、吐舌与口水丝（Faces / Tongue / Drool）** | `0.1.1606` (`UI-0.1.1607`)；`0.1.1716` 补充 `fmts` 舌头左右摆动 | `Faces.cs`、`FaceDynamics.cs`、`TongueRig.cs`、`Drool.cs` (`fm` / `fmtl` / `fmts`) | 8 种攻受表情风格、吐舌（含上下/左右摆动）与嘴唇/舌尖口水丝，当前纯视觉与同步，不产生 Exposure 事件 | 若未来 Corruption 新增唾液/口水类痕迹或表情驱动状态，可作为独立新 kind 评估，不复用精液 `layer` |
| F-07 | **待机表情、吐舌与口水（Idle Face，`/slappy face`）** | `0.1.1660` (`UI-0.1.1661`)；`0.1.1716` 补充眼/嘴组合、收藏、分部位强度、情感动作中保持与舌头左右摆动 | `IdleFace.cs`、`IdleExpressions.cs`、`IdleFacePoses.cs`、`Faces.cs` (`idf` / `idfe` / `idts` / `fmtl`) | 非 DPS 状态下可长期保持的 26+ 新表情与眼/嘴组合、强度 5%–500%、吐舌/上下与左右倾角及口水丝（附近配对可见），纯视觉与同步，不产生 Exposure 事件 | 与 F-06 合并评估；若未来 Corruption 新增非精液口水或持续表情状态，须使用新 kind 与独立开关，绝不复用精液 `layer` |
| F-08 | **阴部 / 后庭分部位动态填充与分次排出（Dynamic Filling）** | `0.2.49.0` (`UI-0.2.50.0`) | `FillLevels.cs`、`FillPanel.cs`、`ReleasePlan.cs`、`FluidEvents.cs`、`CumFlood.cs` (`DynamicFilling` / `FrontBellyFills` / `fd2` / `Heart.Fill`) | `UI-0.2.50.0` 已在既有 Exposure v1 内修复兼容：动态填充开启时，授权内射仍发 `creampie` 并登记动态观测，排空该部位时照常发 `drip-end`，`ResetFills`/清理不误发；但具体填充容量、溢出与分次局部排出量目前仅限 Slappy 本地表现与 `fd2` 视觉同步 | 未来若 Corruption 扩展 Exposure v2 支持「体内残留容积 / 局部排出进度 / 满溢状态」，可直接复用 `FillLevels` 的分部位精确容量与溢出事件；须沿用显式授权与真实来源追踪，不得破坏 Exposure v1 9 字段冻结契约 |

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
- `0.1.1606`（`UI-0.1.1607`）：
  - **抓尾与牵尾拖动**（`TailDrag.cs`、`TailFit.cs`、`td`）：纯肢体抓取与牵引互动，与牵手/抱起同属非液体移动玩法，不涉及精液或受孕。
  - **3 种新抱姿与抱姿步长迁移**（`CarryData.cs`、`Carry.cs`）：新增正面托举 / 单手托举 / 倒立 69 仅属抱起姿态与渲染/数组步长迁移（未进入 DPS / 高潮状态机）。
  - **多玩具独立通道路由与伸缩器按深度驱动**（`ToyLink.cs`、`ToyMixer.cs`、`Toys.cs`）：纯本机 Buttplug 硬件路由输出。
  - **动态叫声与单配对音频静音**（`MoanDynamics.cs`、`PairAudio.cs`）：纯本机音频节奏与静音控制。
  - **手部跟随 / 肘部摆动 / 手臂微抖与骨骼渲染顺序重排**（`StrokeFollow.cs`、`ElbowSwing.cs`、`ArmJitter.cs`、`Plugin.cs`）：纯骨骼姿态平滑与渲染管线优化。
  - **可拖动状态提示与覆盖游戏按键**（`StatusNotes.cs`、`Settings.OverrideGameKeybinds`、`KeyCombos.cs`）：纯界面提示与输入拦截辅助。
  - **游戏内右键配对菜单与独立权限窗**（`PairContextMenu.cs`、`PairSettingsMenu.cs`）：纯快捷暂停/权限 UI 入口，仅复用既有配对权限字段，不放宽任何 Corruption 授权门槛。
- `0.1.1610`（`UI-0.1.1611`）：
  - **同步协议 5 组键名冲突修复**（`FluidSync.cs` `pdl`、`CumGroup.cs` `cgr`、`Cages.cs` `NumInt32`、`Hug.cs` `hgi`、`RemoteHands.cs` `gtw`、`HoldHandsWindow.cs` `hnd`）：纯网络协议去重与向后兼容修复；`cgr` / `cg` 射精分组仍仅影响视觉落点，无法授予触碰或高潮授权。
  - **直连配对加载前状态暂存与重放**（`Sync.cs` `DirectHold` / `RetryDirectHeld` / `directReplaying`）：仅恢复延迟加载时的视觉/外观基线，UI 版已将 `directReplaying` 纳入 `Climax.cs` 与 `CorruptionLink.cs` 的防重放守卫（与 `autoReplaying` 同级），防止延迟重放包触发 Corruption 联动；不涉及新联动候选。
  - **关闭 DPS 时仍同步晃动/反应/射精外观**（`CumStyle.cs`、`Jiggle.cs`、`React.cs`）：纯视觉配置同步；`CorruptionLink.CaptureDps` 仍保持 `mainConfig.DpsOn` 门槛不变。
  - **液体/替身全局临时 Mod 限时自动过期重试**（`LeashActor.cs`）与 **双手抓取自身另一只手臂位置/皮肤修复**（`Hands.cs`、`Interaction.cs`、`SkinPoints.cs`）：纯本地渲染与输入修复，不涉及联动。
- `0.1.1660`（`UI-0.1.1661`）：
  - **身上保留精液跨端同步**（`CumKeepSync.cs`、`CumKeep.cs`、`RemoteHands.cs`：`kcp` / `kcv` / `kcr`）：将角色身上已保留的精液点、拉丝与糊眼状态分页同步给配对玩家（含后进场玩家）；源码审计确认 `CumKeepSync.cs` 仅读写视觉层 `keptGroups` / `eyeCovers`，不调用 `NoteSkinContact` 或 `ObserveExposureState`，不会触发或伪造 `layer`/`creampie`/`clean`，天然维持 Exposure v1 真实命中与唯一授权隔离。
  - **常规/双手手势与 3D 拖动手柄编辑**（`CharacterSigns.cs`、`SignEdit.cs`、`HandDpsEdit.cs`、`HandSigns.cs`）：纯手部与手肘姿态编排与本地 3D 手柄微调。
  - **69 双向口交共存**（`Dps.cs`）：解除对同一目标互相口交时的互斥限制，既有 DPS 授权、高潮与受孕边界保持不变。
  - **授权请求提示音、牵引绳链条音效细化与同步列表「可见配对」**（`ConsentPrompt.cs`、`Sounds.cs`、`AutoPair.cs`、`Sync.cs`）：纯聊天提示音、链条环境音效与配对列表分组/整组静音优化。
  - **晃动防抖记录、眼睛自然注视目标与开发者工具**（`Jiggle.cs`、`Faces.cs` `EyesOnTarget`、`FaceCapture.cs`、`HandDemo.cs`）：纯骨骼防抖、视线表现与开发者诊断采集工具，不涉及联动。
- `0.1.1716`（`UI-0.1.1717`）：
  - **手机自拍杆、新版构图/变焦/横竖屏与瞄准摇杆**（`SelfieStick.cs`、`StickArm.cs`、`PhoneToolbar.cs`、`PhoneFraming.cs`、`PhoneStick.cs`、`PhonePoses.cs`、`PhoneArmSolver.cs`、`PhoneGrip.cs`、`PhoneHeadSolver.cs`、`PhoneTurn.cs`、`PhoneGlide.cs`、`Phone.cs`）：纯手机拍摄、手臂/头部求解与构图辅助；举手机时改用空闲手抓取也不改变既有授权与 Exposure 边界。
  - **25 种常规/社交单人手势与双人动作（Pair Emotes）**（`CharacterSigns.cs`、`SocialSigns.cs`、`PairEmotes.cs`、`PairEmoteMotion.cs`、`SignEditDefaults.cs`、`duo` / `duoSent`）：新增双人动作均为 SFW 社交互动（击掌 / 握手 / 碰拳 / 石头剪刀布 / 掰拇指 / 拉钩 / 半边比心 / 镜像模仿等），不涉及高潮、精液或受孕；其默认与单配对权限 `PairEmotes`（`Allow / Ask / Deny`）已纳入 `SharedConfigStore` 权限冲突与类型校验，不影响 Corruption 授权边界。
  - **待机表情进阶（眼/嘴组合、收藏、分部位强度、情感动作保持、保持表情/手势与按名切换）**（`IdleFace.cs`、`IdleExpressions.cs`、`PhonePoses.cs`、`Faces.cs`：`idfe` / `idts` / `fmts` / `PreserveEmotion` / `PreserveSign`）：舌头左右摆动与待机表情扩展已并入上方 F-06 / F-07 备注；收藏、分部位强度、情感动作让位与按名切换均属纯视觉表现与快捷配置。
  - **歪头垂发物理、Customize+ 渲染顺序前置、GPose/Brio 替身兼容与稳定性修复**（`HairFall.cs`、`RenderOrder.cs`、`GPose.cs`、`Actors.cs`、`LeashActor.cs` `StandInKindsBack()`、`DpsSpeed.cs`、`LineUp.cs`、`TimelineRec.cs`、`TimelineSequence.cs`、`PairCopies.cs`、`ServerInfoBar.cs`、`ConsentPrompt.cs`）：纯物理骨骼、渲染管线顺序、动画速度防叠加与界面快捷入口，经静态扫描确认零调用 `ObserveExposure*`、`NoteSkinContact` 或 Corruption 接口。
- `0.1.1746`（`UI-0.1.1747`）：
  - **手机拍照快门、10 种画面比例、可拖动画面文字条与后置拍摄/蹲姿/防穿墙/手部牵引绳协同**（`PhoneSnap.cs`、`PhoneCaption.cs`、`PhoneBack.cs`、`PhoneCarry.cs`、`PhoneCollision.cs`、`PhoneCrouch.cs`、`PhoneHands.cs`、`PhoneToolbar.cs`、`PhoneFraming.cs`、`Phone.cs`、`Sounds/shutter.wav`）：纯客户端截图保存、构图排版、本地相机碰撞与手部骨骼协同，不涉及网络同步或 Corruption 联动。
  - **周围角色看向镜头（`PhoneCrowd.cs`）**：仅在本地屏幕让 1–25 米内最多 24 名非忙碌角色（含 NPC 与路人）转头并转动眼球看向手机镜头，不发送网络包、不包含真实玩家的互动或围观授权；不纳入当前联动候选（若未来 Corruption 考虑“公开围观”类状态，必须明确区分纯客户端视觉特效与真实玩家互动，不得借此冒充真实玩家注视或触发授权）。
  - **玩具深度扩展（口部/胸部/手部）与伸缩器全行程自适应**（`Toys.cs`、`ToyMixer.cs`、`HandDps.cs`、`Jiggle.cs`、`Tits.cs`：`ToysDepthMouth`/`ToysDepthTits`/`ToysDepthHands`）：纯本机 Buttplug.io 硬件驱动计算，无网络输出，不涉及 Corruption。
  - **身上保留精液多色替身公平分配与本地清理过滤、他人发起 DPS 对齐微调、手机模式下强制保持待机表情**（`CumKeep.cs`、`CumKeepSync.cs`、`LineUp.cs`、`IdleFace.cs`）：经源码审计，`CumKeepSync.cs` 新增的 `Wiped` 指纹过滤仅防止远端重发旧分页/糊眼状态时在本地复现已清理痕迹，既不调用 `NoteSkinContact` 也不误触发 `ObserveExposureState(LinkKind.Clean)`；`CumKeep.cs` 内的 `CleanUpCum`/`CleanSelfCum` 继续保持原有 `ObserveExposureState(LinkKind.Clean)` 边界，未触碰 Exposure v1 冻结契约。
- `0.1.1824`（`UI-0.1.1825`）：
  - **RP 道具系统（`/slappy props`：`Rp*.cs`、`RpWindow.cs`、`RpSmoke.cs`、`Aftertouch` 渲染子模块）**：饮品倒酒、香烟/手卷烟/电子烟/打火机及自动抽吸、多种持烟姿势、嘴唇位置调节、GPU 烟雾与音效开关 `RpSounds` 均为纯 SFW 角色扮演道具与本地/配对视觉音效表现，不涉及高潮、兴奋度、精液或受孕。
  - **3D 实时手部/姿势预览与独立手肘拖动（`HandPreview*.cs`、`HandleGhost.cs`、`ElbowHandle.cs`、`HoldElbow.cs`、`Arm*.cs`、`HandPlace*.cs`、`SkinSurface.cs`）**：纯客户端视觉引导、皮肤贴合求解与手部/手肘姿态编辑，不涉及网络授权或 Exposure 事件。
  - **手机群像面板与快捷手势/表情下拉框（`PhoneCrowd.cs`、`PhoneCrowdUi.cs`、`PhonePick.cs`、`PhoneToolbar.cs`、`PhonePoses.cs`）**：延续 `0.1.1746` 的纯本地客户端摆拍定位（不发送群像网络包、无真实玩家互动授权），不纳入联动候选。
  - **待机表情导出 `.pose`、遥控玩具位置旋转微调、同步码变更显式确认与后台预编译/性能监控（`FacePose.cs`、`RemoteToy.cs`、`CodeTrust.cs`、`Warm.cs`、`Perf*.cs`）**：均属本地姿势导出、玩具位置微调、配对账号安全确认或性能诊断工具；经源码审计与 `WireExposure`/`SkinExposure`/`ExposureContract` 回归验证，本次全部同步未触碰 Exposure v1 冻结契约与 `cl`/`cx` 边界。
- `0.1.1885`（`UI-0.1.1886`）：
  - **悬浮快捷栏（`QuickBar*.cs`、`/slappy bar`、`/slappy bar settings`）**：纯客户端快捷动作触发与拖拽排版入口，不改变任何动作授权或 Exposure 边界。
  - **APE 体型测量与精确表面命中（`Ape/` 子模块、`MeasuredBody.cs`、`ShotHits.cs`、`BoneName.cs`、`ArmCores.cs`、`MeasuredSpots`）**：为不同体型精准测量胸部、臀部、乳头、孔位、柱体、尾巴与耳朵并提升射精落点表面命中精度；经源码审计与 `SkinExposure` / `WireExposure` / `ExposureContract` 回归验证，仅优化底层几何测量与落点精度，未改动 Exposure v1 9 字段契约、真实命中门槛或 `cl`/`cx` 边界。
  - **RP 道具扩充、吧台调酒配方、手持气泡与放置共享（`RpWindow.cs` 5 标签 14 组、`PropBubble.cs`、`PropOver.cs`、`RpMake.cs`、`RpMaking.cs`、`RpPlaced*.cs`、`RpWeapon.cs`、`RpAtTheBar.cs`）**：除 C-10 单独记录的微醺/抽嗨状态外，其余饮品/咖啡/雪茄/水烟、调酒配方与自定义混调、手持快捷气泡及放置共享均为纯角色扮演道具与界面表现，不涉及高潮、精液或受孕。
  - **手搭物体表面、腿部/脚部 3D 句柄与手锁拍打回位（`SurfaceHands.cs`、`SurfaceBody.cs`、`LegHandle.cs`、`LeanAgain.cs`、`SlapBack.cs`、`GrabObjects`、`lnh`/`lgs`/`stn`）**：纯肢体撑靠墙面/桌面、腿脚姿态微调与手锁拍打回位物理效果，不涉及高潮或精液。
  - **关联插件页、配置分拆与异步文件队列（`PluginLinks.cs`、`KnownCodes.cs`、`CountsFile.cs`、`FilesAhead.cs`）**：纯外部插件快捷打开/查找/管理页及 `known_codes.json` / `stats.json` 文件分拆与异步写队列重构。
- `0.1.1933`（`UI-0.1.1934`）：
  - **RP 道具零食、运动游戏、健身、小物件、4 区染色、可燃尽烟具与弹丢、投掷打碎与递交/帮点烟倒酒（`RpSnack*.cs`、`RpBall*.cs`、`RpGym*.cs`、`RpPurse*.cs`、`RpBook*.cs`、`RpBubbles.cs`、`RpPistol.cs`、`RpTowel.cs`、`RpToss*.cs`、`RpThrow.cs`、`RpTumble.cs`、`RpBreaking.cs`、`Shatter.cs`、`RpSharing*.cs`）**：除 C-11 / C-12 单独记录的晕倒、亲手喂食与咖啡因状态外，其余均属纯 SFW 角色扮演道具、物理投掷/碎裂与视觉配色互动，不涉及高潮、精液或受孕。
  - **醉酒/抽嗨原生听觉滤镜（`RpEars.cs`、`RpHearing.cs`、`RpGameSound.cs`、`source/Ears/SlappyEars.dll`）**：纯本机音频失真与混响滤镜，无网络同步或游戏内互动事件。
  - **角色名牌上方状态（`/slappy status`，`CharacterStatus.cs`、`StatusLine.cs`，`stl`）**：源码明确限定为纯文字展示，**不授予任何互动权限**（且受 `LalaGuard` 过滤成人项），不作为 Corruption 授权或状态依据。
  - **Honorific 统计称号联动（`HonorificTitle.cs`、`StatTitle.cs`）**：仅单向将既有本地统计数字经 Honorific IPC 显示在名牌上，不产生新的互动、精液或高潮事件。
  - **授权队列、默认授权跟随与渲染安全重构（`ConsentRules.cs`、`AutoPairPref.Own`/`LewdOk`、`SyncPair.LewdOk`、`UiTidy.cs`、`ElbowHandle.cs`）**：优化授权弹窗排队防误触、自动配对权限跟随默认页、18+ 抱姿/牵引绳独立二次确认以及 `UiTidy` 堆栈保护；经源码审计与 `WireExposure` / `SkinExposure` / `ExposureContract` 回归验证，未触碰 Exposure v1 冻结契约与 `cl`/`cx` 真实命中边界。
- `0.2.13.0`（`UI-0.2.14.0`）：经评估本轮新增功能均不构成新的 Corruption 联动候选，全部归档如下：
  - **小游戏中心（`/slappy games`：`GamesWindow.cs`、`RpGames*.cs`、`RpRace*.cs`、`RpPool*.cs`、`RpCards*.cs`、`RpBoard*.cs`、`RpGameHidesHud`）**：弹珠峡谷卡丁车赛、黑八台球、德州扑克、21 点、欧式轮盘、国际象棋、跳棋及小游戏时隐藏游戏界面，均为纯 SFW 多人娱乐与桌面棋牌玩法，不涉及高潮、精液或受孕。
  - **烟花道具与发射菜单（`FireMenuWindow.cs`、`RpFire*.cs`、`RpFire` / `RpFireLight` / `RpFireSoft`）**：纯角色扮演烟花燃放、光照与柔光效果，不涉及高潮、液体或 Corruption 状态。
  - **本地演员预设（`ActorPresetsWindow.cs`、`ActorPresets.cs`）**：延续 A-01 本地演员隔离边界，仅本地保存与载入演员组合配置，不包含真实玩家身份、授权或 Exposure 上报。
  - **全局 18+ 选项显隐开关与投掷物 / 18+ 液体独立权限（`AdultOptions.cs`、`ShowNsfwOptions`、`DefThrowOk` / `DefFluidsOk`、`ThrowOk` / `FluidsOk`、`Consents.Touch.PairFluidsAllowed`）**：`ShowNsfwOptions` 仅控制界面 18+ 入口与设置项可见性；`ThrowOk` 属纯道具投掷权限；`PairFluidsAllowed` 已接入既有 `CorruptionLink.ObserveRemoteClimax` 的远端射精暴露授权守卫，在完全维持 Exposure v1 冻结契约（`ApiVersion = 2`、`ExposureApiVersion = 1`、9 字段 JSON、`kind` 仅限 `layer | creampie | drip-end | clean | reset`）与 `cl`/`cx` 真实命中边界的前提下收窄液体暴露范围，不新增契约字段或独立联动开关。
  - **DPS 空闲手自动搭放（`DpsRestHands`、`RestingHands.cs`）**：纯 DPS 期间空闲手臂自然贴合姿态优化，不改变既有 DPS 兴奋度、高潮或受孕判定门槛。
  - **同步码静默接管、诊断信息与支持日志、游戏画面绘制总开关与 Honorific 统计称号完善（`CodeTrust.cs`、`SupportLog.cs`、`SupportSettings.cs`、`SettingsConnection.cs`、`/slappy mark`、`DrawInPicture`、`HonorificTitle.cs`）**：纯配对重连、白名单脱敏诊断导出（`SupportSettings.May` 排除密钥、同步码与角色名）、画面绘制隔离与单向名牌展示；本轮六层模块化重构经 `ExposureContract` / `WireExposure` / `SkinExposure` / `Link` 回归验证未触碰 Exposure v1 冻结契约。
- `0.2.25.0`（`UI-0.2.26.0`）：经评估本轮新增功能均不构成新的 Corruption 联动候选，全部归档如下：
  - **小游戏模块全面重构与增强（`GameHub.cs`、`FitWindow.cs`、`GameWindowTools.cs`、`Card*.cs`、`Board*.cs`、`Pool*.cs`、`Race*.cs`、`Fire*.cs`、`Owed*.cs`、`Table*.cs`、`BallKeys.cs`）**：牌桌新增中场休息保留座位与筹码、大冒险彩头（支持无金币局，纯社交/自愿文字任务，任何人可拒绝，不具自动生理/暴露语义）、牌桌节奏、21 点投降与保险、桌中随时修改规则、按桌分记账目、牌桌/棋盘最高 2 倍缩放与落座适配，以及台球近距实时旁观同步；均为纯 SFW 社交与桌游玩法，不涉及高潮、精液、受孕或 Exposure 事件。
  - **底层运动/镜头/渲染稳定性与日志增强（`Ape` `1f8bd377` `GlideStance`、`StillCamera.cs`、`LentSetting.cs`、`BorrowedCamera.cs`、`PovHead.cs`、`Overlay.cs`、`OverlayGate.cs`、`CrashNote.cs`、`RpBurning.cs`、`BoxedGlass.cs`、`Climax.cs` / `Grabbing.cs` / `Kiss.cs` / `PairPermissions.cs` / `QuickBar.cs` / `RemoteStates.cs` 日志）**：纯滚轮下蹲腿部平滑、牵手/小游戏期间镜头自动回正恢复、第一人称头部恢复、烟花着色器后台预编译、方瓶液体渲染与操作诊断日志；未新增任何同步网络 Exposure 字段，不触碰 Exposure v1 冻结契约与授权边界。
- `0.2.36.0`（`UI-0.2.37.0`）：除上方 C-13 单独登记的手铐预览功能外，其余新增内容经审计均归档如下：
  - **RP 道具按需/后台下载框架（`PropShelf.cs`、`PropFetch.cs`、`PropDownload.cs`、`PropWishes.cs`、`PropPiece.cs`、`FetchBubble.cs`、`FetchMarks.cs`、`source/Props/*`）**：将 62 MB 道具包改为按需/后台从上游 Release 拉取并提供进度条与进度气泡，纯资源获取与本地缓存管理。
  - **新派对/餐饮/户外/办公/浪漫道具、4 区染色、坐姿切换与家具替换台球桌/悬墙摆放（`Party*.cs`、`Dining.cs`、`PotBail.cs`、`SoupKitchen.cs`、`Trays.cs`、`Grills.cs`、`Flames.cs`、`Splats.cs`、`Laptops.cs`、`Seats.cs`、`Rides.cs`、`SitPoses.cs`、`Around*.cs`、`HouseTables.cs`、`PoolPlace.cs`、`OnWalls.cs`、`PlacedProps.cs`）**：均为纯 SFW 角色扮演道具、桌椅骑乘姿态与场景摆放交互，不涉及高潮、精液、受孕或 Exposure 事件。
  - **跟随穿门与跨区（`Trip*.cs`、`OnceAlong.cs`、`HereSaid.cs`、`FollowThroughDoors`）与小游戏键盘布局（`GameKeyboard.cs`、`RpGameKeyboard`）**：纯牵手/牵引绳跟随路线辅助与键位映射设置。
  - **Plappy 高潮飞溅 IPC 与接管避让（`HeartSplashes.cs`、`Heart.Splash`、`AnimSync.HoldsYou`）、DPS 软态自然弯曲度（`PenisSoftBend` / `psb`）、YAS 腹部骨骼隆起（`BellyBone.cs` / `Jiggle.cs`）、滴落拉丝锚点（`DripAnchor.cs`）与全部停止结束他人亲吻（`StopIncomingKisses`）**：`Heart.Splash` 仅在 Plappy 接管且允许成人项时对外发出 `(cum, squirt)` 视觉动效强度通知；其余属骨骼形态、视觉拉丝与 UI 避让优化。经源码审计与 `ExposureContract` / `WireExposure` / `SkinExposure` / `Link` 回归验证，未触碰 Exposure v1 冻结契约与 `cl`/`cx` 真实命中边界。
- `0.2.49.0`（`UI-0.2.50.0`）：除上方 C-14（掐颈互动与呼吸值）与 F-08（动态填充容量与分次排出）外，其余新增内容经审计均归档如下：
  - **泳池、桑拿、篝火与餐桌道具及水上/落座互动（`Pool*.cs`、`Swimmers.cs`、`Swim*.cs`、`RoomView.cs`、`WetSkin.cs`、`Saunas.cs`、`Campfires.cs`、`StringLights.cs`、`SeatPanel.cs`、`SeatPoseMenu.cs`、`SeatLaps.cs`、`SeatEmotes.cs`、`Aftertouch` `32b12bf0`、`RpRooms` / `RpWetSkin`）**：椭圆泳池、按摩浴缸、桑拿房、泳圈/浮床/躺椅/遮阳伞、篝火、灯串、可调人数餐桌，以及游泳/仰泳/跳水/泼水、水下与蒸汽镜头滤镜、湿润皮肤、座位微调、坐大腿与落座完整情感动作，均为纯 SFW 角色扮演场景与视觉表现，不涉及高潮、精液、受孕或 Exposure 事件。
  - **DPS 顶部演员表与按角色自动记忆预设（`ActorStrip.cs`、`ActorRowControls.cs`、`ActorSpawnMenu.cs`、`SceneRoles.cs`、`PresetKeys.cs`、`PresetMemory.cs`、`PresetMemories.cs`、`AutoTargetNewActors`）**：延续 A-01 本地演员与 GPose 隔离边界，仅优化 DPS 面板布局与预设绑定体验，不包含真实玩家身份或 Exposure 上报。
  - **地面液体随时间淡化、手部 DPS 自动握姿/前方双指弯曲与修饰键解绑（`FloorDrops.cs`、`FloorFade.cs`、`BlobSlot.cs`、`HandAutoGrip`、`HandFingerCurl`、`StrokePose.cs`、`Ape` `ac84d5a8`、`KeyCombos.cs`）**：地面淡化仅作用于地面残留（`FloorDrops`），角色身上保留痕迹与既有 `layer` / `clean` 边界完全不变；手部自动握姿、Ape 曲面贴合/碰撞缓存与修饰键清除/重置均属骨骼求解或按键便利优化。经源码审计与 `ExposureContract` / `WireExposure` / `SkinExposure` / `Link` 回归验证，未新增任何网络 Exposure 字段，完整守住 Exposure v1 冻结契约。

---

## 维护约定

- 以后每次从上游 / `main` 同步新版本到 `ui-purple` 时，若出现适合接入 Corruption 联动的新功能，**统一追加到本文件对应分类表中**，并在当次版本记录 `docs/UI-<版本号>.md` 中链接至本文件即可。
