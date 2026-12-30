using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginInfo;
using Verb = GrabbySlappy.CommandTable.Verb;

namespace GrabbySlappy;

/// <summary>Defines the action tiles in the Together, Fun, and Character groups shared by the main window and Quick Bar.</summary>
internal sealed class MainTiles {
    /// <summary>Bar: on the Quick Bar only.</summary>
    internal enum Group { Together, Fun, Character, Bar, Hidden }

    internal sealed record Tile(Group Row, string Id, FontAwesomeIcon Icon, string Label, Verb Verb, KeyList.Row? Key,
        Func<bool> IsOn, Action Do, string Tip, string KeyTip = "", bool OnTarget = false,
        Func<bool, (bool Waiting, bool NeedsTarget)>? State = null) {
        internal string Command => CommandTable.Text(Verb);
        internal int Combo(Settings config) => Key?.Field(config) ?? 0;
        internal Action? Other { get; init; }
        internal Func<string?>? OtherName { get; init; }
        internal bool Lit { get; private set; }
        internal void Refresh() => Lit = IsOn();

        internal (bool Waiting, bool Missing) Now() {
            if(State == null) return default;
            var (waiting, needsTarget) = State(Lit);
            return (waiting, needsTarget && Targets.Target == null);
        }
    }

    private readonly Tile[] tiles;
    internal IReadOnlyList<Tile> Together { get; }
    internal IReadOnlyList<Tile> Fun { get; }
    internal IReadOnlyList<Tile> OnBar { get; }
    internal IReadOnlyList<Tile> Character { get; }

    private static void ToggleWin(Window w) {
        if(w is PanelWindow p) p.TogglePanel(UiPanelState.ButtonCenter);
        else w.Toggle();
    }

