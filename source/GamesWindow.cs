using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

using static GrabbySlappy.CardTables;

using static GrabbySlappy.BoardTables;

using static GrabbySlappy.PoolTables;

using static GrabbySlappy.Races;

namespace GrabbySlappy;

// The Games window: everything there is to play, a picture of each. One you've put up is lit up here till it's put away. (What each does: its own files. They're props all the same, for whatever else asks.)
internal sealed partial class GameHub {
    private GamesWindow gamesWindow = null!;
    internal static readonly (string Title, FontAwesomeIcon Icon, (string Id, string Name, string Says)[] Games)[] GameList = {
        ("赛车", FontAwesomeIcon.FlagCheckered, new[] { ("rp_race_mountain", "弹珠峡谷", "最多 8 人驾驶迷你卡丁车在弹珠台赛道中竞速。") }),
        ("桌面游戏", FontAwesomeIcon.Chair, new[] { ("rp_pooltable", "台球桌", "2 人或 4 人黑八台球。"), ("rp_cardtable", "德州扑克", "2 至 6 人，输赢金币由玩家自行结算。"), (RpJack, "21 点", "与庄家对决。"), ("rp_roulette", "轮盘", "最多 5 人对抗庄家。"), ("rp_chess", "国际象棋", "1 对 1 对弈。"), (RpCheckers, "跳棋", "1 对 1 对弈。") }),
        ("球类与飞镖", FontAwesomeIcon.BasketballBall, new[] { ("rp_hoop", "篮筐", "摆好篮筐，再拿一个篮球即可投篮。"), ("rp_basketball", "篮球", "拿在手里可投掷或运球。"), ("rp_volleyball", "排球", "拿在手里可传球与投掷。"), ("rp_dartboard", "飞镖靶", "摆在墙边，再拿飞镖即可投掷。"), ("rp_dart", "飞镖", "拿在手里瞄准并投掷。") }),
    };
    /// <summary>Yours of that sort, if it's out.</summary>
    private RpItem? GameOut(string id) { var (type, pose) = RpOfMenu(id); if(id is "rp_chess" or RpCheckers && config.RpBoardGame != (id == RpCheckers ? 1 : 0)) return null; foreach(var i in props.All) if(i.From.Length == 0 && !i.Going && !i.Test && i.P.Type == type && (type != "rp_cardtable" || i.P.Pose == pose)) return i; return null; }
    /// <summary>One of them's out, or there's a fight on.</summary>
    internal bool GamesAny { get { if(its.Fight.On) return true; foreach(var i in props.All) if(i.From.Length == 0 && !i.Going && !i.Test && RpIsGame(i.P.Type)) return true; return false; } }
    internal static bool RpIsGame(string type) { foreach(var g in RpGroups) if(g.Title == RpGamesGroup) foreach(var (id, _) in g.Props) if(id == type) return true; return false; }
    /// <summary>Whose keys those are (GamePanels.AllControls), by what it's played on.</summary>
    internal static string KeysOf(Prop p) => p.Rig.Kind switch { "race" => "racehelp", "pool" => "poolhelp", "hoop" => "ballhelp", "dartboard" => "darthelp", "board" => p.Pose == 1 ? "checkershelp" : "chesshelp", _ => CardKindOf(p) switch { CardKind.Roulette => "roulettehelp", CardKind.Blackjack => "blackjackhelp", _ => "pokerhelp" } };
    internal static string GamePicture(string id) => id[3..];
    private void GamePress(string id) {
        its.Doings.Say(string.Empty); if(SelfActor() is not { } me) return; if(its.Pack.StandsUp(id)) { if(!its.Balls.RpTooSoon()) its.Balls.RpSetUp(id); return; }
        if(props.Held(me.Address, 1) is { } had && had.P.Type == id || props.Held(me.Address, 0) is { } left && left.P.Type == id) { if(GameOut(id) is { } mine) props.Remove(mine.P.Id); return; } var hand = its.Doings.FreeHand(me.Address, 1) ? 1 : its.Doings.FreeHand(me.Address, 0) ? 0 : -1; if(hand < 0) { its.Doings.Say("两只手都满了。"); return; } its.Doings.Equip(me.Address, hand, id, 1);
    }

