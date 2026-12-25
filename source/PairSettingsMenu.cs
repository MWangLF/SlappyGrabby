using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal static string PermissionLabel(string name) => name switch {
        "Hands" => "牵手",
        "Leash" => "牵引绳",
        "Carry" => "抱起",
        "Kiss" => "亲吻",
        "Undress" => "脱衣",
        "DPS" => "DPS",
        "Pair Emotes" or "PairEmotes" => "双人动作",
        "Animation Sync" or "AnimSync" => "动画同步",
        "Touch" => "触碰",
        _ => name,
    };

    private static FontAwesomeIcon PermissionIcon(string name) => name switch {
        "Hands" => FontAwesomeIcon.HandHoldingHeart,
        "Leash" => FontAwesomeIcon.Link,
        "Carry" => FontAwesomeIcon.PeopleCarry,
        "Kiss" => FontAwesomeIcon.Kiss,
        "Undress" => FontAwesomeIcon.Tshirt,
        "DPS" => FontAwesomeIcon.Fire,
        "Pair Emotes" or "PairEmotes" => FontAwesomeIcon.UserFriends,
        "Animation Sync" or "AnimSync" => FontAwesomeIcon.Film,
        "Touch" => FontAwesomeIcon.HandPointer,
        _ => FontAwesomeIcon.UserShield,
    };

    private bool PairEmoteOverride(ref Settings.EmotePolicy? policy, float width) {
        ImGui.TextDisabled(policy.HasValue ? "双人动作" : "双人动作（默认）");
        var value = policy ?? config.PairEmotes;
        var changed = optionsWindow.EmoteSwitch(ref value, width, true);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("双人动作", "仅对来自此玩家的邀请生效。",
            ("设置权限", "左键"), ("使用默认", "右键"));
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    private bool AnimSyncOverride(string key, ref Settings.EmotePolicy? policy, float width) {
        ImGui.TextDisabled(policy.HasValue ? "动画同步" : "动画同步（默认）");
        var value = policy ?? config.AnimSync;
        var changed = optionsWindow.AnimSwitch(ref value, width);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("动画同步", "该玩家通过 Plappy 向你发起的双人动画。" +
            (AnimReadyFor(key) switch { true => "\n对方已安装 Plappy。", false => "\n对方似乎未安装 Plappy。", _ => string.Empty }),
            ("设置权限", "左键"), ("使用默认", "右键"));
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    private bool PairSettingsMenu(string key, SyncPair? direct, out bool remove, string autoName = "", bool configured = false) {
        remove = false;
        if(PairButton("settings", FontAwesomeIcon.Cog, ImGui.IsPopupOpen("##pairsettings") ? SettingsWindow.Sky : null)) ImGui.OpenPopup("##pairsettings");
        if(ImGui.IsItemHovered()) PluginTip.Action("打开配对设置");
        if(!PluginTip.BeginPopup("##pairsettings")) return false;

        var pref = direct == null ? AutoPrefShown(key) : null;
        var choices = ReadChoices(direct, pref);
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
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.34f, 0.34f, 0.34f, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0.43f, 0.43f, 0.43f, 1f));
        ImGui.TextDisabled("无需询问直接允许");
        var changed = Toggle("Hands", ref choices.Hands);
        changed |= Toggle("Leash", ref choices.Leash);
        changed |= Toggle("Carry", ref choices.Carry);
        changed |= Toggle("Kiss", ref choices.Kiss);
        changed |= Toggle("Undress", ref choices.Undress);
        changed |= Toggle("DPS", ref choices.Dps);
        ImGui.Separator();
        changed |= Toggle("Touch", ref choices.Touch);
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
            choices = ReadChoices(null, null);
            AudioPrefs.Set(key, null);
            if(direct != null && AudioPrefs.DirectMuted) StopPairAudio(key);
        }
        if(!changed && !reset) return false;
        if(direct != null) SetPermissions(direct, choices);
        else if(pref != null || !reset) SetPermissions(AutoPrefMake(key, autoName), choices);
        return true;

        bool Toggle(string name, ref bool enabled) {
            var clicked = Row(name, PermissionIcon(name), (enabled ? "禁用" : "启用") + PermissionLabel(name), enabled);
            if(clicked) enabled = !enabled;
            ConsentTip(name);
            return clicked;
        }

        bool Row(string id, FontAwesomeIcon icon, string label, bool strike = false, bool danger = false) {
            var at = ImGui.GetCursorScreenPos();
            var clicked = ImGui.Selectable("##" + id, false, ImGuiSelectableFlags.DontClosePopups, new Vector2(width, height));
            var draw = ImGui.GetWindowDrawList();
            var color = danger ? new Vector4(1f, 0.32f, 0.32f, 1f) : ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
            var center = at + new Vector2(height / 2);
            SettingsWindow.IconText(draw, center, icon, color, 0.85f);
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
