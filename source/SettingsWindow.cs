using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginInfo;
using Extra = GrabbySlappy.KeyList.Extra;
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
        /// <summary>Something else it does while it's on, for the Quick Bar (Shift and a right click). OtherName: what that is now - null: nothing.</summary>
        internal Action? Other { get; init; }
        internal Func<string?>? OtherName { get; init; }
        internal bool Lit { get; private set; }
        internal void Refresh() => Lit = IsOn();

        // (waiting and the target are live, even between the Quick Bar's looks)
        internal (bool Waiting, bool Missing) Now() {
            if(State == null) return default;
            var (waiting, needsTarget) = State(Lit);
            return (waiting, needsTarget && Targets.Target == null);
        }
    }

    private readonly Tile[] tiles;
    internal IReadOnlyList<Tile> Together { get; }
    internal IReadOnlyList<Tile> Fun { get; }
    /// <summary>...with what's only on the Quick Bar.</summary>
    internal IReadOnlyList<Tile> OnBar { get; }
    internal IReadOnlyList<Tile> Character { get; }

    internal MainTiles(Settings config, HoldHandsKey holdHandsKey, Carrying carrying, TailDrag tailDrag,
        KissControls kissControls, Hugging hugging, Leashes leashes, LeashCommands leashCommands, Fight fight,
        Phone phone, PhoneSnap phoneSnap, Window dangleWindow, Window idleFaceWindow, SignSelection signSelection,
        Window signsWindow, Props props, Window rpWindow, CharacterStatus characterStatus, GameHub games) {
        tiles = [
            new(Group.Together, "hold", FontAwesomeIcon.HandHoldingHeart, "手部", Verb.Hold, KeyList.HoldHands,
                holdHandsKey.AnyHandHeld, holdHandsKey.Command,
                "牵起目标的手（5 米内），再次使用松手；不选目标时松开所有人。（/slappy hold）",
                "牵起目标的手（再按一次松手）。", OnTarget: true),
            new(Group.Together, "carry", FontAwesomeIcon.PeopleCarry, "抱起", Verb.Carry, KeyList.Carry,
                () => carrying.CarryingNow, () => carrying.CarryCommand(),
                "靠近目标将其抱起（配对玩家会先征求同意，NPC 直接抱起，最多同时抱 4 人）。\n对已抱的人再次使用即可放下；不选目标时打开抱起列表。（/slappy carry）",
                "抱起或放下当前目标。",
                OnTarget: true, State: _ => (carrying.CarryWaiting, false)),
            // (Tail Drag stays hidden on both bars - /slappy tail and its key still work)
            new(Group.Hidden, "tail", FontAwesomeIcon.Paw, "牵尾拖动", Verb.Tail, KeyList.TailDrag,
                () => tailDrag.Dragged != null, tailDrag.Command,
                "靠近目标抓住对方的尾巴，走开时会牵着尾巴把对方拖着走。\n配对玩家会先征求同意（同抱起权限），NPC 直接生效。对目标再用松手；不选目标查看当前拖动对象。（/slappy tail）",
                "牵着目标的尾巴拖动（再按一次松手）。",
                OnTarget: true, State: lit => (false, !lit)),
            new(Group.Together, "kiss", FontAwesomeIcon.Kiss, "亲吻", Verb.KissTarget, KeyList.LipKiss,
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
                () => games.GamesAny, games.Window.Toggle,
                "卡丁车赛、台球、德州扑克、21 点、轮盘、国际象棋、跳棋、飞镖、球类，以及打斗。（/slappy games）"),
            // (in the Games window now: a button of its own only on the Quick Bar)
            new(Group.Bar, "fight", FontAwesomeIcon.FistRaised, "打斗", Verb.Fight, null,
                () => fight.On, () => fight.FightCommand(string.Empty),
                "邀请目标打一场，或打开打斗菜单。（/slappy fight）", OnTarget: true),
            new(Group.Fun, "phone", FontAwesomeIcon.MobileAlt, "手机", Verb.Phone, null,
                () => phone.IsOut, phone.Toggle,
                "拿出手机自拍、后置拍摄，或看自己拿着手机。（/slappy phone）") {
                Other = phoneSnap.Take, OtherName = () => phone.IsOut && !phoneSnap.Taking ? "拍照" : null },
            new(Group.Fun, "dangle", FontAwesomeIcon.Feather, "布娃娃", Verb.Dangle, null,
                () => (config.DangleParts & LooseAll) != 0, dangleWindow.Toggle,
                "选择哪些肢体开启布娃娃松垂效果。（/slappy dangle）"),
            new(Group.Fun, "balloon", BalloonIcon, "气球", Verb.Balloon, null,
                () => leashes.HasBalloons, leashCommands.BalloonButton,
                "把目标（NPC 或配对玩家）像气球一样用绳拴着飘在手上方；不选目标时打开气球窗口。（/slappy balloon）", OnTarget: true),

            new(Group.Character, "face", FontAwesomeIcon.Smile, "表情", Verb.Faces, null,
                () => config.IdleFace != 0, idleFaceWindow.Toggle,
                "选择非 DPS 期间保持的待机表情（附近配对玩家可见）。（/slappy faces 或 /slappy face <名称>）"),
            new(Group.Character, "signs", FontAwesomeIcon.HandPaper, "手势", Verb.Signs, null,
                () => signSelection.Mine.Kind != Gesture.None, signsWindow.Toggle,
                "举起单手或双手做出手势或双人动作。（/slappy signs 或 /slappy sign <名称>）"),
            new(Group.Character, "props", FontAwesomeIcon.GlassMartiniAlt, "RP 道具", Verb.Props, null,
                () => props.AnyMine, rpWindow.Toggle,
                "饮品、零食、烟具、球类、摄像机等：拿在手里并使用它们。（/slappy props）"),
            new(Group.Character, "status", FontAwesomeIcon.CommentDots, "状态", Verb.Status, null,
                () => characterStatus.Mine != 0, characterStatus.Window.Toggle,
                "在名字上方显示状态（暂离、摸鱼等），附近的配对玩家也能看到。（/slappy status 或 /slappy status <名称>）"),
        ];
        Together = Array.FindAll(tiles, t => t.Row == Group.Together);
        Fun = Array.FindAll(tiles, t => t.Row == Group.Fun);
        OnBar = Array.FindAll(tiles, t => t.Row is Group.Fun or Group.Bar);
        Character = Array.FindAll(tiles, t => t.Row == Group.Character);
    }

    // (once a draw in the main window, ten times a second on the Quick Bar)
    internal void Refresh() {
        foreach(var tile in tiles) if(tile.Row != Group.Hidden) tile.Refresh();
    }
}

/// <summary>Main Slappy &amp; Grabby window hosting the collapsible action cards, active status list, and sync panel.</summary>
internal sealed class SettingsWindow : Window {
    private readonly Lazy<MainPanel> panel;
    private readonly Func<string?> resting;
    private readonly Func<string> hookProblem;

