using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using T = GrabbySlappy.Plugin.SettingsWindow;

namespace GrabbySlappy;

// Your stats: counted on your own game only, never sent anywhere - a card each, given and taken side by side.
public sealed partial class Plugin {
    internal PanelWindow statsWindow = null!;

    private sealed class StatsWindow : ZoomWindow {

        public StatsWindow(Plugin plugin) : base(plugin, "Slappy & Grabby - 统计###GrabbySlappyStats",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse,
            icon: FontAwesomeIcon.ChartBar,
            defaultSize: new Vector2(360, 500),
            minSize: new Vector2(300, 260)) {
        }

        private int statTab;   // (0: the SFW ones, 1: the NSFW ones)

        protected override void DrawBody() {
            var config = plugin.config;
            var s = T.Scale;
            var sfw = new (FontAwesomeIcon Icon, string What, Vector4 Colour, int Given, string GivenLabel, int Taken, string TakenLabel)[] {
                (FontAwesomeIcon.HandPaper, "拍打", T.Coral, config.StatSlapsGiven, "发出", config.StatSlapsTaken, "受到"),
                (FontAwesomeIcon.HandHoldingHeart, "牵手", T.Coral, config.StatHandsHeld, "次数", -1, string.Empty),
                (FontAwesomeIcon.Link, "牵引绳", T.Teal, config.StatLeashesClipped, "拴上", config.StatTimesLeashed, "被拴次数"),
                (FontAwesomeIcon.Heart, "亲吻", T.Teal, config.StatKissesGiven, "发出", config.StatKissesTaken, "收到"),
                (FontAwesomeIcon.Users, "拥抱", T.Coral, config.StatHugsGiven, "发出", config.StatHugsTaken, "收到"),
                (FontAwesomeIcon.FistRaised, "打斗", T.Teal, config.StatKills, "击败", config.StatDeaths, "倒地"),
            };
            var nsfw = new (FontAwesomeIcon Icon, string What, Vector4 Colour, int Given, string GivenLabel, int Taken, string TakenLabel)[] {
                (FontAwesomeIcon.Fire, "撞击", T.Amber, config.StatImpactsGiven, "发出", config.StatImpactsTaken, "受到"),
                (FontAwesomeIcon.Kiss, "吮吸", T.Amber, config.StatSucksGiven, "发出", config.StatSucksTaken, "受到"),
                (FontAwesomeIcon.HandRock, "撸动", T.Amber, config.StatStrokesGiven, "发出", config.StatStrokesTaken, "收到"),
                (FontAwesomeIcon.Tshirt, "被脱衣", T.Coral, config.StatUndressed, "次数", -1, string.Empty),
                (FontAwesomeIcon.Tint, "射精", T.White, config.StatFilled, "被内射", config.StatCame, "射出"),
                (FontAwesomeIcon.Heart, "高潮", UiTheme.Danger, config.StatClimaxes, "次数", -1, string.Empty),
            };
            var availW = MathF.Max(260f * s, MathF.Floor(UiTheme.InnerAvailWidth));
            UiTheme.Segments("stats_tabs", new[] { "SFW", "NSFW" }, ref statTab, availW);
            ImGui.Spacing();
            var rows = statTab == 0 ? sfw : nsfw;
            var gap = MathF.Round(7f * s);
            var cols = availW >= 580f * s ? 2 : 1;
            var cardW = MathF.Floor((availW - gap * (cols - 1)) / cols);
            var height = MathF.Round(52f * s);
            var draw = ImGui.GetWindowDrawList();
            var gridStart = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var lineH = ImGui.GetTextLineHeight();

            for(var idx = 0; idx < rows.Length; idx++) {
                var row = rows[idx];
                var col = idx % cols;
                var r = idx / cols;
                var at = UiTheme.Snap(gridStart + new Vector2(col * (cardW + gap), r * (height + gap)));
                UiTheme.DrawBevelBox(draw, at, at + new Vector2(cardW, height), T.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, shadow: true);
                draw.AddRectFilled(at + new Vector2(1f, MathF.Round(6f * s)), at + new Vector2(MathF.Round(4f * s), height - MathF.Round(6f * s)),
                    ImGui.GetColorU32(row.Colour), MathF.Round(1.5f * s));
                T.IconText(draw, at + new Vector2(24 * s, height * 0.5f), row.Icon, row.Colour, 1.15f);
                draw.AddText(UiTheme.Snap(at + new Vector2(44 * s, (height - lineH) * 0.5f)), ImGui.GetColorU32(T.Soft), row.What);
                void Number(float x, int value, string label) {
                    var text = value.ToString("N0");
                    var size = ImGui.CalcTextSize(text);
                    draw.AddText(UiTheme.Snap(at + new Vector2(x - size.X * 0.5f, 8 * s)), ImGui.GetColorU32(T.White), text);
                    var labelSize = ImGui.CalcTextSize(label);
                    draw.AddText(UiTheme.Snap(at + new Vector2(x - labelSize.X * 0.5f, height - labelSize.Y - 7 * s)), ImGui.GetColorU32(T.Muted), label);
                }
                if(row.Taken >= 0) {
                    Number(cardW - 115 * s, row.Given, row.GivenLabel);
                    Number(cardW - 44 * s, row.Taken, row.TakenLabel);
                } else Number(cardW - 76 * s, row.Given, row.GivenLabel);
            }
            var totalRows = (rows.Length + cols - 1) / cols;
            ImGui.Dummy(new Vector2(availW, totalRows * height + (totalRows - 1) * gap + 6f * s));
            ImGui.TextColored(T.Muted, plugin.mainConfig.HonorificOn ? "仅在本机统计，你的 Honorific 称号会显示已勾选的项目。"
                : "仅在本机统计，不会发送到任何地方。");
        }
    }
}
