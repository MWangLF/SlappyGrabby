using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// /slappy dps dev: the DPS tests, out of the settings - drips, floods, the stringy drip, a copy of you to aim at.
public sealed partial class Plugin {
    private DpsDevWindow dpsDevWindow = null!;

    private sealed class DpsDevWindow : Window {
        private readonly Plugin plugin;

        public DpsDevWindow(Plugin plugin) : base("DPS 测试工具###GrabbySlappyDpsDev", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize) {
            this.plugin = plugin;
        }

        public override void Draw() {
            var p = plugin;
            // (drips out of a spot - on your screen only)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("滴落");
            ImGui.SameLine(110);
            if(ImGui.Button("阴部##driptest")) p.DripTestStart(0);
            ImGui.SameLine();
            if(ImGui.Button("后庭##driptest")) p.DripTestStart(1);
            ImGui.SameLine();
            ImGui.Checkbox("持续滴落##driptest", ref p.dripLoop);
            if(p.DripTestBusy) { ImGui.SameLine(); if(ImGui.Button("停止##driptest")) p.DripTestStop(); }
            // (a flood: pushed out of a hole)
            ImGui.BeginDisabled(p.ClimaxOn);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("涌出");
            ImGui.SameLine(110);
            if(ImGui.Button("阴部##flood") && !p.FloodStart(0)) Say("[Slappy & Grabby] 请先在部位设置中配置阴部位置");
            ImGui.SameLine();
            if(ImGui.Button("后庭##flood") && !p.FloodStart(1)) Say("[Slappy & Grabby] 请先在部位设置中配置后庭位置");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("大量涌出");
            ImGui.SameLine(110);
            if(ImGui.Button("阴部##floodx") && !p.FloodStart(0, true)) Say("[Slappy & Grabby] 请先在部位设置中配置阴部位置");
            ImGui.SameLine();
            if(ImGui.Button("后庭##floodx") && !p.FloodStart(1, true)) Say("[Slappy & Grabby] 请先在部位设置中配置后庭位置");
            ImGui.EndDisabled();
            // (the stringy drip)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("拉丝滴落");
            ImGui.SameLine(110);
            if(ImGui.Button("阴部##stringdrip")) p.StringDripStart(0);
            ImGui.SameLine();
            if(ImGui.Button("后庭##stringdrip")) p.StringDripStart(1);
            ImGui.SameLine();
            ImGui.Checkbox("持续进行##stringdrip", ref p.stringLoop);
            if(p.StringDripOn) { ImGui.SameLine(); if(ImGui.Button("停止##stringdrip")) p.StringDripStop(); }
            ImGui.TextDisabled("仅在你自己的屏幕上显示。");
            // (a copy of you to aim at - standing, or lying on its back or front)
            ImGui.Separator();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("测试复制体");
            ImGui.SameLine(110);
            if(p.testClone == 0) { if(ImGui.Button("创建我的复制体##cumclone")) p.SpawnTestClone(); }
            else {
                if(ImGui.Button("重新放到这里##cumclone")) p.PlaceTestClone();
                ImGui.SameLine();
                if(ImGui.Button("移除##cumclone")) p.RemoveTestClone();
            }
            ImGui.SetNextItemWidth(220);
            ImGui.Combo("姿势##cumclone", ref p.TestCloneLying, TestCloneLyings, TestCloneLyings.Length);
            ImGui.SetNextItemWidth(220);
            if(ImGui.SliderFloat("距离##cumclone", ref p.TestCloneDistance, 0.3f, 2.5f, "%.1f 米")) p.PlaceTestClone();
            ImGui.TextDisabled("仅在你自己的屏幕上显示。射出的液体会落在它和你身上。");
        }
    }
}
