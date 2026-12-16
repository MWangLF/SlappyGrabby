# 中文翻译维护说明

本文件记录这个 fork 的翻译方式、同步上游的步骤、校验方法和踩过的坑。
面向的是"以后还要再同步一次上游"的场景。

## 仓库里有什么

| 路径 | 说明 |
| --- | --- |
| `source/` | 上游源码，界面文案已替换为中文；代码注释保持英文 |
| `source/Sounds/`、`source/LeashFiles/` | 音效与模型资源（上游未入库，这里从上游发布包中提取并提交，构建时嵌入 DLL） |
| `README.md` | 中文说明（每次同步后需恢复，见下） |
| `README.en.md` | 上游英文 README 原文 |
| `repo.json` | Dalamud 自定义插件仓库清单（下载地址指向本仓库 Release `latest`） |
| `version.txt` | 版本号，与 `source/GrabbySlappy.csproj`、`repo.json`、zip 清单保持一致 |
| `latest.zip` | 发布包（插件安装器下载的就是它） |
| `TRANSLATION.md` | 本文件 |

版本号**跟随上游，不自增**。上游发新版后同步一次，版本号随之变化。

## 翻译是怎么做的

翻译分两层，二者配合：

1. **映射表**（本地 `zh/*.cs.json`，一个源文件一份）：`英文原文 → 中文`，
   由 `apply.py` 按行套用——只处理"UI 调用行"上的字符串字面量。
   `##id` / `###id` 后缀会原样保留，避免破坏 ImGui 的控件标识。
2. **手工补丁**（本地 `patch_manual*.py`）：处理映射表覆盖不到的情况——
   插值字符串、多行拼接、跨行参数、传给辅助函数的标题、逻辑键、数组里的显示名等。
   每个脚本都是"精确字符串替换 + 命中数断言"，命中数不符会打印 `WARN` 并跳过。

> 这两套脚本放在开发机的工作目录里（与仓库同级），不入库：
> 它们依赖本地路径与上游当时的源码形态，入库反而容易误导。

## 同步上游的步骤

前置：`git`、`gh` 可用；GitHub 认证已配置；需要代理时给 git 加
`-c http.proxy=http://127.0.0.1:7890`。

1. **拉取上游**

   ```
   git remote add upstream https://github.com/CandyAppleUwU/SlappyGrabby.git   # 首次
   git fetch upstream main
   git checkout -B syncXXX upstream/main
   ```

   上游会重写历史（每个版本都是全新的根提交），所以同步不是 merge，
   而是"以上游为基线，重新套用全部翻译"。

2. **恢复嵌入资源**

   以新版本发布包里的 DLL 为准重新提取全部资源，放回 `source/Sounds/`、`source/LeashFiles/`。
   资源偶尔会新增（音效包），旧版可复用但不要漏新版加的。

3. **套用翻译**

   ```
   python -I apply.py                      # 映射表
   python -I patch_manual1.py ... patch_manual32.py   # 按序号全跑，别漏
   python -I fix_holdtgt.py
   python -I reward_knot.py
   python -I rename_knot2.py
   ```

   漏跑任何一个，对应文案都会退回英文——这是最容易出错的一步。

4. **版本与清单**

   ```
   echo 0.1.xxx > version.txt              # 三段，与上游一致
   python -I patch_csproj.py               # 写回名称/作者/版本等清单字段（上游每次都会重置）
   python -I patch_repo.py                 # 中文名称、简介、下载地址
   ```

5. **恢复 README**

   `git checkout` 会把 `README.md` 覆盖成上游英文版。从上一个中文提交取回再改版本号：

   ```
   git show <上一个中文提交>:README.md > README.md
   git show upstream/main:README.md > README.en.md
   ```

6. **构建与打包**

   需要 .NET 10 SDK 与本机 Dalamud 开发库（`DALAMUD_HOME` 指向 `Hooks/dev`）：

   ```
   set DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev
   dotnet build source\GrabbySlappy.csproj -c Release
   ```

   然后打 `latest.zip`（`GrabbySlappy.dll` / `.pdb` / `.deps.json` / 清单 / NAudio 三个 dll / NVorbis）。

   **注意**：打包时要把 zip 内清单的 `AssemblyVersion` 强制写成三段（如 `0.1.957`）。
   Dalamud 会逐字符比对 zip 清单与 `repo.json` 的版本，写成四段（`0.1.957.0`）会报
   `Distributed plugin version does not match repo version`。

7. **推送**

   ```
   git add -A && git commit -m "同步上游 x.y.z（...）"
   git push --force-with-lease origin main
   ```

   push 到 `main` 会触发 `.github/workflows/publish.yml`：把 `latest.zip` 发成 `latest` Release、
   按 `version.txt` 更新 `repo.json` 的版本与下载地址。

## 校验清单

每次同步后至少做这几项：

