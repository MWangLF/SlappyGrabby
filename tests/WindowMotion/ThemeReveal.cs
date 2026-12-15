using System;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal static partial class UiTheme {
    internal static int WaveCount => Waves.Count;
    internal static (Vector2 Origin, float Reach, float Radius) WaveAt(int i) => (Waves[i].Origin, Waves[i].Reach, Waves[i].Radius);
}

partial class Program {
    private static void TestAlternateOrigins() {
        var settings = new Settings { PurpleTheme = false };
        ImGui.GetIO().DeltaTime = 1f/60;
        int presses = 0;
        for(int i=0; i<135; i++) {
            var banner = Origin + new Vector2(450,56);
            var mouse = (i/12)%2==0 ? banner : Origin+new Vector2(24,22);
            Start(mouse, i<60 && i%12==5);
            UiTheme.BeginThemeFrame(settings.PurpleTheme);
            var before = settings.PurpleTheme;
            ImGui.SetNextWindowPos(new(0,0)); ImGui.SetNextWindowSize(Display);
            ImGui.Begin("Unthemed overlay", Flags | ImGuiWindowFlags.NoInputs);
            ImGui.End();
            using(UiTheme.PushWindow(before,mini:true)) {
                ImGui.SetNextWindowPos(Origin);
                ImGui.SetNextWindowSize(new(300,64));
                ImGui.Begin("Mini", Flags);
                UiTheme.ThemeButton(settings,32);
                ImGui.End();
            }
            using(UiTheme.PushWindow(settings.PurpleTheme,panel:true)) {
                var at=Origin+new Vector2(350+(i>66?175:0),0);
                ImGui.SetNextWindowPos(at); ImGui.SetNextWindowSize(new(430,300));
                ImGui.Begin("General",Flags);
                ImGui.SetCursorScreenPos(at+new Vector2(16,16));
                if(ImGui.InvisibleButton("##themeBanner",new(395,68))) UiTheme.ToggleTheme(settings);
                UiTheme.DrawPanel(ImGui.GetWindowDrawList(),at+new Vector2(16,16),at+new Vector2(411,84),UiTheme.AccentSoft);
                UiTheme.Mascots(at+new Vector2(339,50),true);
                ImGui.End();
            }
            UiTheme.EndThemeFrame();
            if(before!=settings.PurpleTheme) {
                var wave=UiTheme.WaveAt(UiTheme.WaveCount-1);
                Check(wave.Origin==mouse && wave.Reach<850,"incorrect mini/banner origin or unthemed window included");
                presses++;
            }
            if(i==69) Check(UiTheme.WaveAt(UiTheme.WaveCount-1).Reach>555,"did not expand to cover moved window");
            ImGui.Render();
        }
        Check(presses==5 && settings.PurpleTheme && UiTheme.WaveCount==0,"alternating buttons did not settle");
        Console.WriteLine("PASS alternating mini and banner clicks, window movement and unthemed overlay isolation");
    }

