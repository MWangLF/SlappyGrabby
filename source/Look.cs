using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.PluginInfo;

namespace GrabbySlappy;

/// <summary>Shared UI color palette, themed card backgrounds, icon text, and button widgets adapted to UiTheme light/dark themes.</summary>
internal static partial class Look {
    internal static Vector4 White => UiTheme.OnAccent;
    internal static Vector4 Coral => UiTheme.Rose;
    internal static Vector4 CoralLit => UiTheme.Accent;
    internal static Vector4 Teal => UiTheme.Iris;
    internal static Vector4 TealLit => UiTheme.IrisLit;
    internal static Vector4 Violet => UiTheme.Violet;
    internal static Vector4 VioletLit => UiTheme.Accent;
    internal static Vector4 Amber => UiTheme.Orchid;
    internal static Vector4 AmberLit => UiTheme.OrchidLit;
    internal static Vector4 Sky => UiTheme.Ice;
    internal static Vector4 Muted => UiTheme.TextMuted;
    internal static Vector4 Soft => UiTheme.TextSoft;
    internal static Vector4 Good => UiTheme.Success;
    internal static Vector4 Wait => UiTheme.Warning;
    internal static Vector4 CardBg => UiTheme.CardBg;
    internal static Vector4 PanelBackground => UiTheme.SurfaceBg;
    internal static Vector4 TileBg => UiTheme.TileBg;
    internal static Vector4 TileHover => UiTheme.TileHover;
    internal static Vector4 ChromeHover => UiTheme.TileHover;
    internal static Vector4 ChromeActive => UiTheme.AccentSoft;
    internal static Vector4 Stop => UiTheme.Danger;
    internal static Vector4 StopHover => UiTheme.DangerHover;

    /// <summary>A row's card behind something else (the Quick Bar): the same back, the same strip of colour.</summary>
    internal static void CardBack(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 accent) {
        UiTheme.DrawBevelBox(draw, min, max, UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, pressed: false, shadow: true);
        draw.AddRectFilled(min, new Vector2(min.X + 3 * Scale, max.Y), ImGui.GetColorU32(accent), UiTheme.CardRounding, ImDrawFlags.RoundCornersLeft);
    }