- **翻译残留**：扫描 UI 字符串里仍是英文的部分。要覆盖
  `ImGui.*`、`Say(...)`、`Tip(...)`、`CardTitle`、`NowRow`、`Tile`、`SectionBar`、`LitHeader`、
  `BigText`、`Heading`、`Body`、`KeyRow` 等调用，并同时检查带 `##id` 的标签和数组里的显示名。
- **资源一致**：把自己构建的 DLL 里的嵌入资源提取出来，与上游 DLL 的资源逐个比对名称与 sha256。
- **版本三处一致**：`version.txt` = `repo.json` = zip 内清单。
- **发布资产**：从 Release 下载 `latest.zip`，确认清单版本、文件列表、sha256 与本地一致。

## 已知的坑

按"血泪程度"排序：

1. **版本号必须三段且三处一致**：打包器默认写四段，必须在打包时改写。
2. **嵌入资源有 4 字节长度前缀**：从 .NET DLL 提取资源时，offset 处先是长度再是数据；
   直接按"下一个 offset − 当前 offset"截取会让音效失去 `RIFF` 头、模型被 Penumbra 拒绝
   （表现为"没有 Penumbra 来显示牵引绳"）。
3. **README 每次同步都会被覆盖**：从上一个中文提交取回，不要重写。
4. **窗口标题的构造函数变了**：新版是 `base(plugin, "标题###id", flags)`，
   补丁按**裸标题字符串**匹配比匹配 `base(...)` 稳。
5. **聊天文案自带前缀**：字符串里就有 `"[Slappy & Grabby] "`，
   按 `"原文"` 匹配会全部 `WARN`，要按 `[Slappy & Grabby] 原文` 匹配。
6. **`ConsentTip("Hands")` 传的是字典键**，不是显示文字。翻译这些参数会让授权提示静默失效；
   要翻译的是 `consentTips` 字典里的**值**。
7. **DPS 页折叠卡的标题走 `LitHeader(...)`**，不是 `ImGui.CollapsingHeader(...)`；
   按后者匹配会全部失效。
8. **状态字符串参与逻辑比较**：同步状态（`已连接` / `连接中...` / `关闭`）在多处被比较，
   改词必须同步改比较处，否则已连接也显示成"未连接"。
9. **身体部位名在 `Physics.cs` 的 `ZoneDef` 里**（`左臀`、`阴茎`…），会显示在主界面状态行。
10. **`DpsNames` 要覆盖全部部位**：0.1.957 起手部也是 DPS 部位（索引 3、4），
    数组必须补齐，否则手部 DPS 会索引越界。
11. **短标签容易漏**：`Left / right`、`Up / down` 这种只有一两个英文单词、没有整句的标签，
    会被"至少两个英文单词 / 长度超过 N"之类的启发式扫描跳过（DPS 起点的三个滑块就这样漏过几版）。
    扫描时要单独看带 `##id` 的短标签。
12. **补丁脚本替换整条字符串时，结尾引号要对齐**：旧串如果含结尾的 `"`，新串也必须含，
    否则生成的 C# 字符串会失去结尾引号（`DpsPresets.cs` 的聊天提示因此编译失败过两次）。
13. **只用于量宽度的字符串也要跟着改**：`Text("TOP")`、`Text("DPS (18+)")`、`CalcTextSize("butthole")`
    这类字符串不显示，但决定窗口/胶囊的宽度；显示文案翻译了、它们没翻，布局就会算错。
14. **新文件也会比较状态字符串**：`ServerInfoBar.cs` 里 `sync.Status != "Connected"` 必须和 `Sync.cs` 的
    「已连接」一起改，否则服务器信息栏永远显示 ×。
15. **不在 UI 调用行上的显示字符串**（赋给 `Status` 字段、常量、数组初值）不会被 `apply.py` 扫到：
    `ToyLink.cs` 的连接状态、`TestClone.cs` 的站位名、`SyncEndpoint.InvalidServer`、`StatsWindow` 的统计行
    都属于这种，必须靠手工补丁（0.1.1214 起在 `patch_manual31.py` 里）。改 `StatsWindow` 的 `"Climax"` 行名时
    记得同步改 `row.What == "Climax"` 的比较。
16. **同一句英文可能在不同文件里有不同译法**：用整份源码做对照生成译表时，出现多个译法的条目（`Hands`、`Cum`、
    `Penis`、`Off` 等）要按上下文单独确认，不能全局替换。
17. **显示名被拿来当查找键**：`Dangle.cs` 的 `LooseStyles` 名字会显示在风格下拉框里，但 `Balloon.cs` 里
    原来用 `s.Name == "Floaty"` 找漂浮风格——名字翻译后就会找不到。0.1.1251 起改成按固定索引 0 取。
    以后看到 `Name == "..."`、`== "..."` 比较又恰好是展示用的字符串，先改成按索引或独立 Key。
18. **气球 / 布娃娃的新文案**在 `patch_manual32.py`；`LeashWindow.cs` 里同一行先后被旧补丁改了一半时，
    注意按当前实际内容匹配（0.1.1251 的提示行就是先被旧补丁翻了前半句）。

