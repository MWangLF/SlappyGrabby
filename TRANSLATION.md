# 中文翻译维护说明

本文件记录这个 fork 的翻译方式、同步上游的步骤、校验方法和踩过的坑。
面向的是"以后还要再同步一次上游"的场景。

## UI 重做版发布

`ui-purple` 和 `main` 各自维护根目录 `latest.zip`，分别更新 `ui-purple` 和 `latest` 两个 Release。每个发布页只保留一个 `latest.zip`，旧包从对应分支的 Git 历史取回。

1. 在 `refs/heads/ui-purple` 工作树中准备 `GrabbySlappyUI` 的 Release 构建。确认项目、`version.txt`、包内清单和 `repo.json` 中 UI 正式及测试版本一致，统一为新的四段版本号（与上游及主分支格式一致）。更新 UI 的 `LastUpdate`、三个 `releases/download/ui-purple/latest.zip?v=<版本号>` 链接和 `.github/ui-release.md`。
2. 仅在发布正式版时替换根目录 `latest.zip`。正常推送 `HEAD:refs/heads/ui-purple` 后，GitHub Actions 校验包和分支，滚动替换同一发布页的附件，核对 SHA-256，再更新 `main/repo.json` 中的 UI 条目。只改源码不会发布。
3. 核对公开仓库索引及两个正式下载地址，确保普通版 `GrabbySlappy` 与 UI 版 `GrabbySlappyUI` 没有混用。同步主线功能时保留 UI 分支的发布脚本和工作流。

发布前按 `InternalName` 定位 UI 条目，并核对项目、包内清单和索引的 `IconUrl`。发布后分别检查 `refs/heads/ui-purple` 和 `refs/tags/ui-purple`。分支与标签同名，引用时使用完整路径。旧包按发布提交取回，带版本参数的滚动地址仍会返回当前附件。

- 历次上游同步中记录的后续 Corruption 联动候选统一汇总于 [docs/Corruption联动候选.md](docs/Corruption联动候选.md)，后续同步新增候选也统一追加到该文档。
- 已规划待实现的 UI 功能待办记录于 [docs/待办事项.md](docs/待办事项.md)。

### UI 版发布记录