    internal MainTiles(Settings config, HoldHandsKey holdHandsKey, Carrying carrying, TailDrag tailDrag,
        KissControls kissControls, Hugging hugging, Leashes leashes, LeashCommands leashCommands, Fight fight,
        Phone phone, PhoneSnap phoneSnap, Window dangleWindow, Window idleFaceWindow, SignSelection signSelection,
        Window signsWindow, Props props, Window rpWindow, CharacterStatus characterStatus, GameHub games) {
        tiles = [
            new(Group.Together, "hold", FontAwesomeIcon.HandHoldingHeart, "牵手", Verb.Hold, KeyList.HoldHands,
                holdHandsKey.AnyHandHeld, holdHandsKey.Command,
                "牵起目标的手（5 米内），再次使用松手；不选目标时松开所有人。（/slappy hold）",
                "牵起目标的手（再按一次松手）。", OnTarget: true),
            new(Group.Together, "carry", FontAwesomeIcon.PeopleCarry, "抱起", Verb.Carry, KeyList.Carry,
                () => carrying.CarryingNow, () => carrying.CarryCommand(),
                "靠近目标将其抱起（配对玩家会先征求同意，NPC 直接抱起，最多同时抱 4 人）。\n对已抱的人再次使用即可放下；不选目标时打开抱起列表。（/slappy carry）",
                "抱起或放下当前目标。",
                OnTarget: true, State: _ => (carrying.CarryWaiting, false)),
            new(Group.Hidden, "tail", FontAwesomeIcon.Paw, "牵尾拖动", Verb.Tail, KeyList.TailDrag,
                () => tailDrag.Dragged != null, tailDrag.Command,
                "靠近目标抓住对方的尾巴，走开时会牵着尾巴把对方拖着走。\n配对玩家会先征求同意（同抱起权限），NPC 直接生效。对目标再用松手；不选目标查看当前拖动对象。（/slappy tail）",
                "牵着目标的尾巴拖动（再按一次松手）。",
                OnTarget: true, State: lit => (false, !lit)),
            new(Group.Together, "kiss", FontAwesomeIcon.Kiss, "亲吻目标", Verb.KissTarget, KeyList.LipKiss,
                () => kissControls.TimedKissLanded, kissControls.Timed,
                "靠近与目标短暂唇吻。除非对方始终允许亲吻，否则会先征求同意。（/slappy kiss target）",
                "按住模式：按住期间与目标唇吻。\n切换模式：按一次开始，再按一次结束。",
                OnTarget: true, State: _ => (kissControls.TimedKissWaiting, kissControls.TimedKissTarget == 0)),
            new(Group.Together, "hug", FontAwesomeIcon.Heart, "拥抱", Verb.Hug, KeyList.Hug,
                () => hugging.Target != 0, hugging.Start,
                "在原地张开双臂抱住目标，再次使用松开。（/slappy hug）",
                "抱住目标（再按一次松开）。",
                OnTarget: true, State: lit => (false, !lit)),
            new(Group.Together, "leash", FontAwesomeIcon.Link, "牵引绳", Verb.Leash, KeyList.Leash,
                () => leashes.Count > 0 || leashes.Carrying, () => leashCommands.LeashCommand(null),
                "选择一条牵引绳拿在手里，然后按住 Ctrl 或 Alt 点击附近角色即可拴上。（/slappy leash）",
                "打开牵引绳菜单。"),

            new(Group.Fun, "games", FontAwesomeIcon.Gamepad, "小游戏", Verb.Games, null,
                () => games.GamesAny, () => ToggleWin(games.Window),
                "卡丁车赛、台球、德州扑克、21 点、轮盘、国际象棋、跳棋、飞镖、球类，以及打斗。（/slappy games）"),
            new(Group.Bar, "fight", FontAwesomeIcon.FistRaised, "打斗", Verb.Fight, null,
                () => fight.On, () => fight.FightCommand(string.Empty),
                "邀请目标打一场，或打开打斗菜单。（/slappy fight）", OnTarget: true),
            new(Group.Fun, "phone", FontAwesomeIcon.MobileAlt, "手机", Verb.Phone, null,
                () => phone.IsOut, phone.Toggle,
                "拿出手机自拍、后置拍摄，或看自己拿着手机。（/slappy phone）") {
                Other = phoneSnap.Take, OtherName = () => phone.IsOut && !phoneSnap.Taking ? "拍照" : null },
            new(Group.Fun, "dangle", FontAwesomeIcon.Feather, "布娃娃", Verb.Dangle, null,
                () => (config.DangleParts & LooseAll) != 0, () => ToggleWin(dangleWindow),
                "选择哪些肢体开启布娃娃松垂效果。（/slappy dangle）"),
            new(Group.Fun, "balloon", BalloonIcon, "气球", Verb.Balloon, null,
                () => leashes.HasBalloons, leashCommands.BalloonButton,
                "把目标（NPC 或配对玩家）像气球一样用绳拴着飘在手上方；不选目标时打开气球窗口。（/slappy balloon）", OnTarget: true),

            new(Group.Character, "face", FontAwesomeIcon.Smile, "待机表情", Verb.Faces, null,
                () => config.IdleFace != 0 || (config.IdleFaceCombine && config.IdleFaceMouth != 0), () => ToggleWin(idleFaceWindow),
                "选择非 DPS 期间保持的待机表情（附近配对玩家可见）。（/slappy faces 或 /slappy face <名称>）"),
            new(Group.Character, "signs", FontAwesomeIcon.HandPaper, "手势", Verb.Signs, null,
                () => signSelection.Mine.Kind != Gesture.None, () => ToggleWin(signsWindow),
                "举起单手或双手做出手势或双人动作。（/slappy signs 或 /slappy sign <名称>）"),
            new(Group.Character, "props", FontAwesomeIcon.GlassMartiniAlt, "RP 道具", Verb.Props, null,
                () => props.AnyMine, () => ToggleWin(rpWindow),
                "饮品、零食、烟具、球类、摄像机等：拿在手里并使用它们。（/slappy props）"),
            new(Group.Character, "status", FontAwesomeIcon.CommentDots, "状态", Verb.Status, null,
                () => characterStatus.Mine != 0, () => ToggleWin(characterStatus.Window),
                "在名字上方显示状态（暂离、摸鱼等），附近的配对玩家也能看到。（/slappy status 或 /slappy status <名称>）"),
        ];
        Together = Array.FindAll(tiles, t => t.Row == Group.Together);
        Fun = Array.FindAll(tiles, t => t.Row == Group.Fun);
        OnBar = Array.FindAll(tiles, t => t.Row is Group.Fun or Group.Bar);
        Character = Array.FindAll(tiles, t => t.Row == Group.Character);
    }

