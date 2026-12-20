using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// /slappy dps dev: the DPS tests, out of the settings - drips, floods, the stringy drip, fluids, a copy of you to aim at.
public sealed partial class Plugin {
    private DpsDevWindow dpsDevWindow = null!;

    private sealed class DpsDevWindow : PanelWindow {

        public DpsDevWindow(Plugin plugin) : base(plugin, "DPS 测试工具###GrabbySlappyDpsDev",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            Size = new Vector2(440, 390);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(360, 260), MaximumSize = new Vector2(4000, 4000) };
        }

        /// <summary>A fluid's aim (up / down) and power - under its row.</summary>
        private void FluidSliders(string id, ref float aim, ref float side, ref float power) {
            var s = UiScale;
            var rowX = ImGui.GetCursorPosX();
            var indent = 96f * s;
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = MathF.Max(44f * s, MathF.Floor((UiTheme.InnerAvailWidth - indent - gap * 2f) / 3f));
            ImGui.SetCursorPosX(rowX + indent);
            ImGui.SetNextItemWidth(width);
            var changed = ImGui.SliderFloat($"##{id}aim", ref aim, -60f, 60f, "上下 %.0f°");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { aim = 0f; changed = true; }
            UiTheme.Hint("右键恢复为 0°。");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(width);
            changed |= ImGui.SliderFloat($"##{id}side", ref side, -60f, 60f, "左右 %.0f°");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { side = 0f; changed = true; }
            UiTheme.Hint("右键恢复为 0°。");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(width);
            changed |= ImGui.SliderFloat($"##{id}power", ref power, 0.3f, 2.5f, "力度 %.2f");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { power = 1f; changed = true; }
            UiTheme.Hint("右键恢复为 1.00。");
            if(ImGui.IsItemDeactivatedAfterEdit() || changed && !ImGui.IsAnyItemActive()) plugin.Save();
        }

        private string expressionName = "ahegao";
        public override void OnClose() => plugin.exprDemoAsk = -1;

