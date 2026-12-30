using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

using static GrabbySlappy.PoolTables;

namespace GrabbySlappy;

/// <summary>The Games window: everything there is to play, a picture of each, lit up while yours is out.</summary>
internal sealed class GamesWindow(GameParts parts, PoolTables pool) : FitWindow(parts, "小游戏###GrabbySlappyGames") {
    internal static readonly (string Title, FontAwesomeIcon Icon, (string Id, string Name, string Says)[] Games)[] GameList = {
        ("赛车", FontAwesomeIcon.FlagCheckered, new[] { ("rp_race_mountain", "弹珠峡谷", "最多 8 人同场，缩小坐进弹珠台内的迷你卡丁车竞速。") }),
        ("桌上游戏", FontAwesomeIcon.Chair, new[] { ("rp_pooltable", "台球桌", "2 人或 4 人 8 球台球。"), ("rp_cardtable", "德州扑克", "2 至 6 人，金币输赢由玩家自行结算。"), (RpJack, "21 点", "与当前庄家对局。"), ("rp_roulette", "轮盘", "最多 5 名玩家与庄家对局。"), ("rp_chess", "国际象棋", "双人对弈。"), (RpCheckers, "跳棋", "双人对弈。") }),
        ("球类与飞镖", FontAwesomeIcon.BasketballBall, new[] { ("rp_hoop", "篮筐", "摆好篮筐，再拿一颗篮球即可投篮。"), ("rp_basketball", "篮球", "拿在手里可投篮或运球。"), ("rp_volleyball", "排球", "拿在手里即可传球或投掷。"), ("rp_dartboard", "飞镖靶", "靠墙摆好，再拿飞镖即可投掷。"), ("rp_dart", "飞镖", "拿在手里瞄准投掷。") }),
    };
    /// <summary>Yours of that sort, if it's out.</summary>
    private RpItem? GameOut(string id) { var (type, pose) = RpOfMenu(id); if(id is "rp_chess" or RpCheckers && config.RpBoardGame != (id == RpCheckers ? 1 : 0)) return null; foreach(var i in its.Props.All) if(i.From.Length == 0 && !i.Going && !i.Test && i.P.Type == type && (type != "rp_cardtable" || i.P.Pose == pose)) return i; return null; }
    internal static bool RpIsGame(string type) { foreach(var g in RpGroups) if(g.Title == RpGamesGroup) foreach(var (id, _) in g.Props) if(id == type) return true; return false; }
    internal static string GamePicture(string id) => id[3..];
    private void GamePress(string id) {
        its.Doings.Say(string.Empty); if(SelfActor() is not { } me) return; if(its.Pack.StandsUp(id)) { if(!its.Balls.RpTooSoon() && !its.Wishes.Later(PropWishes.Ground, RpOfMenu(id).Type, () => its.Balls.RpSetUp(id))) its.Balls.RpSetUp(id); return; }
        if(its.Props.Held(me.Address, 1) is { } had && had.P.Type == id || its.Props.Held(me.Address, 0) is { } left && left.P.Type == id) { if(GameOut(id) is { } mine) its.Props.Remove(mine.P.Id); return; } var hand = its.Doings.FreeHand(me.Address, 1) ? 1 : its.Doings.FreeHand(me.Address, 0) ? 0 : -1; if(hand < 0) { its.Doings.Say("双手已满。"); return; } if(!its.Wishes.Later(hand, id, () => { if(SelfActor() is { } now) its.Doings.Equip(now.Address, hand, id, 1); })) its.Doings.Equip(me.Address, hand, id, 1);
    }

    public override void OnOpen() => its.Pack.Ready();

