# Slappy & Grabby（中文版）

一款 Dalamud 插件。仅限 18+ 用户。

> 本仓库是 [CandyAppleUwU/SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby) 的中文翻译分支（fork），
> 当前版本 **0.1.1933**，与上游版本号保持一致。
> 界面、提示与插件说明已翻译为简体中文；代码注释与开发者专用窗口保持英文。
> 英文原文：[README.en.md](README.en.md)　协议：GPL-3.0（与上游一致）。
> 同步上游与翻译流程：[TRANSLATION.md](TRANSLATION.md)。

## 安装

游戏内输入：`/xlsettings` → **Experimental（实验性功能）** → **Custom Plugin Repositories（自定义插件仓库）**，添加

```
https://raw.githubusercontent.com/MWangLF/SlappyGrabby/main/repo.json
```

保存后刷新仓库，在 `/xlplugins` 里选择 **Slappy & Grabby（中文版）** 或 **Slappy & Grabby（中文版 · UI重做版）** 安装或更新。请勿同时启用。自 UI 版 0.1.1275 起，两版共用普通版的设置、分角色同步码、配对、授权和统计。升级前建议备份两版存档。首次启动 UI 版如提示冲突，请选择要保留的来源。

> 原版中文版内部名称仍为 `GrabbySlappy`，会直接替换/升级你已装的英文原版；UI 重做版内部名称为 `GrabbySlappyUI`。

## 使用

设置窗口：`/slappy`。齿轮按钮里是详细设置：通用（含关闭聊天提示）、按键、授权（默认授权）、抓取（含抓头发）、脱衣（含局部脱衣）、
DPS（含预设 / 晃动 / 音效 / 叫声 / 口交 / 乳交 / 舔穴（阴部或后庭） / 卡点位置 / 高潮 / 射精 / 柱体 / 布娃娃 / 穴预设，并可重置各分区与单项设置）、玩具（Intiface Central / Buttplug）、行走、音效、统计。