    private static unsafe void TestThemeReveal() {
        UiTheme.CancelAllOverlays(clear: true);
        TestOverlayReveal();
        TestAlternateOrigins();
        foreach(int rate in new[] { 20, 60, 120 }) {
            ImGui.GetIO().DeltaTime = 1f/rate;
            var settings = new Settings { PurpleTheme = rate != 60 };
            var mouse = Origin + new Vector2(19,21);
            int clicks = 0, maxLayers = 0, peak = 0, checkedTriangles = 0;
            long ticks = 0;
            for(int frame = 0; frame < rate*4; frame++) {
                bool press = frame == 4 || (frame >= rate+8 && frame < rate*3-2 && (frame-rate-8)%Math.Max(2,rate/10)==0);
                Start(mouse,press);
                ImGui.SetNextWindowPos(new Vector2(0,0));ImGui.SetNextWindowSize(new(120,100));
                ImGui.Begin("Other plugin",Flags);
                var other = ImGui.GetWindowDrawList();
                other.AddRectFilled(new(0,0),new(100,90),0xff312022u);
                var otherCount = other.VtxBuffer.Size;
                ImGui.End();
                var fg = ImGui.GetForegroundDrawList();
                fg.AddRectFilled(new(0,0),new(120,120),0xff312022u);
                int fgEnd = fg.VtxBuffer.Size;
                UiTheme.BeginThemeFrame(settings.PurpleTheme);
                var before = settings.PurpleTheme;
                ImDrawListPtr first = default;
                for(int j = 0; j < 2; j++) {
                    using var scope = UiTheme.PushWindow(settings.PurpleTheme,panel:true);
                    var origin = Origin + new Vector2(j*550,0);
                    ImGui.SetNextWindowPos(origin);ImGui.SetNextWindowSize(new(520,370));
                    ImGui.Begin(j==0?"Home":"Options",Flags);
                    if(j==0) first=ImGui.GetWindowDrawList();
                    UiTheme.WindowHeader(settings,j==0?"":"Options",()=>{});
                    UiTheme.BeginScrollArea("##scroll",new(475,285));
                    using(UiTheme.Card("inside", settings.PurpleTheme)) {
                        ImGui.TextUnformatted("Hello world");
                        UiTheme.Mascots(origin+new Vector2(385,109),j==1);
                        ImGui.Dummy(new Vector2(330,70));
                        for(int i=0;i<5;i++) UiTheme.SoftButton("test"+i,"Testing animation",width:400);
                    }
                    UiTheme.EndScrollArea();ImGui.End();
                }
                UiTheme.EndFrameOverlays();
                long start = Stopwatch.GetTimestamp();
                UiTheme.EndThemeFrame();
                ticks += Stopwatch.GetTimestamp()-start;
                Check(fg.VtxBuffer[fgEnd-1].Col==0xff312022 && other.VtxBuffer.Size==otherCount && other.VtxBuffer[otherCount-1].Col==0xff312022,"recoloured another plugin");
                if(before!=settings.PurpleTheme) {
                    clicks++;
                    var w=UiTheme.WaveAt(UiTheme.WaveCount-1);
                    Check(w.Origin==mouse && Math.Abs(w.Reach-(new Vector2(1070-19,370-21).Length()+3))<1.5f,$"incorrect origin or radius: {w}");
                }
                maxLayers=Math.Max(maxLayers,UiTheme.WaveCount);
                if(frame>6 && frame<rate && UiTheme.WaveCount==1) {
                    var w=UiTheme.WaveAt(0);
                    float p=(frame-5)/(rate*.98f);
                    Check(Math.Abs(w.Radius/w.Reach-(.34f*p+.66f*p*p*(3-2*p)))<.002,$"unexpected speed at {frame} {w}");
                    var verts=first.VtxBuffer.AsSpan();var idx=first.IdxBuffer.AsSpan();
                    for(int j=0;j<idx.Length;j+=3) {
                        var a=verts[idx[j]];var b=verts[idx[j+1]];var c=verts[idx[j+2]];
                        if((a.Col&0xffffff)!=0x312022 && (a.Col&0xffffff)!=0xf3f1f7)continue;
                        if(a.Col!=b.Col || b.Col!=c.Col || a.Col>>24<240)continue;
                        var at=(a.Pos+b.Pos+c.Pos)/3;
                        float distance=Vector2.Distance(w.Origin,at);
                        if(Math.Abs(distance-w.Radius)<1f)continue;
                        bool dark=distance<w.Radius?settings.PurpleTheme:!settings.PurpleTheme;
                        Check((a.Col&0xffffff)==(dark?0x312022:0xf3f1f7),$"wrong side of wipe at {at}, r={w.Radius}, rgb={a.Col:X}");
                        checkedTriangles++;
                    }
                }
                ImGui.Render();
                var data=ImGui.GetDrawData();
                for(int n=0;n<data.CmdListsCount;n++) {
                    ImDrawListPtr dl=data.CmdLists[n];int next=0;
                    peak=Math.Max(peak,dl.VtxBuffer.Size);
                    foreach(var cmd in dl.CmdBuffer.AsSpan()) {
                        Check(cmd.IdxOffset==next && cmd.ElemCount%3==0,"bad command span");
                        for(int i=0;i<cmd.ElemCount;i++)Check(cmd.VtxOffset+dl.IdxBuffer[next+i]<dl.VtxBuffer.Size,"invalid vertex");
                        next+=(int)cmd.ElemCount;
                    }
                    Check(next==dl.IdxBuffer.Size,"draw list truncated");
                }
            }
            Check(clicks>8 && maxLayers>=6 && UiTheme.WaveCount==0 && checkedTriangles>20,$"clicks={clicks}, layers={maxLayers}, active={UiTheme.WaveCount}, samples={checkedTriangles}");
            Console.WriteLine($"PASS {rate} fps, {clicks} clicks, {maxLayers} waves, {checkedTriangles} surface samples, peak {peak} vertices/list, mean {ticks*1000.0/Stopwatch.Frequency/(4*rate):F3} ms/frame");
        }
    }
}