    protected override void Body(float width) {
        if(!config.Enabled) { ImGui.TextDisabled("开启 Slappy 后即可游玩。"); return; }
        if(!its.Pack.Ready()) { ImGui.TextDisabled(its.Pack.Problem.Length > 0 ? "小游戏资源加载失败，请查看 /xllog。" : "正在准备小游戏资源……"); return; }
        FetchMarks.Strip(its.Pack.Fetch, width); var em = ImGui.GetFontSize(); var gap = ImGui.GetStyle().ItemSpacing.X; const int across = 3; var one = new Vector2(MathF.Floor((width - gap * (across - 1)) / across), MathF.Round(6.1f * em));
        foreach(var (title, icon, games) in GameList) {
            Look.PanelHeading(title, icon, width); var n = 0;
            foreach(var (id, name, says) in games) { if(n++ % across != 0) ImGui.SameLine(); var mine = GameOut(id); if((games.Length == 1 ? Wide(id, name, says, new(width, MathF.Round(5.2f * em)), mine != null, GamePicture(id)) : Tile(id, name, one, mine != null, GamePicture(id))) && !its.QuickBar.Dragging) GamePress(id); if(mine == null) FetchMarks.Mark(its.Pack, RpOfMenu(id).Type); its.QuickBar.DragFrom("prop:" + id); if(mine != null && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { if(its.Props.Games.HeldFast(mine)) its.Doings.Say(pool.PoolPlayed(mine) ? "你的桌子上正在进行游戏。" : "该物品位置已锁定。"); else its.Props.Remove(mine.P.Id); } if(!ImGui.IsItemHovered()) continue; var stands = its.Pack.StandsUp(id); if(mine == null) PluginTip.Show(name, says, (stands ? "摆放" : "拿取", "左键")); else if(stands) PluginTip.Show(name, says, ("摆到身前", "左键"), ("收起", "右键")); else PluginTip.Show(name, says, ("收起", "右键")); }
            ImGui.Spacing();
        }
        Look.PanelHeading("打斗", FontAwesomeIcon.FistRaised, width); if(Look.ToolButton(its.Fight.On ? "正在打斗中" : "向目标发起打斗", FontAwesomeIcon.FistRaised, width, Look.Teal, hint: its.Fight.On ? "向当前目标发起邀请。输入 /slappy fight leave 可退出。" : "请先选中一位配对玩家，对方同意后开打。（/slappy fight）", high: MathF.Round(2.4f * em))) its.Fight.FightCommand(string.Empty); Look.PanelOutline(its.Fight.On);
        ImGui.Spacing(); var hides = config.RpGameHidesHud; if(UiToggle("游玩时隐藏游戏界面栏", ref hides)) { config.RpGameHidesHud = hides; Save(); } if(ImGui.IsItemHovered()) PluginTip.Text("开卡丁车或在桌边游玩时隐藏血条、目标、热键栏等游戏界面，聊天框始终保留。");
        var keys = config.RpKeysHidden is not { Count: > 0 }; if(UiToggle("游玩时显示操作提示", ref keys)) { config.RpKeysHidden = keys ? null : [.. GamePanels.AllControls]; Save(); } if(ImGui.IsItemHovered()) PluginTip.Text("在屏幕上显示按键说明小面板。各小游戏可点右上角 × 单独隐藏，并可在对应菜单中重新开启。");
        var line = ImGui.GetCursorPosY(); if(its.Doings.Said.Length > 0) { ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled)); ImGui.TextWrapped(its.Doings.Said); ImGui.PopStyleColor(); } ImGui.SetCursorPosY(line + 2 * ImGui.GetTextLineHeightWithSpacing()); ImGui.Dummy(Vector2.Zero);   // (room for two lines, said or not)

    }
    private static void Back(ImDrawListPtr draw, Vector2 at, Vector2 size, bool lit, bool over) {
        var bg = lit
            ? (over ? UiTheme.Mix(UiTheme.AccentSoft, UiTheme.Accent, 0.14f) : UiTheme.AccentSoft)
            : over ? UiTheme.TileHover : UiTheme.CardBg;
        var border = lit || over ? UiTheme.BorderActive : UiTheme.BorderSubtle;
        UiTheme.DrawBevelBox(draw, at, at + size, bg, border, UiTheme.CardRounding, pressed: ImGui.IsItemActive(), shadow: true, borderWidth: lit ? 1.5f : 1f, hovered: over);
    }
    /// <summary>The only one of its sort: as wide as the window, its picture on the left, its name and what it is beside that.</summary>
    private static bool Wide(string id, string name, string says, Vector2 size, bool lit, string picture) {
        var at = ImGui.GetCursorScreenPos(); var pressed = ImGui.InvisibleButton("##game" + id, size); var over = ImGui.IsItemHovered(); var draw = ImGui.GetWindowDrawList(); var em = ImGui.GetFontSize(); Back(draw, at, size, lit, over);
        var side = size.Y * .90f; var low = at + new Vector2(.8f * em, (size.Y - side) / 2); draw.AddImage(BubblePicture(picture, side), low, low + new Vector2(side)); var x = low.X + side + .9f * em; var room = at.X + size.X - .8f * em - x; var tall = ImGui.CalcTextSize(says, false, room).Y; var y = MathF.Round(at.Y + (size.Y - tall - 1.45f * em) / 2);
        draw.AddText(new Vector2(x, y), ImGui.GetColorU32(lit ? UiTheme.Highlight : UiTheme.Text), name); draw.AddText(ImGui.GetFont(), em, new Vector2(x, y + 1.45f * em), ImGui.GetColorU32(UiTheme.TextMuted), says, room); return pressed;
    }
    /// <summary>A picture with its name under it; lit while it's out.</summary>
    private static bool Tile(string id, string name, Vector2 size, bool lit, string picture) {
        var at = ImGui.GetCursorScreenPos(); var pressed = ImGui.InvisibleButton("##game" + id, size); var over = ImGui.IsItemHovered(); var draw = ImGui.GetWindowDrawList(); var em = ImGui.GetFontSize(); Back(draw, at, size, lit, over);
        var high = size.Y - 1.75f * em; var side = MathF.Min(high, size.X) * .94f; var mid = at + new Vector2(size.X / 2, high / 2 + .10f * em); draw.AddImage(BubblePicture(picture, side), mid - new Vector2(side / 2), mid + new Vector2(side / 2));
        var text = ImGui.CalcTextSize(name); draw.AddText(new Vector2(MathF.Round(at.X + (size.X - text.X) / 2), MathF.Round(at.Y + size.Y - 1.45f * em)), ImGui.GetColorU32(lit ? UiTheme.Highlight : UiTheme.Text), name); return pressed;
    }
}
