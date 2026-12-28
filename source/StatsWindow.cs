using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using T = GrabbySlappy.Look;

namespace GrabbySlappy;

// Your stats: counted on your own game only, never sent anywhere (but for your Honorific title, if you've one of them) - a card each, given and taken side by side.
internal sealed class StatsWindow(Settings config)
    : ZoomWindow("Slappy & Grabby - 统计###GrabbySlappyStats",
        ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse,
        icon: FontAwesomeIcon.ChartBar,
        defaultSize: new Vector2(360, 500),
        minSize: new Vector2(300, 260)) {
    private static readonly Vector4 FlameOrange = new(1f, 0.6f, 0.12f, 1f);

    internal readonly record struct StatRow(FontAwesomeIcon Icon, string What, Func<Vector4> Colour,
        Func<Settings, int> Given, string GivenLabel, Func<Settings, int> Taken, string TakenLabel);

    internal static readonly StatRow[] sfw = {
        new(FontAwesomeIcon.HandPaper, "拍打", static () => T.Coral, c => c.StatSlapsGiven, "发出", c => c.StatSlapsTaken, "受到"),
        new(FontAwesomeIcon.HandHoldingHeart, "牵手", static () => T.Coral, c => c.StatHandsHeld, "次数", c => -1, string.Empty),
        new(FontAwesomeIcon.Link, "牵引绳", static () => T.Teal, c => c.StatLeashesClipped, "拴上", c => c.StatTimesLeashed, "被拴次数"),
        new(FontAwesomeIcon.Heart, "亲吻", static () => T.Teal, c => c.StatKissesGiven, "发出", c => c.StatKissesTaken, "收到"),
        new(FontAwesomeIcon.Users, "拥抱", static () => T.Coral, c => c.StatHugsGiven, "发出", c => c.StatHugsTaken, "收到"),
        new(FontAwesomeIcon.FistRaised, "打斗", static () => T.Teal, c => c.StatKills, "击败", c => c.StatDeaths, "倒地"),
    };
    internal static readonly StatRow[] nsfw = {
        new(FontAwesomeIcon.Fire, "撞击", static () => T.Amber, c => c.StatImpactsGiven, "发出", c => c.StatImpactsTaken, "受到"),
        new(FontAwesomeIcon.Kiss, "吮吸", static () => T.Amber, c => c.StatSucksGiven, "发出", c => c.StatSucksTaken, "受到"),
        new(FontAwesomeIcon.HandRock, "撸动", static () => T.Amber, c => c.StatStrokesGiven, "发出", c => c.StatStrokesTaken, "收到"),
        new(FontAwesomeIcon.Tshirt, "被脱衣", static () => T.Coral, c => c.StatUndressed, "次数", c => -1, string.Empty),
        new(FontAwesomeIcon.Tint, "射精", static () => UiTheme.Ice, c => c.StatFilled, "被内射", c => c.StatCame, "射出"),
        new(FontAwesomeIcon.Heart, "高潮", static () => UiTheme.Danger, c => c.StatClimaxes, "次数", c => -1, string.Empty),
    };

    private int statTab;   // (0: SFW, 1: NSFW)

    internal void OpenOn(bool adult) {
        statTab = adult && AdultOptions.AdultShown(config) ? 1 : 0;
        ShowPanel();
    }

    protected override void DrawBody() {
        var s = T.Scale;
        var availW = MathF.Max(260f * s, MathF.Floor(UiTheme.InnerAvailWidth));
        var adult = AdultOptions.AdultShown(config);
        if(!adult) statTab = 0;
        else {
            UiTheme.Segments("stats_tabs", new[] { "SFW", "NSFW" }, ref statTab, availW);
            ImGui.Spacing();
        }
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
            var colour = row.Colour();
            var col = idx % cols;
            var r = idx / cols;
            var at = UiTheme.Snap(gridStart + new Vector2(col * (cardW + gap), r * (height + gap)));
            UiTheme.DrawBevelBox(draw, at, at + new Vector2(cardW, height), UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, shadow: true);
            draw.AddRectFilled(at + new Vector2(1f, MathF.Round(6f * s)), at + new Vector2(MathF.Round(4f * s), height - MathF.Round(6f * s)),
                ImGui.GetColorU32(colour), MathF.Round(1.5f * s));
            T.IconText(draw, at + new Vector2(24 * s, height * 0.5f), row.Icon, colour, 1.15f);
            if(row.What == "高潮") T.IconText(draw, at + new Vector2(31 * s, height * 0.5f - 8 * s), FontAwesomeIcon.Fire, FlameOrange, 0.72f);
            draw.AddText(UiTheme.Snap(at + new Vector2(44 * s, (height - lineH) * 0.5f)), ImGui.GetColorU32(UiTheme.TextSoft), row.What);
            void Number(float x, int value, string label) {
                var text = value.ToString("N0");
                var size = ImGui.CalcTextSize(text);
                draw.AddText(UiTheme.Snap(at + new Vector2(x - size.X * 0.5f, 8 * s)), ImGui.GetColorU32(UiTheme.Text), text);
                var labelSize = ImGui.CalcTextSize(label);
                draw.AddText(UiTheme.Snap(at + new Vector2(x - labelSize.X * 0.5f, height - labelSize.Y - 7 * s)), ImGui.GetColorU32(UiTheme.TextMuted), label);
            }
            var given = row.Given(config);
            var taken = row.Taken(config);
            if(taken >= 0) {
                Number(cardW - 115 * s, given, row.GivenLabel);
                Number(cardW - 44 * s, taken, row.TakenLabel);
            } else Number(cardW - 76 * s, given, row.GivenLabel);
        }
        var totalRows = (rows.Length + cols - 1) / cols;
        ImGui.Dummy(new Vector2(availW, totalRows * height + (totalRows - 1) * gap + 6f * s));
        ImGui.TextColored(UiTheme.TextMuted, config.HonorificOn ? "仅在本机统计，你的 Honorific 称号会显示已勾选的项目。"
            : "仅在本机记录，绝不上传至任何服务器。");
    }
}
