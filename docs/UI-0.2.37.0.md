# UI 重做版 0.2.37.0 同步与维护记录

- 日期（UTC+8）：2026-12-30
- 分支：`ui-purple`
- 上游 / 主分支基线：`0.2.36.0`（基于 `main` `0061a6d8`）
- UI 版本号：`0.2.37.0`（四段版本号，与上游及主分支格式保持一致）

## 一、同步主分支 `0.2.36.0` 内容

1. **RP 道具改为按需 / 后台下载**：
   - 移除 62 MB 的 `source/RpProps/RpProps.pack`，改为随包分发轻量 `source/Props/`（`catalog.json`、`props.list`、`smoke.r8`）。
   - 新增 `PropShelf.cs`、`PropFetch.cs`、`PropDownload.cs`、`PropWishes.cs`、`PropPiece.cs`、`FetchBubble.cs`、`FetchMarks.cs`、`OnceAlong.cs`；道具模型由插件从上游 `CandyAppleUwU/SlappyGrabby` 的 `props` Release 按需/后台自动下载，并支持自动接管旧版（`0.2.26.0` 及更早）已解包的本地道具缓存。
   - 嵌入资源同步新增 30 个 `.ogg` 音效与 216 张 `PropUi/*.png` 图标；`Aftertouch`（`602639a3`）与 `Ape`（`1f8bd377`）子模块及 `SlappyEars.dll` 保持不变。
2. **派对道具、坐姿切换与家具替换台球桌**：
   - 同步新增派对与餐饮/户外/浪漫/拍摄类道具（大酒杯、汤锅与餐具、果蔬炸物、雪球/网球、蜡烛、绿幕、气球、手铐等预览/正式道具及 4 区染色 `PartyDyes.cs`、`PartyKinds.cs`、`PartyShapes.cs`、`PartySounds.cs`、`Dining.cs`、`PotBail.cs`、`SoupKitchen.cs`、`Trays.cs`、`Grills.cs`、`Flames.cs`、`Splats.cs`、`Laptops.cs`、`Seats.cs`、`Rides.cs`、`Cuffs.cs`）。
   - 同步牌桌/棋桌与座椅「换个坐姿」（`SitPoses.cs` / `SitPose.cs`、`RpSitPose`）及顶部悬浮操作条 `AroundHud.cs`（解开手铐 / 下来 / 起身 / 换坐姿 / 换位置）。
   - 同步房屋内原有台球桌自动替换（`HouseTables.cs`、`PoolPlace.cs`）、道具靠墙摆放（`OnWalls.cs`、`PlacedProps.cs`）、台球俯视滚轮缩放 + `Shift + 滚轮` 微调瞄准及点击捕获优化。
3. **跟随穿门跨区、小游戏键盘布局与 DPS / Plappy 改进**：
   - 同步 `Trip*.cs` / `HereSaid.cs` / `Sync.cs`（`FollowThroughDoors`）：领路人穿门、切图或使用都市传送网时自动引导跟随者免费前往，并在切图期间维持连接。
   - 同步 `GameKeyboard.cs`（`RpGameKeyboard`：自动 / QWERTY / AZERTY）适配 `Fight.cs`、`RaceKeys.cs` 与 `RaceHud.cs` 键位与提示；赛车「下车」按钮移至右下角，赛道标牌显示距离收紧至 5 米。
   - 同步 DPS 软态柱体自然弯曲度（`PenisSoftBend` / `StateTable` `resting bend`）、YAS 腹部多骨骼隆起支持（`BellyBone.cs`、`Jiggle.cs`）、滴落拉丝锚点测量（`DripAnchor.cs`）。
   - 同步 Plappy 接管避让（`AnimSync.HoldsYou` 抑制 `DpsWindow.AutoOpen()` 与重复高潮心形）与 `HeartSplashes.cs`（`GrabbySlappy.Heart.Splash` 广播 `(cum, squirt)` 强度，受 `AdultOptions.AdultShown` 门控）。
   - 同步「全部停止」与对方切换目标时结束他人亲吻（`InteractionStop.StopAll` 调用 `consents.StopIncomingKisses()`，`KissControls.ReceiveKiss` / `RemoteStates.Restarted` 调用 `consents.EndKiss`）。

## 二、UI 双主题风格保持、回归修复与兼容性保障

