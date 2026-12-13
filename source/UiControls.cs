using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.Plugin.SettingsWindow;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // Draw the ears and face at the requested pixel size, including on fractional UI scales.
    public static void Cat(Vector2 center, float pixelSize, bool dark, bool decorative = false) {
        var draw = ImGui.GetWindowDrawList();
        var xCell = (dark ? 1 : 0) + (decorative ? 2 : 0);
        if(Sprite(draw, center, new Vector2(pixelSize), new Vector2(160 * xCell, 330), new Vector2(144), Vector4.One)) return;
        var u = pixelSize / 40f;
        Vector2 P(float x, float y) => center + new Vector2(x, y) * u;
        var fur = ImGui.GetColorU32(Colour(dark ? 0xCFBEFF : decorative ? 0xFFAB96 : 0xFFF8F2));
        var ink = ImGui.GetColorU32(Colour(dark ? 0x2B1C4D : 0x58283A));
        var blush = ImGui.GetColorU32(Colour(0xF07D96));
        draw.AddRectFilled(P(-19, -10), P(19, 17), fur, 12 * u);
        for(int d = -1; d <= 1; d += 2) {
            draw.AddTriangleFilled(P(d * 17, -17), P(d * 18, 1), P(d * 2, -7), fur);
            draw.AddCircleFilled(P(d * 16, -15), 1.8f * u, fur, 10);
            var x = 7 * d;
            if(dark) {
                draw.AddLine(P(x - 3, 0), P(x, 2), ink, 2.3f * u);
                draw.AddLine(P(x, 2), P(x + 3, 0), ink, 2.3f * u);
            } else draw.AddRectFilled(P(x - 1.9f, -2), P(x + 1.9f, 4), ink, 1.9f * u);
            draw.AddRectFilled(P(12 * d - 2.4f, 5), P(12 * d + 2.4f, 8), blush, 1.5f * u);
            draw.AddLine(P(0, 6), P(d * 2.5f, 8.5f), ink, 1.9f * u);
            draw.AddLine(P(d * 2.5f, 8.5f), P(d * 5, 6), ink, 1.9f * u);
        }
    }

    public static bool ThemeButton(Settings config, float size) {
        var at = ImGui.GetCursorScreenPos();
        bool pressed = ImGui.InvisibleButton("##catTheme", new Vector2(size));
        var draw = ImGui.GetWindowDrawList();
        Shadow(at, new Vector2(size), size / 3, ImGui.IsItemActive(), ImGui.IsItemHovered());
        if(ImGui.IsItemActive()) at.Y += Scale;
        var bg = CurrentDark ? AccentSoft : Accent;
        if(ImGui.IsItemHovered()) bg = Vector4.Lerp(bg, Text, 0.1f);
        draw.AddRectFilled(at, at + new Vector2(size), ImGui.GetColorU32(bg), size * 0.33f);
        Cat(at + new Vector2(size / 2), size * 0.76f, CurrentDark);
        Tip(CurrentDark ? "切换到白桃粉亮色" : "切换到雾紫暗色");
        if(pressed) config.PurpleTheme = !config.PurpleTheme;
        return pressed;
    }

    // Reserve the unused title area as a drag handle even with title-bar-only dragging enabled.
    public static void DragHandle(Vector2 size) {
        if(size.X < 1 || size.Y < 1) return;
        ImGui.InvisibleButton("##move", size);
        if(ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            ImGui.SetWindowPos(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta);
    }

    public static bool WindowHeader(Settings config, string subtitle, Action close, Action minimize, bool collapsed = false) {
        var s = Scale;
        var at = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        bool options = subtitle.Length > 0;
        var h = (options ? 42 : 36) * s;
        var mid = at.Y + (options ? 21 : 20) * s;
        var draw = ImGui.GetWindowDrawList();
        ImGui.SetCursorScreenPos(new Vector2(at.X, mid - h / 2));
        var changed = ThemeButton(config, h);
        var right = at.X + width;
        var closeX = right - 13 * s;
        var firstX = closeX - 45 * s;
        var switchX = firstX - (options ? 87 : 90) * s;
        var titleX = at.X + h + (options ? 11 : 9) * s;
        var room = switchX - titleX;
        var wordmark = room > (options ? 235 : 162) * s;
        var showStatus = room > (options ? 300 : 233) * s;
        ImGui.SetCursorScreenPos(at + new Vector2(h, 0));
        DragHandle(new Vector2(switchX - at.X - h - 4 * s, h));
        if(!wordmark || !Sprite(draw, new Vector2(titleX + 76 * s, mid), new Vector2(160, 32) * s, new Vector2(492, 879), new Vector2(480, 96), Text)) {
            var name = wordmark ? "Slappy & Grabby" : options ? subtitle : "Slappy";
            draw.AddText(new Vector2(titleX, mid - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(Text), name);
        }
        if(options && wordmark && room > 235 * s) {
            var x = titleX + 166 * s;
            draw.AddLine(new Vector2(x, mid - 9 * s), new Vector2(x, mid + 9 * s), ImGui.GetColorU32(Border));
            draw.AddText(new Vector2(x + 15 * s, mid - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(Text), subtitle);
        }
        if(showStatus) {
            var status = config.Enabled ? "已启用" : "已停用";
            draw.AddText(new Vector2(switchX - 10 * s - ImGui.CalcTextSize(status).X, mid - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(TextMuted), status);
        }
        ImGui.SetCursorScreenPos(new Vector2(switchX, mid - 11 * s));
        changed |= Switch("master", ref config.Enabled);
        Tip("插件总开关。关闭后停止互动并断开同步。\n战斗和 PvP 中始终停用。");
        draw.AddLine(new Vector2(firstX - 29 * s, mid - 10 * s), new Vector2(firstX - 29 * s, mid + 10 * s), ImGui.GetColorU32(Border));
        ImGui.SetCursorScreenPos(new Vector2(firstX - 16 * s, mid - 16 * s));
        var tip = collapsed ? "展开设置" : options ? "收起设置" : "收起为迷你工具条";
        if(ToolButton("compact", collapsed ? FontAwesomeIcon.Expand : FontAwesomeIcon.Minus, tip)) minimize();
        ImGui.SameLine(0, 13 * s);
        if(ToolButton("close", FontAwesomeIcon.Times, "关闭窗口")) close();
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, (collapsed ? 42 : options ? 51 : 50) * s));
        return changed;
    }

    public static bool ToolButton(string id, FontAwesomeIcon icon, string tip, float side = 0) {
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(side > 0 ? side : 32 * Scale);
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var draw = ImGui.GetWindowDrawList();
        var hovered = ImGui.IsItemHovered();
        if(hovered) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(TileHover), 10 * Scale);
        IconText(draw, at + size / 2, icon, hovered ? Violet : TextMuted, 1f);
        Tip(tip);
        return clicked;
    }

    public static bool Switch(string id, ref bool value) {
        var size = new Vector2(39, 22) * Scale;
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##switch" + id, size);
        if(pressed) value = !value;
        var draw = ImGui.GetWindowDrawList();
        var bg = value ? Accent : Pair(0xCDBFC5, 0x605D75);
        if(ImGui.IsItemHovered()) bg = value ? AccentHover : BorderActive;
        var r = size.Y / 2;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), r);
        var knob = at + new Vector2(value ? size.X - r : r, r);
        draw.AddCircleFilled(knob + new Vector2(0, 1.2f * Scale), r - 2 * Scale, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.14f)), 24);
        draw.AddCircleFilled(knob, r - 3 * Scale, ImGui.GetColorU32(value ? OnAccent : Vector4.One), 24);
        return pressed;
    }

    public static bool SwitchRow(string label, ref bool value, string? description = null) {
        var at = ImGui.GetCursorScreenPos();
        var width = InnerAvailWidth;
        var s = Scale;
        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + MathF.Max(40 * s, width - 53 * s));
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 4 * s);
        var suffix = label.IndexOf("##", StringComparison.Ordinal);
        ImGui.TextUnformatted(suffix < 0 ? label : label[..suffix]);
        if(!string.IsNullOrEmpty(description)) ImGui.TextColored(TextMuted, description);
        ImGui.PopTextWrapPos();
        var height = MathF.Max(30 * s, ImGui.GetItemRectMax().Y - at.Y + 4 * s);
        ImGui.SetCursorScreenPos(at + new Vector2(width - 39 * s, height / 2 - 11 * s));
        var changed = Switch(label, ref value);
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, height));
        ImGui.EndGroup();
        return changed;
    }

    public static void PanelRule() {
        var at = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        ImGui.GetWindowDrawList().AddLine(at, at + new Vector2(width, 0), ImGui.GetColorU32(Border));
        ImGui.Dummy(new Vector2(0, 1));
    }

    public static bool RaisedButton(string id, string label, Vector2 size, Vector4 bg, Vector4 ink, float radius, Glyph glyph = Glyph.Missing) {
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        Shadow(pos, size, radius, down, hovered);
        if(down) pos.Y += 1.5f * Scale;
        if(hovered) bg = Vector4.Lerp(bg, ink, down ? 0.17f : 0.08f);
        draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(bg), radius);
        var text = ImGui.CalcTextSize(label);
        var space = glyph == Glyph.Missing ? 0 : 25 * Scale;
        var start = pos + (size - text - new Vector2(space, 0)) / 2;
        if(space > 0) GlyphAt(draw, new Vector2(start.X + 9 * Scale, pos.Y + size.Y / 2), glyph, ink, 18 * Scale);
        draw.AddText(start + new Vector2(space, 0), ImGui.GetColorU32(ink), label);
        return clicked;
    }

    public static bool SoftButton(string id, string label, FontAwesomeIcon? icon = null, float width = 0f, float height = 0f, bool danger = false) {
        var s = Scale;
        var at = ImGui.GetCursorScreenPos();
        var text = ImGui.CalcTextSize(label);
        var iconWidth = icon.HasValue ? 24 * s : 0;
        var size = new Vector2(width > 0 ? width : text.X + iconWidth + 24 * s, height > 0 ? height : 32 * s);
        var pressed = ImGui.InvisibleButton("##" + id, size);
        var draw = ImGui.GetWindowDrawList();
        var color = danger ? Danger : Violet;
        var bg = danger ? DangerSoft : AccentSoft;
        if(ImGui.IsItemHovered()) bg = Vector4.Lerp(bg, color, ImGui.IsItemActive() ? 0.21f : 0.11f);
        var radius = size.Y * (danger ? 0.5f : 0.36f);
        Shadow(at, size, radius, ImGui.IsItemActive(), ImGui.IsItemHovered());
        if(ImGui.IsItemActive()) at.Y += s;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), radius);
        if(danger) draw.AddRect(at, at + size, ImGui.GetColorU32(Vector4.Lerp(bg, color, 0.25f)), radius);
        if(iconWidth + text.X + 5 * s > size.X) iconWidth = 0;
        var left = at.X + (size.X - iconWidth - text.X) / 2;
        if(iconWidth > 0) IconText(draw, new Vector2(left + 8 * s, at.Y + size.Y / 2), icon!.Value, color, 0.95f);
        draw.AddText(new Vector2(left + iconWidth, at.Y + (size.Y - text.Y) / 2), ImGui.GetColorU32(color), label);
        return pressed;
    }

    public static bool Segments(string id, string[] labels, ref int selected, float width = 0f, bool consent = false) {
        var s = Scale;
        var at = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        if(width <= 0) width = InnerAvailWidth;
        float h = MathF.Max(34 * s, ImGui.GetTextLineHeight() + 12 * s);
        float step = (width - 6 * s) / labels.Length;
        var size = new Vector2(step, h - 6 * s);
        draw.AddRectFilled(at, at + new Vector2(width, h), ImGui.GetColorU32(TileBg), 11 * s);
        bool changed = false;
        ImGui.PushID(id);
        for(int i = 0; i < labels.Length; ++i) {
            var pos = at + new Vector2(3 * s + i * step, 3 * s);
            ImGui.SetCursorScreenPos(pos);
            if(ImGui.InvisibleButton(labels[i], size) && selected != i) { selected = i; changed = true; }
            var picked = selected == i;
            if(picked) Shadow(pos, size, 8 * s, ImGui.IsItemActive());
            if(picked || ImGui.IsItemHovered())
                draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(picked ? CardBg : TileHover), 8 * s);
            var color = !picked ? TextMuted : !consent ? Violet : i == 0 ? Success : i == 2 ? Danger : Violet;
            var label = labels[i];
            if(consent && ImGui.CalcTextSize(label).X + 3 * s > step) label = i == 0 ? "允许" : i == 1 ? "询问" : "拒绝";
            var text = ImGui.CalcTextSize(label);
            draw.PushClipRect(pos, pos + size, true);
            draw.AddText(pos + (size - text) / 2, ImGui.GetColorU32(color), label);
            draw.PopClipRect();
            if(text.X > step || label != labels[i]) Tip(labels[i]);
        }
        ImGui.PopID();
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }
}
