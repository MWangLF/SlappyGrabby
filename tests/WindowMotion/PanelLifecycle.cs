using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

partial class Program {
    static void TestPanelLifecycle() {
        var io = ImGui.GetIO();
        var oldDelta = io.DeltaTime;
        var home = new RectF(new(120, 100), new(616, 524));
        foreach(int fps in new[] { 20, 60, 120 }) foreach(bool dark in new[] { false, true }) {
            io.DeltaTime = 1f / fps;
            var tabs = new UiSideTabs();
            var id = $"Panel_{fps}_{dark}";
            var panel = new UiPanelState(id, tabs);
            var pos = new Vector2(780, 180);
            var size = new Vector2(400, 300);
            var center = pos + size / 2;
            Vector2 drawnCenter = default, drawnSize = default;
            uint alpha = 0;
            int closes = 0, bodyClicks = 0;
            void Dock() => panel.Dock("Panel", FontAwesomeIcon.Camera);
            void Frame(Vector2 mouse = default, bool down = false, bool showHome = true) {
                Start(mouse, down);
                UiTheme.BeginThemeFrame(dark);
                if(!panel.Docked) {
                    panel.BeforeBegin();
                    ImDrawListPtr draw;
                    int marker;
                    using(UiTheme.PushWindow(dark, panel: true)) {
                        ImGui.SetNextWindowPos(pos, ImGuiCond.Once);
                        ImGui.SetNextWindowSize(size, ImGuiCond.Once);
                        ImGui.Begin(id, Flags | (panel.Animating ? ImGuiWindowFlags.NoInputs : 0));
                        using(panel.BeginContent()) {
                            Check(ImGui.GetWindowPos() == pos && ImGui.GetWindowSize() == size, "animation changed the stored window rectangle");
                            UiTheme.SubWindowHeader("Panel", panel.Close, FontAwesomeIcon.Camera, minimize: Dock);
                            UiTheme.PanelRule();
                            ImGui.BeginChild("Body", new Vector2(350, 200));
                            if(ImGui.Button("test", new Vector2(300,150))) bodyClicks++;
                            ImGui.EndChild();
                            draw = ImGui.GetWindowDrawList();
                            marker = draw.VtxBuffer.Size;
                            draw.AddRectFilled(pos, pos + size, 0xff123456);
                        }
                        ImGui.End();
                    }
                    if(panel.AfterEnd(showHome ? home : null)) closes++;
                    var a = draw.VtxBuffer[marker];
                    var b = draw.VtxBuffer[marker + 2];
                    drawnCenter = (a.Pos + b.Pos) / 2;
                    drawnSize = b.Pos - a.Pos;
                    alpha = a.Col >> 24;
                }
                if(showHome && tabs.Draw(home, dark, _ => !panel.Docked) == id) panel.Show(home);
                UiTheme.EndFrameOverlays();
                UiTheme.EndThemeFrame();
                ImGui.Render();
            }
            void Click(Vector2 point) {
                Frame(point); Frame(point); Frame(point,true); Frame(point);
            }
            void Settle() {
                for(int i = 0; i < fps && panel.Animating; i++) Frame();
                Check(!panel.Animating, "panel motion did not finish");
            }
            void CheckOpen(Vector2 start, Vector2 scale) {
                Frame(new(14, 16));
                Check(panel.Opening && Vector2.Distance(drawnCenter, start) < .01f &&
                    Vector2.Distance(drawnSize, size * scale) < .01f && alpha == 64,
                    $"incorrect opening pose: {drawnCenter}, {drawnSize}, {alpha} from {start}");
                int steps = 0;
                while(panel.Opening && steps++ < fps) {
                    var last = drawnCenter;
                    var opacity = alpha;
                    Frame(new(39, 120));
                    Check(Vector2.Distance(center, drawnCenter) <= Vector2.Distance(center, last) + .01f && alpha >= opacity,
                        "opening reversed or flashed");
                }
                Check(steps == (int)Math.Ceiling(.26 * fps) && drawnCenter == center && drawnSize == size && alpha == 255,
                    "opening duration or final rectangle changed");
            }
            Start(new(11, 18));
            ImGui.SetNextWindowPos(home.Min);
            ImGui.SetNextWindowSize(home.Size);
            ImGui.Begin("Opener", Flags);
            ImGui.SetCursorScreenPos(new(282, 135));
            UiTheme.ToolButton("open", FontAwesomeIcon.Cog, "Open", 30);
            var button = UiPanelState.ButtonCenter;
            ImGui.End();
            ImGui.Render();
            Check(button == new Vector2(297, 150), "button center did not match its screen position");
            var compact = new Vector2(.22f, .12f);
            panel.Open(button); CheckOpen(button, compact);
            panel.Close(); Settle();
            panel.Open(); CheckOpen(center, new(.80f));
            Dock(); Settle();
            var tab = tabs.Target(id, home);
            panel.Show(home, button); CheckOpen(tab.Center, compact);
            Dock(); Settle();
            panel.Show(null, button); CheckOpen(button, compact);
            Dock(); Settle();
            panel.Show(null); CheckOpen(center, new(.80f));
            Check(closes == 1, "automatic opens changed close count");
            closes = 0;
            Click(pos + new Vector2(346,25));
            Check(panel.Animating && tabs.Contains(id) && !panel.Docked, "minus did not reserve the tab");
            Settle();
            Check(panel.Docked && closes == 0, "dock was treated as close");
            Frame(showHome:false); Frame(showHome:false);
            Check(tabs.Contains(id), "hiding the home window removed a tab");
            Click(tabs.Target(id, home).Center);
            Check(!panel.Docked && panel.Animating && !tabs.Contains(id), "tab click did not restore");
            Click(pos + new Vector2(100,110));
            Check(bodyClicks == 0, "clicked through the restoring panel");
            Settle();
            Click(pos + new Vector2(100,110));
            Check(bodyClicks == 1, "controls stayed disabled after restore");
            void Reverse() {
                Frame(); Frame();
                var last = (drawnCenter, drawnSize, alpha);
                panel.Show(home, button); Frame();
                Check(panel.Opening && !tabs.Contains(id) && last == (drawnCenter, drawnSize, alpha),
                    "reversing motion jumped or left a reserved tab");
                Settle();
                Check(!panel.Docked && closes == 0 && drawnCenter == center && alpha == 255, "interrupted exit still closed");
            }
            Dock(); Reverse();
            Dock(); Settle(); panel.Reset();
            Check(!panel.Docked && !tabs.Contains(id), "forced close left a stale tab");
            panel.Close(); Reverse();
            Click(pos + new Vector2(374,25));
            Check(panel.Closing && closes == 0, "close button skipped fade");
            Settle();
            Check(closes == 1 && !tabs.Contains(id), "close failed or generated a tab");
        }
        io.DeltaTime = oldDelta;
        Console.WriteLine("PASS panel lifecycle, header buttons, child input isolation, hidden home and forced close at 20/60/120 fps, both themes");
    }
}
