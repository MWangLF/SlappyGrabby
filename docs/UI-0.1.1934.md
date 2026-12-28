# UI 重做版 0.1.1934 同步与维护记录

- 日期（UTC+8）：2026-12-28
- 分支：`ui-purple`
- 上游基线：`0.1.1933`（基于 `main` `b3e8cc4`，从 `0.1.1885` 增量同步至 UI 版 `0.1.1887` `0e8186b`）
- UI 版本号：`0.1.1934`

## 一、同步上游 `0.1.1933` 内容

1. **子模块与资源同步**：
   - `Aftertouch` 子模块升级至 `ca58f0ca55a2979931496d0cec24e123eebe77f5`（新增咖啡因渲染效果）。
   - 新增原生醉酒/抽嗨听觉滤镜旁路依赖 `source/Ears/SlappyEars.dll`（连同源码与构建脚本），在 `source/GrabbySlappy.csproj` 中配置 `CopyToOutputDirectory=PreserveNewest` 并随发布包分发。
   - 同步 `source/RpProps/RpProps.zip`、`source/LeashFiles/skl_m8146b0001_one.sklb`、`source/Sounds/*` 与 `source/PropUi/*` 图标资源（新增与替换 269 项，清理旧资源 78 项）。
2. **源码同步与功能合入**：
   - 合入全部 69 个新增 `.cs`、61 个无差异修改 `.cs`、22 个三方合并 `.cs` 与 9 个手工合并文件。
   - 新增 RP 道具零食/清酒/运动游戏/健身/折扇/泡泡/手枪/4 区染色/可燃尽烟具与弹丢、投掷打碎（`/slappy throw`、`/slappy drop`）、递交/帮点烟/帮倒酒/亲手喂食喂烟、咖啡因系统（`/slappy caffeine`）、原生听觉滤镜、醉酒自动晕倒与起身气泡、名牌状态（`/slappy status`）、Honorific 统计称号联动、`AutoPairPref.Own` 位掩码与 `LewdOk` 授权重构、`ElbowHandle` 与 `UiTidy` 改进。

## 二、UI 双主题适配与兼容性保障

1. **双主题与多视口/防停靠隔离**：
   - 完整保留雾紫/白桃粉双主题、B 布局主窗、C 迷你条、侧边停靠标签与顶部图标分组设置。
   - `HonorificTitle.cs` 的设置区改写为 `UiTheme` 控件（分段切换、圆角开关、滑块、配色与预览），接入 `OptionsPages.Stats()` 与 `OptionsWindow.cs`，并在 `PluginLinks.cs` / `StatsWindow.cs` 同步中文指引。
   - `RpWindow.cs` 适配 4 槽位手部栏（左/右/嘴/穿戴）、调制饮品、咖啡因症状/设置、零食/运动/手枪/染色等 `ChoiceTile` 与 `UiTheme.SoftButton`。
   - `CharacterStatus.cs`、`RpOutBubble.cs`、`RpSharing.cs`、`RpPropCount.cs`、`RpBreaking.cs`、`RpFeed.cs`、`RpJittery.cs`、`RpTossing.cs` 全部适配双主题控件，独立浮窗统一补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
   - `PanelWindow.cs` 与 `SettingsWindow.cs` 补齐 `StatusWindow` 最小化标签与主界面快捷瓷砖。
2. **共享存档、权限与联动边界**：
   - `Sync.cs`、`AutoPair.cs`、`CodeTrust.cs`、`CumGroup.cs`、`RemoteHands.cs`、`Plugin.cs` 完整合入 `Own`/`LewdOk` 权限追踪、`AutoPrefsFollow()`（保留 `blocked`/`pendingConflict` 守卫）、`Utf8Bytes` 精确字节预算与 `cumAims`/`KeepOnce` 清理。
   - `SharedConfigStore.Json.cs` 在 `ValidatePairs` 补齐 `Own` 整型校验。
   - 严格保持 `main` 工作树零改动及 Corruption Exposure v1 冻结契约；在 `docs/Corruption联动候选.md` 追加 C-11（醉酒晕倒）、C-12（喂酒喂烟/咖啡因）候选及 `0.1.1933` 排查归档，未自行启用新联动。

## 三、验证结果

- **构建与文档**：
  - `GrabbySlappy.csproj`（`0.1.1934`）Release 构建 0 错误通过（含 `GrabbySlappyUI.dll`、`SlappyEars.dll`、`GrabbySlappy.RpProps.zip`、`Aftertouch*.dll`、`Ape*.dll`）。
  - `README.md` 与 `docs/Corruption联动候选.md` 已同步更新至 `0.1.1934`。
- **全量离线回归**：
  - 全部 14 套离线回归测试与 `RoundTrip --simulate-normal` 全数通过：`RoundTrip`（231/231，新增 `0.1.1933` 字段与 `HonorificStat`）、`SharedConfig`（60/60，新增 `Own`/`LewdOk` 非法类型用例）、`WireExposure`（11 版本 / 121 组 / 3993 包 + 115 边界用例，新增 `StatusState`/`PassOutState`）、`SkinExposure`（42/42）、`ExposureContract`（36/36 + 10）、`CorruptionEvents`（13/13）、`Link`（91）、`WindowMotion`、`Alignment`、`Bridge`（25）、`CarryRotation`、`Counts`、`FilesAhead`、`Startup`（10/10）。
