using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace GrabbySlappy;

// Scoped palette and elevated flat rounded surface primitives shared by all plugin windows.
internal static partial class UiTheme {
    public static float Scale => ImGuiHelpers.GlobalScale;
    public static float DeltaTime => Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.05f);
    public static float CardRounding => MathF.Round(9f * Scale);
    public static float ControlRounding => MathF.Round(7f * Scale);
    public static float PopupRounding => MathF.Round(8f * Scale);
    public static bool CurrentDark { get; private set; } = true;
    public static bool LastDark { get; private set; } = true;
    public static float CurrentRightPad { get; private set; }
    public static float InnerAvailWidth => MathF.Max(20f, ImGui.GetContentRegionAvail().X - CurrentRightPad);

    public static float Snap(float v) => MathF.Floor(v);
    public static Vector2 Snap(Vector2 v) => new(MathF.Floor(v.X), MathF.Floor(v.Y));
    public static Vector4 WithAlpha(Vector4 c, float a) => new(c.X, c.Y, c.Z, Math.Clamp(a, 0f, 1f));

    public static RectF MainViewportRect() {
        var vp = ImGui.GetMainViewport();
        var size = vp.Size.X > 0f && vp.Size.Y > 0f ? vp.Size : ImGui.GetIO().DisplaySize;
        return new(vp.Pos, vp.Pos + size);
    }

    public static void PinToMainViewport() {
        if((ImGui.GetIO().ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
            ImGui.SetNextWindowViewport(ImGui.GetMainViewport().ID);
    }

    private static Vector4 Rgba(byte r, byte g, byte b, byte a = 255)
        => new(r / 255f, g / 255f, b / 255f, a / 255f);

    private static Vector4 Colour(int rgb, byte a = 255) => Rgba((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a);
    private static Vector4 Pair(int light, int dark, byte lightA = 255, byte darkA = 255)
        => Revealing ? RegisterColour(Colour(dark, darkA), Colour(light, lightA))
            : CurrentDark ? Colour(dark, darkA) : Colour(light, lightA);

    // Elevated flat surface ladder: WindowBg < CardBg < TileBg < TileHover (no dark outer tray).
    // Dark keeps a lively misty-violet tone; Light uses clean peach-cream with crisp white elevated cards.
    public static Vector4 WindowBg => Pair(0xF7F1F3, 0x222031, 252, 252);
    public static Vector4 FloatingBg => Pair(0xF9F4F6, 0x242235, 248, 248);
    public static Vector4 MiniBg => Pair(0xF9F4F6, 0x232133, 246, 246);
    public static Vector4 SurfaceBg => Pair(0xECE3E7, 0x1B1928);
    public static Vector4 ChildBg => Vector4.Zero;
    public static Vector4 CardBg => Pair(0xFFFFFF, 0x2B283E);
    public static Vector4 CardBgHover => Pair(0xFFF7F9, 0x34304B);
    public static Vector4 TileBg => Pair(0xFDF9FB, 0x332F4A);
    public static Vector4 TileHover => Pair(0xF7E8EE, 0x3F3B5B);
    public static Vector4 PopupBg => Pair(0xFFFFFF, 0x27243A, 252, 252);
    public static Vector4 Border => Pair(0xDAC8D0, 0x4E496E, 145, 115);
    public static Vector4 BorderSubtle => Pair(0xE4D5DC, 0x454062, 95, 70);
    public static Vector4 BorderActive => Pair(0xDC6B8B, 0xA38EF7, 225, 225);
    public static Vector4 Separator => Pair(0xDFCFD6, 0x4A4568, 130, 105);
    public static Vector4 DropShadow => Pair(0x472433, 0x080312, 31, 92);

    public static Vector4 TitleBg => SurfaceBg;
    public static Vector4 TitleBgActive => Pair(0xF6E5EB, 0x34304C);
    public static Vector4 FrameBg => Pair(0xF2E9EC, 0x312E46);
    public static Vector4 FrameBgHovered => Pair(0xF6E2E8, 0x3E3A58);
    public static Vector4 FrameBgActive => Pair(0xF4D5DF, 0x4A446B);
    public static Vector4 Button => TileBg;
    public static Vector4 ButtonHovered => TileHover;
    public static Vector4 Header => Pair(0xF4E7EC, 0x35314D);
    public static Vector4 HeaderHovered => Pair(0xF5DBE4, 0x47416B);
    public static Vector4 Tab => SurfaceBg;
    public static Vector4 TabHovered => TileHover;
    public static Vector4 TabUnfocused => WindowBg;
    public static Vector4 TabUnfocusedActive => AccentSoft;
    public static Vector4 ScrollbarBg => Pair(0xECE3E7, 0x1B1928, 140, 140);
    public static Vector4 ScrollbarGrab => Pair(0xD3BFC7, 0x524D6E);
    public static Vector4 ScrollbarGrabHovered => BorderActive;
    public static Vector4 TableHeaderBg => SurfaceBg;
    public static Vector4 TableBorderStrong => Border;
    public static Vector4 TableBorderLight => BorderSubtle;
    public static Vector4 TableRowAlt => Text with { W = 0.035f };

    private static Vector4 TextFor(bool dark) => Colour(dark ? 0xF6F4FF : 0x342830);
    public static Vector4 Text => Pair(0x342830, 0xF6F4FF);
    public static Vector4 TextSoft => Pair(0x52414B, 0xDDD9F0);
    public static Vector4 TextMuted => Pair(0x7B6873, 0xABA5C7);
    public static Vector4 Accent => Pair(0xD85075, 0x7F66EB);
    public static Vector4 OnAccent => new(1f, 1f, 1f, 1f);
    public static Vector4 AccentHover => Pair(0xC63D62, 0x927CF8);
    public static Vector4 AccentActive => Pair(0xB33054, 0x6D54DB);
    public static Vector4 AccentSoft => Pair(0xFCE6EC, 0x3A325B);
    public static Vector4 Highlight => Pair(0xBE3C61, 0xC7B7FF);
    public static Vector4 CheckMark => Highlight;
    public static Vector4 Violet => Highlight;
    public static Vector4 VioletLit => Accent;
    public static Vector4 Iris => Pair(0x6D5686, 0x9EC2FF);
    public static Vector4 IrisLit => Pair(0x84679E, 0xB4D0FF);
    public static Vector4 Orchid => Pair(0x9E427C, 0xDBA8FF);
    public static Vector4 OrchidLit => Pair(0xB65390, 0xE6C2FF);
    public static Vector4 Rose => Pair(0xC2436A, 0xFF9EC2);
    public static Vector4 RoseLit => Pair(0xD4557B, 0xFFB5D0);
    public static Vector4 Ice => Pair(0x50689E, 0xA8C4FF);
    public static Vector4 Success => Pair(0x168066, 0x66D9B3);
    public static Vector4 Warning => Pair(0xA66014, 0xF2C06E);
    public static Vector4 Danger => Pair(0xC2324D, 0xF57A90);
    public static Vector4 DangerHover => Pair(0xAE233D, 0xFF91A4);
    public static Vector4 DangerActive => Pair(0x991931, 0xDF6379);
    public static Vector4 DangerSoft => Pair(0xFFE7EB, 0x4A2B3D);

    public static Vector4 CardBgFor(bool dark) => CardBg;
    public static Vector4 TileBgFor(bool dark) => TileBg;
    public static Vector4 TileHoverFor(bool dark) => TileHover;
    public static Vector4 BorderFor(bool dark) => Border;
    public static Vector4 BorderActiveFor(bool dark) => BorderActive;
    public static uint SectionLineU32(bool dark) => ImGui.GetColorU32(Separator);

    public static IDisposable PushWindow(bool darkPurple, bool floating = false, bool panel = false, bool mini = false) {
        float s = Scale;
        int vars = 0, cols = 0;

        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 0.60f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, MathF.Round(10f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, MathF.Round(9f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, MathF.Round(7f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, MathF.Round(8f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.TabRounding, MathF.Round(7f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, MathF.Round(5f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, MathF.Round(5f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Snap((mini ? new Vector2(10, 6) : panel ? new Vector2(14, 10) : floating ? new Vector2(8, 6) : new Vector2(10, 8)) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Snap(new Vector2(16f, 16f) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowTitleAlign, new Vector2(0f, 0.5f)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Snap(new Vector2(8f, 5f) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, Snap(new Vector2(4f, 2f) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Snap(new Vector2(6f, 5f) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, Snap(new Vector2(5f, 4f) * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, MathF.Round(18f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, MathF.Round(8f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, MathF.Round(12f * s)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 0f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0.5f, 0.5f)); vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, Vector2.Zero); vars++;

        var prevDark = CurrentDark;
        if(!drawingThemeFrame) ThemeTargetDark = darkPurple;
        CurrentDark = Revealing || (drawingThemeFrame ? ThemeTargetDark : darkPurple);
        LastDark = CurrentDark;
        cols = PushColors(floating, mini);
        return new Scope(vars, cols, prevDark);
    }

    private static int PushColors(bool floating, bool mini) {
        int n = 0;
        void C(ImGuiCol col, Vector4 value) { ImGui.PushStyleColor(col, value); n++; }

        C(ImGuiCol.Text, Text);
        C(ImGuiCol.TextDisabled, TextMuted);
        C(ImGuiCol.WindowBg, mini ? MiniBg : floating ? FloatingBg : WindowBg);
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
        C(ImGuiCol.ResizeGrip, WithAlpha(Accent, 0.25f));
        C(ImGuiCol.ResizeGripHovered, WithAlpha(Accent, 0.72f));
        C(ImGuiCol.ResizeGripActive, AccentHover);
        C(ImGuiCol.Tab, Tab);
        C(ImGuiCol.TabHovered, TabHovered);
        C(ImGuiCol.TabActive, Accent);
        C(ImGuiCol.TabUnfocused, TabUnfocused);
        C(ImGuiCol.TabUnfocusedActive, TabUnfocusedActive);
        C(ImGuiCol.PlotLines, Accent);
        C(ImGuiCol.PlotLinesHovered, AccentHover);
        C(ImGuiCol.PlotHistogram, Accent);
        C(ImGuiCol.PlotHistogramHovered, AccentHover);
        C(ImGuiCol.TableHeaderBg, TableHeaderBg);
        C(ImGuiCol.TableBorderStrong, TableBorderStrong);
        C(ImGuiCol.TableBorderLight, TableBorderLight);
        C(ImGuiCol.TableRowBg, Vector4.Zero);
        C(ImGuiCol.TableRowBgAlt, TableRowAlt);
        C(ImGuiCol.TextSelectedBg, WithAlpha(Accent, 0.32f));
        C(ImGuiCol.DragDropTarget, Highlight);
        C(ImGuiCol.NavHighlight, WithAlpha(BorderActive, 0.85f));
        C(ImGuiCol.NavWindowingHighlight, WithAlpha(Highlight, 0.70f));
        C(ImGuiCol.NavWindowingDimBg, WithAlpha(DropShadow, 0.25f));
        C(ImGuiCol.ModalWindowDimBg, WithAlpha(DropShadow, 0.45f));
        return n;
    }

    /// <summary>Draws an elevated flat rounded surface with soft diffused shadow and optional subtle border (no top highlight).</summary>
    public static void DrawBevelBox(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 fill, Vector4 border, float radius,
        bool pressed = false, bool shadow = true, float borderWidth = 1f, bool hovered = false) {
        min = Snap(min);
        max = Snap(max);
        if(max.X <= min.X || max.Y <= min.Y) return;
        var r = MathF.Min(radius, MathF.Min(max.X - min.X, max.Y - min.Y) * 0.5f);
        if(shadow) DrawSoftShadow(draw, min, max - min, r, pressed, hovered);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(fill), r);
        if(border.W > 0.005f && borderWidth > 0f)
            draw.AddRect(min, max, ImGui.GetColorU32(border), r, ImDrawFlags.None, borderWidth);
    }

    public static void DrawPanel(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 background, float radius = -1f) {
        var r = radius >= 0f ? radius : CardRounding;
        min = Snap(min);
        max = Snap(max);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(background), r);
        draw.AddRect(min, max, ImGui.GetColorU32(BorderSubtle), r, ImDrawFlags.None, 1f);
    }

    public static void DrawGlowBorder(ImDrawListPtr draw, Vector2 min, Vector2 max, float alpha, float radius) {
        if(alpha <= 0.001f) return;
        var s = Scale;
        draw.AddRect(min - new Vector2(3f * s), max + new Vector2(3f * s),
            ImGui.GetColorU32(WithAlpha(Accent, 0.16f * alpha)), radius + 3f * s, ImDrawFlags.None, 2.2f * s);
        draw.AddRect(min - new Vector2(1.5f * s), max + new Vector2(1.5f * s),
            ImGui.GetColorU32(WithAlpha(AccentHover, 0.36f * alpha)), radius + 1.5f * s, ImDrawFlags.None, 1.8f * s);
        draw.AddRect(min, max,
            ImGui.GetColorU32(WithAlpha(Highlight, 0.92f * alpha)), radius, ImDrawFlags.None, 1.5f * s);
    }

    public static void SectionHeader(string title, bool dark, FontAwesomeIcon? icon = null, Vector4? accent = null) {
        var dl = ImGui.GetWindowDrawList();
        var start = Snap(ImGui.GetCursorScreenPos());
        float availW = InnerAvailWidth;
        float lineH = ImGui.GetTextLineHeight();
        var col = accent ?? Highlight;

        if(icon is { } ic) {
            using(ImRaii.PushFont(UiBuilder.IconFont))
                ImGui.TextColored(col, ic.ToIconString());
            ImGui.SameLine(0, 6f * Scale);
        }
        ImGui.TextColored(Text, title);
        float textEndX = ImGui.GetItemRectMax().X;
        float lineStartX = MathF.Round(textEndX + 8f * Scale);
        float lineEndX = MathF.Round(start.X + availW);
        if(lineEndX - lineStartX > 14f * Scale) {
            float y = MathF.Floor(start.Y + lineH * 0.55f);
            dl.AddLine(new Vector2(lineStartX, y), new Vector2(lineEndX, y), SectionLineU32(dark), 1f);
        }
        ImGui.Spacing();
    }

    public static bool SegmentedTwo(string id, string left, string right, ref bool rightSelected, bool dark) {
        var index = rightSelected ? 1 : 0;
        var width = MathF.Min(InnerAvailWidth, MathF.Max(164f * Scale, MathF.Max(ImGui.CalcTextSize(left).X, ImGui.CalcTextSize(right).X) * 2 + 40f * Scale));
        if(!Segments(id, [left, right], ref index, width)) return false;
        rightSelected = index == 1;
        return true;
    }

    public static CardScope Card(string id, bool dark, float padding = 12f)
        => new(id, dark, padding);

    public readonly struct CardScope : IDisposable {
        private readonly ImDrawListPtr _dl;
        private readonly Vector2 _min;
        private readonly float _width;
        private readonly float _pad;
        private readonly float _prevRightPad;

        public CardScope(string id, bool dark, float padding) {
            _pad = MathF.Round(padding * Scale);
            _prevRightPad = CurrentRightPad;
            CurrentRightPad = _prevRightPad + _pad;
            _dl = ImGui.GetWindowDrawList();
            _min = Snap(ImGui.GetCursorScreenPos());
            _width = MathF.Floor(MathF.Max(40f, ImGui.GetContentRegionAvail().X - _prevRightPad));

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
            var max = new Vector2(_min.X + _width, MathF.Ceiling(ImGui.GetItemRectMax().Y));
            _dl.ChannelsSetCurrent(0);
            DrawBevelBox(_dl, _min, max, CardBg, BorderSubtle, CardRounding, pressed: false, shadow: true);
            _dl.ChannelsMerge();
            ImGui.PopID();
            CurrentRightPad = _prevRightPad;
        }
    }

    private sealed class Scope(int vars, int cols, bool prevDark) : IDisposable {
        private readonly int start = drawingThemeFrame ? ImGui.GetCurrentContext().WindowsActiveCount : -1;
        private bool _disposed;
        public void Dispose() {
            if(_disposed) return;
            _disposed = true;
            if(start >= 0) ThemedWindows.Add((start, ImGui.GetCurrentContext().WindowsActiveCount));
            CurrentDark = prevDark;
            if(cols > 0) ImGui.PopStyleColor(cols);
            if(vars > 0) ImGui.PopStyleVar(vars);
        }
    }
}
