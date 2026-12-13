using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace GrabbySlappy;

/// <summary>
/// Rounded dark-purple theme and shared card/header widgets inspired by XcpCam.
/// When <c>darkPurple</c> is false, clean rounded geometry still applies while leaving Dalamud's own colors intact.
/// </summary>
internal static class UiTheme {
    public static float Scale => ImGuiHelpers.GlobalScale;
    public static float CardRounding => 10f * Scale;
    public static bool CurrentDark { get; private set; } = true;
    public static float CurrentRightPad { get; private set; }

    /// <summary>Available width inside the current window or <see cref="CardScope"/>.</summary>
    public static float InnerAvailWidth => MathF.Max(20f, ImGui.GetContentRegionAvail().X - CurrentRightPad);

    private static Vector4 Rgba(byte r, byte g, byte b, byte a = 255)
        => new(r / 255f, g / 255f, b / 255f, a / 255f);

    // ---- Dark obsidian-violet surfaces (XcpCam-inspired) ----
    public static readonly Vector4 WindowBg = Rgba(22, 21, 28, 248);
    public static readonly Vector4 FloatingBg = Rgba(20, 19, 26, 238);
    public static readonly Vector4 ChildBg = Rgba(28, 27, 36, 255);
    public static readonly Vector4 CardBg = Rgba(33, 31, 42, 255);
    public static readonly Vector4 CardBgHover = Rgba(42, 39, 54, 255);
    public static readonly Vector4 TileBg = Rgba(46, 44, 58, 255);
    public static readonly Vector4 TileHover = Rgba(64, 59, 86, 255);
    public static readonly Vector4 PopupBg = Rgba(26, 25, 34, 252);
    public static readonly Vector4 Border = Rgba(66, 60, 88, 220);
    public static readonly Vector4 BorderActive = Rgba(124, 102, 240, 215);
    public static readonly Vector4 Separator = Rgba(68, 62, 90, 190);
    public static readonly Vector4 TitleBg = Rgba(18, 17, 24, 255);
    public static readonly Vector4 TitleBgActive = Rgba(30, 25, 48, 255);
    public static readonly Vector4 FrameBg = Rgba(43, 41, 54, 255);
    public static readonly Vector4 FrameBgHovered = Rgba(56, 52, 74, 255);
    public static readonly Vector4 FrameBgActive = Rgba(68, 60, 98, 255);
    public static readonly Vector4 Button = Rgba(48, 45, 62, 255);
    public static readonly Vector4 ButtonHovered = Rgba(68, 62, 96, 255);
    public static readonly Vector4 Header = Rgba(48, 44, 68, 255);
    public static readonly Vector4 HeaderHovered = Rgba(74, 64, 128, 255);
    public static readonly Vector4 Tab = Rgba(36, 34, 48, 255);
    public static readonly Vector4 TabHovered = Rgba(88, 70, 192, 255);
    public static readonly Vector4 TabUnfocused = Rgba(30, 28, 40, 255);
    public static readonly Vector4 TabUnfocusedActive = Rgba(72, 56, 158, 255);
    public static readonly Vector4 ScrollbarBg = Rgba(18, 17, 24, 180);
    public static readonly Vector4 ScrollbarGrab = Rgba(66, 62, 84, 255);
    public static readonly Vector4 ScrollbarGrabHovered = Rgba(92, 84, 124, 255);
    public static readonly Vector4 TableHeaderBg = Rgba(36, 34, 48, 255);
    public static readonly Vector4 TableBorderStrong = Rgba(64, 58, 86, 220);
    public static readonly Vector4 TableBorderLight = Rgba(48, 44, 64, 150);
    public static readonly Vector4 TableRowAlt = Rgba(255, 255, 255, 10);

    // ---- Typography ----
    public static readonly Vector4 Text = Rgba(244, 243, 250);
    public static readonly Vector4 TextSoft = Rgba(224, 220, 238);
    public static readonly Vector4 TextMuted = Rgba(150, 146, 172);

    // ---- Electric violet brand & harmonized section palette ----
    public static readonly Vector4 Accent = Rgba(104, 78, 232);
    public static readonly Vector4 AccentHover = Rgba(126, 102, 248);
    public static readonly Vector4 AccentActive = Rgba(84, 61, 206);
    public static readonly Vector4 AccentSoft = Rgba(104, 78, 232, 110);
    public static readonly Vector4 CheckMark = Rgba(168, 148, 255);

