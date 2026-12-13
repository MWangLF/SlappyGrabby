using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // ------------------------------------------------------------------ crisp text & icon helpers

    public static void DrawIcon(ImDrawListPtr draw, FontAwesomeIcon icon, Vector2 center, Vector4 color) {
        ImGui.PushFont(UiBuilder.IconFont);
        var text = icon.ToIconString();
        var size = ImGui.CalcTextSize(text);
        draw.AddText(Snap(center - size * 0.5f), ImGui.GetColorU32(color), text);
        ImGui.PopFont();
    }

    public static void DrawIcon(FontAwesomeIcon icon, Vector2 center, Vector4 color) =>
        DrawIcon(ImGui.GetWindowDrawList(), icon, center, color);

    /// <summary>Pixel-snapped single-line label clipped with ellipsis when exceeding width.</summary>
    public static void Label(ImDrawListPtr draw, Vector2 startCenterY, float width, string text, Vector4 color) {
        if(width <= 0f) return;
        var h = ImGui.GetTextLineHeight();
        var y = MathF.Floor(startCenterY.Y - h * 0.5f);
        var x = MathF.Floor(startCenterY.X);
        var truncated = ImGui.CalcTextSize(text).X > width;
        var end = x + width - (truncated ? h * 0.85f : 0f);
        draw.PushClipRect(new Vector2(x, y - 2f), new Vector2(MathF.Max(x, end), y + h + 2f), true);
        draw.AddText(new Vector2(x, y), ImGui.GetColorU32(color), text);
        draw.PopClipRect();
        if(truncated && width > h)
            draw.AddText(new Vector2(MathF.Floor(end), y), ImGui.GetColorU32(color), "…");
    }

    public static void Label(Vector2 startCenterY, float width, string text, Vector4 color) =>
        Label(ImGui.GetWindowDrawList(), startCenterY, width, text, color);

    // ------------------------------------------------------------------ crisp vector cat emblem

    /// <summary>Smooth cat emblem from embedded atlas (with vector fallback): open eyes in light peach, sleepy closed eyes in dark violet.</summary>
    public static void Cat(Vector2 center, float pixelSize, bool dark, bool decorative = false) {
        var draw = ImGui.GetWindowDrawList();
        var xCell = (dark ? 1 : 0) + (decorative ? 2 : 0);
        if(Sprite(draw, center, new Vector2(pixelSize), new Vector2(160 * xCell, 330), new Vector2(144), Vector4.One)) return;
        var u = pixelSize / 32f;
        Vector2 P(float x, float y) => center + new Vector2(x, y) * u;
        var fur = ImGui.GetColorU32(Colour(dark ? 0xE2D7FF : decorative ? 0xFFB8A8 : 0xFFF9F7));
        var earInner = ImGui.GetColorU32(Colour(dark ? 0xA892F0 : 0xF59AB0));
        var ink = ImGui.GetColorU32(Colour(dark ? 0x261B44 : 0x4E2536));
        var blush = ImGui.GetColorU32(Colour(dark ? 0xE288B2 : 0xF07B98, dark ? (byte)150 : (byte)180));

        // Ears
        for(int d = -1; d <= 1; d += 2) {
            draw.AddTriangleFilled(P(d * 12.5f, -13.5f), P(d * 13.5f, -1.5f), P(d * 2.5f, -6.5f), fur);
            draw.AddTriangleFilled(P(d * 10.6f, -10.5f), P(d * 11.2f, -3.5f), P(d * 5.2f, -6.6f), earInner);
        }
        // Head contour
        draw.AddRectFilled(P(-14f, -7.5f), P(14f, 12.5f), fur, 9.5f * u);
        // Eyes, blush & mouth
        for(int d = -1; d <= 1; d += 2) {
            var x = 5.4f * d;
            if(dark) {
                draw.AddLine(P(x - 2.6f, 0.2f), P(x, 2.0f), ink, MathF.Max(1.4f, 1.8f * u));
                draw.AddLine(P(x, 2.0f), P(x + 2.6f, 0.2f), ink, MathF.Max(1.4f, 1.8f * u));
            } else {
                draw.AddCircleFilled(P(x, 0.4f), MathF.Max(1.5f, 2.1f * u), ink, 12);
                draw.AddCircleFilled(P(x - 0.6f, -0.3f), MathF.Max(0.6f, 0.75f * u), ImGui.GetColorU32(Vector4.One), 8);
            }
            draw.AddRectFilled(P(9.2f * d - 2.1f, 3.8f), P(9.2f * d + 2.1f, 6.2f), blush, 1.2f * u);
            draw.AddLine(P(0f, 4.4f), P(d * 2.1f, 6.4f), ink, MathF.Max(1.2f, 1.5f * u));
            draw.AddLine(P(d * 2.1f, 6.4f), P(d * 4.0f, 4.6f), ink, MathF.Max(1.2f, 1.5f * u));
        }
    }

    public static bool ThemeButton(Settings config, float size) {
        var at = Snap(ImGui.GetCursorScreenPos());
        var sz = new Vector2(MathF.Round(size));
        bool pressed = ImGui.InvisibleButton("##catTheme", sz);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        var bg = CurrentDark
            ? (down ? AccentActive : hovered ? TileHover : AccentSoft)
            : (down ? AccentActive : hovered ? AccentHover : Accent);
        var border = hovered ? BorderActive : Vector4.Zero;
        var drawPos = down ? at + new Vector2(0, 1f) : at;
        DrawBevelBox(draw, drawPos, drawPos + sz, bg, border, MathF.Round(8f * Scale), down, shadow: true, hovered: hovered);
        Cat(drawPos + sz * 0.5f, sz.X * 0.78f, CurrentDark);
        Hint(CurrentDark ? "当前：雾紫暗色 · 点击切换白桃粉亮色" : "当前：白桃粉亮色 · 点击切换雾紫暗色");
        if(pressed) config.PurpleTheme = !config.PurpleTheme;
        return pressed;
    }

    public static void DragHandle(Vector2 size) {
        if(size.X < 1f || size.Y < 1f) return;
        ImGui.InvisibleButton("##move", size);
        if(ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            ImGui.SetWindowPos(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta);
    }

    /// <summary>Compact 34px custom header bar with elastic title & drag handle that never crowds on narrow widths.</summary>
    public static bool WindowHeader(Settings config, string subtitle, Action close, Action minimize, bool collapsed = false) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
        var h = MathF.Round(34f * s);
        var mid = MathF.Floor(at.Y + h * 0.5f);
        var catSide = MathF.Round(26f * s);
        var btnSide = MathF.Round(24f * s);
        var btnGap = MathF.Round(4f * s);
        var swW = MathF.Round(32f * s);
        var swH = MathF.Round(18f * s);
        var draw = ImGui.GetWindowDrawList();

        // Right-to-left anchored controls so nothing ever overlaps when resizing narrow.
        var right = at.X + width;
        var closeX = right - btnSide;
        var minX = closeX - btnGap - btnSide;
        var divX = minX - MathF.Round(7f * s);
        var swX = divX - MathF.Round(8f * s) - swW;

        var titleX = at.X + catSide + MathF.Round(8f * s);
        var statusText = config.Enabled ? "已启用" : "已停用";
        var statusW = ImGui.CalcTextSize(statusText).X + MathF.Round(14f * s);
        var hasSub = subtitle.Length > 0;
        var fullTitle = hasSub ? $"Slappy & Grabby · {subtitle}" : "Slappy & Grabby";
        var shortTitle = hasSub ? $"Slappy · {subtitle}" : "Slappy";
        var titleRoom = swX - titleX - MathF.Round(8f * s);
        var showStatus = titleRoom > ImGui.CalcTextSize(shortTitle).X + statusW + MathF.Round(16f * s);
        var availTitle = titleRoom - (showStatus ? statusW : 0f);
        var title = ImGui.CalcTextSize(fullTitle).X <= availTitle ? fullTitle : shortTitle;

        // Cat theme toggle
        ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - catSide * 0.5f)));
        var changed = ThemeButton(config, catSide);

        // Drag area between cat button and master switch
        var dragLeft = at.X + catSide + MathF.Round(2f * s);
        var dragWidth = MathF.Max(1f, swX - dragLeft - MathF.Round(4f * s));
        ImGui.SetCursorScreenPos(new Vector2(dragLeft, at.Y));
        DragHandle(new Vector2(dragWidth, h));

        // Native crisp title text (never scaled)
        if(availTitle > 16f * s)
            Label(draw, new Vector2(titleX, mid), availTitle, title, Text);

        // Optional status indicator dot + text
        if(showStatus) {
            var stX = MathF.Floor(swX - MathF.Round(8f * s) - ImGui.CalcTextSize(statusText).X);
            draw.AddCircleFilled(new Vector2(stX - MathF.Round(7f * s), mid), MathF.Round(3f * s),
                ImGui.GetColorU32(config.Enabled ? Success : TextMuted), 12);
            draw.AddText(new Vector2(stX, MathF.Floor(mid - ImGui.GetTextLineHeight() * 0.5f)),
                ImGui.GetColorU32(TextMuted), statusText);
        }

        // Master enable switch
        ImGui.SetCursorScreenPos(new Vector2(swX, MathF.Floor(mid - swH * 0.5f)));
        changed |= Switch("master", ref config.Enabled);
        Hint("插件总开关。关闭后停止互动并断开同步。\n战斗和 PvP 中始终停用。");

        // Divider + window actions
        draw.AddLine(new Vector2(divX, MathF.Floor(mid - 7f * s)), new Vector2(divX, MathF.Floor(mid + 7f * s)),
            ImGui.GetColorU32(Separator), 1f);

        ImGui.SetCursorScreenPos(new Vector2(minX, MathF.Floor(mid - btnSide * 0.5f)));
        var minTip = collapsed ? "展开设置" : hasSub ? "收起设置" : "切换为迷你工具条";
        if(ToolButton("compact", collapsed ? FontAwesomeIcon.Expand : FontAwesomeIcon.Minus, minTip, btnSide)) minimize();

        ImGui.SetCursorScreenPos(new Vector2(closeX, MathF.Floor(mid - btnSide * 0.5f)));
        if(ToolButton("close", FontAwesomeIcon.Times, "关闭窗口", btnSide)) close();

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }

    public static bool ToolButton(string id, FontAwesomeIcon icon, string tip, float side = 0f, bool active = false) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var sz = new Vector2(MathF.Round(side > 0f ? side : 26f * s));
        var clicked = ImGui.InvisibleButton("##" + id, sz);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        var r = ControlRounding;
        if(active || hovered || down) {
            var bg = down ? AccentActive : active ? Accent : TileHover;
            var p = down ? at + new Vector2(0, 1f) : at;
            DrawBevelBox(draw, p, p + sz, bg, Vector4.Zero, r, down, shadow: active, hovered: hovered);
        }
        var ink = active || down ? OnAccent : hovered ? Text : TextMuted;
        DrawIcon(draw, icon, at + sz * 0.5f + (down ? new Vector2(0, 1f) : Vector2.Zero), ink);
        Hint(tip);
        return clicked;
    }

    // ------------------------------------------------------------------ animated Switch & SwitchRow

    private static readonly Dictionary<uint, BezierTween> SwitchTweens = new();

    public static bool Switch(string id, ref bool value) {
        var s = Scale;
        var size = new Vector2(MathF.Round(32f * s), MathF.Round(18f * s));
        var at = Snap(ImGui.GetCursorScreenPos());
        var key = ImGui.GetID("##switch" + id);
        var pressed = ImGui.InvisibleButton("##switch" + id, size);
        if(pressed) value = !value;

        SwitchTweens.TryGetValue(key, out var tw);
        var t = tw.Step(value ? 1f : 0f, DeltaTime, 0.14f, CurveMode.EaseOut);
        SwitchTweens[key] = tw;

        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var offBg = CurrentDark ? Colour(0x46425E) : Colour(0xCFC0C7);
        var onBg = hovered ? AccentHover : Accent;
        var trackBg = Vector4.Lerp(hovered ? Vector4.Lerp(offBg, BorderActive, 0.35f) : offBg, onBg, t);
        var trackBorder = Vector4.Lerp(Border, BorderActive, t);
        var r = size.Y * 0.5f;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(trackBg), r);
        draw.AddRect(at, at + size, ImGui.GetColorU32(trackBorder), r, ImDrawFlags.None, 1f);

        var knobR = MathF.Max(4f, r - MathF.Round(2.5f * s));
        var knobX = float.Lerp(at.X + r, at.X + size.X - r, t);
        var knob = new Vector2(knobX, at.Y + r);
        draw.AddCircleFilled(knob + new Vector2(0, 1f), knobR, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.18f)), 18);
        draw.AddCircleFilled(knob, knobR, ImGui.GetColorU32(Vector4.One), 18);
        return pressed;
    }

    public static bool SwitchRow(string label, ref bool value, string? description = null) {
        var at = Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(InnerAvailWidth);
        var s = Scale;
        var swW = MathF.Round(32f * s);
        var swH = MathF.Round(18f * s);
        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + MathF.Max(40f * s, width - swW - 12f * s));
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round(2f * s));
        var suffix = label.IndexOf("##", StringComparison.Ordinal);
        ImGui.TextUnformatted(suffix < 0 ? label : label[..suffix]);
        if(!string.IsNullOrEmpty(description)) ImGui.TextColored(TextMuted, description);
        ImGui.PopTextWrapPos();
        var height = MathF.Max(MathF.Round(24f * s), MathF.Ceiling(ImGui.GetItemRectMax().Y - at.Y + 2f * s));
        ImGui.SetCursorScreenPos(new Vector2(at.X + width - swW, MathF.Floor(at.Y + (height - swH) * 0.5f)));
        var changed = Switch(label, ref value);
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, height));
        ImGui.EndGroup();
        return changed;
    }

    public static void PanelRule() {
        var at = Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
        ImGui.GetWindowDrawList().AddLine(at, at + new Vector2(width, 0f), ImGui.GetColorU32(Separator), 1f);
        ImGui.Dummy(new Vector2(0f, 1f));
    }

    // ------------------------------------------------------------------ beveled buttons & animated segments

    public static bool RaisedButton(string id, string label, Vector2 size, Vector4 bg, Vector4 ink, float radius, Glyph glyph = Glyph.Missing) =>
        RaisedButton(id, label, size, bg, ink, radius, glyph == Glyph.Missing ? null : ToIcon(glyph));

    public static bool RaisedButton(string id, string label, Vector2 size, Vector4 bg, Vector4 ink, float radius, FontAwesomeIcon? icon) {
        var s = Scale;
        var pos = Snap(ImGui.GetCursorScreenPos());
        size = new Vector2(MathF.Round(size.X), MathF.Round(size.Y));
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();

        var r = MathF.Min(MathF.Round(MathF.Min(radius, 8f * s)), size.Y * 0.5f);
        var drawPos = down ? pos + new Vector2(0, 1f) : pos;
        var fill = hovered ? Vector4.Lerp(bg, ink, down ? 0.16f : 0.08f) : bg;
        var border = hovered ? BorderActive : Vector4.Zero;
        DrawBevelBox(draw, drawPos, drawPos + size, fill, border, r, down, shadow: true, hovered: hovered);

        var text = ImGui.CalcTextSize(label);
        var iconSpace = icon.HasValue ? MathF.Round(18f * s) : 0f;
        if(iconSpace + text.X + 8f * s > size.X) iconSpace = 0f;
        var startX = MathF.Floor(drawPos.X + (size.X - text.X - iconSpace) * 0.5f);
        var midY = MathF.Floor(drawPos.Y + size.Y * 0.5f);
        if(iconSpace > 0f) DrawIcon(draw, icon!.Value, new Vector2(startX + MathF.Round(6f * s), midY), ink);
        draw.AddText(new Vector2(startX + iconSpace, MathF.Floor(midY - text.Y * 0.5f)), ImGui.GetColorU32(ink), label);
        return clicked;
    }

    public static bool SoftButton(string id, string label, FontAwesomeIcon? icon = null, float width = 0f, float height = 0f,
        bool danger = false, bool primary = false) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var text = ImGui.CalcTextSize(label);
        var iconSpace = icon.HasValue ? MathF.Round(18f * s) : 0f;
        var size = new Vector2(
            MathF.Round(width > 0f ? width : text.X + iconSpace + 20f * s),
            MathF.Round(height > 0f ? height : 26f * s));
        var pressed = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();

        Vector4 bg, ink, border;
        if(primary) {
            bg = down ? AccentActive : hovered ? AccentHover : Accent;
            ink = OnAccent;
            border = Vector4.Zero;
        } else if(danger) {
            bg = down ? Vector4.Lerp(DangerSoft, Danger, 0.25f) : hovered ? Vector4.Lerp(DangerSoft, Danger, 0.14f) : DangerSoft;
            ink = Danger;
            border = WithAlpha(Danger, hovered ? 0.65f : 0.28f);
        } else {
            bg = down ? AccentSoft : hovered ? TileHover : TileBg;
            ink = hovered ? Text : TextSoft;
            border = hovered ? BorderActive : BorderSubtle;
        }

        var drawPos = down ? at + new Vector2(0, 1f) : at;
        DrawBevelBox(draw, drawPos, drawPos + size, bg, border, ControlRounding, down, shadow: true, hovered: hovered);

        if(iconSpace + text.X + 6f * s > size.X) iconSpace = 0f;
        var left = MathF.Floor(drawPos.X + (size.X - iconSpace - text.X) * 0.5f);
        var midY = MathF.Floor(drawPos.Y + size.Y * 0.5f);
        if(iconSpace > 0f) DrawIcon(draw, icon!.Value, new Vector2(left + MathF.Round(6f * s), midY), ink);
        draw.PushClipRect(drawPos + new Vector2(2f, 0f), drawPos + size - new Vector2(2f, 0f), true);
        draw.AddText(new Vector2(left + iconSpace, MathF.Floor(midY - text.Y * 0.5f)), ImGui.GetColorU32(ink), label);
        draw.PopClipRect();
        return pressed;
    }

    private static readonly Dictionary<uint, BezierTween> SegmentTweens = new();

    public static bool Segments(string id, string[] labels, ref int selected, float width = 0f, bool consent = false) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var draw = ImGui.GetWindowDrawList();
        if(width <= 0f) width = InnerAvailWidth;
        width = MathF.Floor(width);
        var h = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
        var pad = MathF.Round(2f * s);
        var step = (width - pad * 2f) / labels.Length;
        var segH = h - pad * 2f;
        var outerR = ControlRounding;
        var innerR = MathF.Max(3f, outerR - 2f);

        // Recessed track
        draw.AddRectFilled(at, at + new Vector2(width, h), ImGui.GetColorU32(SurfaceBg), outerR);
        draw.AddRect(at, at + new Vector2(width, h), ImGui.GetColorU32(BorderSubtle), outerR, ImDrawFlags.None, 1f);

        var key = ImGui.GetID("##seg_" + id);
        SegmentTweens.TryGetValue(key, out var tw);
        var slideIndex = tw.Step(selected, DeltaTime, 0.16f, CurveMode.EaseOut);
        SegmentTweens[key] = tw;

        // Sliding selection thumb
        var thumbMin = Snap(at + new Vector2(pad + slideIndex * step, pad));
        var thumbMax = Snap(thumbMin + new Vector2(step, segH));
        Vector4 thumbFill, thumbBorder;
        if(!consent) {
            thumbFill = Accent;
            thumbBorder = Vector4.Zero;
        } else {
            var sem = selected == 0 ? Success : selected == 2 ? Danger : Highlight;
            thumbFill = Vector4.Lerp(CardBg, sem, CurrentDark ? 0.24f : 0.16f);
            thumbBorder = WithAlpha(sem, 0.48f);
        }
        DrawBevelBox(draw, thumbMin, thumbMax, thumbFill, thumbBorder, innerR, pressed: false, shadow: true);

        bool changed = false;
        ImGui.PushID(id);
        for(int i = 0; i < labels.Length; ++i) {
            var pos = Snap(at + new Vector2(pad + i * step, pad));
            var segSize = new Vector2(MathF.Floor(step), segH);
            ImGui.SetCursorScreenPos(pos);
            if(ImGui.InvisibleButton(labels[i], segSize) && selected != i) {
                selected = i;
                changed = true;
            }
            var picked = selected == i;
            if(!picked && ImGui.IsItemHovered())
                draw.AddRectFilled(pos, pos + segSize, ImGui.GetColorU32(WithAlpha(TileHover, 0.65f)), innerR);

            var color = !picked ? TextMuted
                : !consent ? OnAccent
                : i == 0 ? Success : i == 2 ? Danger : Highlight;
            var label = labels[i];
            if(consent && ImGui.CalcTextSize(label).X + 6f * s > step)
                label = i == 0 ? "允许" : i == 1 ? "询问" : "拒绝";
            var text = ImGui.CalcTextSize(label);
            draw.PushClipRect(pos + new Vector2(2f, 0f), pos + segSize - new Vector2(2f, 0f), true);
            draw.AddText(Snap(pos + (segSize - text) * 0.5f), ImGui.GetColorU32(color), label);
            draw.PopClipRect();
            if(text.X > step || label != labels[i]) Hint(labels[i]);
        }
        ImGui.PopID();
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }

    // ------------------------------------------------------------------ collapsible animated section

    private sealed class CollapsibleEntry {
        public readonly CollapsibleSectionAnimation Anim = new();
        public int LastFrame;
    }

    private static readonly Dictionary<uint, CollapsibleEntry> Collapsibles = new();

    public static void Collapsible(string id, bool open, Action drawBody) {
        var key = ImGui.GetID("##coll_" + id);
        if(!Collapsibles.TryGetValue(key, out var entry)) {
            entry = new CollapsibleEntry();
            entry.Anim.Snap(open);
            Collapsibles[key] = entry;
        }
        entry.LastFrame = ImGui.GetFrameCount();
        var mode = entry.Anim.Step(open, DeltaTime);
        if(mode == SectionRenderMode.Hidden) return;

        if(mode == SectionRenderMode.Expanded) {
            var y0 = ImGui.GetCursorScreenPos().Y;
            drawBody();
            entry.Anim.RecordHeight(ImGui.GetCursorScreenPos().Y - y0);
            return;
        }

        var h = MathF.Max(1f, MathF.Round(entry.Anim.VisibleHeight));
        var flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoNav;
        if(!open) flags |= ImGuiWindowFlags.NoInputs;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * entry.Anim.ContentAlpha);
        var visible = ImGui.BeginChild($"##collc_{key:X8}", new Vector2(0f, h), false, flags);
        ImGui.PopStyleVar();
        ImGui.PopStyleVar();
        if(visible) {
            var y0 = ImGui.GetCursorScreenPos().Y;
            drawBody();
            var measured = ImGui.GetCursorScreenPos().Y - y0;
            if(measured > 1f) entry.Anim.RecordHeight(measured);
        }
        ImGui.EndChild();
    }

    // ------------------------------------------------------------------ global animated Combo (DJstudio pattern)

    private sealed class ComboEntry {
        public readonly ComboPopupAnimation Anim = new();
        public int LastFrame;
    }

    private static readonly Dictionary<uint, ComboEntry> Combos = new();

    public static bool AnyComboOpen {
        get {
            foreach(var e in Combos.Values) if(e.Anim.IsOpen) return true;
            return false;
        }
    }

    public static bool AnyComboVisible {
        get {
            foreach(var e in Combos.Values) if(e.Anim.Visible) return true;
            return false;
        }
    }

    public static void EndComboFrame() {
        var frame = ImGui.GetFrameCount();
        foreach(var e in Combos.Values)
            if(e.LastFrame != frame && e.Anim.Visible) e.Anim.Cancel();
    }

    public static void CancelAllCombos(bool clear = false) {
        foreach(var e in Combos.Values) e.Anim.Cancel();
        if(clear) Combos.Clear();
    }

    private static void CloseOtherCombos(ComboPopupAnimation active) {
        foreach(var e in Combos.Values)
            if(!ReferenceEquals(e.Anim, active) && e.Anim.IsOpen) e.Anim.Close();
    }

    public static bool Combo(string label, ref int index, string[] items, float width, bool highlight = false) {
        var key = ImGui.GetID(label);
        if(!Combos.TryGetValue(key, out var entry)) Combos[key] = entry = new();
        entry.LastFrame = ImGui.GetFrameCount();
        var visibleEnd = label.IndexOf("##", StringComparison.Ordinal);
        var visibleLabel = visibleEnd < 0 ? label : label[..visibleEnd];
        var changed = AnimatedCombo(label, key, ref index, items, MathF.Max(1f, width), entry.Anim, DeltaTime, highlight);
        if(visibleLabel.Length > 0) {
            ImGui.SameLine(0f, ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(visibleLabel);
        }
        return changed;
    }

    private static bool AnimatedCombo(string id, uint key, ref int index, string[] items, float width, ComboPopupAnimation anim, float dt, bool highlight) {
        var s = Scale;
        var preview = (uint)index < items.Length ? items[index] : "";
        var pos = Snap(ImGui.GetCursorScreenPos());
        var h = MathF.Round(ImGui.GetFrameHeight());
        var size = new Vector2(MathF.Round(width), h);
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();

        var fill = highlight
            ? (active || anim.IsOpen ? AccentSoft : hovered ? TileHover : TileBg)
            : (active || anim.IsOpen ? FrameBgActive : hovered ? FrameBgHovered : FrameBg);
        var border = anim.IsOpen || hovered ? BorderActive : BorderSubtle;
        DrawBevelBox(draw, pos, pos + size, fill, border, ControlRounding, pressed: active, shadow: false, hovered: hovered);
        Label(draw, new Vector2(pos.X + 8f * s, pos.Y + h * 0.5f), MathF.Max(0f, size.X - 24f * s), preview, highlight ? Highlight : Text);
        DrawIcon(draw, anim.IsOpen ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown,
            new Vector2(pos.X + size.X - 11f * s, pos.Y + h * 0.5f), highlight ? Highlight : TextMuted);

        if(items.Length == 0) { anim.Cancel(); return false; }

        var anchor = new RectF(pos, pos + size);
        var padY = MathF.Round(4f * s);
        var display = ImGui.GetIO().DisplaySize;
        var contentHeight = items.Length * h + padY * 2f + 2f;
        var maxPopupHeight = MathF.Max(h * 4f + padY * 2f + 2f, MathF.Min(280f * s, display.Y > 0f ? display.Y * 0.45f : 280f * s));
        var fullHeight = MathF.Min(contentHeight, maxPopupHeight);
        var scrollable = contentHeight > maxPopupHeight + 0.5f;
        var desiredWidth = size.X;
        var itemPad = (scrollable ? 26f : 18f) * s;
        for(var i = 0; i < items.Length; i++)
            desiredWidth = MathF.Max(desiredWidth, ImGui.CalcTextSize(items[i]).X + itemPad);
        var maxPopupWidth = MathF.Max(size.X, MathF.Min(320f * s, display.X > 0f ? MathF.Max(size.X, display.X - 16f) : 320f * s));
        var popupWidth = MathF.Ceiling(MathF.Min(desiredWidth, maxPopupWidth));

        var justOpened = false;
        var keepHostFocus = false;
        if(clicked) {
            if(anim.IsOpen) { anim.Close(); keepHostFocus = true; }
            else {
                CloseOtherCombos(anim);
                CancelTooltip();
                Overlay.CloseContextMenu();
                anim.Open(anchor, fullHeight, display.Y);
                justOpened = true;
            }
        } else if(anim.Visible && ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopupId)) {
            anim.Cancel();
        }
        if(anim.Visible) {
            anim.UpdateAnchor(anchor);
            var winPos = ImGui.GetWindowPos();
            var winMax = winPos + ImGui.GetWindowSize();
            if(anchor.Max.Y <= winPos.Y || anchor.Min.Y >= winMax.Y) anim.Cancel();
        }
        if(!anim.Step(dt)) {
            if(keepHostFocus) ImGui.SetWindowFocus();
            return false;
        }

        var popupRect = anim.CurrentPopupRect(popupWidth, display.X, MathF.Round(3f * s));
        if(anim.IsOpen && !justOpened) {
            var mouse = ImGui.GetMousePos();
            var inPopup = mouse.X >= popupRect.Min.X && mouse.X <= popupRect.Max.X &&
                          mouse.Y >= popupRect.Min.Y && mouse.Y <= popupRect.Max.Y;
            if(ImGui.IsKeyPressed(ImGuiKey.Escape, false)) { anim.Close(); keepHostFocus = true; }
            else if((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inPopup && !hovered) {
                anim.Close();
            }
        }

        var changed = false;
        var hoveredIndex = -1;
        if(anim.IsOpen) {
            var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings |
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
            if(!scrollable) flags |= ImGuiWindowFlags.NoScrollWithMouse;
            ImGui.SetNextWindowPos(popupRect.Min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(popupRect.Size, ImGuiCond.Always);
            if(justOpened) ImGui.SetNextWindowFocus();
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(0f, padY));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
            ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
            if(ImGui.Begin($"##acombo_{key:X8}", flags)) {
                if(justOpened && scrollable) {
                    var visibleContent = MathF.Max(h, fullHeight - padY * 2f);
                    var maxScroll = MathF.Max(0f, items.Length * h - visibleContent);
                    ImGui.SetScrollY(Math.Clamp(index * h - (visibleContent - h) * 0.5f, 0f, maxScroll));
                }
                var popW = ImGui.GetContentRegionAvail().X;
                for(var i = 0; i < items.Length; i++) {
                    ImGui.PushID(i);
                    var pick = ImGui.InvisibleButton("opt", new Vector2(popW, h));
                    if(ImGui.IsItemHovered()) hoveredIndex = i;
                    if(pick) {
                        if(index != i) { index = i; changed = true; }
                        anim.Close();
                        keepHostFocus = true;
                    }
                    ImGui.PopID();
                }
                anim.ScrollY = scrollable ? ImGui.GetScrollY() : 0f;
            }
            ImGui.End();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(3);
        }

        if(keepHostFocus) ImGui.SetWindowFocus();

        var alpha = ImGui.GetStyle().Alpha * anim.Alpha;
        if(alpha > 0.005f && popupRect.Size.X > 2f && popupRect.Size.Y > 2f) {
            var fg = ImGui.GetForegroundDrawList();
            var rounding = PopupRounding;
            var scrollY = scrollable ? anim.ScrollY : 0f;
            var textPadRight = (scrollable ? 14f : 8f) * s;
            DrawSoftShadow(fg, popupRect.Min, popupRect.Size, rounding, pressed: false, hovered: true, alphaScale: alpha);
            fg.AddRectFilled(popupRect.Min, popupRect.Max, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * alpha)), rounding);
            fg.PushClipRect(popupRect.Min + new Vector2(1f, 1f), popupRect.Max - new Vector2(1f, 1f), false);
            for(var i = 0; i < items.Length; i++) {
                var itemTop = MathF.Floor(popupRect.Min.Y + padY + i * h - scrollY);
                if(itemTop + h < popupRect.Min.Y || itemTop > popupRect.Max.Y) continue;
                var selected = index == i;
                var itemHover = anim.IsOpen && i == hoveredIndex;
                if(selected || itemHover)
                    fg.AddRectFilled(new Vector2(popupRect.Min.X + 2f, itemTop), new Vector2(popupRect.Max.X - 2f, itemTop + h),
                        ImGui.GetColorU32(WithAlpha(selected ? Accent : TileHover, alpha)), MathF.Round(3f * s));
                Label(fg, new Vector2(popupRect.Min.X + 9f * s, itemTop + h * 0.5f),
                    MathF.Max(0f, popupRect.Size.X - 9f * s - textPadRight), items[i], WithAlpha(selected ? OnAccent : Text, alpha));
            }
            if(scrollable && contentHeight > fullHeight + 0.5f) {
                var trackTop = popupRect.Min.Y + 4f * s;
                var trackBottom = popupRect.Max.Y - 4f * s;
                var trackH = MathF.Max(8f * s, trackBottom - trackTop);
                var thumbH = Math.Clamp(trackH * (fullHeight / contentHeight), 16f * s, trackH);
                var maxScroll = MathF.Max(1f, items.Length * h - MathF.Max(h, fullHeight - padY * 2f));
                var ratio = Math.Clamp(scrollY / maxScroll, 0f, 1f);
                var thumbTop = trackTop + (trackH - thumbH) * ratio;
                fg.AddRectFilled(new Vector2(popupRect.Max.X - 5f * s, thumbTop), new Vector2(popupRect.Max.X - 2f * s, thumbTop + thumbH),
                    ImGui.GetColorU32(WithAlpha(TextMuted, 0.55f * alpha)), 2f * s);
            }
            fg.PopClipRect();
            fg.AddRect(popupRect.Min, popupRect.Max, ImGui.GetColorU32(WithAlpha(Border, Border.W * alpha)), rounding, ImDrawFlags.None, 1f);
        }
        return changed;
    }

    // ------------------------------------------------------------------ unified foreground Tooltip <-> ContextMenu

    private static readonly SecondaryOverlayAnimation Overlay = new();
    private static string activeTooltipText = "";
    private static string? requestedTooltipText;
    private static Vector2 requestedTooltipCursor;
    private static int requestedTooltipFrame = -1;
    private static string cachedWrapText = "";
    private static float cachedWrapWidth, cachedWrapFontSize;
    private static string[] cachedWrapLines = Array.Empty<string>();
    private static Vector2 cachedWrapBoxSize;

    public static SecondaryOverlayAnimation OverlayAnim => Overlay;
    public static bool IsContextMenuOpen => Overlay.IsContextMenuOpen;
    public static bool IsContextMenuVisible => Overlay.IsContextMenuVisible;

    private static (string[] Lines, Vector2 BoxSize) WrapTooltipLines(string text, float maxWidth) {
        var fontSize = ImGui.GetFontSize();
        if(text == cachedWrapText && MathF.Abs(maxWidth - cachedWrapWidth) < 0.5f && MathF.Abs(fontSize - cachedWrapFontSize) < 0.01f)
            return (cachedWrapLines, cachedWrapBoxSize);

        var lines = new List<string>();
        var maxLineW = 0f;
        var limit = MathF.Max(40f, maxWidth);
        foreach(var raw in text.Split('\n')) {
            var paragraph = raw.TrimEnd('\r');
            if(paragraph.Length == 0) { lines.Add(""); continue; }
            var fullW = ImGui.CalcTextSize(paragraph).X;
            if(fullW <= limit) {
                lines.Add(paragraph);
                if(fullW > maxLineW) maxLineW = fullW;
                continue;
            }
            var start = 0;
            while(start < paragraph.Length) {
                var bestEnd = start + 1;
                var lo = start + 1;
                var hi = paragraph.Length;
                while(lo <= hi) {
                    var mid = (lo + hi) / 2;
                    if(ImGui.CalcTextSize(paragraph.Substring(start, mid - start)).X <= limit) {
                        bestEnd = mid;
                        lo = mid + 1;
                    } else hi = mid - 1;
                }
                if(bestEnd < paragraph.Length) {
                    var lastSpace = -1;
                    for(var i = bestEnd; i > start; i--)
                        if(paragraph[i - 1] == ' ') { lastSpace = i; break; }
                    if(lastSpace > start + (bestEnd - start) / 2) bestEnd = lastSpace;
                }
                var segment = paragraph.Substring(start, bestEnd - start).TrimEnd(' ');
                lines.Add(segment);
                var segW = ImGui.CalcTextSize(segment).X;
                if(segW > maxLineW) maxLineW = segW;
                start = bestEnd;
                while(start < paragraph.Length && paragraph[start] == ' ') start++;
            }
        }
        if(lines.Count == 0) lines.Add("");

        var lineH = ImGui.GetTextLineHeight();
        var lineStep = ImGui.GetTextLineHeightWithSpacing();
        var s = Scale;
        cachedWrapText = text;
        cachedWrapWidth = maxWidth;
        cachedWrapFontSize = fontSize;
        cachedWrapLines = lines.ToArray();
        cachedWrapBoxSize = new Vector2(MathF.Ceiling(maxLineW + 18f * s), MathF.Ceiling((lines.Count - 1) * lineStep + lineH + 12f * s));
        return (cachedWrapLines, cachedWrapBoxSize);
    }

    public static RectF MeasureTooltipRect(string text, Vector2 cursor) {
        var (_, size) = WrapTooltipLines(text, 340f * Scale);
        return SecondaryOverlayAnimation.PositionNearCursor(cursor, size, ImGui.GetIO().DisplaySize, Scale);
    }

    public static void DrawTooltipText(ImDrawListPtr draw, Vector2 start, float maxWidth, string text, Vector4 color) {
        if(text.Length == 0 || color.W <= 0.005f) return;
        var (lines, _) = WrapTooltipLines(text, maxWidth);
        var lineStep = ImGui.GetTextLineHeightWithSpacing();
        var col = ImGui.GetColorU32(color);
        var x = MathF.Floor(start.X);
        var y = MathF.Floor(start.Y);
        for(var i = 0; i < lines.Length; i++)
            draw.AddText(new Vector2(x, MathF.Floor(y + i * lineStep)), col, lines[i]);
    }

    public static void Hint(string text) {
        if(string.IsNullOrEmpty(text)) return;
        if(!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        if(AnyComboVisible || Overlay.IsContextMenuOpen) return;
        requestedTooltipText = text;
        requestedTooltipCursor = ImGui.GetMousePos();
        requestedTooltipFrame = ImGui.GetFrameCount();
    }

    public static void CancelTooltip() {
        Overlay.CancelTooltip();
        requestedTooltipText = null;
        requestedTooltipFrame = -1;
    }

    public static void CancelAllOverlays(bool clear = false) {
        CancelAllCombos(clear);
        Overlay.Cancel();
        requestedTooltipText = null;
        requestedTooltipFrame = -1;
        if(clear) {
            activeTooltipText = "";
            cachedWrapText = "";
            cachedWrapLines = Array.Empty<string>();
            SwitchTweens.Clear();
            SegmentTweens.Clear();
            Collapsibles.Clear();
        }
    }

    /// <summary>Called once per frame after WindowSystem.Draw() to step & render foreground combos/tooltips/context menus.</summary>
    public static void EndFrameOverlays(Action<ImDrawListPtr, RectF, float>? drawMenuContent = null, bool menuAlreadyStepped = false) {
        EndComboFrame();
        var frameCount = ImGui.GetFrameCount();
        foreach(var kv in Collapsibles)
            if(kv.Value.LastFrame != frameCount && !kv.Value.Anim.IsOpen && kv.Value.Anim.Progress > 0f)
                kv.Value.Anim.Snap(false);

        var dt = DeltaTime;
        var hasTooltip = requestedTooltipFrame == frameCount && requestedTooltipText is { Length: > 0 } && !AnyComboVisible;
        var nextTip = hasTooltip ? requestedTooltipText! : null;
        requestedTooltipText = null;

        if(Overlay.IsContextMenuOpen) {
            if(!menuAlreadyStepped) Overlay.StepContextMenu(dt);
        } else if(nextTip != null) {
            activeTooltipText = nextTip;
            Overlay.ShowTooltip(MeasureTooltipRect(nextTip, requestedTooltipCursor), dt);
        } else if(Overlay.Kind == SecondaryOverlayKind.ContextMenu) {
            Overlay.StepContextMenu(dt);
        } else {
            Overlay.HideTooltip(dt);
        }

        var frame = Overlay.CurrentFrame;
        if(!frame.Visible) return;

        var bgAlpha = frame.BgAlpha;
        var rect = new RectF(Snap(frame.Rect.Min), Snap(frame.Rect.Max));
        if(bgAlpha <= 0.005f || rect.Size.X <= 2f || rect.Size.Y <= 2f) return;

        var s = Scale;
        var prevDark = CurrentDark;
        CurrentDark = LastDark;
        try {
            var fg = ImGui.GetForegroundDrawList();
            var rounding = PopupRounding;
            DrawSoftShadow(fg, rect.Min, rect.Size, rounding, pressed: false, hovered: true, alphaScale: bgAlpha);
            fg.AddRectFilled(rect.Min, rect.Max, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * bgAlpha)), rounding);
            fg.PushClipRect(rect.Min + new Vector2(1f, 1f), rect.Max - new Vector2(1f, 1f), false);

            if(frame.TooltipAlpha > 0.005f && activeTooltipText.Length > 0)
                DrawTooltipText(fg, rect.Min + new Vector2(9f, 6f) * s, 340f * s, activeTooltipText, WithAlpha(Text, frame.TooltipAlpha));

            if(frame.MenuAlpha > 0.005f && drawMenuContent != null)
                drawMenuContent(fg, rect, frame.MenuAlpha);

            fg.PopClipRect();
            fg.AddRect(rect.Min, rect.Max, ImGui.GetColorU32(WithAlpha(Border, Border.W * bgAlpha)), rounding, ImDrawFlags.None, 1f);
        } finally {
            CurrentDark = prevDark;
        }
    }
}
