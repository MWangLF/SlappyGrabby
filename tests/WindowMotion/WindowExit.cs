using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

partial class Program {
    static void TestWindowExit() {
        var window = new RectF(Origin, Origin + new Vector2(420, 300));
        var tab = new RectF(new(910, 510), new(966, 542));
        foreach(var mode in Enum.GetValues<UiWindowMotion.Kind>()) {
            var motion = new UiWindowMotion(mode);
            bool restore = mode == UiWindowMotion.Kind.Open;
            bool close = mode == UiWindowMotion.Kind.Close;
            float duration = restore ? 0.260f : 0.190f;
            Check(motion.Mode == mode, "wrong window motion mode");
            for(int frame = 0; frame <= 2; frame++) {
                Start(Vector2.Zero);
                var foreground = ImGui.GetForegroundDrawList();
                foreground.AddRectFilled(Origin, Origin + new Vector2(60), 0x7f123456);
                int first = ImGui.GetCurrentContext().WindowsActiveCount;
                ImGui.SetNextWindowPos(Origin);
                ImGui.SetNextWindowSize(window.Size);
                ImGui.Begin("Window exit", Flags | ImGuiWindowFlags.NoInputs);
                var root = Paint();
                ImGui.BeginChild("scroll", new Vector2(330, 220), false, Flags);
                var child = Paint();
                ImGui.BeginChild("nested", new Vector2(200, 140), false, Flags);
                var nested = Paint();
                ImGui.EndChild();
                ImGui.EndChild();
                // Inside the order range and overlapping the root, but a separate window.
                ImGui.SetNextWindowPos(Origin);
                ImGui.SetNextWindowSize(window.Size);
                ImGui.Begin("Unrelated window", Flags);
                var other = Paint();
                ImGui.End();
                ImGui.End();
                int end = ImGui.GetCurrentContext().WindowsActiveCount;
                var lists = new[] { root, child, nested, other, foreground };
                var before = lists.Select(draw => (verts: draw.VtxBuffer.AsSpan().ToArray(),
                    commands: draw.CmdBuffer.AsSpan().ToArray(), indices: draw.IdxBuffer.AsSpan().ToArray())).ToArray();

                // A restored tab can vanish after its first frame.
                bool done = motion.Apply(first, end, window, restore && frame > 0 ? null : tab.Center,
                    frame == 0 ? 0f : duration / 2);
                Check(done == (frame == 2), $"{mode} ended at the wrong time");
                // Midpoint samples from the reference CSS curves, independent of MotionCurve.
                float progress = restore ? new[] { 1f, .06242575f, 0f }[frame] : new[] { 0f, .31535682f, 1f }[frame];
                var compact = close ? new Vector2(.94f) : restore ? new Vector2(.22f, .12f) : new Vector2(.18f, .11f);
                for(int i = 0; i < lists.Length; i++) {
                    var draw = lists[i];
                    var (verts, commands, indices) = before[i];
                    float k = i < 3 ? progress : 0f;
                    Vector2 Expected(Vector2 p) => Vector2.Lerp(p,
                        (close ? window.Center : tab.Center) + (p - window.Center) * compact, k);
                    Check(verts.Length > 0 && draw.VtxBuffer.Size == verts.Length && draw.CmdBuffer.Size == commands.Length
                        && draw.IdxBuffer.AsSpan().SequenceEqual(indices), $"{mode} changed mesh topology in list {i}");
                    for(int j = 0; j < verts.Length; j++) {
                        var old = verts[j];
                        var v = draw.VtxBuffer[j];
                        float alpha = (old.Col >> 24) * (1f - k * (restore ? .75f : 1f));
                        Check(Vector2.Distance(v.Pos, Expected(old.Pos)) < .001f && v.Uv == old.Uv
                            && (v.Col & 0xffffff) == (old.Col & 0xffffff) && MathF.Abs((v.Col >> 24) - alpha) <= .501f,
                            $"{mode} incorrect vertex or tint in list {i}, vertex {j}");
                    }
                    for(int j = 0; j < commands.Length; j++) {
                        if(commands[j].ElemCount == 0) continue;
                        var old = commands[j].ClipRect;
                        var clip = draw.CmdBuffer[j].ClipRect;
                        Check(Vector2.Distance(new(clip.X, clip.Y), Expected(new(old.X, old.Y))) < .001f
                            && Vector2.Distance(new(clip.Z, clip.W), Expected(new(old.Z, old.W))) < .001f,
                            $"{mode} incorrect clip in list {i}, command {j}");
                    }
                }
                ImGui.Render();
            }
        }
        Console.WriteLine("PASS close, dock and restore timing, nested meshes, clipping and unrelated window/foreground isolation");

        static ImDrawListPtr Paint() {
            var draw = ImGui.GetWindowDrawList();
            var pos = ImGui.GetWindowPos() + new Vector2(20);
            draw.PushClipRect(pos, pos + new Vector2(55, 37), true);
            draw.AddImage(new ImTextureID(7331UL), pos, pos + new Vector2(75, 50), Vector2.Zero, Vector2.One, 0x80345678);
            draw.PopClipRect();
            return draw;
        }
    }