- **服务器信息栏**：在「通用」里开启后，右上角显示附近配对玩家数（未连接时显示 ×）。
- **按键条件**：可限定插件按键只在某些职业、某些界面布局（HUD 1–4）、未拔武器时生效。
- **按键**：分「手部 / 身体 / 同行 / DPS / 手机 / 玩具」六组，左右手、滑动手掌、俯身下蹲、亲吻（按住/切换）、目标唇吻（按住/切换）、抱起、牵引绳、DPS 高潮 / 单独高潮 / 定向射精 / 挤奶、自拍镜头瞄准、停止所有玩具都可单独设键。
- **授权**：牵手、牵引绳、抱起、亲吻、脱衣、DPS、触碰，可对所有人设默认值，也可对单个配对单独设。
- 玩法：抓取与拍打、抓头发、晃动、撞击声、叫声、口交（头部起伏与舔穴）、布娃娃（`/slappy dangle`，含漂浮 / 经典 / 软瘫 / 沉重 / 回弹 / 轻微 / 果冻多种风格）、卡点位置（插入时先卡在入口、再挤入）、高潮悬浮按钮与射精/滴落/腹部鼓起、动态柱体物理、局部脱衣、玩具联动、亲吻、拥抱、牵手、抱起、牵引绳、气球、打斗、手机。
- **穴预设**：在「DPS 配置 → 配置穴」里把三个部位的位置存成预设，随时载入；集体动作中可按角色分别设置。
- **气球**：主窗口「娱乐」里的气球按钮或 `/slappy balloon`，把目标（或牵引绳上的所有人）拴在你的牵引绳上飘在手上方，配对玩家也能看到；再按一次落回地面；松手后会飘走。气球窗口可调绳子粗细、点击猛拉与颜色。
- **人形化宠物、坐骑和召唤物**经 Glamourer 等显示为人形时，可以直接牵手、抱起、亲吻和拴牵引绳。免复制规则仅适用于这些对象。牵手雇员等普通 NPC 时，插件默认会生成本地复制体。
- **集体动作增强**：DPS 窗口会列出手部动作、抱起、牵手、牵引绳与气球等动作，可在行内切换方式、调整参数或结束；可按角色分别调整 DPS 设置，支持膝盖下蹲、清理全部液体及退出时恢复。进入/退出集体动作会保留或清理液体。
- **液体系统**：新增喷液与乳汁效果，可在 DPS 设置「液体」页调整位置、粗细、滴落和触发方式；心形按钮新增「喷液 / 喷奶」，抓胸与挤奶按键也支持触发乳汁；配对玩家在 8 米内可见；`/sweep` 表情可以扫掉脚边的精液。
- **抓胸（Grab Tits）与 POV+ 调整**：DPS 的「胸部」菜单新增抓胸模式（循环 / 揉捏 / 揉转 / 拉扯 / 晃动，带独立速度滑块与心形高潮联动）；通用设置新增「POV+ 调整」，第一人称下隐藏自身头部。
- **DPS 预设与检测增强**：DPS 预设保存并还原全部 DPS 设置；「柱体 / 阴部」设置新增「我有柱体 / 我有阴部」手动覆盖开关；身上保留的精液在换装后维持显示；在 `/slappy settings` 与引导页也可直接绑定按键。
- **玩具遥控、贞操锁、表情口水与尾巴交互**：支持手机遥控配对玩家的玩具（`/slappy remote`）及多马达/伸缩器按玩具路由；支持将穿戴装备配置为贞操锁（锁孔射精/滴落与锁内喷液）；面部表情新增 8 种反应风格、吐舌与口水丝（可点选舌尖/嘴唇附着点）；支持抓尾与牵尾拖动（`/slappy tail`）、软态柱体拍弄、3 种新抱姿（正面托举 / 单手托举 / 倒立 69）；主窗与配对列表新增工具栏、单配对静音/右键权限菜单、可拖动按键状态提示（`/slappy move`）及覆盖游戏按键选项。
- **新版设置与主窗布局、待机表情、手势面板与痕迹同步**：设置窗口重做为侧边分组浏览器，支持关键词搜索、星标收藏、仅看已修改项、右侧连接/支持总览、绿色滑动开关与 DPS 设置搜索；主窗口支持编辑分区顺序，同步列表新增「可见配对」分组、整组静音与高度拖动；新增待机表情（`/slappy face`，含日常/更多表情、舌头上下倾角与口水）和手势面板（`/slappy signs`，支持单手/双手/挑逗手势及手柄拖动微调位置）；身上保留的精液痕迹支持同步给配对玩家（含后进场玩家）；新增授权请求提示音、牵引绳移动链声开关与独立音量。
- **手机自拍杆、手势与双人动作扩充、待机表情进阶与垂发物理**：手机新增自拍杆、重做工具条、构图弹窗、变焦条、横竖屏切换与摇杆瞄准，并在主窗口显示「角色」一行（表情 / 手势）；手势窗口新增大量单人手势、双人动作（击掌 / 握手 / 石头剪刀布 / 碰拳 / 拉钩 / 半边比心等，支持演员本地预览与配对权限）及联动表情；待机表情新增 26 种新表情、眼/嘴组合、收藏、分部位混合强度、在情感动作中保持、舌头左右摆动与按名切换；支持歪头垂发物理、Shift 点击服务器信息栏直达设置，以及 GPose / Brio 兼容性改进。
- **手机拍照、画面比例与文字、周围注视及玩具深度扩展**：手机新增拍照功能（点击「拍照」、按住空格键或输入 `/slappy photo`，自动去 UI 拍照并保存至“图片/SlappyGrabby”与剪贴板，带快门音效）、10 种画面比例（全屏 / 16:9 / 3:2 / 4:3 / 5:4 / 1:1 / 9:16 / 2:3 / 3:4 / 4:5）、可拖动高度与位置的画面文字条、让周围角色看向镜头（1–25 米范围，仅本地可见），以及后置滚轮变焦、行走抖动调节、蹲姿与防穿墙改进；玩具「深度」新增口部 / 胸部 / 手部选项，伸缩器支持全行程自适应追踪。
- **RP 道具、手持玩具箱、实时手部预览与群像选人**：新增 RP 道具窗口（`/slappy props`，含威士忌/红酒等饮品与倒酒、香烟/手卷烟/电子烟/打火机及自动抽吸、多种持烟姿势与嘴唇位置调节、烟雾与音效）；DPS 新增手持玩具箱（假阳具 / 双头阳具 / 触手 / 兽形阳具 / 飞机杯 / 按摩棒，支持双色自定义、长粗调节、7 种抽插节奏、深度范围、快捷键与实体玩具联动）；抓取设置新增 3D 实时手部预览与姿势调整高亮预览、独立手肘拖动；手机工具条升级为单钮镜头切换、带搜人/手势/表情的「群像」面板以及带搜索和微调的手势/表情下拉框；待机表情支持导出 `.pose` 文件供 Brio / Anamnesis 载入；遥控玩具支持位置与旋转微调；配对同步码变更时改为显式弹窗确认。
- **快捷栏、动画同步、RP 道具调酒微醺气泡、手搭物体与关联插件**：新增悬浮快捷栏（`/slappy bar`，支持从主窗/手势/道具拖拽添加动作、双行/竖排、缩放与空闲透明度）；新增 Plappy 动画同步（支持逐配对权限与联机 DPS 联动）；RP 道具扩充为 5 标签 14 组道具，支持 10 类饮品配方与分层调制、配料与自定义色板、微醺/醉酒/抽嗨及喝水醒酒效果、悬浮道具气泡、已放下道具滑动/吧台小酌与配对共享；新增手搭物体表面与脚部/膝盖独立摆姿、体型自动适配，以及「其他插件」关联管理页。
- **RP 道具零食/运动/投掷打碎/递交喂食、咖啡因与听觉晕倒、名牌状态与 Honorific 联动**：RP 道具新增「零食」标签（餐食/甜点/分享零食）、清酒、可燃尽烟具与弹丢、运动与游戏（篮球/篮筐/排球/飞镖/飞镖靶）、健身道具、折扇/肥皂泡泡/手枪及 4 区自定义染色；支持道具投掷、传球、玻璃打碎与弹丢（`/slappy throw`、`/slappy drop`）、递交道具/帮点烟/帮倒酒/亲手喂酒与喂烟；新增咖啡因系统（`/slappy caffeine`，含 6 种画面细分效果与手抖抖腿）、醉酒/抽嗨听觉滤镜及过量醉酒自动晕倒起身；新增角色名牌上方状态（`/slappy status`）与 Honorific 统计称号联动，并重构授权规则与手部预览兼容性。
- **授权提示**：授权请求可选择 Dalamud 桌面弹出提示或居中窗口。
- **本地演员**：DPS 窗口侧边的演员面板可生成你的克隆体，或从 MCDF 文件载入外观（需要对应插件支持），支持演员控制、动画复制、注视、偏移及 DPS 场景编排；仅在本地屏幕生效。
- **统计**：分 SFW / NSFW 两页，记录拍打、牵手、牵引绳、亲吻、拥抱、打斗、撞击、吮吸、撸动、脱衣、射精与高潮次数（仅本机统计）。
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
| `/slappy face`（或 `faces`） | 打开待机表情窗口（非 DPS 时保持的表情，支持组合、收藏、吐舌、舌头上下/左右与口水，附近配对玩家可见） |
| `/slappy face <名称>` | 按名称切换待机表情（输入 `none` / `off` / `clear` / `无` 可清除） |
| `/slappy signs`（或 `signs off`） | 打开手势与双人动作面板（单手 / 双手 / 挑逗手势、双人动作，支持拖动位置与角度）；`signs off` 放下手势 |
| `/slappy sign <名称>`（或 `pose` / `emote`） | 按名称做出手势（输入 `none` / `off` / `clear` / `stop` / `无` 可放下） |
| `/slappy props` | 打开 RP 道具窗口（酒吧/咖啡馆/零食/烟具/更多，支持饮品调制、4 区染色、投掷打碎、递交喂食、微醺与咖啡因效果、悬浮气泡与放置共享） |
| `/slappy throw [target]` | 瞄准投掷手中道具（带 `target` 时直接投向目标） |
| `/slappy drop` | 丢下手中拿着的道具 |
| `/slappy caffeine [毫克\|off]` | 设定或清除当前咖啡因含量（一杯咖啡约 100 毫克） |
| `/slappy status` | 打开角色名牌上方状态选择窗（附近配对玩家可见） |
| `/slappy status <名称>` | 按名称设置名牌状态（输入 `none` / `off` / `clear` / `stop` / `无` 可清除） |
| `/slappy bar` | 显示或隐藏悬浮快捷栏 |
| `/slappy bar settings` | 打开快捷栏设置窗口 |
| `/slappy gpose` | 打开 DPS 窗口并展开集体动作设置：选角色、松手、导出姿势 |
| `/slappy group` | 将选中的配对玩家加入或移出射精分组 |
| `/slappy group clear` | 清空自己的射精分组 |
| `/slappy dps climax` | 高潮：在 DPS 中让同场所有人一起高潮，否则仅自己高潮 |
| `/slappy cum aim` | 定向射精：随后点击目标位置 |
| `/slappy cum` | 立即触发自己的高潮 |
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
| `/slappy photo` | 拿出手机时立即拍照（保存至“图片/SlappyGrabby”并复制到剪贴板） |
| `/slappy redress`（或 `dress`） | 把脱衣键脱掉的东西穿回（含局部脱衣） |
| `/slappy dress target`（或 `redress target`） | 请求目标（配对玩家）重新穿好 |
| `/slappy top [部位]` | DPS：你的插入目标的；部位为 `pussy` / `butthole` / `mouth` / `lhand` / `rhand` / `tits`（或 `阴部` / `后庭` / `口部` / `左手` / `右手` / `胸部`） |
| `/slappy bot [部位]`（或 `bottom`） | DPS：目标的插入你的 |
| `/slappy <部位>` | 只写部位名，等同于 `/slappy top <部位>` |
| `/slappy dps` | 打开 DPS 窗口，可同步动画、微调对齐位置和朝向，集体动作中还可指定谁攻谁受 |
| `/slappy dps stop` | 停止进行中的 DPS |
| `/slappy dps log [秒数]` | 把 DPS 过程录下来（默认 3 秒），结果进剪贴板与日志文件 |
| `/slappy dps dev` | 打开 DPS 测试工具窗（滴落 / 涌出 / 拉丝 / 测试复制体） |
| `/slappy clean`（或 `clean all`） | 清理周围全部射精痕迹 |
| `/slappy clean me` | 仅清理自己身上的射精痕迹 |
| `/slappy soft` / `/slappy hard` | 让柱体变软或变硬，不锁定状态（仅硬态模型） |
| `/slappy penis 0-100` | 手动设定柱体硬度百分比（0 最软，100 最硬） |
| `/slappy flood [extreme] [pussy\|anus]` | 触发阴部或后庭排出/涌出效果 |
| `/slappy squirt` | 立即喷液 |
| `/slappy milk` | 立即泌乳 |
| `/slappy fluids stop` | 停止液体效果 |
| `/slappy grabtits`（或 `grab tits`） | 开关抓胸（对着目标，或不选目标对自己使用） |
| `/slappy tail` | 牵着目标的尾巴拖动（配对玩家或 NPC）；再次输入松手 |
| `/slappy remote`（或 `remote stop`） | 打开玩具遥控窗口（遥控目标的玩具或配置自己的玩具）；`remote stop` 停止遥控 |
| `/slappy move` | 拖动屏幕上的按键状态提示框到任意位置 |
| `/slappy toys on \| off \| stop` | 开启、关闭或紧急停止所有玩具 |
| `/slappy fight` | 邀请目标（配对玩家）打一场 |
| `/slappy fight leave`（或 `fight stop`） | 退出打斗 |
| `/slappy animsync`（或 `sync` / `animationsync`） | 让 DPS 中所有人的动画同步（需要 SimpleHeels 才能对齐） |
| `/slappy stop`（或 `letgo` / `let go` / `let go all` / `letgoall`） | 松开一切：手、牵引绳、与任何人的同行，并从别人的牵引绳上脱离 |
| `/slappy debug` | 开关调试日志（反馈 bug 用） |