    internal void Refresh() {
        foreach(var tile in tiles) if(tile.Row != Group.Hidden) tile.Refresh();
    }
}

/// <summary>Builds the list of currently active hands, kisses, hugs, carries, leashes, props, toys, and animations.</summary>
internal sealed class RightNow(Settings config, Holds holds, HandGrabs handGrabs, KissControls kissControls, Hugging hugging,
    Carrying carrying, Leashes leashes, Fight fight, AnimationSync animationSync, PropDoings propDoings, Toybox toybox,
    ToyRemote toyRemote, GrabTits grabTits, Scene scene, Pairs pairs, Phone phone) {
    internal readonly record struct Row(FontAwesomeIcon Icon, string What, string Rest, string? EndId = null,
        string EndTip = "停止", float? Deep = null, (int Current, Action<int> Switch)? Pick = null);
    internal readonly record struct Summary(bool Active, bool Changed, string? Message, string? Idle);

    internal void Collect(List<MainPanel.Activity> list, Action save) {
        list.Clear();
        foreach(var hand in holds.ActingNow.Hands) {
            if(hand is not { Releasing: false } || hand.Zone < 0 || hand.Zone >= ZoneDef.All.Length) continue;
            var zone = ZoneDef.All[hand.Zone];
            var holding = !hand.Leash && zone.Kind == ZoneKind.Hand;
            var side = hand.Side;
            var handName = side == 0 ? "左手" : "右手";
            var title = holding ? "正在牵手" : hand.Leash ? "牵引绳" : hand.Finger ? (hand.Grip.FingerWhich == 1 ? "后庭" : "阴道") : zone.Name;
            list.Add(new($"hand{side}", title, $"{handName} · {pairs.NameOf(hand.Actor)}", "松手", () => handGrabs.EndHandFromUi(side)));
        }
        if(kissControls.TimedKissWaiting)
            list.Add(new("kiss", "亲吻", $"等待 {pairs.NameOf(kissControls.TimedKissTarget)} 回应", "取消", kissControls.End));
        else if(kissControls.KissingNow(out var kissed))
            list.Add(new("kiss", "亲吻中", pairs.NameOf(kissed), "结束", kissControls.End));
        if(hugging.Target != 0)
            list.Add(new("hug", "拥抱中", pairs.NameOf(hugging.Target), "松开", hugging.End));
        foreach(var (target, name, on) in carrying.CarryRows()) {
            var t = target;
            var who = name.Length > 0 ? name : pairs.NameOf(t);
            list.Add(new($"carry{t:X}", on ? "抱起中" : "抱起", on ? who : $"等待 {who}", on ? "放下" : "取消", () => carrying.StopCarryTarget(t)));
        }
        var remoteIdx = 0;
        foreach(var (label, stop) in toyRemote.RemoteToyRows())
            list.Add(new($"remotetoy{remoteIdx++}", "玩具遥控", label, "停止", stop));
        var lines = leashes.Snapshot();
        foreach(var line in lines) {
            var actor = line.Actor;
            list.Add(new($"line{actor:X}{line.Slot}", "牵引绳", pairs.NameOf(actor), "解开", () => leashes.Unclip(actor)));
        }
        if(lines.Length == 0 && leashes.Carrying)
            list.Add(new("leash", "牵引绳", "拿在手里", "收起", () => leashes.PutAway(endReach: false)));
        if(fight.On)
            list.Add(new("fight", "打斗中", "正在进行", "退出", () => fight.FightCommand("leave")));
        if(phone.IsOut)
            list.Add(new("phone", "手机", "拿在手里", "收起", phone.PutAway));
        if(propDoings.RpMineNamed() is { Length: > 0 } props)
            list.Add(new("props", "道具", props, "收起", () => propDoings.PutPropsAway(false)));
        if(toybox.Holds)
            list.Add(new("toys", "玩具", toybox.HeldIn(0) >= 0 && toybox.HeldIn(1) >= 0 ? "双手握持" : "握在手里", "收起", toybox.PutAway));
        if((config.DangleParts & LooseAll) != 0)
            list.Add(new("dangle", "布娃娃", "肢体松垂中", "结束", () => { config.DangleParts = 0; save(); }));
        foreach(var (from, token, text) in animationSync.AnimAsks()) {
            var f = from; var tok = token;
            list.Add(new($"animask_{f.Uid}_{tok}", "动画邀请", text, "拒绝", () => animationSync.AnimDeny(f, tok)));
        }
        var animRows = animationSync.AnimRows();
        for(var i = 0; i < animRows.Count; i++) {
            var row = animRows[i];
            var canStop = i == 0 && animationSync.AnimOn;
            list.Add(new($"animrow_{i}", row.What.Length > 0 ? row.What : "动画", row.Rest, canStop ? "结束" : null, canStop ? animationSync.AnimStop : null));
        }
    }

    internal Summary Rows(Func<Row, bool> show) {
        var active = Hands(show);
        active |= Kiss(show);
        active |= Hug(show);
        active |= Carries(show);
        active |= LeashRows(show);
        if(fight.On) {
            if(show(new(FontAwesomeIcon.FistRaised, "打斗", "正在打斗", "fightnow"))) fight.FightCommand("leave");
            active = true;
        }
        if(phone.IsOut) {
            if(show(new(FontAwesomeIcon.MobileAlt, "手机", "握在手里", "phonenow"))) phone.PutAway();
            active = true;
        }
        var animOn = animationSync.AnimOn;
        var animShown = Animation(show, animOn);
        active |= animOn;
        if(propDoings.RpMineNamed() is { Length: > 0 } props) {
            if(show(new(FontAwesomeIcon.Smoking, "道具", props, "propsnow"))) propDoings.PutPropsAway(false);
            active = true;
        }
        active |= Toys(show);
        var changed = false;
        if((config.DangleParts & LooseAll) != 0) {
            if(show(new(FontAwesomeIcon.Feather, "布娃娃", "肢体松垂中", "danglenow"))) {
                config.DangleParts = 0;
                changed = true;
            }
            active = true;
        }
        string? message = null;
        if(!active) {
            active = grabTits.GrabbingTits;
            if(scene.Dps.Count > 0 && SelfActor()?.Address is { } me && scene.Dps.Has(me)) active = true;
            if(active) message = "DPS 进行中";
            else if(!animShown) message = "当前无进行中的互动";
        }
        return new(active, changed, message, animShown ? null : animationSync.AnimIdle());
    }

    private bool Hands(Func<Row, bool> show) {
        var any = false;
        foreach(var hand in holds.ActingNow.Hands) {
            if(hand is not { Releasing: false } || hand.Zone < 0 || hand.Zone >= ZoneDef.All.Length) continue;
            var zone = ZoneDef.All[hand.Zone];
            var who = pairs.NameOf(hand.Actor);
            var part = hand.Finger ? (hand.Grip.FingerWhich == 1 ? "后庭" : "阴道") : zone.Name.ToLowerInvariant();
            var rest = hand.Leash ? $"拴在 {who} 的牵引绳上" : zone.Kind == ZoneKind.Hand ? $"牵着 {who} 的手" : $"放在 {who} 的{part}";
            var icon = zone.Kind == ZoneKind.Hand ? FontAwesomeIcon.HandHoldingHeart : FontAwesomeIcon.HandPaper;
            if(show(new(icon, hand.Side == 0 ? "左手" : "右手", rest, $"hand{hand.Side}"))) handGrabs.EndHandFromUi(hand.Side);
            any = true;
        }
        return any;
    }

    private bool Kiss(Func<Row, bool> show) {
        if(kissControls.TimedKissWaiting) {
            if(show(new(FontAwesomeIcon.Clock, "亲吻", $"等待 {pairs.NameOf(kissControls.TimedKissTarget)} 回应", "kissnow"))) kissControls.End();
        } else if(kissControls.KissingNow(out var kissed)) {
            if(show(new(FontAwesomeIcon.Kiss, "亲吻", pairs.NameOf(kissed), "kissnow"))) kissControls.End();
        } else return false;
        return true;
    }

    private bool Hug(Func<Row, bool> show) {
        if(hugging.Target == 0) return false;
        if(show(new(FontAwesomeIcon.Heart, "拥抱", pairs.NameOf(hugging.Target), "hugnow"))) hugging.End();
        return true;
    }

    private bool Carries(Func<Row, bool> show) {
        var rows = carrying.CarryRows();
        foreach(var (target, name, on) in rows) {
            var who = name.Length > 0 ? name : pairs.NameOf(target);
            var icon = on ? FontAwesomeIcon.PeopleCarry : FontAwesomeIcon.Clock;
            if(show(new(icon, on ? "抱起中" : "抱起", on ? who : $"等待 {who} 回应", $"carry{target:X}")))
                carrying.StopCarryTarget(target);
        }
        return rows.Length > 0;
    }

    private bool LeashRows(Func<Row, bool> show) {
        var lines = leashes.Snapshot();
        foreach(var line in lines)
            if(show(new(FontAwesomeIcon.Link, "牵引绳", $"拴着 {pairs.NameOf(line.Actor)}", $"leash{line.Actor:X}{line.Slot}")))
                leashes.Unclip(line.Actor);
        if(leashes.Count != 0 || !leashes.Carrying) return lines.Length > 0;
        if(show(new(FontAwesomeIcon.Link, "牵引绳", "拿在手里", "leashcarry"))) leashes.PutAway(endReach: false);
        return true;
    }

    private bool Animation(Func<Row, bool> show, bool on) {
        var asks = animationSync.AnimAsks();
        foreach(var (from, token, text) in asks)
            if(show(new(FontAwesomeIcon.QuestionCircle, "请求", text, $"animask{from.Uid}", "拒绝"))) animationSync.AnimDeny(from, token);
        var rows = animationSync.AnimRows();
        for(var i = 0; i < rows.Count; i++) {
            var row = rows[i];
            var icon = row.Mark switch {
                AnimMark.Asked => FontAwesomeIcon.Clock,
                AnimMark.Working => FontAwesomeIcon.HourglassHalf,
                AnimMark.Ready => FontAwesomeIcon.Check,
                AnimMark.Over => FontAwesomeIcon.InfoCircle,
                _ => FontAwesomeIcon.Film,
            };
            if(show(new(icon, row.What, row.Rest, i == 0 && on ? "animnow" : null))) animationSync.AnimStop();
        }
        return asks.Count + rows.Count > 0;
    }

    private bool Toys(Func<Row, bool> show) {
        var held = toybox.Holds;
        if(held) {
            var where = toybox.HeldIn(0) >= 0 && toybox.HeldIn(1) >= 0 ? "双手握持" : "握在手里";
            if(show(new(FontAwesomeIcon.HandHolding, "玩具", where, "toysnow"))) toybox.PutAway();
        }
        var remoteRow = 0;
        foreach(var (label, stop) in toyRemote.RemoteToyRows())
            if(show(new(FontAwesomeIcon.Bolt, "玩具遥控", label, $"remotenow{remoteRow++}"))) stop();
        return held || remoteRow > 0;
    }
}