    /// <summary>A row's card: its colour, its icon and its title. Returns where its buttons start and how tall it is.</summary>
    internal static (Vector2 Start, float Height) RowBegin(string title, FontAwesomeIcon? icon, Vector4 accent, float width) {
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var height = RowHeight;
        UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, height), UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, pressed: false, shadow: true);
        draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(accent), UiTheme.CardRounding, ImDrawFlags.RoundCornersLeft);
        var x = CardInset;
        if(icon is { } i) { IconText(draw, at + new Vector2(x + 7 * Scale, height / 2), i, accent, 0.9f); x += 20 * Scale; }
        var size = ImGui.GetFontSize() * 1.05f;
        BigText(draw, at + new Vector2(x, (height - size) / 2), title, accent, 1.05f);
        return (at + new Vector2(RowLead(title, icon != null), 0), height);
    }

    internal static float RowLead(string title, bool icon) => CardInset + (icon ? 20 * Scale : 0f) + ImGui.CalcTextSize(title).X * 1.05f + 12 * Scale;

    /// <summary>A small round button: an icon (or a letter) - lit while going.</summary>
    internal static bool RoundTile(string id, FontAwesomeIcon? icon, string? letter, float size, bool lit, Vector4 accent, Vector4 litColour) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##rtile" + id, new Vector2(size, size));
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var bg = lit ? (hovered ? UiTheme.Mix(litColour, White, 0.14f) : litColour) : hovered ? TileHover : TileBg;
        draw.AddCircleFilled(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(bg), 24);
        if(!lit) draw.AddCircle(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle), 24, 1f);
        if(icon is { } i) IconText(draw, at + new Vector2(size / 2, size / 2), i, lit ? White : accent, 0.95f);
        else if(letter != null) {
            var text = ImGui.CalcTextSize(letter) * 1.05f;
            BigText(draw, at + (new Vector2(size, size) - text) / 2, letter, lit ? White : Soft, 1.05f);
        }
        return pressed;
    }

    internal static Vector4 ActionBackground => UiTheme.TileBg;
    internal static Vector4 ActionHover(bool pressed) => pressed ? UiTheme.AccentSoft : UiTheme.TileHover;

    internal static bool ActionTile(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
        bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = false) {
        var pressed = ActionButton("##action" + id, icon, text, size, lit, accent, fill, missing, coloured);
        PanelOutline(lit);
        return pressed;
    }

    internal static bool ActionButton(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
        bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = true) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        var bg = lit
            ? (coloured ? fill : UiTheme.Accent)
            : hovered ? ActionHover(active) : ActionBackground;
        if(lit && hovered) bg = UiTheme.Mix(bg, White, active ? 0.06f : 0.14f);
        var round = UiTheme.ControlRounding;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), round);
        if(hovered || lit) draw.AddRect(at, at + size, ImGui.GetColorU32(lit ? accent : UiTheme.BorderActive), round);
        var color = missing && !hovered ? Muted : lit ? White : hovered ? UiTheme.Text : Soft;
        var labelSize = text == null ? Vector2.Zero : ImGui.CalcTextSize(text);
        var center = at + size / 2;
        if(icon is { } glyph) {
            var iconColor = coloured && !lit ? accent : color;
            IconText(draw, center - new Vector2(text == null ? 0 : (labelSize.X + 6 * Scale) / 2, 0), glyph, iconColor, 0.92f);
            center.X += 11 * Scale;
        }
        if(text != null) draw.AddText(center - labelSize / 2, ImGui.GetColorU32(color), text);
        return pressed;
    }

    internal static float RoleWidth => MathF.Max(ImGui.CalcTextSize("TOP").X, ImGui.CalcTextSize("BOT").X) + 12 * Scale;

    internal static bool CompactRoleSwitch(Vector2 at, float height, ref bool bottom) {
        var width = RoleWidth + Scale;
        var segment = new Vector2(width, height);
        var size = new Vector2(2 * width, height);
        var draw = ImGui.GetWindowDrawList();
        var previous = bottom;
        var hovered = -1;
        for(var i = 0; i < 2; i++) {
            var bot = i == 1;
            ImGui.SetCursorScreenPos(at + new Vector2(i * width, 0));
            if(ImGui.InvisibleButton(bot ? "##actionrolebot" : "##actionroletop", segment)) bottom = bot;
            if(ImGui.IsItemHovered()) {
                hovered = i;
                PluginTip.Action(bot ? "受（被目标）" : "攻（对目标）");
            }
        }

        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(UiTheme.SurfaceBg), height / 2);
        draw.AddRect(at, at + size, ImGui.GetColorU32(hovered >= 0 ? UiTheme.BorderActive : UiTheme.Border), height / 2, ImDrawFlags.None, Scale);
        var inset = new Vector2(2 * Scale);
        var selected = at + new Vector2(bottom ? width : 0, 0);
        draw.AddRectFilled(selected + inset, selected + segment - inset, ImGui.GetColorU32(UiTheme.Accent), height / 2 - inset.Y);
        for(var i = 0; i < 2; i++) {
            var text = i == 0 ? "TOP" : "BOT";
            var color = (i == 1) == bottom ? White : hovered == i ? UiTheme.Text : Soft;
            var origin = at + new Vector2(i * width, 0) + (segment - ImGui.CalcTextSize(text)) / 2;
            draw.AddText(origin, ImGui.GetColorU32(color), text);
        }
        return previous != bottom;
    }

    private const float CardPadding = 12f;
    internal static float CardInset => CardPadding * Scale;
    internal static float RowHeight => 40 * Scale;
    internal static float BlockGap => 8 * Scale;

    internal static bool StopButton(Vector2 size, bool busy) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##stopall", size);
        var draw = ImGui.GetWindowDrawList();
        var bg = ImGui.IsItemActive() ? UiTheme.DangerActive : ImGui.IsItemHovered() ? StopHover : busy ? Stop : UiTheme.DangerSoft;
        var ink = busy || ImGui.IsItemHovered() || ImGui.IsItemActive() ? White : UiTheme.Danger;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), UiTheme.ControlRounding);
        draw.AddRect(at, at + size, ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Danger, 0.55f)), UiTheme.ControlRounding);
        IconText(draw, at + new Vector2(16 * Scale, size.Y / 2), FontAwesomeIcon.HandPaper, ink, 1f);
        draw.AddText(at + new Vector2(30 * Scale, (size.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(ink), "全部停止");
        return pressed;
    }

    /// <summary>A tile with just its name.</summary>
    internal static bool TextTile(string id, string label, float width, float height, bool lit, Vector4 litColour) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##ttile" + id, new Vector2(width, height));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        var bg = lit ? (hovered ? UiTheme.Mix(litColour, White, 0.12f) : litColour) : hovered ? TileHover : TileBg;
        if(active) bg = lit ? UiTheme.AccentActive : UiTheme.AccentSoft;
        draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(bg), UiTheme.CardRounding);
        if(!lit) draw.AddRect(at, at + new Vector2(width, height), ImGui.GetColorU32(hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle), UiTheme.CardRounding);
        var scale = 1.05f;
        var size = ImGui.CalcTextSize(label) * scale;
        BigText(draw, at + (new Vector2(width, height) - size) / 2, label, lit ? White : UiTheme.Text, scale);
        return pressed;
    }

    /// <summary>A round button with an icon in it.</summary>
    internal static bool RoundIcon(string id, FontAwesomeIcon icon, float size) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##round" + id, new Vector2(size, size));
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var bg = hovered ? TileHover : TileBg;
        draw.AddCircleFilled(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(bg), 24);
        draw.AddCircle(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle), 24, 1f);
        IconText(draw, at + new Vector2(size / 2, size / 2), icon, hovered ? UiTheme.Text : Soft, 0.95f);
        return pressed;
    }

    /// <summary>A pill: a rounded label (outlined) - or, with a fill and a height, a pill-shaped button.</summary>
    internal static bool Pill(string text, Vector4 colour, Vector4? fill = null, float height = 0) {
        var size = ImGui.CalcTextSize(text);
        var pad = new Vector2(8 * Scale, 2 * Scale);
        var box = new Vector2(size.X + pad.X * 2, height > 0 ? height : size.Y + pad.Y * 2);
        var at = ImGui.GetCursorScreenPos();
        var pressed = fill != null && ImGui.InvisibleButton("##pill" + text, box);
        if(fill == null) ImGui.Dummy(box);
        var draw = ImGui.GetWindowDrawList();
        if(fill is { } f) draw.AddRectFilled(at, at + box, ImGui.GetColorU32(ImGui.IsItemHovered() ? UiTheme.Mix(f, White, 0.14f) : f), box.Y / 2);
        else draw.AddRect(at, at + box, ImGui.GetColorU32(colour), box.Y / 2, ImDrawFlags.None, 1.2f * Scale);
        draw.AddText(at + (box - size) / 2, ImGui.GetColorU32(colour), text);
        return pressed;
    }

    /// <summary>Text drawn bigger than the rest.</summary>
    internal static void BigText(ImDrawListPtr draw, Vector2 at, string text, Vector4 colour, float scale) {
        var px = ImGui.GetFontSize() * scale;
        draw.AddText(SharpFonts.For(px), px, at, ImGui.GetColorU32(colour), text);
    }

    internal const FontAwesomeIcon BalloonIcon = UiTheme.BalloonIcon;

    private static void DrawBalloonIcon(ImDrawListPtr draw, Vector2 centre, Vector4 colour, float scale) {
        var size = ImGui.GetFontSize() * scale;
        var col = ImGui.GetColorU32(colour);
        var body = centre - new Vector2(0, size * 0.14f);
        float rx = size * 0.32f, ry = size * 0.38f;
        draw.PathClear();
        for(var i = 0; i < 28; i++) {
            var a = i / 28f * MathF.PI * 2;
            var squeeze = MathF.Sin(a) > 0 ? 1f - 0.18f * MathF.Sin(a) : 1f;
            draw.PathLineTo(body + new Vector2(MathF.Cos(a) * rx * squeeze, MathF.Sin(a) * ry));
        }
        draw.PathFillConvex(col);
        var bottom = body + new Vector2(0, ry);
        draw.AddTriangleFilled(bottom + new Vector2(-size * 0.07f, size * 0.07f), bottom + new Vector2(size * 0.07f, size * 0.07f), bottom - new Vector2(0, size * 0.03f), col);
        var top = bottom + new Vector2(0, size * 0.07f);
        draw.AddBezierCubic(top, top + new Vector2(size * 0.12f, size * 0.12f), top + new Vector2(-size * 0.12f, size * 0.2f), top + new Vector2(size * 0.04f, size * 0.33f), col, MathF.Max(1f, size * 0.055f));
        draw.AddCircleFilled(body + new Vector2(-rx * 0.4f, -ry * 0.42f), size * 0.065f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.55f * colour.W)), 10);
    }

    internal static void IconText(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
        if(icon == BalloonIcon) { DrawBalloonIcon(draw, centre, colour, scale); return; }
        using(SharpFonts.Icon()) IconDrawn(draw, centre, icon, colour, scale);
    }

    private static void IconDrawn(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
        var text = icon.ToIconString();
        var fontSize = ImGui.GetFontSize() * scale;
        var font = SharpFonts.For(fontSize, true);
        var at = centre - ImGui.CalcTextSize(text) * scale / 2;
        unsafe {
            var glyph = font.FindGlyph(text[0]);
            if(glyph != null && font.FontSize > 0) {
                var k = fontSize / font.FontSize;
                at = centre - new Vector2(glyph->X0 + glyph->X1, glyph->Y0 + glyph->Y1) * (k / 2);
            }
        }
        draw.AddText(font, fontSize, at, ImGui.GetColorU32(colour), text);
    }

    internal static void Tip(string text) { if(ImGui.IsItemHovered()) PluginTip.Text(text); }

    internal static readonly Vector4 DiscordBlue = new(0.345f, 0.396f, 0.949f, 1f);
    internal static readonly Vector4 KofiOrange = new(1f, 0.506f, 0.247f, 1f);

    internal static void SplitLinks(float width, float height, float textScale = 0.9f) {
        var at = ImGui.GetCursorScreenPos();
        var half = new Vector2(width, height / 2);
        var draw = ImGui.GetWindowDrawList();
        var rounding = 8 * Scale;
        Half("discord", "Discord", DiscordBlue, at, ImDrawFlags.RoundCornersTop, DiscordInvite, "加入 Discord（会在浏览器中打开）");
        Half("kofi", "Ko-Fi", KofiOrange, at + new Vector2(0, half.Y), ImDrawFlags.RoundCornersBottom, KofiLink, KofiTip);
        ImGui.SetCursorScreenPos(at + new Vector2(0, height));
        ImGui.Dummy(new Vector2(width, 0));

        void Half(string id, string text, Vector4 colour, Vector2 corner, ImDrawFlags corners, string link, string tip) {
            ImGui.SetCursorScreenPos(corner);
            if(ImGui.InvisibleButton("##link" + id, half)) Dalamud.Utility.Util.OpenLink(link);
            var hovered = ImGui.IsItemHovered();
            draw.AddRectFilled(corner, corner + half, ImGui.GetColorU32(hovered ? UiTheme.Mix(colour, White, 0.14f) : colour), rounding, corners);
            var size = ImGui.CalcTextSize(text) * textScale;
            draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * textScale, corner + (half - size) / 2, ImGui.GetColorU32(White), text);
            if(hovered) PluginTip.Text(tip);
        }
    }

    internal static float Scale => UiScale;

    internal static Vector4 DpsPink => UiTheme.Rose;
    internal static Vector4 DpsPinkLit => UiTheme.Accent;

    internal static bool DpsSwitch(string id, string label, ref bool value, Vector2 rightEnd) {
        var draw = ImGui.GetWindowDrawList();
        var size = new Vector2(36 * Scale, 18 * Scale);
        var labelSize = ImGui.CalcTextSize(label);
        var at = rightEnd - new Vector2(size.X, 0);
        draw.AddText(new Vector2(at.X - labelSize.X - 8 * Scale, at.Y + (size.Y - labelSize.Y) / 2), ImGui.GetColorU32(Soft), label);
        ImGui.SetCursorScreenPos(new Vector2(at.X - labelSize.X - 8 * Scale, at.Y));
        var buttonId = "##" + id;
        var pressed = ImGui.InvisibleButton(buttonId, new Vector2(size.X + labelSize.X + 8 * Scale, size.Y));
        if(pressed) value = !value;
        DrawToggleTrack(buttonId, value, pressed, at, size.X, size.Y);
        return pressed;
    }

    internal static bool DpsPill(string id, string label, Vector2 size, Vector4 fill) =>
        ActionButton("##" + id, null, label, size, true, Coral, fill);

    internal static bool ToyButton(string id, string label, Vector2 size, bool active) =>
        active ? DpsHazardPill(id, label, size) :
            ActionButton("##" + id, FontAwesomeIcon.Flask, label, size, false, Coral, DpsPinkLit);

    private static readonly Vector4 HazardYellow = new(1f, 0.8f, 0.1f, 1f);
    private static readonly Vector4 HazardBlack = new(0.07f, 0.07f, 0.07f, 1f);
    private static readonly Vector4 HazardStripe = new(0.1f, 0.08f, 0.02f, 0.38f);

    private static void HazardStripes(ImDrawListPtr draw, Vector2 min, Vector2 max) {
        var bar = 7 * Scale;
        var step = bar * 2;
        var height = max.Y - min.Y;
        draw.PushClipRect(min, max, true);
        for(var x = min.X - height; x < max.X + step; x += step)
            draw.AddQuadFilled(new Vector2(x, max.Y), new Vector2(x + bar, max.Y), new Vector2(x + bar + height, min.Y), new Vector2(x + height, min.Y), ImGui.GetColorU32(HazardStripe));
        draw.PopClipRect();
    }

    internal static bool DpsHazardPill(string id, string label, Vector2 size) {
        var at = ImGui.GetCursorScreenPos();
        var pressed = ImGui.InvisibleButton("##" + id, size);
        var draw = ImGui.GetWindowDrawList();
        var rounding = UiTheme.ControlRounding;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(ImGui.IsItemHovered() ? HazardYellow * new Vector4(1.08f, 1.08f, 1.08f, 1f) : HazardYellow), rounding);
        HazardStripes(draw, at + new Vector2(rounding * 0.5f, 0), at + size - new Vector2(rounding * 0.5f, 0));
        var text = ImGui.CalcTextSize(label);
        IconText(draw, at + new Vector2((size.X - text.X) / 2 - 3 * Scale, size.Y / 2), FontAwesomeIcon.Flask, HazardBlack, .92f);
        draw.AddText(at + (size - text) / 2 + new Vector2(11 * Scale, 0), ImGui.GetColorU32(HazardBlack), label);
        return pressed;
    }

    internal static bool DpsHazardHeader(string label) {
        ImGui.PushStyleColor(ImGuiCol.Header, HazardYellow);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, HazardYellow * new Vector4(1.08f, 1.08f, 1.08f, 1f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, HazardYellow);
        ImGui.PushStyleColor(ImGuiCol.Text, HazardBlack);
        var open = ImGui.CollapsingHeader(label);
        ImGui.PopStyleColor(4);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        HazardStripes(ImGui.GetWindowDrawList(), min, max);
        return open;
    }

    internal static void DpsHeaderStyle(bool push) {
        if(push) {
            ImGui.PushStyleColor(ImGuiCol.Header, UiTheme.Header);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, UiTheme.HeaderHovered);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, UiTheme.AccentSoft);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, UiTheme.ControlRounding);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6 * UiScale, 3 * UiScale));
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 4 * UiScale));
        } else {
            ImGui.PopStyleVar(3);
            ImGui.PopStyleColor(3);
        }
    }

    internal static void DpsComboStyle(bool push) {
        if(push) {
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(12 * Scale, ImGui.GetStyle().FramePadding.Y));
            ImGui.PushStyleColor(ImGuiCol.FrameBg, TileBg);
            ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, TileHover);
            ImGui.PushStyleColor(ImGuiCol.Button, TileBg);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, TileHover);
        } else {
            ImGui.PopStyleColor(4);
            ImGui.PopStyleVar(2);
        }
    }

    internal readonly ref struct PanelStyle {
        public PanelStyle() {
            ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, UiTheme.ControlRounding);
        }

        public void Dispose() {
            ImGui.PopStyleVar();
        }
    }

    internal static Vector4 PanelAccent => UiTheme.Highlight;
    internal static Vector4 PanelSelection => UiTheme.Accent;

    internal static void PanelOutline(bool lit) {
        if(lit || ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), ImGui.GetColorU32(UiTheme.BorderSubtle), UiTheme.ControlRounding);
    }

    internal static bool PanelChoice(string label, float width, bool selected, FontAwesomeIcon? icon = null) =>
        ActionButton(label, icon, label, new Vector2(width, ImGui.GetFrameHeight() * 1.14f),
            selected, PanelAccent, PanelSelection);

    internal static void ExpressionNotice(float width, string title, string message) {
        var em = ImGui.GetFontSize();
        var at = ImGui.GetCursorScreenPos();
        var wrap = width - 1.3f * em;
        var size = new Vector2(width, 2.4f * em + ImGui.CalcTextSize(message, false, wrap).Y);
        var draw = ImGui.GetWindowDrawList();
        var accent = UiTheme.Warning;
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(accent with { W = .13f }), .35f * em);
        draw.AddRect(at, at + size, ImGui.GetColorU32(accent with { W = .55f }), .35f * em);
        IconText(draw, at + new Vector2(1.1f, 1f) * em, FontAwesomeIcon.ExclamationTriangle, accent, 1f);
        draw.AddText(at + new Vector2(2.1f, .5f) * em, ImGui.GetColorU32(accent), title);
        draw.AddText(ImGui.GetFont(), em, at + new Vector2(.65f, 1.9f) * em, ImGui.GetColorU32(ImGuiCol.Text), message, wrap);
        ImGui.Dummy(size);
    }

    internal static void PanelHeading(string text, FontAwesomeIcon icon, float width) {
        var at = ImGui.GetCursorScreenPos();
        var em = ImGui.GetFontSize();
        var draw = ImGui.GetWindowDrawList();
        IconText(draw, at + new Vector2(em * 0.55f, em * 0.8f), icon, PanelAccent, 0.94f);
        draw.AddText(at + new Vector2(1.5f * em, 0.3f * em), ImGui.GetColorU32(ImGuiCol.Text), text);
        var start = ImGui.CalcTextSize(text).X + 2.2f * em;
        if(start < width) draw.AddLine(at + new Vector2(start, 0.8f * em), at + new Vector2(width, 0.8f * em), ImGui.GetColorU32(ImGuiCol.Separator));
        ImGui.Dummy(new Vector2(width, em * 1.6f));
    }

    internal static bool PanelFold(string id, string text, FontAwesomeIcon icon, ref bool open, float width, float reserve = 0, Action<Vector2>? extras = null) {
        var em = ImGui.GetFontSize();
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(width, em * 1.6f);
        var arrow = 1.6f * em;
        var draw = ImGui.GetWindowDrawList();
        if(ImGui.InvisibleButton(id, size - new Vector2(reserve + arrow, 0))) open = !open;
        var hovered = ImGui.IsItemHovered();
        ImGui.SetCursorScreenPos(at + new Vector2(width - arrow, 0));
        if(ImGui.InvisibleButton(id + "arrow", new Vector2(arrow, size.Y))) open = !open;
        hovered |= ImGui.IsItemHovered();
        if(hovered) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(UiTheme.TileHover with { W = 0.55f }), UiTheme.ControlRounding);
        IconText(draw, at + new Vector2(em * .55f, em * .8f), icon, PanelAccent, .94f);
        draw.AddText(at + new Vector2(1.5f * em, .3f * em), ImGui.GetColorU32(ImGuiCol.Text), text);
        var start = ImGui.CalcTextSize(text).X + 2.2f * em;
        var end = width - arrow - reserve;
        if(start < end) draw.AddLine(at + new Vector2(start, .8f * em), at + new Vector2(end, .8f * em), ImGui.GetColorU32(ImGuiCol.Separator));
        IconText(draw, at + new Vector2(width - .7f * em, .8f * em), open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
            hovered ? PanelAccent : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled], .7f);
        if(extras != null) extras(at + new Vector2(width - arrow - reserve, 0));
        ImGui.SetCursorScreenPos(at + new Vector2(0, size.Y));
        ImGui.Dummy(Vector2.Zero);
        return open;
    }

    internal static float Em => ImGui.GetFontSize();

    internal static float PresetSaveWidth => ImGui.CalcTextSize("Save").X + 2.6f * Em;

    internal static bool ToolButton(string label, FontAwesomeIcon icon, float width, Vector4 ink,
        bool iconOnly = false, string? hint = null, bool active = false, float high = 0) {
        var show = !iconOnly && ImGui.CalcTextSize(label).X + 30 * Scale <= width;
        var hit = ActionButton(label, icon, show ? label : null,
            new Vector2(width, MathF.Max(high, ImGui.GetFrameHeight())), active, ink, UiTheme.Accent);
        if((!show || hint != null) && ImGui.IsItemHovered()) PluginTip.Action(hint ?? label);
        return hit;
    }
}
