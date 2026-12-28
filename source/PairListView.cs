using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class Look {
    internal static void CardFieldBegin() {
        ImGui.PushStyleColor(ImGuiCol.FrameBg, ImGui.GetColorU32(ImGuiCol.WindowBg));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
    }

    internal static void CardFieldEnd() { ImGui.PopStyleVar(); ImGui.PopStyleColor(); }

    internal static float IconButtonWidth(FontAwesomeIcon icon) {
        float width;
        using(SharpFonts.Icon()) width = ImGui.CalcTextSize(icon.ToIconString()).X;
        return width + ImGui.GetStyle().FramePadding.X * 2;
    }

    internal static float PairButtonWidth() => MathF.Ceiling(ImGui.GetFrameHeight() * 1.25f);

    internal static float PairButtonsWidth() =>
        3 * PairButtonWidth() + 2 * ImGui.GetStyle().ItemSpacing.X;

    internal static bool PairButton(string id, FontAwesomeIcon icon, Vector4? tint = null, float width = 0) {
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(width > 0 ? width : PairButtonWidth(), ImGui.GetFrameHeight());
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if(hovered || ImGui.IsItemActive()) {
            var bg = ImGui.IsItemActive() ? ChromeActive : ChromeHover;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), 4 * UiScale);
        }
        IconText(draw, at + size / 2, icon, tint ?? (hovered ? UiTheme.Text : UiTheme.TextSoft), 0.92f);
        return clicked;
    }

    internal static bool PairPauseButton(bool paused) =>
        PairButton("pause", paused ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause, paused ? Amber : null);

    internal static bool BeginPairsTable(string id, bool direct) {
        const ImGuiTableFlags flags = ImGuiTableFlags.SizingFixedFit;
        if(!ImGui.BeginTable(id, direct ? 4 : 3, flags, new Vector2(ImGui.GetContentRegionAvail().X, 0))) return false;
        ImGui.TableSetupColumn("名称", ImGuiTableColumnFlags.WidthStretch);
        if(direct) ImGui.TableSetupColumn("同步码", ImGuiTableColumnFlags.WidthFixed, ImGui.CalcTextSize("WWWWW-WWWWW").X * 0.85f);
        ImGui.TableSetupColumn("状态", ImGuiTableColumnFlags.WidthFixed, PairStatusWidth());
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, PairButtonsWidth());
        return true;
    }

    /// <summary>A small button with an icon (FontAwesome) on it - tinted, if a colour's given.</summary>
    internal static bool IconButton(string id, FontAwesomeIcon icon, Vector4? tint = null, float width = 0) {
        using var iconFont = SharpFonts.Icon();
        if(tint is { } colour) ImGui.PushStyleColor(ImGuiCol.Text, colour);
        try { return ImGui.Button($"{icon.ToIconString()}##{id}", new Vector2(width, 0)); }
        finally { if(tint != null) ImGui.PopStyleColor(); }
    }

    internal static float PairLabelInset => ImGui.GetFrameHeight() + 7 * UiScale;

    internal static void EmptyPairList(string text) {
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + PairLabelInset);
        ImGui.TextDisabled(text);
    }

    internal static float PairStatusWidth() => 3 * ImGui.GetFrameHeight();

    internal static void PairStatus(bool paused, bool online) {
        var at = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var x = at.X + PairStatusWidth() + ImGui.GetStyle().CellPadding.X * 0.5f;
        ImGui.GetWindowDrawList().AddLine(new Vector2(x, at.Y + height * 0.15f), new Vector2(x, at.Y + height * 0.85f),
            ImGui.GetColorU32(UiTheme.BorderSubtle), UiScale);
        ImGui.AlignTextToFramePadding();
        var icon = paused ? FontAwesomeIcon.Pause : FontAwesomeIcon.User;
        var color = paused ? UiTheme.Warning : online ? UiTheme.Success : UiTheme.TextMuted;
        PairGlyph(icon, color);
        if(ImGui.IsItemHovered()) PluginTip.Text(paused ? "已暂停" : online ? "在线" : "离线");
    }

    internal static void PairGlyph(FontAwesomeIcon icon, Vector4 color) {
        using(SharpFonts.Icon()) ImGui.TextColored(color, icon.ToIconString());
    }

    internal static void BeginPairRow(float width) {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        var padding = ImGui.GetStyle().CellPadding;
        var top = ImGui.GetCursorScreenPos() - padding;
        var bottom = top + new Vector2(width, ImGui.GetFrameHeight() + 2 * padding.Y);
        if(ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(top, bottom, false))
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(UiTheme.TileHover with { W = 0.45f }));
    }

    internal static bool PairName(string name, float labelX) {
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(MathF.Max(1f, ImGui.GetContentRegionAvail().X), ImGui.GetFrameHeight());
        var clicked = ImGui.InvisibleButton("##name", size);
        at.X = labelX;
        var color = name.Length == 0 ? ImGuiCol.TextDisabled : ImGuiCol.Text;
        ImGui.GetWindowDrawList().AddText(at + new Vector2(0, (size.Y - ImGui.GetTextLineHeight()) / 2),
            ImGui.GetColorU32(color), name.Length == 0 ? "添加备注" : name);
        return clicked;
    }

    internal static void PairCode(string uid) {
        var code = FormatUid(uid);
        var at = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var textSize = ImGui.CalcTextSize(code) * 0.85f;
        var copied = ImGui.InvisibleButton("##copycode", new Vector2(textSize.X, height));
        if(copied) ImGui.SetClipboardText(code);
        var hovered = ImGui.IsItemHovered();
        BigText(ImGui.GetWindowDrawList(), at + new Vector2(0, (height - textSize.Y) / 2), code,
            hovered ? UiTheme.Highlight : UiTheme.TextMuted, 0.85f);
        if(copied) PluginTip.Text("已复制！");
        else if(hovered) PluginTip.Action("复制同步码");
    }
}

