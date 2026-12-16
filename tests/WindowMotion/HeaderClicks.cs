using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

partial class Program {
    private enum Header { Home, Options, Stats, Dock, Other, Mini }
    private enum HeaderGesture { Double, Single, Slow, Drag, Resize, FromOutside, AcrossPadding, Covered, Control, Disabled }

    private static void TestHeaderClicks() {
        var io = ImGui.GetIO();
        var backend = io.BackendFlags;
        var resize = io.ConfigWindowsResizeFromEdges;
        io.BackendFlags |= ImGuiBackendFlags.HasMouseCursors;
        io.ConfigWindowsResizeFromEdges = true;
        io.DeltaTime = 1f / 60;
        int cases = 0;
        foreach(float s in new[] { 0.85f, 1f, 1.5f, 2f }) {
            ImGuiHelpers.GlobalScale = s;
            foreach(var header in Enum.GetValues<Header>()) {
                // Y is a physical pixel offset, including the native top resize border.
                float x = 95 * s;
                float padding = MathF.Floor((header == Header.Mini ? 6 : 10) * s);
                for(int y = 0; y <= padding + 1; y++) Run(header, new(x, y), true);
                Run(header, new(x, padding), true, HeaderGesture.AcrossPadding);
                Run(header, new(x, 5), false, HeaderGesture.Control);
                Run(header, new(x, 24 * s), true);
                Run(header, new Vector2(header == Header.Mini ? 150 : 218, 26) * s, true);
                Run(header, new(x, -1), false);
                Run(header, new(x, 69 * s), false);
                foreach(float y in new[] { 1f, 5f, 24 * s }) {
                    Run(header, new(x, y), false, HeaderGesture.Single);
                    Run(header, new(x, y), false, HeaderGesture.Slow);
                    Run(header, new(x, y), false, HeaderGesture.Covered);
                    Run(header, new(x, y), false, HeaderGesture.Disabled);
                }
                Run(header, new(x, 24 * s), false, HeaderGesture.Drag);
                if(header != Header.Mini) Run(header, new(x, 1), false, HeaderGesture.Resize);
                foreach(float y in new[] { 0f, 5f }) {
                    Run(header, new((header == Header.Mini ? 290 : 470) * s, y), false);
                    if(header is Header.Home or Header.Options or Header.Mini)
                        Run(header, new(27 * s, y), false);
                    if(header is Header.Home or Header.Dock) Run(header, new(440 * s, y), false);
                    if(header == Header.Mini) Run(header, new(235 * s, y), false);
                }
                if(header is Header.Home or Header.Options) {
                    Run(header, new Vector2(27, 27) * s, false);
                    foreach(float y in new[] { 1f, 27 * s }) {
                        Run(header, new((header == Header.Home ? 383 : 411) * s, y), false);
                        float left = MathF.Floor(14 * s) + MathF.Round(26 * s) + MathF.Round(2 * s);
                        Run(header, new(left + 1, y), false, HeaderGesture.FromOutside);
                    }
                }
            }

            void Run(Header header, Vector2 point, bool expected, HeaderGesture gesture = HeaderGesture.Double) {
                UiTheme.CancelAllOverlays(clear: true);
                var id = $"HeaderClick_{cases++}_{header}_{gesture}";
                var cfg = new Settings();
                bool mini = header == Header.Mini;
                bool dragging = gesture is HeaderGesture.Drag or HeaderGesture.Resize;
                int second = gesture switch { HeaderGesture.Single => -1, HeaderGesture.Slow => 53, _ => 32 };
                int close = 0, minimize = 0, restore = 0, coveredClicks = 0;
                void Close() => close++;
                void Mini() => minimize++;
                Vector2 cursor = default;
                for(int i = 0; i < 60; i++) {
                    var mouse = Origin + point;
                    if(gesture == HeaderGesture.FromOutside && i < 30) mouse.X -= 2;
                    if(gesture == HeaderGesture.AcrossPadding && i < 30) mouse.Y--;
                    // Return to the original pixel before release so the next click still counts as a double.
                    if(dragging && i == 28) mouse += gesture == HeaderGesture.Resize ? new Vector2(0, 16) : new Vector2(24, 0);
                    Start(mouse, i == 27 || (dragging && i is 28 or 29) || i == second);
                    if(i == 32 && dragging) Check(ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left), $"{id}: missing double click after drag");
                    using var scope = UiTheme.PushWindow(cfg.PurpleTheme, panel: !mini, mini: mini);
                    ImGui.SetNextWindowPos(Origin, ImGuiCond.Once);
                    var size = (mini ? new Vector2(316, 46) : new Vector2(496, 240)) * s;
                    ImGui.SetNextWindowSize(size, ImGuiCond.Once);
                    ImGui.Begin(id, mini ? Flags | ImGuiWindowFlags.NoResize : Flags);
                    if(i == 28 && gesture == HeaderGesture.Resize)
                        Check(ImGui.GetWindowPos().Y > Origin.Y && ImGui.GetWindowSize().Y < size.Y - 8, $"{id}: native resize lost");
                    if(i == 28 && gesture == HeaderGesture.Drag)
                        Check(ImGui.GetWindowPos().X == Origin.X + 24, $"{id}: title drag lost");
                    if(gesture == HeaderGesture.Control) {
                        var start = ImGui.GetCursorScreenPos();
                        ImGui.SetCursorScreenPos(Origin + new Vector2(point.X - 12, 2));
                        if(ImGui.InvisibleButton("##control", new Vector2(24, 8))) coveredClicks++;
                        ImGui.SetCursorScreenPos(start);
                    }
                    if(gesture == HeaderGesture.Disabled) ImGui.BeginDisabled();
                    switch(header) {
                        case Header.Home: UiTheme.WindowHeader(cfg, "", Close, Mini); break;
                        case Header.Options: UiTheme.WindowHeader(cfg, "Options", Close); break;
                        case Header.Stats: UiTheme.SubWindowHeader("Stats", Close, doubleClickClose: true); break;
                        case Header.Dock: UiTheme.SubWindowHeader("Dock", Close, minimize: Mini); break;
                        case Header.Other: UiTheme.SubWindowHeader("Other", Close); break;
                        case Header.Mini:
                            var at = ImGui.GetCursorScreenPos();
                            var avail = ImGui.GetContentRegionAvail();
                            float left = MathF.Round(28 * s) + MathF.Round(6 * s);
                            float right = MathF.Round(24 * s) + MathF.Round(86 * s) + 2 * MathF.Round(5 * s);
                            ImGui.SetCursorScreenPos(at + new Vector2(left, 0));
                            if(UiTheme.DragHandle(new Vector2(avail.X - left - right, avail.Y), doubleClick: true)) restore++;
                            break;
                    }
                    if(gesture == HeaderGesture.Disabled) ImGui.EndDisabled();
                    var pos = ImGui.GetCursorScreenPos() - ImGui.GetWindowPos();
                    if(i == 25) cursor = pos;
                    if(i >= 26) Check(pos == cursor, $"{id}: header changed layout");
                    if(i < 32) Check(close + minimize + restore == 0, $"{id}: single click fired");
                    if(gesture == HeaderGesture.Covered) {
                        ImGui.End();
                        ImGui.SetNextWindowPos(Origin + new Vector2(40 * s, -40));
                        ImGui.SetNextWindowSize(new Vector2(160 * s, 140));
                        ImGui.Begin(id + "_front", Flags | ImGuiWindowFlags.NoResize);
                        if(ImGui.InvisibleButton("##front", ImGui.GetContentRegionAvail())) coveredClicks++;
                    }
                    Finish();
                }
                if(gesture is HeaderGesture.Covered or HeaderGesture.Control)
                    Check(coveredClicks == 2, $"{id}: front control missed a click");
                Check(close == (expected && header is Header.Options or Header.Stats ? 1 : 0) &&
                      minimize == (expected && header is Header.Home or Header.Dock ? 1 : 0) && restore == (expected && mini ? 1 : 0),
                      $"{id} at {point}: close={close} mini={minimize} restore={restore}");
            }
        }
        io.BackendFlags = backend;
        io.ConfigWindowsResizeFromEdges = resize;
        ImGuiHelpers.GlobalScale = 1f;
        Console.WriteLine($"PASS {cases} header click, edge resize, drag, occlusion, control exclusion and layout scenarios");
    }
}