/// <summary>Executes STOP ALL and /slappy stop, ending active interactions and resetting non-preserved character effects.</summary>
internal sealed class InteractionStop(Settings config, Consents consents, PropDoings propDoings, Signs signs,
    WornFace wornFace, Fight fight, Action<string> letGo, Phone phone, MouseOwner mouseOwner, SignEdits signEdits, Action save) {
    internal void StopAll(string why) {
        letGo(why);
        consents.EndOneTimePermissions();
        consents.StopIncomingKisses();
        phone.PutAway();
        propDoings.PutPropsAway();
        if(!config.PreserveSign) signs.LowerSign();
        if(!config.PreserveEmotion && (config.IdleFace != 0 || config.IdleFaceMouth != 0)) {
            wornFace.Wear(0);
            config.IdleFaceMouth = 0;
            save();
        }
        if((config.DangleParts & LooseAll) != 0 && !config.PermaDangle) { config.DangleParts = 0; save(); }
        if(fight.On) fight.FightCommand("leave");
    }

    internal void Command(string arg) {
        StopAll("/slappy " + arg.ToLowerInvariant());
        Say("[Slappy & Grabby] 已松开一切（手部、牵引绳与同行跟随）。");
    }

    internal void ResetCharacterEffects(bool sessionEnding) {
        var oldFace = config.IdleFace;
        ClearCharacterSelections(sessionEnding);
        if(!signEdits.SavePending() && config.IdleFace != oldFace) save();
    }

    private void ClearCharacterSelections(bool sessionEnding) {
        mouseOwner.Clear();
        if(sessionEnding || !config.PreserveSign) signs.LowerSign();
        if(!config.PreserveEmotion) config.IdleFace = config.IdleFaceMouth = 0;
    }
}