| 日期（UTC+8） | UI 版本 | 上游基线 | 源码与安装包 | 主分支索引 | 维护记录 |
| --- | --- | --- | --- | --- | --- |
| 2026-12-16 | 0.1.1298 | 0.1.1297 | [a60dae3](https://github.com/MWangLF/SlappyGrabby/commit/a60dae37226aee90a6691a8f3c7d0664cb9fdad7) | [c436334](https://github.com/MWangLF/SlappyGrabby/commit/c43633442fef6c0c3368aa0c2a388184c63eac9b) | [圆形换色、猫咪动画、前景菜单修复、兼容与回归验证](docs/UI-0.1.1298.md) |
| 2026-12-16 | 0.1.1357 | 0.1.1356 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1356、侧边磨砂标签、主页淡入淡出及联动兼容加固](docs/UI-0.1.1357.md) |
| 2026-12-17 | 0.1.1386 | 0.1.1385 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1385（DPS 音效/后庭/自慰高潮/实时速度）并保留既有兼容](docs/UI-0.1.1386.md) |
| 2026-12-17 | 0.1.1439 | 0.1.1438 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1438（本地演员/GPose 场景动作/对齐/重置）、重做演员侧边栏并修复国服演员识别](docs/UI-0.1.1439.md) |
| 2026-12-18 | 0.1.1465 | 0.1.1464 | [4320f82](https://github.com/MWangLF/SlappyGrabby/commit/4320f82) | [a4b5d57](https://github.com/MWangLF/SlappyGrabby/commit/a4b5d57) | [同步主线 0.1.1464（液体系统/通用授权提示/打扫表情/速度同步与单项重置扩展）、统一文字对齐与多悬浮窗过渡动画并记录后续 Corr 候选](docs/UI-0.1.1465.md) |
| 2026-12-18 | 0.1.1466 | 0.1.1464 | [22393c7](https://github.com/MWangLF/SlappyGrabby/commit/22393c7) | [9457b5f](https://github.com/MWangLF/SlappyGrabby/commit/9457b5f) | [修复子窗口展开/收回卫月毛玻璃模糊残影与换色波纹失效，补全多视口/副屏坐标、防停靠与样式隔离防护](docs/UI-0.1.1466.md) |
| 2026-12-19 | 0.1.1467 | 0.1.1464 | [393fdc5](https://github.com/MWangLF/SlappyGrabby/commit/393fdc5) | [164312b](https://github.com/MWangLF/SlappyGrabby/commit/164312b) | [修复心形面板二级按钮展开时顶部裁切、提前收回与药丸标签重叠问题](docs/UI-0.1.1467.md) |
| 2026-12-19 | 0.1.1515 | 0.1.1514 | [c26d414](https://github.com/MWangLF/SlappyGrabby/commit/c26d414) | [d262900](https://github.com/MWangLF/SlappyGrabby/commit/d262900) | [同步主线 0.1.1514（抓胸/挤奶/POV+ 等）、修复镜头外抓胸、DPS 二级菜单与全页面垂直对齐](docs/UI-0.1.1515.md) |
| 2026-12-19 | 0.1.1520 | 0.1.1519 | [1d02879](https://github.com/MWangLF/SlappyGrabby/commit/1d02879) | [921a80f](https://github.com/MWangLF/SlappyGrabby/commit/921a80f) | [同步主线 0.1.1519（换装保留精液/我有柱体与阴部开关/完整 DPS 预设/胸骨泌乳方向与登出防崩）](docs/UI-0.1.1520.md) |
| 2026-12-20 | 0.1.1607 | 0.1.1606 | [25f3a75](https://github.com/MWangLF/SlappyGrabby/commit/25f3a75) | [97f9981](https://github.com/MWangLF/SlappyGrabby/commit/97f9981) | [同步主线 0.1.1606（玩具遥控与路由/贞操锁与锁内喷液/反应表情吐舌口水丝/牵尾拖动/软态拍弄/3 种新抱姿/单配对静音与右键菜单）](docs/UI-0.1.1607.md) |
| 2026-12-21 | 0.1.1611 | 0.1.1610 | [c18f0af](https://github.com/MWangLF/SlappyGrabby/commit/c18f0af) | [97debbd](https://github.com/MWangLF/SlappyGrabby/commit/97debbd) | [同步主线 0.1.1610（修复 5 组同步键名冲突/直连暂存重放与防重放加固/关闭 DPS 同步外观/液体回退恢复/双手抓取自身手臂）](docs/UI-0.1.1611.md) |
| 2026-12-21 | 0.1.1661 | 0.1.1660 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1660（身上保留精液跨端同步/待机表情与舌头上下倾角/手势面板与 3D 拖动编辑/可见配对与整组静音/69 双向口交/授权提示音与牵引绳链声细化）](docs/UI-0.1.1661.md) |
| 2026-12-22 | 0.1.1717 | 0.1.1716 | [555dede](https://github.com/MWangLF/SlappyGrabby/commit/555dede) | [de3a9b6](https://github.com/MWangLF/SlappyGrabby/commit/de3a9b6) | [同步主线 0.1.1716（手机自拍杆与新版构图/变焦/横竖屏/摇杆瞄准、25 种新单人手势与双人动作、待机表情眼嘴组合/收藏/分部位强度/情感动作保持/舌头左右摆动、歪头垂发物理、Customize+ 渲染顺序与 GPose/Brio 兼容）](docs/UI-0.1.1717.md) |
| 2026-12-23 | 0.1.1747 | 0.1.1746 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1746（手机拍照快门/10 种画面比例/画面文字条/周围角色看向镜头/后置变焦抖动蹲姿防穿墙、玩具口/胸/手深度与伸缩器全行程自适应、他人发起 DPS 对齐微调、留精多色公平分配与清理防复现）](docs/UI-0.1.1747.md) |
| 2026-12-23 | 0.1.1825 | 0.1.1824 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1824（RP 道具与 Aftertouch 渲染、DPS 手持玩具箱与按摩棒通道、3D 实时手部预览与独立手肘拖动、手机群像面板与快捷下拉框、待机表情导出 .pose、遥控玩具微调、同步码变更确认与 SharedConfigStore AutoPairPref.Uid 兼容修复）](docs/UI-0.1.1825.md) |
| 2026-12-25 | 0.1.1886 | 0.1.1885 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1885（悬浮快捷栏、Plappy 双人动画同步与 Live DPS IPC、APE 体型测量与表面命中、RP 道具 5 标签调酒/微醺/气泡与外置 RpProps.zip、手搭物体与脚部 3D 句柄、关联插件页、known_codes/stats 共享分拆与异步写队列）](docs/UI-0.1.1886.md) |
| 2026-12-26 | 0.1.1887 | 0.1.1885 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [代码审查问题全量修复（卸载刷盘、APE 落点 Exposure 部位与法线、过渡判空、旧 UI 迁移与 known_codes、AnimSync 换码隔离、GPose 高潮防广播、侧栏停靠与右键绑定录制、UTF-8 预算与落盘防覆盖）](docs/UI-0.1.1887.md) |
| 2026-12-28 | 0.1.1934 | 0.1.1933 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.1.1933（RP 道具零食与运动/投掷打碎/递交喂食/咖啡因与听觉晕倒/名牌状态/Honorific 联动/授权重构）并保持双主题与兼容](docs/UI-0.1.1934.md) |
| 2026-12-29 | 0.2.14.0 | 0.2.13.0 | [ui-purple](https://github.com/MWangLF/SlappyGrabby/commits/refs/heads/ui-purple) | [main/repo.json](https://github.com/MWangLF/SlappyGrabby/blob/main/repo.json) | [同步主线 0.2.13.0（小游戏中心/烟花/演员预设/18+显隐/投掷液体权限/空闲手/诊断日志）并修复双主题与同步页回归](docs/UI-0.2.14.0.md) |

下文的主线同步、版本和推送步骤仅适用于普通中文版。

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
   python -I patch_manual1.py ... patch_manual30.py   # 按序号全跑，别漏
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