/// <summary>Display status of a pair row in the sync list: online, offline, or paused.</summary>
internal enum PairState { Online, Offline, Paused }

/// <summary>Snapshot of one direct or auto pair displayed as a card in the pair list view.</summary>
internal readonly record struct PairRow(string Ident, string Name, nint Address, PairState Status, SyncPair? Direct = null, bool CustomPermissions = false) {
    internal string AudioKey => Direct?.Uid ?? Ident;
}

/// <summary>Draws the searchable ui-purple card roster for visible, direct, and configured auto pairs with inline permissions.</summary>
internal sealed class PairListView(Settings config, PairRoster pairRoster, PairList pairList, AutoPairs autoPairs,
    PairSounds pairSounds, Consents consents, ServerLink serverLink, Dictionary<string, nint> byIdent, PairSettingsMenu menu, PairAudioUi audio) {
    private bool visibleOpen = true, directOpen = true, configuredOpen;
    private string expandedPair = string.Empty;
    private string pairNoteDraft = string.Empty;

    private readonly List<PairRow> visiblePairs = new(), configuredPairs = new();
    private readonly List<SyncPair> directRows = new();
    private readonly HashSet<string> listedIdents = new();
    private readonly HashSet<string> directUids = new();

    internal void OpenDirectGroup() => directOpen = true;

    internal bool BeginFrame(float actual, bool dragging) => false;
    internal (float Min, float Max) Measure(float total, float screen) => (MathF.Round(MathF.Min(total, screen)), MathF.Round(MathF.Min(total, screen)));

    internal bool DrawPairViewport(string pairSearch, bool searchChanged) => DrawSyncRoster(pairSearch, searchChanged);

    // Code pins and saved preferences identify a character, but only live Slappy presence
    // qualifies a nearby actor for Visible and its bulk audio controls.
    private void CollectPairRows(string find) {
        visiblePairs.Clear();
        configuredPairs.Clear();
        listedIdents.Clear();
        directUids.Clear();
        var now = DateTime.UtcNow;
        foreach(var pair in config.SyncPairs) {
            directUids.Add(pair.Uid);
            if(!pairRoster.Peers.TryGetValue(pair.Uid, out var peer) || !peer.Online || peer.Ident.Length == 0 ||
               !byIdent.TryGetValue(peer.Ident, out var address) || address == 0 || !listedIdents.Add(peer.Ident)) continue;
            var name = autoPairs.NearbyName(peer.Ident, address, pair.Note);
            if(find.Length == 0 || DirectMatch(pair, find, name))
                visiblePairs.Add(new(peer.Ident, name, address, pair.Paused ? PairState.Paused : PairState.Online, pair));
        }

        var autoNames = pairSounds.AutoNames;
        foreach(var uid in pairRoster.AutoUids) {
            if(!pairRoster.AutoOnly(uid) || !pairRoster.Peers.TryGetValue(uid, out var peer) || !peer.Online || peer.Ident.Length == 0) continue;
            AddAuto(peer.Ident, pairList.AutoPrefFor(peer.Ident), true);
        }
        foreach(var pref in config.AutoPairPrefs) AddAuto(pref.Ident, pref, false);
        foreach(var ident in autoNames.Keys) AddAuto(ident, null, false);

        void AddAuto(string ident, AutoPairPref? pref, bool online) {
            if(!listedIdents.Add(ident)) return;
            if(config.CodePins.TryGetValue(ident, out var pin) && directUids.Contains(pin.Uid) &&
                (now - pin.Seen).TotalDays < KnownCodes.PinDays) return;
            var paused = pref?.Paused == true;
            var custom = pref != null && pairList.AutoPrefSet(pref);
            var configured = paused || custom || pairSounds.Override(ident).HasValue;
            if(!online && !configured) return;
            byIdent.TryGetValue(ident, out var address);
            var fallback = pref?.Name is { Length: > 0 } saved ? saved : autoNames.GetValueOrDefault(ident, "某位玩家");
            var name = autoPairs.NearbyName(ident, address, fallback);
            if(find.Length != 0 && !name.Contains(find, StringComparison.OrdinalIgnoreCase)) return;
            var row = new PairRow(ident, name, address, paused ? PairState.Paused : online ? PairState.Online : PairState.Offline, CustomPermissions: custom);
            if(online && address != 0) visiblePairs.Add(row);
            if(configured) configuredPairs.Add(row);
        }

        static int Compare(PairRow a, PairRow b) => a.Status != b.Status ? (int)a.Status - (int)b.Status :
            string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        visiblePairs.Sort(Compare);
        configuredPairs.Sort(Compare);
    }

    internal static bool DirectMatch(SyncPair pair, string find, string name) =>
        name.Contains(find, StringComparison.OrdinalIgnoreCase) || pair.Note.Contains(find, StringComparison.OrdinalIgnoreCase) ||
        pair.Uid.Contains(find, StringComparison.OrdinalIgnoreCase) || FormatUid(pair.Uid).Contains(find, StringComparison.OrdinalIgnoreCase);

    internal bool DrawSyncRoster(string pairSearch, bool searchChanged) {
        var find = pairSearch.Trim();
        var searching = find.Length > 0;
        CollectPairRows(find);

        // Stable partition without rearranging the saved list or moving a row during a click.
        var direct = directRows;
        direct.Clear();
        foreach(var pair in config.SyncPairs)
            if(!pair.Paused && (!searching || DirectMatch(pair, find, DirectName(pair)))) direct.Add(pair);
        foreach(var pair in config.SyncPairs)
            if(pair.Paused && (!searching || DirectMatch(pair, find, DirectName(pair)))) direct.Add(pair);

        var changed = false;
        SyncPair? remove = null;

        // 1. Visible pairs (nearby online direct + auto pairs)
        var visOnline = visiblePairs.Count(r => r.Status == PairState.Online);
        var visMuted = audio.VisibleMuted(visiblePairs);
        if((!searching || visiblePairs.Count > 0) && SyncGroup("可见配对", $"{visOnline}/{visiblePairs.Count}", ref visibleOpen, searching,
            ("visibleSound", visMuted, visiblePairs.Count == 0,
                (visMuted ? "取消静音当前可见配对" : "静音当前可见配对") + "\n仅修改当前列表中玩家的个人音效设置，会受搜索筛选影响。",
                () => { audio.SetVisibleMuted(visiblePairs, !visMuted); pairSounds.Refresh(); changed = true; }))) {
            if(visiblePairs.Count == 0) ImGui.TextColored(UiTheme.TextMuted, "附近暂无可见配对。");
            foreach(var row in visiblePairs) {
                if(row.Direct is { } dpair) changed |= DrawDirectPairCard(dpair, "vis_", row.Address, ref remove);
                else changed |= DrawAutoPairCard(row, "vis_", false);
            }
        }

        // 2. Direct pairs (unpaused first, paused after)
        ImGui.Spacing();
        var dirOnline = direct.Count(DirectOnline);
        var dirMuted = pairSounds.DirectMuted;
        if((!searching || direct.Count > 0) && SyncGroup("直接配对", $"{dirOnline}/{direct.Count}", ref directOpen, searching,
            ("directSound", dirMuted, false,
                (dirMuted ? "取消静音直接配对" : "静音直接配对") + "\n单人音效设置优先级更高。",
                () => { pairSounds.DirectMuted = !dirMuted; pairSounds.Refresh(); changed = true; }))) {
            if(direct.Count == 0) ImGui.TextColored(UiTheme.TextMuted, "还没有配对。点击「添加配对」输入好友的同步码。");
            foreach(var pair in direct) {
                nint addr = pairRoster.Peers.TryGetValue(pair.Uid, out var peer) && peer.Online && peer.Ident.Length > 0 && byIdent.TryGetValue(peer.Ident, out var found) ? found : 0;
                changed |= DrawDirectPairCard(pair, "dir_", addr, ref remove);
            }
        }
        if(remove != null) {
            if(expandedPair == remove.Uid) expandedPair = string.Empty;
            serverLink.RemoveDirectPair(remove);
            pairSounds.Refresh();
            changed = true;
        }

        // 3. Configured auto-pairs
        if(config.AutoPair && !searching) {
            ImGui.Spacing();
            ImGui.TextColored(UiTheme.TextMuted, autoPairs.Found.Count > 0 ? $"自动配对来源：{string.Join(" / ", autoPairs.Found.Distinct())}" : "未检测到受支持的同步插件");
        }
        if(configuredPairs.Count > 0) {
            var cfgOnline = configuredPairs.Count(r => r.Status == PairState.Online);
            if(SyncGroup("已配置的自动配对", $"{cfgOnline}/{configuredPairs.Count}", ref configuredOpen, searching)) {
                foreach(var row in configuredPairs)
                    changed |= DrawAutoPairCard(row, "cfg_", true);
            }
        }

        if(searching && visiblePairs.Count == 0 && direct.Count == 0 && configuredPairs.Count == 0)
            ImGui.TextColored(UiTheme.TextMuted, "没有匹配的配对。");

        return changed;
    }

    private static bool SyncGroup(string title, string count, ref bool open, bool searching,
        (string Id, bool Muted, bool Disabled, string Tip, Action Toggle)? mute = null) {
        var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        if(searching) {
            ImGui.TextUnformatted($"{title}   {count}");
            open = true;
        } else {
            ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiTheme.AccentSoft);
            if(ImGui.Button($"{title}   {count}###{title}")) open = !open;
            ImGui.PopStyleColor(2);
            ImGui.SameLine(0, 0);
            if(SyncToolbar.SyncIcon(title, open ? FontAwesomeIcon.CaretDown : FontAwesomeIcon.CaretRight, open ? "收起" : "展开", UiTheme.TextMuted)) open = !open;
        }
        if(mute is { } m) {
            var iconSide = MathF.Round(24f * UiScale);
            var endY = ImGui.GetCursorScreenPos().Y;
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X + MathF.Max(0f, width - iconSide), rowAt.Y));
            ImGui.BeginDisabled(m.Disabled);
            if(SyncToolbar.SyncIcon(m.Id, m.Muted ? FontAwesomeIcon.VolumeMute : FontAwesomeIcon.VolumeUp, m.Tip, m.Muted ? UiTheme.Danger : UiTheme.TextMuted))
                m.Toggle();
            ImGui.EndDisabled();
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X, MathF.Max(endY, rowAt.Y + iconSide + ImGui.GetStyle().ItemSpacing.Y)));
        }
        return searching || open;
    }

    private static void TargetPair(nint address) {
        foreach(var obj in Objects) if(obj.Address == address) { Targets.Target = obj; break; }
    }

    private bool DirectOnline(SyncPair pair) =>
        !pair.Paused && pairRoster.Peers.TryGetValue(pair.Uid, out var peer) && peer.Online;

    // Reuse the identity index, never scan the object table for each row.
    private string DirectName(SyncPair pair) =>
        pairRoster.Peers.TryGetValue(pair.Uid, out var peer) && byIdent.TryGetValue(peer.Ident, out var address) ? Presence.NameAt(address, peer.Ident) ?? string.Empty : string.Empty;

    private bool DrawDirectPairCard(SyncPair pair, string idPrefix, nint address, ref SyncPair? remove) {
        var changed = false;
        ImGui.PushID(idPrefix + pair.Uid);
        using(UiTheme.Card(idPrefix + pair.Uid, UiTheme.CurrentDark, 12)) {
            var liveName = DirectName(pair);
            var name = liveName.Length > 0 ? liveName : string.IsNullOrWhiteSpace(pair.Note) ? FormatUid(pair.Uid) : pair.Note.Trim();
            var online = DirectOnline(pair);
            var choices = consents.ReadChoices(pair, null);
            var customized = (choices with { Paused = false }) != consents.ReadChoices(null, null);
            var muted = pairSounds.Muted(pair.Uid, true, customized);
            var (pauseClicked, muteClicked, muteReset, soundMuted) = DrawPairHeader(
                pair.Uid, name, pair.Paused ? 1 : online ? 0 : 2, hasMore: true, address: address,
                muted: muted, customized: customized, choices: choices);
            if(soundMuted) {
                pairSounds.Mute(pair.Uid, true, null);
                pairSounds.Refresh();
                changed = true;
            }
            if(pauseClicked) {
                serverLink.SetDirectPaused(pair, !pair.Paused);
                changed = true;
            }
            if(muteClicked || muteReset) {
                pairSounds.Mute(pair.Uid, muteReset ? null : !muted, null);
                pairSounds.Refresh();
                changed = true;
            }
            changed |= DrawPairMenu(pair, ref remove);
            UiTheme.Collapsible(idPrefix + "pair_perm_" + pair.Uid, expandedPair == pair.Uid, () => {
                changed |= DrawPairPermissions(pair.Uid, pair, name, idPrefix + "dir_" + pair.Uid);
            });
        }
        ImGui.PopID();
        return changed;
    }

    private bool DrawAutoPairCard(PairRow row, string idPrefix, bool configured) {
        var changed = false;
        ImGui.PushID(idPrefix + row.Ident);
        using(UiTheme.Card(idPrefix + row.Ident, UiTheme.CurrentDark, 12)) {
            var paused = row.Status == PairState.Paused;
            var statusInt = paused ? 1 : row.Status == PairState.Online ? 0 : 2;
            var choices = consents.ReadChoices(null, pairList.AutoPrefShown(row.Ident));
            var customized = (choices with { Paused = false }) != consents.ReadChoices(null, null);
            var hasCustom = row.CustomPermissions || paused || customized || pairSounds.Override(row.Ident).HasValue;
            var muted = pairSounds.Muted(row.Ident, false, row.CustomPermissions || customized);
            var (pauseClicked, muteClicked, muteReset, soundMuted) = DrawPairHeader(
                row.Ident, row.Name, statusInt, hasMore: hasCustom, address: row.Address,
                muted: muted, customized: customized, choices: choices);
            if(soundMuted) {
                pairSounds.Mute(row.Ident, true, row.Name);
                pairSounds.Refresh();
                changed = true;
            }
            if(pauseClicked) {
                serverLink.SetAutoPaused(pairList.AutoPrefMake(row.Ident, row.Name), !paused);
                changed = true;
            }
            if(muteClicked || muteReset) {
                pairSounds.Mute(row.Ident, muteReset ? null : !muted, row.Name);
                pairSounds.Refresh();
                changed = true;
            }
            if(hasCustom) {
                ImGui.SameLine(0, 4 * UiScale);
                if(SyncToolbar.SyncIcon("forget", FontAwesomeIcon.Redo, "清除个人设置并取消暂停", UiTheme.TextMuted))
                    UiTheme.OpenPopup("forgetAuto");
                if(ConfirmPairAction("forgetAuto", row.Name, "清除个人设置并取消暂停？", "清除")) {
                    pairSounds.Stop(row.Ident);
                    serverLink.ResetAutoPair(row.Ident);
                    pairSounds.Refresh();
                    if(expandedPair == row.Ident) expandedPair = string.Empty;
                    changed = true;
                }
            }
            UiTheme.Collapsible(idPrefix + "auto_perm_" + row.Ident, expandedPair == row.Ident, () => {
                changed |= DrawPairPermissions(row.Ident, null, row.Name, idPrefix + "auto_" + row.Ident);
            });
        }
        ImGui.PopID();
        return changed;
    }

    private (bool Pause, bool Mute, bool MuteReset, bool SoundMuted) DrawPairHeader(
        string key, string name, int status, bool hasMore, nint address, bool muted, bool customized, Consents.PairChoices choices) {
        var s = UiScale;
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var left = ImGui.GetCursorPosX();
        var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var actionWidth = MathF.Round(ImGui.CalcTextSize("授权").X + 34f * s);
        var iconSide = MathF.Round(24f * s);
        var iconGap = MathF.Round(4f * s);

        var heardUntil = !muted ? pairSounds.HeardUntil(key) : 0;
        var heardAge = heardUntil > 0 ? Environment.TickCount64 - heardUntil : long.MaxValue;
        var showHeard = !muted && heardUntil > 0 && heardAge < 30000;
        var badgeCount = (showHeard ? 1 : 0) + (customized ? 1 : 0);
        var badgeSide = MathF.Round(20f * s);
        var badgesW = badgeCount > 0 ? badgeCount * badgeSide + (badgeCount - 1) * MathF.Round(2f * s) + MathF.Round(4f * s) : 0f;

        var buttons = actionWidth + (hasMore ? iconSide * 3 + iconGap * 3 : iconSide * 2 + iconGap * 2);
        var label = status == 1 ? "已暂停" : status == 2 ? "离线" : "在线";
        var color = status == 1 ? UiTheme.Warning : status == 2 ? UiTheme.TextMuted : UiTheme.Success;
        var labelSize = ImGui.CalcTextSize(label);
        var nameSize = ImGui.CalcTextSize(name);
        var inline = width >= buttons + badgesW + labelSize.X + 110f * s;
        var height = MathF.Round(26f * s);
        var identityWidth = inline ? MathF.Max(60f * s, width - buttons - badgesW - MathF.Round(6f * s)) : MathF.Max(60f * s, width - badgesW);
        var nameWidth = MathF.Max(1f, identityWidth - labelSize.X - MathF.Round(52f * s));
        var avatarR = MathF.Round(12f * s);
        var center = pos + new Vector2(avatarR, height * 0.5f);
        var draw = ImGui.GetWindowDrawList();

        if(address != 0) {
            if(ImGui.InvisibleButton("##target", new Vector2(identityWidth, height))) TargetPair(address);
        } else ImGui.Dummy(new Vector2(identityWidth, height));
        UiTheme.Hint(address != 0 ? $"{name}\n点击选中对方" : key.Length == 10 ? $"{name}\n{FormatUid(key)}" : name);

        if(ImGui.IsItemVisible()) {
            draw.AddCircleFilled(center, avatarR, ImGui.GetColorU32(UiTheme.AccentSoft), 18);
            draw.AddCircle(center, avatarR, ImGui.GetColorU32(UiTheme.Border), 18, 1f);
            var first = name.Length == 0 ? "?" : StringInfo.GetNextTextElement(name);
            draw.AddText(UiTheme.Snap(center - ImGui.CalcTextSize(first) * 0.5f), ImGui.GetColorU32(UiTheme.Highlight), first);
            var textAt = UiTheme.Snap(pos + new Vector2(avatarR * 2f + 8f * s, (height - nameSize.Y) * 0.5f));
            draw.PushClipRect(textAt, textAt + new Vector2(nameWidth, nameSize.Y + 2f), true);
            draw.AddText(textAt, ImGui.GetColorU32(UiTheme.Text), name);
            draw.PopClipRect();
            var dot = new Vector2(textAt.X + MathF.Min(nameWidth, nameSize.X) + MathF.Round(10f * s), center.Y);
            draw.AddCircleFilled(dot, MathF.Round(2.8f * s), ImGui.GetColorU32(color), 10);
            draw.AddText(UiTheme.Snap(dot + new Vector2(7f * s, -labelSize.Y * 0.5f)), ImGui.GetColorU32(color), label);
        }

        // Optional status badges: recent sound activity & custom permission summary
        var soundMuted = false;
        if(badgeCount > 0) {
            var badgeX = pos.X + (inline ? width - buttons - badgesW : width - badgesW);
            var badgeY = MathF.Floor(pos.Y + (height - badgeSide) * 0.5f);
            if(showHeard) {
                ImGui.SetCursorScreenPos(new Vector2(badgeX, badgeY));
                if(ImGui.InvisibleButton("##heardNow", new Vector2(badgeSide, badgeSide))) soundMuted = true;
                var hov = ImGui.IsItemHovered();
                UiTheme.DrawIcon(draw, FontAwesomeIcon.VolumeUp, new Vector2(badgeX + badgeSide * 0.5f, badgeY + badgeSide * 0.5f),
                    hov ? UiTheme.Highlight : UiTheme.Success, 0.88f);
                if(hov) {
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                    var activity = heardAge <= 0 ? "正在播放音效" : $"上次发声于 {Math.Max(1, heardAge / 1000)} 秒前";
                    PluginTip.Show(activity, null, ("静音该玩家", "左键"));
                }
                badgeX += badgeSide + MathF.Round(2f * s);
            }
            if(customized) {
                ImGui.SetCursorScreenPos(new Vector2(badgeX, badgeY));
                ImGui.Dummy(new Vector2(badgeSide, badgeSide));
                UiTheme.DrawIcon(draw, FontAwesomeIcon.InfoCircle, new Vector2(badgeX + badgeSide * 0.5f, badgeY + badgeSide * 0.5f),
                    UiTheme.Warning, 0.88f);
                if(ImGui.IsItemHovered()) {
                    PluginTip.Begin();
                    using(SharpFonts.Icon()) ImGui.TextUnformatted(FontAwesomeIcon.UserShield.ToIconString());
                    ImGui.SameLine();
                    ImGui.TextUnformatted("自定义配对权限");
                    audio.DrawPermissionSummary(choices);
                    PluginTip.End();
                }
            }
        }

        if(inline) ImGui.SetCursorScreenPos(new Vector2(pos.X + MathF.Max(0f, width - buttons), pos.Y));
        else {
            ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + height + ImGui.GetStyle().ItemSpacing.Y));
            ImGui.SetCursorPosX(left + MathF.Max(0f, width - buttons));
        }

        var isExpanded = expandedPair == key;
        if(UiTheme.SoftButton("permissions", "授权", FontAwesomeIcon.ShieldAlt, actionWidth, height, primary: isExpanded))
            expandedPair = isExpanded ? string.Empty : key;
        UiTheme.Hint(isExpanded ? "收起个人授权" : "编辑个人授权");

        ImGui.SameLine(0, iconGap);
        var muteClicked = SyncToolbar.SyncIcon("mute", muted ? FontAwesomeIcon.VolumeMute : FontAwesomeIcon.VolumeUp, null,
            muted ? UiTheme.Danger : UiTheme.TextMuted);
        var muteReset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered())
            PluginTip.Show("配对音效", "仅影响你自己的听觉。", (muted ? "取消静音" : "静音", "左键"), ("恢复默认", "右键"));

        ImGui.SameLine(0, iconGap);
        var pauseClicked = SyncToolbar.SyncIcon("pause", status == 1 ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause,
            status == 1 ? "恢复同步" : "暂停同步（保留配对与个人设置）", status == 1 ? UiTheme.Warning : UiTheme.TextMuted);
        return (pauseClicked, muteClicked, muteReset, soundMuted);
    }

    private bool DrawPairMenu(SyncPair pair, ref SyncPair? remove) {
        var changed = false;
        ImGui.SameLine(0, 4 * UiScale);
        if(SyncToolbar.SyncIcon("more", FontAwesomeIcon.EllipsisH, "同步码、备注和删除", UiTheme.TextMuted)) {
            pairNoteDraft = pair.Note;
            UiTheme.OpenPopup("pairMenu");
        }
        var deleting = false;
        if(UiTheme.BeginPopup("pairMenu", 230f * UiScale)) {
            var uidText = FormatUid(pair.Uid);
            var uidRow = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var iconSide = MathF.Round(24f * UiScale);
            UiTheme.CenteredTextAt(uidRow, iconSide, uidText);
            ImGui.SetCursorScreenPos(new Vector2(uidRow.X + ImGui.CalcTextSize(uidText).X + ImGui.GetStyle().ItemSpacing.X, uidRow.Y));
            if(SyncToolbar.SyncIcon("copyPeer", FontAwesomeIcon.Copy, "复制对方的同步码", UiTheme.Accent)) ImGui.SetClipboardText(uidText);
            ImGui.SetCursorScreenPos(new Vector2(uidRow.X, uidRow.Y + iconSide + ImGui.GetStyle().ItemSpacing.Y));
            ImGui.SetNextItemWidth(210 * UiScale);
            var enter = ImGui.InputTextWithHint("##note", "名字 / 备注", ref pairNoteDraft, 40, ImGuiInputTextFlags.EnterReturnsTrue);
            if(UiTheme.SoftButton("saveNote", "保存备注", width: 210 * UiScale) || enter) {
                changed |= PairList.SetPairNote(pair, pairNoteDraft);
                UiTheme.CloseCurrentPopup();
            }
            ImGui.Separator();
            if(UiTheme.SoftButton("remove", "删除配对", FontAwesomeIcon.Trash, 210 * UiScale, danger: true)) {
                deleting = true;
                UiTheme.CloseCurrentPopup();
            }
            UiTheme.EndPopup();
        }
        if(deleting) UiTheme.OpenPopup("removePair");
        var who = string.IsNullOrWhiteSpace(pair.Note) ? FormatUid(pair.Uid) : $"{pair.Note}   {FormatUid(pair.Uid)}";
        if(ConfirmPairAction("removePair", who, "删除配对后，需要重新互相添加同步码。", "删除")) remove = pair;
        return changed;
    }

    private static bool ConfirmPairAction(string id, string name, string message, string action) {
        if(!UiTheme.BeginPopup(id, 248f * UiScale)) return false;
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 240 * UiScale);
        ImGui.TextUnformatted(name);
        ImGui.TextColored(UiTheme.TextSoft, message);
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if(UiTheme.SoftButton("cancel", "取消", width: 108 * UiScale)) UiTheme.CloseCurrentPopup();
        ImGui.SameLine();
        var confirmed = UiTheme.SoftButton("confirm", action, width: 108 * UiScale, danger: true);
        if(confirmed) UiTheme.CloseCurrentPopup();
        UiTheme.EndPopup();
        return confirmed;
    }

    private bool DrawPairPermissions(string pairKey, SyncPair? direct, string name, string idPrefix) {
        var s = UiScale;
        var width = UiTheme.InnerAvailWidth;
        var left = ImGui.GetCursorPosX();
        var pos = ImGui.GetCursorScreenPos() + new Vector2(0, 5 * s);
        ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(width, 0), ImGui.GetColorU32(UiTheme.Border));
        ImGui.Dummy(new Vector2(0, 8 * s));

        // Drawing (including the closing animation) must not pin a copy of defaults into AutoPairPrefs.
        var pref = direct == null ? pairList.AutoPrefShown(pairKey) : null;
        var choices = consents.ReadChoices(direct, pref);
        var original = choices;

        var resetWidth = MathF.Round(ImGui.CalcTextSize("恢复默认").X + 20f * s);
        var title = $"允许 {name} 直接进行的互动";
        if(ImGui.CalcTextSize(title).X + resetWidth + 8f * s > width) title = "无需询问直接允许";
        var resetHeight = MathF.Round(26f * s);
        var titleRow = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var inlineReset = ImGui.CalcTextSize(title).X + resetWidth + 8f * s <= width;
        if(inlineReset) {
            UiTheme.CenteredTextAt(titleRow, resetHeight, title, UiTheme.TextMuted);
            ImGui.SetCursorScreenPos(new Vector2(titleRow.X + MathF.Max(0f, width - resetWidth), titleRow.Y));
        } else {
            ImGui.TextColored(UiTheme.TextMuted, title);
            ImGui.SetCursorPosX(left + MathF.Max(0f, width - resetWidth));
        }
        if(UiTheme.SoftButton("defaults", "恢复默认", width: resetWidth, height: resetHeight))
            UiTheme.OpenPopup("resetPermissions");
        var resetToDefaults = ConfirmPairAction("resetPermissions", name, "将此人的全部授权与音效恢复为默认设置？", "恢复");

        var adult = AdultOptions.AdultShown(config);
        var widestLabel = adult ? "18+ 抱姿与牵引绳" : "投掷物";
        var cellWidth = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(widestLabel).X + 12f * s;
        var columns = Math.Clamp((int)(width / MathF.Max(1f, cellWidth)), 1, 3);
        var index = 0;

        void Permission(string label, string tip, ref bool value) {
            var column = index++ % columns;
            if(column != 0) {
                ImGui.SameLine();
                ImGui.SetCursorPosX(left + column * width / columns);
            }
            ImGui.Checkbox(label, ref value);
            ConsentTip(tip);
        }

        Permission("牵手", "Hands", ref choices.Hands);
        Permission("抱起", "Carry", ref choices.Carry);
        Permission("亲吻", "Kiss", ref choices.Kiss);
        Permission("牵引绳", "Leash", ref choices.Leash);
        Permission("触碰", "Touch", ref choices.Touch);
        Permission("投掷物", "Thrown items", ref choices.Throws);
        if(adult) {
            Permission("18+ 抱姿与牵引绳", "18+", ref choices.Lewd);
            Permission("脱衣", "Undress", ref choices.Undress);
            Permission("DPS", "DPS", ref choices.Dps);
            Permission("18+ 液体", "18+ fluids", ref choices.Fluids);
        }

        ImGui.Spacing();
        menu.PairEmoteOverride(ref choices.PairEmotes, width, idPrefix + "_em");
        ImGui.Spacing();
        menu.AnimSyncOverride(pairKey, ref choices.AnimSync, width, idPrefix + "_anim");

        if(resetToDefaults) {
            var paused = choices.Paused;
            choices = consents.ReadChoices(null, null) with { Paused = paused };
            pairSounds.SetOverride(pairKey, null);
            if(direct != null && pairSounds.DirectMuted) pairSounds.Stop(pairKey);
            pairSounds.Refresh();
            if(direct != null) {
                consents.SetPermissions(direct, pairKey, name, choices);
            } else if(pairList.AutoPrefFor(pairKey) is { } existing) {
                if(!existing.Paused) serverLink.ResetAutoPair(pairKey);
                else {
                    consents.SetPermissions(null, pairKey, name, choices);
                    existing.Own = 0;
                }
            }
            return true;
        }

        if(choices == original || expandedPair != pairKey) return false;
        consents.SetPermissions(direct, pairKey, name, choices);
        return true;
    }
}