    internal SettingsWindow(Lazy<MainPanel> panel, Func<string?> resting, Func<string> hookProblem)
        : base($"Slappy & Grabby {BuildVersion}###GrabbySlappy") {
        this.panel = panel;
        this.resting = resting;
        this.hookProblem = hookProblem;
        // (as wide as it's dragged - what fits shows more: icons, then their names, then Together and Fun side by
        // side; vertical resizing affects the open pair list only. Ctrl + wheel scales everything.)
        Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        Size = new Vector2(680, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    internal void Open() => IsOpen = true;

    public override void PreDraw() {
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
        panel.Value.PreDraw();
    }

    public override void PostDraw() => ImGui.PopStyleColor();
    public override void OnOpen() => panel.Value.Open();

    public override void Draw() {
        var scroll = panel.Value.Draw(resting(), hookProblem());
        Flags = scroll ? Flags & ~ImGuiWindowFlags.NoScrollWithMouse : Flags | ImGuiWindowFlags.NoScrollWithMouse;
    }
}

/// <summary>Renders the main window body with zoom scaling, reorderable action cards, active rows, and sync toolbar.</summary>
internal sealed class MainPanel(Settings config, KeyBindings bindings, MainTiles rows, RightNow rightNow, InteractionStop interactionStop,
    GhostPicture ghosts, Window introWindow, Window devWindow, Window statsWindow, OptionsWindow optionsWindow,
    QuickBarWindow quickBarWindow, QuickBar quickBar,
    DpsButtons dpsButtons, ClimaxHearts hearts, DpsCommands dpsCommands, PluginLinks pluginLinks, AnimationSync animationSync,
    PairListView pairListView, SyncToolbar syncToolbar, Dictionary<string, RemotePlayer>.ValueCollection remotes,
    OnlineCount onlineCount, ServerLink serverLink, Action saveSettings) {
    private Func<RightNow.Row, bool>? showRow;
    private bool syncOpen;
    private Vector2 sizeLeast, sizeMost;
    private const float MinZoom = 0.7f, MaxZoom = 2.5f;
    private const string ZoomKey = "GrabbySlappy";   // (its entry in WindowZooms: the window's id, as the other windows' are)
    private float kept = -1f;      // (how big it's drawn - Ctrl + the wheel; -1: not read from the config yet)
    private double scaleNoticeUntil;
    private string scalePercent = string.Empty;

    // Use the previous frame's measured bounds when dragging a window edge.
    internal void PreDraw() {
        if(sizeMost.X > 0f) ImGui.SetNextWindowSizeConstraints(sizeLeast, sizeMost);
        foldHoveredBefore = foldHovered;
        foldHovered = null;
    }

    // (a click on a card's bare part - its title, the space past its buttons - folds or unfolds it; dragged from there,
    // the window just moves)
    private string? foldPressed, foldHovered, foldHoveredBefore;

    /// <summary>A click (not a drag) on a card's bare part, the mouse inside it: true as it's let go.</summary>
    private bool FoldClick(string id, bool inside) {
        var over = inside && ImGui.IsWindowHovered() && !ImGui.IsAnyItemHovered();
        if(over) foldHovered = id;
        if(over && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) foldPressed = id;
        if(foldPressed != id) return false;
        if(ImGui.IsMouseDragging(ImGuiMouseButton.Left, 4 * Scale)) { foldPressed = null; return false; }
        if(!ImGui.IsMouseReleased(ImGuiMouseButton.Left)) return false;
        foldPressed = null;
        return over;
    }

    // (sync: folded away each time the window opens)
    internal void Open() {
        syncOpen = false;
        lastSyncState = null;
        draftOrder = null;
        draggingSection = -1;
        // (the first time: the introduction over it)
        if(!config.IntroSeen) introWindow.IsOpen = true;
    }

    internal bool Draw(string? resting, string hookProblem) {
        var style = ImGui.GetStyle();
        Notices(resting);
        var left = ImGui.GetCursorPosX();
        var padding = style.WindowPadding;
        var size = ImGui.GetWindowSize();
        var changed = pairListView.BeginFrame(size.Y, ImGui.IsMouseDown(ImGuiMouseButton.Left));
        changed |= UpdateZoom();
        using var windowZoom = new WindowZoom(kept);
        ImGui.SetWindowFontScale(1f);
        using var zoomed = SharpFonts.Begin(kept);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, style.FramePadding * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, style.ItemInnerSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, style.CellPadding * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, style.IndentSpacing * kept);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, style.GrabMinSize * kept);

        rows.Refresh();
        var widths = Measure(size.X - padding.X * 2);
        if(!string.IsNullOrEmpty(hookProblem)) {
            ExpressionNotice(widths.Layout, "抓取功能已关闭", hookProblem);
            ImGui.Spacing();
        }
        bindings.CaptureFromPopup();
        changed |= DrawSections(left, widths);
        if(changed) saveSettings();
        var scroll = Fit(size, padding, widths);
        ImGui.PopStyleVar(6);
        DrawScaleNotice();
        return scroll;
    }

