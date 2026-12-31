# UI 重做版 0.2.50.0 维护记录

- **日期**：2026-12-31
- **分支**：`ui-purple`（版本 `0.2.37.1` → `0.2.50.0`）
- **同步基线**：`main` 分支 `0.2.36.0`（`0061a6d8`）→ `0.2.49.0`（`7944c9c3`）
- **子模块更新**：
  - `Aftertouch` → `32b12bf06a07001f1740463d02a0000848c173af`（水下与蒸汽镜头着色渲染）
  - `Ape` → `ac84d5a82bfe9c70dbc68b50329be701f5505b13`（曲面手指贴合、碰撞批量缓存与 `ArmSlide` 统一求解）

## 一、同步的新增功能与上游修复

1. **泳池、桑拿、篝火与餐桌道具及水上/落座互动**：
   - 新增椭圆泳池、按摩浴缸、桑拿房、泳圈/浮床/水上躺椅/双人浮岛/水上浮盘/日光躺椅/遮阳伞、篝火（添柴/烤棉花糖）、原木座、露营椅、灯串与可调人数餐桌/桌布餐桌，同步 114 张新 `PropUi/*.png`、6 张更新的 `hottub_*.png`、9 个 `Sounds/rp_*.ogg` 及更新的 `source/Props/catalog.json` / `props.list`。
   - 新增游泳/仰泳/跳水/泼水、水下与蒸汽镜头效果（`RpRooms`）、湿润皮肤（`RpWetSkin`）、座位微调窗（`SeatPanel.cs`）、统一坐姿菜单（`SeatPoseMenu.cs`）、坐大腿（`SeatLaps.cs`）及落座完整播放情感动作/舞蹈（`SeatEmotes.cs`）；`/slappy cpose` 优先切换当前坐姿。
2. **掐颈（18+）授权与气息转盘**：
   - 新增 `Chokes.cs`、`ChokeRules.cs`、`ChokeSaid.cs`、`ChokeDial.cs`、`Breath.cs`，在单配对权限与游戏内右键配对权限窗新增独立「掐颈」开关（`SyncPair.ChokeOk` / `AutoPairPref.ChokeOk`，无全局默认允许，受「显示 18+ 选项」门控），随收紧力度变化显示心形气息转盘并支持点击立刻挣脱。
3. **DPS 顶部演员表与按角色自动记忆预设**：
   - 同步上游 `ActorStrip.cs`、`ActorRowControls.cs`、`ActorSpawnMenu.cs`、`SceneRoles.cs`、`PresetKeys.cs`、`PresetMemory.cs`、`PresetMemories.cs`，替代原侧滑 `ActorsPanel.cs`；支持按角色身份自动记忆 DPS 预设与穴预设，新增集体动作「自动选中新生成的演员」（`AutoTargetNewActors`）。
4. **阴部/后庭动态填充与地面液体淡化**：
   - 新增 `FillLevels.cs`、`FillPanel.cs`、`ReleasePlan.cs`、`FluidEvents.cs`、`FloorDrops.cs`、`FloorFade.cs`、`BlobSlot.cs`；默认开启 `DynamicFilling`，分部位记录阴部/后庭填充量，悬停高潮心形「排出」展开分次轻点/按住持续排出浮层，支持阴部/后庭独立腹部鼓起与鼓起强度调节，支持地面液滴/丝束/积液随时间淡化，并同步 `Heart.PushOut` / `Heart.Fill` IPC 与 `fd2` 线协议字段。
5. **手部 DPS 自动握姿、前方双指弯曲与修饰键解绑**：
   - 新增 `HandAutoGrip`、`HandFingerCurl`、`StrokePose.cs`；`KeyCombos.cs` 与 `SettingsKeys.cs` 支持清除/重置默认修饰键。

## 二、UI 双主题适配与兼容性修复

1. **提取 `UiDrawerShell.cs` 并保留 DPS 侧边磨砂抽屉**：
   - 抽出原 `ActorsPanel.cs` 的共用外壳辅助至 `source/UiDrawerShell.cs`，移除 `ActorsPanel.cs` 后，`DpsWindow.DrawAlignDrawer`（对齐微调）与 `GposeWindow.DrawGposeDrawer`（集体动作设置）继续保持雾紫 / 白桃粉无缝凹肩 + 磨砂侧耳抽屉体验，并与顶部演员表布局无缝衔接。
2. **新增界面全面双主题适配**：
   - `ActorStrip.cs` / `ActorRowControls.cs` / `ActorSpawnMenu.cs`：适配双主题圆角行卡片、选定左侧强调条、预设胶囊标签、双主题添加演员弹出菜单（完整保留本地、Plappy、Instant Edit 演员预设与预设编辑器）及展开控制区按钮。
   - `FillPanel.cs` / `SeatPanel.cs` / `ChokeDial.cs`：补齐 `UiTheme.PushWindow(dark, floating: true)`、`UiTheme.PinToMainViewport()`、`NoDocking`、双主题卡片/进度条/滑块与文字对比度。
   - `OptionsPages.cs` & `PairContextMenu.cs`：在「设置 → 通用」补充「自动选中新生成的演员」「水下与蒸汽镜头效果」「湿润皮肤」，在 `Catalog` 补充动态填充与地面淡化检索词，在游戏内右键配对权限窗补入 18+ 门控的「掐颈」开关。
3. **动态填充 × Corruption Exposure v1 兼容修复**：
   - 排查发现 `0.2.49.0` 默认开启 `DynamicFilling = true` 时，`Climax.StartOther` 改走 `flood.FillFrom(which, actor)` 跳过 `drips.FillDripStart`，会导致主动排空动态填充后缺失 Exposure v1 `drip-end` 上报。
   - 在 `DripTest.cs` 新增 `ObserveDynamicFill`、`EndDynamicFill`、`ForgetObservedFills`，在 `Climax.StartOther` 登记动态填充观测、在 `CumFlood.ApplyFlood` 排空该部位时补发 `drip-end`，并在 `Climax.ResetFills()` 清除观测以防清理/登出/切模式误发；完全遵守 Exposure v1 冻结契约。
4. **共享存档与线协议兼容**：
   - 确认 `SharedConfigStore.Json.cs` 的 `ValidatePairs` 自动校验新增 `ChokeOk` 布尔字段；`StateOut.cs` 保留 UTF-8 字节计数与 `FluidEvents` 一次性事件流封装顺序。

## 三、Corruption 联动候选评估（仅记录、未实现）

已在 [docs/Corruption联动候选.md](Corruption联动候选.md) 追加 2 项新候选并归档其余纯视觉/玩法项：
- **C-14**：掐颈互动与呼吸值（`Chokes.cs` / `ChokeRules.cs` / `Breath.cs`）
- **F-08**：阴部 / 后庭分部位动态填充与分次排出（`FillLevels.cs` / `FillPanel.cs` / `fd2`）

## 四、构建与回归测试验证

- Release 构建：`dotnet build source/GrabbySlappy.csproj -c Release`（0 错误）
- 全部 14 套离线回归测试全绿（含 `SkinExposure` 新增动态填充排空 `drip-end` 回归用例、`RoundTrip` 263/263 对阵 `main` `0.2.49.0`、`WireExposure` 11 版本 121 对 3993 包 + 115 边界用例、`ExposureContract` 36/36 + 10 场景、`SharedConfig` 60/60、`Link` 93 场景等）
- 打包 `latest.zip` 并经 `.github/publish-ui.py` 校验通过，部署 `devbuild`。
