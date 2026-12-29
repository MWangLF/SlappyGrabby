using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

using static GrabbySlappy.BoardTables;

namespace GrabbySlappy;

/// <summary>A board before it's played on: which game, by what rules, the clock, what for.</summary>
internal sealed class BoardMenuWindow(GameParts parts, BoardTables boards) : FitWindow(parts, "棋盘###GrabbySlappyBoard") {
    private static readonly int[] Clocks = { 0, 3, 5, 10, 15, 30 }, Plus = { 0, 2, 5, 10 };
    protected override void Body(float width) {
        if(!boards.boardLives.TryGetValue(boards.Games.Boards.Hud.boardAsks, out var live) || live.Keep is not { } keep || keep.Game.On || live.Off > BoardTables.BoardJoins * 3) { boards.Games.Boards.Hud.BoardAsksNoMore(); return; } var was = (config.RpBoardGame, config.RpBoardRules, config.RpBoardMinutes, config.RpBoardPlus, config.RpBoardStake, config.RpBoardMustTake);
        Look.PanelHeading("棋类选择", FontAwesomeIcon.Chess, width); config.RpBoardGame = Picks("game", new[] { "国际象棋", "跳棋" }, config.RpBoardGame == 1 ? 1 : 0, width);
        if(config.RpBoardGame == 1) { var now = config.RpBoardRules switch { 0 => 0, Checkers.Long => 1, _ => 2 }; var next = Picks("rules", new[] { "美式跳棋", "长王跳棋", "俄式跳棋" }, now, width); if(next != now) config.RpBoardRules = next switch { 0 => 0, 1 => Checkers.Long, _ => Checkers.Long | Checkers.Back }; Note(next switch { 0 => "王棋每次沿任意斜向移动一格。", 1 => "王棋可沿斜向移动任意格数。", _ => "王棋可沿斜向移动任意格数，普通棋子也可向后吃子。" } + " " + (config.RpBoardMustTake ? "有子可吃时必须吃子。" : "不强制吃子。")); var must = config.RpBoardMustTake; if(UiToggle("有子可吃时必须吃子", ref must)) config.RpBoardMustTake = must; }
        Look.PanelHeading("计时", FontAwesomeIcon.Clock, width); config.RpBoardMinutes = Clocks[Picks("clock", new[] { "不限时", "3", "5", "10", "15", "30" }, Math.Max(0, Array.IndexOf(Clocks, config.RpBoardMinutes)), width)];
        if(config.RpBoardMinutes > 0) { var rest = Label("每步加时", width); config.RpBoardPlus = Plus[Picks("plus", new[] { "0 秒", "2 秒", "5 秒", "10 秒" }, Math.Max(0, Array.IndexOf(Plus, config.RpBoardPlus)), rest)]; } else Note("不限时，慢慢思考。");
        Look.PanelHeading("彩头", FontAwesomeIcon.Coins, width); config.RpBoardStake = Gil("stake", "彩头金额", config.RpBoardStake, 1000, CardRules.MostGil, 1000, width, "无"); if(config.RpBoardStake > 0) { Look.ExpressionNotice(width, "基于互信结算", "插件仅记录输赢账目，不会转移任何金币，请赛后自行交易结算。"); if(Button("纯娱乐对局", FontAwesomeIcon.Smile, width, Look.PanelAccent)) config.RpBoardStake = 0; } else Note("纯娱乐模式。只要双方还在桌边，就会持续记录胜负与和局数。");
        if(was != (config.RpBoardGame, config.RpBoardRules, config.RpBoardMinutes, config.RpBoardPlus, config.RpBoardStake, config.RpBoardMustTake)) { boards.BoardSet(live); Save(); } ImGui.Spacing(); if(Button("完成", FontAwesomeIcon.Check, width, Look.Teal)) boards.Games.Boards.Hud.BoardAsksNoMore();
    }
}
