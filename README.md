# Slappy & Grabby（中文版 · UI重做版）

一款 Dalamud 插件。仅限 18+ 用户。

> 本仓库是 [CandyAppleUwU/SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby) 的中文翻译分支（fork），
> UI 重做版 **0.1.1298** 基于上游 **0.1.1297**，使用雾紫与白桃粉双主题。
> 界面、提示与插件说明已翻译为简体中文；代码注释与开发者专用窗口保持英文。
> 英文原文：[README.en.md](README.en.md)　协议：GPL-3.0（与上游一致）。
> 同步上游与翻译流程：[TRANSLATION.md](TRANSLATION.md)。

## 安装

游戏内输入：`/xlsettings` → **Experimental（实验性功能）** → **Custom Plugin Repositories（自定义插件仓库）**，添加

```
https://raw.githubusercontent.com/MWangLF/SlappyGrabby/main/repo.json
```

保存后刷新仓库，在 `/xlplugins` 里找到 **Slappy & Grabby（中文版）** 或 **Slappy & Grabby（中文版 · UI重做版）** 二选一安装或更新（请勿同时启用）。

> 从 UI 版 0.1.1275 起，两版共用存档。升级前建议备份两版配置和角色文件。首次启动如提示冲突，请先核对要保留的同步码和配对列表。

普通中文版 `GrabbySlappy` 会替换英文原版。UI 版 `GrabbySlappyUI` 使用普通版的设置、分角色同步码、配对、授权和统计。遇到冲突时，在「共享存档」窗口选择要保留的来源。主题和联动开关由 UI 版单独保存。

## 使用

- **Corruption 联动**默认全部关闭。输入 `/slappy settings`，在「通用」中按需开启本人高潮、受孕判定或互动增加兴奋度。「向兼容版同步痕迹和滴落」需要 Corruption 兼容版，可与受孕判定分开设置。
- 请为当前角色在 `/corr → 设置 → 其他插件` 中开启「允许其他插件控制 Corruption」。

点击左上角小猫或「设置 → 通用」的主题横幅，可切换雾紫暗色和白桃粉亮色。新颜色从点击处向外扩散，窗口和悬浮菜单同步换色，小猫也会随主题变换表情。

主窗口右上角「−」可收起为迷你工具条，右键动作卡片可绑定按键或复制命令。设置窗口采用顶部图标分组导航，右下角「使用引导」可重新打开新手教程。在卫月插件列表点击「插件设置」可直接打开设置页。

设置窗口：`/slappy`。齿轮按钮里是详细设置：通用（含关闭聊天提示）、按键、抓取（含抓头发）、授权（默认授权）、脱衣（含局部脱衣）、
DPS（含预设 / 晃动 / 音效 / 叫声 / 口交 / 舔穴 / 卡点位置 / 高潮 / 射精 / 柱体 / 布娃娃 / 穴预设）、玩具（Intiface Central / Buttplug）、行走、音效、统计。