    public static readonly Vector4 Violet = Rgba(166, 144, 255);
    public static readonly Vector4 VioletLit = Rgba(104, 78, 232);
    public static readonly Vector4 Iris = Rgba(130, 168, 255);
    public static readonly Vector4 IrisLit = Rgba(76, 108, 210);
    public static readonly Vector4 Orchid = Rgba(214, 128, 255);
    public static readonly Vector4 OrchidLit = Rgba(142, 74, 214);
    public static readonly Vector4 Rose = Rgba(234, 116, 204);
    public static readonly Vector4 RoseLit = Rgba(178, 66, 156);
    public static readonly Vector4 Ice = Rgba(148, 180, 255);

    // ---- Semantic status & safety colors ----
    public static readonly Vector4 Success = Rgba(98, 216, 138);
    public static readonly Vector4 Warning = Rgba(245, 184, 72);
    public static readonly Vector4 Danger = Rgba(214, 58, 74);
    public static readonly Vector4 DangerHover = Rgba(236, 78, 92);
    public static readonly Vector4 DangerActive = Rgba(176, 40, 56);

    private static Vector4 ThemeCol(ImGuiCol which) => ImGui.ColorConvertU32ToFloat4(ImGui.GetColorU32(which));

    public static Vector4 CardBgFor(bool dark) => dark ? CardBg : ThemeCol(ImGuiCol.FrameBg);
    public static Vector4 CardBgHoverFor(bool dark) => dark ? CardBgHover : ThemeCol(ImGuiCol.FrameBgHovered);
    public static Vector4 TileBgFor(bool dark) => dark ? TileBg : ThemeCol(ImGuiCol.Button);
    public static Vector4 TileHoverFor(bool dark) => dark ? TileHover : ThemeCol(ImGuiCol.ButtonHovered);
    public static Vector4 BorderFor(bool dark) => dark ? Border : ThemeCol(ImGuiCol.Border);
    public static Vector4 BorderActiveFor(bool dark) => dark ? BorderActive : ThemeCol(ImGuiCol.ButtonActive);

    public static uint SectionLineU32(bool dark)
        => dark ? ImGui.ColorConvertFloat4ToU32(Separator) : ImGui.GetColorU32(ImGuiCol.Separator);