/// <summary>Main Slappy &amp; Grabby B-layout window with mini toolbar morph transition and side-tab host.</summary>
internal sealed class SettingsWindow : PanelWindow {
    private const float MainContentFadeInDuration = 0.09f;
    private static readonly Vector2 DefaultMainSize = new(496, 424);
    private static readonly Vector2 MinMainSize = new(448, 412);
    private static readonly Vector2 DefaultMiniSize = new(316, 46);

    private readonly Lazy<MainPanel> panel;
    private readonly Func<string?> resting;
    private readonly Func<string> hookProblem;

    private BezierTween mainContentFade;
    private readonly WindowModeTransition modeTransition = new();
    private RectF? lastMainRect, lastMiniRect;
    private int lastMainFrame = -1;
    private Vector2? pendingMiniPos, pendingMainPos, pendingMainSize;
    private bool focusMain, focusMini, focusTransition;
    private bool mainAnyOpenLast;

    internal RectF? DockBounds => modeTransition.Active ? modeTransition.MainRect : lastMainRect;
    internal RectF? VisibleHome => PanelVisible && lastMainFrame == ImGui.GetFrameCount() ? lastMainRect : null;
    internal RectF? DrawnMainRect => lastMainFrame == ImGui.GetFrameCount() ? lastMainRect : null;
    internal bool IsModeTransitionActive => modeTransition.Active;
    internal RectF ModeTransitionCurrentRect => modeTransition.CurrentRect;
    internal RectF ModeTransitionMainRect => modeTransition.MainRect;
    internal float ModeTransitionContentAlpha => modeTransition.ContentAlpha;

