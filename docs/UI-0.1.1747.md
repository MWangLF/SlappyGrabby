# UI 重做版 0.1.1747 同步与维护记录

- 日期：2026-12-23（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1746`（相对 `0.1.1716` 增量同步）

## 一、从 `main` 0.1.1746 同步的新增与修复内容

1. **手机拍照快门、10 种画面比例与画面文字条（`PhoneSnap.cs`、`PhoneCaption.cs`、`Sounds/shutter.wav`、`AutoPair.cs`、`Plugin.cs`、`PhoneToolbar.cs`、`Phone.cs`）**：
   - 新增 `ITextureReadbackProvider Readback` 服务与快门音效 `Sounds/shutter.wav`（CC BY 4.0，已补全 README 致谢）。
   - 支持点击悬浮「拍照」按钮、按住空格键 1 秒（轻按 <0.3 秒仍正常跳跃）或输入 `/slappy photo` 拍照：自动隐藏游戏 HUD/名牌/聊天/热键栏/目标信息 5 帧，通过 `TakeBeforeImGuiRender = true` 截取不含任何插件窗口的纯净画面，若开启画面文字条则重绘回照片，播放快门声并闪白，自动保存 PNG 到“图片/SlappyGrabby”并复制到剪贴板（右键「拍照」打开保存目录）。
   - 画面比例扩展为 10 种（全屏 / `16:9` / `3:2` / `4:3` / `5:4` / `1:1` / `9:16` / `2:3` / `3:4` / `4:5`），保留 `PhoneShape` 英文存储键并完成旧 `PhonePortrait`/`PhoneSquare` 到 `PhoneShape` 的 `Version = 48` 迁移。
   - 新增画面文字条（半透明黑底居中白字，点击输入、上下拖动调整位置 `PhoneTextAt`、拖动上下边缘调整高度 `PhoneTextTall`）。
2. **周围角色看向镜头与手机后置/蹲姿/防穿墙/手部牵引绳协同（`PhoneCrowd.cs`、`PhoneBack.cs`、`PhoneCarry.cs`、`PhoneCollision.cs`、`PhoneCrouch.cs`、`PhoneHands.cs`、`SelfieStick.cs`、`PhoneFraming.cs`、`PhonePoses.cs`、`Leash.cs`、`Carry.cs`、`Balloon.cs`、`Kiss.cs`、`Faces.cs`、`IdleFace.cs`）**：
   - 工具条新增「周围角色看向镜头」按钮与范围滑块（`PhoneCrowd` / `PhoneCrowdWithin`，1–25 米内最多 24 名非忙碌角色在本地屏幕转头与眼球注视镜头）。
   - 后置摄像头支持滚轮变焦、行走抖动调节（`PhoneShake`）、蹲姿与防穿墙碰撞；手机自拍水平角度上限扩至左 `190°` / 右 `170°`、眼球转向 `48°`（`Version = 45/47` 迁移与 `DevWindow` 上限同步）；移除旧「手机未完成」提示窗及 `PhoneNoticeOff` 字段。
   - 统一将 `TieLeashes()` 延后至骨骼更新末尾，解决持机/牵引绳/抱起手部位置冲突；拿起手机时待机表情自动保持在情感动作中生效，自拍时翻白眼/阿黑颜平滑保留不强制转向镜头。
3. **玩具深度扩展与伸缩器全行程自适应（`Toys.cs`、`ToyMixer.cs`、`HandDps.cs`、`Jiggle.cs`、`Tits.cs`）**：
   - 新增 `ToysDepthMouth`、`ToysDepthTits`、`ToysDepthHands`（默认均为 `true`），深度触发与伸缩器除常规部位外同时支持口交、乳交、手部撸动与指交。
   - `ToyStroke` 实现伸缩器全行程自适应追踪（无论动画幅度大小均可走完完整行程）。
4. **身上保留精液多色公平分配、本地清理防复现与他人发起 DPS 对齐微调（`CumKeep.cs`、`CumKeepSync.cs`、`LineUp.cs`）**：
   - 多角色/多颜色精液按轮次公平分配替身槽位并短暂休眠复用，拉丝下垂平滑防跳动；`CumKeepSync` 记录本地已清理指纹（`Wiped`），防止对方重发旧分页或未变糊眼状态时复现已清理痕迹。
   - `LineUp.cs` 支持他人发起的 DPS（`dpsNow` 含自己）同样使用对齐微调并自动展开微调抽屉；进入 GPose 时暂不清空对齐状态；单条对齐结束但仍有其他进行中 DPS 时承接当前偏移，待全部 DPS 结束时统一重置。

## 二、UI 分支专属适配与兼容修复

- **双主题与多视口/防停靠适配**：
  - 跳过普通版设置外壳 `SettingsBrowser.cs`，保留 UI 分支独有的雾紫暗色 / 白桃粉亮色双主题、B 布局与 C 迷你条过渡动画、侧边停靠标签与顶部图标分组设置页。
  - 对新增的 3 个手机浮窗完成双主题与防停靠适配：
    - `PhoneSnap.cs`「拍照」按钮改用 `UiTheme.Accent` / `AccentHover` / `AccentActive` / `Highlight` / `OnAccent` / `BorderActive`，替换硬编码紫色，并加入 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
    - `PhoneCaption.cs` 画面比例网格按选中态区分 `UiTheme.OnAccent` 与 `UiTheme.Text`，避免白桃粉亮色主题下白色边框与文字不可见；画面文字条浮窗加入 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
    - `PhoneCrowd.cs` 范围滑块浮窗移除硬编码深紫配色，继承 `UiTheme.PushWindow` 双主题样式，并加入 `UiTheme.PinToMainViewport()` 与 `ImGuiWindowFlags.NoDocking`。
  - `Phone.cs` 完整保留 `devWindow.PanelVisible` 与 `PhoneCaseButton` 的 `UiTheme.OpenPopup` / `BeginPopup` / `EndPopup` / `Hint` 适配；`IdleFace.cs` 手机模式禁用态使用 `ChoiceTile`；`Toys.cs` 在卡片内按双主题对齐方式添加「同时包含：口部 / 胸部 / 手部」复选框与 `UiTheme.Hint`。
- **对齐退出重置保护保留（`LineUp.cs`）**：
  - 在合入 `0.1.1746`「他人发起 DPS 也能微调、自动展开抽屉、GPose 暂停清理、多段 DPS 偏移承接」的同时，保留 UI 分支全部 DPS 退出时自动发送 `/heels temp reset` 并清零 `alignLeft` / `alignBase` / `alignNudgeOwn` 的契约，已纳入 `tests/Alignment` 自动化验证。
- **共享存档与 Corruption Exposure v1 边界确认**：
  - `SharedConfigStore` 验证覆盖 `0.1.1746` 全部新增设置字段与 `Version = 48` 默认值，`RoundTrip`（含 `--simulate-normal`）139/139 通过；未新增配对权限字段，既有权限冲突检测与未知字段保留机制不受影响。
  - 源码审计确认 `0.1.1746` 全部新增与改动文件未触碰 Exposure v1 冻结契约；`CumKeep.cs` 完整保留 `CleanUpCum`/`CleanSelfCum` 的 `ObserveExposureState(LinkKind.Clean)` 钩子，`CumKeepSync.cs` 的 `Wiped` 本地过滤不调用 `NoteSkinContact` 且不误触发 `clean`。

## 三、Corruption 联动候选排查

> 已更新至 [Corruption联动候选.md](Corruption联动候选.md)（本次未自行实现任何新联动）：
> - 排查结论：`0.1.1746` 本次无高价值新 Corruption 联动候选，已全部归档至第四节，并明确说明 `PhoneCrowd` 属于纯本地客户端镜头特效（无网络包、无真实玩家互动授权），以及 `CumKeepSync` 本地清理过滤保持既有 Exposure v1 隔离。

## 四、验证结果

- **Release 构建**：
  - `GrabbySlappy.csproj`（`0.1.1747`）Release 构建通过：**0 错误、26 既有警告**（零新增警告）。
- **全量 12 套离线回归测试全部通过**：
  - `Alignment`：PASS（新增「他人发起 DPS 微调 + 退出自动重置」与「多段 DPS 切换 `alignLeft` 偏移承接 + 全部退出统一重置」用例）
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（91/91）
  - `RoundTrip`：PASS（139/139 对照 `main/source 0.1.1746`，含全部 `0.1.1746` 新字段与 `Version = 48` 默认值及逐项缺失升级；`--simulate-normal` 139/139 通过）
  - `SharedConfig`：PASS（44/44）
  - `SkinExposure`：PASS（40/40）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例）
- **本地开发版部署与卫月核验**：
  - 已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（清单 `GrabbySlappyUI.json`：`InternalName=GrabbySlappyUI`、`AssemblyVersion=0.1.1747.0`、`DalamudApiLevel=15`，构建 MVID：`149c03ac-7909-475b-bc5e-343773b7470c`）。
  - 卫月 MCP 核验：开发版已注册且 `autoReload=true`，无 `GrabbySlappy` 警告/错误日志；因运行中的国服卫月当前启用了同名仓库版 `GrabbySlappyUI`（`0.1.1717`），且国服卫月不支持 MCP 的 `disable_repository_plugin`（`missing Dalamud.Configuration.ThirdPartyRepoSettings`），故未强制双开，在 `/xlplugins` 中停用仓库版并启用开发版即可加载 `0.1.1747.0`。
  - 已核实 `D:\Gongjv\AI\ZC\Slappy\main` 工作树未产生任何改动。

## 五、建议实机确认项

1. **切换并加载开发版**：在 `/xlplugins` 停用仓库版 `GrabbySlappyUI`（`0.1.1717`），启用开发版 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（`0.1.1747.0`），确认 `/xllog` 无报错且共享存档顺利升级至 `Version = 48`。
2. **手机拍照与双主题视觉**：分别在雾紫暗色与白桃粉亮色下打开 `/slappy phone`：
   - 测试点击「拍照」、长按空格键 1 秒（以及轻按空格仍正常跳跃）、输入 `/slappy photo`，确认快门声、白闪、去游戏 UI 纯净截图、PNG 保存至“图片/SlappyGrabby”、剪贴板可直接粘贴，以及右键「拍照」打开文件夹。
   - 检查 10 种画面比例弹窗在亮色/暗色主题下文字与线框清晰可见，检查画面文字条的点击输入、上下拖动、拉动上下边缩放高度，以及带文字拍照重绘回图效果。
   - 测试「周围角色看向镜头」按钮与 1–25 米范围滑块浮窗在双主题下的显示和拖动，以及后置摄像头滚轮变焦、构图弹窗内的「行走抖动」滑块、蹲姿与防穿墙。
3. **待机表情与手机联动**：拿起手机后打开 `/slappy face`，确认「在情感动作中保持」显示为开启且禁用状态并提示手机模式下始终生效，自拍翻白眼/阿黑颜表情自然保持。
4. **玩具深度与对齐微调**：在「设置 → 玩具」查看深度行下方的「同时包含：口部 / 胸部 / 手部」复选框在双主题下的对齐与悬停提示；测试由对方发起 DPS 时自动展开对齐微调抽屉、可微调且退出全部 DPS 后自动恢复 SimpleHeels 偏移。
5. **留精同步与既有兼容**：验证多色身上保留精液显示、本地清理后不再因对方重发复现，以及普通版/UI 版共享存档与既有 Corruption 联动开关不受影响。
