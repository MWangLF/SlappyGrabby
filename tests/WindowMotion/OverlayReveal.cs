using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

partial class Program {
    private static void TestOverlayReveal() {
        ImGui.GetIO().DeltaTime = 1f/60;
        foreach(var kind in new[]{Menu.Community,Menu.Bind,Menu.Combo})
        foreach(bool dark in new[]{true,false}) {
            UiTheme.CancelAllOverlays(clear:true);
            var settings = new Settings { PurpleTheme=dark };
            var mouse=Origin+new Vector2(22,23);
            int selected=0, crossings=0;
            string[] labels=["Rose", "Orchid", "Violet"];
            for(int i=0;i<125;i++) {
                Start(i<6 && kind==Menu.Combo ? Origin+new Vector2(94,98) : mouse,
                    (kind==Menu.Combo && i==3) || (kind==Menu.Community && i==34));
                var fg=ImGui.GetForegroundDrawList();
                bool large = kind==Menu.Community && i==44;
                if(large) {
                    fg.Flags |= ImDrawListFlags.AllowVtxOffset;
                    for(int q=0;q<16400;q++) fg.AddRectFilled(new(10,10),new(12,12),0xff123456);
                    Check(fg.VtxCurrentIdx<fg.VtxBuffer.Size,"foreground vertex offset missing");
                }
                int batch=fg.VtxBuffer.Size-(int)fg.VtxCurrentIdx;
                fg.AddRectFilled(mouse,mouse+new Vector2(260,90),0xfc3a2427);
                int prefix=fg.IdxBuffer.Size, start=fg.VtxBuffer.Size;
                UiTheme.BeginThemeFrame(settings.PurpleTheme);
                using(UiTheme.PushWindow(settings.PurpleTheme,panel:true)) {
                    ImGui.SetNextWindowPos(Origin); ImGui.SetNextWindowSize(new(520,365));
                    ImGui.Begin($"Overlay wipe {kind} {dark}",Flags);
                    if(kind==Menu.Community) UiTheme.ThemeButton(settings,28);
                    else {
                        ImGui.InvisibleButton("##themeBanner",new Vector2(80,44));
                        if(i==35) UiTheme.ToggleTheme(settings);
                    }
                    if(kind==Menu.Bind && i==3) UiTheme.OverlayAnim.OpenContextMenu(new RectF(mouse+new Vector2(28,45), mouse+new Vector2(300,151)));
                    if(kind==Menu.Combo) {
                        ImGui.SetCursorScreenPos(Origin+new Vector2(70,83));
                        UiTheme.Combo("##overlayCombo",ref selected,labels,245);
                    }
                    ImGui.End();
                }
                UiTheme.EndFrameOverlays();
                int menuEnd=fg.IdxBuffer.Size;
                fg.AddRectFilled(mouse,mouse+new Vector2(7,9),0xfc3a2427);
                int foreign=fg.VtxBuffer.Size-1;
                UiTheme.EndThemeFrame();
                Check(fg.VtxBuffer[start-1].Col==0xfc3a2427 && fg.IdxBuffer[prefix-1]+batch==start-1,"foreign prefix changed");
                Check(fg.VtxBuffer[foreign].Col==0xfc3a2427 && fg.IdxBuffer[fg.IdxBuffer.Size-1]+batch==foreign,"foreign suffix changed");
                if(large) Check(fg.IdxBuffer.Size>menuEnd+6 && fg.VtxCurrentIdx+batch==fg.VtxBuffer.Size,"large foreground was not split correctly");
                if(i>35 && UiTheme.WaveCount>0) {
                    bool daySeen=false, nightSeen=false;
                    var wave=UiTheme.WaveAt(0);
                    for(int j=prefix;j<fg.IdxBuffer.Size-6;j+=3) {
                        var a=fg.VtxBuffer[batch+fg.IdxBuffer[j]];var b=fg.VtxBuffer[batch+fg.IdxBuffer[j+1]];var c=fg.VtxBuffer[batch+fg.IdxBuffer[j+2]];
                        if((a.Col>>24)!=252 || (b.Col>>24)!=252 || (c.Col>>24)!=252)continue;
                        if(a.Col!=0xfc3a2427 && a.Col!=0xfcffffff)continue;
                        Check(a.Col==b.Col && a.Col==c.Col,$"{kind} frame {i}: gradient across foreground {a.Col:X}/{b.Col:X}/{c.Col:X}");
                        float dist=Vector2.Distance(mouse,(a.Pos+b.Pos+c.Pos)/3f);
                        if(MathF.Abs(dist-wave.Radius)<1)continue;
                        bool night=a.Col==0xfc3a2427;
                        Check(night==(dist>wave.Radius?dark:!dark),$"{kind} incorrect foreground colour");
                        daySeen|=!night;nightSeen|=night;
                    }
                    if(daySeen && nightSeen)crossings++;
                }
                // Subsequent overlay users must still be able to append geometry.
                fg.AddRectFilled(new(25,25),new(50,50),0xff908070);
                int next=0;
                foreach(var cmd in fg.CmdBuffer.AsSpan()) {
                    Check(cmd.IdxOffset==next && cmd.ElemCount%3==0,"foreground command range");
                    for(int j=0;j<cmd.ElemCount;j++)Check(fg.IdxBuffer[next+j]+cmd.VtxOffset<fg.VtxBuffer.Size,"foreground index");
                    next+=(int)cmd.ElemCount;
                }
                Check(next==fg.IdxBuffer.Size && fg.VtxBuffer[fg.VtxBuffer.Size-1].Col==0xff908070,"foreground tail damaged");
                ImGui.Render();
            }
            Check(crossings>=3 && settings.PurpleTheme!=dark,$"{kind} only {crossings} frames with both palettes");
            Console.WriteLine($"PASS {kind} overlay from dark={dark}: {crossings} split frames, no colour bleed");
        }
        UiTheme.CancelAllOverlays(clear:true);
    }
}
