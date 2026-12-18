// Run with dotnet run --project tests/WindowMotion on Windows using the local Dalamud SDK.
// A separate ImGui context receives synthetic mouse events. No game, renderer or ini file.
using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

static class ImGuiHelpers { public static float GlobalScale = 1f; }
static class UiBuilder { public static ImFontPtr IconFont; }
class Settings { public bool Enabled = true, PurpleTheme = true; }
internal static partial class UiTheme {
    private static bool TryGetAtlas(out ImTextureID handle) { handle = default; return false; }
    private static bool TryGetMascotAtlas(out ImTextureID handle) { handle = new ImTextureID(7331UL); return true; }
    internal static AnimatedPopupAnimation ActivePopup => PopupStack.Peek().Entry.Anim;
}

partial class Program {
    private const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    private static int frames;
    private static readonly Vector2 Origin = new(200, 140);
    private static readonly Vector2 Display = new(1600, 1000);

    private static void Check(bool condition, string error) {
        if(!condition) throw new Exception($"Frame {frames} at {UiTheme.Scale}x: {error}");
    }

    private static void Start(Vector2 mouse, bool down = false) {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(mouse.X, mouse.Y);
        io.AddMouseButtonEvent(0, down);
        ImGui.NewFrame();
        frames++;
    }

    private static void Finish() {
        ImGui.End();
        UiTheme.EndFrameOverlays();
        ImGui.Render();
    }

    private static void Drag(string id, Settings settings, int header, bool scroll) {
        var s = UiTheme.Scale;
        var click = Origin + new Vector2(90, 20) * s;
        var delta = Vector2.Zero;
        (Vector2 Cursor, Vector2 Avail, Vector2 Body, Vector2 Card, float Width) baseline = default;
        for(int i = 0; i < 60; i++) {
            if(i >= 28 && i < 50) delta += (i % 6) switch {
                0 => new Vector2(38, 0), 1 => new Vector2(-47, 0), 2 => new Vector2(0, -12),
                3 => new Vector2(0, 15), 4 => new Vector2(22, -9), _ => new Vector2(-13, 6),
            };
            Start(i < 52 ? click + delta : new Vector2(1, 1), i >= 27 && i < 51);
            using var theme = UiTheme.PushWindow(settings.PurpleTheme, panel: true);
            ImGui.SetNextWindowPos(Origin, ImGuiCond.Once);
            ImGui.SetNextWindowSize(new(620, 600));
            ImGui.Begin(id, Flags);
            var pos = ImGui.GetWindowPos();
            if(header == 0) UiTheme.WindowHeader(settings, "Settings", () => {});
            else if(header == 1) UiTheme.SubWindowHeader("Panel", () => {});
            else UiTheme.DragHandle(new Vector2(320, 36 * s));
            var cursor = ImGui.GetCursorScreenPos();
            var avail = ImGui.GetContentRegionAvail();
            UiTheme.BeginScrollArea("##area", new Vector2(avail.X, 300), shadowPad: 8 * s);
            var body = ImGui.GetWindowPos();
            using(UiTheme.Card("card", settings.PurpleTheme)) UiTheme.SoftButton("test", "Test");
            var layout = (cursor - pos, avail, body - pos, ImGui.GetItemRectMin() - pos, ImGui.GetItemRectSize().X);
            if(scroll) ImGui.Dummy(new Vector2(20, 500));
            UiTheme.EndScrollArea();
            if(i == 26) baseline = layout;
            if(i >= 27) {
                Check(pos == Origin + delta, $"{id} mouse offset lost: {pos} expected {Origin + delta}");
                Check(pos == ImGui.GetWindowPos(), $"{id} moved during layout");
                Check(layout == baseline, $"{id} changed relative layout: {layout} vs {baseline}");
            }
            Finish();
        }
    }

