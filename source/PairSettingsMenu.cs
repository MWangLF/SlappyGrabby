using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class Look {
    internal static FontAwesomeIcon PermissionIcon(string name) => name switch {
        "Hands" or "牵手" => FontAwesomeIcon.HandHoldingHeart,
        "Leash" or "牵引绳" or "18+" => FontAwesomeIcon.Link,
        "Carry" or "抱起" => FontAwesomeIcon.PeopleCarry,
        "Kiss" or "亲吻" => FontAwesomeIcon.Kiss,
        "Undress" or "脱衣" => FontAwesomeIcon.Tshirt,
        "DPS" => FontAwesomeIcon.Fire,
        "Choke" or "掐颈" => FontAwesomeIcon.HandRock,
        "双人动作" => FontAwesomeIcon.UserFriends,
        "动画同步" => FontAwesomeIcon.Film,
        "Touch" or "触碰" => FontAwesomeIcon.HandPointer,
        "Thrown items" or "Throws" or "投掷物" => FontAwesomeIcon.BaseballBall,
        "18+ fluids" or "Fluids" or "18+ 液体" => FontAwesomeIcon.Tint,
        _ => FontAwesomeIcon.UserShield,
    };

    internal static bool PermissionCheck(string label, FontAwesomeIcon icon, ref bool value) {
        var at = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var gap = ImGui.GetStyle().ItemInnerSpacing;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(height + 2 * gap.X, gap.Y));
        var changed = UiToggle(label, ref value);
        ImGui.PopStyleVar();
        var center = at + new Vector2(ToggleWidth + height / 2 + gap.X, height / 2);
        IconText(ImGui.GetWindowDrawList(), center, icon, ImGui.GetStyle().Colors[(int)ImGuiCol.Text], 0.85f);
        return changed;
    }
}

