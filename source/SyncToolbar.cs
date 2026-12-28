using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Draws the Sync tab's ui-purple status card, permissions/sound popups, pair search/add panel, and dev sync settings.</summary>
internal sealed class SyncToolbar(Settings config, ServerLink serverLink, OnlineCount onlineCount, AutoPairs autoPairs,
    PairRoster pairRoster, PairSounds pairSounds, Walker walker, PairListView lists, Func<Settings, bool> drawConsent) {
    private SyncEndpoint? draftEndpoint = serverLink.Endpoint;
    private string syncServerDraft = config.SyncServer;

    private string addPairText = string.Empty;
    private string addPairProblem = string.Empty;
    private bool addingPair;

    private string pairSearch = string.Empty;
    private float syncPermContentH;

    private const double ReenableDelay = 5;
    private double syncReadyAt, autoPairReadyAt;
    private double syncCopiedUntil;

    internal static bool SyncIcon(string id, FontAwesomeIcon icon, string? tip, Vector4 color) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var size = new Vector2(MathF.Round(24f * UiScale));
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        if(hovered || down)
            UiTheme.DrawBevelBox(draw, at, at + size, down ? UiTheme.AccentSoft : UiTheme.TileHover, Vector4.Zero, UiTheme.ControlRounding, down, shadow: false, hovered: hovered);
        UiTheme.DrawIcon(draw, icon, at + size * 0.5f, hovered ? UiTheme.Text : color);
        if(!string.IsNullOrEmpty(tip)) UiTheme.Hint(tip);
        return clicked;
    }

    /// <summary>(Footer:) Auto-pair toggle with reconnect cooldown, placed next to Stop All on the Sync tab.</summary>
    internal bool DrawSyncAutoSwitch() {
        var now = ImGui.GetTime();
        var autoWait = config.AutoPair ? 0 : (int)Math.Ceiling(Math.Max(0, autoPairReadyAt - now));
        var canToggle = config.SyncEnabled && autoWait == 0;
        var autoVal = config.AutoPair;
        var changed = false;
        ImGui.BeginDisabled(!canToggle);
        var label = autoWait > 0 ? $"自动配对 ({autoWait}s)" : "自动配对";
        if(UiTheme.InlineSwitch("syncAuto", label, ref autoVal, UiTheme.TextMuted) && canToggle) {
            if(config.AutoPair) autoPairReadyAt = now + ReenableDelay;
            serverLink.SetAutoPair(autoVal);
            changed = true;
        }
        ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
            if(!config.SyncEnabled) UiTheme.CursorHint("请先开启同步以使用自动配对。");
            else if(autoWait > 0) UiTheme.CursorHint($"{autoWait} 秒后可重新开启自动配对。");
            else {
                var detected = autoPairs.Found.Count > 0 ? string.Join(" / ", autoPairs.Found.Distinct()) : "未检测到";
                UiTheme.CursorHint(
                    "双方均开启自动配对并使用同一受支持的同步插件后，附近玩家会自动配对。\n" +
                    "不会加入直接配对列表，也永远不会与黑名单或静音列表中的玩家配对。\n" +
                    $"已检测到的同步插件：{detected}");
            }
        }
        return changed;
    }

    /// <summary>(Dev window:) how walking with pairs works - toggles, sliders, the server.</summary>
    internal bool DrawSyncDevSettings() {
        var changed = false;
        if(UiToggle("跟随牵我手的配对玩家", ref config.FollowWhenLed)) changed = true;
        if(ImGui.IsItemHovered()) PluginTip.Text("牵着你的配对玩家走开时，由游戏自带的 /follow 跟着对方。");
        if(UiToggle("与牵我手的配对玩家一起走（代替 /follow）", ref config.WalkWithPair)) changed = true;
        if(ImGui.IsItemHovered()) PluginTip.Text("配对玩家牵着你走时：你的角色会通过游戏自带的移动输入走在对方身边。");
        if(UiToggle("牵手时缓步走", ref config.WalkWhenHolding)) changed = true;
        if(ImGui.IsItemHovered()) PluginTip.Text("牵着别人时：自动开启走路模式（松手后恢复原状）。");
        var width = 200 * UiScale;
        var trail = config.LeadTrail * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("落后距离", ref trail, 0f, 100f, "%.0f%%")) { config.LeadTrail = trail / 100f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("你牵着的人走起来之后，离你肩膀多远跟在后面。");
        var start = config.LeadStart * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("起步追赶量", ref start, 0f, 100f, "%.0f%%")) { config.LeadStart = start / 100f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("你起步时对方初始的落后量和拖拽感。");
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("追赶时间", ref config.LeadSettle, 0.2f, 8f, "%.1f 秒")) changed = true;
        if(ImGui.IsItemHovered()) PluginTip.Text("从起步追赶量过渡到正常落后 / 拖拽需要多久。");
        var drag = config.LeadDrag * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("拖拽距离", ref drag, 0f, 100f, "%.0f%%")) { config.LeadDrag = drag / 100f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("对方跟随你的步伐有多迟钝。");
        if(UiToggle("与我同行的配对玩家：使用对方真实角色（被牵引定位，并非复制体）", ref config.RealPairs)) changed = true;
        ImGui.BeginDisabled(config.RealPairs);
        if(UiToggle("把我牵着的配对玩家显示为复制体（更平滑）", ref config.PairCopies)) changed = true;
        ImGui.EndDisabled();
        if(UiToggle("行走时保持朝向（横移 / 后退）", ref config.MatchFacing)) changed = true;
        ImGui.Spacing();
        ImGui.TextDisabled("服务器");
        ImGui.SetNextItemWidth(-1);
        if(ImGui.InputTextWithHint("##syncserver", SyncEndpoint.DefaultServer, ref syncServerDraft, SyncEndpoint.MaxLength))
            draftEndpoint = SyncEndpoint.Parse(syncServerDraft);
        ImGui.TextWrapped("留空即使用默认服务器。请仅使用你信任的中继服务器，它会收到你的同步密钥。");
        if(draftEndpoint == null) ImGui.TextWrapped(SyncEndpoint.InvalidServer);
        else if(ImGui.Button("应用并重新连接")) {
            serverLink.SetSyncServer(syncServerDraft, draftEndpoint);
            onlineCount.ResetOnlineCount();
            changed = true;
        }
        return changed;
    }

    /// <summary>(Main Sync tab:) status card, permissions/sound popups, pair search/add, and grouped pair cards.</summary>
    internal bool DrawSyncSettings() {
        var s = UiScale;
        var now = ImGui.GetTime();
        var changed = false;
        var openPerms = false;
        var openSoundOpts = false;
        var permsAnchor = Vector2.Zero;
        var soundAnchor = Vector2.Zero;

        var status = config.SyncEnabled ? serverLink.SyncStatus : "未连接";
        var syncWait = config.SyncEnabled ? 0 : (int)Math.Ceiling(Math.Max(0, syncReadyAt - now));
        var ready = pairRoster.Uid.Length > 0;
        var code = ready ? FormatUid(pairRoster.Uid) : "连接后显示";

        using(UiTheme.Card("sync_status_card", config.PurpleTheme, 12f)) {
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var rowH = MathF.Max(MathF.Round(24f * s), ImGui.GetFrameHeight());
            var iconSide = MathF.Round(24f * s);
            var iconGap = MathF.Round(4f * s);
            var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());

            var statusText = syncWait > 0 ? $"{syncWait}s" : status;
            var statusLabel = ImGui.CalcTextSize(statusText).X + 44f * s <= width * 0.5f ? statusText : (syncWait > 0 ? $"{syncWait}s" : "同步");
            var statusWidth = MathF.Round(ImGui.CalcTextSize(statusLabel).X + 44f * s);
            var rightToolsW = statusWidth + iconSide * 2f + iconGap * 2f + MathF.Round(4f * s);

            var labelW = ImGui.CalcTextSize("我的同步码").X + MathF.Round(8f * s);
            var codeW = ImGui.CalcTextSize(code).X + (ready ? iconSide + MathF.Round(6f * s) : 0f);
            var codeInline = labelW + codeW <= width;

            var x = rowAt.X;
            UiTheme.CenteredTextAt(new Vector2(x, rowAt.Y), rowH, "我的同步码", UiTheme.TextMuted);
            UiTheme.Hint("每个角色都有自己的同步码和配对列表。");

            float codeY;
            if(codeInline) {
                x += labelW;
                codeY = rowAt.Y;
            } else {
                x = rowAt.X;
                codeY = rowAt.Y + rowH + ImGui.GetStyle().ItemSpacing.Y;
            }
            UiTheme.CenteredTextAt(new Vector2(x, codeY), rowH, code, ready ? UiTheme.Text : UiTheme.TextMuted);
            if(ready) {
                ImGui.SetCursorScreenPos(new Vector2(x + ImGui.CalcTextSize(code).X + MathF.Round(4f * s), MathF.Floor(codeY + (rowH - iconSide) * 0.5f)));
                var copied = now < syncCopiedUntil;
                if(SyncIcon("copy", copied ? FontAwesomeIcon.Check : FontAwesomeIcon.Copy, copied ? "已复制！" : "复制你的同步码", copied ? UiTheme.Success : UiTheme.Highlight)) {
                    ImGui.SetClipboardText(code);
                    syncCopiedUntil = now + 2.0;
                }
            }

            var statusInline = codeInline && labelW + codeW + rightToolsW + MathF.Round(8f * s) <= width;
            var statusY = statusInline ? rowAt.Y : codeY + rowH + ImGui.GetStyle().ItemSpacing.Y;
            var rightX = rowAt.X + MathF.Max(0f, width - rightToolsW);
            var toolY = MathF.Floor(statusY + (rowH - iconSide) * 0.5f);

            // 1. Default permissions popup trigger
            ImGui.SetCursorScreenPos(new Vector2(rightX, toolY));
            if(SyncIcon("syncPerms", FontAwesomeIcon.UserShield, "打开默认权限与授权请求设置", UiTheme.TextMuted)) {
                openPerms = true;
                permsAnchor = new Vector2(rightX, toolY + iconSide + MathF.Round(4f * s));
            }

            // 2. Pair audio global mute (left click) & sound options popup (right click)
            var soundX = rightX + iconSide + iconGap;
            var audioAvailable = config.SyncOwner != 0 && config.SyncOwner == LocalCharacterId();
            var audioMutedAll = pairSounds.AllMuted;
            ImGui.SetCursorScreenPos(new Vector2(soundX, toolY));
            ImGui.BeginDisabled(!audioAvailable);
            if(SyncIcon("muteAllPairs", audioMutedAll ? FontAwesomeIcon.VolumeMute : FontAwesomeIcon.VolumeUp, null,
                audioMutedAll ? UiTheme.Danger : UiTheme.TextMuted)) {
                pairSounds.AllMuted = !audioMutedAll;
                pairSounds.Refresh();
                changed = true;
            }
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
                openSoundOpts = true;
                soundAnchor = new Vector2(soundX, toolY + iconSide + MathF.Round(4f * s));
            }
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
                PluginTip.Show("配对音效", "将当前角色的所有配对静音，直至重新开启。单人与分组设置会保留。",
                    (audioMutedAll ? "恢复配对音效" : "静音全部配对", "左键"), ("插件音效设置", "右键"));
            }
            ImGui.EndDisabled();

            // 3. Sync enable/disable switch with 5s reconnect cooldown
            var switchX = soundX + iconSide + iconGap + MathF.Round(4f * s);
            var statusColor = !config.SyncEnabled ? UiTheme.TextMuted : status == "已连接" ? UiTheme.Success : UiTheme.Warning;
            ImGui.SetCursorScreenPos(new Vector2(switchX, statusY));
            var syncOn = config.SyncEnabled;
            ImGui.BeginDisabled(syncWait > 0);
            if(UiTheme.InlineSwitch("syncEnabled", statusLabel, ref syncOn, statusColor, gap: 8f, rowHeight: rowH) && syncWait == 0) {
                if(config.SyncEnabled) syncReadyAt = now + ReenableDelay;
                serverLink.SetSyncEnabled(syncOn);
                changed = true;
            }
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) {
                if(syncWait > 0) UiTheme.CursorHint($"{syncWait} 秒后可重新连接。");
                else UiTheme.CursorHint($"连接同步后，你和配对玩家可以看到彼此的互动。断开连接不会删除你的配对。\n当前状态：{status}");
            }

            ImGui.SetCursorScreenPos(new Vector2(rowAt.X, statusY + rowH + ImGui.GetStyle().ItemSpacing.Y));
            if(walker.Problem is { Length: > 0 } walkProblem) ImGui.TextColored(UiTheme.Danger, walkProblem);
            if(config.SyncEnabled) {
                if(statusLabel != status) ImGui.TextWrapped(status);
                if(serverLink.Problem.Length > 0) {
                    ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Danger);
                    ImGui.PushTextWrapPos(0);
                    ImGui.TextUnformatted(serverLink.Problem);
                    ImGui.PopTextWrapPos();
                    ImGui.PopStyleColor();
                }
            }
        }

        if(openSoundOpts) UiTheme.OpenPopup("##syncSoundOptions", soundAnchor);
        if(UiTheme.BeginPopup("##syncSoundOptions", 290f * s)) {
            ImGui.TextColored(UiTheme.TextMuted, "插件音效设置");
            ImGui.Spacing();
            changed |= SoundOptions.Sound(config);
            UiTheme.EndPopup();
        }

        if(openPerms) UiTheme.OpenPopup("##syncPermissions", permsAnchor);
        var vpSize = ImGui.GetMainViewport().Size;
        var permContentW = MathF.Round(MathF.Min(MathF.Max(430f * s, vpSize.X * 0.28f), MathF.Max(340f * s, vpSize.X - 64f * s)));
        var permMaxH = MathF.Max(260f * s, vpSize.Y - 120f * s);
        if(UiTheme.BeginPopup("##syncPermissions", permContentW + MathF.Round(22f * s))) {
            var bodyH = syncPermContentH > 1f ? MathF.Min(syncPermContentH, permMaxH) : MathF.Min(560f * s, permMaxH);
            var needsScroll = syncPermContentH > permMaxH + 2f;
            var childFlags = needsScroll ? ImGuiWindowFlags.None : (ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
            if(ImGui.BeginChild("##syncPermBody", new Vector2(permContentW, bodyH), false, childFlags)) {
                var startY = ImGui.GetCursorPosY();
                ImGui.BeginDisabled(!config.Enabled);
                changed |= drawConsent(config);
                ImGui.EndDisabled();
                syncPermContentH = MathF.Max(140f * s, MathF.Ceiling(ImGui.GetCursorPosY() - startY + 8f * s));
            }
            ImGui.EndChild();
            UiTheme.EndPopup();
        }

        if(!config.SyncEnabled) return changed;

        ImGui.Spacing();
        var availW = MathF.Floor(UiTheme.InnerAvailWidth);
        var buttonWidth = MathF.Round(MathF.Max(96f * s, ImGui.CalcTextSize("添加配对").X + 34f * s));
        var hasSearch = pairSearch.Length > 0;
        var clearSide = MathF.Round(24f * s);
        var gap = MathF.Round(8f * s);
        var fieldWidth = MathF.Max(110f * s, availW - buttonWidth - gap - (hasSearch ? clearSide + MathF.Round(4f * s) : 0f));

        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(24f * s), MathF.Round(5f * s)));
        var start = UiTheme.Snap(ImGui.GetCursorScreenPos());
        ImGui.SetNextItemWidth(fieldWidth);
        var searchChanged = ImGui.InputTextWithHint("##pairsearch", "搜索名字、备注或同步码", ref pairSearch, 60);
        var height = ImGui.GetFrameHeight();
        ImGui.PopStyleVar();
        UiTheme.DrawIcon(ImGui.GetWindowDrawList(), FontAwesomeIcon.Search, start + new Vector2(MathF.Round(12f * s), height * 0.5f), UiTheme.TextMuted);
        if(hasSearch) {
            ImGui.SameLine(0, MathF.Round(4f * s));
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round((height - clearSide) * 0.5f));
            if(SyncIcon("clearSearch", FontAwesomeIcon.Times, "清除搜索", UiTheme.TextMuted)) {
                pairSearch = string.Empty;
                searchChanged = true;
            }
        }
        ImGui.SameLine(0, gap);
        if(UiTheme.SoftButton("toggleAdd", addingPair ? "收起" : "添加配对", addingPair ? FontAwesomeIcon.Minus : FontAwesomeIcon.Plus,
            buttonWidth, height, primary: !addingPair)) {
            addingPair = !addingPair;
            addPairProblem = string.Empty;
        }
        UiTheme.Collapsible("sync_add_pair", addingPair, () => { changed |= DrawAddPair(); });

        ImGui.Spacing();
        changed |= lists.DrawSyncRoster(pairSearch, searchChanged);
        return changed;
    }

    private bool DrawAddPair() {
        var changed = false;
        using var card = UiTheme.Card("addPair", UiTheme.CurrentDark);
        ImGui.TextColored(UiTheme.TextMuted, "双方互相添加同步码后即可配对。");
        var width = UiTheme.InnerAvailWidth;
        var buttonWidth = MathF.Round(ImGui.CalcTextSize("确认添加").X + 24f * UiScale);
        ImGui.SetNextItemWidth(MathF.Max(120f * UiScale, width - buttonWidth - ImGui.GetStyle().ItemSpacing.X));
        var enter = ImGui.InputTextWithHint("##addpair", "XXXXX-XXXXX", ref addPairText, 16, ImGuiInputTextFlags.EnterReturnsTrue);
        if(ImGui.IsItemEdited()) addPairProblem = string.Empty;
        ImGui.SameLine();
        if(UiTheme.SoftButton("submit", "确认添加", width: buttonWidth, primary: true) || enter) {
            var uid = CleanUid(addPairText);
            addPairProblem = serverLink.AddDirectPair(uid);
            if(addPairProblem.Length == 0) {
                addPairText = string.Empty;
                pairSearch = string.Empty;
                addingPair = false;
                lists.OpenDirectGroup();
                changed = true;
            }
        }
        if(addPairProblem.Length > 0) ImGui.TextColored(UiTheme.Danger, addPairProblem);
        return changed;
    }
}
