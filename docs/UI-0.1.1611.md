# UI 重做版 0.1.1611 同步与维护记录

- 日期：2026-12-21（UTC+8）
- 分支：`ui-purple`
- 上游基线：本地 `main` `0.1.1610`（相对 `0.1.1606` 增量同步）

## 一、从 `main` 0.1.1610 同步的新增与修复内容

1. **同步协议 5 组键名冲突修复**：
   - **牵手微调（`HoldHandsWindow.cs`）**：发送键由 `"hn"` 改为 `"hnd"`，消除与 `HandConsent.cs` 拒绝名单 `"hn"` 的冲突（对应上游 Issue #37）；接收端优先读取 `"hnd"`，同时完整保留 UI 版针对旧客户端（`0.1.1273..0.1.1606`）双 `"hn"` 包遍历 `EnumerateObject()` 的向后兼容解析。
   - **水坑同步（`FluidSync.cs`）**：发送与接收键由 `"pd"` 改为 `"pdl"`，避免被后发的 `PenisSoft.cs` `"pd"` 覆盖，并改用 `NumInt32` / `NumSingle` 防异常。
   - **射精分组与贞操锁共存（`CumGroup.cs`、`Cages.cs`）**：射精分组发送键由 `"cg"` 改为 `"cgr"`，接收端兼容 `"cgr"` 与旧版 `"cg"`（跳过非字符串项）；`Cages.cs` 的 `ReceiveCage` 改用 `a[8].NumInt32` 防御旧版 8/9 人字符串数组抛异常丢包。
   - **拥抱状态（`Hug.cs`）**：发送键由 `"hg"` 改为 `"hgi"`（避免被 `Dps.cs` 的 `"hg"` 覆盖），接收端兼容 `"hgi"` 与旧版 `"hg"`。
   - **抓取旋转开关（`RemoteHands.cs`）**：`GrabTwist` 关闭键由 `"gt"` 改为 `"gtw"`（避免与 `GrabTits.cs` 的 `"gt"` 冲突），接收端兼容 `"gtw"` 与旧版 `"gt"`。
2. **射精分组双向匹配（`CumGroup.cs`）**：
   - UI 版既有的 `UpdateCumGroup` 已通过 `syncPeers.TryGetValue(uid, out var peer)` 解决连接 UID 与角色身份不匹配问题，同时保留 `NoFollowHere` 守卫与 16 人上限提示。
3. **直连配对加载前状态暂存与重放（`Sync.cs`）**：
   - 新增 `DirectHold` / `RetryDirectHeld`（`DirectWaitSeconds = 45`）：直连配对角色尚未加载进视野时暂存最新 `state` 包，角色出现后自动重放以恢复外观/液体/晃动等状态，并在 `ResetSyncSession`、`ForgetPeer`、切换区域/角色或收到更新 `state` 时及时清理。
4. **关闭 DPS 时仍同步外观与物理设置（`CumStyle.cs`、`Jiggle.cs`、`React.cs`）**：
   - `CumStyleState`、`JiggleState`、`ReactState` 移除 `!config.DpsOn` 限制（仅保留 `SelfLalafell` 过滤），避免本人关闭 DPS 但被允许的配对仍开启时，对方看不到你的晃动、口腔/穴与射精风格设置。
5. **液体 / 替身 Penumbra 回退自动恢复（`LeashActor.cs`）**：
   - `leashSkinsFailed` 改为 60 秒后自动重试（`LeashSkinFailed` / `LeashSkinFails`）；`AssignTemporaryCollection.V5` 失败最多重试 3 次（`AssignTries`）才退回全局 Mod；`leashModAll` 改为指数退避限时生效（30s → 60s → 120s → 240s），到期通过 `LeashModAllExpire()` 自动撤回并重建各自独立替身，避免单次加载慢导致整场会话液体/手机/玩具不再显示。
6. **双手抓取自身另一只手臂修复（`Hands.cs`、`Interaction.cs`、`SkinPoints.cs`）**：
   - `SkinPoints.cs` 新增 `PickHandNow`，仅忽略当前按下按键那只忙着的手臂，另一只手可正常点选并抓住它；`Interaction.cs` 记录 `lastPickHand` 在按键切换时刷新拾取缓存；`Hands.cs` 在左手抓右臂且双臂都忙时先摆右臂再摆左臂（`leftLast`），并在第二只手前清空自身皮肤 `FrameStamp`。

## 二、UI 分支专属适配与兼容加固

