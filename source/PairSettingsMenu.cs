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

    private static readonly string[] PairEmoteLabels = { "允许", "询问", "拒绝" };

    /// <summary>Dual-theme 3-way policy switch for Pair Emotes (Allow / Ask / Deny).</summary>
    private static bool DrawPairEmoteSwitch(string id, ref Settings.EmotePolicy value, float width, bool allowSameClick = false) {
        var selected = (int)value;
        var before = selected;
        var changed = UiTheme.Segments(id, PairEmoteLabels, ref selected, width, consent: true);
        if(changed) {
            value = (Settings.EmotePolicy)selected;
            return true;
        }
        if(allowSameClick && ImGui.IsItemClicked(ImGuiMouseButton.Left)) {
            value = (Settings.EmotePolicy)before;
            return true;
        }
        return false;
    }

    private bool PairEmoteOverride(ref Settings.EmotePolicy? policy, float width, string id = "PairEmoteOverride") {
        ImGui.TextColored(UiTheme.TextMuted, policy.HasValue ? "双人动作" : "双人动作（默认）");
        var value = policy ?? config.PairEmotes;
        var changed = DrawPairEmoteSwitch(id, ref value, width, allowSameClick: !policy.HasValue);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("双人动作", "仅对来自此玩家的邀请生效。",
            ("设置权限", "左键"), ("使用默认", "右键"));
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    private bool AnimSyncOverride(string key, ref Settings.EmotePolicy? policy, float width, string id = "AnimSyncOverride") {
        ImGui.TextColored(UiTheme.TextMuted, policy.HasValue ? "动画同步" : "动画同步（默认）");
        var value = policy ?? config.AnimSync;
        var changed = DrawPairEmoteSwitch(id, ref value, width, allowSameClick: !policy.HasValue);
        if(changed) policy = value;
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show("动画同步", "该玩家通过 Plappy 向你发起的双人动画。" +
            (AnimReadyFor(key) switch { true => "\n对方已安装 Plappy。", false => "\n对方似乎未安装 Plappy。", _ => string.Empty }),
            ("设置权限", "左键"), ("使用默认", "右键"));
        if(!reset || !policy.HasValue) return changed;
        policy = null;
        return true;
    }

    /// <summary>Dual-theme sub-section heading with icon, label, and separator line.</summary>
    private static void DrawSubSectionHeading(string text, FontAwesomeIcon icon, float width) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var em = ImGui.GetFontSize();
        var draw = ImGui.GetWindowDrawList();
        UiTheme.DrawIcon(draw, icon, at + new Vector2(em * 0.55f, em * 0.8f), UiTheme.Highlight);
        draw.AddText(at + new Vector2(1.5f * em, 0.3f * em), ImGui.GetColorU32(UiTheme.TextSoft), text);
        var start = ImGui.CalcTextSize(text).X + 2.1f * em;
        if(start < width)
            draw.AddLine(at + new Vector2(start, 0.8f * em), at + new Vector2(width, 0.8f * em), ImGui.GetColorU32(UiTheme.Separator));
        ImGui.Dummy(new Vector2(width, em * 1.55f));
    }

    /// <summary>Dual-theme foldable section heading with optional extra controls left of the chevron.</summary>
    private static bool DrawFoldHeading(string id, string text, FontAwesomeIcon icon, ref bool open, float width, float reserve = 0, Action<Vector2>? extras = null) {
        var em = ImGui.GetFontSize();
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var size = new Vector2(width, em * 1.6f);
        var arrow = 1.6f * em;
        var draw = ImGui.GetWindowDrawList();
        if(ImGui.InvisibleButton(id, size - new Vector2(reserve + arrow, 0))) open = !open;
        var hovered = ImGui.IsItemHovered();
        ImGui.SetCursorScreenPos(at + new Vector2(width - arrow, 0));
        if(ImGui.InvisibleButton(id + "arrow", new Vector2(arrow, size.Y))) open = !open;
        hovered |= ImGui.IsItemHovered();
        if(hovered) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.TileHover, .6f)), UiTheme.ControlRounding);
        UiTheme.DrawIcon(draw, icon, at + new Vector2(em * .55f, em * .8f), UiTheme.Highlight);
        draw.AddText(at + new Vector2(1.5f * em, .3f * em), ImGui.GetColorU32(UiTheme.TextSoft), text);
        var start = ImGui.CalcTextSize(text).X + 2.2f * em;
        var end = width - arrow - reserve;
        if(start < end) draw.AddLine(at + new Vector2(start, .8f * em), at + new Vector2(end, .8f * em), ImGui.GetColorU32(UiTheme.Separator));
        SettingsWindow.IconText(draw, at + new Vector2(width - .7f * em, .8f * em), open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
            hovered ? UiTheme.Highlight : UiTheme.TextMuted, .7f);
        if(extras != null) extras(at + new Vector2(width - arrow - reserve, 0));
        ImGui.SetCursorScreenPos(at + new Vector2(0, size.Y + ImGui.GetStyle().ItemSpacing.Y));
        ImGui.Dummy(Vector2.Zero);
        return open;
    }

    /// <summary>Dual-theme warning/info banner box used by IdleFace and Signs windows.</summary>
    private static void DrawNoticeBanner(float width, string title, string message) {
        var em = ImGui.GetFontSize();
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var wrap = MathF.Max(20f, width - 1.3f * em);
        var size = new Vector2(width, 2.35f * em + ImGui.CalcTextSize(message, false, wrap).Y);
        var draw = ImGui.GetWindowDrawList();
        var accent = UiTheme.Warning;
        var bg = UiTheme.WithAlpha(accent, UiTheme.CurrentDark ? 0.14f : 0.12f);
        var border = UiTheme.WithAlpha(accent, UiTheme.CurrentDark ? 0.55f : 0.45f);
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), UiTheme.ControlRounding);
        draw.AddRect(at, at + size, ImGui.GetColorU32(border), UiTheme.ControlRounding);
        UiTheme.DrawIcon(draw, FontAwesomeIcon.ExclamationTriangle, at + new Vector2(1.05f, 1.0f) * em, accent);
        draw.AddText(at + new Vector2(2.05f, 0.48f) * em, ImGui.GetColorU32(accent), title);
        draw.AddText(ImGui.GetFont(), em, at + new Vector2(0.65f, 1.85f) * em, ImGui.GetColorU32(UiTheme.Text), message, wrap);
        ImGui.Dummy(size);
    }
}