    protected override bool ManageFrontOrder => true;
    internal Window Mini { get; }
    internal Window Transition { get; }

    internal SettingsWindow(Lazy<MainPanel> panel, Func<string?> resting, Func<string> hookProblem)
        : base($"Slappy & Grabby {BuildVersion}###GrabbySlappy",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        this.panel = panel;
        this.resting = resting;
        this.hookProblem = hookProblem;
        Mini = new MiniWindow(this);
        Transition = new TransitionWindow(this);
        Size = DefaultMainSize;
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints {
            MinimumSize = MinMainSize,
            MaximumSize = new Vector2(1400, 1100),
        };
        mainContentFade.Snap(1f);
    }

    internal void Open() => OpenMain();

    internal void OpenMain() => OpenMain(null);

    internal void OpenMain(Vector2? button) {
        if(Mini.IsOpen || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
            SwitchToMain();
        } else if(!(modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Main)) {
            mainContentFade.Snap(1f);
            DisableWindowSounds = false;
            Transition.IsOpen = false;
            Mini.IsOpen = false;
            if(IsOpen) Panel.Show(null, button);
            else OpenIfClosed(button);
            focusMain = true;
        }
    }

    internal void ToggleMain(Vector2? button = null) {
        if(Mini.IsOpen || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
            SwitchToMain();
        } else if(PanelVisible || Panel.Opening) {
            Panel.Close();
        } else {
            OpenMain(button);
        }
    }

