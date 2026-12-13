using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace GrabbySlappy;

// Scoped palette shared by all plugin windows. PurpleTheme remains the on-disk key.
internal static partial class UiTheme {
    public static float Scale => ImGuiHelpers.GlobalScale;
    public static float CardRounding => 15f * Scale;
    public static bool CurrentDark { get; private set; } = true;
    public static float CurrentRightPad { get; private set; }
    public static float InnerAvailWidth => MathF.Max(20f, ImGui.GetContentRegionAvail().X - CurrentRightPad);

    private static Vector4 Rgba(byte r, byte g, byte b, byte a = 255)
        => new(r / 255f, g / 255f, b / 255f, a / 255f);

    private static Vector4 Colour(int rgb) => Rgba((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    private static Vector4 Pair(int light, int dark) => Colour(CurrentDark ? dark : light);

    public static Vector4 WindowBg => Pair(0xFFFCFA, 0x201F2C);
    public static Vector4 FloatingBg => WindowBg with { W = 0.97f };
    public static Vector4 ChildBg => WindowBg;
    public static Vector4 CardBg => Pair(0xFFFFFF, 0x2B2A3C);
    public static Vector4 CardBgHover => Pair(0xFFF5F6, 0x353349);
    public static Vector4 TileBg => Pair(0xF7F1F1, 0x353348);
    public static Vector4 TileHover => Pair(0xF9E3E9, 0x49435F);
    public static Vector4 PopupBg => CardBg;
    public static Vector4 Border => Pair(0xECDFDF, 0x423F55);
    public static Vector4 BorderActive => Pair(0xDF8097, 0xA58EE4);
    public static Vector4 Separator => Border;
    public static Vector4 TitleBg => TileBg;
    public static Vector4 TitleBgActive => AccentSoft;
    public static Vector4 FrameBg => TileBg;
    public static Vector4 FrameBgHovered => TileHover;
    public static Vector4 FrameBgActive => AccentSoft;
    public static Vector4 Button => TileBg;
    public static Vector4 ButtonHovered => TileHover;
    public static Vector4 Header => TileBg;
    public static Vector4 HeaderHovered => TileHover;
    public static Vector4 Tab => TileBg;
    public static Vector4 TabHovered => TileHover;
    public static Vector4 TabUnfocused => WindowBg;
    public static Vector4 TabUnfocusedActive => AccentSoft;
    public static Vector4 ScrollbarBg => WindowBg;
    public static Vector4 ScrollbarGrab => Pair(0xDACCD0, 0x54506B);
    public static Vector4 ScrollbarGrabHovered => BorderActive;
    public static Vector4 TableHeaderBg => TileBg;
    public static Vector4 TableBorderStrong => Border;
    public static Vector4 TableBorderLight => Border;
    public static Vector4 TableRowAlt => Text with { W = 0.035f };

    public static Vector4 Text => Pair(0x3D3039, 0xF9F7FF);
    public static Vector4 TextSoft => Pair(0x594652, 0xEAE6F8);
    public static Vector4 TextMuted => Pair(0x786770, 0xBBB7D1);
    public static Vector4 Accent => Pair(0xD34D70, 0xC1AFFE);
    public static Vector4 OnAccent => Pair(0xFFFFFF, 0x2C214B);
    public static Vector4 AccentHover => Pair(0xBE385F, 0xD3C6FF);
    public static Vector4 AccentSoft => Pair(0xFCE7EB, 0x42365F);
    public static Vector4 CheckMark => Violet;
    public static Vector4 Violet => Pair(0xB3395B, 0xCEBEFF);
    public static Vector4 VioletLit => Accent;
    public static Vector4 Iris => Pair(0x805379, 0xADC6FF);
    public static Vector4 IrisLit => Pair(0x976082, 0xABC3FF);
    public static Vector4 Orchid => Pair(0x943C78, 0xE4B5FF);
    public static Vector4 OrchidLit => Pair(0xB04985, 0xD2A8F5);
    public static Vector4 Rose => Pair(0xB73C65, 0xFFB3CF);
    public static Vector4 RoseLit => Pair(0xC54A70, 0xF5ACCE);
    public static Vector4 Ice => Pair(0x50659A, 0xAFC6FF);
    public static Vector4 Success => Pair(0x177962, 0x8EE1C7);
    public static Vector4 Warning => Pair(0x9D5A14, 0xF6C981);
    public static Vector4 Danger => Pair(0xB82E48, 0xFFB2BC);
    public static Vector4 DangerHover => Pair(0xA7223B, 0xFF93A1);
    public static Vector4 DangerActive => Pair(0x95142C, 0xFF8499);
    public static Vector4 DangerSoft => Pair(0xFFE6E8, 0x4C2E40);
    public static Vector4 CardBgFor(bool dark) => CardBg;
    public static Vector4 TileBgFor(bool dark) => TileBg;
    public static Vector4 TileHoverFor(bool dark) => TileHover;
    public static Vector4 BorderFor(bool dark) => Border;
    public static Vector4 BorderActiveFor(bool dark) => BorderActive;
    public static uint SectionLineU32(bool dark) => ImGui.GetColorU32(Separator);

    public static IDisposable PushWindow(bool darkPurple, bool floating = false, bool panel = false) {
        float s = Scale;
        int vars = 0, cols = 0;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, (panel ? 24f : floating ? 14f : 16f) * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 8f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 9f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 13f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, 9f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, 6f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, (panel ? new Vector2(22, 14) : floating ? new Vector2(8, 6) : new Vector2(12, 10)) * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(7f * s, 4f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6f * s, 5f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(5f * s, 4f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 9f * s); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f); vars++;

        var prevDark = CurrentDark;
        CurrentDark = darkPurple;
        cols = PushColors(floating);
        return new Scope(vars, cols, prevDark);
    }

    private static int PushColors(bool floating) {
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
        C(ImGuiCol.ButtonActive, AccentSoft);
        C(ImGuiCol.Header, Header);
        C(ImGuiCol.HeaderHovered, HeaderHovered);
        C(ImGuiCol.HeaderActive, AccentSoft);
        C(ImGuiCol.Separator, Separator);
        C(ImGuiCol.SeparatorHovered, Accent);
        C(ImGuiCol.SeparatorActive, AccentHover);
        C(ImGuiCol.ResizeGrip, Accent with { W = 0.07f });
        C(ImGuiCol.ResizeGripHovered, Accent with { W = 0.7f });
        C(ImGuiCol.ResizeGripActive, AccentHover);
        C(ImGuiCol.Tab, Tab);
        C(ImGuiCol.TabHovered, TabHovered);
        C(ImGuiCol.TabActive, AccentSoft);
        C(ImGuiCol.TabUnfocused, TabUnfocused);
        C(ImGuiCol.TabUnfocusedActive, TabUnfocusedActive);
        C(ImGuiCol.TableHeaderBg, TableHeaderBg);
        C(ImGuiCol.TableBorderStrong, TableBorderStrong);
        C(ImGuiCol.TableBorderLight, TableBorderLight);
        C(ImGuiCol.TableRowBg, Vector4.Zero);
        C(ImGuiCol.TableRowBgAlt, TableRowAlt);
        C(ImGuiCol.TextSelectedBg, Accent with { W = 0.3f });
        return n;
    }

    /// <summary>Labeled section header with optional FontAwesome icon and subtle horizontal rule (XcpCam-style).</summary>
    public static void SectionHeader(string title, bool dark, FontAwesomeIcon? icon = null, Vector4? accent = null) {
        var dl = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        float availW = InnerAvailWidth;
        float lineH = ImGui.GetTextLineHeight();
        var col = accent ?? Violet;

        if(icon is { } ic) {
            using(ImRaii.PushFont(UiBuilder.IconFont))
                ImGui.TextColored(col, ic.ToIconString());
            ImGui.SameLine(0, 6f * Scale);
        }
        ImGui.TextColored(Text, title);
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
        var index = rightSelected ? 1 : 0;
        var width = MathF.Min(InnerAvailWidth, MathF.Max(190f * Scale, MathF.Max(ImGui.CalcTextSize(left).X, ImGui.CalcTextSize(right).X) * 2 + 52f * Scale));
        if(!Segments(id, [left, right], ref index, width)) return false;
        rightSelected = index == 1;
        return true;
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
            float rounding = CardRounding;
            Shadow(_min, max - _min, rounding);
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