1. **双主题风格、设置入口与亮色可读性适配**：
   - 在 `OptionsPages.cs` 补齐 4 项新设置并保持 `SwitchRow` / `Combo` / `Card` 风格：「通用 → 界面与功能」新增「小游戏键盘布局」，「通用 → RP 道具」新增「提前下载道具模型」与「下载进度气泡」，「行走 → 跟随行走」新增「跟随穿门与跨区」（受 `WalkWithPair` 守卫）；并在 `OptionsWindow.cs` 同步「柱体 → 软态设置 → 自然弯曲度」及 DPS 搜索索引。
   - 适配 `FetchMarks.cs` 进度条（`UiTheme.Accent` / `UiTheme.Warning`）、未下载遮罩（白桃粉亮色主题下采用柔和浅色磨砂遮罩而非暗灰黑罩）与下载箭头颜色（`UiTheme.TextMuted`），确保雾紫与白桃粉双主题均清晰可读。
   - `DpsWindow.AutoOpen()` 改为在 `!animationSync.HoldsYou` 时调用 `OpenIfClosed()`，保留 UI 版窗口淡入动效同时遵守 Plappy 接管避让；同步更新 `MainPanel.cs`「全部停止」按钮提示文案。
2. **浮窗主视口隔离、防停靠与发布脚本适配**：
   - 为新增浮窗 `FetchBubble.cs`（`##slappyfetch`）与 `AroundHud.cs`（`##slappyaround`）补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
   - 更新 `.github/publish-ui.py` 包校验规则：允许合法的 `Props/*` 子目录（强制验证 `Props/catalog.json`、`Props/props.list` 存在且拒绝任何 `.prop` 文件与路径穿越），适配按需下载后的发布包结构。
3. **共享存档与 Corruption Exposure v1 兼容**：
   - 在 `Settings.cs` 同步 10 项新配置字段（`RpCuffUp/Out/Apart`、`RpSitPose`、`RpGameKeyboard`、`FetchPropsAhead`、`FetchBubble`、`FetchBubbleAt`、`FollowThroughDoors`、`PenisSoftBend`），保留全部 5 项 UI 专属开关独立存储与无损往返。
   - 严格维持 Corruption Exposure v1 冻结契约（`Corruption.ApiVersion = 2`、`Corruption.ExposureApiVersion = 1`、9 字段 JSON、`kind` 仅限 `layer | creampie | drip-end | clean | reset`）；新增候选（C-13 手铐预览功能）与其余新功能排查结论均已追加至 `docs/Corruption联动候选.md`。

## 三、验证结果

- **构建与内嵌资源**：
  - `GrabbySlappy.csproj`（`0.2.37.0`）Release 构建 0 错误；`GrabbySlappyUI.json` 的 `AssemblyVersion` 为四段 `0.2.37.0`。
  - `GrabbySlappyUI.dll` 已确认内嵌 `GrabbySlappy.Ui.mascots.png`、`GrabbySlappy.Ui.peach_violet.png` 及新版道具图标；`source/bin/Release/Props/` 输出 `catalog.json`、`props.list`、`smoke.r8`（不含任何 `.prop` 文件），`DalamudPackager` 生成包结构为 24 项。
- **离线回归测试（14 套全通过）**：
  - `Alignment`：PASS
  - `Bridge`：25/25 PASS
  - `CarryRotation`：PASS
  - `CorruptionEvents`：13/13 PASS
  - `Counts`：all right
  - `FilesAhead`：all right
  - `Link`：93/93 PASS
  - `SharedConfig`：60/60 PASS
  - `SkinExposure`：42/42 PASS（同步适配 `Shots.cs` 新增的 `PanelFrame` 与 `Pulse` 事件桩）
  - `Startup`：10/10 PASS
  - `WindowMotion`：全数 PASS（拖拽/弹窗/侧边栏/主窗与迷你条过渡/双主题圆形扩散波纹/多帧率隔离）
  - `WireExposure`：11 版本 / 121 组 / 3,993 包 + 115 边界用例 PASS
  - `RoundTrip`：实测 `main/source 0.2.36.0` ↔ `ui-purple 0.2.37.0` **263/263 PASS**，`--simulate-normal` **263/263 PASS**（已补全 `0.2.36.0` 新增全部 10 项配置字段及逐项缺失迁移测试）
  - `ExposureContract`：36/36 PASS + 10 组发送端→接收端引擎场景 PASS
- **本地开发版部署**：
  - 已将旧版 `0.2.26.0` 备份至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild-bak-0.2.26.0\`，清理旧版 `GrabbySlappy.RpProps.pack`，并将 `0.2.37.0` Release 产物（清单、依赖、`Props/` 目录、PDB 及 `GrabbySlappyUI.dll`）部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\`。
  - 当前 Dalamud MCP 返回 `session_not_found`（未连接游戏/卫月会话），未执行自动热重载；进入游戏后启用/重载开发版即可体验。
