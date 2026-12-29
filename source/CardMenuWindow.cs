using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

using static GrabbySlappy.CardTables;

namespace GrabbySlappy;

/// <summary>A card table or a wheel: what it's opened with, and what's to be known before you sit down at one.</summary>
internal sealed class CardMenuWindow(GameParts parts, CardTables cards, TablePeople people) : FitWindow(parts, "牌桌###GrabbySlappyTable") {
    protected override void Body(float width) { if(cards.Games.Cards.Hud.cardOpens) Opening(width); else Joining(width); }

    private void Opening(float width) {
        if(!cards.cardLives.TryGetValue(cards.Games.Cards.Hud.cardAsks, out var live) || cards.CardItem(cards.Games.Cards.Hud.cardAsks) is not { } item || live.Off > CardTables.CardJoins + 1.5f) { cards.Games.Cards.Hud.CardAsksNoMore(); return; } var jack = CardTables.CardKindOf(item.P) == CardKind.Blackjack; var wheel = CardTables.CardKindOf(item.P) == CardKind.Roulette;
        // (somebody's at it: what can be changed without closing it, from the next round on)
        var on = live.Keep is { Game: { Closed: false } its } && (its.Hosted || its.Taken > 0) ? live.Keep : null; var score = on?.Care.Extras.Terms.NoGil ?? config.RpCardPlays == CardTerms.OnlyDares; var gil = score ? CardRules.MostGil : people.Gil(); var name = wheel ? "轮盘" : jack ? "21 点" : "德州扑克";
        Look.PanelHeading(on != null ? $"修改{name}规则" : $"开启{name}牌桌", FontAwesomeIcon.Coins, width);
        if(on != null) Note("改动将在下一局生效。");
        else if(wheel) { var by = Picks("by", new[] { "自动旋转", "手动旋转" }, config.RpWheelHosted ? 1 : 0, width) == 1; if(by != config.RpWheelHosted) { config.RpWheelHosted = by; live.Scene.Anew(); Save(); } Note(by ? "由你为最多五名玩家转动轮盘，并承担庄家底池。" : "轮盘自动旋转，由你为最多五名玩家承担庄家底池。"); }
        else if(!jack) { var by = Picks("by", new[] { "无荷官", "你来发牌" }, config.RpCardHosted ? 1 : 0, width) == 1; if(by != config.RpCardHosted) { config.RpCardHosted = by; live.Scene.Anew(); Save(); } Note(by ? "为最多五名玩家发牌，玩家底牌对你不可见。" : "自动发牌，最多支持六名玩家（包括你）。"); }
        else Note("你担任庄家发牌，最多五名玩家与你对局。");
        if(jack) Blackjack(width);
        ImGui.Spacing();
        var hosted = on?.Game.Hosted ?? (jack || (wheel ? config.RpWheelHosted : config.RpCardHosted));
        long least = Gil("min", "最低带入", config.RpCardMin, 1000, 500_000_000, 1000, width), most = Gil("most", "最高带入", config.RpCardMost, least, CardRules.MostGil, 1000, width, "不限"), bank = config.RpCardBank; var made = CardGame.Make(CardTables.CardKindOf(item.P), hosted, least, most, config.RpCardBig, config.RpCardSecs);
        if(made.Banked && on == null) { var need = CardTables.CardBankLeast(made); bank = Gil("bank", "庄家底池", bank, need, Math.Max(need, gil), 1000, width, CardRules.Short(Math.Min(gil, CardTables.CardBankUsual(made)))); }
        if(least != config.RpCardMin) config.RpCardBig = 0; if(most > 0 && most < least) most = least; if((least, most, bank) != (config.RpCardMin, config.RpCardMost, config.RpCardBank)) { (config.RpCardMin, config.RpCardMost, config.RpCardBank) = (least, most, bank); Save(); }
        var stakes = CardHud.CardStakes(made); var small = made.Banked ? 0 : 3.4f * Em; ImGui.AlignTextToFramePadding(); ImGui.TextUnformatted(stakes); if(!made.Banked) { ImGui.SameLine(ImGui.GetStyle().WindowPadding.X + width - 2 * small - Gap); if(Step("\u00bd", small, made.Big > 40, "盲注减半")) config.RpCardBig = CardRules.Round(made.Big / 2.0); ImGui.SameLine(); if(Step("\u00d72", small, made.Big * 2 <= made.Min / 4, "盲注翻倍")) config.RpCardBig = CardRules.Round(made.Big * 2.0); }
        ImGui.Spacing(); Timer(made, width); Pace(hosted, width); ImGui.Spacing(); PlaysFor(on, width); ImGui.Spacing();
        if(score) Look.ExpressionNotice(width, "无金币局", "筹码仅用于计分，不会产生任何债务。旧版本客户端不会显示大冒险内容。"); else Look.ExpressionNotice(width, "手动结算", "请通过游戏内交易自行结算输赢，插件不会转移任何金币。旧版本客户端可能会显示你的金币余额。");
        if(on != null) {
            var poor = made.Banked && on.Game.Bank < CardTables.CardBankLeast(made); if(poor) Bad($"当前规则下庄家底池至少需要 {CardRules.Short(CardTables.CardBankLeast(made))}。");
            if(Button("保存规则", FontAwesomeIcon.Check, width, Look.Teal, !poor)) { on.Wants(CardTerms.Of(config, on.Care.Extras.Terms)); cards.Games.Cards.Hud.CardAsksNoMore(); }
        } else if(Button("开桌", FontAwesomeIcon.Check, width, Look.Teal)) { cards.CardOpen(cards.Games.Cards.Hud.cardAsks); if(live.Keep is { Game.Closed: false }) cards.Games.Cards.Hud.CardAsksNoMore(); }
        static bool Step(string says, float wide, bool can, string tip) { ImGui.BeginDisabled(!can); var hit = Look.ActionButton("##" + says, null, says, new Vector2(wide, ImGui.GetFrameHeight()), false, Look.PanelAccent, Look.PanelSelection); Look.PanelOutline(false); ImGui.EndDisabled(); if(ImGui.IsItemHovered()) PluginTip.Text(tip); return hit && can; }
    }
    /// <summary>Its rules that aren't the same everywhere.</summary>
    private void Blackjack(float width) {
        var had = (config.RpJackSplit, config.RpJackCharlie, config.RpJackSurrender, config.RpJackInsure); var rest = Label("分牌", width); config.RpJackSplit = Picks("split", new[] { "同点数", "仅对子", "禁止" }, Math.Clamp(config.RpJackSplit, 0, 2), rest); int[] cards = [0, 5, 6, 7]; rest = Label("五小龙", width); config.RpJackCharlie = cards[Picks("charlie", new[] { "关", "5 张", "6 张", "7 张" }, Math.Max(0, Array.IndexOf(cards, config.RpJackCharlie)), rest)];
        Note((config.RpJackSplit switch { 1 => "仅相同牌面（如两张 K）可以分牌。", 2 => "禁止分牌。", _ => "相同点数即可分牌（包括 K 和 10）。" }) + (config.RpJackCharlie > 0 ? $" 拿到 {config.RpJackCharlie} 张牌且未爆牌时直接获胜。" : ""));
        UiToggle("投降", ref config.RpJackSurrender); if(ImGui.IsItemHovered()) PluginTip.Text("拿到前两张牌时可选择投降并返还一半下注。旧版本玩家不会看到此按钮。");
        UiToggle("保险", ref config.RpJackInsure); if(ImGui.IsItemHovered()) PluginTip.Text("庄家明牌为 A 时，玩家可额外下注一半本金买保险；若庄家拿到黑杰克则按 2 比 1 赔付。旧版本玩家不会收到此提示。");
        if(had != (config.RpJackSplit, config.RpJackCharlie, config.RpJackSurrender, config.RpJackInsure)) Save();
    }
    /// <summary>How quickly it goes on between two hands.</summary>
    private void Pace(bool hosted, float width) {
        string[] names = hosted ? ["标准", "悠闲", "由你控制"] : ["标准", "悠闲"]; var rest = Label("节奏", width); var pace = Picks("pace", names, Math.Clamp(config.RpCardPace, 0, names.Length - 1), rest); if(pace != Math.Clamp(config.RpCardPace, 0, names.Length - 1)) { config.RpCardPace = pace; Save(); }
        if(pace > 0) Note(pace == 1 ? "每手之间留出更多聊天时间。" : "必须由你点击才会继续。");
    }
    /// <summary>For gil, for dares, or both - and the dares.</summary>
    private void PlaysFor(CardKeeper? on, float width) {
        // (gil that's been won already isn't dropped, nor owed all of a sudden: that part stays as it was opened)
        var rest = Label("彩头", width); if(on?.Care.Extras.Terms.NoGil == true) { ImGui.AlignTextToFramePadding(); ImGui.TextUnformatted("大冒险"); }
        else { int[] which = on != null ? [CardTerms.ForGil, CardTerms.Both] : [CardTerms.ForGil, CardTerms.OnlyDares, CardTerms.Both]; var plays = which[Picks("plays", which.Select(w => w switch { CardTerms.ForGil => "金币", CardTerms.OnlyDares => "大冒险", _ => "两者都要" }).ToArray(), Math.Max(0, Array.IndexOf(which, config.RpCardPlays)), rest)]; if(plays != config.RpCardPlays && !(on != null && config.RpCardPlays == CardTerms.OnlyDares && plays == CardTerms.ForGil)) { config.RpCardPlays = plays; Save(); } if(plays == CardTerms.ForGil) return; }
        Note("每局结束后，输得最多的人会抽中其中一项。入座前所有人都能查看列表，且任何人都可以拒绝执行。"); var dares = CardTerms.Dares(config); var cut = -1;
        for(var i = 0; i < dares.Count; i++) {
            ImGui.PushID(i); var side = ImGui.GetFrameHeight(); ImGui.SetNextItemWidth(width - side - Gap); var one = dares[i]; if(ImGui.InputText("##dare", ref one, TableTerms.DareLong)) dares[i] = one; if(ImGui.IsItemDeactivatedAfterEdit()) Save();
            ImGui.SameLine(); if(Button("##cut", FontAwesomeIcon.Times, side, Look.Coral, hint: "移除")) cut = i; ImGui.PopID();
        }
        if(cut >= 0) { dares.RemoveAt(cut); Save(); } if(dares.Count < TableTerms.DaresMost && Button("添加大冒险", FontAwesomeIcon.Plus, width, Look.Teal)) { dares.Add(string.Empty); Save(); } if(TableTerms.Fit(dares).Length == 0) Bad("请至少填写一项大冒险。");
    }
    /// <summary>How long everybody gets: five seconds a step, and one step past the most of it there's no limit.</summary>
    private void Timer(CardGame made, float width) {
        const int step = 5, none = CardGame.MostSeconds / step + 1; var at = made.Timed ? made.Secs / step : none; var rest = Label(TimerFor(made.Kind), width); ImGui.SetNextItemWidth(rest);
        if(ImGui.SliderInt("##secs", ref at, CardGame.LeastSeconds / step, none, Lasts(made.Timed, made.Secs), ImGuiSliderFlags.NoInput)) { config.RpCardSecs = at >= none ? CardGame.NoLimit : at * step; Save(); }
        if(!made.Timed) Note(made.Banked && made.Hosted ? "不设倒计时，可随时跳过不在场的玩家。" : "不设倒计时，挂机玩家会自动跳过直到回来。");
    }
    private static string TimerFor(CardKind kind) => kind == CardKind.Roulette ? "下注时间" : "思考限时";
    private static string Lasts(bool timed, int secs) => timed ? $"{secs} 秒" : "不限时";