        protected override void DrawPanel() {
            PanelHeader("DPS 测试工具", FontAwesomeIcon.Tint);
            UiTheme.PanelRule();
            var shadowPad = MathF.Round(8f * UiScale);
            var bodyAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var bodyW = MathF.Floor(ImGui.GetContentRegionAvail().X);
            ImGui.SetCursorScreenPos(new Vector2(bodyAt.X - shadowPad, bodyAt.Y));
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(shadowPad, shadowPad));
            if(ImGui.BeginChild("##dpsdev_body", new Vector2(bodyW + shadowPad * 2f, 0f), false, ImGuiWindowFlags.AlwaysUseWindowPadding))
                DrawBody();
            ImGui.EndChild();
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();
        }

        private void DrawBody() {
            var p = plugin;
            var dark = p.config.PurpleTheme;
            var s = UiScale;
            {
                using var _ = UiTheme.Card("dpsdev_expr", dark);
                UiTheme.SectionHeader("表情抓取与风格预览", dark, FontAwesomeIcon.Smile);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("Expression");
                ImGui.SameLine(96 * s);
                ImGui.SetNextItemWidth(130 * s);
                ImGui.InputText("##exprname", ref expressionName, 40);
                ImGui.SameLine();
                if(ImGui.Button("Capture my face##expr")) p.ExpressionCapture(expressionName);
                UiTheme.Hint("Customize+ off; saved to the plugin folder's expressions");
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("Style");
                ImGui.SameLine(96 * s);
                ImGui.BeginDisabled(!p.config.Enabled || SelfLalafell);
                if(ImGui.Button("Prev##expr")) p.SelectExpression(p.exprStyleIndex - 1);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(180 * s);
                var selected = p.exprStyleIndex;
                if(ImGui.Combo("##exprstyle", ref selected, ExprStyleNames, ExprStyleNames.Length)) p.SelectExpression(selected);
                ImGui.SameLine();
                if(ImGui.Button("Next##expr")) p.SelectExpression(p.exprStyleIndex + 1);
                ImGui.SetCursorPosX(96 * s);
                if(ImGui.Button(p.exprCycling ? "Replay this##expr" : "Demo##expr")) p.SelectExpression(p.exprStyleIndex);
                UiTheme.Hint("Preview this style on yourself for 30 seconds.");
                ImGui.SameLine();
                if(ImGui.Button($"Play all {Previews.Value.Length}##expr")) p.exprDemoAsk = 2;
                UiTheme.Hint("Play each named expression once for six seconds.");
                ImGui.SameLine();
                ImGui.BeginDisabled(!p.ExpressionDemoOn);
                if(ImGui.Button("Stop##exprdemo")) p.exprDemoAsk = -1;
                ImGui.EndDisabled();
                ImGui.EndDisabled();
                if(p.ExpressionDemoOn) {
                    ImGui.SameLine();
                    ImGui.TextDisabled($"{Math.Max(0, Math.Ceiling(p.exprDemoUntil - p.clock.Elapsed.TotalSeconds))}s left");
                }
            }
            ImGui.Spacing();
            {
                using var _ = UiTheme.Card("dpsdev_fluids", dark);
                UiTheme.SectionHeader("液体与排出测试", dark, FontAwesomeIcon.Tint);
                // (drips out of a spot - on your screen only)
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("滴落");
                ImGui.SameLine(96 * s);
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
                ImGui.SameLine(96 * s);
                if(ImGui.Button("阴部##flood") && !p.FloodStart(0)) Say("[Slappy & Grabby] 请先在部位设置中配置阴部位置");
                ImGui.SameLine();
                if(ImGui.Button("后庭##flood") && !p.FloodStart(1)) Say("[Slappy & Grabby] 请先在部位设置中配置后庭位置");
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("大量涌出");
                ImGui.SameLine(96 * s);
                if(ImGui.Button("阴部##floodx") && !p.FloodStart(0, true)) Say("[Slappy & Grabby] 请先在部位设置中配置阴部位置");
                ImGui.SameLine();
                if(ImGui.Button("后庭##floodx") && !p.FloodStart(1, true)) Say("[Slappy & Grabby] 请先在部位设置中配置后庭位置");
                ImGui.EndDisabled();
                // (the stringy drip)
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("拉丝滴落");
                ImGui.SameLine(96 * s);
                if(ImGui.Button("阴部##stringdrip")) p.StringDripStart(0);
                ImGui.SameLine();
                if(ImGui.Button("后庭##stringdrip")) p.StringDripStart(1);
                ImGui.SameLine();
                ImGui.Checkbox("持续进行##stringdrip", ref p.stringLoop);
                if(p.StringDripOn) { ImGui.SameLine(); if(ImGui.Button("停止##stringdrip")) p.StringDripStop(); }
                // (squirt: where and how it comes out)
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("喷液");
                ImGui.SameLine(96 * s);
                if(ImGui.Button("开始##squirt") && !p.SquirtStart()) Say("[Slappy & Grabby] 请先配置阴部位置（配置穴）");
                ImGui.SameLine();
                ImGui.Checkbox("持续进行##squirt", ref p.squirtLoop);
                ImGui.SameLine();
                if(ImGui.Button(p.fluidPicking == 1 ? "正在选择…##squirtpick" : "选择位置##squirtpick")) p.fluidPicking = p.fluidPicking == 1 ? 0 : 1;
                UiTheme.Hint("点击自己身上喷出的位置。未选择时使用阴部位置（配置穴）。");
                if(p.mainConfig.SquirtSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##squirtpick")) { p.mainConfig.SquirtSpotSet = false; p.Save(); } }
                FluidSliders("squirt", ref p.mainConfig.SquirtAim, ref p.mainConfig.SquirtAimSide, ref p.mainConfig.SquirtPower);
                // (milk: where and how it comes out)
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("泌乳");
                ImGui.SameLine(96 * s);
                if(ImGui.Button("开始##milk")) p.MilkStart();
                ImGui.SameLine();
                ImGui.Checkbox("持续进行##milk", ref p.milkLoop);
                ImGui.SameLine();
                if(ImGui.Button(p.fluidPicking == 2 ? "正在选择…##milkpick" : "选择位置##milkpick")) p.fluidPicking = p.fluidPicking == 2 ? 0 : 2;
                UiTheme.Hint("点击乳头——另一侧胸部会使用对应位置。未选择时使用两侧乳尖。");
                if(p.mainConfig.MilkSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##milkpick")) { p.mainConfig.MilkSpotSet = false; p.Save(); } }
                FluidSliders("milk", ref p.mainConfig.MilkAim, ref p.mainConfig.MilkAimSide, ref p.mainConfig.MilkPower);
                p.DrawFluidSpots();
                if(p.SquirtBusy || p.MilkBusy) { ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 96 * s); if(ImGui.Button("停止##fluids")) p.FluidStop(); }
                ImGui.TextDisabled("仅在你自己的屏幕上显示。");
            }
            ImGui.Spacing();
            {
                using var _ = UiTheme.Card("dpsdev_clone", dark);
                UiTheme.SectionHeader("测试复制体", dark, FontAwesomeIcon.UserFriends);
                // (a copy of you to aim at - standing, or lying on its back or front)
                if(p.testClone == 0) { if(ImGui.Button("创建我的复制体##cumclone")) p.SpawnTestClone(); }
                else {
                    if(ImGui.Button("重新放到这里##cumclone")) p.PlaceTestClone();
                    ImGui.SameLine();
                    if(ImGui.Button("移除##cumclone")) p.RemoveTestClone();
                }
                var fieldW = MathF.Min(220 * s, MathF.Max(120 * s, UiTheme.InnerAvailWidth - 70 * s));
                UiTheme.Combo("姿势##cumclone", ref p.TestCloneLying, TestCloneLyings, fieldW);
                ImGui.SetNextItemWidth(fieldW);
                if(ImGui.SliderFloat("距离##cumclone", ref p.TestCloneDistance, 0.3f, 2.5f, "%.1f 米")) p.PlaceTestClone();
                ImGui.TextDisabled("仅在你自己的屏幕上显示。射出的液体会落在它和你身上。");
            }
        }
    }
}