    static void TestMainMiniContentFade() {
        var mainRect = new RectF(new(180, 120), new(676, 544));
        var miniRect = new RectF(new(180, 120), new(496, 166));
        var mode = new WindowModeTransition();

        // Main -> Mini: content fades monotonically from 1 to 0 before the window flattens.
        mode.Start(WindowModeTransition.Target.Mini, mainRect, miniRect);
        Check(MathF.Abs(mode.ContentAlpha - 1f) < 1e-4f, "shrink should start at full opacity");
        float prev = mode.ContentAlpha;
        bool sawMid = false;
        while(mode.Active) {
            mode.Step(1f / 60f);
            float a = mode.ContentAlpha;
            Check(a <= prev + 1e-5f, $"shrink content alpha increased from {prev} to {a}");
            if(a > 0.1f && a < 0.9f) sawMid = true;
            prev = a;
        }
        Check(sawMid && prev == 0f && mode.CompletedTarget == WindowModeTransition.Target.Mini, "shrink fade did not settle at 0");

        // Mini -> Main: content fades monotonically from 0 to 1 while expanding and finishes at 1.
        mode.Start(WindowModeTransition.Target.Main, miniRect, mainRect);
        Check(mode.ContentAlpha == 0f, "expand should start transparent");
        prev = mode.ContentAlpha;
        sawMid = false;
        while(mode.Active) {
            mode.Step(1f / 60f);
            float a = mode.ContentAlpha;
            Check(a >= prev - 1e-5f, $"expand content alpha decreased from {prev} to {a}");
            if(a > 0.1f && a < 0.9f) sawMid = true;
            prev = a;
        }
        Check(sawMid && MathF.Abs(prev - 1f) < 1e-4f && mode.CompletedTarget == WindowModeTransition.Target.Main, "expand fade did not reach 1");

        // Mid-transition reversal stays continuous.
        mode.Start(WindowModeTransition.Target.Mini, mainRect, miniRect);
        for(int i = 0; i < 4; i++) mode.Step(1f / 60f);
        float beforeReverse = mode.ContentAlpha;
        Check(beforeReverse > 0.05f && beforeReverse < 0.95f, $"expected mid alpha before reverse, got {beforeReverse}");
        mode.Start(WindowModeTransition.Target.Main, miniRect, mainRect);
        Check(MathF.Abs(mode.ContentAlpha - beforeReverse) < 1e-4f, "reversal jumped content alpha");

        // Real ImGui child + nested child drawlist fade & clip isolation.
        Start(Vector2.Zero);
        var fg = ImGui.GetForegroundDrawList();
        fg.AddRectFilled(Origin, Origin + new Vector2(40), 0x80224466);
        ImGui.SetNextWindowPos(Origin);
        ImGui.SetNextWindowSize(new Vector2(520, 420));
        ImGui.Begin("TransitionHost", Flags | ImGuiWindowFlags.NoInputs);
        int first = ImGui.GetCurrentContext().WindowsActiveCount;
        ImGui.BeginChild("##trans_body", new Vector2(480, 340), false, Flags | ImGuiWindowFlags.NoInputs);
        var bodyDraw = ImGui.GetWindowDrawList();
        bodyDraw.AddRectFilled(Origin + new Vector2(10), Origin + new Vector2(400, 300), 0x80112233);
        ImGui.BeginChild("##trans_tab", new Vector2(460, 260), false, Flags | ImGuiWindowFlags.NoInputs);
        var tabDraw = ImGui.GetWindowDrawList();
        tabDraw.AddRectFilled(Origin + new Vector2(20), Origin + new Vector2(390, 240), 0xC0445566);
        ImGui.EndChild();
        ImGui.EndChild();
        int end = ImGui.GetCurrentContext().WindowsActiveCount;
        ImGui.SetNextWindowPos(Origin + new Vector2(50, 50));
        ImGui.SetNextWindowSize(new Vector2(120, 120));
        ImGui.Begin("OtherHost", Flags);
        var otherDraw = ImGui.GetWindowDrawList();
        otherDraw.AddRectFilled(Origin + new Vector2(60), Origin + new Vector2(100), 0x80667788);
        ImGui.End();
        ImGui.End();

        var clip = new RectF(Origin + new Vector2(16, 40), Origin + new Vector2(280, 180));
        var lists = new[] { bodyDraw, tabDraw, otherDraw, fg };
        var before = lists.Select(d => d.VtxBuffer.AsSpan().ToArray()).ToArray();
        UiWindowMotion.ApplyFadeAndClip(first, end, clip, 0.5f);
        for(int i = 0; i < lists.Length; i++) {
            var d = lists[i];
            var verts = before[i];
            float mult = i < 2 ? 0.5f : 1f;
            for(int j = 0; j < verts.Length; j++) {
                float expected = (verts[j].Col >> 24) * mult;
                Check(MathF.Abs((d.VtxBuffer[j].Col >> 24) - expected) <= 0.501f, $"fade alpha mismatch list {i} vtx {j}");
                Check((d.VtxBuffer[j].Col & 0xffffffu) == (verts[j].Col & 0xffffffu), $"fade rgb mutated list {i} vtx {j}");
            }
            if(i < 2) {
                foreach(var cmd in d.CmdBuffer.AsSpan()) {
                    if(cmd.ElemCount == 0) continue;
                    var c = cmd.ClipRect;
                    Check(c.X >= clip.Min.X - 0.01f && c.Y >= clip.Min.Y - 0.01f && c.Z <= clip.Max.X + 0.01f && c.W <= clip.Max.Y + 0.01f,
                        $"clip exceeded bounds in list {i}: {c}");
                }
            }
        }
        ImGui.Render();
        Console.WriteLine("PASS main<->mini content fade curve, reversal continuity and child fade+clip");
    }
}