    /// <summary>Pushes rounded window geometry and (when enabled) the black-purple palette. Dispose in PostDraw() or at scope end.</summary>
    public static IDisposable PushWindow(bool darkPurple, bool floating = false) {
        float s = Scale;
        int vars = 0, cols = 0;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, (floating ? 9f : 10f) * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 8f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, floating ? new Vector2(8f * s, 6f * s) : new Vector2(10f * s, 8f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(7f * s, 4f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6f * s, 5f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(5f * s, 4f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 9f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f); vars++;

        if(darkPurple) cols = PushDarkPurpleColors(floating);

        var prevDark = CurrentDark;
        CurrentDark = darkPurple;
        return new Scope(vars, cols, prevDark);
    }

    private static int PushDarkPurpleColors(bool floating) {
        int n = 0;
        void C(ImGuiCol col, Vector4 value) { ImGui.PushStyleColor(col, value); n++; }

        C(ImGuiCol.Text, Text);
        C(ImGuiCol.TextDisabled, TextMuted);
        C(ImGuiCol.WindowBg, floating ? FloatingBg : WindowBg);
        C(ImGuiCol.ChildBg, ChildBg);
        C(ImGuiCol.PopupBg, PopupBg);
        C(ImGuiCol.Border, Border);
        C(ImGuiCol.BorderShadow, Vector4.Zero);
        C(ImGuiCol.FrameBg, FrameBg);
        C(ImGuiCol.FrameBgHovered, FrameBgHovered);
        C(ImGuiCol.FrameBgActive, FrameBgActive);
        C(ImGuiCol.TitleBg, TitleBg);
        C(ImGuiCol.TitleBgActive, TitleBgActive);
        C(ImGuiCol.TitleBgCollapsed, TitleBg);
        C(ImGuiCol.MenuBarBg, TitleBg);
        C(ImGuiCol.ScrollbarBg, ScrollbarBg);
        C(ImGuiCol.ScrollbarGrab, ScrollbarGrab);
        C(ImGuiCol.ScrollbarGrabHovered, ScrollbarGrabHovered);
        C(ImGuiCol.ScrollbarGrabActive, Accent);
        C(ImGuiCol.CheckMark, CheckMark);
        C(ImGuiCol.SliderGrab, Accent);
        C(ImGuiCol.SliderGrabActive, AccentHover);
        C(ImGuiCol.Button, Button);
        C(ImGuiCol.ButtonHovered, ButtonHovered);
        C(ImGuiCol.ButtonActive, Accent);
        C(ImGuiCol.Header, Header);
        C(ImGuiCol.HeaderHovered, HeaderHovered);
        C(ImGuiCol.HeaderActive, Accent);
        C(ImGuiCol.Separator, Separator);
        C(ImGuiCol.SeparatorHovered, Accent);
        C(ImGuiCol.SeparatorActive, AccentHover);
        C(ImGuiCol.ResizeGrip, Rgba(104, 78, 232, 70));
        C(ImGuiCol.ResizeGripHovered, Rgba(126, 102, 248, 180));
        C(ImGuiCol.ResizeGripActive, AccentHover);
        C(ImGuiCol.Tab, Tab);
        C(ImGuiCol.TabHovered, TabHovered);
        C(ImGuiCol.TabActive, Accent);
        C(ImGuiCol.TabUnfocused, TabUnfocused);
        C(ImGuiCol.TabUnfocusedActive, TabUnfocusedActive);
        C(ImGuiCol.TableHeaderBg, TableHeaderBg);
        C(ImGuiCol.TableBorderStrong, TableBorderStrong);
        C(ImGuiCol.TableBorderLight, TableBorderLight);
        C(ImGuiCol.TableRowBg, Vector4.Zero);
        C(ImGuiCol.TableRowBgAlt, TableRowAlt);
        C(ImGuiCol.TextSelectedBg, AccentSoft);
        return n;
    }

    /// <summary>Labeled section header with optional FontAwesome icon and subtle horizontal rule (XcpCam-style).</summary>
    public static void SectionHeader(string title, bool dark, FontAwesomeIcon? icon = null, Vector4? accent = null) {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        float availW = InnerAvailWidth;
        float lineH = ImGui.GetTextLineHeight();
        var col = accent ?? (dark ? Violet : ThemeCol(ImGuiCol.Text));

        if(icon is { } ic) {
            using(ImRaii.PushFont(UiBuilder.IconFont))
                ImGui.TextColored(col, ic.ToIconString());
            ImGui.SameLine(0, 6f * Scale);
        }
        ImGui.TextColored(dark ? Text : ThemeCol(ImGuiCol.Text), title);
        float textEndX = ImGui.GetItemRectMax().X;
        float lineStartX = textEndX + 8f * Scale;
        float lineEndX = start.X + availW;
        if(lineEndX - lineStartX > 14f * Scale) {
            float y = start.Y + lineH * 0.55f;
            dl.AddLine(new Vector2(lineStartX, y), new Vector2(lineEndX, y), SectionLineU32(dark), 1f);
        }
        ImGui.Spacing();
    }

    /// <summary>Two-option rounded pill segmented toggle (e.g., Naked layer | Underwear layer).</summary>
    public static bool SegmentedTwo(string id, string left, string right, ref bool rightSelected, bool dark) {
        bool changed = false;
        float s = Scale;
        var dl = ImGui.GetWindowDrawList();
        float h = ImGui.GetFrameHeight() + 4f * s;
        float segW = MathF.Max(MathF.Max(ImGui.CalcTextSize(left).X, ImGui.CalcTextSize(right).X) + 28f * s, 86f * s);
        float totalW = segW * 2f + 4f * s;
        var at = ImGui.GetCursorScreenPos();
        float radius = h * 0.5f;

        dl.AddRectFilled(at, at + new Vector2(totalW, h), ImGui.GetColorU32(dark ? ChildBg : ThemeCol(ImGuiCol.FrameBg)), radius);
        dl.AddRect(at, at + new Vector2(totalW, h), ImGui.GetColorU32(BorderFor(dark)), radius, ImDrawFlags.None, 1f);

        for(int i = 0; i < 2; i++) {
            bool picked = (i == 1) == rightSelected;
            var segAt = at + new Vector2(2f * s + i * segW, 2f * s);
            var segSize = new Vector2(segW, h - 4f * s);
            ImGui.SetCursorScreenPos(segAt);
            if(ImGui.InvisibleButton($"##{id}_{i}", segSize) && !picked) {
                rightSelected = i == 1;
                changed = true;
            }
            bool hovered = ImGui.IsItemHovered();
            if(picked) dl.AddRectFilled(segAt, segAt + segSize, ImGui.GetColorU32(dark ? Accent : ThemeCol(ImGuiCol.ButtonActive)), segSize.Y * 0.5f);
            else if(hovered) dl.AddRectFilled(segAt, segAt + segSize, ImGui.GetColorU32(TileHoverFor(dark)), segSize.Y * 0.5f);

            string word = i == 0 ? left : right;
            var textSize = ImGui.CalcTextSize(word);
            var textCol = picked ? Text : (hovered ? TextSoft : TextMuted);
            dl.AddText(segAt + (segSize - textSize) * 0.5f, ImGui.GetColorU32(dark ? textCol : ThemeCol(picked ? ImGuiCol.Text : ImGuiCol.TextDisabled)), word);
        }

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(totalW, h));
        return changed;
    }

    /// <summary>
    /// Auto-height rounded card using DrawList channel splitting (XcpCam-style).
    /// Do NOT nest <see cref="CardScope"/> or call <see cref="ImGui.BeginTable"/> inside it.
    /// </summary>
    public static CardScope Card(string id, bool dark, float padding = 10f)
        => new(id, dark, padding);

    public readonly struct CardScope : IDisposable {
        private readonly ImDrawListPtr _dl;
        private readonly Vector2 _min;
        private readonly float _width;
        private readonly float _pad;
        private readonly float _prevRightPad;
        private readonly bool _dark;

        public CardScope(string id, bool dark, float padding) {
            _dark = dark;
            _pad = padding * Scale;
            _prevRightPad = CurrentRightPad;
            CurrentRightPad = _prevRightPad + _pad;
            _dl = ImGui.GetWindowDrawList();
            _min = ImGui.GetCursorScreenPos();
            _width = MathF.Max(40f, ImGui.GetContentRegionAvail().X - _prevRightPad);

            ImGui.PushID(id);
            _dl.ChannelsSplit(2);
            _dl.ChannelsSetCurrent(1);
            ImGui.BeginGroup();
            float topGap = MathF.Max(1f, _pad - ImGui.GetStyle().ItemSpacing.Y);
            ImGui.Dummy(new Vector2(_width, topGap));
            ImGui.Indent(_pad);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + MathF.Max(40f, _width - _pad * 2f));
        }

        public void Dispose() {
            ImGui.PopTextWrapPos();
            ImGui.Unindent(_pad);
            float bottomGap = MathF.Max(1f, _pad - ImGui.GetStyle().ItemSpacing.Y);
            ImGui.Dummy(new Vector2(_width, bottomGap));
            ImGui.EndGroup();
            var max = new Vector2(_min.X + _width, ImGui.GetItemRectMax().Y);
            _dl.ChannelsSetCurrent(0);
            float rounding = 8f * Scale;
            _dl.AddRectFilled(_min, max, ImGui.GetColorU32(CardBgFor(_dark)), rounding);
            _dl.AddRect(_min, max, ImGui.GetColorU32(BorderFor(_dark)), rounding, ImDrawFlags.None, 1f);
            _dl.ChannelsMerge();
            ImGui.PopID();
            CurrentRightPad = _prevRightPad;
        }
    }

    private sealed class Scope(int vars, int cols, bool prevDark) : IDisposable {
        private bool _disposed;
        public void Dispose() {
            if(_disposed) return;
            _disposed = true;
            CurrentDark = prevDark;
            if(cols > 0) ImGui.PopStyleColor(cols);
            if(vars > 0) ImGui.PopStyleVar(vars);
        }
    }
}