    internal void SwitchToMini() {
        if(modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini) return;
        if(panel.IsValueCreated) panel.Value.CloseBindMenu();
        UiTheme.CancelAllOverlays();
        var s = UiTheme.Scale;
        var vp = UiTheme.MainViewportRect();
        var mainRect = lastMainRect ?? RectF.CenteredAt(vp.Center, DefaultMainSize * s, vp.Min, vp.Max);
        var miniSize = DefaultMiniSize * s;
        var targetMini = lastMiniRect is { } prevMini
            ? new RectF(prevMini.Min, prevMini.Min + miniSize)
            : WindowModeTransition.DefaultMiniRect(mainRect, miniSize, vp.Size, vp.Min);
        pendingMiniPos = targetMini.Min;
        DisableWindowSounds = true;
        IsOpen = false;
        Mini.IsOpen = false;
        Transition.IsOpen = true;
        focusTransition = true;
        modeTransition.Start(WindowModeTransition.Target.Mini, mainRect, targetMini);
    }

    internal void SwitchToMain() {
        if(panel.IsValueCreated) panel.Value.CloseBindMenu();
        UiTheme.CancelAllOverlays();
        var s = UiTheme.Scale;
        var vp = UiTheme.MainViewportRect();
        var mainSize = lastMainRect?.Size ?? DefaultMainSize * s;
        var miniSize = DefaultMiniSize * s;
        var miniRect = lastMiniRect ?? (modeTransition.Active ? modeTransition.MiniRect
            : lastMainRect is { } knownMain ? WindowModeTransition.DefaultMiniRect(knownMain, miniSize, vp.Size, vp.Min)
            : RectF.CenteredAt(vp.Center, miniSize, vp.Min, vp.Max));
        var targetMain = lastMainRect is { } prevMain
            ? RectF.CenteredAt(prevMain.Center, mainSize, vp.Min, vp.Max)
            : WindowModeTransition.DefaultMainRect(miniRect, mainSize, vp.Size, vp.Min);
        pendingMainPos = targetMain.Min;
        pendingMainSize = targetMain.Size;
        DisableWindowSounds = true;
        IsOpen = false;
        Mini.IsOpen = false;
        Transition.IsOpen = true;
        focusTransition = true;
        modeTransition.Start(WindowModeTransition.Target.Main, miniRect, targetMain);
    }

    internal void PollTransition() {
        var dt = UiTheme.DeltaTime;
        if(IsOpen && !mainContentFade.Settled)
            mainContentFade.Step(1f, dt, MainContentFadeInDuration);

        if(modeTransition.Active && modeTransition.Step(dt)) {
            Transition.IsOpen = false;
            if(modeTransition.CompletedTarget == WindowModeTransition.Target.Mini) {
                pendingMiniPos = modeTransition.MiniRect.Min;
                Mini.IsOpen = true;
                focusMini = true;
            } else if(modeTransition.CompletedTarget == WindowModeTransition.Target.Main) {
                pendingMainPos = modeTransition.MainRect.Min;
                pendingMainSize = modeTransition.MainRect.Size;
                IsOpen = true;
                focusMain = true;
                mainContentFade.Snap(1f);
            }
        }

        var anyOpen = IsOpen || Mini.IsOpen || Transition.IsOpen;
        var optionsOpen = panel.IsValueCreated && panel.Value.OptionsOpen;
        if(!anyOpen && !optionsOpen) {
            if(panel.IsValueCreated) panel.Value.ClearBindMenu();
            if(mainAnyOpenLast) UiTheme.CancelAllOverlays();
        } else if(panel.IsValueCreated) {
            panel.Value.SyncBindMenuClosed();
        }
        mainAnyOpenLast = anyOpen;
    }