- **服务器信息栏**：在「通用」里开启后，右上角显示附近配对玩家数（未连接时显示 ×）。
- **按键条件**：可限定插件按键只在某些职业、某些界面布局（HUD 1–4）、未拔武器时生效。
- **按键**：分「手部 / 身体 / 同行 / 手机 / 玩具」五组，左右手、滑动手掌、俯身下蹲、亲吻（按住/切换）、目标唇吻（按住/切换）、抱起、牵引绳、自拍镜头瞄准、停止所有玩具都可单独设键。
- **授权**：牵手、牵引绳、抱起、亲吻、脱衣、DPS、触碰，可对所有人设默认值，也可对单个配对单独设。
- 玩法：抓取与拍打、抓头发、晃动、撞击声、叫声、口交（头部起伏与舔穴）、布娃娃（`/slappy dangle`，含漂浮 / 经典 / 软瘫 / 沉重 / 回弹 / 轻微 / 果冻多种风格）、卡点位置（插入时先卡在入口、再挤入）、高潮悬浮按钮与射精/滴落/腹部鼓起、动态柱体物理、局部脱衣、玩具联动、亲吻、拥抱、牵手、抱起、牵引绳、气球、打斗、手机。
- **亲吻**　右键主页「亲吻目标」可绑定目标唇吻和任意位置亲吻、切换按键模式、选择音效。点击「设置嘴唇位置」后点自己角色的嘴唇中央，按 Esc 取消。也可在 `/slappy kiss` 窗口中设置或重置位置。
- **抱姿微调**　在 `/slappy carries` 中选择正在抱着的人，分别调整位置、前倾／后仰、转向和侧倾。重置只影响当前槽位和抱姿。
- **布娃娃**　在 `/slappy dangle` 中开启「保持布娃娃」后，「全部停止」和 `/slappy stop` 会保留当前效果。点「清空」可解除。
- **脱衣**　替换装备选为空时也能为可染色部位保留两种染色，右键色块清除。
- **同步动画**　在主页的「DPS」选项卡中，点击「完整 DPS」旁的「同步动画」。
- **对齐微调**　在主页「DPS」选项卡的速度条下方展开「对齐微调」。本人参与 DPS 时可通过 SimpleHeels 调整位置和朝向，点击「重置」可撤销微调。
- **部位设置**　在「完整 DPS」中展开「设置」，点击「部位设置」。可临时调整当前编辑角色的透明度，打开测试玩具并展开「玩具偏移」。穴预设可保存三个部位的位置，集体动作中可按角色分别设置。
- **显示和软硬**　在 DPS 的「射精」中关闭「显示精液」可隐藏本机液体效果。「柱体」中可开启「始终保持柔软」。使用硬态模型时，「软态设置」可调节左右摆动范围和向内外、上下的偏移。
- **气球**：主窗口「娱乐」里的气球按钮或 `/slappy balloon`，把目标（或牵引绳上的所有人）拴在你的牵引绳上飘在手上方，配对玩家也能看到；再按一次落回地面；松手后会飘走。气球窗口可调绳子粗细、点击猛拉与颜色。
- **人形化宠物、坐骑和召唤物**经 Glamourer 等显示为人形时，可以直接牵手、抱起、亲吻和拴牵引绳。免复制规则仅适用于这些对象。牵手雇员等普通 NPC 时，插件默认会生成本地复制体。
- **集体动作增强**：窗口列出每个已摆出的 DPS 及深度；可按角色分别调整姿势硬度、高潮与排出、清理全部液体、调节速度滑块、切换「弯腰跪下够到」和「集体动作时自动打开」；进入/退出集体动作会清理液体。
- **统计**　在「设置 → 统计」中查看、暂停记录或清零。暂停保留已有数据，清零需两次确认，普通版和 UI 版都会受影响。统计窗口分 SFW / NSFW 两页，记录拍打、牵手、牵引绳、亲吻、拥抱、打斗、撞击、吮吸、撸动、脱衣、射精与高潮次数（仅本机统计）。
- **其他**：支持在 PvP 大厅使用（对局中仍禁用）；整条 DPS 链的速度与高潮同步。

常用命令（命令名保持英文，部位与材质参数也可以直接输入中文）：