    internal sealed class GamesWindow : FitWindow {
        private readonly GameHub plugin; public GamesWindow(GameHub hub) : base("小游戏###GrabbySlappyGames") { plugin = hub; }
        public override void OnOpen() => plugin.its.Pack.Ready();

        protected override void Body(float width) {
            var p = plugin; if(!p.config.Enabled) { ImGui.TextDisabled("请先启用 Slappy 插件后再游玩。"); return; }
            if(!p.its.Pack.Ready()) { ImGui.TextDisabled(p.its.Pack.Problem.Length > 0 ? "小游戏资源加载失败，请查看 /xllog。" : "正在准备小游戏……"); return; }
            var em = ImGui.GetFontSize(); var gap = ImGui.GetStyle().ItemSpacing.X; const int across = 3; var one = new Vector2(MathF.Floor((width - gap * (across - 1)) / across), MathF.Round(6.1f * em));
            foreach(var (title, icon, games) in GameList) {
                Look.PanelHeading(title, icon, width); var n = 0;
                foreach(var (id, name, says) in games) { if(n++ % across != 0) ImGui.SameLine(); var mine = p.GameOut(id); if((games.Length == 1 ? Wide(id, name, says, new(width, MathF.Round(5.2f * em)), mine != null, GamePicture(id)) : Tile(id, name, one, mine != null, GamePicture(id))) && !p.its.QuickBar.Dragging) p.GamePress(id); p.its.QuickBar.DragFrom("prop:" + id); if(mine != null && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { if(p.props.Games.HeldFast(mine)) p.its.Doings.Say(p.Pool.PoolPlayed(mine) ? "你的桌子上正有游戏在进行。" : "你的道具已锁定位置。"); else p.props.Remove(mine.P.Id); } if(!ImGui.IsItemHovered()) continue; var stands = p.its.Pack.StandsUp(id); if(mine == null) PluginTip.Show(name, says, (stands ? "摆放" : "拿在手里", "左键")); else if(stands) PluginTip.Show(name, says, ("移到身前", "左键"), ("收起", "右键")); else PluginTip.Show(name, says, ("收起", "右键")); }
                ImGui.Spacing();
            }
            Look.PanelHeading("打斗", FontAwesomeIcon.FistRaised, width); if(Look.ToolButton(p.its.Fight.On ? "你正在打斗中" : "与目标打斗", FontAwesomeIcon.FistRaised, width, Look.Teal, hint: p.its.Fight.On ? "邀请当前目标加入打斗。输入 /slappy fight leave 退出。" : "请先选中一位配对玩家，系统会向对方发送请求。（/slappy fight）", high: MathF.Round(2.4f * em))) p.its.Fight.FightCommand(string.Empty); Look.PanelOutline(p.its.Fight.On);
            ImGui.Spacing(); var hides = p.config.RpGameHidesHud; if(UiToggle("游玩小游戏时隐藏游戏界面栏", ref hides)) { p.config.RpGameHidesHud = hides; p.Save(); } if(ImGui.IsItemHovered()) PluginTip.Text("在卡丁车中或牌桌/棋桌旁游玩时自动隐藏血条、目标栏、热键栏等界面（不会隐藏聊天框）。");
            var keys = p.config.RpKeysHidden is not { Count: > 0 }; if(UiToggle("在小游戏中显示操作提示", ref keys)) { p.config.RpKeysHidden = keys ? null : [.. GamePanels.AllControls]; p.Save(); } if(ImGui.IsItemHovered()) PluginTip.Text("显示按键说明小面板。每个小游戏的提示都可点右上角 × 隐藏，并可在该游戏菜单中重新开启。");
            var line = ImGui.GetCursorPosY(); if(p.its.Doings.Said.Length > 0) { ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled)); ImGui.TextWrapped(p.its.Doings.Said); ImGui.PopStyleColor(); } ImGui.SetCursorPosY(line + 2 * ImGui.GetTextLineHeightWithSpacing()); ImGui.Dummy(Vector2.Zero);   // (room for two lines, said or not)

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
}
