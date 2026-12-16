using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

partial class Program {
    static void TestSideTabs() {
        var io = ImGui.GetIO();
        float oldScale = ImGuiHelpers.GlobalScale, oldDelta = io.DeltaTime;
        io.DeltaTime = 1f / 60;
        UiTheme.CancelAllOverlays(clear: true);
        foreach(var s in new[] { 1f, 2f, 0.85f, 1.5f }) {
            ImGuiHelpers.GlobalScale = s;
            bool dark = s == 1 || s == 1.5f;
            var tabs = new UiSideTabs();
            var home = new RectF(new(240, 80), new Vector2(240, 80) + UiTheme.Snap(new Vector2(496, 424) * s));
            string? hidden = null;
            Vector2 Point(float y, int side = 1) => new((side > 0 ? home.Max.X : side < 0 ? home.Min.X : home.Center.X) + side * 15 * s, home.Min.Y + y * s);
            void At(string id, float y, int side = 1, float tolerance = 0.01f) {
                var box = tabs.Target(id, home);
                Check(Vector2.Distance(box.Center, Point(y, side)) <= tolerance && Vector2.Distance(box.Size, new Vector2(30, 32) * s) < 0.01f,
                    $"{id} got {box}, expected centre {Point(y, side)}");
            }
            void Reset() {
                tabs.Clear();
                foreach(var id in new[] { "A", "B", "C", "D" }) tabs.Add(id, id, FontAwesomeIcon.Cog);
                tabs.Add("A", "AA", FontAwesomeIcon.Heart);
                At("A", 79); At("B", 132); At("C", 185); At("D", 238);
            }
            string? Frame(Vector2 cursor, bool down = false, bool draw = true) {
                Start(cursor, down);
                UiTheme.BeginThemeFrame(dark);
                using(UiTheme.PushWindow(dark, panel: true)) {
                    ImGui.SetNextWindowPos(home.Min, ImGuiCond.Once);
                    ImGui.SetNextWindowSize(home.Size);
                    ImGui.Begin($"SideTabsHome_{s}", Flags);
                    Check(ImGui.GetWindowPos() == home.Min, "tab input moved the parent");
                    ImGui.End();
                }
                var focus = ImGui.GetCurrentContext().NavWindow;
                string? result = draw ? tabs.Draw(home, dark, id => hidden == id) : null;
                Check(ImGui.GetCurrentContext().NavWindow.Equals(focus), "side tab changed navigation focus");
                UiTheme.EndFrameOverlays();
                UiTheme.EndThemeFrame();
                ImGui.Render();
                return result;
            }
            void Press(string id) {
                var pos = tabs.Target(id, home).Center;
                Frame(pos); Frame(pos);
                Check(Frame(pos, true) == null, "pressed tab restored before release");
            }
            void Drop(float y, int side = 1) {
                var pos = Point(y, side);
                Frame(pos, true);
                Check(Frame(pos) == null, "drag restored a window");
            }
            Reset();
            var shifted = new Vector2(41, -18);
            Check(tabs.Target("A", new(home.Min + shifted, home.Max + shifted)).Center == Point(79) + shifted, "detached from parent");
            for(int i = 0; i < 30; i++) Frame(Point(79));
            Frame(home.Center); Frame(home.Center, true); Frame(home.Center);
            bool sawHome = false, sawTab = false, coveredRim = false;
            foreach(var win in ImGui.GetCurrentContext().Windows.AsSpan()) {
                if(!win.Active || win.Hidden) continue;
                if(win.Pos == home.Min && win.Size == home.Size) sawHome = true;
                if(!sawHome || win.Pos.X != MathF.Floor(home.Max.X) || win.Size.X > 35 * s + 1) continue;
                sawTab = true;
                foreach(var v in win.DrawList.VtxBuffer.AsSpan())
                    if(v.Pos.X <= home.Max.X - 1 && (v.Col >> 24) == 255) coveredRim = true;
            }
            Check(sawTab && coveredRim, "raising the main window exposed the border under the tabs");
            Press("A");
            Check(Frame(Point(79)) == "A" && Frame(Point(79)) == null, "single click did not restore exactly once");
            hidden = "B";
            Press("B"); Check(Frame(Point(132)) == null, "hidden tab accepted input");
            Press("A"); Drop(205);
            At("A", 84); At("B", 132);
            hidden = null;
            Reset();
            Press("D"); Drop(330); At("D", 330, tolerance: 1.1f);
            Press("A"); Drop(256);
            At("A", 256, tolerance: 1.1f); At("B", 84); At("C", 137); At("D", 330, tolerance: 1.1f);
            Press("A"); Drop(275, -1); At("A", 275, -1, 2.1f); At("B", 84); At("C", 137);
            tabs.Remove("A");
            Check(!tabs.Contains("A"), "removed tab still present");
            tabs.Add("A", "A", FontAwesomeIcon.Cog); At("A", 275, -1, 2.1f);
            if(s != 1) continue;

            Reset();
            Press("A"); Frame(Point(130), true); At("A", 84); At("B", 132);
            Frame(Point(132), true); At("A", 84); At("B", 132);
            Frame(Point(133), true); At("A", 133); At("B", 84);
            Frame(Point(256), true); At("A", 256); At("B", 84); At("C", 137); At("D", 190);
            Frame(Point(83), true); At("B", 132); At("C", 185); At("D", 238);
            Frame(Point(310), true);
            io.AddKeyEvent(ImGuiKey.Escape, true); Frame(Point(310), true);
            io.AddKeyEvent(ImGuiKey.Escape, false); Frame(Point(310));
            At("A", 79); At("B", 132); At("C", 185); At("D", 238);
            Press("A"); Frame(Point(300), true); Drop(300, 0);
            At("A", 79); At("B", 132); At("C", 185); At("D", 238);

            // Enter the opposite side above B, cross three centres, then leave or commit.
            Press("A"); Drop(315, -1);
            Press("A"); Frame(Point(120), true); At("A", 84);
            Frame(Point(132), true); At("A", 84); At("B", 132);
            Frame(Point(133), true); At("A", 133); At("B", 84);
            Frame(Point(260), true); At("B", 84); At("C", 137); At("D", 190);
            tabs.CancelDrag(); Frame(Point(260));
            At("A", 315, -1); At("B", 132); At("C", 185); At("D", 238);
            Press("B"); Check(Frame(Point(132)) == "B", "cancel left the previous tab holding input");
            Press("A"); Frame(Point(120), true); Frame(Point(260), true); Drop(341, -1);
            At("A", 341, -1); At("B", 132); At("C", 185); At("D", 238);
            Press("A"); Frame(Point(120), true); Drop(260);
            At("A", 260); At("B", 84); At("C", 137); At("D", 190);
            Press("A"); Frame(Point(62), true); Frame(Point(62), true, draw: false); Frame(Point(62));
            At("A", 260); At("B", 84); At("C", 137); At("D", 190);

            Reset();
            tabs.Remove("B"); Press("A"); Drop(132);
            tabs.Add("B", "B", FontAwesomeIcon.Cog); At("B", 84); At("A", 132);
            Reset();
            for(int i = 4; i <= 12; i++) tabs.Add(i.ToString(), "Extra", FontAwesomeIcon.Heart);
            At("6", 79, -1); At("12", 79);
            Press("12"); Check(Frame(Point(79)) == "12", "overflow page inaccessible");
            io.AddMouseWheelEvent(0, 1); Frame(Point(79));
            Press("A"); Check(Frame(Point(79)) == "A", "wheel did not return to the first page");
            tabs.Clear(); Check(!tabs.Contains("A") && Frame(Point(79)) == null, "clear left a tab behind");
            var tall = new RectF(home.Min, home.Max + new Vector2(0, 400));
            for(int i = 0; i < 10; i++) tabs.Add(i.ToString(), "Extra", FontAwesomeIcon.Heart);
            Check(tabs.Target("9", tall).Center.Y > home.Max.Y, "tall rail was truncated");
            for(int i = 0; i < 10; i++) {
                var pos = tabs.Target(i.ToString(), home).Center;
                Check(pos.Y >= home.Min.Y + 38 && pos.Y <= home.Max.Y - 38, "tab outside resized rail");
                for(int j = 0; j < i; j++)
                    Check(Vector2.Distance(pos, tabs.Target(j.ToString(), home).Center) >= 48, "resized tabs overlapped");
            }
        }
        ImGuiHelpers.GlobalScale = oldScale;
        io.DeltaTime = oldDelta;
        Console.WriteLine("PASS side tab targets, clicks, free placement, centre crossings, cancellation, side changes and overflow");
    }
}
