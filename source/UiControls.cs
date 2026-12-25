using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // ------------------------------------------------------------------ crisp text & icon helpers

    // (no balloon among the icons: one drawn by hand - this stands for it wherever an icon goes)
    public const FontAwesomeIcon BalloonIcon = (FontAwesomeIcon)1;

    /// <summary>A balloon, drawn: an oval, its knot, a curly string, a shine - as big as an icon at this scale.</summary>
    private static void DrawBalloonIcon(ImDrawListPtr draw, Vector2 centre, Vector4 colour, float scale = 1f) {
        var size = ImGui.GetFontSize() * scale;
        var col = ImGui.GetColorU32(colour);
        var body = centre - new Vector2(0, size * 0.14f);
        float rx = size * 0.32f, ry = size * 0.38f;
        draw.PathClear();
        for(var i = 0; i < 28; i++) {
            var a = i / 28f * MathF.PI * 2;
            // (a little narrower at the bottom - a balloon, not an egg on its side)
            var squeeze = MathF.Sin(a) > 0 ? 1f - 0.18f * MathF.Sin(a) : 1f;
            draw.PathLineTo(body + new Vector2(MathF.Cos(a) * rx * squeeze, MathF.Sin(a) * ry));
        }
        draw.PathFillConvex(col);
        // (the knot)
        var bottom = body + new Vector2(0, ry);
        draw.AddTriangleFilled(bottom + new Vector2(-size * 0.07f, size * 0.07f), bottom + new Vector2(size * 0.07f, size * 0.07f), bottom - new Vector2(0, size * 0.03f), col);
        // (the string, curling down)
        var top = bottom + new Vector2(0, size * 0.07f);
        draw.AddBezierCubic(top, top + new Vector2(size * 0.12f, size * 0.12f), top + new Vector2(-size * 0.12f, size * 0.2f), top + new Vector2(size * 0.04f, size * 0.33f), col, MathF.Max(1f, size * 0.055f));
        // (a shine on it)
        draw.AddCircleFilled(body + new Vector2(-rx * 0.4f, -ry * 0.42f), size * 0.065f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.55f * colour.W)), 10);
    }

    public static void DrawIcon(ImDrawListPtr draw, FontAwesomeIcon icon, Vector2 center, Vector4 color, float scale = 1f) {
        if(icon == BalloonIcon) { DrawBalloonIcon(draw, center, color, scale); return; }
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

    /// <summary>Pixel-snapped Y coordinate that vertically centers a single line of text within a row of given height.</summary>
    public static float CenterTextY(float rowTopY, float rowHeight) =>
        MathF.Floor(rowTopY + (rowHeight - ImGui.GetTextLineHeight()) * 0.5f);

    /// <summary>Draws single-line text on the same line, vertically centered against the previous item's bounding box.</summary>
    public static void SameLineCenteredText(string text, Vector4? color = null, float offsetFromStartX = 0f, float spacing = -1f) {
        var prevMin = ImGui.GetItemRectMin();
        var prevH = ImGui.GetItemRectMax().Y - prevMin.Y;
        ImGui.SameLine(offsetFromStartX, spacing);
        var curX = ImGui.GetCursorScreenPos().X;
        ImGui.SetCursorScreenPos(new Vector2(curX, CenterTextY(prevMin.Y, prevH)));
        if(color is { } c) ImGui.TextColored(c, text);
        else ImGui.TextUnformatted(text);
    }

    /// <summary>Draws single-line text at a given row origin, vertically centered within rowHeight.</summary>
    public static void CenteredTextAt(Vector2 rowOrigin, float rowHeight, string text, Vector4? color = null) {
        ImGui.SetCursorScreenPos(new Vector2(rowOrigin.X, CenterTextY(rowOrigin.Y, rowHeight)));
        if(color is { } c) ImGui.TextColored(c, text);
        else ImGui.TextUnformatted(text);
    }

    /// <summary>Draws a label + animated Switch pair with both vertically centered inside the same row height.</summary>
    public static bool InlineSwitch(string id, string label, ref bool value, Vector4? labelColor = null, float gap = 8f, float rowHeight = 0f) {
        var s = Scale;
        var swW = MathF.Round(32f * s);
        var swH = MathF.Round(18f * s);
        var lineH = ImGui.GetTextLineHeight();
        var h = MathF.Max(rowHeight, MathF.Max(swH, lineH));
        var start = Snap(ImGui.GetCursorScreenPos());
        var labelW = ImGui.CalcTextSize(label).X;
        var gapPx = MathF.Round(gap * s);
        ImGui.BeginGroup();
        CenteredTextAt(start, h, label, labelColor);
        ImGui.SetCursorScreenPos(new Vector2(MathF.Floor(start.X + labelW + gapPx), MathF.Floor(start.Y + (h - swH) * 0.5f)));
        var changed = Switch(id, ref value);
        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(new Vector2(MathF.Ceiling(labelW + gapPx + swW), h));
        ImGui.EndGroup();
        return changed;
    }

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
        var bg = down ? AccentActive : hovered ? Pair(0xC63D62, 0x3F3B5C) : Pair(0xD85075, 0x3A325C);
        var border = hovered ? BorderActive : Vector4.Zero;
        var drawPos = down ? at + new Vector2(0, 1f) : at;
        DrawBevelBox(draw, drawPos, drawPos + sz, bg, border, MathF.Round(8f * Scale), down, shadow: true, hovered: hovered);
        var dark = ThemeDarkAt(drawPos + sz * 0.5f);
        Cat(drawPos + sz * 0.5f, sz.X * 0.78f, dark);
        Hint(dark ? "当前：雾紫暗色 · 点击切换白桃粉亮色" : "当前：白桃粉亮色 · 点击切换雾紫暗色");
        if(pressed) ToggleTheme(config);
        return pressed;
    }

    private static uint pressedHeader;

    // Both presses must belong to the same drag handle. ImGui's double-click
    // count alone is global, so a click on a nearby control must not arm it.
    public static bool DragHandle(Vector2 size, bool doubleClick = false) {
        if(size.X < 1f || size.Y < 1f) return false;
        ImGui.InvisibleButton("##move", size);
        var id = ImGui.GetID("##move");
        const ImGuiMouseButton left = ImGuiMouseButton.Left;
        bool clicked = ImGui.IsMouseClicked(left);
        bool activated = ImGui.IsItemActivated();
        if(clicked && (activated || (doubleClick && AboveHandle()))) {
            bool trigger = doubleClick && pressedHeader == id && ImGui.IsMouseDoubleClicked(left);
            pressedHeader = doubleClick && !trigger ? id : 0;
            if(trigger) return true;
            // Only the button starts a move. Leave padding and border drags to ImGui.
            if(activated) ImGuiP.StartMouseMovingWindow(ImGuiP.GetCurrentWindow());
        } else if(pressedHeader == id && (clicked || ImGui.IsMouseDragging(left))) {
            pressedHeader = 0;
        }
        return false;

        static bool AboveHandle() {
            var mouse = ImGui.GetMousePos();
            var min = ImGui.GetItemRectMin();
            if(mouse.X < min.X || mouse.X >= ImGui.GetItemRectMax().X ||
               mouse.Y < ImGui.GetWindowPos().Y || mouse.Y >= min.Y) return false;
            if(!ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)) return false;

            // Begin may already own this press for resizing the top border.
            var ctx = ImGui.GetCurrentContext();
            if((ctx.CurrentItemFlags & ImGuiItemFlags.Disabled) != 0) return false;
            var border = ImGuiP.GetWindowResizeBorderID(ImGuiP.GetCurrentWindow(), ImGuiDir.Up);
            return (ctx.ActiveId == 0 || ctx.ActiveId == border) && (ctx.HoveredId == 0 || ctx.HoveredId == border);
        }
    }

    /// <summary>Compact 34px custom header bar with elastic title & drag handle that never crowds on narrow widths.</summary>
    public static bool WindowHeader(Settings config, string subtitle, Action close, Action? minimize = null, bool collapsed = false) {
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
        var hasMin = minimize != null;
        var minX = closeX - btnGap - btnSide;
        var leftBtnX = hasMin ? minX : closeX;
        var divX = leftBtnX - MathF.Round(7f * s);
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
        if(DragHandle(new Vector2(dragWidth, h), doubleClick: true)) (minimize ?? close)();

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

        if(hasMin) {
            ImGui.SetCursorScreenPos(new Vector2(minX, MathF.Floor(mid - btnSide * 0.5f)));
            var minTip = collapsed ? "展开设置" : hasSub ? "收起设置" : "切换为迷你工具条";
            if(ToolButton("compact", collapsed ? FontAwesomeIcon.Expand : FontAwesomeIcon.Minus, minTip, btnSide)) minimize!();
        }

        ImGui.SetCursorScreenPos(new Vector2(closeX, MathF.Floor(mid - btnSide * 0.5f)));
        if(ToolButton("close", FontAwesomeIcon.Times, "关闭窗口", btnSide)) close();

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, h));
        return changed;
    }

    /// <summary>Compact draggable header with unified close button for secondary plugin windows.</summary>
    public static void SubWindowHeader(string title, Action close, FontAwesomeIcon? icon = null, bool doubleClickClose = false, Action? minimize = null) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
        var h = MathF.Round(30f * s);
        var mid = MathF.Floor(at.Y + h * 0.5f);
        var btnSide = MathF.Round(24f * s);
        var closeX = at.X + width - btnSide;
        var draw = ImGui.GetWindowDrawList();

        var actionsX = minimize == null ? closeX : closeX - btnSide - MathF.Round(4f * s);
        var dragWidth = MathF.Max(1f, actionsX - at.X - MathF.Round(6f * s));
        ImGui.SetCursorScreenPos(at);
        if(DragHandle(new Vector2(dragWidth, h), doubleClickClose || minimize != null)) (minimize ?? close)();

        var titleX = at.X;
        if(icon is { } ic) {
            DrawIcon(draw, ic, new Vector2(titleX + MathF.Round(8f * s), mid), Highlight);
            titleX += MathF.Round(22f * s);
        }
        var titleRoom = MathF.Max(16f * s, actionsX - titleX - MathF.Round(8f * s));
        Label(draw, new Vector2(titleX, mid), titleRoom, title, Text);

        if(minimize != null) {
            ImGui.SetCursorScreenPos(new Vector2(actionsX, MathF.Floor(mid - btnSide * 0.5f)));
            if(ToolButton("sub_compact", FontAwesomeIcon.Minus, "收起到主页侧边", btnSide)) minimize();
        }
        ImGui.SetCursorScreenPos(new Vector2(closeX, MathF.Floor(mid - btnSide * 0.5f)));
        if(ToolButton("sub_close", FontAwesomeIcon.Times, "关闭窗口", btnSide)) close();

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, h));
    }

    private static readonly Dictionary<uint, BezierTween> HoverTweens = new();

    /// <summary>Smooth 0..1 hover/active factor for micro-interaction transitions.</summary>
    public static float HoverLevel(uint key, bool hovered, bool active = false) {
        HoverTweens.TryGetValue(key, out var tw);
        var v = tw.Step(hovered || active ? 1f : 0f, DeltaTime, 0.11f, CurveMode.EaseOut);
        HoverTweens[key] = tw;
        return v;
    }

    /// <summary>Draws a crisp rotating vector chevron (openT: 0 = down, 1 = up).</summary>
    public static void DrawChevron(ImDrawListPtr draw, Vector2 center, float size, float openT, Vector4 color) {
        var angle = openT * MathF.PI;
        var cos = MathF.Cos(angle);
        var sin = MathF.Sin(angle);
        var hw = size * 0.48f;
        var hh = size * 0.28f;
        Vector2 Rot(float x, float y) => center + new Vector2(x * cos - y * sin, x * sin + y * cos);
        var p0 = Rot(-hw, -hh);
        var p1 = Rot(0f, hh);
        var p2 = Rot(hw, -hh);
        var col = ImGui.GetColorU32(color);
        var thick = MathF.Max(1.3f, 1.55f * Scale);
        draw.AddLine(p0, p1, col, thick);
        draw.AddLine(p1, p2, col, thick);
    }

    public readonly record struct ToolButtonState(
        uint HoverKey,
        Vector2 At,
        Vector2 Size,
        bool Clicked,
        bool Hovered,
        bool Down);

    public static ToolButtonState HitToolButton(string id, string tip, float side = 0f) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var sz = new Vector2(MathF.Round(side > 0f ? side : 26f * s));
        var hovKey = ImGui.GetID("##tool_" + id);
        var clicked = ImGui.InvisibleButton("##" + id, sz);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        Hint(tip);
        return new ToolButtonState(hovKey, at, sz, clicked, hovered, down);
    }

    public static void DrawToolButton(ToolButtonState st, FontAwesomeIcon icon, bool active = false, bool danger = false) {
        var h = HoverLevel(st.HoverKey, st.Hovered, st.Down);
        var draw = ImGui.GetWindowDrawList();
        var r = ControlRounding;
        if(active || danger || h > 0.01f || st.Down) {
            Vector4 bg;
            if(danger) {
                bg = st.Down ? Mix(DangerSoft, Danger, 0.28f)
                    : Mix(DangerSoft, Mix(DangerSoft, Danger, 0.16f), h);
            } else {
                bg = st.Down ? AccentActive : active ? Mix(Accent, AccentHover, h) : WithAlpha(TileHover, TileHover.W * h);
            }
            var border = danger ? WithAlpha(Danger, float.Lerp(0.32f, 0.72f, h)) : Vector4.Zero;
            var p = st.Down ? st.At + new Vector2(0, 1f) : st.At;
            DrawBevelBox(draw, p, p + st.Size, bg, border, r, st.Down, shadow: active || (danger && h > 0.2f), hovered: st.Hovered);
        }
        var ink = danger ? Danger : active || st.Down ? OnAccent : Mix(TextMuted, Text, h);
        DrawIcon(draw, icon, st.At + st.Size * 0.5f + (st.Down ? new Vector2(0, 1f) : Vector2.Zero), ink);
    }

    public static bool ToolButton(string id, FontAwesomeIcon icon, string tip, float side = 0f, bool active = false, bool danger = false) {
        var st = HitToolButton(id, tip, side);
        DrawToolButton(st, icon, active, danger);
        return st.Clicked;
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
        var offBg = Pair(0xCFC0C7, 0x46425E);
        var onBg = hovered ? AccentHover : Accent;
        var trackBg = Mix(hovered ? Mix(offBg, BorderActive, 0.35f) : offBg, onBg, t);
        var trackBorder = Mix(Border, BorderActive, t);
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

    public static bool SwitchRow(string label, ref bool value, string? description = null, Func<bool>? reset = null) {
        var at = Snap(ImGui.GetCursorScreenPos());
        var width = MathF.Floor(InnerAvailWidth);
        var s = Scale;
        var swW = MathF.Round(32f * s);
        var swH = MathF.Round(18f * s);
        var hasDesc = !string.IsNullOrEmpty(description);
        var baseRowH = reset != null ? MathF.Round(ImGui.GetFrameHeight()) : MathF.Round(24f * s);
        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + MathF.Max(40f * s, width - swW - 12f * s));
        if(reset != null)
            ImGui.AlignTextToFramePadding();
        else if(!hasDesc)
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Floor(MathF.Max(0f, baseRowH - ImGui.GetTextLineHeight()) * 0.5f));
        else
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round(2f * s));
        var suffix = label.IndexOf("##", StringComparison.Ordinal);
        ImGui.TextUnformatted(suffix < 0 ? label : label[..suffix]);
        var resetChanged = reset?.Invoke() ?? false;
        if(hasDesc) ImGui.TextColored(TextMuted, description!);
        ImGui.PopTextWrapPos();
        var height = MathF.Max(baseRowH, MathF.Ceiling(ImGui.GetItemRectMax().Y - at.Y + (hasDesc ? 2f * s : 0f)));
        ImGui.SetCursorScreenPos(new Vector2(at.X + width - swW, MathF.Floor(at.Y + (height - swH) * 0.5f)));
        var changed = Switch(label, ref value);
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, height));
        ImGui.EndGroup();
        return changed || resetChanged;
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
        var hovKey = ImGui.GetID("##raised_" + id);
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var h = HoverLevel(hovKey, hovered, down);
        var draw = ImGui.GetWindowDrawList();

        var r = MathF.Min(MathF.Round(MathF.Min(radius, 8f * s)), size.Y * 0.5f);
        var drawPos = down ? pos + new Vector2(0, 1f) : pos;
        var fill = Mix(bg, ink, down ? 0.16f : 0.08f * h);
        var border = h > 0.01f ? WithAlpha(BorderActive, BorderActive.W * h) : Vector4.Zero;
        DrawBevelBox(draw, drawPos, drawPos + size, fill, border, r, down, shadow: true, hovered: hovered);

        var hasText = !string.IsNullOrEmpty(label);
        var midY = MathF.Floor(drawPos.Y + size.Y * 0.5f);
        if(icon.HasValue && !hasText) {
            DrawIcon(draw, icon.Value, drawPos + size * 0.5f, ink);
        } else {
            var text = ImGui.CalcTextSize(label);
            var iconSpace = icon.HasValue ? MathF.Round(18f * s) : 0f;
            if(iconSpace + text.X + 8f * s > size.X) iconSpace = 0f;
            var startX = MathF.Floor(drawPos.X + (size.X - text.X - iconSpace) * 0.5f);
            if(iconSpace > 0f) DrawIcon(draw, icon!.Value, new Vector2(startX + MathF.Round(6f * s), midY), ink);
            draw.AddText(new Vector2(startX + iconSpace, MathF.Floor(midY - text.Y * 0.5f)), ImGui.GetColorU32(ink), label);
        }
        return clicked;
    }

    public static bool SoftButton(string id, string label, FontAwesomeIcon? icon = null, float width = 0f, float height = 0f,
        bool danger = false, bool primary = false) {
        var s = Scale;
        var at = Snap(ImGui.GetCursorScreenPos());
        var hasText = !string.IsNullOrEmpty(label);
        var text = hasText ? ImGui.CalcTextSize(label) : Vector2.Zero;
        var iconSpace = icon.HasValue && hasText ? MathF.Round(18f * s) : 0f;
        var size = new Vector2(
            MathF.Round(width > 0f ? width : hasText ? text.X + iconSpace + 20f * s : 26f * s),
            MathF.Round(height > 0f ? height : 26f * s));
        var hovKey = ImGui.GetID("##soft_" + id);
        var pressed = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var h = HoverLevel(hovKey, hovered, down);
        var draw = ImGui.GetWindowDrawList();

        Vector4 bg, ink, border;
        if(primary) {
            bg = down ? AccentActive : Mix(Accent, AccentHover, h);
            ink = OnAccent;
            border = Vector4.Zero;
        } else if(danger) {
            bg = down ? Mix(DangerSoft, Danger, 0.25f) : Mix(DangerSoft, Mix(DangerSoft, Danger, 0.14f), h);
            ink = Danger;
            border = WithAlpha(Danger, float.Lerp(0.28f, 0.65f, h));
        } else {
            bg = down ? AccentSoft : Mix(TileBg, TileHover, h);
            ink = Mix(TextSoft, Text, h);
            border = Mix(BorderSubtle, BorderActive, h);
        }

        var drawPos = down ? at + new Vector2(0, 1f) : at;
        DrawBevelBox(draw, drawPos, drawPos + size, bg, border, ControlRounding, down, shadow: true, hovered: hovered);

        var midY = MathF.Floor(drawPos.Y + size.Y * 0.5f);
        if(icon.HasValue && !hasText) {
            DrawIcon(draw, icon.Value, drawPos + size * 0.5f, ink);
        } else {
            if(iconSpace + text.X + 6f * s > size.X) iconSpace = 0f;
            var left = MathF.Floor(drawPos.X + (size.X - iconSpace - text.X) * 0.5f);
            if(iconSpace > 0f) DrawIcon(draw, icon!.Value, new Vector2(left + MathF.Round(6f * s), midY), ink);
            draw.PushClipRect(drawPos + new Vector2(2f, 0f), drawPos + size - new Vector2(2f, 0f), true);
            draw.AddText(new Vector2(left + iconSpace, MathF.Floor(midY - text.Y * 0.5f)), ImGui.GetColorU32(ink), label);
            draw.PopClipRect();
        }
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
            thumbFill = Mix(CardBg, sem, CurrentDark ? 0.24f : 0.16f);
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
        var top = ImGui.GetCursorScreenPos().Y;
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
        // The measured body already includes its trailing spacing. EndChild adds it a second time.
        ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, top + h));
    }

    // ------------------------------------------------------------------ global animated Combo (DJstudio pattern)

    private sealed class ComboEntry {
        public readonly ComboPopupAnimation Anim = new();
        public float MeasuredHeight;
        public int LastFrame;
        public bool PendingOpen;
        public int PendingFrame;
    }

    private readonly record struct CustomComboFrame(
        ComboEntry Entry,
        RectF PopupRect,
        float InnerX,
        float InnerY,
        float MaxH,
        bool Closing,
        bool KeepHostFocus,
        bool JustOpened,
        bool ChildVisible);

    private static readonly Dictionary<uint, ComboEntry> Combos = new();
    private static readonly Stack<CustomComboFrame> CustomComboStack = new();

    public static bool IsComboAppearing => CustomComboStack.Count > 0 && CustomComboStack.Peek().JustOpened;

    public static void CloseCurrentCombo() {
        if(CustomComboStack.Count > 0) CustomComboStack.Peek().Entry.Anim.Close();
    }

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
            if(e.LastFrame != frame) {
                e.PendingOpen = false;
                if(e.Anim.Visible) e.Anim.Cancel();
            }
    }

    public static void CancelAllCombos(bool clear = false) {
        foreach(var e in Combos.Values) { e.PendingOpen = false; e.Anim.Cancel(); }
        if(clear) Combos.Clear();
    }

    private static void CloseOtherCombos(ComboPopupAnimation active) {
        foreach(var e in Combos.Values)
            if(!ReferenceEquals(e.Anim, active)) {
                e.PendingOpen = false;
                if(e.Anim.IsOpen) e.Anim.Close();
            }
    }

    private static void OpenCombo(ComboPopupAnimation anim, RectF anchor, float height, float displayHeight, float displayMinY = 0f) {
        var tip = Overlay.CurrentFrame;
        var morph = tip.Kind == SecondaryOverlayKind.Tooltip && tip.BgAlpha > 0.02f;
        CancelTooltip();
        Overlay.CloseContextMenu();
        anim.Open(anchor, height, displayHeight, morph ? tip.Rect : null, tip.BgAlpha, displayMinY);
    }

    public static bool Combo(string label, ref int index, string[] items, float width, bool highlight = false) {
        var key = ImGui.GetID(label);
        if(!Combos.TryGetValue(key, out var entry)) Combos[key] = entry = new();
        entry.LastFrame = ImGui.GetFrameCount();
        var visibleEnd = label.IndexOf("##", StringComparison.Ordinal);
        var visibleLabel = visibleEnd < 0 ? label : label[..visibleEnd];
        if(visibleLabel.Length > 0) ImGui.BeginGroup();
        var changed = AnimatedCombo(label, key, ref index, items, MathF.Max(1f, width), entry.Anim, DeltaTime, highlight);
        if(visibleLabel.Length > 0) {
            SameLineCenteredText(visibleLabel, spacing: ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.EndGroup();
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
        DrawChevron(draw, new Vector2(pos.X + size.X - 11f * s, pos.Y + h * 0.5f), 8f * s, anim.ChevronProgress, highlight ? Highlight : TextMuted);

        if(items.Length == 0) { anim.Cancel(); return false; }

        var anchor = new RectF(pos, pos + size);
        var padY = MathF.Round(4f * s);
        var vp = MainViewportRect();
        var display = vp.Size;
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
                OpenCombo(anim, anchor, fullHeight, display.Y, vp.Min.Y);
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

        var popupRect = anim.CurrentPopupRect(popupWidth, display.X, MathF.Round(3f * s), vp.Min.X);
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
            PinToMainViewport();
            ImGui.SetNextWindowPos(popupRect.Min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(popupRect.Size, ImGuiCond.Always);
            if(justOpened) ImGui.SetNextWindowFocus();
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(0f, padY));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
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
            ImGui.PopStyleVar(4);
        }

        if(keepHostFocus) ImGui.SetWindowFocus();

        var alpha = anim.Alpha;
        var background = anim.BackgroundAlpha;
        if(!anim.IsOpen) closingMenu = new(popupRect, background, alpha, null, anim);
        var hoverSlide = anim.StepHoveredRow(anim.IsOpen ? hoveredIndex : -1, dt);
        if(background > 0.005f && popupRect.Size.X > 2f && popupRect.Size.Y > 2f) {
            var fg = ImGui.GetForegroundDrawList();
            using var overlayScope = new OverlayScope(fg, popupRect);
            var rounding = PopupRounding;
            var scrollY = scrollable ? anim.ScrollY : 0f;
            var textPadRight = (scrollable ? 14f : 8f) * s;
            DrawSoftShadow(fg, popupRect.Min, popupRect.Size, rounding, pressed: false, hovered: true, alphaScale: background);
            fg.AddRectFilled(popupRect.Min, popupRect.Max, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * background)), rounding);
            fg.PushClipRect(popupRect.Min + new Vector2(1f, 1f), popupRect.Max - new Vector2(1f, 1f), false);
            if(hoverSlide >= -0.01f && hoveredIndex != index) {
                var hoverTop = MathF.Floor(popupRect.Min.Y + padY + hoverSlide * h - scrollY);
                fg.AddRectFilled(new Vector2(popupRect.Min.X + 2f, hoverTop), new Vector2(popupRect.Max.X - 2f, hoverTop + h),
                    ImGui.GetColorU32(WithAlpha(TileHover, alpha)), MathF.Round(4f * s));
            }
            for(var i = 0; i < items.Length; i++) {
                var itemTop = MathF.Floor(popupRect.Min.Y + padY + i * h - scrollY);
                if(itemTop + h < popupRect.Min.Y || itemTop > popupRect.Max.Y) continue;
                var selected = index == i;
                if(selected)
                    fg.AddRectFilled(new Vector2(popupRect.Min.X + 2f, itemTop), new Vector2(popupRect.Max.X - 2f, itemTop + h),
                        ImGui.GetColorU32(WithAlpha(Accent, alpha)), MathF.Round(4f * s));
                Label(fg, new Vector2(popupRect.Min.X + 9f * s, itemTop + h * 0.5f),
                    MathF.Max(0f, popupRect.Size.X - 9f * s - textPadRight), items[i], WithAlpha(selected ? OnAccent : Text, alpha));
            }
            if(scrollable && contentHeight > fullHeight + 0.5f) {
                var trackTop = popupRect.Min.Y + 4f * s;
                var trackBottom = popupRect.Max.Y - 4f * s;
                var trackH = MathF.Max(8f * s, trackBottom - trackTop);
                var thumbMin = MathF.Min(trackH, 16f * s);
                var thumbH = Math.Clamp(trackH * (fullHeight / contentHeight), thumbMin, trackH);
                var maxScroll = MathF.Max(1f, items.Length * h - MathF.Max(h, fullHeight - padY * 2f));
                var ratio = Math.Clamp(scrollY / maxScroll, 0f, 1f);
                var thumbTop = trackTop + (trackH - thumbH) * ratio;
                fg.AddRectFilled(new Vector2(popupRect.Max.X - 5f * s, thumbTop), new Vector2(popupRect.Max.X - 2f * s, thumbTop + thumbH),
                    ImGui.GetColorU32(WithAlpha(TextMuted, 0.55f * alpha)), 2f * s);
            }
            fg.PopClipRect();
            fg.AddRect(popupRect.Min, popupRect.Max, ImGui.GetColorU32(WithAlpha(Border, Border.W * background)), rounding, ImDrawFlags.None, 1f);
        }
        return changed;
    }

    /// <summary>Animated custom-content dropdown combo (for search boxes, multi-select checkboxes, preset lists, etc.).</summary>
    public static bool BeginAnimatedCombo(string label, string preview, float width, float maxHeight = 280f, bool highlight = false, float minPopupWidth = 0f) {
        var s = Scale;
        var key = ImGui.GetID(label);
        if(!Combos.TryGetValue(key, out var entry)) Combos[key] = entry = new();
        var frameNow = ImGui.GetFrameCount();
        entry.LastFrame = frameNow;
        var anim = entry.Anim;

        var visibleEnd = label.IndexOf("##", StringComparison.Ordinal);
        var visibleLabel = visibleEnd < 0 ? label : label[..visibleEnd];
        var pos = Snap(ImGui.GetCursorScreenPos());
        var h = MathF.Round(ImGui.GetFrameHeight());
        var size = new Vector2(MathF.Round(MathF.Max(1f, width)), h);
        if(visibleLabel.Length > 0) ImGui.BeginGroup();
        var clicked = ImGui.InvisibleButton(label, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();

        var fill = highlight
            ? (active || anim.IsOpen ? AccentSoft : hovered ? TileHover : TileBg)
            : (active || anim.IsOpen ? FrameBgActive : hovered ? FrameBgHovered : FrameBg);
        var border = anim.IsOpen || hovered ? BorderActive : BorderSubtle;
        DrawBevelBox(draw, pos, pos + size, fill, border, ControlRounding, pressed: active, shadow: false, hovered: hovered);
        Label(draw, new Vector2(pos.X + 8f * s, pos.Y + h * 0.5f), MathF.Max(0f, size.X - 24f * s), preview, highlight ? Highlight : Text);
        DrawChevron(draw, new Vector2(pos.X + size.X - 11f * s, pos.Y + h * 0.5f), 8f * s, anim.ChevronProgress, highlight ? Highlight : TextMuted);

        if(visibleLabel.Length > 0) {
            SameLineCenteredText(visibleLabel, spacing: ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.EndGroup();
        }

        var vp = MainViewportRect();
        var display = vp.Size;
        var maxH = MathF.Min(maxHeight * s, display.Y > 0f ? MathF.Max(120f * s, display.Y * 0.55f) : maxHeight * s);
        var fullH = entry.MeasuredHeight > 1f ? MathF.Min(entry.MeasuredHeight, maxH) : MathF.Min(180f * s, maxH);
        var anchor = new RectF(pos, pos + size);

        var justOpened = false;
        var keepHostFocus = false;
        var measuring = false;
        if(entry.PendingOpen) {
            if(entry.PendingFrame == frameNow - 1) {
                // (its content was measured last frame: now open at the right height)
                entry.PendingOpen = false;
                CloseOtherCombos(anim);
                OpenCombo(anim, anchor, fullH, display.Y, vp.Min.Y);
                justOpened = true;
            } else if(entry.PendingFrame == frameNow) measuring = true;   // (the click frame: measure its content invisibly)
            else entry.PendingOpen = false;                                // (it stopped being drawn before opening)
        }
        if(clicked) {
            if(anim.IsOpen) { anim.Close(); keepHostFocus = true; }
            else if(!measuring && !entry.PendingOpen) {
                CloseOtherCombos(anim);
                if(entry.MeasuredHeight <= 1f) {
                    // (first time: measure its content invisibly this frame, then open - no height jump flash)
                    entry.PendingOpen = true;
                    entry.PendingFrame = frameNow;
                    measuring = true;
                } else {
                    OpenCombo(anim, anchor, fullH, display.Y, vp.Min.Y);
                    justOpened = true;
                }
            }
        }
        var wasOpen = anim.IsOpen;
        if(!measuring) {
            if(anim.Visible) {
                anim.UpdateAnchor(anchor);
                if(anim.IsOpen && entry.MeasuredHeight > 1f) anim.UpdateFullHeight(fullH);
                var winPos = ImGui.GetWindowPos();
                var winMax = winPos + ImGui.GetWindowSize();
                if(anchor.Max.Y <= winPos.Y || anchor.Min.Y >= winMax.Y) anim.Cancel();
            }
            if(!anim.Step(DeltaTime)) {
                if(keepHostFocus) ImGui.SetWindowFocus();
                return false;
            }
        }

        var popW = MathF.Ceiling(MathF.Max(size.X, minPopupWidth > 0f ? minPopupWidth : size.X));
        var popupRect = anim.CurrentPopupRect(popW, display.X, MathF.Round(3f * s), vp.Min.X);
        if(wasOpen && !justOpened) {
            var mouse = ImGui.GetMousePos();
            var inPopup = mouse.X >= popupRect.Min.X && mouse.X <= popupRect.Max.X &&
                          mouse.Y >= popupRect.Min.Y && mouse.Y <= popupRect.Max.Y;
            if(ImGui.IsKeyPressed(ImGuiKey.Escape, false)) { anim.Close(); keepHostFocus = true; }
            else if((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inPopup && !hovered) {
                anim.Close();
            }
        }

        var pad = MathF.Round(10f * s);
        var innerX = MathF.Round(7f * s);
        var innerY = MathF.Round(6f * s);
        var closing = !anim.IsOpen && !measuring;
        var alpha = ImGui.GetStyle().Alpha * anim.Alpha;
        var background = anim.BackgroundAlpha;
        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoBackground;
        if(closing || measuring) flags |= ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoFocusOnAppearing;

        var boxMin = Snap(measuring ? anchor.Min : popupRect.Min);
        var boxSz = measuring
            ? new Vector2(MathF.Ceiling(popW), MathF.Min(maxH, display.Y > 0f ? MathF.Max(20f, display.Y - 20f) : maxH))
            : new Vector2(MathF.Max(8f, MathF.Ceiling(popupRect.Size.X)), MathF.Max(8f, MathF.Ceiling(popupRect.Size.Y)));
        PinToMainViewport();
        ImGui.SetNextWindowPos(boxMin - new Vector2(pad), ImGuiCond.Always);
        ImGui.SetNextWindowSize(boxSz + new Vector2(pad * 2f), ImGuiCond.Always);
        ImGuiP.SetNextWindowScroll(Vector2.Zero);
        if(justOpened) ImGui.SetNextWindowFocus();

        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(pad + innerX, pad + innerY));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        var begun = ImGui.Begin($"##acust_{key:X8}", flags);
        if(!begun) {
            ImGui.End();
            ImGui.PopStyleVar(3);
            ImGui.PopStyleColor(2);
            return false;
        }
        var wdl = ImGui.GetWindowDrawList();
        var rounding = PopupRounding;
        if(!measuring) {
            DrawSoftShadow(wdl, boxMin, boxSz, rounding, pressed: false, hovered: true, alphaScale: background);
            wdl.AddRectFilled(boxMin, boxMin + boxSz, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * background)), rounding);
            wdl.AddRect(boxMin, boxMin + boxSz, ImGui.GetColorU32(WithAlpha(Border, Border.W * background)), rounding, ImDrawFlags.None, 1f);
        }

        // Measure and lay out the contents at their full width throughout the morph.
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, measuring ? 0.0001f : alpha);
        var bodyW = MathF.Max(4f, popW - innerX * 2f);
        var bodyH = MathF.Max(1f, boxSz.Y - innerY * 2f);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
        var bodyFlags = ImGuiWindowFlags.NoBackground;
        if(closing || measuring) bodyFlags |= ImGuiWindowFlags.NoInputs;
        var childVis = ImGui.BeginChild("##acbody", new Vector2(bodyW, bodyH), false, bodyFlags);
        ImGui.PopStyleColor();
        if(closing) BeginClosingContent();
        ImGui.BeginGroup();
        CustomComboStack.Push(new CustomComboFrame(entry, new RectF(boxMin, boxMin + boxSz), innerX, innerY, maxH, closing, keepHostFocus, justOpened, childVis));
        return true;
    }

    public static void EndAnimatedCombo() {
        if(CustomComboStack.Count == 0) return;
        var f = CustomComboStack.Pop();
        ImGui.EndGroup();
        if(!f.Closing) {
            var contentSz = ImGui.GetItemRectSize();
            if(contentSz.Y > 1f) f.Entry.MeasuredHeight = MathF.Min(f.MaxH, MathF.Ceiling(contentSz.Y + f.InnerY * 2f + 4f));
        } else {
            EndClosingContent();
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.End();
        ImGui.PopStyleVar(3);
        ImGui.PopStyleColor(2);
        if(f.KeepHostFocus) ImGui.SetWindowFocus();
        if(!f.Entry.Anim.IsOpen && f.Entry.Anim.Visible)
            closingMenu = new(f.PopupRect, f.Entry.Anim.BackgroundAlpha, f.Entry.Anim.Alpha, null, f.Entry.Anim);
    }

    // ------------------------------------------------------------------ animated custom ScrollArea (slides in & squeezes adjacent UI)

    private sealed class ScrollAreaEntry {
        public readonly ScrollAreaAnimation Anim = new();
        public bool WasHovered;
        public int LastFrame;
    }

    private readonly record struct ScrollAreaFrame(
        ScrollAreaEntry Entry,
        Vector2 Origin,
        float TrackRight,
        bool GutterHovered,
        float ShadowPad,
        bool CardBg,
        float PrevRightPad,
        bool Visible);

    private static readonly Dictionary<uint, ScrollAreaEntry> ScrollAreas = new();
    private static readonly Stack<ScrollAreaFrame> ScrollAreaStack = new();

    // A popup blocks the page behind it, but its own list (e.g. the dye picker) still scrolls.
    private static bool CanDragScrollBar => !AnyComboVisible && !Overlay.IsContextMenuOpen &&
        (PopupStack.TryPeek(out var popup) ? popup.Entry.Anim.IsOpen : !AnyPopupOpen);

    public static bool BeginScrollArea(string id, Vector2 size, float shadowPad = 0f, bool cardBg = false, Vector2? innerPadding = null) =>
        BeginScrollArea(id, size, out _, shadowPad, cardBg, innerPadding);

    public static bool BeginScrollArea(string id, Vector2 size, out float innerWidth, float shadowPad = 0f, bool cardBg = false, Vector2? innerPadding = null) {
        var s = Scale;
        var key = ImGui.GetID("##sa_" + id);
        if(!ScrollAreas.TryGetValue(key, out var entry)) ScrollAreas[key] = entry = new();
        var frame = ImGui.GetFrameCount();
        if(entry.LastFrame < frame - 1) {
            entry.Anim.Dragging = false;
            entry.WasHovered = false;
        }
        entry.LastFrame = frame;

        var origin = Snap(ImGui.GetCursorScreenPos());
        var avail = ImGui.GetContentRegionAvail();
        var outerW = MathF.Floor(size.X > 0f ? size.X : MathF.Max(20f, avail.X));
        var outerH = MathF.Floor(size.Y > 0f ? size.Y : MathF.Max(20f, avail.Y));
        var pad = shadowPad > 0f ? MathF.Round(shadowPad) : 0f;
        var flags = ImGuiWindowFlags.NoScrollbar;
        bool visible;
        // (the scrollbar's space: the content is narrowed by it (from the animation) so everything -
        // native headers and bars too - squeezes in beside the bar, with the same easing)
        var trackSpace = MathF.Round(12f * s);
        var squeeze = cardBg ? 0f : entry.Anim.ReservedWidth(trackSpace);
        var trackRight = origin.X + outerW + (pad > 0f ? MathF.Round(MathF.Min(4f * s, pad * 0.45f)) : -MathF.Round(3f * s));
        var gutterHovered = false;
        // The track stays fixed when the child shrinks. Capture the exposed part in the parent
        // so dragging it cannot start moving the window. The child handles the part it covers.
        if(!cardBg && entry.Anim.Needed && CanDragScrollBar) {
            var inset = pad > 0f ? pad : MathF.Round(4f * s);
            ImGui.SetCursorScreenPos(new Vector2(trackRight - 13f * s, origin.Y + inset));
            ImGui.InvisibleButton("##scrolltrack_" + id, new Vector2(16f * s, MathF.Max(1f, outerH - 2f * inset)));
            gutterHovered = ImGui.IsItemHovered();
            ImGui.SetCursorScreenPos(origin);
        }

        if(cardBg) {
            DrawSoftShadow(ImGui.GetWindowDrawList(), origin, new Vector2(outerW, outerH), CardRounding);
            ImGui.PushStyleColor(ImGuiCol.ChildBg, CardBg);
            ImGui.PushStyleColor(ImGuiCol.Border, BorderSubtle);
            ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, innerPadding ?? Snap(new Vector2(10f, 8f) * s));
            visible = ImGui.BeginChild(id, new Vector2(outerW, outerH), true, flags);
        } else if(pad > 0f) {
            ImGui.SetCursorScreenPos(new Vector2(origin.X - pad, origin.Y));
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(pad, pad));
            flags |= ImGuiWindowFlags.AlwaysUseWindowPadding;
            visible = ImGui.BeginChild(id, new Vector2(MathF.Max(20f, outerW + pad * 2f - squeeze), outerH), false, flags);
        } else {
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            visible = ImGui.BeginChild(id, new Vector2(MathF.Max(20f, outerW - squeeze), outerH), false, flags);
        }

        var maxScroll = visible ? ImGui.GetScrollMaxY() : 0f;
        var needed = maxScroll > 1.5f;
        entry.Anim.Step(needed, entry.WasHovered || entry.Anim.Dragging, DeltaTime);
        var reserve = entry.Anim.ReservedWidth(trackSpace);
        var prevRightPad = CurrentRightPad;
        CurrentRightPad = prevRightPad + (cardBg ? reserve : 0f);
        innerWidth = MathF.Floor(InnerAvailWidth);

        ScrollAreaStack.Push(new ScrollAreaFrame(entry, origin, trackRight, gutterHovered, pad, cardBg, prevRightPad, visible));
        return visible;
    }

    public static void EndScrollArea() {
        if(ScrollAreaStack.Count == 0) return;
        var f = ScrollAreaStack.Pop();
        var s = Scale;
        var trackTop = 0f;
        var trackBot = 0f;
        var trackRight = f.TrackRight;
        var thumbY = 0f;
        var thumbH = 0f;

        if(f.Visible) {
            var winPos = ImGui.GetWindowPos();
            var winSize = ImGui.GetWindowSize();
            var scrollY = ImGui.GetScrollY();
            var maxScroll = ImGui.GetScrollMaxY();
            var padY = f.ShadowPad > 0f ? f.ShadowPad : MathF.Round(4f * s);
            trackTop = winPos.Y + padY;
            trackBot = winPos.Y + winSize.Y - padY;
            var trackH = MathF.Max(16f * s, trackBot - trackTop);
            var viewportH = MathF.Max(1f, winSize.Y);
            thumbH = maxScroll > 0.5f ? Math.Clamp(trackH * (viewportH / (viewportH + maxScroll)), MathF.Min(trackH, 24f * s), trackH) : trackH;
            var ratio = maxScroll > 0.5f ? Math.Clamp(scrollY / maxScroll, 0f, 1f) : 0f;
            thumbY = trackTop + (trackH - thumbH) * ratio;

            var canInteract = f.Entry.Anim.Needed && CanDragScrollBar;
            if(canInteract) {
                var mouse = ImGui.GetMousePos();
                var inHit = mouse.X >= trackRight - 13f * s && mouse.X <= trackRight + 3f * s &&
                            mouse.Y >= trackTop && mouse.Y <= trackBot;
                var childHovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem | ImGuiHoveredFlags.ChildWindows);
                f.Entry.WasHovered = inHit && (f.GutterHovered || childHovered || f.Entry.Anim.Dragging);

                if(f.Entry.WasHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) {
                    if(mouse.Y >= thumbY && mouse.Y <= thumbY + thumbH) {
                        f.Entry.Anim.Dragging = true;
                        f.Entry.Anim.DragStartMouseY = mouse.Y;
                        f.Entry.Anim.DragStartScrollY = scrollY;
                    } else {
                        var clickRatio = Math.Clamp((mouse.Y - trackTop - thumbH * 0.5f) / MathF.Max(1f, trackH - thumbH), 0f, 1f);
                        var targetScroll = clickRatio * maxScroll;
                        ImGui.SetScrollY(targetScroll);
                        scrollY = targetScroll;
                        f.Entry.Anim.Dragging = true;
                        f.Entry.Anim.DragStartMouseY = mouse.Y;
                        f.Entry.Anim.DragStartScrollY = targetScroll;
                    }
                }
                if(f.Entry.Anim.Dragging) {
                    if(!ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                        f.Entry.Anim.Dragging = false;
                    } else {
                        var denom = MathF.Max(1f, trackH - thumbH);
                        var nextScroll = Math.Clamp(f.Entry.Anim.DragStartScrollY + ((mouse.Y - f.Entry.Anim.DragStartMouseY) / denom) * maxScroll, 0f, maxScroll);
                        ImGui.SetScrollY(nextScroll);
                        scrollY = nextScroll;
                    }
                }
                ratio = maxScroll > 0.5f ? Math.Clamp(scrollY / maxScroll, 0f, 1f) : 0f;
                thumbY = trackTop + (trackH - thumbH) * ratio;
            } else {
                f.Entry.WasHovered = false;
                f.Entry.Anim.Dragging = false;
            }
        }

        ImGui.EndChild();
        if(f.CardBg) {
            ImGui.PopStyleVar(2);
            ImGui.PopStyleColor(2);
        } else if(f.ShadowPad > 0f) {
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
            ImGui.SetCursorScreenPos(new Vector2(f.Origin.X, ImGui.GetCursorScreenPos().Y));
        } else {
            ImGui.PopStyleColor();
        }
        CurrentRightPad = f.PrevRightPad;

        if(f.Visible && f.Entry.Anim.Visible && f.Entry.Anim.Presence > 0.01f && trackBot > trackTop + 4f) {
            var p = f.Entry.Anim.Presence;
            var h = f.Entry.Anim.Hover;
            var a = Math.Clamp(p * ImGui.GetStyle().Alpha, 0f, 1f);
            var slideX = (1f - p) * 8f * s;
            var barW = float.Lerp(4f * s, 6.5f * s, h);
            var barX = MathF.Floor(trackRight - barW + slideX);
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(new Vector2(barX, trackTop), new Vector2(barX + barW, trackBot),
                ImGui.GetColorU32(WithAlpha(ScrollbarBg, (0.25f + 0.42f * h) * a)), barW * 0.5f);
            var grabCol = Mix(ScrollbarGrab, f.Entry.Anim.Dragging ? Accent : ScrollbarGrabHovered, h);
            draw.AddRectFilled(new Vector2(barX, MathF.Floor(thumbY)), new Vector2(barX + barW, MathF.Ceiling(thumbY + thumbH)),
                ImGui.GetColorU32(WithAlpha(grabCol, a)), barW * 0.5f);
        }
    }

    // ------------------------------------------------------------------ animated click Popups (with Tooltip -> Popup morphing)

    private sealed class PopupEntry {
        public readonly AnimatedPopupAnimation Anim = new();
        public bool JustOpened;
        public int LastFrame;
        public int DrawnFrame = -1;
    }

    private readonly record struct PopupFrame(
        PopupEntry Entry,
        float MinWidth,
        float InnerX,
        float InnerY,
        bool Closing,
        bool JustOpened);

    private static readonly Dictionary<uint, PopupEntry> Popups = new();
    private static readonly Stack<PopupFrame> PopupStack = new();

    public static bool AnyPopupOpen {
        get {
            foreach(var p in Popups.Values) if(p.Anim.IsOpen) return true;
            return false;
        }
    }

    public static bool AnyPopupVisible {
        get {
            foreach(var p in Popups.Values) if(p.Anim.Visible) return true;
            return false;
        }
    }

    public static bool IsPopupAppearing => PopupStack.Count > 0 && PopupStack.Peek().JustOpened;

    private static void CloseOtherPopups(AnimatedPopupAnimation? except = null) {
        foreach(var p in Popups.Values)
            if(!ReferenceEquals(p.Anim, except) && p.Anim.IsOpen) p.Anim.Close();
    }

    public static void CloseCurrentPopup() {
        if(PopupStack.Count > 0) PopupStack.Peek().Entry.Anim.Close();
    }

    public static void OpenPopup(string id, Vector2? anchorPos = null) {
        var key = ImGui.GetID("##apop_" + id);
        if(!Popups.TryGetValue(key, out var entry)) Popups[key] = entry = new();
        if(entry.Anim.IsOpen) {
            entry.Anim.Close();
            return;
        }
        CloseOtherPopups(entry.Anim);
        CancelAllCombos();
        Overlay.CloseContextMenu();

        var prevOverlay = Overlay.CurrentFrame;
        var hasTip = prevOverlay.Visible && Overlay.Kind == SecondaryOverlayKind.Tooltip && prevOverlay.BgAlpha > 0.02f;
        var anchor = anchorPos ?? ImGui.GetMousePos() + new Vector2(4f, 6f) * Scale;
        if(entry.Anim.Visible)
            entry.Anim.Open(anchor, null, entry.Anim.CurrentRect, entry.Anim.BgAlpha);
        else
            entry.Anim.Open(anchor, null, hasTip ? prevOverlay.Rect : null, hasTip ? prevOverlay.BgAlpha : 0f);
        CancelTooltip();
        entry.JustOpened = true;
        entry.LastFrame = ImGui.GetFrameCount();
    }

    public static bool BeginPopup(string id, float minWidth = 140f) {
        var key = ImGui.GetID("##apop_" + id);
        if(!Popups.TryGetValue(key, out var entry) || !entry.Anim.Visible) return false;
        var frame = ImGui.GetFrameCount();
        if(entry.DrawnFrame == frame) return false;
        entry.LastFrame = frame;

        var justOpened = entry.JustOpened;
        entry.JustOpened = false;

        if(!entry.Anim.Step(DeltaTime)) return false;

        var rect = entry.Anim.CurrentRect;
        if(entry.Anim.IsOpen && !justOpened && !AnyComboVisible && !ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopupId | ImGuiPopupFlags.AnyPopupLevel)) {
            var mouse = ImGui.GetMousePos();
            var inside = mouse.X >= rect.Min.X && mouse.X <= rect.Max.X &&
                         mouse.Y >= rect.Min.Y && mouse.Y <= rect.Max.Y;
            if(ImGui.IsKeyPressed(ImGuiKey.Escape, false) ||
               ((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inside)) {
                entry.Anim.Close();
            }
        }

        var s = Scale;
        var pad = MathF.Round(10f * s);
        var innerX = MathF.Round(10f * s);
        var innerY = MathF.Round(8f * s);
        var closing = !entry.Anim.IsOpen;
        var bgAlpha = entry.Anim.BgAlpha;
        var contentAlpha = ImGui.GetStyle().Alpha * entry.Anim.ContentAlpha;
        var boxMin = Snap(rect.Min);
        var boxSz = new Vector2(MathF.Max(16f, MathF.Ceiling(rect.Size.X)), MathF.Max(16f, MathF.Ceiling(rect.Size.Y)));

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoBackground;
        if(closing) flags |= ImGuiWindowFlags.NoInputs;

        // Transparent fullscreen click-catcher behind the open popup so outside clicks only dismiss it
        // and never leak through to re-trigger the opener or underlying buttons.
        var vp = MainViewportRect();
        var display = vp.Size;
        if(!closing && display.X > 0f && display.Y > 0f) {
            var backdropFlags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground |
                                ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
                                ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                                ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav;
            if(justOpened) ImGui.SetNextWindowFocus();
            else backdropFlags |= ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus;
            PinToMainViewport();
            ImGui.SetNextWindowPos(vp.Min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(display, ImGuiCond.Always);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
            ImGui.Begin("##apop_backdrop", backdropFlags);
            ImGui.End();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
        }

        PinToMainViewport();
        ImGui.SetNextWindowPos(boxMin - new Vector2(pad), ImGuiCond.Always);
        ImGui.SetNextWindowSize(boxSz + new Vector2(pad * 2f), ImGuiCond.Always);
        // Keep the content width stable as the clip expands. A focused search field can otherwise
        // scroll the whole popup sideways. Lists scroll in their own child windows.
        var layoutWidth = entry.Anim.HasMeasured ? entry.Anim.TargetRect.Size.X : minWidth;
        ImGui.SetNextWindowContentSize(new Vector2(MathF.Max(1f, MathF.Round(layoutWidth) - innerX * 2f), 0f));
        ImGuiP.SetNextWindowScroll(Vector2.Zero);
        if(justOpened) ImGui.SetNextWindowFocus();

        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(pad + innerX, pad + innerY));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        var begun = ImGui.Begin($"##apopw_{key:X8}", flags);
        if(!begun) {
            ImGui.End();
            ImGui.PopStyleVar(3);
            ImGui.PopStyleColor(2);
            return false;
        }
        entry.DrawnFrame = frame;
        var wdl = ImGui.GetWindowDrawList();
        var rounding = PopupRounding;
        if(bgAlpha > 0.005f) {
            DrawSoftShadow(wdl, boxMin, boxSz, rounding, pressed: false, hovered: true, alphaScale: bgAlpha);
            wdl.AddRectFilled(boxMin, boxMin + boxSz, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * bgAlpha)), rounding);
            wdl.AddRect(boxMin, boxMin + boxSz, ImGui.GetColorU32(WithAlpha(Border, Border.W * bgAlpha)), rounding, ImDrawFlags.None, 1f);
        }
        wdl.PushClipRect(boxMin + new Vector2(1f, 1f), boxMin + boxSz - new Vector2(1f, 1f), true);
        if(closing) closingMenu = new(new RectF(boxMin, boxMin + boxSz), bgAlpha, entry.Anim.ContentAlpha, entry.Anim, null);
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, MathF.Max(0.0001f, contentAlpha));
        if(closing) BeginClosingContent();
        ImGui.BeginGroup();
        PopupStack.Push(new PopupFrame(entry, minWidth, innerX, innerY, closing, justOpened));
        return true;
    }

    public static void EndPopup() {
        if(PopupStack.Count == 0) return;
        var f = PopupStack.Pop();
        ImGui.EndGroup();
        if(!f.Closing) {
            var measured = ImGui.GetItemRectSize();
            if(measured.X > 1f || measured.Y > 1f) {
                var vp = MainViewportRect();
                var full = new Vector2(MathF.Max(f.MinWidth, measured.X + f.InnerX * 2f), measured.Y + f.InnerY * 2f);
                f.Entry.Anim.UpdateMeasuredSize(full, vp.Size, Scale, DeltaTime, vp.Min);
            }
        } else {
            EndClosingContent();
        }
        ImGui.GetWindowDrawList().PopClipRect();
        ImGui.PopStyleVar();
        ImGui.End();
        ImGui.PopStyleVar(3);
        ImGui.PopStyleColor(2);
    }

    private static void EndPopupFrame() {
        var frame = ImGui.GetFrameCount();
        foreach(var p in Popups.Values)
            if(p.LastFrame != frame && p.Anim.Visible) p.Anim.Cancel();
    }

    // ------------------------------------------------------------------ unified foreground Tooltip <-> ContextMenu

    // Only a menu actually drawn this frame can hand its rectangle to a newly hovered item.
    private readonly record struct ClosingMenu(RectF Rect, float Alpha, float ContentAlpha, AnimatedPopupAnimation? Popup, ComboPopupAnimation? Combo);
    private static ClosingMenu? closingMenu;

    // Disable input immediately while leaving opacity entirely to the animation.
    private static void BeginClosingContent() {
        ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f);
        ImGui.BeginDisabled();
    }

    private static void EndClosingContent() {
        ImGui.EndDisabled();
        ImGui.PopStyleVar();
    }

    private sealed class TooltipSlot {
        public string Text = "";
        public string? PrevText;
        public string? PendingText;
        public BezierTween TextFade;
        public BezierTween Width;
        public BezierTween Height;
        public BezierTween Alpha;
        public BezierTween OffsetY;
        public bool Alive;
        public bool Closing;
    }

    private static readonly SecondaryOverlayAnimation Overlay = new();
    private static readonly List<TooltipSlot> tooltipSlots = new();
    private static readonly List<string> requestedTooltips = new();
    private static Vector2 requestedTooltipCursor;
    private static int requestedTooltipFrame = -1;
    private static float stackedGraceRemaining;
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
        var vp = MainViewportRect();
        return SecondaryOverlayAnimation.PositionNearCursor(cursor, size, vp.Size, Scale, vp.Min);
    }

    private static RectF MeasureTooltipStack(IReadOnlyList<string> tips, Vector2 cursor) {
        if(tips.Count == 1) return MeasureTooltipRect(tips[0], cursor);
        var s = Scale;
        var gap = MathF.Round(6f * s);
        var maxWidth = 0f;
        var totalHeight = 0f;
        for(var i = 0; i < tips.Count; i++) {
            var (_, size) = WrapTooltipLines(tips[i], 340f * s);
            if(size.X > maxWidth) maxWidth = size.X;
            totalHeight += size.Y;
            if(i > 0) totalHeight += gap;
        }
        var vp = MainViewportRect();
        return SecondaryOverlayAnimation.PositionNearCursor(cursor, new Vector2(maxWidth, totalHeight), vp.Size, s, vp.Min);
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
        if(!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        CursorHint(text);
    }

    public static void CursorHint(string text) {
        if(string.IsNullOrEmpty(text) || AnyComboOpen || AnyPopupOpen || Overlay.IsContextMenuOpen) return;
        var frame = ImGui.GetFrameCount();
        if(requestedTooltipFrame != frame) {
            requestedTooltips.Clear();
            requestedTooltipFrame = frame;
            requestedTooltipCursor = ImGui.GetMousePos();
        }
        if(!requestedTooltips.Contains(text))
            requestedTooltips.Add(text);
    }

    public static void CancelTooltip() {
        Overlay.CancelTooltip();
        requestedTooltips.Clear();
        tooltipSlots.Clear();
        stackedGraceRemaining = 0f;
        requestedTooltipFrame = -1;
    }

    public static void CancelAllOverlays(bool clear = false) {
        CancelAllCombos(clear);
        closingMenu = null;
        foreach(var p in Popups.Values) { p.Anim.Cancel(); p.DrawnFrame = -1; }
        Overlay.Cancel();
        requestedTooltips.Clear();
        tooltipSlots.Clear();
        stackedGraceRemaining = 0f;
        requestedTooltipFrame = -1;
        if(clear) {
            cachedWrapText = "";
            cachedWrapLines = Array.Empty<string>();
            SwitchTweens.Clear();
            SegmentTweens.Clear();
            Collapsibles.Clear();
            HoverTweens.Clear();
            ScrollAreas.Clear();
            Popups.Clear();
        }
    }

    private static void ResetTooltipSlots(IReadOnlyList<string> tips, bool expandSlide) {
        tooltipSlots.Clear();
        var s = Scale;
        var gap = MathF.Round(6f * s);
        var maxW = 340f * s;
        var y = 0f;
        for(var i = 0; i < tips.Count; i++) {
            var (_, size) = WrapTooltipLines(tips[i], maxW);
            var slot = new TooltipSlot { Text = tips[i], Alive = true };
            slot.Width.Snap(size.X);
            slot.Height.Snap(size.Y);
            slot.Alpha.Snap(1f);
            slot.TextFade.Snap(1f);
            if(expandSlide && i > 0)
                slot.OffsetY.ResetFrom(MathF.Max(0f, y - 10f * s), y, 0.16f);
            else
                slot.OffsetY.Snap(y);
            tooltipSlots.Add(slot);
            y += size.Y + gap;
        }
    }

    private static void StepTooltipSlots(IReadOnlyList<string> tips, float dt, bool overlayWasVisible) {
        var s = Scale;
        var gap = MathF.Round(6f * s);
        var maxW = 340f * s;

        if(!overlayWasVisible || tooltipSlots.Count == 0) {
            ResetTooltipSlots(tips, expandSlide: tips.Count > 1);
            for(var i = 0; i < tooltipSlots.Count; i++)
                tooltipSlots[i].OffsetY.Step(tooltipSlots[i].OffsetY.Target, dt, 0.16f, CurveMode.EaseOut);
            return;
        }

        // Plain 1 -> 1 tooltip switch keeps the single-box resize glide intact.
        if(tips.Count == 1 && !UseStackedTooltipRender() && tooltipSlots.Count == 1 && tooltipSlots[0].Alive) {
            var slot = tooltipSlots[0];
            var size = WrapTooltipLines(tips[0], maxW).BoxSize;
            slot.Text = tips[0];
            slot.PrevText = null;
            slot.PendingText = null;
            slot.TextFade.Snap(1f);
            slot.Width.Snap(size.X);
            slot.Height.Snap(size.Y);
            slot.Alpha.Snap(1f);
            slot.OffsetY.Snap(0f);
            slot.Closing = false;
            return;
        }

        var count = tips.Count;
        var sizes = new Vector2[count];
        var targetYs = new float[count];
        var y = 0f;
        for(var i = 0; i < count; i++) {
            sizes[i] = WrapTooltipLines(tips[i], maxW).BoxSize;
            targetYs[i] = y;
            y += sizes[i].Y + gap;
        }

        var assigned = new TooltipSlot?[count];
        var claimed = new HashSet<TooltipSlot>();

        // Pass 1: preserve slots whose current or queued text matches so they glide cleanly to their new rank.
        for(var i = 0; i < count; i++) {
            TooltipSlot? match = null;
            for(var j = 0; j < tooltipSlots.Count; j++) {
                var candidate = tooltipSlots[j];
                if(claimed.Contains(candidate)) continue;
                if(candidate.Text != tips[i] && candidate.PendingText != tips[i]) continue;
                if(candidate.Text == tips[i] && candidate.Alive) { match = candidate; break; }
                if(match == null || (candidate.Alive && !match.Alive)) match = candidate;
            }
            if(match == null) continue;
            claimed.Add(match);
            assigned[i] = match;
            match.Alive = true;
            match.Closing = false;
            if(match.Text == tips[i]) match.PendingText = null;
        }

        // Pass 2: pair remaining requests with tail live slots (drop excess top cards first on N -> M reduction,
        // mirroring the related stack collapse where top secondary badges retract while the main card slides up).
        var unmatchedReq = new List<int>();
        for(var i = 0; i < count; i++) if(assigned[i] == null) unmatchedReq.Add(i);
        var unmatchedOld = new List<TooltipSlot>();
        for(var j = 0; j < tooltipSlots.Count; j++) {
            var candidate = tooltipSlots[j];
            if(candidate.Alive && !claimed.Contains(candidate)) unmatchedOld.Add(candidate);
        }
        unmatchedOld.Sort((a, b) => a.OffsetY.Current.CompareTo(b.OffsetY.Current));

        var pairCount = Math.Min(unmatchedReq.Count, unmatchedOld.Count);
        var oldOffset = unmatchedOld.Count - pairCount;
        var reqOffset = unmatchedReq.Count - pairCount;
        for(var p = 0; p < pairCount; p++) {
            var reqIdx = unmatchedReq[reqOffset + p];
            var reuse = unmatchedOld[oldOffset + p];
            claimed.Add(reuse);
            assigned[reqIdx] = reuse;
            reuse.Alive = true;
            reuse.Closing = false;
            reuse.PendingText = reuse.Text == tips[reqIdx] ? null : tips[reqIdx];
        }

        // Pass 3: step extra un-claimed slots fading out first, so we know whether count reduction is still underway.
        var closingSlots = new List<TooltipSlot>();
        var maxClosingAlpha = 0f;
        for(var i = 0; i < tooltipSlots.Count; i++) {
            var slot = tooltipSlots[i];
            if(claimed.Contains(slot)) continue;
            slot.Alive = false;
            slot.PendingText = null;
            if(!slot.Closing) {
                slot.Closing = true;
                slot.Alpha.ResetFrom(slot.Alpha.Current, 0f, 0.11f);
                slot.OffsetY.ResetFrom(slot.OffsetY.Current, slot.OffsetY.Current - 6f * s, 0.11f);
            }
            slot.Alpha.Step(0f, dt, 0.11f, CurveMode.EaseInOut);
            slot.OffsetY.Step(slot.OffsetY.Target, dt, 0.11f, CurveMode.EaseInOut);
            if(slot.Alpha.Current > 0.005f) {
                closingSlots.Add(slot);
                if(slot.Alpha.Current > maxClosingAlpha) maxClosingAlpha = slot.Alpha.Current;
            }
        }
        var reducingCount = maxClosingAlpha > 0.12f;

        // Pass 4: advance kept & newly added slots. While excess cards are still collapsing out,
        // keep the surviving card's existing text/size as it slides into position, then crossfade/morph to the new text.
        var ordered = new List<TooltipSlot>(count + closingSlots.Count);
        for(var i = 0; i < count; i++) {
            if(assigned[i] is { } slot) {
                slot.Alpha.Step(1f, dt, SecondaryOverlayAnimation.TooltipOpenDuration, CurveMode.EaseOut);
                slot.OffsetY.Step(targetYs[i], dt, 0.13f, CurveMode.EaseOut);
                if(slot.PendingText != null && !reducingCount) {
                    slot.PrevText = slot.Text;
                    slot.Text = slot.PendingText;
                    slot.PendingText = null;
                    slot.TextFade.ResetFrom(0f, 1f, 0.13f);
                }
                if(slot.PendingText != null) {
                    // Stage 1: wait for excess cards to finish collapsing before morphing text & size.
                    slot.Width.Step(slot.Width.Target, dt, 0.14f, CurveMode.EaseOut);
                    slot.Height.Step(slot.Height.Target, dt, 0.14f, CurveMode.EaseOut);
                } else {
                    slot.Width.Step(sizes[i].X, dt, 0.14f, CurveMode.EaseOut);
                    slot.Height.Step(sizes[i].Y, dt, 0.14f, CurveMode.EaseOut);
                    if(slot.PrevText != null) {
                        slot.TextFade.Step(1f, dt, 0.13f, CurveMode.EaseOut);
                        if(slot.TextFade.Current >= 0.995f) slot.PrevText = null;
                    }
                }
                ordered.Add(slot);
                continue;
            }

            var added = new TooltipSlot { Text = tips[i], Alive = true };
            added.Width.Snap(sizes[i].X);
            added.Height.Snap(sizes[i].Y);
            added.TextFade.Snap(1f);
            added.Alpha.ResetFrom(0f, 1f, SecondaryOverlayAnimation.TooltipOpenDuration);
            added.Alpha.Step(1f, dt, SecondaryOverlayAnimation.TooltipOpenDuration, CurveMode.EaseOut);
            var startY = i == 0 ? targetYs[i] - 8f * s : MathF.Max(0f, targetYs[i] - 10f * s);
            added.OffsetY.ResetFrom(startY, targetYs[i], 0.15f);
            added.OffsetY.Step(targetYs[i], dt, 0.15f, CurveMode.EaseOut);
            ordered.Add(added);
        }

        ordered.AddRange(closingSlots);
        tooltipSlots.Clear();
        tooltipSlots.AddRange(ordered);
    }

    private static bool UseStackedTooltipRender() {
        if(tooltipSlots.Count > 1) return true;
        if(tooltipSlots.Count == 1) {
            var slot = tooltipSlots[0];
            if(!slot.Alive || slot.PrevText != null || slot.PendingText != null || MathF.Abs(slot.OffsetY.Current) > 0.5f
                || slot.Alpha.Current < 0.995f || !slot.Width.Settled || !slot.Height.Settled)
                return true;
        }
        return false;
    }

    /// <summary>Called once per frame after WindowSystem.Draw() to step & render foreground combos/tooltips/context menus.</summary>
    public static void EndFrameOverlays(Action<ImDrawListPtr, RectF, float>? drawMenuContent = null, bool menuAlreadyStepped = false) {
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Snap(new Vector2(6f, 5f) * Scale));
        try {
            EndFrameOverlaysCore(drawMenuContent, menuAlreadyStepped);
        } finally {
            ImGui.PopStyleVar(2);
        }
    }

    private static void EndFrameOverlaysCore(Action<ImDrawListPtr, RectF, float>? drawMenuContent, bool menuAlreadyStepped) {
        EndComboFrame();
        EndPopupFrame();
        var frameCount = ImGui.GetFrameCount();
        foreach(var kv in Collapsibles)
            if(kv.Value.LastFrame != frameCount && !kv.Value.Anim.IsOpen && kv.Value.Anim.Progress > 0f)
                kv.Value.Anim.Snap(false);

        var dt = DeltaTime;
        var closing = closingMenu;
        closingMenu = null;
        var hasTooltip = requestedTooltipFrame == frameCount && requestedTooltips.Count > 0 && !AnyComboOpen && !AnyPopupOpen;

        if(Overlay.IsContextMenuOpen) {
            requestedTooltips.Clear();
            tooltipSlots.Clear();
            stackedGraceRemaining = 0f;
            if(!menuAlreadyStepped) Overlay.StepContextMenu(dt);
        } else if(hasTooltip) {
            var target = MeasureTooltipStack(requestedTooltips, requestedTooltipCursor);
            if(closing is { Alpha: > 0.02f } menu && !Overlay.IsContextMenuVisible) {
                // The menu already painted the surface. Crossfade the text on that same frame,
                // then continue from the exact opacity and bounds visible at handoff.
                var tipAlpha = 1f - menu.ContentAlpha;
                var fg = ImGui.GetForegroundDrawList();
                using var handoffScope = new OverlayScope(fg, menu.Rect);
                var top = Snap(menu.Rect.Min);
                var bottom = Snap(menu.Rect.Max);
                if(tipAlpha > 0f && bottom.X > top.X + 2 && bottom.Y > top.Y + 2) {
                    fg.PushClipRect(top + Vector2.One, bottom - Vector2.One, false);
                    DrawTooltipText(fg, top + new Vector2(9f, 6f) * Scale, 340f * Scale, requestedTooltips[0], WithAlpha(TextFor(LastDark), tipAlpha));
                    fg.PopClipRect();
                }
                if(tipAlpha >= 0.5f) {
                    menu.Popup?.Cancel();
                    menu.Combo?.FinishClose();
                    ResetTooltipSlots(requestedTooltips, expandSlide: requestedTooltips.Count > 1);
                    stackedGraceRemaining = requestedTooltips.Count > 1 ? 0.045f : 0f;
                    Overlay.ReturnToTooltip(menu.Rect, menu.Alpha, target, tipAlpha: tipAlpha);
                }
                requestedTooltips.Clear();
                return;
            }
            var wasVisible = Overlay.Kind == SecondaryOverlayKind.Tooltip && Overlay.Visible;
            var requestedCount = requestedTooltips.Count;
            StepTooltipSlots(requestedTooltips, dt, wasVisible);
            if(requestedCount > 1) stackedGraceRemaining = 0.045f;
            else if(!UseStackedTooltipRender()) stackedGraceRemaining = 0f;
            requestedTooltips.Clear();
            Overlay.ShowTooltip(target, dt);
        } else if(Overlay.Kind == SecondaryOverlayKind.ContextMenu) {
            requestedTooltips.Clear();
            tooltipSlots.Clear();
            stackedGraceRemaining = 0f;
            Overlay.StepContextMenu(dt);
        } else if(Overlay.Kind == SecondaryOverlayKind.Tooltip && Overlay.IsOpen && tooltipSlots.Count > 1
            && !AnyComboOpen && !AnyPopupOpen && stackedGraceRemaining > 0f) {
            // Brief grace window when crossing tiny gaps between rows while a stacked tooltip is open.
            requestedTooltips.Clear();
            stackedGraceRemaining = MathF.Max(0f, stackedGraceRemaining - dt);
        } else {
            requestedTooltips.Clear();
            stackedGraceRemaining = 0f;
            Overlay.HideTooltip(dt);
            if(!Overlay.Visible) {
                tooltipSlots.Clear();
            } else {
                for(var i = tooltipSlots.Count - 1; i >= 0; i--) {
                    var slot = tooltipSlots[i];
                    slot.Width.Step(slot.Width.Target, dt, 0.14f, CurveMode.EaseOut);
                    slot.Height.Step(slot.Height.Target, dt, 0.14f, CurveMode.EaseOut);
                    slot.OffsetY.Step(slot.OffsetY.Target, dt, 0.13f, CurveMode.EaseOut);
                    if(slot.PrevText != null) {
                        slot.TextFade.Step(1f, dt, 0.13f, CurveMode.EaseOut);
                        if(slot.TextFade.Current >= 0.995f) slot.PrevText = null;
                    }
                    if(slot.Closing) {
                        slot.Alpha.Step(0f, dt, 0.11f, CurveMode.EaseInOut);
                        if(slot.Alpha.Current <= 0.005f) tooltipSlots.RemoveAt(i);
                    }
                }
            }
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
            if(frame.MenuAlpha <= 0.005f && frame.TooltipAlpha > 0.005f && UseStackedTooltipRender()) {
                var maxW = 340f * s;
                // Draw fading-out cards behind active cards so sliding bubbles stay crisp on top.
                for(var pass = 0; pass < 2; pass++) {
                    var wantAlive = pass == 1;
                    for(var i = 0; i < tooltipSlots.Count; i++) {
                        var slot = tooltipSlots[i];
                        if(slot.Alive != wantAlive) continue;
                        var slotAlpha = Math.Clamp(slot.Alpha.Current, 0f, 1f);
                        var cardBgAlpha = bgAlpha * slotAlpha;
                        var cardTextAlpha = frame.TooltipAlpha * slotAlpha;
                        if(cardBgAlpha <= 0.005f) continue;
                        var tipMin = Snap(new Vector2(rect.Min.X, rect.Min.Y + slot.OffsetY.Current));
                        var tipSize = new Vector2(MathF.Max(2f, MathF.Ceiling(slot.Width.Current)), MathF.Max(2f, MathF.Ceiling(slot.Height.Current)));
                        var tipMax = Snap(tipMin + tipSize);
                        var tipRect = new RectF(tipMin, tipMax);
                        using var overlayScope = new OverlayScope(fg, tipRect);
                        DrawSoftShadow(fg, tipMin, tipRect.Size, rounding, pressed: false, hovered: true, alphaScale: cardBgAlpha);
                        fg.AddRectFilled(tipMin, tipMax, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * cardBgAlpha)), rounding);
                        fg.PushClipRect(tipMin + new Vector2(1f, 1f), tipMax - new Vector2(1f, 1f), false);
                        var textStart = tipMin + new Vector2(9f, 6f) * s;
                        if(slot.PrevText != null) {
                            var k = Math.Clamp(slot.TextFade.Current, 0f, 1f);
                            DrawTooltipText(fg, textStart, maxW, slot.PrevText, WithAlpha(Text, cardTextAlpha * (1f - k)));
                            DrawTooltipText(fg, textStart, maxW, slot.Text, WithAlpha(Text, cardTextAlpha * k));
                        } else {
                            DrawTooltipText(fg, textStart, maxW, slot.Text, WithAlpha(Text, cardTextAlpha));
                        }
                        fg.PopClipRect();
                        fg.AddRect(tipMin, tipMax, ImGui.GetColorU32(WithAlpha(Border, Border.W * cardBgAlpha)), rounding, ImDrawFlags.None, 1f);
                    }
                }
            } else {
                using var overlayScope = new OverlayScope(fg, rect);
                DrawSoftShadow(fg, rect.Min, rect.Size, rounding, pressed: false, hovered: true, alphaScale: bgAlpha);
                fg.AddRectFilled(rect.Min, rect.Max, ImGui.GetColorU32(WithAlpha(PopupBg, PopupBg.W * bgAlpha)), rounding);
                fg.PushClipRect(rect.Min + new Vector2(1f, 1f), rect.Max - new Vector2(1f, 1f), false);

                if(frame.TooltipAlpha > 0.005f && tooltipSlots.Count > 0)
                    DrawTooltipText(fg, rect.Min + new Vector2(9f, 6f) * s, 340f * s, tooltipSlots[0].Text, WithAlpha(Text, frame.TooltipAlpha));

                if(frame.MenuAlpha > 0.005f && drawMenuContent != null)
                    drawMenuContent(fg, rect, frame.MenuAlpha);

                fg.PopClipRect();
                fg.AddRect(rect.Min, rect.Max, ImGui.GetColorU32(WithAlpha(Border, Border.W * bgAlpha)), rounding, ImDrawFlags.None, 1f);
            }
        } finally {
            CurrentDark = prevDark;
        }
    }
}