## 术语约定

| 英文 | 中文 |
| --- | --- |
| Knot | 卡点位置（实验性；插入时卡在入口再挤入） |
| Dangle / Loose Limbs | 布娃娃 |
| Leash | 牵引绳 |
| Pair | 配对（玩家） |
| GPose | 集体动作 |
| Duty | 副本 |
| Grab / Slap | 抓取 / 拍打 |
| Carry | 抱起 |
| Undress / Redress | 脱衣 / 穿回 |
| Consent | 授权 |
| Balloon | 气球 |
| Loose limb styles | 漂浮 / 经典 / 软瘫 / 沉重 / 回弹 / 轻微 / 果冻 |
| DPS | 保留英文 |

保持英文的部分：`Discord` / `Ko-Fi` 品牌名、`SFW` / `NSFW (18+)`、斜杠命令名与参数、
开发者专用窗口与命令、`Log.*` 日志。

## 同步记录

| 上游版本 | 中文版 | 说明 |
| --- | --- | --- |
| 0.1.718 | 0.1.719 | 首次翻译；修复嵌入资源 4 字节前缀 |
| 0.1.721 | 0.1.721 | 补全授权页与亲吻授权；版本号改为跟随上游 |
| 0.1.745 | 0.1.745 | 按键条件、俯身下蹲、滑动手掌 |
| 0.1.793 | 0.1.793 | 晃动、撞击声、叫声、布娃娃、插入阻碍 |
| 0.1.802 | 0.1.802 | 目标唇吻键、统计重置确认、自动拒绝 |
| 0.1.811 | 0.1.811 | 晃动风格选择器 |
| 0.1.877 | 0.1.877 | 集体动作窗口、牵手窗口、口交设置、口含音效 |
| 0.1.915 | 0.1.915 | 新版主界面、首次引导、统计/缩放窗口、表情系统、DPS 对齐 |
| 0.1.919 | 0.1.919 | 武器跟随松软肢体（无新增文案） |
| 0.1.934 | 0.1.934 | 拥抱、摸宠物、脱衣内衣层、Ko-Fi |
| 0.1.957 | 0.1.957 | 手部 DPS、自动对齐、新统计项 |
| 0.1.963 | 0.1.963 | DPS 预设（保存 / 载入 / 删除）、双手可同时撸动、集体动作中的手部 DPS |
| 0.1.965 | 0.1.965 | 配对玩家撸动手的同步与握持倾角、撸动时柱体不再受布娃娃影响（无新增文案） |
| 0.1.967 | 0.1.967 | 配对玩家的撸动改为本地逐帧运行（更顺滑）、撸动不再被对方的拉扯固定、相关表情与叫声（无新增文案） |
| 0.1.994 | 0.1.994 | 主窗口紧凑布局与右键按键弹窗、服务器信息栏、音效分类开关、首次引导音效页、测试柱体 |
| 0.1.1035 | 0.1.1035 | 新版 DPS 窗口、测试玩具（含手部）、布娃娃头部/手/手指/脚/尾巴与 NPC 开关、配对搜索、/slappy on/off |
| 0.1.1190 | 0.1.1190 | 玩具联动（Intiface Central / Buttplug）、高潮悬浮心形 UI、射精/滴落/腹部鼓起/保持张开、动态柱体软硬物理与顶端拾取、局部脱衣、GPose 独立 DPS 配置、DPS 速度滑块、指交支持、自拍瞄准与亲吻切换模式 |
| 0.1.1214 | 0.1.1214 | 口交 DPS（头部起伏 / 舔穴）、抓头发、配置穴与穴预设、统计窗 SFW/NSFW 分页、清晰字体（缩放后中文不糊）、配对同步柱体顶端与排出、按住标题折叠卡片、手部按钮 L/R 合并 |
| 0.1.1251 | 0.1.1251 | 气球（/slappy balloon，飘在手上方、牵引绳同步、气球窗口）、布娃娃 7 种晃动风格、画成人形的宠物可抱可牵、集体动作增强（窗口加宽/深度条/分角色高潮排出/清理全部液体/速度滑块/弯腰够到/自动打开）、PvP 大厅可用、DPS 链速度与高潮同步、模型重绘后 DPS 链重置 |
| 0.1.1273 | 0.1.1273 | 新增抱姿、牵手姿势及右键菜单，新增 5 种男性声线 |
| 0.1.1287 | 0.1.1287 | 配置穴支持透明度与测试玩具，新增显示精液、始终保持柔软、对齐微调和同步动画，修复 DPS 结束后动画速度未恢复 |
| 0.1.1297 | 0.1.1297 | 嘴唇定位、目标唇吻右键设置、抱姿旋转、统计页、保持布娃娃、软态摆动及偏移、空槽染色、/slappy cum |
| 0.1.1356 | 0.1.1356 | 乳交、定向射精和分组、全部清理、飞溅形状、自动适配粗细、DPS 速度上限 400% |