| 命令 | 作用 |
| --- | --- |
| `/slappy` | 打开设置窗口（主界面） |
| `/slappy settings`（或 `config`） | 打开设置（通用页） |
| `/slappy on`（或 `off` / `toggle`） | 整个插件开或关（等同主窗口上的开关） |
| `/slappy intro`（或 `introduction`） | 重新打开首次引导 |
| `/slappy kiss` | 开关"亲吻模式"；开启后按住双手抓取键（默认 Ctrl）并用鼠标左键按住身旁的人即可亲吻 |
| `/slappy kiss target` | 与目标唇吻几秒（会先征求对方同意） |
| `/slappy hug`（或 `hug target`） | 张开双臂抱住身旁的目标；再次输入：松开 |
| `/slappy dangle` | 打开"布娃娃"窗口：让手臂 / 腿 / 躯干 / 髋部受重力松垂，可调力度 |
| `/slappy gpose` | 打开集体动作窗口：选角色（含各角色独立 DPS 设置）、松手、导出姿势 |
| `/slappy cum` | 立即触发高潮，效果与心形菜单对应按钮相同 |
| `/slappy climax` | 让高潮悬浮按钮出现（心形及其射精 / 设置 / 清理 / 排出按钮）；再次输入：收起 |
| `/slappy leash [材质]` | 手里拿一条牵引绳；不带参数时打开选择窗。材质：`steel`、`silver`、`gold`、`rosegold`、`copper`、`black`、`classic`（钢/银/金/玫瑰金/铜/黑/默认） |
| `/slappy leashes` | 打开"谁被拴着"面板 |
| `/slappy balloon` | 把目标（或牵引绳上所有人）变成气球飘在你手上方；对已飘起的目标再次输入：落回地面 |
| `/slappy yank` | 猛拉牵引绳（对着目标，或牵引绳上的第一个人） |
| `/slappy unleash` | 从配对玩家的牵引绳上脱离（30 秒内不会再被拴上） |
| `/slappy hold`（或 `handhold`） | 与目标牵手，再次输入松手。在牵手窗口右键点击名字可选择单手或双手姿势 |
| `/slappy carry` | 抱起目标（配对玩家或 NPC，最多 4 个）；对着已抱的人再用：放下 |
| `/slappy carries` | 打开抱起面板，左键点击名字切换抱姿，右键选择抱姿 |
| `/slappy cpose` | 换姿势：牵引绳姿势、牵手姿势、抱姿的下一种 |
| `/slappy phone` | 手机（自拍 / 后置 / 看自己拿着） |
| `/slappy redress`（或 `dress`） | 把脱衣键脱掉的东西穿回（含局部脱衣） |
| `/slappy dress target`（或 `redress target`） | 请求目标（配对玩家）重新穿好 |
| `/slappy top [部位]` | DPS：你的插入目标的；部位为 `pussy` / `butthole` / `mouth` / `lhand` / `rhand`（或 `阴部` / `后庭` / `口部` / `左手` / `右手`） |
| `/slappy bot [部位]`（或 `bottom`） | DPS：目标的插入你的 |
| `/slappy <部位>` | 只写部位名，等同于 `/slappy top <部位>` |
| `/slappy dps` | 打开完整 DPS 窗口，展开「设置」可进入「部位设置」。集体动作中会打开对应的 DPS 选项卡 |
| `/slappy dps stop` | 停止进行中的 DPS |
| `/slappy dps log [秒数]` | 把 DPS 过程录下来（默认 3 秒），结果进剪贴板与日志文件 |
| `/slappy dps dev` | 打开 DPS 测试工具窗（滴落 / 涌出 / 拉丝 / 测试复制体） |
| `/slappy clean`（或 `clean all`） | 清理周围全部射精痕迹 |
| `/slappy clean me` | 仅清理自己身上的射精痕迹 |
| `/slappy soft` / `/slappy hard` | 即时调节柱体软硬，不锁定状态（仅硬态模型） |
| `/slappy penis 0-100` | 手动设定柱体硬度百分比（0 最软，100 最硬） |
| `/slappy flood [extreme] [pussy\|anus]` | 触发阴部或后庭排出/涌出效果 |
| `/slappy toys on \| off \| stop` | 开启、关闭或紧急停止所有玩具 |
| `/slappy fight` | 邀请目标（配对玩家）打一场 |
| `/slappy fight leave`（或 `fight stop`） | 退出打斗 |
| `/slappy animsync`（或 `sync` / `animationsync`） | 让附近参与 DPS 的角色同时从头播放动画，仅影响本机画面，无需 SimpleHeels |
| `/slappy stop`（或 `letgo` / `let go` / `let go all` / `letgoall`） | 松开一切：手、牵引绳、与任何人的同行，并从别人的牵引绳上脱离 |
| `/slappy debug` | 开关调试日志（反馈 bug 用） |

开发者 / 诊断专用命令（普通使用用不到）：`dev`、`devkey`、`tuning`、`floor`、`freeze`、`timeline`、`capture`、`skeletons`、`emote record`、`face record`、`test floor`、`test gpose`、`test gape`、`test belly`、`test pushout`、`climax test`。

命令别名（完全等价）：`/grabby`、`/slappygrabby`、`/slappyandgrabby`、`/slappy&grabby`。

## 关于翻译

- 已翻译：主窗口、设置窗（通用 / 按键 / 抓取 / 授权 / 脱衣 / DPS / 玩具 / 行走 / 音效 / 统计）、DPS 窗口与测试工具窗、高潮悬浮按钮、牵引绳窗、气球窗、同步与配对授权、
  抱起窗、布娃娃窗、集体动作窗、统计窗、手机、表情手势、打斗、各类同意弹窗、HUD 提示、聊天提示，以及插件列表中的名称与说明。
- 职业名取自客户端语言（中文客户端显示"骑士 / 白魔法师"等）。
- 保持英文：代码注释、`Log.*` 日志、开发者专用窗口与命令、命令参数名。

## 源码与构建

源码在 [`source/`](source)，GPL-3.0。构建需要 .NET 10 SDK 与本机 Dalamud 开发库：

```
set DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev
dotnet build source\GrabbySlappy.csproj -c Release
```

`source/Sounds/`、`source/LeashFiles/`、`source/HeartUi/` 是音效、模型与界面图标资源，构建时嵌入 DLL，仓库可独立构建。

## 致谢

原作者 CandyApple 与上游项目 [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby)。