    internal void DrawBindContextMenu(ImDrawListPtr fg, RectF rect, float alpha) {
        if(panel.IsValueCreated) panel.Value.DrawBindContextMenu(fg, rect, alpha);
    }

    public override void OnOpen() => panel.Value.Open();

    public override void PreDraw() {
        base.PreDraw();
        if(pendingMainPos is { } pos) {
            ImGui.SetNextWindowPos(UiTheme.Snap(pos), ImGuiCond.Always);
            pendingMainPos = null;
        }
        if(pendingMainSize is { } sz) {
            ImGui.SetNextWindowSize(Vector2.Max(MinMainSize * UiTheme.Scale, sz), ImGuiCond.Always);
            pendingMainSize = null;
        }
        if(focusMain) {
            focusMain = false;
            ImGui.SetNextWindowFocus();
        }
    }

    protected override void DrawPanel() {
        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        lastMainRect = new RectF(winPos, winPos + winSize);
        lastMainFrame = ImGui.GetFrameCount();
        panel.Value.Draw(resting(), hookProblem(), Panel.Close, SwitchToMini, mainContentFade.Current);
    }

    private sealed class MiniWindow : Window {
        private readonly SettingsWindow owner;
        private IDisposable? scope;

        public MiniWindow(SettingsWindow owner) : base("Slappy 迷你工具条###GrabbySlappyMini") {
            this.owner = owner;
            Size = DefaultMiniSize;
            SizeCondition = ImGuiCond.Always;
            Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar |
                    ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
            ForceMainWindow = true;
            DisableFadeInFadeOut = DisableWindowSounds = true;
        }

        public override void PreDraw() {
            UiTheme.PinToMainViewport();
            scope = UiTheme.PushWindow(UiHost.Dark, mini: true);
            if(owner.pendingMiniPos is { } pos) {
                ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
                owner.pendingMiniPos = null;
            }
            if(owner.focusMini) {
                owner.focusMini = false;
                ImGui.SetNextWindowFocus();
            }
        }

        public override void PostDraw() { scope?.Dispose(); scope = null; }

        public override void Draw() {
            var pos = ImGui.GetWindowPos();
            owner.lastMiniRect = new RectF(pos, pos + ImGui.GetWindowSize());
            owner.panel.Value.DrawMiniBar(owner.SwitchToMain);
        }
    }

    private sealed class TransitionWindow : Window {
        private readonly SettingsWindow owner;
        private IDisposable? scope;

        public TransitionWindow(SettingsWindow owner) : base("Slappy 过渡###GrabbySlappyTransition") {
            this.owner = owner;
            Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoBackground |
                    ImGuiWindowFlags.NoInputs;
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = RespectCloseHotkey = false;
            ForceMainWindow = true;
            DisableFadeInFadeOut = DisableWindowSounds = true;
        }

        public override void PreDraw() {
            UiTheme.PinToMainViewport();
            scope = UiTheme.PushWindow(UiHost.Dark, panel: true);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            var rect = owner.modeTransition.CurrentRect;
            var pad = MathF.Round(10f * UiTheme.Scale);
            var min = UiTheme.Snap(rect.Min) - new Vector2(pad);
            var size = Vector2.Max(new Vector2(8f), rect.Size) + new Vector2(pad * 2f);
            ImGui.SetNextWindowPos(min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(size, ImGuiCond.Always);
            if(owner.focusTransition) {
                owner.focusTransition = false;
                ImGui.SetNextWindowFocus();
            }
        }

        public override void PostDraw() {
            ImGui.PopStyleVar(2);
            scope?.Dispose();
            scope = null;
        }

        public override void Draw() => owner.panel.Value.DrawTransitionBody(ImGui.GetWindowDrawList(), owner.modeTransition, owner.hookProblem());
    }
}