/// <summary>Draws the cog popup menu for toggling a pair's permissions, emote policies, and unpair actions.</summary>
internal sealed class PairSettingsMenu(Settings config, PairList pairList, PairSounds pairSounds, Consents consents,
    AnimationSync animationSync, PairSettingsMenu.PolicySwitch emoteSwitch, PairSettingsMenu.PolicySwitch animSwitch) {
    internal delegate bool PolicySwitch(ref Settings.EmotePolicy value, float width);

    internal bool PairEmoteOverride(ref Settings.EmotePolicy? policy, float width, string id = "PairEmoteOverride") {
        ImGui.TextColored(UiTheme.TextMuted, policy.HasValue ? "双人动作" : "双人动作（默认）");
        ImGui.PushID(id);
        var value = policy ?? config.PairEmotes;
        var changed = emoteSwitch(ref value, width);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("双人动作", "仅对来自此玩家的邀请生效。",
            ("设置权限", "左键"), ("使用默认", "右键"));
        ImGui.PopID();
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    internal bool AnimSyncOverride(string key, ref Settings.EmotePolicy? policy, float width, string id = "AnimSyncOverride") {
        ImGui.TextColored(UiTheme.TextMuted, policy.HasValue ? "动画同步" : "动画同步（默认）");
        ImGui.PushID(id);
        var value = policy ?? config.AnimSync;
        var changed = animSwitch(ref value, width);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("动画同步", "该玩家通过 Plappy 向你发起的双人动画。" +
            (animationSync.AnimReadyFor(key) switch { true => "\n对方已安装 Plappy。", false => "\n未检测到对方安装 Plappy。", _ => string.Empty }),
            ("设置权限", "左键"), ("使用默认", "右键"));
        ImGui.PopID();
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    internal bool Draw(string key, SyncPair? direct, out bool remove, string autoName = "", bool configured = false) {
        remove = false;
        if(Look.PairButton("settings", FontAwesomeIcon.Cog, ImGui.IsPopupOpen("##pairsettings") ? Look.Sky : null)) ImGui.OpenPopup("##pairsettings");
        if(ImGui.IsItemHovered()) PluginTip.Action("打开配对设置");
        if(!PluginTip.BeginPopup("##pairsettings")) return false;

        var pref = direct == null ? pairList.AutoPrefShown(key) : null;
        var choices = consents.ReadChoices(direct, pref);
        var height = ImGui.GetFrameHeight();
        var textOffset = height + ImGui.GetStyle().ItemInnerSpacing.X;
        const string resetLabel = "恢复默认";
        var width = textOffset + MathF.Max(ImGui.CalcTextSize("禁用牵引绳").X,
            ImGui.CalcTextSize(resetLabel).X) + ImGui.GetStyle().FramePadding.X;
        var removal = direct != null ? "永久解除配对" : configured ? "清除已保存设置" : null;
        const string shortcut = "Ctrl + 左键";
        var padding = ImGui.GetStyle().FramePadding;
        var badgeWidth = PluginTip.BadgeWidth(shortcut, padding);
        if(removal != null)
            width = MathF.Max(width, textOffset + ImGui.CalcTextSize(removal).X + height + badgeWidth);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, UiTheme.TileHover);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, UiTheme.AccentSoft);
        ImGui.TextDisabled("无需询问直接允许");
        var changed = Toggle("Hands", "牵手", ref choices.Hands);
        changed |= Toggle("Leash", "牵引绳", ref choices.Leash);
        changed |= Toggle("Carry", "抱起", ref choices.Carry);
        changed |= Toggle("18+", "18+", ref choices.Lewd);
        changed |= Toggle("Kiss", "亲吻", ref choices.Kiss);
        changed |= Toggle("Undress", "脱衣", ref choices.Undress);
        changed |= Toggle("DPS", "DPS", ref choices.Dps);
        changed |= Toggle("Choke", "掐颈", ref choices.Choke);
        ImGui.Separator();
        changed |= Toggle("Touch", "触碰", ref choices.Touch);
        changed |= Toggle("Thrown items", "投掷物", ref choices.Throws);
        changed |= Toggle("18+ fluids", "18+ 液体", ref choices.Fluids);
        ImGui.Separator();
        changed |= PairEmoteOverride(ref choices.PairEmotes, width);
        changed |= AnimSyncOverride(key, ref choices.AnimSync, width);
        ImGui.Separator();
        var reset = Row("reset", FontAwesomeIcon.Undo, resetLabel);
        if(ImGui.IsItemHovered()) PluginTip.Action("恢复默认权限与音效");
        if(removal != null) {
            ImGui.Separator();
            var at = ImGui.GetCursorScreenPos();
            var clicked = Row("remove", FontAwesomeIcon.Trash, removal, danger: true);
            PluginTip.Badge(shortcut, at + new Vector2(width - badgeWidth, 0), padding, height, ImGui.GetIO().KeyCtrl);
            if(ImGui.IsItemHovered())
                PluginTip.Show(null, direct != null ? "解除后需要重新互相添加同步码。"
                    : "清除该自动配对已保存的权限、静音与暂停设置。", (removal, shortcut));
            if(clicked && ImGui.GetIO().KeyCtrl && ImGui.IsMouseReleased(ImGuiMouseButton.Left)) {
                remove = true;
                ImGui.CloseCurrentPopup();
            }
        }
        ImGui.PopStyleColor(2);
        PluginTip.EndPopup();

        if(reset) {
            choices = consents.ReadChoices(null, null);
            pairSounds.SetOverride(key, null);
            if(direct != null && pairSounds.DirectMuted) pairSounds.Stop(key);
        }
        if(!changed && !reset) return false;
        if(direct != null || pref != null || !reset) consents.SetPermissions(direct, key, autoName, choices);
        return true;

        bool Toggle(string tipKey, string name, ref bool enabled) {
            var clicked = Row(name, Look.PermissionIcon(name), (enabled ? "禁用" : "启用") + name, enabled);
            if(clicked) enabled = !enabled;
            ConsentTip(tipKey);
            return clicked;
        }

        bool Row(string id, FontAwesomeIcon icon, string label, bool strike = false, bool danger = false) {
            var at = ImGui.GetCursorScreenPos();
            var clicked = ImGui.Selectable("##" + id, false, ImGuiSelectableFlags.DontClosePopups, new Vector2(width, height));
            var draw = ImGui.GetWindowDrawList();
            var color = danger ? UiTheme.Danger : ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
            var center = at + new Vector2(height / 2);
            Look.IconText(draw, center, icon, color, 0.85f);
            if(strike) {
                var slash = new Vector2(height * 0.33f, height * 0.29f);
                draw.AddLine(center - slash, center + slash, ImGui.GetColorU32(ImGuiCol.PopupBg), height * 0.17f);
                draw.AddLine(center - slash, center + slash, ImGui.GetColorU32(color), height * 0.08f);
            }
            draw.AddText(at + new Vector2(textOffset, (height - ImGui.GetTextLineHeight()) / 2),
                ImGui.GetColorU32(color), label);
            return clicked;
        }
    }
}