    private static void DyePopup(string id, bool dark, bool morph, bool edge) {
        var s = UiTheme.Scale;
        var mouse = edge ? Display - new Vector2(110, 96) : new Vector2(700, 300);
        var search = "";
        var sawMorph = false;
        var sawFocus = false;
        var sawScroll = false;
        var drawn = 0;
        float? listY = null;
        UiTheme.CancelAllOverlays(clear: true);
        for(int i = 0; i < 88; i++) {
            Start(mouse);
            using var theme = UiTheme.PushWindow(dark, panel: true);
            ImGui.SetNextWindowPos(Origin);
            ImGui.SetNextWindowSize(new(500, 470));
            ImGui.Begin(id, Flags);
            if(morph && i < 25) UiTheme.CursorHint("Dye");
            if(i == 25) UiTheme.OpenPopup("dye");
            if(UiTheme.BeginPopup("dye", 240 * s)) {
                drawn++;
                var anim = UiTheme.ActivePopup;
                sawMorph |= anim.Morphing;
                var origin = UiTheme.Snap(anim.CurrentRect.Min);
                var scroll = new Vector2(ImGui.GetScrollX(), ImGui.GetScrollY());
                if(UiTheme.IsPopupAppearing) ImGui.SetKeyboardFocusHere();
                ImGui.SetNextItemWidth(220 * s);
                ImGui.InputTextWithHint("##finddye", "Search", ref search, 32);
                sawFocus |= ImGui.IsItemActive();
                var input = ImGui.GetItemRectMin() - origin;
                UiTheme.BeginScrollArea("##dyelist", new Vector2(220, 280) * s);
                var list = ImGui.GetWindowPos() - origin;
                if(i == 54) ImGui.SetScrollY(24);
                if(i > 54 && i < 62) sawScroll |= ImGui.GetScrollY() == 24;
                for(int j = 0; j < 80; j++) ImGui.Selectable($"swatch {j}");
                UiTheme.EndScrollArea();
                listY ??= list.Y;
                Check(scroll == Vector2.Zero, $"popup scrolled to {scroll}");
                Check(input == new Vector2(MathF.Round(10 * s), MathF.Round(8 * s)) && list.X == input.X && list.Y == listY,
                    $"{id} moved its search field {input} or list {list}");
                if(i == 64) UiTheme.CloseCurrentPopup();
                UiTheme.EndPopup();
            }
            Finish();
        }
        Check(sawMorph == morph && sawFocus && sawScroll && drawn >= 39 && !UiTheme.AnyPopupVisible,
            $"{id} morph={sawMorph} focus={sawFocus} scroll={sawScroll} drawn={drawn}");
    }