开发者 / 诊断专用命令（普通使用用不到）：`dev`、`devkey`、`tuning`、`perf`、`floor`、`freeze`、`timeline`、`capture`、`skeletons`、`emote record`、`face record`、`face capture`、`hand demo`、`prop dev`、`prop count`、`prop test`、`test floor`、`test gpose`、`test gape`、`test belly`、`test pushout`、`climax test`、`cumactors`、`sticks`、`bend log [秒数]`。

命令别名（完全等价）：`/grabby`、`/slappygrabby`、`/slappyandgrabby`、`/slappy&grabby`。

## 关于翻译

- 已翻译：主窗口、设置窗（通用 / 按键 / 授权 / 抓取 / 脱衣 / DPS / 玩具 / 行走 / 音效 / 统计）、DPS 窗口与测试工具窗、高潮悬浮按钮、牵引绳窗、气球窗、同步与配对授权、
  抱起窗、布娃娃窗、集体动作窗、统计窗、手机、表情手势、打斗、各类同意弹窗、HUD 提示、聊天提示，以及插件列表中的名称与说明。
- 职业名取自客户端语言（中文客户端显示"骑士 / 白魔法师"等）。
- 保持英文：代码注释、`Log.*` 日志、开发者专用窗口与命令、命令参数名。

## 源码与构建

源码在 [`source/`](source)，GPL-3.0。画面叠加渲染与体型解算使用 [Aftertouch](https://github.com/AdysonLN/Aftertouch) 与 [Ape](https://github.com/link-0402/AnatomyPhysicsPosingEngine) 子模块（克隆时请加 `--recurse-submodules`）。构建需要 .NET 10 SDK 与本机 Dalamud 开发库：

```
set DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev
dotnet build source\GrabbySlappy.csproj -c Release
```

`source/Sounds/`、`source/LeashFiles/`、`source/PropUi/`、`source/HeartUi/` 为嵌入 DLL 的音效、模型与界面图标资源，`source/RpProps/RpProps.zip` 与 `source/Ears/SlappyEars.dll` 随发布包旁路分发，仓库可独立构建。

## 致谢

- 原作者 CandyApple 与上游项目 [SlappyGrabby](https://github.com/CandyAppleUwU/SlappyGrabby)。
- 快门音效：["Camera Shutter, Fast, A.wav"](https://freesound.org/people/InspectorJ/sounds/360329/) by InspectorJ ([www.jshaw.co.uk](https://www.jshaw.co.uk)) of Freesound.org，协议 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)（经剪辑、转单声道与音量调整）。