    private void Joining(float width) {
        if(!cards.cardLives.TryGetValue(cards.Games.Cards.Hud.cardAsks, out var live) || live.Game is not { Closed: false } g || live.Off > CardTables.CardJoins + 1.5f || cards.cardMine.Length > 0) { cards.Games.Cards.Hud.CardAsksNoMore(); return; } var gil = cards.CardPurse(live); var fit = CardTable.FitAt(live.Size, SelfActor() is { } me ? cards.Games.Cards.Bodies.CardBodyOf(me.Address) : CardTable.Body.Usual, g.Kind, false);
        Look.PanelHeading(g.Kind == CardKind.Roulette ? "加入轮盘" : g.Kind == CardKind.Blackjack ? "加入 21 点" : "加入德州扑克", FontAwesomeIcon.Coins, width);
        var host = g.Hosted || g.Banked ? people.Named(g.Host) : "";
        ImGui.TextUnformatted(CardHud.CardStakes(g));
        Note($"{g.Seats.Length - g.Room}/{g.Seats.Length} 个座位已入座" + (host.Length == 0 ? " \u00b7 自动发牌" :
            g.Kind == CardKind.Roulette ? $" \u00b7 庄家：{host}" : $" \u00b7 荷官：{host}"));
        if(g.Kind == CardKind.Blackjack) Note(CardPanel.CardHouse(g, live.Care?.Extras.Terms));
        Note(TimerFor(g.Kind) + "：" + Lasts(g.Timed, g.Secs));
        ImGui.Spacing();
        var by = live.Care?.Extras.Terms; if(by is { ForDares: true, Dares.Length: > 0 }) { Look.PanelHeading(by.NoGil ? "大冒险玩法" : "金币与大冒险玩法", FontAwesomeIcon.Heart, width); foreach(var dare in by.Dares) Note("\u2022 " + dare); Note("每局输得最多的人会抽中其中一项，你随时可以拒绝执行。"); ImGui.Spacing(); }
        if(by?.NoGil == true) Look.ExpressionNotice(width, "无金币局", "筹码仅用于计分，不会产生任何债务。"); else Look.ExpressionNotice(width, "手动结算", "请仅与信任的玩家游玩，赛后通过游戏内交易自行结算。你的金币余额会发送给牌桌，旧版本客户端可能可见。"); ImGui.Spacing();
        long most = Math.Min(gil, g.Most > 0 ? g.Most : CardRules.MostGil); var can = most >= g.Min && fit.Sits; if(cards.Games.Cards.Hud.cardMoney <= 0) cards.Games.Cards.Hud.CardBrings(Math.Clamp(g.Min * (g.Most > 0 && g.Most < g.Min * 2 ? 1 : 2), g.Min, Math.Max(g.Min, most)));
        if(!fit.Sits) Bad(CardTables.CardTooBig(fit, false)); else if(!can) Bad($"至少需要 {CardRules.Full(g.Min)} 金币才能入座。");
        else { cards.Games.Cards.Hud.CardBrings(Math.Clamp(Gil("money", "带入筹码", cards.Games.Cards.Hud.cardMoney, g.Min, most, g.Small, width), g.Min, most)); Note("最低 " + CardRules.Short(g.Min) + (g.Most > 0 ? "，最高 " + CardRules.Short(g.Most) : string.Empty) + "。" + (fit.How == CardTable.How.Cushion ? " 你的身高较高，将会坐在地板垫子上。" : string.Empty)); }
        ImGui.Spacing(); var third = (width - Gap) * .36f; if(Button("暂不加入", FontAwesomeIcon.Times, third, Look.Coral)) cards.Games.Cards.Hud.CardAsksNoMore(); ImGui.SameLine(); if(Button("入座", FontAwesomeIcon.Check, width - Gap - third, Look.Teal, can)) { var key = cards.Games.Cards.Hud.cardAsks; cards.Games.Cards.Hud.CardAsksNoMore(); cards.CardJoin(key, cards.Games.Cards.Hud.cardPlace, cards.Games.Cards.Hud.cardMoney); }
    }
}