    private static void TestDalamudStyleIsolation() {
        ImGuiHelpers.GlobalScale = 1f;
        var style = ImGui.GetStyle();
        var origAlpha = style.Alpha;
        var origDisabled = style.DisabledAlpha;
        var origMinSize = style.WindowMinSize;
        var origCellPad = style.CellPadding;
        var origItemSpacing = style.ItemSpacing;
        var origBtnAlign = style.ButtonTextAlign;
        try {
            style.Alpha = 0.25f;
            style.DisabledAlpha = 0.05f;
            style.WindowMinSize = new Vector2(220f, 180f);
            style.CellPadding = new Vector2(40f, 30f);
            style.ItemSpacing = new Vector2(36f, 28f);
            style.ButtonTextAlign = new Vector2(0f, 0f);

            Start(new Vector2(300f, 300f));
            using(UiTheme.PushWindow(true, panel: true)) {
                var s = ImGui.GetStyle();
                Check(MathF.Abs(s.Alpha - 1f) < 1e-4f, $"PushWindow alpha leaked: {s.Alpha}");
                Check(MathF.Abs(s.DisabledAlpha - 0.60f) < 1e-4f, $"PushWindow DisabledAlpha leaked: {s.DisabledAlpha}");
                Check(s.WindowMinSize.X <= 20f && s.WindowMinSize.Y <= 20f, $"PushWindow WindowMinSize leaked: {s.WindowMinSize}");
                Check(s.CellPadding.X <= 6f && s.CellPadding.Y <= 4f, $"PushWindow CellPadding leaked: {s.CellPadding}");
                Check(s.ItemSpacing.X <= 8f && s.ItemSpacing.Y <= 6f, $"PushWindow ItemSpacing leaked: {s.ItemSpacing}");
                Check(MathF.Abs(s.ButtonTextAlign.X - 0.5f) < 1e-4f && MathF.Abs(s.ButtonTextAlign.Y - 0.5f) < 1e-4f, $"PushWindow ButtonTextAlign leaked: {s.ButtonTextAlign}");
                ImGui.SetNextWindowPos(Origin, ImGuiCond.Always);
                ImGui.SetNextWindowSize(new Vector2(300f, 200f), ImGuiCond.Always);
                ImGui.Begin("StyleGuardTest", Flags);
                UiTheme.CursorHint("line1\nline2");
                ImGui.End();
            }
            UiTheme.EndFrameOverlays();
            Check(MathF.Abs(ImGui.GetStyle().Alpha - 0.25f) < 1e-4f, "EndFrameOverlays leaked Alpha style stack");
            Check(MathF.Abs(ImGui.GetStyle().ItemSpacing.Y - 28f) < 1e-4f, "EndFrameOverlays leaked ItemSpacing style stack");
            ImGui.Render();
            UiTheme.CancelAllOverlays(clear: true);
        } finally {
            style.Alpha = origAlpha;
            style.DisabledAlpha = origDisabled;
            style.WindowMinSize = origMinSize;
            style.CellPadding = origCellPad;
            style.ItemSpacing = origItemSpacing;
            style.ButtonTextAlign = origBtnAlign;
        }

        // Verify non-zero main viewport origin (Multi-Viewport / secondary monitor) clamping.
        var vpMin = new Vector2(1920f, 120f);
        var vpSize = new Vector2(1280f, 720f);
        var tipRect = SecondaryOverlayAnimation.PositionNearCursor(new Vector2(3190f, 830f), new Vector2(200f, 60f), vpSize, 1f, vpMin);
        Check(tipRect.Min.X >= vpMin.X && tipRect.Max.X <= vpMin.X + vpSize.X && tipRect.Min.Y >= vpMin.Y && tipRect.Max.Y <= vpMin.Y + vpSize.Y,
            $"PositionNearCursor escaped offset viewport: {tipRect.Min}..{tipRect.Max}");

        var combo = new ComboPopupAnimation();
        var anchor = new RectF(new Vector2(3050f, 780f), new Vector2(3180f, 804f));
        combo.Open(anchor, 160f, vpSize.Y, displayMinY: vpMin.Y);
        Check(combo.OpeningUpward, "ComboPopupAnimation should open upward near bottom of offset viewport");
        combo.Step(1f);
        var cRect = combo.CurrentPopupRect(220f, vpSize.X, 3f, vpMin.X);
        Check(cRect.Min.X >= vpMin.X && cRect.Max.X <= vpMin.X + vpSize.X, $"ComboPopupRect escaped offset viewport: {cRect.Min}..{cRect.Max}");

        var pop = new AnimatedPopupAnimation();
        pop.Open(new Vector2(3150f, 810f));
        pop.UpdateMeasuredSize(new Vector2(240f, 160f), vpSize, 1f, 0f, vpMin);
        Check(pop.TargetRect.Min.X >= vpMin.X && pop.TargetRect.Max.X <= vpMin.X + vpSize.X &&
              pop.TargetRect.Min.Y >= vpMin.Y && pop.TargetRect.Max.Y <= vpMin.Y + vpSize.Y,
            $"PopupWindowAnimation escaped offset viewport: {pop.TargetRect.Min}..{pop.TargetRect.Max}");

        var mini = WindowModeTransition.DefaultMiniRect(new RectF(new Vector2(3100f, 800f), new Vector2(3500f, 1200f)), new Vector2(316f, 46f), vpSize, vpMin);
        Check(mini.Min.X >= vpMin.X && mini.Max.X <= vpMin.X + vpSize.X && mini.Min.Y >= vpMin.Y && mini.Max.Y <= vpMin.Y + vpSize.Y,
            $"DefaultMiniRect escaped offset viewport: {mini.Min}..{mini.Max}");
        Console.WriteLine("PASS Dalamud style isolation and offset-viewport bounds");
    }

    static unsafe void Main() {
        var ctx = ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.DisplaySize = Display;
        io.Handle->IniFilename = null;
        UiBuilder.IconFont = io.Fonts.AddFontDefault();
        io.Fonts.Build();
        foreach(var s in new[] { 0.85f, 1f, 1.25f, 1.5f, 2f }) {
            ImGuiHelpers.GlobalScale = s;
            foreach(var dark in new[] { true, false }) {
                io.DeltaTime = dark ? 1f / 60 : 1f / 120;
                var settings = new Settings { PurpleTheme = dark };
                for(int h = 0; h < 3; h++) foreach(var scroll in new[] { false, true })
                    Drag($"Drag_{s}_{dark}_{h}_{scroll}", settings, h, scroll);
                foreach(var morph in new[] { false, true }) foreach(var edge in new[] { false, true })
                    DyePopup($"Dye_{s}_{dark}_{morph}_{edge}", dark, morph, edge);
            }
        }
        Console.WriteLine($"PASS 60 drag and 40 popup scenarios, {frames} frames, both themes, 0.85x to 2x");
        TestHeaderClicks();
        TestSideTabs();
        TestWindowExit();
        TestMainMiniContentFade();
        TestPanelLifecycle();
        TestMenuTransitions();
        TestThemeReveal();
        TestDalamudStyleIsolation();
        ImGui.DestroyContext(ctx);
    }
}