    private void Notices(string? resting) {
        // (parts of the bone update that keep failing: left out for up to a minute, then tried again - FrameSteps.cs)
        if(resting is { Length: > 0 }) {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.75f, 0.4f, 1f));
            ImGui.TextWrapped($"发生错误后已暂停并自动重试：{resting}。");
            ImGui.PopStyleColor();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("其他功能仍正常运行，错误详情请查看 /xllog。");
            ImGui.Spacing();
        }
        // (the last game closed with us in it: what was running, till it's clicked or the plugin's loaded again)
        if(CrashNote.Now is { Closed.Length: > 0 } crash && !ghosts.OffAfterCrash) {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.75f, 0.4f, 1f));
            ImGui.TextWrapped(crash.Closed);
            ImGui.PopStyleColor();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("反馈崩溃时请提供此信息，点击隐藏。");
            if(ImGui.IsItemClicked()) crash.Closed = string.Empty;
            ImGui.Spacing();
        }
        ghosts.PictureOffNotice(PluginTip.Text);
    }

    private bool UpdateZoom() {
        // (none kept yet: the size last picked for any window, as the other windows open)
        if(kept < 0) kept = Math.Clamp(config.WindowZooms.TryGetValue(ZoomKey, out var savedZoom) ? savedZoom : config.LastWindowZoom, MinZoom, MaxZoom);
        if(!ZoomDrag.Wheel(ref kept, MinZoom, MaxZoom)) return false;
        config.WindowZooms[ZoomKey] = config.LastWindowZoom = kept;
        scalePercent = $"{MathF.Round(kept * 100)}%";
        scaleNoticeUntil = ImGui.GetTime() + 1.4;
        return true;
    }

    private readonly record struct Widths(float Layout, float Least, float SideWide, float Together, float Fun);

    // (as wide as it's dragged - what fits shows more: icons, their names too, then Together and Fun side by side)
    private Widths Measure(float available) {
        var tiles = rows.Together;
        var fun = rows.Fun;
        var togetherWide = TileRowWidth(tiles, true);
        var funWide = TileRowWidth(fun, true);
        var footer = 56 * Scale + (devWindow.DrawConditions() ? 6 : 5) * 30 * Scale + 70 * Scale + 30 * Scale;
        var least = MathF.Max(MathF.Max(footer, DpsListed ? DpsRowWidth(false) : 0f), MathF.Max(MathF.Max(TileRowWidth(tiles, false), TileRowWidth(fun, false)), 330 * Scale));

        var sideWide = MathF.Max(togetherWide + BlockGap + funWide, least);
        return new(Math.Clamp(available, least, sideWide), least, sideWide, togetherWide, funWide);
    }

    // (with 18+ options out of sight: only while there's one to stop)
    private bool DpsListed => AdultOptions.AdultShown(config) || dpsButtons.AnyOn;

    private bool DrawSections(float left, Widths widths) {
        var layout = widths.Layout;
        if(!MainLayout.Valid(config.SectionOrder)) config.SectionOrder = MainLayout.Default();
        var changed = draftOrder != null && EditBar(layout);
        var editing = draftOrder != null;
        var whole = draftOrder ?? config.SectionOrder;
        var order = DpsListed ? whole : MainLayout.Without(whole, MainSection.Dps);
        if(order.Length != sectionsShown) {
            draggingSection = -1;   // (one more or less of them now: what's dragged is another)
            sectionsShown = order.Length;
        }
        var origin = editing ? ImGui.GetCursorScreenPos() : default;
        Span<float> edges = stackalloc float[order.Length + 1];
        var moving = draggingSection;
        var target = moving;
        var nudgeFrom = -1;
        var nudgeBy = 0;
        var blend = 1f;
        if(editing) {
            edges[0] = 0;
            for(var i = 0; i < order.Length; i++)
                edges[i + 1] = edges[i] + editHeight[(int)order[i]];
            if(moving >= 0) {
                var mouse = ImGui.GetMousePos() - origin;
                if(mouse.X >= 0 && mouse.X <= layout && mouse.Y >= -BlockGap && mouse.Y <= edges[^1] + BlockGap)
                    target = MainLayout.DropIndex(edges, moving, mouse.Y - grabOffset);
            }
            blend = MainLayout.Blend(ImGui.GetIO().DeltaTime);
        }
        // Paint the lifted card last. Positions are relative to the window so scrolling remains independent.
        for(var pass = 0; pass < order.Length; pass++) {
            var i = pass;
            if(moving >= 0 && pass >= moving) i = pass == order.Length - 1 ? moving : pass + 1;
            var section = order[i];
            var key = (int)section;
            var start = Vector2.Zero;
            var hovered = false;
            var arrow = 0;
            if(editing) {
                var y = MainLayout.RowPosition(edges, i, moving, target);
                if(i == moving) {
                    y = Math.Clamp(ImGui.GetMousePos().Y - origin.Y - grabOffset, 0, MathF.Max(0, edges[^1] - editHeight[key]));
                } else if(editHeight[key] > 0) {
                    y = MainLayout.Slide(editY[key], y, blend);
                }
                editY[key] = y;
                start = origin + new Vector2(0, MathF.Round(y));
                var h = section == MainSection.Toolbar ? 34 * Scale : RowHeight;
                var centre = start + new Vector2(layout / 2, h / 2);
                var button = 26 * Scale;
                ImGui.PushID(key);
                for(var direction = -1; direction <= 1; direction += 2) {
                    if(i + direction < 0 || i + direction >= order.Length) continue;
                    ImGui.SetCursorScreenPos(centre + new Vector2(direction * GripOffset - button / 2, -button / 2));
                    if(ImGui.InvisibleButton(direction < 0 ? "##up" : "##down", new Vector2(button)) && moving < 0) {
                        nudgeFrom = i;
                        nudgeBy = direction;
                    }
                    if(ImGui.IsItemHovered()) arrow = direction;
                }
                ImGui.SetCursorScreenPos(start);
                ImGui.InvisibleButton("##move", new Vector2(layout, h));
                hovered = ImGui.IsItemHovered();
                if(ImGui.IsItemActive() && moving < 0) {
                    if(ImGui.IsMouseClicked(ImGuiMouseButton.Left)) grabOffset = ImGui.GetMousePos().Y - start.Y;
                    if(ImGui.IsMouseDragging(ImGuiMouseButton.Left)) draggingSection = i;
                }
                ImGui.PopID();
                ImGui.SetCursorScreenPos(start);
                if(i == moving) {
                    var draw = ImGui.GetWindowDrawList();
                    draw.AddRectFilled(start, start + new Vector2(layout, editHeight[key] - BlockGap),
                        ImGui.GetColorU32(ImGuiCol.WindowBg), 8 * Scale);
                }
            }

            ImGui.BeginDisabled(editing || (!config.Enabled && section != MainSection.Toolbar));
            changed |= DrawSection(order, ref i, editing, left, widths);
            ImGui.EndDisabled();
            if(editing) {
                var height = ImGui.GetCursorScreenPos().Y - start.Y;
                editHeight[key] = height;
                if(moving < 0) edges[i + 1] = edges[i] + height;
                EditHandle(section, start, new Vector2(start.X + layout, start.Y + height - BlockGap),
                    hovered, moving == i, arrow, i, order.Length);
            }
            if(!editing) pass = i; // A wide row may have consumed two sections.
        }
        if(editing) {
            ImGui.SetCursorScreenPos(origin + new Vector2(0, edges[^1]));
            if(nudgeFrom >= 0) MainLayout.Move(whole, order[nudgeFrom], order[nudgeFrom + nudgeBy]);
            if(moving >= 0 && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                if(ImGui.IsMouseReleased(ImGuiMouseButton.Left)) MainLayout.Move(whole, order[moving], order[target]);
                draggingSection = -1;
            }
        }
        return changed;
    }

    private bool DrawSection(MainSection[] order, ref int index, bool editing, float left, Widths widths) {
        var layout = widths.Layout;
        switch(order[index]) {
            case MainSection.Toolbar:
                return CompactToolbar(layout, index == order.Length - 1);
            case MainSection.RightNow:
                return DrawRightNow(left, layout);
            case MainSection.Together:
            case MainSection.Fun:
                DrawTiles(order, ref index, editing, widths);
                return false;
            case MainSection.Dps:
                return DpsRow(layout, layout >= DpsRowWidth(true));
            case MainSection.Sync:
                return DrawSyncCard(layout);
            default:
                return false;
        }
    }

    private void DrawTiles(MainSection[] order, ref int index, bool editing, Widths widths) {
        var section = order[index];
        var layout = widths.Layout;
        if(!editing && layout >= widths.SideWide - 1f && index + 1 < order.Length && MainLayout.ShareRow(section, order[index + 1])) {
            var top = ImGui.GetCursorScreenPos();
            var available = layout - BlockGap;
            var first = section == MainSection.Together ? widths.Together : widths.Fun;
            var share = MathF.Round(available * first / (widths.Together + widths.Fun));
            DrawActions(section, share);
            ImGui.SetCursorScreenPos(top + new Vector2(share + BlockGap, 0));
            DrawActions(order[++index], available - share);
            ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + RowHeight + BlockGap));
            DrawCharacter();
        } else {
            DrawActions(section, layout);
            if(section == MainSection.Fun) DrawCharacter();
        }

        // (your own character's: the face, the signs, the props, the status - a row of its own under Fun, its own colour)
        void DrawCharacter() => TileRow("character", "角色", Violet, VioletLit, rows.Character, layout, layout >= TileRowWidth(rows.Character, true) - 1f);

        void DrawActions(MainSection which, float width) {
            if(which == MainSection.Together)
                TileRow("together", "同行", Coral, CoralLit, rows.Together, width, width >= widths.Together - 1f);
            else TileRow("fun", "娱乐", Teal, TealLit, rows.Fun, width, width >= widths.Fun - 1f);
        }
    }

    private bool DrawRightNow(float left, float layout) {
        var style = ImGui.GetStyle();
        var stopWidth = ImGui.CalcTextSize("全部停止").X + 42 * Scale;
        BeginCard(Coral);
        var cardStartY = ImGui.GetCursorPosY();
        nowLeft = left + CardInset;
        nowRight = nowLeft + layout - CardInset * 2 - stopWidth - 12 * Scale;
        var summary = rightNow.Rows(showRow ??= NowRow);
        if(summary.Message != null) {
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(summary.Active ? Amber : Muted, summary.Message);
        }
        if(summary.Idle != null) NowRow(new(FontAwesomeIcon.Film, "动画", summary.Idle));
        var rowsEnd = ImGui.GetCursorPosY();
        var height = MathF.Max(rowsEnd - cardStartY - style.ItemSpacing.Y, 30 * Scale);
        ImGui.SetCursorPos(new Vector2(nowLeft + layout - CardInset * 2 - stopWidth, cardStartY));
        if(StopButton(new Vector2(stopWidth, height), summary.Active)) {
            interactionStop.StopAll("settings button");
            Say("[Slappy & Grabby] 已停止全部互动。");
        }
        if(ImGui.IsItemHovered()) PluginTip.Show("全部停止", "结束当前所有互动，包括他人的亲吻、DPS、牵引绳与打斗。（/slappy stop）", ("全部停止", "左键"));
        ImGui.SetCursorPosY(MathF.Max(rowsEnd, cardStartY + height + style.ItemSpacing.Y));
        EndCard(layout);
        return summary.Changed;
    }

    private bool DrawSyncCard(float layout) {
        // (its row the same folded or not - how many pairs near you, connected and how many online, in green; unfolded:
        // the settings under it)
        CompactSync(layout);
        if(!syncOpen) return false;
        var changed = false;
        BeginCard(Sky);
        // (in one column as wide as the card's inside: the drop-downs and fields that run to the edge stop at the
        // card's edge, not the window's)
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(ImGui.GetStyle().CellPadding.X, 0));
        var fitted = ImGui.BeginTable("##synccard", 1, ImGuiTableFlags.None, new Vector2(layout - CardInset * 2, 0));
        ImGui.PopStyleVar();
        if(fitted) {
            ImGui.TableNextColumn();
            changed |= syncToolbar.DrawSyncSettings();
            ImGui.EndTable();
        }
        EndCard(layout);
        return changed;
    }

    private bool Fit(Vector2 size, Vector2 padding, Widths widths) {
        // Subtract only the list viewport. Cards above and below Sync keep their measured heights.
        var view = ImGui.GetMainViewport();
        var tall = ImGui.GetCursorPosY() + padding.Y;
        var scroll = tall > view.Size.Y && !ImGui.GetIO().KeyCtrl;
        var wanted = new Vector2(MathF.Round(widths.Layout + padding.X * 2), MathF.Round(MathF.Min(tall, view.Size.Y)));
        var bounds = pairListView.Measure(tall, view.Size.Y);
        sizeLeast = new Vector2(MathF.Ceiling(widths.Least + padding.X * 2), bounds.Min);
        sizeMost = new Vector2(MathF.Ceiling(widths.SideWide + padding.X * 2), bounds.Max);
        if(MathF.Abs(size.X - wanted.X) > 1f || size.Y != wanted.Y) {
            // (only a side that's really off - the width as it was dragged, else it creeps a pixel each time)
            ImGui.SetWindowSize(new Vector2(MathF.Abs(size.X - wanted.X) > 1f ? wanted.X : size.X, wanted.Y));
            // (made wider - Dalamud's text made bigger, say - on the screen before: moved left just enough to stay on it)
            var at = ImGui.GetWindowPos();
            var right = view.Pos.X + view.Size.X;
            if(wanted.X > size.X + 1f && at.X + size.X <= right + 1f && at.X + wanted.X > right)
                ImGui.SetWindowPos(new Vector2(MathF.Max(view.Pos.X, right - wanted.X), at.Y));
        }
        return scroll;
    }

    private void DrawScaleNotice() {
        var remaining = scaleNoticeUntil - ImGui.GetTime();
        if(remaining <= 0) return;
        const string title = "插件界面缩放";
        var alpha = MathF.Min(1f, (float)remaining / 0.25f);
        var pos = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var center = pos + size / 2;
        var font = ImGui.GetFontSize();
        // Keep the notice readable even when the window itself is zoomed out.
        var unit = MathF.Min(20 * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale, MathF.Min(size.X / 14, size.Y / 6));
        var titleScale = unit / font;
        var numberScale = titleScale * 2.2f;
        var width = MathF.Max(ImGui.CalcTextSize(title).X * titleScale, ImGui.CalcTextSize(scalePercent).X * numberScale);
        var half = new Vector2(width / 2 + unit, 2.25f * unit);
        var draw = ImGui.GetForegroundDrawList(ImGui.GetWindowViewport());
        draw.PushClipRect(pos, pos + size, true);
        draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.5f * alpha)), ImGui.GetStyle().WindowRounding);
        draw.AddRectFilled(center - half, center + half, ImGui.GetColorU32(new Vector4(0.06f, 0.07f, 0.09f, 0.91f * alpha)), unit * 0.55f);
        BigText(draw, center - new Vector2(ImGui.CalcTextSize(title).X * titleScale / 2, 1.7f * unit),
            title, new Vector4(1, 1, 1, alpha), titleScale);
        BigText(draw, center - new Vector2(ImGui.CalcTextSize(scalePercent).X * numberScale / 2, 0.45f * unit),
            scalePercent, new Vector4(Teal.X, Teal.Y, Teal.Z, alpha), numberScale);
        draw.PopClipRect();
    }

    // ---------------------------------------------------------------- the rows: small buttons

    /// <summary>The plugin's on / off switch (its version on hover) - in the footer, big window and small.</summary>
    private bool OnOffSwitch(Vector2 switchAt) {
        var changed = false;
        var draw = ImGui.GetWindowDrawList();
        var switchSize = new Vector2(44 * Scale, 20 * Scale);
        ImGui.SetCursorScreenPos(switchAt);
        if(ImGui.InvisibleButton("##compacton", switchSize)) { config.Enabled = !config.Enabled; changed = true; }
        Tip($"开启或关闭整个插件。（版本 {BuildVersion}）");
        var on = config.Enabled;
        draw.AddRectFilled(switchAt, switchAt + switchSize, ImGui.GetColorU32(on ? ImGuiCol.CheckMark : ImGuiCol.FrameBg), switchSize.Y / 2);
        var contrast = ImGui.GetColorU32(on ? ImGui.GetStyle().Colors[(int)ImGuiCol.WindowBg] with { W = 1 } : ImGui.GetStyle().Colors[(int)ImGuiCol.Text]);   // (the theme's own, as the other switches)
        var knob = switchSize.Y / 2 - 2 * Scale;
        draw.AddCircleFilled(switchAt + new Vector2(on ? switchSize.X - switchSize.Y / 2 : switchSize.Y / 2, switchSize.Y / 2), knob, contrast, 20);
        var word = on ? "开" : "关";
        var wordSize = ImGui.CalcTextSize(word) * 0.75f;
        draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.75f, switchAt + new Vector2(on ? 7 * Scale : switchSize.X - wordSize.X - 7 * Scale, (switchSize.Y - wordSize.Y) / 2), contrast, word);
        return changed;
    }

    private MainSection[]? draftOrder;

    private int draggingSection = -1, sectionsShown;
    private float grabOffset;
    private readonly float[] editHeight = new float[(int)MainSection.Sync + 1];
    private readonly float[] editY = new float[(int)MainSection.Sync + 1];
    private static float GripOffset => MathF.Max(56 * Scale, ImGui.CalcTextSize("当前状态").X / 2 + 24 * Scale);

    private bool EditBar(float width) {
        var top = ImGui.GetCursorScreenPos();
        var gap = 5 * Scale;
        var height = MathF.Max(26 * Scale, ImGui.GetFrameHeight());
        var labelWidth = ImGui.CalcTextSize("编辑布局").X;
        var full = ImGui.CalcTextSize("取消").X + 40 * Scale;
        var names = width >= labelWidth + full * 3 + gap * 5;
        var size = new Vector2(names ? full : height, height);
        var buttons = size.X * 3 + gap * 2;
        var draw = ImGui.GetWindowDrawList();
        var text = top + new Vector2(0, (height - ImGui.GetFontSize()) / 2);
        draw.AddText(text, ImGui.GetColorU32(Sky), "编辑布局");
        const string hint = "拖动分区以调整顺序";
        if(width > labelWidth + ImGui.CalcTextSize(hint).X + buttons + gap * 6)
            draw.AddText(text + new Vector2(labelWidth + gap * 3, 0), ImGui.GetColorU32(Muted), hint);
        ImGui.SetCursorScreenPos(top + new Vector2(width - buttons, 0));
        if(ActionTile("layoutReset", FontAwesomeIcon.Redo, names ? "重置" : null, size, false, Amber, AmberLit, coloured: true))
            draftOrder = MainLayout.Default();
        if(ImGui.IsItemHovered()) PluginTip.Action("恢复默认顺序");
        ImGui.SameLine(0, gap);
        var cancel = ActionTile("layoutCancel", FontAwesomeIcon.Times, names ? "取消" : null, size, false, Coral, CoralLit, coloured: true);
        if(ImGui.IsItemHovered()) PluginTip.Action("放弃修改");
        ImGui.SameLine(0, gap);
        var save = ActionTile("layoutSave", FontAwesomeIcon.Save, names ? "保存" : null, size, true, Sky, Sky);
        if(ImGui.IsItemHovered()) PluginTip.Action("保存布局");
        if(save) config.SectionOrder = draftOrder!;
        if(save || cancel) {
            draftOrder = null;
            draggingSection = -1;
        }
        ImGui.SetCursorScreenPos(top + new Vector2(0, height + BlockGap));
        return save;
    }

    private static void EditHandle(MainSection section, Vector2 start, Vector2 end, bool hovered, bool dragging,
        int arrow, int index, int count) {
        var (label, colour) = section switch {
            MainSection.Toolbar => ("工具栏", White),
            MainSection.RightNow => ("当前状态", Coral),
            MainSection.Together => ("同行", Coral),
            MainSection.Fun => ("娱乐", Teal),
            MainSection.Dps => ("DPS", Amber),
            _ => ("同步", Sky)
        };
        // A child window (the pair list) renders above the main draw list.
        var draw = dragging ? ImGui.GetForegroundDrawList(ImGui.GetWindowViewport()) : ImGui.GetWindowDrawList();
        if(dragging) {
            var window = ImGui.GetWindowPos();
            draw.PushClipRect(window + new Vector2(0, ImGui.GetFrameHeight()), window + ImGui.GetWindowSize(), true);
        }
        var hot = hovered || dragging;
        var radius = 8 * Scale;
        draw.AddRectFilled(start, end, ImGui.GetColorU32(new Vector4(0.04f, 0.04f, 0.05f, hot ? 0.28f : 0.50f)), radius);
        draw.AddRect(start, end, ImGui.GetColorU32(colour with { W = hot ? 1f : 0.42f }), radius, ImDrawFlags.None, (hot ? 2 : 1) * Scale);
        var centre = new Vector2((start.X + end.X) / 2, start.Y + (section == MainSection.Toolbar ? 17 * Scale : RowHeight / 2));
        var size = ImGui.CalcTextSize(label);
        var offset = GripOffset;
        var half = new Vector2(offset + 13 * Scale, 13 * Scale);
        draw.AddRectFilled(centre - half, centre + half, ImGui.GetColorU32(dragging ? colour : new Vector4(0.09f, 0.09f, 0.10f, 1)), half.Y);
        var tint = dragging ? new Vector4(0.08f, 0.08f, 0.09f, 1) : colour;
        var ink = ImGui.GetColorU32(tint);
        for(var x = 0; x < 2; x++)
            for(var y = -1; y <= 1; y++)
                draw.AddCircleFilled(centre + new Vector2(-size.X / 2 + (x * 4 - 9) * Scale, y * 4 * Scale), 1.3f * Scale, ink, 8);
        draw.AddText(centre - size / 2 + new Vector2(6 * Scale, 0), ink, label);
        for(var direction = -1; direction <= 1; direction += 2) {
            var point = centre + new Vector2(direction * offset, 0);
            var enabled = index + direction >= 0 && index + direction < count;
            if(arrow == direction) draw.AddCircleFilled(point, 11 * Scale, ImGui.GetColorU32(tint with { W = 0.25f }));
            IconText(draw, point, direction < 0 ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown,
                enabled ? tint : tint with { W = 0.2f }, 0.76f);
        }
        if(dragging) draw.PopClipRect();
        if(hot && arrow == 0) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
    }

    private bool CompactToolbar(float layout, bool footer) {
        var draw = ImGui.GetWindowDrawList();
        var top = ImGui.GetCursorScreenPos();
        var lineY = top.Y;
        if(footer) top.Y += 8 * Scale;
        var height = 28 * Scale;
        // (on / off: the whole plugin - at the left, its name's in the title bar already)
        var changed = OnOffSwitch(top + new Vector2(2 * Scale, (height - 20 * Scale) / 2));
        // (the round buttons and the split link at the right)
        var round = 24 * Scale;
        var linkWidth = MathF.Max(ImGui.CalcTextSize("Discord").X, ImGui.CalcTextSize("Ko-Fi").X) + 22 * Scale;
        var count = devWindow.DrawConditions() ? 6 : 5;
        ImGui.SetCursorScreenPos(new Vector2(top.X + layout - linkWidth - count * (round + 5 * Scale), top.Y + (height - round) / 2));
        if(devWindow.DrawConditions()) {
            if(RoundIcon("dev", FontAwesomeIcon.Wrench, round)) devWindow.Toggle();
            if(ImGui.IsItemHovered()) PluginTip.Action("开发者工具");
            ImGui.SameLine(0, 5 * Scale);
        }
        if(RoundIcon("layout", FontAwesomeIcon.Edit, round)) {
            Array.Clear(editHeight);
            draftOrder = (MainSection[])config.SectionOrder.Clone();
        }
        if(ImGui.IsItemHovered()) PluginTip.Action("编辑布局");
        ImGui.SameLine(0, 5 * Scale);
        if(RoundIcon("quickbar", FontAwesomeIcon.GripHorizontal, round)) quickBar.Toggle();
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) quickBarWindow.OpenFor(-1);
        if(ImGui.IsItemHovered()) PluginTip.Show(null, null, (config.QuickBar.On ? "隐藏快捷栏" : "显示快捷栏", "左键"), ("快捷栏设置", "右键"));
        ImGui.SameLine(0, 5 * Scale);
        if(RoundIcon("stats", FontAwesomeIcon.ChartBar, round)) statsWindow.Toggle();
        if(ImGui.IsItemHovered()) PluginTip.Action("你的统计");
        ImGui.SameLine(0, 5 * Scale);
        if(RoundIcon("keys", FontAwesomeIcon.Keyboard, round)) optionsWindow.ShowKeys();
        if(ImGui.IsItemHovered()) PluginTip.Action("按键");
        ImGui.SameLine(0, 5 * Scale);
        if(RoundIcon("settings", FontAwesomeIcon.Cog, round)) optionsWindow.Toggle();
        if(ImGui.IsItemHovered()) PluginTip.Action("设置");
        // (Discord over Ko-Fi, split across)
        ImGui.SetCursorScreenPos(new Vector2(top.X + layout - linkWidth, top.Y));
        SplitLinks(linkWidth, height, 0.72f);
        if(!footer) lineY = top.Y + height + 6 * Scale;
        draw.AddRectFilledMultiColor(new Vector2(top.X, lineY), new Vector2(top.X + layout, lineY + 2 * Scale),
            ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
        ImGui.SetCursorScreenPos(new Vector2(top.X, (footer ? top.Y + height : lineY) + BlockGap));
        return changed;
    }

    /// <summary>The sync row: a row's card - the chevron at the right unfolds it. Returns where its buttons start and how
    /// tall it is.</summary>
    private (Vector2 Start, float Height) CompactRowBegin(string id, string title, FontAwesomeIcon? icon, Vector4 accent, ref bool open, float width, ref bool changed) {
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var (start, height) = RowBegin(title, icon, accent, width);
        // (the chevron: unfolds it)
        var chevron = 28 * Scale;
        ImGui.SetCursorScreenPos(at + new Vector2(width - chevron - 6 * Scale, (height - chevron) / 2));
        // (unfolded already - the sync row stays as its own header: the chevron folds it again)
        var wasOpen = open;
        if(ImGui.InvisibleButton("##unfold" + id, new Vector2(chevron, chevron))) { open = !wasOpen; changed = true; }
        IconText(draw, ImGui.GetItemRectMin() + new Vector2(chevron / 2, chevron / 2), wasOpen ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, ImGui.IsItemHovered() || foldHoveredBefore == "row" + id ? Soft : Muted, 0.8f);
        return (start, height);
    }

    /// <summary>A compact row's end: a click on its bare part (not between its buttons) unfolds or folds it.</summary>
    private void CompactRowEnd(string id, Vector2 rowAt, float width, float height, ref bool open, ref bool changed, float buttonsFrom = 0, float buttonsTo = 0) {
        var x = ImGui.GetMousePos().X;
        var pad = 4 * Scale;
        var bare = ImGui.IsMouseHoveringRect(rowAt, rowAt + new Vector2(width, height)) && (buttonsTo <= buttonsFrom || x < buttonsFrom - pad || x > buttonsTo + pad);
        if(FoldClick("row" + id, bare)) { open = !open; changed = true; }
        ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + height + BlockGap));
    }

    private void TileRow(string id, string title, Vector4 accent, Vector4 lit, IReadOnlyList<MainTiles.Tile> tiles, float width, bool names) {
        var rowAt = ImGui.GetCursorScreenPos();
        var (start, height) = RowBegin(title, id switch { "together" => FontAwesomeIcon.UserFriends, "character" => FontAwesomeIcon.UserCircle, _ => FontAwesomeIcon.Gamepad }, accent, width);
        var lead = ActionLead;
        start.X = rowAt.X + lead;
        var w = (width - lead - CardInset - (tiles.Count - 1) * 6 * Scale) / tiles.Count;
        if(id == "character") w = MathF.Min(w, 150 * Scale);   // (a row of one or two: not one button the whole way across)
        var round = 30 * Scale;
        var x = 0f;
        for(var i = 0; i < tiles.Count; i++) {
            var t = tiles[i];
            ImGui.SetCursorScreenPos(start + new Vector2(x, (height - round) / 2));
            var (waiting, missing) = t.Now();
            if(ActionTile(id + t.Id, waiting ? FontAwesomeIcon.Clock : t.Icon, names ? t.Label : null,
                new Vector2(w, round), t.Lit || waiting, accent, lit, missing, coloured: true) && !quickBar.Dragging) t.Do();   // (dragged to the Quick Bar and back: not a click)
            quickBar.DragFrom("main:" + t.Id);
            if(ImGui.IsItemHovered()) {
                var key = t.Combo(config);
                var target = t.OnTarget ? Targets.Target : null;
                var heading = target == null ? t.Label : $"{t.Label} - 目标：{target.Name.TextValue}";
                var detail = waiting ? "正在等待对方回应。\n" + t.Tip : missing ? "请先选中一名目标。\n" + t.Tip : t.Tip;
                var menu = t.Key == null ? "命令" : "按键与命令";
                if(key != 0) PluginTip.Show(heading, detail, (t.Label, "左键"), ("按键", ComboLabel(key)), (menu, "右键"));
                else PluginTip.Show(heading, detail, (t.Label, "左键"), (menu, "右键"));
            }
            bindings.BindPopup(t.Id, t.Label, t.Key, t.Command, t.KeyTip);
            x += w + 6 * Scale;
        }
        ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + height + BlockGap));
    }

    private static readonly bool CharacterRowShown = true;
    private static float ActionLead => MathF.Max(MathF.Max(RowLead("同行", true), CharacterRowShown ? RowLead("角色", true) : 0f), RowLead("DPS (18+)", true)) + 14 * Scale;

    private static float TileRowWidth(IReadOnlyList<MainTiles.Tile> tiles, bool names) {
        var widest = 30 * Scale;
        if(names) for(var i = 0; i < tiles.Count; i++) widest = MathF.Max(widest, ImGui.CalcTextSize(tiles[i].Label).X + 34 * Scale);
        return ActionLead + CardInset + tiles.Count * widest + (tiles.Count - 1) * 6 * Scale;
    }

    private static float DpsControls => ActionLead + 38 * Scale + 2 * RoleWidth + 10 * Scale;
    // (the buttons at the DPS row's right: its settings - and Plappy's library, only while it runs)
    private float DpsRight => (pluginLinks.PlappyOpens ? 76 : 42) * Scale;
    private float DpsRowWidth(bool names) {
        var cell = 24 * Scale;
        var spots = DpsButtons.Spots;
        if(names) foreach(var spot in spots) cell = MathF.Max(cell, ImGui.CalcTextSize(spot.Short).X + 6 * Scale);
        return DpsControls + spots.Length * cell + (spots.Length - 1) * 4 * Scale + DpsRight;
    }

    private bool DpsRow(float width, bool names) {
        var rowAt = ImGui.GetCursorScreenPos();
        var changed = false;
        var (_, rowHeight) = RowBegin("DPS (18+)", FontAwesomeIcon.Fire, Amber, width);
        var height = 30 * Scale;
        var top = rowAt.Y + (rowHeight - height) / 2;
        {
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X + ActionLead, top));
            if(ActionTile("heartcompact", FontAwesomeIcon.Heart, null, new Vector2(height), hearts.HeartForced, DpsPink, DpsPinkLit, coloured: true))
                hearts.HeartToggle();
            if(ImGui.IsItemHovered()) PluginTip.Action(hearts.HeartForced ? "隐藏高潮心形按钮" : "显示高潮心形按钮");
            changed |= CompactRoleSwitch(new Vector2(rowAt.X + ActionLead + 38 * Scale, top), height, ref config.CompactBottom);
            var bottom = config.CompactBottom;
            var key = bottom ? "r" : "g";
            var gap = 4 * Scale;
            var spots = DpsButtons.Spots;
            var cell = (width - DpsControls - DpsRight - (spots.Length - 1) * gap) / spots.Length;
            for(var i = 0; i < spots.Length; i++) {
                var spot = spots[i];
                var which = spot.Which;
                var lit = dpsButtons.Lit(which, bottom);
                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + DpsControls + i * (cell + gap), top));
                if(ActionTile($"dps{key}{which}", null, names ? spot.Short : spot.Letter, new Vector2(cell, height), lit, Amber, AmberLit) && !quickBar.Dragging)
                    dpsButtons.DpsSpotClicked(which, bottom);
                quickBar.DragFrom($"dps:{(bottom ? "bot" : "top")}:{which}");
                var command = DpsButtons.DpsCommandText(which, bottom);
                if(ImGui.IsItemHovered()) PluginTip.Show(spot.Name, command, (bottom ? "接受" : "给予", "左键"), ("命令", "右键"));
                bindings.BindPopup($"{key}{which}", spot.Name, null, command);
            }
            dpsButtons.DpsPartPicker();
        }
        if(pluginLinks.PlappyOpens) {
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X + width - 70 * Scale, top));
            if(ActionTile("plappy", FontAwesomeIcon.Film, null, new Vector2(height), animationSync.AnimOn || animationSync.AnimAsks().Count > 0, Amber, AmberLit)) PluginLinks.OpenPlappy();
            if(ImGui.IsItemHovered()) PluginTip.Show("打开 Plappy", "打开 Plappy 动画库与配对玩家一起播放双人动画。（/plappy）", ("打开 Plappy", "左键"), ("命令", "右键"));
            bindings.BindPopup("plappy", "打开 Plappy", null, "/plappy");
        }
        ImGui.SetCursorScreenPos(new Vector2(rowAt.X + width - 36 * Scale, top));
        if(ActionTile("dpssettings", FontAwesomeIcon.SlidersH, null, new Vector2(height), false, Amber, AmberLit)) dpsCommands.OpenDps(true);
        if(ImGui.IsItemHovered()) PluginTip.Action("DPS 设置");
        ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + rowHeight + BlockGap));
        return changed;
    }

    private string? lastSyncState, lastOnlineCount;
    private string connectedLabel = "已连接";
    private double? syncTransitionStart;

    /// <summary>The folded Sync: how many pairs are near you, and the connection at the right.</summary>
    private void CompactSync(float width) {
        var changed = false;
        var draw = ImGui.GetWindowDrawList();
        var rowAt = ImGui.GetCursorScreenPos();
        var near = 0;
        foreach(var remote in remotes) if(remote.Owner != 0) near++;
        var (_, height) = CompactRowBegin("sync", $"同步（{near}）", FontAwesomeIcon.Wifi, Sky, ref syncOpen, width, ref changed);
        var enabled = config.Enabled && config.SyncEnabled;
        if(enabled) onlineCount.KeepOnlineCount();
        var state = !config.Enabled ? "Slappy 已关闭" : !config.SyncEnabled ? "离线" : serverLink.SyncStatus;
        if(state == "关闭") state = "离线";
        var connected = state == "已连接";
        var pending = state is "连接中..." or "登录中...";
        var now = ImGui.GetTime();
        if(state != lastSyncState) {
            // The first visible frame establishes a baseline, including after a reconnect while hidden.
            syncTransitionStart = lastSyncState == null ? null : now;
            lastSyncState = state;
        }
        if(connected) {
            var count = onlineCount.Text;
            if(count != lastOnlineCount) {
                lastOnlineCount = count;
                connectedLabel = $"已连接  ·  {count}";
            }
        }
        var status = connected ? connectedLabel : state;
        var offline = state == "离线";
        var colour = !enabled || offline ? Muted : connected ? Good : Wait;
        // Reserve the entire ellipsis so the label and spinner stay in place.
        var size = ImGui.CalcTextSize(status);
        var textAt = rowAt + new Vector2(width - 40 * Scale - size.X, (height - size.Y) / 2);
        var centre = textAt + new Vector2(-8 * Scale, size.Y / 2);
        var elapsed = (float)(now - syncTransitionStart.GetValueOrDefault());
        if(pending) {
            var phase = (int)(elapsed * 4) % 3;
            status = (state, phase) switch {
                ("连接中...", 0) => "连接中.",
                ("连接中...", 1) => "连接中..",
                ("登录中...", 0) => "登录中.",
                ("登录中...", 1) => "登录中..",
                _ => state
            };
            var angle = elapsed * MathF.Tau;
            draw.PathArcTo(centre - new Vector2(2 * Scale, 0), 5 * Scale, angle, angle + 1.45f * MathF.PI, 16);
            draw.PathStroke(ImGui.GetColorU32(colour), ImDrawFlags.None, 2 * Scale);
        } else draw.AddCircleFilled(centre, 3.5f * Scale, ImGui.GetColorU32(colour));
        // Only the main window's Sync label animates. A count refresh never restarts it.
        var duration = pending ? 0.24f : 0.75f;
        var reveal = syncTransitionStart.HasValue && (pending || connected || offline) && elapsed < duration;
        if(reveal) {
            var t = Math.Clamp(elapsed / duration, 0f, 1f);
            var progress = t * t * (3 - 2 * t);
            if(!pending) {
                var radius = offline ? 12 - 8 * t : 4 + 8 * t;
                draw.AddCircle(centre, radius * Scale, ImGui.GetColorU32(colour with { W = 1 - t }), 24, 1.5f * Scale);
            }
            draw.PushClipRect(textAt - new Vector2(Scale), textAt + new Vector2(size.X * progress, size.Y + Scale), true);
        }
        draw.AddText(textAt, ImGui.GetColorU32(colour), status);
        if(reveal) draw.PopClipRect();
        if(draftOrder == null) CompactRowEnd("sync", rowAt, width, height, ref syncOpen, ref changed);
        else ImGui.SetCursorScreenPos(rowAt + new Vector2(0, height + BlockGap));
    }

    // ---------------------------------------------------------------- right now: its rows

    private float nowLeft, nowRight;   // (where the rows fit beside STOP ALL)

    /// <summary>One row: its icon, what (muted), the rest - a depth bar if there is one - and an x if it can end.</summary>
    private bool NowRow(RightNow.Row row) {
        var (icon, what, rest, endId, endTip, deep, pick) = row;
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var line = ImGui.GetTextLineHeight();
        IconText(draw, at + new Vector2(8 * Scale, line / 2), icon, Coral, 0.9f);
        ImGui.SetCursorScreenPos(at + new Vector2(24 * Scale, 0));
        ImGui.TextColored(Muted, what);
        ImGui.SameLine(nowLeft + 110 * Scale);
        // (wrapped short of STOP ALL - and of the x, if there is one)
        ImGui.PushTextWrapPos(nowRight - (endId != null ? 22 * Scale : 0f));
        ImGui.PushStyleColor(ImGuiCol.Text, Soft);
        ImGui.TextUnformatted(rest);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        if(pick is { } choose) {
            // (the spot: a dropdown, as tall as the line)
            ImGui.SameLine(0, 4 * Scale);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6 * Scale, 0));
            ImGui.SetNextItemWidth(ImGui.CalcTextSize("后庭").X + ImGui.GetFrameHeight() + 14 * Scale);
            var current = choose.Current;
            if(DpsButtons.SpotCombo("##spot" + endId, ref current) && current != choose.Current) choose.Switch(current);
            ImGui.PopStyleVar();
            Tip("立即切换到其他部位。");
        }
        var ended = false;
        if(endId != null) {
            ImGui.SameLine(nowRight - 18 * Scale);
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0));
            try {
                using var iconFont = SharpFonts.Icon();
                ended = ImGui.SmallButton(FontAwesomeIcon.Times.ToIconString() + "##" + endId);
            } finally { ImGui.PopStyleColor(); }
            Tip(endTip);
        }
        if(deep is { } inside) {
            // (how deep: a bar under it, and the centimetres)
            var windowX = ImGui.GetWindowPos().X;
            var barLeft = windowX + nowLeft + 110 * Scale;
            var barY = ImGui.GetCursorScreenPos().Y + 2 * Scale;
            var barWidth = MathF.Max(40 * Scale, windowX + nowRight - barLeft - 80 * Scale);
            var share = Math.Clamp(inside / 0.25f, 0f, 1f);
            draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
            if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth * share, barY + 5 * Scale),
                ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
            draw.AddText(new Vector2(barLeft + barWidth + 8 * Scale, barY - line / 2 + 3 * Scale), ImGui.GetColorU32(Muted), $"深度 {inside * 100f:0.0} 厘米");
            dpsButtons.DepthMarks(draw, endId ?? what + rest, inside, barLeft, barY, barWidth);
            ImGui.Dummy(new Vector2(1, 9 * Scale));
        }
        return ended;
    }

    // ---------------------------------------------------------------- the pieces it's drawn with

    private Vector2 cardTop;
    private Vector4 cardAccent;

    /// <summary>A card: everything up to EndCard drawn on a rounded panel with a coloured edge.</summary>
    private void BeginCard(Vector4 accent) {
        var draw = ImGui.GetWindowDrawList();
        draw.ChannelsSplit(2);
        draw.ChannelsSetCurrent(1);
        cardTop = ImGui.GetCursorScreenPos();
        cardAccent = accent;
        ImGui.SetCursorScreenPos(cardTop + new Vector2(CardInset, CardInset * 0.8f));
        ImGui.Indent(CardInset);
    }

    private void EndCard(float width) {
        ImGui.Unindent(CardInset);
        var draw = ImGui.GetWindowDrawList();
        var bottom = ImGui.GetCursorScreenPos().Y - ImGui.GetStyle().ItemSpacing.Y + CardInset * 0.8f;   // (inset as at the top)
        draw.ChannelsSetCurrent(0);
        var rounding = 10 * Scale;
        draw.AddRectFilled(cardTop, new Vector2(cardTop.X + width, bottom), ImGui.GetColorU32(PanelBackground), rounding);
        draw.AddRectFilled(cardTop, new Vector2(cardTop.X + 3 * Scale, bottom), ImGui.GetColorU32(cardAccent), rounding, ImDrawFlags.RoundCornersLeft);
        draw.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(cardTop.X, bottom + BlockGap));
    }
}

