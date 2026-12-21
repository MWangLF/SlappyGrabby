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

        /// <summary>A fluid's aim (up / down) and power - under its row.</summary>
        private void FluidSliders(string id, ref float aim, ref float side, ref float power) {
            ImGui.SetCursorPosX(110);
            ImGui.SetNextItemWidth(110);
            var changed = ImGui.SliderFloat($"上 / 下##{id}aim", ref aim, -60f, 60f, "%.0f\u00b0");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { aim = 0f; changed = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110);
            changed |= ImGui.SliderFloat($"左 / 右##{id}side", ref side, -60f, 60f, "%.0f\u00b0");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { side = 0f; changed = true; }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(120);
            changed |= ImGui.SliderFloat($"力度##{id}power", ref power, 0.3f, 2.5f, "%.2f");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { power = 1f; changed = true; }
            if(ImGui.IsItemDeactivatedAfterEdit() || changed && !ImGui.IsAnyItemActive()) plugin.Save();
        }

        private string expressionName = "ahegao";
        public override void OnClose() => plugin.exprDemoAsk = -1;

        public override void Draw() {
            var p = plugin;
            // (your face as posed now - by a posing tool - saved as an expression)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Expression");
            ImGui.SameLine(110);
            ImGui.SetNextItemWidth(140);
            ImGui.InputText("##exprname", ref expressionName, 40);
            ImGui.SameLine();
            if(ImGui.Button("Capture my face##expr")) p.ExpressionCapture(expressionName);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("Customize+ off; saved to the plugin folder's expressions");
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Style");
            ImGui.SameLine(110);
            ImGui.BeginDisabled(!p.config.Enabled || SelfLalafell);
            if(ImGui.Button("Prev##expr")) p.SelectExpression(p.exprStyleIndex - 1);
            ImGui.SameLine();
            ImGui.SetNextItemWidth(220);
            var selected = p.exprStyleIndex;
            if(ImGui.Combo("##exprstyle", ref selected, ExprStyleNames, ExprStyleNames.Length)) p.SelectExpression(selected);
            ImGui.SameLine();
            if(ImGui.Button("Next##expr")) p.SelectExpression(p.exprStyleIndex + 1);
            ImGui.SetCursorPosX(110);
            if(ImGui.Button(p.exprCycling ? "Replay this##expr" : "Demo##expr")) p.SelectExpression(p.exprStyleIndex);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("Preview this style on yourself for 30 seconds.");
            ImGui.SameLine();
            if(ImGui.Button($"Play all {Previews.Value.Length}##expr")) p.exprDemoAsk = 2;
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("Play each named expression once for six seconds.");
            ImGui.SameLine();
            ImGui.BeginDisabled(!p.ExpressionDemoOn);
            if(ImGui.Button("Stop##exprdemo")) p.exprDemoAsk = -1;
            ImGui.EndDisabled();
            ImGui.EndDisabled();
            if(p.ExpressionDemoOn) {
                ImGui.SameLine();
                ImGui.TextDisabled($"{System.Math.Max(0, System.Math.Ceiling(p.exprDemoUntil - p.clock.Elapsed.TotalSeconds))}s left");
            }
            // (drips out of a spot - on your screen only)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("滴落");
            ImGui.SameLine(110);
            if(ImGui.Button("阴部##driptest")) p.DripTestStart(0);
            ImGui.SameLine();
            if(ImGui.Button("后庭##driptest")) p.DripTestStart(1);
            ImGui.SameLine();
            UiToggle("持续滴落##driptest", ref p.dripLoop);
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
            UiToggle("持续进行##stringdrip", ref p.stringLoop);
            if(p.StringDripOn) { ImGui.SameLine(); if(ImGui.Button("停止##stringdrip")) p.StringDripStop(); }
            // (the new fluids: squirting out of the pussy, milk out of both nipples)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("喷液");
            ImGui.SameLine(110);
            if(ImGui.Button("开始##squirt") && !p.SquirtStart()) Say("[Slappy & Grabby] 请先配置阴部位置（配置穴）");
            ImGui.SameLine();
            UiToggle("持续进行##squirt", ref p.squirtLoop);
            ImGui.SameLine();
            if(ImGui.Button(p.fluidPicking == 1 ? "正在选择…##squirtpick" : "选择位置##squirtpick")) p.fluidPicking = p.fluidPicking == 1 ? 0 : 1;
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "未选择时使用「配置穴」中的阴部位置。", ("在身上选择位置", "左键"));
            if(p.mainConfig.SquirtSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##squirtpick")) { p.mainConfig.SquirtSpotSet = false; p.Save(); } }
            FluidSliders("squirt", ref p.mainConfig.SquirtAim, ref p.mainConfig.SquirtAimSide, ref p.mainConfig.SquirtPower);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("泌乳");
            ImGui.SameLine(110);
            if(ImGui.Button("开始##milk")) p.MilkStart();
            ImGui.SameLine();
            UiToggle("持续进行##milk", ref p.milkLoop);
            ImGui.SameLine();
            if(ImGui.Button(p.fluidPicking == 2 ? "正在选择…##milkpick" : "选择位置##milkpick")) p.fluidPicking = p.fluidPicking == 2 ? 0 : 2;
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "另一侧胸部会同步使用对应位置。未选择时使用两侧乳尖。", ("选择一侧乳头", "左键"));
            if(p.mainConfig.MilkSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##milkpick")) { p.mainConfig.MilkSpotSet = false; p.Save(); } }
            FluidSliders("milk", ref p.mainConfig.MilkAim, ref p.mainConfig.MilkAimSide, ref p.mainConfig.MilkPower);
            p.DrawFluidSpots();
            if(p.SquirtBusy || p.MilkBusy) { ImGui.SameLine(); if(ImGui.Button("停止##fluids")) p.FluidStop(); }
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
