# UI 重做版 0.2.26.0 同步与维护记录

- 日期（UTC+8）：2026-12-30
- 分支：`ui-purple`
- 上游 / 主分支基线：`0.2.25.0`（基于 `main` `880178f1`，含 `ef5b0f99` 汉化补齐与赛车大字中文回退渲染）
- UI 版本号：`0.2.26.0`（四段版本号，与上游及主分支格式保持一致）

## 一、同步主分支 `0.2.25.0` 内容

1. **子模块与资源同步**：
   - `Ape` 子模块升级至 `1f8bd377b44612927503c0acf5813c11b592128d`（`GlideStance`：滚轮下蹲/跪姿时臀部、膝盖与双脚平滑过渡）。
   - 同步 `source/RpProps/RpProps.pack`（移除赛道模型中不可见的卡丁车与驾驶员，体积缩减约 1/7）。
2. **小游戏中心模块化重构与功能增强**：
   - 同步主分支将原 `GamesFrame` / `GamesHold` / `GameMenus` / `RpCards*` / `RpBoards*` / `RpPool*` / `RpRaces*` / `RpFireworks` / `RpSparks` / `RpWheel` 拆分重构为 `GameHub`、`FitWindow`、`GameWindowTools`、`Owed` / `OwedWindow`、`Card*`、`Board*`、`Pool*`、`Race*`、`Fire*` / `Sparks`、`Table*`、`BallKeys` 等模块。
   - 牌桌（德州扑克 / 21 点 / 轮盘）新增中场休息（保留座位与筹码）、大冒险彩头（支持无金币局）、牌桌节奏、21 点投降与保险、对局中随时修改规则、按桌分记账目（`CardOwe.Table`），以及牌桌/棋盘最高 2 倍缩放与落座适配。
   - 8 球台球新增近距旁观实时球杆与滚球同步；统一小游戏 HUD / 窗口缩放与右键重置位置菜单；同步赛车大字中文回退渲染与烟花着色器后台预编译。
3. **底层动作、镜头、稳定性和汉化补齐**：
   - 同步 `StillCamera.cs` / `LentSetting.cs` / `StandardMovement.cs` / `Walker.cs`（`Settings.CameraFollowWas` 牵手/跟随/小游戏/手机/打斗期间自动镜头回正恢复）、`BorrowedCamera.cs` / `PovHead.cs`（过场与第一人称头部恢复）、`RpBurning.cs` / `BoxedGlass.cs`、`Overlay.cs` / `OverlayGate.cs` / `CrashNote.cs`（崩溃保护提示）及多处操作诊断日志（`Climax`、`Grabbing`、`Kiss`、`PairPermissions`、`QuickBar`、`RemoteStates`）。
   - 同步 `ef5b0f99` 与 `880178f1` 补齐的全部汉化细节。

## 二、UI 双主题风格保持、回归修复与兼容性保障

1. **双主题风格与亮色主题可读性适配**：
   - `FitWindow` 继承 `CharacterListWindow : ZoomWindow`，全部新小游戏菜单窗自动套用雾紫 / 白桃粉双主题；`GamesWindow` 保持 `UiTheme.DrawBevelBox` 卡片风格与 `UiTheme.Text / Highlight / TextMuted` 语义色。
   - 修复 `RaceMenuWindow` 比赛成绩榜（当前行高亮、名次、玩家名、用时）与选车圆环边框在白桃粉亮色主题下的对比度。
   - 修复 `FireMenuWindow` 烟花配色选中边框（`UiTheme.BorderActive`）及 `HandPreviewNative` / `MainPanel` 渲染崩溃提示文字（`UiTheme.Warning`）在亮色主题下的可读性。
2. **浮窗主视口隔离与防停靠**：
   - 为重构后的 `CardHud`、`BoardHud`、`PoolHud`、`RaceHud`、`FightDraw`、`PhoneBarParts` 与 `PropHandles` 统一补齐 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
3. **共享存档与 Corruption Exposure v1 兼容**：
   - 在 `SharedStartup.cs` 为 `Plugin.CardOwe` 同步新增 `Table` 字段，在 `Settings.cs` 同步 `CameraFollowWas`、`RpCardSize`、`RpBoardSize`、`RpCardSecs`、`RpCardPace`、`RpCardPlays`、`RpCardDares`、`RpJackSurrender`、`RpJackInsure`，并保持 `SharedConfigStore` 无损往返与独立 UI 开关隔离。
   - 严格维持 Corruption Exposure v1 冻结契约（`Corruption.ApiVersion = 2`、`Corruption.ExposureApiVersion = 1`、9 字段 JSON、`kind` 仅限 `layer | creampie | drip-end | clean | reset`）与 `PairFluidsAllowed` 外射守卫；排查结论已追加至 `docs/Corruption联动候选.md`。
   - 同步保留 `RpTold.cs` 的 UTF-8 字节计数保护与 `Frames.cs` / `Unload.cs` 的双主题波纹、动态小猫及覆盖层清理。

## 三、验证结果

- **构建与内嵌资源**：
  - `GrabbySlappy.csproj`（`0.2.26.0`）Release 构建 0 错误；`GrabbySlappyUI.json` 的 `AssemblyVersion` 为四段 `0.2.26.0`。
  - `GrabbySlappyUI.dll` 已确认内嵌 `GrabbySlappy.Ui.mascots.png` 与 `GrabbySlappy.Ui.peach_violet.png` 动态小猫资源；`GrabbySlappy.RpProps.pack` 已同步为新版（62,317,768 字节）。
- **离线回归测试（14 套全通过）**：
  - `Alignment`：PASS
  - `Bridge`：25/25 PASS
  - `CarryRotation`：PASS（同步适配 `RemoteHands.cs` 拆分边界）
  - `CorruptionEvents`：13/13 PASS
  - `Counts`：all right
  - `FilesAhead`：all right（同步 `RpPacked.cs` → `PackedProps.cs`）
  - `Link`：93/93 PASS
  - `SharedConfig`：60/60 PASS
  - `SkinExposure`：42/42 PASS（同步适配 `Climax.cs` 日志调用桩）
  - `Startup`：10/10 PASS
  - `WindowMotion`：全数 PASS（拖拽/弹窗/侧边栏/主窗与迷你条过渡/双主题圆形扩散波纹/多帧率隔离）
  - `WireExposure`：11 版本 / 121 组 / 3,993 包 + 115 边界用例 PASS（同步适配 `RefusedBy.cs` 独立文件）
  - `RoundTrip`：实测 `main/source 0.2.25.0` ↔ `ui-purple 0.2.26.0` **253/253 PASS**，`--simulate-normal` **253/253 PASS**（已补全 `0.2.25.0` 新增 9 项配置字段及 `CardOwe.Table` 覆盖）
  - `ExposureContract`：36/36 PASS + 10 组发送端→接收端引擎场景 PASS
- **本地开发版部署**：
  - 已将旧版备份至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild-bak-0.2.14.0\`，并将 `0.2.26.0` Release 产物（清单、依赖、`GrabbySlappy.RpProps.pack`、PDB 及 `GrabbySlappyUI.dll`）部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\`。
  - 当前 Dalamud MCP 返回 `session_not_found`（未连接游戏/卫月会话），未执行自动热重载；进入游戏后开启/重载开发版即可体验。