/// <summary>Builds the list of currently active hands, kisses, hugs, carries, leashes, props, toys, and animations.</summary>
internal sealed class RightNow(Settings config, Holds holds, HandGrabs handGrabs, KissControls kissControls, Hugging hugging,
    Carrying carrying, Leashes leashes, Fight fight, AnimationSync animationSync, PropDoings propDoings, Toybox toybox,
    ToyRemote toyRemote, GrabTits grabTits, Scene scene, Pairs pairs, Phone phone) {
    internal readonly record struct Row(FontAwesomeIcon Icon, string What, string Rest, string? EndId = null,
        string EndTip = "停止", float? Deep = null, (int Current, Action<int> Switch)? Pick = null);
    internal readonly record struct Summary(bool Active, bool Changed, string? Message, string? Idle);

    // (an x can change the very next row - unclip the last leash and it's in your hands)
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
        // (a pending invitation or a note can show without an animation running)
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
            // (fingering: her vagina - there's no penis there - or her butthole)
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
            if(show(new(FontAwesomeIcon.Link, "牵引绳", $"on {pairs.NameOf(line.Actor)}", $"leash{line.Actor:X}{line.Slot}")))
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
            // (the first is the animation's own: its x ends it)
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
    /// <summary>The main window's STOP ALL and /slappy stop.</summary>
    internal void StopAll(string why) {
        letGo(why);
        consents.EndOneTimePermissions();
        consents.StopIncomingKisses();
        phone.PutAway();
        propDoings.PutPropsAway();
        // (your sign and your face too - unless they're set to be kept)
        if(!config.PreserveSign) signs.LowerSign();
        if(!config.PreserveEmotion && (config.IdleFace != 0 || config.IdleFaceMouth != 0)) {
            wornFace.Wear(0);
            config.IdleFaceMouth = 0;
            save();
        }
        // (the limbs stop hanging loose - all of them)
        if((config.DangleParts & LooseAll) != 0 && !config.PermaDangle) { config.DangleParts = 0; save(); }
        if(fight.On) fight.FightCommand("leave");
    }

    internal void Command(string arg) {
        StopAll("/slappy " + arg.ToLowerInvariant());
        Say("[Slappy & Grabby] 已松开一切（手部、牵引绳与同行跟随）。");
    }

    /// <summary>What of your own look ends with the character, or with the plugin turned off: not what's set to be kept.</summary>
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

/// <summary>Draws keybind capture buttons and right-click popups for action tiles and the climax heart.</summary>
internal sealed class KeyBindings(Settings config, Keys keys, KeyConditions keyConditions, KissControls kissControls, Action save) {
    // (a key set from a popup: catch it even with the keybinds tab closed, and wait for the mouse to let go)
    internal void CaptureFromPopup() {
        if((keys.Capturing != 0 || keys.CaptureMouseGuard > 0) && keys.UpdateKeyCapture(config)) save();
    }

    /// <summary>(The climax heart) its popup, opened by a right-click: the heart's, Cum's or Aimed cum's keybind and command.</summary>
    internal void HeartBindPopup(int which) {
        var (name, command) = which switch { 20 => ("单独高潮", CommandTable.Text(Verb.Cum)), 21 => ("定向射精", CommandTable.Text(Verb.Aim)), _ => ("DPS 高潮", CommandTable.Text(Verb.Climax)) };
        ImGui.TextColored(Soft, name);
        ImGui.Separator();
        CaptureFromPopup();
        if(ImGui.BeginTable("##heartbindtable", 4, ImGuiTableFlags.SizingFixedFit)) {
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 1);
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            var changed = which switch {
                20 => KeyRow(KeyList.Cum, "按键", "仅触发你自己的高潮。"),
                21 => KeyRow(KeyList.CumAim, "按键", "按下后点击要瞄准的目标位置。"),
                _ => KeyRow(KeyList.Climax, "按键", "触发你的高潮——在 DPS 中会逐步蓄力并加快同场所有人的节奏，其他人各自决定是否高潮。"),
            };
            ImGui.EndTable();
            if(changed) save();
        }
        ImGui.Spacing();
        ImGui.TextColored(Muted, "命令：");
        ImGui.SameLine();
        ImGui.TextUnformatted(command);
        ImGui.SameLine();
        if(ImGui.SmallButton("复制##heartbindcopy")) ImGui.SetClipboardText(command);
    }

    /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
    internal void BindPopup(string id, string name, KeyList.Row? key, string command, string keyTip = "") {
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##bind" + id);
        if(!PluginTip.BeginPopup("##bind" + id)) return;
        ImGui.TextColored(Soft, name);
        ImGui.Separator();
        if(key != null && ImGui.BeginTable("##bindtable" + id, 4, ImGuiTableFlags.SizingFixedFit)) {
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, key == KeyList.LipKiss ? 70 * Scale : 1);   // (the kiss: Hold / Toggle, as wide as in the keybinds tab)
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            var changed = KeyRow(key, "按键", keyTip);
            // (the kiss: the key that puts your lips anywhere on someone, with the mouse - and how it works)
            if(key == KeyList.LipKiss) changed |= KeyRow(KeyList.Kiss, "亲吻任意位置", "按住并用鼠标左键点击角色皮肤即可亲吻该位置（点击嘴部为唇吻）。\n中键滑动位置，手部锁定可保持不松开。\n切换模式：松开鼠标后仍继续亲吻，再按一次结束。");
            ImGui.EndTable();
            if(changed) save();
        } else ImGui.TextColored(Muted, "无可绑定的快捷键。");
        if(command.Length > 0) {
            ImGui.Spacing();
            ImGui.TextColored(Muted, "命令：");
            ImGui.SameLine();
            ImGui.TextUnformatted(command);
            ImGui.SameLine();
            if(ImGui.SmallButton("复制##bindcopy" + id)) ImGui.SetClipboardText(command);
        }
        // (the kiss: its sounds and your lips too)
        if(key == KeyList.LipKiss) {
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.TextColored(Muted, "亲吻音效");
            kissControls.KissSoundChoice("p");
            ImGui.Spacing();
            if(kissControls.KissLipsButtons("p")) ImGui.CloseCurrentPopup();
        }
        PluginTip.EndPopup();
    }

    /// <summary>The keys table's first column: wide enough for its longest label.</summary>
    private static float KeyLabelWidth => MathF.Max(120 * Scale, ImGui.CalcTextSize("右手（抓取/拍打）").X + 8 * Scale);

    private readonly Dictionary<int,(int Combo, string Label)> bindingLabels = new();

    internal void BindingButton(int which, int key, float width) {
        var capturing = keys.Capturing == which;
        if(!bindingLabels.TryGetValue(which,out var cached) || cached.Combo != key)
            bindingLabels[which] = cached = (key, ComboLabel(key) + $"###Key{which}");
        var shown = capturing ? (keys.CapturingSoFar != 0 ? ComboLabel(keys.CapturingSoFar) + " + ..." : "请按下快捷键...（Esc 取消）") + $"###Key{which}" : cached.Label;
        if(ImGui.Button(shown, new Vector2(width, 0)) && keys.CaptureMouseGuard <= 0)
            keys.Capture(capturing ? 0 : which);
    }

    internal bool DrawKeys() {
        var changed = false;
        var adult = AdultOptions.AdultShown(config);
        if(keys.UpdateKeyCapture(config)) save();
        {
            ImGui.TextUnformatted("显示按键状态提示");
            bool Way(string label, Settings.NoteWays way, string tip) {
                var on = (config.StatusNoteWays & way) != 0;
                var hit = UiToggle($"{label}##noteway{(int)way}", ref on);
                if(ImGui.IsItemHovered()) PluginTip.Text(tip);
                if(hit) config.StatusNoteWays = on ? config.StatusNoteWays | way : config.StatusNoteWays & ~way;
                return hit;
            }
            changed |= Way("屏幕悬浮", Settings.NoteWays.OnScreen, "在游戏画面上方悬浮显示当前模式与快捷键，可拖动调整位置。");
            ImGui.SameLine();
            changed |= Way("弹出通知", Settings.NoteWays.Toast, "显示 Dalamud 通知提示；仅开启此项时提示会持续到模式结束。");
            ImGui.SameLine();
            changed |= Way("服务器信息栏", Settings.NoteWays.InfoBar, "在服务器信息栏显示 L 和 M，点击可切换对应模式（灰色为关闭）。");
            if((config.StatusNoteWays & Settings.NoteWays.OnScreen) != 0) {
                ImGui.Indent();
                changed |= UiToggle("锁定位置##noteslocked", ref config.NotesLocked);
                if(ImGui.IsItemHovered()) PluginTip.Text("锁定屏幕悬浮提示的位置，关闭后可随意拖动。");
                ImGui.Unindent();
            }
            ImGui.Spacing();
        }
        changed |= keyConditions.DrawKeyConditions(Scale);
        bool Group(string title, string id) {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(0.95f, 0.55f, 0.85f, 1f), title);
            ImGui.Separator();
            if(!ImGui.BeginTable(id, 4, ImGuiTableFlags.SizingFixedFit)) return false;
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, KeyLabelWidth);
            // (the key: whatever width the window leaves - key combos are long)
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthStretch);
            var hideWidth = ToggleWidth + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize("隐藏提示").X;
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, MathF.Max(70 * Scale, hideWidth));
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            return true;
        }
        if(Group("手部", "##keyshands")) {
                changed |= KeyRow(KeyList.LeftHand, "左手（抓取/拍打）", "左手按键（需配合抓取键使用）。");
                changed |= KeyRow(KeyList.RightHand, "右手（抓取/拍打）", "右手按键（需配合抓取键使用）。");
                changed |= KeyRow(KeyList.Slide, "滑动手掌（手 / 嘴）", "按住后可用鼠标沿皮肤滑动手掌或嘴唇位置。");
                changed |= KeyRow(KeyList.Grab, "抓取 / 拍打", "按住并点击身体：轻点为拍打，长按为抓住并拉扯。\n按住期间：中键滑动手掌，按另一只手按键拖动可移动手肘。\n手部锁定时按住此键可拖动手肘。");
                changed |= KeyRow(KeyList.Group, "双手抓取", "按住代替抓取键，可同时抓住左右两侧（双臀或双胸）。");
                changed |= KeyRow(KeyList.HandLock, "手部锁定", "按下后松开鼠标也会保持手部抓取。\n再按一次松开抓取（牵手与牵引绳仍保持，全部松开请使用「全部松开」）。");
                changed |= HideNoteTick(KeyList.HandLock.Number, ref config.HideLockNote);
                changed |= KeyRow(KeyList.UpDownMirror, "镜像抓取", "按下后双手抓取时一侧向上、另一侧向下镜像移动；再按一次恢复同向移动。");
                changed |= HideNoteTick(KeyList.UpDownMirror.Number, ref config.HideMirrorNote);
                changed |= KeyRow(KeyList.LetGo, "全部松开", "松开一切：抓取、牵引绳（收回手中）、同行跟随，并从配对玩家的牵引绳上脱离。（/slappy stop）");
            ImGui.EndTable();
        }
        if(Group("身体", "##keysbody")) {
                changed |= KeyRow(KeyList.Kiss, "亲吻", "即使未开启亲吻模式，按住并左键点击角色皮肤即可亲吻该位置（点击嘴部为唇吻）。\n中键滑动位置，手部锁定可保持。\n切换模式：松开鼠标后继续亲吻，再按一次结束。");
                changed |= KeyRow(KeyList.LipKiss, "目标唇吻", "即使未开启亲吻模式，按住即可与目标唇吻（无目标时吻最近的玩家），松开结束。\n切换模式：按一次开始，再按一次结束。");
                changed |= KeyRow(KeyList.Hug, "拥抱", "在原地张开双臂抱住目标，再按一次松开。（/slappy hug）");
                changed |= KeyRow(KeyList.Crouch, "俯身下蹲", "按住并滚动鼠标滚轮控制俯身下蹲或起身。");
                if(adult) changed |= KeyRow(KeyList.Undress, "脱衣", "抓取角色时，通过 Glamourer 脱掉最后放置的那只手所在部位的衣物（头/身/手/腿/脚）。\n可在「设置 > 脱衣」配置替换层。对配对玩家会先询问，对自己立即生效；用 /slappy redress 穿回。");
            ImGui.EndTable();
        }
        if(Group("同行", "##keystogether")) {
                changed |= KeyRow(KeyList.HoldHands, "牵手", "牵起目标的手（5 米内），再按一次松手。\n如果手里正拿着牵引绳，则会直接拴在对方身上。");
                changed |= KeyRow(KeyList.Carry, "抱起", "抱起或放下当前目标。");
                changed |= KeyRow(KeyList.TailDrag, "牵尾拖动", "抓住目标的尾巴边走边拖，再按一次松手。（/slappy tail）");
                changed |= KeyRow(KeyList.Leash, "牵引绳", "打开牵引绳菜单。");
            ImGui.EndTable();
        }
        if(adult && Group("DPS", "##keysdps")) {
                changed |= KeyRow(KeyList.Climax, "DPS 高潮", "等同于高潮心形按钮：触发你的高潮——DPS 中会逐步蓄力并加快同场所有人的节奏，其他人各自高潮。（/slappy dps climax）");
                changed |= KeyRow(KeyList.Cum, "单独高潮", "仅触发你自己的高潮。（/slappy cum）");
                changed |= KeyRow(KeyList.CumAim, "定向射精", "按下后点击目标位置定向射精。（/slappy cum aim）");
                changed |= KeyRow(KeyList.Milk, "挤奶", "抓住胸部（自己或他人的）时按住可挤压泌乳。\n仅对已在「液体」中开启泌乳的角色生效。");
            ImGui.EndTable();
        }
        if(Group("手机", "##keysphone")) {
                changed |= KeyRow(KeyList.PhoneAim, "镜头瞄准（自拍）", "自拍模式下按住并转动镜头即可只调镜头朝向而不移动手机（向下俯拍可看清全身）。\n松开保持角度，轻点回正到脸部。");
            ImGui.EndTable();
        }
        if(Group("设备", "##keystoys")) {
                changed |= KeyRow(KeyList.ToysStop, "停止所有设备", "立即停止所有设备并关闭设备功能（齿轮里的「设备」页）。\n即使其他快捷键或整个插件已关闭也有效；打字时仅支持带 Ctrl/Alt 的组合键或 F9 等非输入键。\n「设备」页里的停止按钮和 /slappy toys stop 始终有效。");
            ImGui.EndTable();
        }
        return changed;
    }

    private bool KeyRow(KeyList.Row binding, string label, string tip) {
        var which = binding.Number;
        ref var key = ref binding.Field(config);
        var changed = false;
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        if(ImGui.IsItemHovered()) PluginTip.Text(tip);
        ImGui.TableNextColumn();
        // (the crouch key, the kiss key: only half of it - the other half's what goes with it, greyed out: the wheel,
        // the left hand's button)
        var after = binding.With is Extra.Wheel or Extra.LeftHand;
        var keyWidth = after ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
        // (the undress key, the carry key: the other way round - what goes with it first, greyed out: the grab key held
        // on someone; your target)
        if(binding.With is Extra.Grab or Extra.Target) {
            var half = (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2;
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Grab ? "抓取" : "目标") + $"###with{which}", new Vector2(half, 0));
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            keyWidth = -1;
        }
        BindingButton(which,key,keyWidth);
        if(after) {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Wheel ? "滚轮" : ComboLabel(config.LeftHandKey)) + $"###with{which}", new Vector2(-1, 0));
            ImGui.EndDisabled();
        }
        ImGui.TableNextColumn();
        // held down only while held, or pressed once on / once off
        if(binding.Toggle is { } mode) {
            ref var toggle = ref mode(config);
            if(ImGui.Button((toggle ? "切换" : "按住") + $"###Mode{which}", new Vector2(-1, 0))) { toggle = !toggle; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(binding == KeyList.Kiss
                ? "按住：松开鼠标结束亲吻。切换：亲吻保持到再次按键。点击切换。"
                : "按住：按住期间生效。切换：按一次开启，再按一次关闭。点击切换。");
        }
        ImGui.TableNextColumn();
        if(binding.Clearable && key != 0) {
            if(ImGui.SmallButton($"清除##clear{which}")) { key = 0; changed = true; }
        }
        // (unset, or one that can't be: back to what it starts as)
        else if(binding.Field(SettingsDefaults) is var start and not 0 && key != start && ImGui.SmallButton($"重置##reset{which}")) { key = start; changed = true; }
        return changed;
    }

    /// <summary>The row just drawn: its status note hidden (on screen, toast, server info bar), in the column beside the key.</summary>
    private static bool HideNoteTick(int which, ref bool hide) {
        ImGui.TableSetColumnIndex(2);
        var hit = UiToggle($"隐藏提示##hidenote{which}", ref hide);
        if(ImGui.IsItemHovered()) PluginTip.Text("不显示此模式的状态提示");
        return hit;
    }
}

internal sealed partial class Keys {
    private int keysDrawnFrame;
    internal int CapturingSoFar { get; private set; }

    // (several windows can take a key in the same frame)
    internal bool UpdateKeyCapture(Settings target) {
        if(keysDrawnFrame == ImGui.GetFrameCount()) return false;
        keysDrawnFrame = ImGui.GetFrameCount();
        CaptureGuardTick();
        if(Capturing == 0) return false;

        var (done, cancelled, combo) = CaptureCombo();
        CapturingSoFar = combo;
        if(!done) return false;
        var which = Capturing;
        Capture(0);
        CapturingSoFar = 0;
        if(cancelled) return false;
        var binding = KeyList.For(which);
        binding.Field(target) = combo;
        if(binding == KeyList.ToyMotion) NoteCombos();
        return true;
    }
}