- **双主题与 UI 风格零回归**：本次 0.1.1610 无新增界面文案或窗口，完整保留 UI 版雾紫 / 白桃粉双主题、卡片式同步页、`PanelWindow` / `ZoomWindow`、迷你工具条平滑过渡、侧边停靠标签与国服演员识别修复。
- **Corruption Exposure v1 防重放加固（`Climax.cs`、`CorruptionLink.cs`）**：
  - 将 0.1.1610 新增的 `directReplaying` 纳入与 `autoReplaying` 同级的重放守卫（`NoteActionOrigins`、`ReceiveClimaxSync`、`ObserveRemoteClimax`、`ValidateLink`），防止最长 45 秒前暂存的直连状态包在角色加载重放时伪造实时高潮或拍打去触发 Corruption 联动；重放仍正确建立 `ClimaxStarts` 基线，后续实时事件正常联动。
  - 保留 `Jiggle.cs` 的 `ObserveCorruptionImpact`、`Interaction.cs` 的 `ObserveCorruptionSlap` / `StatsOn`、`RemoteHands.cs` 的 `DropRemote` 清理 `cumAims` 与 `Cages.cs` 图标参数。
- **旧版双 `"hn"` 兼容保留（`HoldHandsWindow.cs`）**：
  - 发送改用上游新键 `"hnd"`，接收端在回退读旧版 `"hn"` 时保留遍历 `EnumerateObject()` 查找 7 数字数组的逻辑，确保与 `0.1.1273..0.1.1606` 旧客户端配对时仍能同时读出牵手微调与拒绝名单。

## 三、Corruption 联动候选排查

> 已追加归档至 [Corruption联动候选.md](Corruption联动候选.md) 第四节（本次无新增联动候选，未实现任何新联动）：
> - 本次 0.1.1610 全部变更均属同步协议去重修复、状态暂存重放、视觉设置同步、Penumbra 回退恢复与手部抓取修复，不涉及新的 Corruption 联动玩法；其中 `directReplaying` 已补齐防重放边界。

## 四、验证结果

- **全量 12 套离线回归测试全部通过（13/13）**：
  - `Alignment`：PASS
  - `Bridge`：PASS（25/25）
  - `CarryRotation`：PASS
  - `CorruptionEvents`：PASS（13/13）
  - `ExposureContract`：PASS（36/36 + 10 场景）
  - `Link`：PASS（91/91，新增 `directReplaying` 防重放与 `cgr` 授权隔离用例）
  - `RoundTrip`：PASS（104/104 对照 `main/source 0.1.1610`，且 `--simulate-normal` 104/104 通过）
  - `SharedConfig`：PASS（39/39）
  - `SkinExposure`：PASS（40/40，新增 `cgr` 与贞操锁数字 `cg` 并存用例）
  - `Startup`：PASS（10/10）
  - `WindowMotion`：PASS
  - `WireExposure`：PASS（11 版本 121 组 3993 包 + 115 边界用例，验证 `hnd`/`cgr`/`gtw` 新键与旧版双 `hn`/`cg` 互通）
- **Release 构建与本地部署**：
  - `GrabbySlappy.csproj` Release 构建通过（0 错误、25 既有警告），已部署至 `D:\Gongjv\AI\ZC\Slappy\Slappy-UI\devbuild\GrabbySlappyUI.dll`（清单 `GrabbySlappyUI.json` 版本 `0.1.1611.0`、`DalamudApiLevel: 15`）。
  - 卫月 MCP 核验：本次核验时返回 `session_not_found`（未连接到运行中的卫月客户端），待启动游戏后可确认热加载与日志状态。

## 五、建议实机确认项

1. **协议冲突修复场景**：与配对玩家同时开启牵手微调 + 拒绝名单、贞操锁 + 射精分组、乳液/喷液水坑 + 软态柱体、拥抱 + DPS、抓胸 + 关闭抓取扭转，确认双方同步正常且无丢包。
2. **直连配对进图加载恢复**：跨区或进入视野前对端已设置外观/液体/晃动或刚触发高潮，确认加载进视野后外观与设置能即时恢复，且开启 Corruption 联动时不会因重放旧高潮包而误触发。
3. **关闭 DPS 同步外观**：本人关闭 DPS 但对端允许 DPS 互动时，确认对端仍按你的晃动/射精风格设置显示。
4. **双手抓取自身持物手臂**：一只手抓着身体某处或物品时，用另一只手点击并抓取自己正在忙的那只手臂，确认可选中且落点随第一只手实时位置正确跟随。
