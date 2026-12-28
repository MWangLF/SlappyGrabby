using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed class SettingsWindow : Window {
        private readonly Plugin plugin;

        public SettingsWindow(Plugin plugin) : base($"Slappy & Grabby {BuildVersion}###GrabbySlappy") {
            this.plugin = plugin;
            // (as wide as it's dragged - what fits shows more: icons, then their names, then Together and Fun side by
            // side; vertical resizing affects the open pair list only. Ctrl + wheel scales everything.)
            Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            Size = new Vector2(680, 420);
            SizeCondition = ImGuiCond.FirstUseEver;
        }


        // (the colours it's drawn in: warm - coral, teal, amber on charcoal)
        internal static readonly Vector4 White = new(1f, 1f, 1f, 1f);
        internal static readonly Vector4 Coral = new(1f, 0.45f, 0.4f, 1f);
        internal static readonly Vector4 CoralLit = new(0.84f, 0.3f, 0.27f, 1f);
        internal static readonly Vector4 Teal = new(0.28f, 0.84f, 0.74f, 1f);
        internal static readonly Vector4 TealLit = new(0.12f, 0.56f, 0.49f, 1f);
        internal static readonly Vector4 Violet = new(0.74f, 0.6f, 1f, 1f);
        internal static readonly Vector4 VioletLit = new(0.47f, 0.33f, 0.8f, 1f);
        internal static readonly Vector4 Amber = new(1f, 0.72f, 0.3f, 1f);
        internal static readonly Vector4 AmberLit = new(0.82f, 0.5f, 0.12f, 1f);
        internal static readonly Vector4 Sky = new(0.45f, 0.72f, 1f, 1f);
        internal static readonly Vector4 Muted = new(0.66f, 0.62f, 0.6f, 1f);
        internal static readonly Vector4 Soft = new(0.93f, 0.9f, 0.87f, 1f);
        internal static readonly Vector4 Good = new(0.5f, 0.92f, 0.55f, 1f);
        internal static readonly Vector4 Wait = new(1f, 0.8f, 0.4f, 1f);
        // (the cards', panels' and tiles' grounds: the Dalamud theme's own - its frames, its menu bar, its buttons. The panels
        // not in its frames' colour: some themes have it white and barely there - a light grey at the panels' opacity)
        internal static Vector4 CardBg => Theme(ImGuiCol.FrameBg);
        private static Vector4 PanelBackground => Theme(ImGuiCol.MenuBarBg) with { W = 0.62f };
        internal static Vector4 TileBg => Theme(ImGuiCol.Button);
        internal static Vector4 TileHover => Theme(ImGuiCol.ButtonHovered);
        internal static Vector4 ChromeHover => ImGui.GetStyle().Colors[(int)ImGuiCol.TitleBgActive];
        internal static Vector4 ChromeActive => Vector4.Lerp(ChromeHover, White, 0.24f);
        private static Vector4 Theme(ImGuiCol which) => ImGui.ColorConvertU32ToFloat4(ImGui.GetColorU32(which));
        internal static readonly Vector4 Stop = new(0.78f, 0.14f, 0.16f, 1f);
        internal static readonly Vector4 StopHover = new(0.92f, 0.22f, 0.24f, 1f);

        private bool syncOpen;
        private Vector2 sizeLeast, sizeMost;
        private const float MinZoom = 0.7f, MaxZoom = 2.5f;
        private const string ZoomKey = "GrabbySlappy";   // (its entry in WindowZooms: the window's id, as the other windows' are)
        private float kept = -1f;      // (how big it's drawn - Ctrl + the wheel; -1: not read from the config yet)
        private double scaleNoticeUntil;
        private string scalePercent = string.Empty;
        private int keysDrawnFrame;  // (the frame the keybinds tab caught keys in - not caught twice)

        // Use the previous frame's measured bounds when dragging a window edge.
        public override void PreDraw() {
            // (the Dalamud theme's own window and title bar, as the other windows)
            ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
            if(sizeMost.X > 0f) ImGui.SetNextWindowSizeConstraints(sizeLeast, sizeMost);
            foldHoveredBefore = foldHovered;
            foldHovered = null;
        }

        public override void PostDraw() => ImGui.PopStyleColor();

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
        public override void OnOpen() {
            syncOpen = false;
            lastSyncState = null;
            draftOrder = null;
            draggingSection = -1;
            // (the first time: the introduction over it)
            if(!plugin.config.IntroSeen) plugin.introWindow.IsOpen = true;
        }

        /// <summary>A row's card behind something else (the Quick Bar): the same back, the same strip of colour.</summary>
        internal static void CardBack(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 accent) {
            draw.AddRectFilled(min, max, ImGui.GetColorU32(PanelBackground), 10 * Scale);
            draw.AddRectFilled(min, new Vector2(min.X + 3 * Scale, max.Y), ImGui.GetColorU32(accent), 10 * Scale, ImDrawFlags.RoundCornersLeft);
        }

        // (the rows' buttons: the Quick Bar reads them here too - one added to a row can go on it, nothing else to do)
        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] TogetherTiles(Plugin plugin) => new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
            ("hold", FontAwesomeIcon.HandHoldingHeart, "牵手", plugin.AnyHandHeld(), plugin.HoldCommand, "牵起目标的手（5 米内）——再按一次：松手。没有目标时：松开所有人。（/slappy hold）"),
            ("carry", FontAwesomeIcon.PeopleCarry, "抱起", plugin.carries.Exists(c => c.On), () => plugin.CarryCommand(), "抱起目标（站在对方旁边）——配对玩家会先征求同意，也可以是 NPC，最多同时抱四个。\n对着已抱着的人使用：放下。没有目标时：打开你抱着谁的列表。（/slappy carry）"),
            // (Tail Drag: hidden from the main window for now - /slappy tail and its keybind still work)
            // ("tail", FontAwesomeIcon.Paw, "牵尾拖动", plugin.tailDrag != null, plugin.TailDragCommand, "一只手抓住目标的尾巴（站在对方旁边）——走动时会牵着尾巴拖走对方。\n配对玩家会先征求同意，NPC 直接生效。再按一次：松手。（/slappy tail）"),
            ("kiss", FontAwesomeIcon.Kiss, "亲吻目标", plugin.kissTimedOn != 0 && plugin.kissTimedEnd != DateTime.MaxValue, plugin.KissTargetCommand, "与身旁的目标轻轻一吻——配对玩家会先征求同意，除非对方始终允许你。（/slappy kiss target）"),
            ("hug", FontAwesomeIcon.Heart, "拥抱", plugin.hugOn != 0, plugin.HugCommand, "从你站的位置伸臂抱住目标——再按一次：松开。（/slappy hug）"),
            ("leash", FontAwesomeIcon.Link, "牵引绳", plugin.leashLines.Count > 0 || plugin.leashCarry, () => plugin.LeashCommand(null), "选一条牵引绳拿在手里，然后按住 Ctrl 或 Alt 点击近处的人把它扣上。（/slappy leash）"),
        };

        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] FunTiles(Plugin plugin) => new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
            ("fight", FontAwesomeIcon.FistRaised, "打斗", plugin.fightOn, () => plugin.FightCommand(string.Empty), "与目标打一场——或打开打斗菜单。（/slappy fight）"),
            ("phone", FontAwesomeIcon.MobileAlt, "手机", plugin.phoneUp, plugin.PhoneCommand, "手里拿一台手机——自拍、后置摄像头，或看自己拿着它。（/slappy phone）"),
            ("dangle", FontAwesomeIcon.Feather, "布娃娃", (plugin.config.DangleParts & LooseAll) != 0, plugin.dangleWindow.Toggle, "选择哪些肢体松垂。（/slappy dangle）"),
            ("balloon", BalloonIcon, "气球", plugin.leashLines.Exists(l => l.Balloon), plugin.BalloonButton, "用绳子把你的目标拴在你手上方，像气球一样飘着——可以是 NPC 或配对玩家。\n没有选中目标时：打开气球窗口。（/slappy balloon）"),
        };

        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] CharacterTiles(Plugin plugin) => new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
            ("face", FontAwesomeIcon.Smile, "表情", plugin.mainConfig.IdleFace != 0, plugin.idleFaceWindow.Toggle, "选择平时保持的待机表情（非 DPS 时也会生效），附近的配对玩家也能看到。（/slappy faces 或 /slappy face <名称>）"),
            ("signs", FontAwesomeIcon.HandPaper, "手势", plugin.characterSign.Kind != Gesture.None, plugin.signsWindow.Toggle, "抬起单手或双手做出手势。（/slappy signs 或 /slappy sign <名称>）"),
            ("props", FontAwesomeIcon.GlassMartiniAlt, "RP 道具", plugin.RpAnyMine, plugin.rpWindow.Toggle, "饮品、零食、烟具、球类、摄像机等：拿在手里并使用它们。（/slappy props）"),
            ("status", FontAwesomeIcon.CommentDots, "状态", plugin.myStatus != 0, plugin.statusWindow.Toggle, "在名字上方显示状态（暂离、摸鱼等），附近的配对玩家也能看到。（/slappy status 或 /slappy status <名称>）"),
        };

        /// <summary>A button as it is now: waiting for an answer - or missing a target.</summary>
        internal static (bool Waiting, bool Missing) TileNow(Plugin plugin, string id, bool lit) {
            var waiting = id == "carry" && plugin.carries.Exists(c => !c.On && c.To.Length > 0) ||
                id == "kiss" && plugin.kissTimedOn != 0 && plugin.kissTimedEnd == DateTime.MaxValue;
            var needsTarget = id == "kiss" && plugin.kissTimedOn == 0 || id is "hug" or "tail" && !lit;
            return (waiting, needsTarget && Targets.Target == null);
        }

        /// <summary>A DPS spot as its row has it: its letter and its name.</summary>
        internal static (string Letter, string Name) Spot(int which) {
            foreach(var spot in CompactSpots) if(spot.Which == which) return (spot.Letter, spot.Name);
            return ("?", DpsNames[which]);
        }

        internal static bool TileOnTarget(string id) => id is not ("phone" or "dangle" or "leash" or "face" or "signs" or "props" or "status");

        internal static int TileKeyCombo(Plugin plugin, string id) => id switch {
            "hold" => plugin.config.HoldHandsKey, "carry" => plugin.config.CarryKey, "tail" => plugin.config.TailDragKey, "kiss" => plugin.config.LipKissKey,
            "hug" => plugin.config.HugKey, "leash" => plugin.config.LeashKey, _ => 0
        };

        public override void Draw() {
            var config = plugin.config;
            var changed = false;
            var style = ImGui.GetStyle();
            // ---- the window: as wide as it's dragged - what fits shows more (icons; their names too; then Together
            // and Fun side by side), as tall as what's in it. The text: Dalamud's own size - and Ctrl + the wheel on top, kept
            // (none kept yet: the size last picked for any window, as the other windows open)
            var left = ImGui.GetCursorPosX();
            var padding = style.WindowPadding;
            var size = ImGui.GetWindowSize();
            changed |= plugin.pairSizing.BeginFrame(size.Y, ImGui.IsMouseDown(ImGuiMouseButton.Left));
            if(kept < 0) kept = Math.Clamp(config.WindowZooms.TryGetValue(ZoomKey, out var savedZoom) ? savedZoom : config.LastWindowZoom, MinZoom, MaxZoom);
            if(ZoomDrag.Wheel(ref kept, MinZoom, MaxZoom)) {
                config.WindowZooms[ZoomKey] = config.LastWindowZoom = kept;
                changed = true;
                scalePercent = $"{MathF.Round(kept * 100)}%";
                scaleNoticeUntil = ImGui.GetTime() + 1.4;
            }
            UiZoom = kept;
            ImGui.SetWindowFontScale(1f);
            using var zoomed = SharpFonts.Begin(kept);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, style.FramePadding * kept);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, style.ItemSpacing * kept);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, style.ItemInnerSpacing * kept);
            ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, style.CellPadding * kept);
            ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, style.IndentSpacing * kept);
            ImGui.PushStyleVar(ImGuiStyleVar.GrabMinSize, style.GrabMinSize * kept);
            var tiles = TogetherTiles(plugin);
            var fun = FunTiles(plugin);
            var character = CharacterTiles(plugin);
            var togetherWide = TileRowWidth(tiles, true);
            var funWide = TileRowWidth(fun, true);
            var footer = 56 * Scale + (plugin.IsDev() ? 6 : 5) * 30 * Scale + 70 * Scale + 30 * Scale;
            var least = MathF.Max(MathF.Max(footer, DpsRowWidth(false)), MathF.Max(MathF.Max(TileRowWidth(tiles, false), TileRowWidth(fun, false)), 330 * Scale));

            var sideWide = MathF.Max(togetherWide + BlockGap + funWide, least);
            var layout = Math.Clamp(size.X - padding.X * 2, least, sideWide);
            plugin.layoutLeft = left;
            if(!string.IsNullOrEmpty(plugin.hookProblem)) {
                ExpressionNotice(layout, "抓取功能已关闭", plugin.hookProblem);
                ImGui.Spacing();
            }
            // (a key being set from a button's right-click: caught here, the keybinds tab not open - and a mouse button just
            // set let go of: till then no key's button takes a click)
            if(plugin.CapturingKey != 0 || plugin.CaptureMouseGuard > 0) UpdateKeyCapture(config);

            if(!MainLayout.Valid(config.SectionOrder)) config.SectionOrder = MainLayout.Default();
            if(draftOrder != null) changed |= EditBar(layout);
            var editing = draftOrder != null;
            var order = draftOrder ?? config.SectionOrder;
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
                switch(section) {
                    case MainSection.Toolbar:
                        changed |= CompactToolbar(layout, i == order.Length - 1);
                        break;
                    case MainSection.RightNow:
                        DrawRightNow();
                        break;
                    case MainSection.Together:
                    case MainSection.Fun:
                        if(!editing && layout >= sideWide - 1f && i + 1 < order.Length && MainLayout.ShareRow(section, order[i + 1])) {
                            var top = ImGui.GetCursorScreenPos();
                            var available = layout - BlockGap;
                            var first = section == MainSection.Together ? togetherWide : funWide;
                            var share = MathF.Round(available * first / (togetherWide + funWide));
                            DrawActions(section, share);
                            ImGui.SetCursorScreenPos(top + new Vector2(share + BlockGap, 0));
                            DrawActions(order[++i], available - share);
                            ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + RowHeight + BlockGap));
                            DrawCharacter();
                        } else {
                            DrawActions(section, layout);
                            if(section == MainSection.Fun) DrawCharacter();
                        }
                        break;
                    case MainSection.Dps:
                        changed |= DpsRow(layout, layout >= DpsRowWidth(true));
                        break;
                    case MainSection.Sync:
                        DrawSyncCard();
                        break;
                }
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
                if(nudgeFrom >= 0) MainLayout.Move(order, nudgeFrom, nudgeFrom + nudgeBy);
                if(moving >= 0 && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                    if(ImGui.IsMouseReleased(ImGuiMouseButton.Left)) MainLayout.Move(order, moving, target);
                    draggingSection = -1;
                }
            }

            // (your own character's: the face, the signs, the props, the status - a row of its own under Fun, its own colour)
            void DrawCharacter() => TileRow("character", "角色", Violet, VioletLit, character, layout, layout >= TileRowWidth(character, true) - 1f);

            void DrawActions(MainSection section, float width) {
                if(section == MainSection.Together)
                    TileRow("together", "同行", Coral, CoralLit, tiles, width, width >= togetherWide - 1f);
                else TileRow("fun", "娱乐", Teal, TealLit, fun, width, width >= funWide - 1f);
            }

            void DrawRightNow() {
                var stopWidth = ImGui.CalcTextSize("全部停止").X + 42 * Scale;
                BeginCard(Coral);
                var cardStartY = ImGui.GetCursorPosY();
                nowRight = CardInsetLeft + layout - CardInset * 2 - stopWidth - 12 * Scale;
                var anything = false;
                anything |= NowHands();
                // (each with its x: that one over)
                if(plugin.kissTimedOn != 0 && plugin.kissTimedEnd == DateTime.MaxValue) {
                    if(NowRow(FontAwesomeIcon.Clock, "亲吻", $"等待 {plugin.NameOf(plugin.kissTimedOn)} 回应", null, "kissnow")) plugin.EndKissFromUi();
                    anything = true;
                } else if(plugin.KissingNow(out var kissed)) { if(NowRow(FontAwesomeIcon.Kiss, "亲吻", plugin.NameOf(kissed), null, "kissnow")) plugin.EndKissFromUi(); anything = true; }
                if(plugin.hugOn != 0) { if(NowRow(FontAwesomeIcon.Heart, "拥抱", plugin.NameOf(plugin.hugOn), null, "hugnow")) plugin.HugRelease(); anything = true; }
                foreach(var c in plugin.carries.ToArray()) { if(NowRow(c.On ? FontAwesomeIcon.PeopleCarry : FontAwesomeIcon.Clock, c.On ? "抱起中" : "抱起", (c.On ? "" : "等待 ") + (c.Name.Length > 0 ? c.Name : plugin.NameOf(c.Target)), null, $"carry{c.Target:X}")) plugin.CarryStopOne(c, string.Empty); anything = true; }
                foreach(var l in plugin.leashLines.ToArray()) { if(NowRow(FontAwesomeIcon.Link, "牵引绳", $"拴着 {plugin.NameOf(l.Actor)}", null, $"leash{l.Actor:X}{l.Slot}")) plugin.UnclipLeash(l.Actor); anything = true; }
                if(plugin.leashLines.Count == 0 && plugin.leashCarry) { if(NowRow(FontAwesomeIcon.Link, "牵引绳", "拿在手里", null, "leashcarry")) { plugin.HideMyLeashNow(); plugin.leashCarry = false; } anything = true; }
                if(plugin.fightOn) { if(NowRow(FontAwesomeIcon.FistRaised, "打斗", "正在进行", null, "fightnow")) plugin.FightCommand("leave"); anything = true; }
                if(plugin.phoneUp) { if(NowRow(FontAwesomeIcon.MobileAlt, "手机", "拿在手里", null, "phonenow")) plugin.PutPhoneAway(); anything = true; }
                var animOn = plugin.AnimOn;
                var animShown = NowAnimation(animOn);
                anything |= animOn;
                if(plugin.RpMineNamed() is { Length: > 0 } props) { if(NowRow(FontAwesomeIcon.Smoking, "道具", props, null, "propsnow")) plugin.PutPropsAway(false); anything = true; }
                if(plugin.HoldingToys) { if(NowRow(FontAwesomeIcon.HandHolding, "玩具", plugin.toyInHand[0] >= 0 && plugin.toyInHand[1] >= 0 ? "双手握持" : "握在手里", null, "toysnow")) plugin.toyInHand[0] = plugin.toyInHand[1] = -1; anything = true; }
                var remoteRow = 0;
                foreach(var (label, stop) in plugin.RemoteToyRows()) { if(NowRow(FontAwesomeIcon.Bolt, "玩具遥控", label, null, $"remotenow{remoteRow++}")) stop(); anything = true; }
                if((config.DangleParts & LooseAll) != 0) { if(NowRow(FontAwesomeIcon.Feather, "布娃娃", "肢体松垂中", null, "danglenow")) { config.DangleParts = 0; changed = true; } anything = true; }
                if(!anything) {
                    var dps = plugin.GrabbingTits;
                    if(plugin.dpsNow.Length > 0 && SelfActor() is { } me) {
                        foreach(var pair in plugin.dpsNow)
                            if(pair.From == me.Address || pair.On == me.Address) { dps = true; break; }
                    }
                    if(dps || !animShown) {
                        ImGui.AlignTextToFramePadding();
                        ImGui.TextColored(dps ? Amber : Muted, dps ? "DPS 进行中" : "当前无进行中的互动");
                    }
                    anything = dps;
                }
                if(!animShown && plugin.AnimIdle() is { } idle) NowRow(FontAwesomeIcon.Film, "动画", idle, null);
                var rowsEnd = ImGui.GetCursorPosY();
                var height = MathF.Max(rowsEnd - cardStartY - style.ItemSpacing.Y, 30 * Scale);
                ImGui.SetCursorPos(new Vector2(CardInsetLeft + layout - CardInset * 2 - stopWidth, cardStartY));
                if(StopButton(new Vector2(stopWidth, height), anything)) StopAll();
                if(ImGui.IsItemHovered()) PluginTip.Show("全部停止", "结束当前所有互动，包括 DPS、牵引绳与打斗。（/slappy stop）", ("全部停止", "左键"));
                ImGui.SetCursorPosY(MathF.Max(rowsEnd, cardStartY + height + style.ItemSpacing.Y));
                EndCard(layout);
            }

            void DrawSyncCard() {
                // (its row the same folded or not - how many pairs near you, connected and how many online, in green; unfolded:
                // the settings under it)
                CompactSync(layout);
                if(syncOpen) {
                    BeginCard(Sky);
                    // (in one column as wide as the card's inside: the drop-downs and fields that run to the edge stop at the
                    // card's edge, not the window's)
                    ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(style.CellPadding.X, 0));
                    var fitted = ImGui.BeginTable("##synccard", 1, ImGuiTableFlags.None, new Vector2(layout - CardInset * 2, 0));
                    ImGui.PopStyleVar();
                    if(fitted) {
                        ImGui.TableNextColumn();
                        changed |= plugin.DrawSyncSettings();
                        ImGui.EndTable();
                    }
                    EndCard(layout);
                }
            }

            if(changed) plugin.Save();
            // Subtract only the list viewport. Cards above and below Sync keep their measured heights.
            var view = ImGui.GetMainViewport();
            var tall = ImGui.GetCursorPosY() + padding.Y;
            Flags = tall > view.Size.Y && !ImGui.GetIO().KeyCtrl ? Flags & ~ImGuiWindowFlags.NoScrollWithMouse : Flags | ImGuiWindowFlags.NoScrollWithMouse;
            var wanted = new Vector2(MathF.Round(layout + padding.X * 2), MathF.Round(MathF.Min(tall, view.Size.Y)));
            var bounds = plugin.pairSizing.Measure(tall,view.Size.Y);
            sizeLeast = new Vector2(MathF.Ceiling(least + padding.X * 2), bounds.Min);
            sizeMost = new Vector2(MathF.Ceiling(sideWide + padding.X * 2), bounds.Max);
            if(MathF.Abs(size.X - wanted.X) > 1f || size.Y != wanted.Y) {
                // (only a side that's really off - the width as it was dragged, else it creeps a pixel each time)
                ImGui.SetWindowSize(new Vector2(MathF.Abs(size.X - wanted.X) > 1f ? wanted.X : size.X, wanted.Y));
                // (made wider - Dalamud's text made bigger, say - on the screen before: moved left just enough to stay on it)
                var at = ImGui.GetWindowPos();
                var right = view.Pos.X + view.Size.X;
                if(wanted.X > size.X + 1f && at.X + size.X <= right + 1f && at.X + wanted.X > right)
                    ImGui.SetWindowPos(new Vector2(MathF.Max(view.Pos.X, right - wanted.X), at.Y));
            }
            ImGui.PopStyleVar(6);
            UiZoom = 1f;
            DrawScaleNotice();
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
            var unit = MathF.Min(20 * UiScale, MathF.Min(size.X / 14, size.Y / 6));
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

        /// <summary>STOP ALL: everything lets go - DPS, the phone, dangling limbs (the penis's too - the dynamic penis has
        /// it now), a fight too.</summary>
        private void StopAll() {
            plugin.LetGoOfEverything("settings button");
            if(plugin.phoneUp) plugin.PutPhoneAway();
            plugin.PutPropsAway();
            // (your sign and your face too - unless they're set to be kept)
            if(!plugin.mainConfig.PreserveSign) plugin.LowerSign();
            if(!plugin.mainConfig.PreserveEmotion && (plugin.mainConfig.IdleFace != 0 || plugin.mainConfig.IdleFaceMouth != 0)) {
                plugin.WearIdleFace(0);
                plugin.mainConfig.IdleFaceMouth = 0;
                plugin.Save();
            }
            // (the limbs stop hanging loose - all of them)
            if((plugin.config.DangleParts & LooseAll) != 0 && !plugin.config.PermaDangle) { plugin.config.DangleParts = 0; plugin.Save(); }
            if(plugin.fightOn) plugin.FightCommand("leave");
            Say("[Slappy & Grabby] 已全部停止。");
        }

        // ---------------------------------------------------------------- the rows: small buttons

        private static readonly (int Which, string Letter, string Name)[] CompactSpots = { (0, "阴", "阴部"), (1, "后", "后庭"), (2, "口", "口部"), (DpsTits, "胸", "乳交"), (DpsLeftHand, "左", "左手"), (DpsRightHand, "右", "右手") };

        /// <summary>The plugin's on / off switch (its version on hover) - in the footer, big window and small.</summary>
        private bool OnOffSwitch(Vector2 switchAt) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var switchSize = new Vector2(44 * Scale, 20 * Scale);
            ImGui.SetCursorScreenPos(switchAt);
            if(ImGui.InvisibleButton("##compacton", switchSize)) { config.Enabled = !config.Enabled; changed = true; }
            Tip($"整个插件开或关。（版本 {BuildVersion}）");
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

        private int draggingSection = -1;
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
            if(save) plugin.config.SectionOrder = draftOrder!;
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
            var count = plugin.IsDev() ? 6 : 5;
            ImGui.SetCursorScreenPos(new Vector2(top.X + layout - linkWidth - count * (round + 5 * Scale), top.Y + (height - round) / 2));
            if(plugin.IsDev()) {
                if(RoundIcon("dev", FontAwesomeIcon.Wrench, round)) plugin.devWindow.Toggle();
                if(ImGui.IsItemHovered()) PluginTip.Action("开发者工具");
                ImGui.SameLine(0, 5 * Scale);
            }
            if(RoundIcon("layout", FontAwesomeIcon.Edit, round)) {
                Array.Clear(editHeight);
                draftOrder = (MainSection[])plugin.config.SectionOrder.Clone();
            }
            if(ImGui.IsItemHovered()) PluginTip.Action("编辑布局");
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("quickbar", FontAwesomeIcon.GripHorizontal, round)) plugin.QuickBarToggle();
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) plugin.quickBarWindow.OpenFor(-1);
            if(ImGui.IsItemHovered()) PluginTip.Show(null, null, (plugin.mainConfig.QuickBar.On ? "隐藏快捷栏" : "显示快捷栏", "左键"), ("快捷栏设置", "右键"));
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("stats", FontAwesomeIcon.ChartBar, round)) plugin.statsWindow.Toggle();
            if(ImGui.IsItemHovered()) PluginTip.Action("你的统计");
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("keys", FontAwesomeIcon.Keyboard, round)) plugin.optionsWindow.ShowKeys();
            if(ImGui.IsItemHovered()) PluginTip.Action("按键");
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("settings", FontAwesomeIcon.Cog, round)) plugin.optionsWindow.Toggle();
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

        /// <summary>A row's card: its colour, its icon and its title. Returns where its buttons start and how tall it is.</summary>
        private static (Vector2 Start, float Height) RowBegin(string title, FontAwesomeIcon? icon, Vector4 accent, float width) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            var height = RowHeight;
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(PanelBackground), 10 * Scale);
            draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(accent), 10 * Scale, ImDrawFlags.RoundCornersLeft);
            var x = CardInset;
            if(icon is { } i) { IconText(draw, at + new Vector2(x + 7 * Scale, height / 2), i, accent, 0.9f); x += 20 * Scale; }
            var size = ImGui.GetFontSize() * 1.05f;
            BigText(draw, at + new Vector2(x, (height - size) / 2), title, accent, 1.05f);
            return (at + new Vector2(RowLead(title, icon != null), 0), height);
        }

        // (where a row's buttons start: past its icon and its title)
        private static float RowLead(string title, bool icon) => CardInset + (icon ? 20 * Scale : 0f) + ImGui.CalcTextSize(title).X * 1.05f + 12 * Scale;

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

        /// <summary>A small round button: an icon (or a letter) - lit while going.</summary>
        private static bool RoundTile(string id, FontAwesomeIcon? icon, string? letter, float size, bool lit, Vector4 accent, Vector4 litColour) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##rtile" + id, new Vector2(size, size));
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = lit ? (hovered ? litColour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : litColour) : hovered ? TileHover : TileBg;
            draw.AddCircleFilled(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(bg), 24);
            if(icon is { } i) IconText(draw, at + new Vector2(size / 2, size / 2), i, lit ? White : accent, 0.95f);
            else if(letter != null) {
                var text = ImGui.CalcTextSize(letter) * 1.05f;
                BigText(draw, at + (new Vector2(size, size) - text) / 2, letter, lit ? White : Soft, 1.05f);
            }
            return pressed;
        }

        /// <summary>The heart's button: its buttons out (Cum, Clean up) - or away again. Lit while it's out.</summary>
        private bool HeartRound(string id, float size) {
            var lit = plugin.heartForced;
            var pressed = RoundTile("heart" + id, FontAwesomeIcon.Heart, null, size, lit, DpsPink, DpsPinkLit);
            Tip(lit ? "心形：收起（/slappy climax）" : "心形及其按钮——射精、清理（/slappy climax）");
            if(pressed) plugin.HeartToggle();
            return pressed;
        }

        private void TileRow(string id, string title, Vector4 accent, Vector4 lit, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] tiles, float width, bool names) {
            var rowAt = ImGui.GetCursorScreenPos();
            var (start, height) = RowBegin(title, id switch { "together" => FontAwesomeIcon.UserFriends, "character" => FontAwesomeIcon.UserCircle, _ => FontAwesomeIcon.Gamepad }, accent, width);
            var lead = ActionLead;
            start.X = rowAt.X + lead;
            var w = (width - lead - CardInset - (tiles.Length - 1) * 6 * Scale) / tiles.Length;
            if(id == "character") w = MathF.Min(w, 150 * Scale);   // (a row of one or two: not one button the whole way across)
            var round = 30 * Scale;
            var x = 0f;
            foreach(var t in tiles) {
                ImGui.SetCursorScreenPos(start + new Vector2(x, (height - round) / 2));
                var (waiting, missing) = TileNow(plugin, t.Id, t.Lit);
                if(ActionTile(id + t.Id, waiting ? FontAwesomeIcon.Clock : t.Icon, names ? t.Label : null,
                    new Vector2(w, round), t.Lit || waiting, accent, lit, missing, coloured: true) && plugin.quickDrag == null) t.Do();   // (dragged to the Quick Bar and back: not a click)
                plugin.QuickDragSource("main:" + t.Id);
                if(ImGui.IsItemHovered()) {
                    var key = TileKeyCombo(plugin, t.Id);
                    var target = TileOnTarget(t.Id) ? Targets.Target : null;
                    var heading = target == null ? t.Label : $"{t.Label} - 目标：{target.Name.TextValue}";
                    var detail = waiting ? "正在等待对方回应。\n" + t.Tip : missing ? "请先选中一名目标。\n" + t.Tip : t.Tip;
                    var menu = TileKey(t.Id) == 0 ? "命令" : "按键与命令";
                    if(key != 0) PluginTip.Show(heading, detail, (t.Label, "左键"), ("按键", Plugin.ComboLabel(key)), (menu, "右键"));
                    else PluginTip.Show(heading, detail, (t.Label, "左键"), (menu, "右键"));
                }
                BindPopup(t.Id, t.Label, TileKey(t.Id), TileCommand(t.Id));
                x += w + 6 * Scale;
            }
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + height + BlockGap));
        }

        private static readonly bool CharacterRowShown = true;
        private static float ActionLead => MathF.Max(MathF.Max(RowLead("同行", true), CharacterRowShown ? RowLead("角色", true) : 0f), RowLead("DPS（18+）", true)) + 14 * Scale;

        private static float TileRowWidth((string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] tiles, bool names) {
            var widest = 30 * Scale;
            if(names) foreach(var t in tiles) widest = MathF.Max(widest, ImGui.CalcTextSize(t.Label).X + 34 * Scale);
            return ActionLead + CardInset + tiles.Length * widest + (tiles.Length - 1) * 6 * Scale;
        }

        internal static readonly Vector4 ActionBackground = new(0.11f, 0.11f, 0.12f, 0.82f);
        internal static Vector4 ActionHover(bool pressed) => Vector4.Lerp(ActionBackground, White, pressed ? 0.08f : 0.16f);

        internal static bool ActionTile(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
            bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = false) {
            var pressed = ActionButton("##action" + id,icon,text,size,lit,accent,fill,missing,coloured);
            PanelOutline(lit);   // (as the panels' - the ground under it can be as dark as the button)
            return pressed;
        }

        internal static bool ActionButton(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
            bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = true) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton(id, size);
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            // (coloured - Together, Fun, as the released build: lit, the whole button in its colour; else the icon in it)
            var bg = lit ? (coloured ? fill : Vector4.Lerp(new Vector4(0.10f, 0.10f, 0.11f, 1f), fill, 0.64f)) : ActionBackground;
            if(hovered) bg = lit ? Vector4.Lerp(bg, White, ImGui.IsItemActive() ? 0.08f : 0.16f) : ActionHover(ImGui.IsItemActive());
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), 5 * Scale);
            if(hovered || lit) draw.AddRect(at, at + size, ImGui.GetColorU32(lit ? accent : White with { W = 0.35f }), 5 * Scale);
            var color = missing && !hovered ? Muted : lit || hovered ? White : Soft;
            var labelSize = text == null ? Vector2.Zero : ImGui.CalcTextSize(text);
            var center = at + size / 2;
            if(icon is { } glyph) {
                var iconColor = coloured && !lit ? accent : color;
                IconText(draw, center - new Vector2(text == null ? 0 : (labelSize.X + 6 * Scale) / 2, 0), glyph, iconColor, 0.92f);
                center.X += 11 * Scale;
            }
            if(text != null) draw.AddText(center - labelSize / 2, ImGui.GetColorU32(color), text);
            return pressed;
        }

        private static float RoleWidth => MathF.Max(ImGui.CalcTextSize("攻").X, ImGui.CalcTextSize("受").X) + 12 * Scale;
        private static float DpsControls => ActionLead + 38 * Scale + 2 * RoleWidth + 10 * Scale;
        // (the buttons at the DPS row's right: its settings - and Plappy's library, only while it runs)
        private float DpsRight => (plugin.PluginHere(Plappy).Opens ? 76 : 42) * Scale;
        private float DpsRowWidth(bool names) {
            var cell = 24 * Scale;
            if(names) foreach(var spot in DpsShortSpots) cell = MathF.Max(cell, ImGui.CalcTextSize(spot).X + 6 * Scale);
            return DpsControls + CompactSpots.Length * cell + (CompactSpots.Length - 1) * 4 * Scale + DpsRight;
        }

        private static bool CompactRoleSwitch(Vector2 at, float height, ref bool bottom) {
            var width = RoleWidth + Scale;
            var segment = new Vector2(width, height);
            var size = new Vector2(2 * width, height);
            var draw = ImGui.GetWindowDrawList();
            var previous = bottom;
            var hovered = -1;
            for(var i = 0; i < 2; i++) {
                var bot = i == 1;
                ImGui.SetCursorScreenPos(at + new Vector2(i * width, 0));
                if(ImGui.InvisibleButton(bot ? "##actionrolebot" : "##actionroletop", segment)) bottom = bot;
                if(ImGui.IsItemHovered()) {
                    hovered = i;
                    PluginTip.Action(bot ? "受（被目标）" : "攻（对目标）");
                }
            }

            var track = new Vector4(0.09f, 0.085f, 0.08f, 0.94f);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(track), height / 2);
            draw.AddRect(at, at + size, ImGui.GetColorU32(Amber with { W = hovered >= 0 ? 0.85f : 0.4f }), height / 2, ImDrawFlags.None, Scale);
            var inset = new Vector2(2 * Scale);
            var selected = at + new Vector2(bottom ? width : 0, 0);
            draw.AddRectFilled(selected + inset, selected + segment - inset, ImGui.GetColorU32(Amber), height / 2 - inset.Y);
            for(var i = 0; i < 2; i++) {
                var text = i == 0 ? "攻" : "受";
                var color = (i == 1) == bottom ? track with { W = 1f } : hovered == i ? White : Soft;
                var origin = at + new Vector2(i * width, 0) + (segment - ImGui.CalcTextSize(text)) / 2;
                draw.AddText(origin, ImGui.GetColorU32(color), text);
            }
            return previous != bottom;
        }

        private bool DpsRow(float width, bool names) {
            var config = plugin.config;
            var rowAt = ImGui.GetCursorScreenPos();
            var changed = false;
            var (_, rowHeight) = RowBegin("DPS（18+）", FontAwesomeIcon.Fire, Amber, width);
            var height = 30 * Scale;
            var top = rowAt.Y + (rowHeight - height) / 2;
            {
                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + ActionLead, top));
                if(ActionTile("heartcompact", FontAwesomeIcon.Heart, null, new Vector2(height), plugin.heartForced, DpsPink, DpsPinkLit))
                    plugin.HeartToggle();
                if(ImGui.IsItemHovered()) PluginTip.Action(plugin.heartForced ? "隐藏高潮心形按钮" : "显示高潮心形按钮");
                changed |= CompactRoleSwitch(new Vector2(rowAt.X + ActionLead + 38 * Scale, top), height, ref config.CompactBottom);
                var bottom = config.CompactBottom;
                var key = bottom ? "r" : "g";
                var gap = 4 * Scale;
                var cell = (width - DpsControls - DpsRight - (CompactSpots.Length - 1) * gap) / CompactSpots.Length;
                for(var i = 0; i < CompactSpots.Length; i++) {
                    var (which, letter, name) = CompactSpots[i];
                    var lit = (bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which)) || (which == DpsTits && plugin.GrabbingTits);
                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X + DpsControls + i * (cell + gap), top));
                    if(ActionTile($"dps{key}{which}", null, names ? DpsShortSpots[which] : letter, new Vector2(cell, height), lit, Amber, AmberLit) && plugin.quickDrag == null)
                        DpsSpotClicked(which, bottom);
                    plugin.QuickDragSource($"dps:{(bottom ? "bot" : "top")}:{which}");
                    if(ImGui.IsItemHovered()) PluginTip.Show(name, DpsCommandText(which, bottom), (bottom ? "受" : "攻", "左键"), ("命令", "右键"));
                    BindPopup($"{key}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                DpsPartPicker();
            }
            if(plugin.PluginHere(Plappy).Opens) {
                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + width - 70 * Scale, top));
                if(ActionTile("plappy", FontAwesomeIcon.Film, null, new Vector2(height), plugin.AnimOn || plugin.AnimAsks().Count > 0, Amber, AmberLit)) OpenPlugin(Plappy);
                if(ImGui.IsItemHovered()) PluginTip.Show("Plappy", "Plappy 动作库：挑选双人动画并与配对玩家一起播放——再次点击关闭。（/plappy）", ("打开 Plappy", "左键"), ("命令", "右键"));
                BindPopup("plappy", "Plappy", 0, TileCommand("plappy"));
            }
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X + width - 36 * Scale, top));
            if(ActionTile("dpssettings", FontAwesomeIcon.SlidersH, null, new Vector2(height), false, Amber, AmberLit)) plugin.OpenDps(true);
            if(ImGui.IsItemHovered()) PluginTip.Action("DPS 设置");
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + rowHeight + BlockGap));
            return changed;
        }

        private string? lastSyncState, lastOnlineCount;
        private string connectedLabel = "已连接";
        private double? syncTransitionStart;

        /// <summary>The folded Sync: how many pairs are near you, and the connection at the right.</summary>
        private void CompactSync(float width) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var rowAt = ImGui.GetCursorScreenPos();
            var near = 0;
            foreach(var remote in plugin.remotes.Values) if(remote.Owner != 0) near++;
            var (_, height) = CompactRowBegin("sync", $"同步（{near}）", FontAwesomeIcon.Wifi, Sky, ref syncOpen, width, ref changed);
            var enabled = config.Enabled && config.SyncEnabled;
            if(enabled) plugin.KeepOnlineCount();
            var state = !config.Enabled ? "Slappy 已关闭" : !config.SyncEnabled ? "离线" : plugin.SyncStatus;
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
                var count = plugin.onlineText;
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

        // ---------------------------------------------------------------- right-click: the button's key and command

        private static int TileKey(string id) => id switch { "hold" => 5, "carry" => 13, "tail" => 23, "kiss" => 15, "hug" => 16, "leash" => 14, _ => 0 };
        private static string TileCommand(string id) => id switch {
            "hold" => "/slappy hold", "carry" => "/slappy carry", "tail" => "/slappy tail", "kiss" => "/slappy kiss target", "hug" => "/slappy hug",
            "leash" => "/slappy leash", "fight" => "/slappy fight", "phone" => "/slappy phone", "dangle" => "/slappy dangle", "balloon" => "/slappy balloon", "face" => "/slappy faces", "signs" => "/slappy signs", "props" => "/slappy props", "status" => "/slappy status", "plappy" => "/plappy", _ => string.Empty,
        };
        private static string DpsCommandText(int which, bool bottom) =>
            $"/slappy {(bottom ? "bot" : "top")} {(which switch { 0 => "pussy", 1 => "butthole", 2 => "mouth", DpsLeftHand => "lhand", DpsTits => "tits", _ => "rhand" })}";

        /// <summary>(The climax heart) its popup, opened by a right-click: the heart's, Cum's or Aimed cum's keybind and command.</summary>
        internal void HeartBindPopup(string popup, int which) {
            if(!PluginTip.BeginPopup(popup)) return;
            plugin.heartBindDrawnFrame = ImGui.GetFrameCount();
            var config = plugin.config;
            var (name, command) = which switch { 20 => ("单独高潮", "/slappy cum"), 21 => ("定向射精", "/slappy cum aim"), _ => ("DPS 高潮", "/slappy dps climax") };
            ImGui.TextColored(Soft, name);
            ImGui.Separator();
            if(plugin.CapturingKey != 0 || plugin.CaptureMouseGuard > 0) UpdateKeyCapture(config);
            if(ImGui.BeginTable("##heartbindtable", 4, ImGuiTableFlags.SizingFixedFit)) {
                ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
                ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
                ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 1);
                ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
                var none = false;
                var changed = which switch {
                    20 => KeyRow(20, "按键", ref config.CumKey, true, false, ref none, "仅自己高潮。"),
                    21 => KeyRow(21, "按键", ref config.CumAimKey, true, false, ref none, "随后点击要射向的位置。"),
                    _ => KeyRow(19, "按键", ref config.ClimaxKey, true, false, ref none, "在 DPS 中：让同场所有人一起高潮；否则只让自己高潮。"),
                };
                ImGui.EndTable();
                if(changed) plugin.Save();
            }
            ImGui.Spacing();
            ImGui.TextColored(Muted, "命令：");
            ImGui.SameLine();
            ImGui.TextUnformatted(command);
            ImGui.SameLine();
            if(ImGui.SmallButton("复制##heartbindcopy")) ImGui.SetClipboardText(command);
            PluginTip.EndPopup();
        }

        /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
        // (the mouth, a hand: clicked - which part, picked from a little list: in front, or the butthole)
        private int partPickWhich = -1;
        private bool partPickBottom, partPickOpen;

        /// <summary>A spot's tile clicked: the mouth and hands ask which part first - the rest start at once.</summary>
        private void DpsSpotClicked(int which, bool bottom) {
            if(which != 2 && !DpsHand(which) && which != DpsTits) { plugin.DpsCommand(which, bottom); return; }
            partPickWhich = which;
            partPickBottom = bottom;
            partPickOpen = true;
        }

        /// <summary>The part picker, under the tile clicked (drawn once a frame, wherever DPS tiles are).</summary>
        private void DpsPartPicker() {
            if(partPickOpen) { ImGui.OpenPopup("##dpspart"); partPickOpen = false; }
            if(!PluginTip.BeginPopup("##dpspart")) return;
            var which = partPickWhich;
            // (the breasts: your hands on them - or a titjob)
            if(which == DpsTits) {
                ImGui.TextDisabled("胸部");
                var titjob = partPickBottom ? plugin.ReceivingIn(DpsTits) : plugin.GivingIn(DpsTits);
                if(ImGui.Selectable("抓胸##titsgrab", plugin.GrabbingTits)) { plugin.ToggleGrabTits(); ImGui.CloseCurrentPopup(); }
                if(ImGui.IsItemHovered()) PluginTip.Text(plugin.GrabbingTits ? "松手。" : "用双手抓住目标的胸部（未选中目标时为自己）——\n揉捏、揉转、拉扯和上下晃动。");
                if(ImGui.Selectable("乳交##titsjob", titjob)) { plugin.DpsCommand(DpsTits, partPickBottom); ImGui.CloseCurrentPopup(); }
                PluginTip.EndPopup();
                return;
            }
            var going = plugin.DpsAnalGoing(which, partPickBottom);
            var front = plugin.DpsFrontWord(which, partPickBottom);
            ImGui.TextDisabled(which == 2 ? "嘴对准" : DpsHand(which) ? (which == DpsLeftHand ? "左手对准" : "右手对准") : DpsNames[which]);
            // (your hand on a penis: stroked - or tapped, whether it's read as the flaccid one or not)
            var tapPick = DpsHand(which) && plugin.HandIsMine(partPickBottom);
            var tapping = tapPick && plugin.HandMotionOf(which) == 2;
            if(ImGui.Selectable($"{front}##partfront", going == false && !tapping)) {
                // (picked: stroked - whatever the shaft's read as, flaccid or caged; switched over while going: HandDps sees it)
                if(tapPick) plugin.SetHandMotion(which, 1);
                if(going != false) plugin.DpsCommand(which, partPickBottom, false);
                ImGui.CloseCurrentPopup();
            }
            if(tapPick && ImGui.Selectable("拍弄##parttap", going == false && tapping)) {
                plugin.SetHandMotion(which, 2);
                if(going != false) plugin.DpsCommand(which, partPickBottom, false);
                ImGui.CloseCurrentPopup();
            }
            if(tapPick && ImGui.IsItemHovered()) PluginTip.Text("用手拍弄而非撸动。");
            if(ImGui.Selectable($"后庭##partback", going == true)) { if(going != true) plugin.DpsCommand(which, partPickBottom, true); ImGui.CloseCurrentPopup(); }
            if(going != null) {
                ImGui.Separator();
                if(ImGui.Selectable("停止##partstop")) { plugin.DpsCommand(which, partPickBottom, going.Value); ImGui.CloseCurrentPopup(); }
            }
            PluginTip.EndPopup();
        }

        private void BindPopup(string id, string name, int key, string command) {
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##bind" + id);
            if(!PluginTip.BeginPopup("##bind" + id)) return;
            var config = plugin.config;
            ImGui.TextColored(Soft, name);
            ImGui.Separator();
            if(key != 0 && ImGui.BeginTable("##bindtable" + id, 4, ImGuiTableFlags.SizingFixedFit)) {
                ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
                ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
                ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, key == 15 ? 70 * Scale : 1);   // (the kiss: Hold / Toggle, as wide as in the keybinds tab)
                ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
                var none = false;
                var changed = key switch {
                    5 => KeyRow(5, "按键", ref config.HoldHandsKey, true, false, ref none, "目标：牵起对方的手——再按一次：松手。"),
                    13 => KeyRow(13, "按键", ref config.CarryKey, true, false, ref none, "目标：抱起——或放下。"),
                    23 => KeyRow(23, "按键", ref config.TailDragKey, true, false, ref none, "目标：牵着尾巴拖动——或松手。"),
                    15 => KeyRow(15, "按键", ref config.LipKissKey, true, true, ref config.LipKissToggle, "按住：与目标唇吻——无需点击（没有目标时：离你最近的人）。松开：结束亲吻。\n切换模式：按一次开始亲吻，再按一次结束。无论亲吻模式是否开启。"),
                    16 => KeyRow(16, "按键", ref config.HugKey, true, false, ref none, "抱住目标——再按一次：松开。"),
                    14 => KeyRow(14, "按键", ref config.LeashKey, true, false, ref none, "牵引绳菜单。"),
                    _ => false,
                };
                // (the kiss: the key that puts your lips anywhere on someone, with the mouse - and how it works)
                if(key == 15) changed |= KeyRow(8, "亲吻任意位置", ref config.KissKey, true, true, ref config.KissToggle, "按住此键，再用鼠标左键按住对方皮肤即可亲吻，点在嘴上即为唇吻。\n中键可移动亲吻位置，手部锁定可固定位置。\n切换模式下松开鼠标仍会保持亲吻，再按一次此键结束。");
                ImGui.EndTable();
                if(changed) plugin.Save();
            } else ImGui.TextColored(Muted, "这一项没有按键。");
            if(command.Length > 0) {
                ImGui.Spacing();
                ImGui.TextColored(Muted, "命令：");
                ImGui.SameLine();
                ImGui.TextUnformatted(command);
                ImGui.SameLine();
                if(ImGui.SmallButton("复制##bindcopy" + id)) ImGui.SetClipboardText(command);
            }
            // (the kiss: its sounds and your lips too)
            if(id == "kiss") {
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.TextColored(Muted, "亲吻音效");
                plugin.KissSoundChoice("p");
                ImGui.Spacing();
                if(plugin.KissLipsButtons("p")) ImGui.CloseCurrentPopup();
            }
            PluginTip.EndPopup();
        }

        // ---------------------------------------------------------------- right now: its rows

        private float nowRight;   // (where the rows end - STOP ALL's beside them)

        /// <summary>Your hands: what each holds.</summary>
        private bool NowHands() {
            var any = false;
            foreach(var h in plugin.hands) {
                if(h is not { Releasing: false } || h.Zone < 0 || h.Zone >= ZoneDef.All.Length) continue;
                any = true;
                var zone = ZoneDef.All[h.Zone];
                var who = plugin.NameOf(h.Actor);
                // (fingering: her vagina - there's no penis there - or her butthole)
                var part = h.Finger ? (h.FingerWhich == 1 ? "后庭" : "阴道") : zone.Name;
                var what = h.Leash ? $"拴在 {who} 的牵引绳上" : zone.Kind == ZoneKind.Hand ? $"牵着 {who} 的手" : $"放在 {who} 的{part}";
                if(NowRow(zone.Kind == ZoneKind.Hand ? FontAwesomeIcon.HandHoldingHeart : FontAwesomeIcon.HandPaper, h.Side == 0 ? "左手" : "右手", what, null, $"hand{h.Side}"))
                    plugin.EndHandFromUi(h.Side);
            }
            return any;
        }

        /// <summary>Plappy's: who asks you, then the one that's on or asked for and everyone's part in it, or how it ended.
        /// Whether there was any of it.</summary>
        private bool NowAnimation(bool on) {
            var asks = plugin.AnimAsks();
            foreach(var (from, token, text) in asks)
                if(NowRow(FontAwesomeIcon.QuestionCircle, "向你发起", text, null, $"animask{from.Uid}", endTip: "拒绝")) plugin.AnimDeny(from, token);
            var rows = plugin.AnimRows();
            for(var i = 0; i < rows.Count; i++) {
                var icon = rows[i].Mark switch {
                    AnimMark.Asked => FontAwesomeIcon.Clock,
                    AnimMark.Working => FontAwesomeIcon.HourglassHalf,
                    AnimMark.Ready => FontAwesomeIcon.Check,
                    AnimMark.Over => FontAwesomeIcon.InfoCircle,
                    _ => FontAwesomeIcon.Film,
                };
                // (the first is the animation's own: its x ends it)
                if(NowRow(icon, rows[i].What, rows[i].Rest, null, i == 0 && on ? "animnow" : null)) plugin.AnimStop();
            }
            return asks.Count + rows.Count > 0;
        }

        /// <summary>One row: its icon, what (muted), the rest - a depth bar if there is one - and an x if it can end.</summary>
        private bool NowRow(FontAwesomeIcon icon, string what, string rest, float? deep, string? endId = null, (int Current, Action<int> Switch)? pick = null, string endTip = "结束这一项") {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            var line = ImGui.GetTextLineHeight();
            IconText(draw, at + new Vector2(8 * Scale, line / 2), icon, Coral, 0.9f);
            ImGui.SetCursorScreenPos(at + new Vector2(24 * Scale, 0));
            ImGui.TextColored(Muted, what);
            ImGui.SameLine(CardInsetLeft + 110 * Scale);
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
                if(ImGui.Combo("##spot" + endId, ref current, DpsWindowSpots, DpsWindowSpots.Length) && current != choose.Current) choose.Switch(current);
                ImGui.PopStyleVar();
                Tip("立刻换到另一个部位——按现在的状态直接生效");
            }
            var ended = false;
            if(endId != null) {
                ImGui.SameLine(nowRight - 18 * Scale);
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0));
                SharpFonts.PushIcon();
                ended = ImGui.SmallButton(FontAwesomeIcon.Times.ToIconString() + "##" + endId);
                ImGui.PopFont();
                ImGui.PopStyleColor();
                Tip(endTip);
            }
            if(deep is { } inside) {
                // (how deep: a bar under it, and the centimetres)
                var windowX = ImGui.GetWindowPos().X;
                var barLeft = windowX + CardInsetLeft + 110 * Scale;
                var barY = ImGui.GetCursorScreenPos().Y + 2 * Scale;
                var barWidth = MathF.Max(40 * Scale, windowX + nowRight - barLeft - 80 * Scale);
                var share = Math.Clamp(inside / 0.25f, 0f, 1f);
                draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
                if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth * share, barY + 5 * Scale),
                    ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
                draw.AddText(new Vector2(barLeft + barWidth + 8 * Scale, barY - line / 2 + 3 * Scale), ImGui.GetColorU32(Muted), "深 " + (inside * 100f).ToString("0.0") + " 厘米");
                DepthMarks(draw, endId ?? what + rest, inside, barLeft, barY, barWidth);
                ImGui.Dummy(new Vector2(1, 9 * Scale));
            }
            return ended;
        }

        // (each depth bar's last two seconds: how shallow and how deep it went - marks on the bar to set things by)
        private const double DepthMarksFor = 2.0;
        private static readonly Vector4 DepthLeast = new(0.35f, 0.62f, 1f, 1f), DepthMost = new(1f, 0.45f, 0.78f, 1f);
        private readonly Dictionary<string, Queue<(double At, float Deep)>> depthSeen = new();

        /// <summary>The shallowest (blue) and deepest (pink) it's been these last two seconds, marked on its bar - each one's
        /// centimetres on hovering it.</summary>
        private void DepthMarks(ImDrawListPtr draw, string key, float inside, float barLeft, float barY, float barWidth) {
            var now = ImGui.GetTime();
            if(!depthSeen.TryGetValue(key, out var seen)) {
                if(depthSeen.Count > 16) depthSeen.Clear();
                depthSeen[key] = seen = new Queue<(double, float)>();
            }
            if(float.IsFinite(inside)) seen.Enqueue((now, inside));   // (once a frame: each bar's drawn once)
            while(seen.Count > 0 && now - seen.Peek().At > DepthMarksFor) seen.Dequeue();
            if(seen.Count < 2) return;
            float least = float.MaxValue, most = float.MinValue;
            foreach(var (_, deep) in seen) { least = MathF.Min(least, deep); most = MathF.Max(most, deep); }
            var mouse = ImGui.GetMousePos();
            var top = barY - 3 * Scale;
            var bottom = barY + 8 * Scale;
            // (anywhere on the bar - or a mark just off its ends)
            var over = mouse.Y >= top - 3 * Scale && mouse.Y <= bottom + 3 * Scale && mouse.X >= barLeft - 5 * Scale && mouse.X <= barLeft + barWidth + 5 * Scale;
            void Mark(float deep, Vector4 colour) {
                var x = barLeft + barWidth * Math.Clamp(deep / 0.25f, 0f, 1f);
                draw.AddRectFilled(new Vector2(x - 1.5f * Scale, top), new Vector2(x + 1.5f * Scale, bottom), ImGui.GetColorU32(colour), 1 * Scale);
                over |= mouse.Y >= top - 3 * Scale && mouse.Y <= bottom + 3 * Scale && MathF.Abs(mouse.X - x) <= 5 * Scale;
            }
            Mark(least, DepthLeast);
            Mark(most, DepthMost);
            // (hovered: both)
            if(over) {
                PluginTip.Begin();
                ImGui.TextColored(DepthLeast, $"最小：{least * 100f:0.0} 厘米");
                ImGui.TextColored(DepthMost, $"最大：{most * 100f:0.0} 厘米");
                PluginTip.End();
            }
        }

        // ---------------------------------------------------------------- the pieces it's drawn with

        private const float CardPadding = 12f;
        private static float CardInset => CardPadding * Scale;
        private static float RowHeight => 40 * Scale;   // (a folded section's row - an unfolded one's title strip as tall)
        private static float BlockGap => 8 * Scale;     // (between the footer, the cards and the rows)
        private float CardInsetLeft => plugin.layoutLeft + CardInset;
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

        private static bool StopButton(Vector2 size, bool busy) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##stopall", size);
            var draw = ImGui.GetWindowDrawList();
            var bg = ImGui.IsItemActive() ? Stop : ImGui.IsItemHovered() ? StopHover : busy ? Stop : new Vector4(0.42f, 0.13f, 0.15f, 0.88f);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), 5 * Scale);
            draw.AddRect(at, at + size, ImGui.GetColorU32(Coral with { W = 0.55f }), 5 * Scale);
            IconText(draw, at + new Vector2(16 * Scale, size.Y / 2), FontAwesomeIcon.HandPaper, White, 1f);
            draw.AddText(at + new Vector2(30 * Scale, (size.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(White), "全部停止");
            return pressed;
        }

        /// <summary>A tile with just its name.</summary>
        internal static bool TextTile(string id, string label, float width, float height, bool lit, Vector4 litColour) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##ttile" + id, new Vector2(width, height));
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = lit ? (hovered ? litColour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : litColour) : hovered ? TileHover : TileBg;
            if(ImGui.IsItemActive()) bg *= new Vector4(0.85f, 0.85f, 0.85f, 1f);
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(bg), 8 * Scale);
            var scale = 1.15f;
            var size = ImGui.CalcTextSize(label) * scale;
            BigText(draw, at + (new Vector2(width, height) - size) / 2, label, lit ? White : Soft, scale);
            return pressed;
        }

        /// <summary>A round button with an icon in it.</summary>
        internal static bool RoundIcon(string id, FontAwesomeIcon icon, float size) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##round" + id, new Vector2(size, size));
            var draw = ImGui.GetWindowDrawList();
            var bg = ImGui.IsItemHovered() ? TileHover : TileBg;
            draw.AddCircleFilled(at + new Vector2(size / 2, size / 2), size / 2, ImGui.GetColorU32(bg), 24);
            IconText(draw, at + new Vector2(size / 2, size / 2), icon, Soft, 0.95f);
            return pressed;
        }

        /// <summary>A pill: a rounded label (outlined) - or, with a fill and a height, a pill-shaped button.</summary>
        internal static bool Pill(string text, Vector4 colour, Vector4? fill = null, float height = 0) {
            var size = ImGui.CalcTextSize(text);
            var pad = new Vector2(8 * Scale, 2 * Scale);
            var box = new Vector2(size.X + pad.X * 2, height > 0 ? height : size.Y + pad.Y * 2);
            var at = ImGui.GetCursorScreenPos();
            var pressed = fill != null && ImGui.InvisibleButton("##pill" + text, box);
            if(fill == null) ImGui.Dummy(box);
            var draw = ImGui.GetWindowDrawList();
            if(fill is { } f) draw.AddRectFilled(at, at + box, ImGui.GetColorU32(ImGui.IsItemHovered() ? f * new Vector4(1.15f, 1.15f, 1.15f, 1f) : f), box.Y / 2);
            else draw.AddRect(at, at + box, ImGui.GetColorU32(colour), box.Y / 2, ImDrawFlags.None, 1.2f * Scale);
            draw.AddText(at + (box - size) / 2, ImGui.GetColorU32(colour), text);
            return pressed;
        }

        /// <summary>Text drawn bigger than the rest.</summary>
        internal static void BigText(ImDrawListPtr draw, Vector2 at, string text, Vector4 colour, float scale) {
            var px = ImGui.GetFontSize() * scale;
            draw.AddText(SharpFonts.For(px), px, at, ImGui.GetColorU32(colour), text);
        }

        /// <summary>An icon drawn centred on a point.</summary>
        /// <summary>The DPS's speed: 0 to 400% (right-click: 100%).</summary>
        internal bool DpsSpeedSlider(float width, string tip) {
            // (yours, always - the same one the heart's wheel turns; not an actor's picked in GPose)
            var changed = false;
            ImGui.SetNextItemWidth(width - ImGui.CalcTextSize("速度").X - ImGui.GetStyle().ItemInnerSpacing.X);
            var speedPercent = (int)MathF.Round(Math.Clamp(plugin.DpsSpeedSet, 0f, 4f) * 100f);
            if(ImGui.SliderInt("速度##dpsspeed", ref speedPercent, 0, 400, "%d%%")) { plugin.DpsSpeedSet = speedPercent / 100f; changed = true; }
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { plugin.DpsSpeedSet = 1f; changed = true; }
            // (the wheel over it: as over the heart - 5% a notch)
            if(ImGui.IsItemHovered() && !ImGui.GetIO().KeyCtrl && ImGui.GetIO().MouseWheel != 0) { plugin.DpsSpeedSet = MathF.Round((plugin.DpsSpeedSet + ImGui.GetIO().MouseWheel * 0.05f) * 20f) / 20f; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Show(null, tip, ("每次调节 5%", "滚轮"), ("恢复为 100%", "右键"));
            return changed;
        }

        // (no balloon among the icons: one drawn by hand - this stands for it wherever an icon goes)
        internal const FontAwesomeIcon BalloonIcon = (FontAwesomeIcon)1;

        /// <summary>A balloon, drawn: an oval, its knot, a curly string, a shine - as big as an icon at this scale.</summary>
        private static void DrawBalloonIcon(ImDrawListPtr draw, Vector2 centre, Vector4 colour, float scale) {
            var size = ImGui.GetFontSize() * scale;
            var col = ImGui.GetColorU32(colour);
            var body = centre - new Vector2(0, size * 0.14f);
            float rx = size * 0.32f, ry = size * 0.38f;
            draw.PathClear();
            for(var i = 0; i < 28; i++) {
                var a = i / 28f * MathF.PI * 2;
                // (a little narrower at the bottom - a balloon, not an egg on its side)
                var squeeze = MathF.Sin(a) > 0 ? 1f - 0.18f * MathF.Sin(a) : 1f;
                draw.PathLineTo(body + new Vector2(MathF.Cos(a) * rx * squeeze, MathF.Sin(a) * ry));
            }
            draw.PathFillConvex(col);
            // (the knot)
            var bottom = body + new Vector2(0, ry);
            draw.AddTriangleFilled(bottom + new Vector2(-size * 0.07f, size * 0.07f), bottom + new Vector2(size * 0.07f, size * 0.07f), bottom - new Vector2(0, size * 0.03f), col);
            // (the string, curling down)
            var top = bottom + new Vector2(0, size * 0.07f);
            draw.AddBezierCubic(top, top + new Vector2(size * 0.12f, size * 0.12f), top + new Vector2(-size * 0.12f, size * 0.2f), top + new Vector2(size * 0.04f, size * 0.33f), col, MathF.Max(1f, size * 0.055f));
            // (a shine on it)
            draw.AddCircleFilled(body + new Vector2(-rx * 0.4f, -ry * 0.42f), size * 0.065f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.55f * colour.W)), 10);
        }

        internal static void IconText(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
            if(icon == BalloonIcon) { DrawBalloonIcon(draw, centre, colour, scale); return; }
            SharpFonts.PushIcon();
            try { IconDrawn(draw, centre, icon, colour, scale); } finally { ImGui.PopFont(); }
        }
        private static void IconDrawn(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
            var text = icon.ToIconString();
            var fontSize = ImGui.GetFontSize() * scale;
            var font = SharpFonts.For(fontSize, true);
            // (centred on the shape itself - its drawn box - not on the character's box: a heart's sits off to one side)
            var at = centre - ImGui.CalcTextSize(text) * scale / 2;
            unsafe {
                var glyph = font.FindGlyph(text[0]);
                if(glyph != null && font.FontSize > 0) {
                    var k = fontSize / font.FontSize;
                    at = centre - new Vector2(glyph->X0 + glyph->X1, glyph->Y0 + glyph->Y1) * (k / 2);
                }
            }
            draw.AddText(font, fontSize, at, ImGui.GetColorU32(colour), text);
        }

        internal static void Tip(string text) { if(ImGui.IsItemHovered()) PluginTip.Text(text); }

        /// <summary>This build's version (x.x.xxx).</summary>
        internal static readonly string BuildVersion = typeof(Plugin).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

        internal const string DiscordInvite = "https://discord.gg/bKswgraKvh";
        internal const string KofiLink = "https://ko-fi.com/candyappleffxiv";
        internal const string KofiTip = "插件是免费的，但开发要花时间、服务器也要花钱——如果愿意，请支持一下";
        internal static readonly Vector4 DiscordBlue = new(0.345f, 0.396f, 0.949f, 1f);
        internal static readonly Vector4 KofiOrange = new(1f, 0.506f, 0.247f, 1f);

        /// <summary>Discord (the top half, blue) over Ko-Fi (the bottom half, orange) - one button split across.</summary>
        internal static void SplitLinks(float width, float height, float textScale = 0.9f) {
            var at = ImGui.GetCursorScreenPos();
            var half = new Vector2(width, height / 2);
            var draw = ImGui.GetWindowDrawList();
            var rounding = 8 * Scale;
            Half("discord", "Discord", DiscordBlue, at, ImDrawFlags.RoundCornersTop, DiscordInvite, "加入 Discord（会在浏览器中打开）");
            Half("kofi", "Ko-Fi", KofiOrange, at + new Vector2(0, half.Y), ImDrawFlags.RoundCornersBottom, KofiLink, KofiTip);
            ImGui.SetCursorScreenPos(at + new Vector2(0, height));
            ImGui.Dummy(new Vector2(width, 0));

            void Half(string id, string text, Vector4 colour, Vector2 corner, ImDrawFlags corners, string link, string tip) {
                ImGui.SetCursorScreenPos(corner);
                if(ImGui.InvisibleButton("##link" + id, half)) Dalamud.Utility.Util.OpenLink(link);
                var hovered = ImGui.IsItemHovered();
                draw.AddRectFilled(corner, corner + half, ImGui.GetColorU32(hovered ? colour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : colour), rounding, corners);
                var size = ImGui.CalcTextSize(text) * textScale;
                draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * textScale, corner + (half - size) / 2, ImGui.GetColorU32(White), text);
                if(hovered) PluginTip.Text(tip);
            }
        }

        internal static float Scale => UiScale;

        private static void Section(string title) {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(1f, 0.6f, 0.85f, 1f), title);
            ImGui.Separator();
            ImGui.Spacing();
        }

        /// <summary>The keys table's first column: wide enough for its longest label.</summary>
        private static float KeyLabelWidth => MathF.Max(120 * Scale, ImGui.CalcTextSize("右手（抓取/拍打）").X + 8 * Scale);

        private static void MouseRow(string label, string button) {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.TableNextColumn();
            ImGui.BeginDisabled();
            ImGui.Button($"{button}##mouse{label}", new Vector2(-1, 0));
            ImGui.EndDisabled();
            ImGui.TableNextColumn();
            ImGui.TableNextColumn();
        }

        internal void UpdateKeyCapture(Settings config) {
            if(keysDrawnFrame == ImGui.GetFrameCount()) return;
            keysDrawnFrame = ImGui.GetFrameCount();
            plugin.CaptureGuardTick();
            if(plugin.CapturingKey != 0) CaptureKey(config);
        }

        private readonly Dictionary<int,(int Combo, string Label)> bindingLabels = new();

        internal void BindingButton(int which, int key, float width) {
            var capturing = plugin.CapturingKey == which;
            if(!bindingLabels.TryGetValue(which,out var cached) || cached.Combo != key)
                bindingLabels[which] = cached = (key, Plugin.ComboLabel(key) + $"###Key{which}");
            var shown = capturing ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按键...（Esc：取消）") + $"###Key{which}" : cached.Label;
            if(ImGui.Button(shown, new Vector2(width, 0)) && plugin.CaptureMouseGuard <= 0)
                plugin.CapturingKey = capturing ? 0 : which;
        }

        internal bool DrawKeys(Settings config) {
            var changed = false;
            UpdateKeyCapture(config);
            {
                ImGui.TextUnformatted("显示按键状态提示");
                bool Way(string label, Settings.NoteWays way, string tip) {
                    var on = (config.StatusNoteWays & way) != 0;
                    var hit = UiToggle($"{label}##noteway{(int)way}", ref on);
                    if(ImGui.IsItemHovered()) PluginTip.Text(tip);
                    if(hit) config.StatusNoteWays = on ? config.StatusNoteWays | way : config.StatusNoteWays & ~way;
                    return hit;
                }
                changed |= Way("屏幕悬浮", Settings.NoteWays.OnScreen, "在游戏画面上显示已开启的模式与按键。可直接拖动到任意位置。");
                ImGui.SameLine();
                changed |= Way("弹出通知", Settings.NoteWays.Toast, "通过 Dalamud 通知显示。仅勾选此项时，通知会一直保持直到模式结束。");
                ImGui.SameLine();
                changed |= Way("服务器信息栏", Settings.NoteWays.InfoBar, "在服务器信息栏显示锁定与镜像状态——点击即可切换该模式，灰色表示关闭。");
                if((config.StatusNoteWays & Settings.NoteWays.OnScreen) != 0) {
                    ImGui.Indent();
                    changed |= UiToggle("锁定位置##noteslocked", ref config.NotesLocked);
                    if(ImGui.IsItemHovered()) PluginTip.Text("将屏幕上的状态提示固定在当前位置。关闭后可随意拖动。");
                    ImGui.Unindent();
                }
                ImGui.Spacing();
            }
            changed |= plugin.DrawKeyConditions(Scale);
            var none = false;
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
                    changed |= KeyRow(10, "左手（抓取/拍打）", ref config.LeftHandKey, false, false, ref none, "按住抓取键时：用你的左手。");
                    changed |= KeyRow(11, "右手（抓取/拍打）", ref config.RightHandKey, false, false, ref none, "按住抓取键时：用你的右手。");
                    changed |= KeyRow(12, "滑动手掌（手 / 嘴）", ref config.SlideKey, false, false, ref none, "按住时：放在身体上的手——或你的嘴——会跟着鼠标在皮肤上滑动。");
                    changed |= KeyRow(1, "抓取 / 拍打", ref config.Key, false, false, ref none, "按住它并点击身体：轻点是拍打，按住是抓住并拉扯。\n按住时：中键移动手掌，按住另一只手的按键并拖动可移动手肘。\n已固定的手：按住此键拖动手肘。");
                    changed |= KeyRow(2, "双手抓取", ref config.GroupKey, false, false, ref none, "用它代替抓取键：同时抓两侧（两瓣臀部、两胸）。");
                    changed |= KeyRow(3, "手部锁定", ref config.HandLockKey, true, false, ref none, "按一下：松开鼠标后手仍然抓着。\n再按一下：抓取松开（牵手和牵引绳保留——“全部松开”会一并结束）。");
                    changed |= HideNoteTick(3, ref config.HideLockNote);
                    changed |= KeyRow(4, "镜像抓取", ref config.UpDownMirrorKey, true, false, ref none, "按下：双手抓取时一侧向上、另一侧向下。\n再按一次：两侧恢复同向移动。");
                    changed |= HideNoteTick(4, ref config.HideMirrorNote);
                    changed |= KeyRow(6, "全部松开", ref config.LetGoKey, true, false, ref none, "全部松开：你的手、牵引绳（回到手中）、与任何人的同行关系——\n并且从配对玩家的牵引绳上脱离。也可用 /slappy stop");
                ImGui.EndTable();
            }
            if(Group("身体", "##keysbody")) {
                    changed |= KeyRow(8, "亲吻", ref config.KissKey, true, true, ref config.KissToggle, "按住它并用左键按住某人的皮肤：嘴唇会贴过去（对着嘴：就是亲嘴）。\n中键可平移；手部锁定能让嘴唇留在那里。无论亲吻模式是否开启。\n切换模式：松开鼠标后亲吻仍保持——再按一下该键结束。");
                    changed |= KeyRow(15, "目标唇吻", ref config.LipKissKey, true, true, ref config.LipKissToggle, "按住：直接亲吻目标的嘴唇——无需点击（没有目标时：离你最近的人）。松开：吻结束。\n切换模式：按一次开始亲吻，再按一次结束。无论亲吻模式是否开启。");
                    changed |= KeyRow(16, "拥抱", ref config.HugKey, true, false, ref none, "从你站的位置伸臂抱住目标。再按一次：松开。（/slappy hug）");
                    changed |= KeyRow(9, "俯身下蹲", ref config.CrouchKey, true, false, ref none, "按住它并滚动滚轮：一档一档地蹲下去，再滚回来站起。");
                    changed |= KeyRow(7, "脱衣", ref config.UndressKey, true, false, ref none, "手放在某人身上时：你最后放的那只手所在部位的衣服会被脱掉\n（头、上衣、手套、下装、鞋）——通过 Glamourer 完成；脱掉后变成什么在齿轮按钮的“脱衣”页里设置。对配对玩家会先征求同意，并且由对方的游戏执行。\n对自己：立即生效。/slappy redress 可全部穿回。");
                ImGui.EndTable();
            }
            if(Group("同行", "##keystogether")) {
                    changed |= KeyRow(5, "牵手", ref config.HoldHandsKey, true, false, ref none, "你的目标（5 米内）：牵起对方的手；对着已经牵着的人：松手。\n手里拿着牵引绳：改为把绳子扣在对方身上。");
                    changed |= KeyRow(13, "抱起", ref config.CarryKey, true, false, ref none, "目标：抱起——或放下。");
                    changed |= KeyRow(23, "牵尾拖动", ref config.TailDragKey, true, false, ref none, "目标：一只手抓住对方的尾巴，走动时牵着尾巴拖走对方——或松手。（/slappy tail）");
                    changed |= KeyRow(14, "牵引绳", ref config.LeashKey, true, false, ref none, "牵引绳菜单。");
                ImGui.EndTable();
            }
            if(Group("DPS", "##keysdps")) {
                    changed |= KeyRow(19, "DPS 高潮", ref config.ClimaxKey, true, false, ref none, "同大心形按钮：在 DPS 中让同场所有人一起高潮，否则只让自己高潮。（/slappy dps climax）");
                    changed |= KeyRow(20, "单独高潮", ref config.CumKey, true, false, ref none, "同心形按钮的「高潮」：仅自己高潮。（/slappy cum）");
                    changed |= KeyRow(21, "定向射精", ref config.CumAimKey, true, false, ref none, "同心形按钮的「定向射精」：随后点击要射向的位置。（/slappy cum aim）");
                    changed |= KeyRow(22, "挤奶", ref config.MilkKey, true, false, ref none, "手抓在胸部上时按住（自己或他人的均可）：挤压并挤出乳汁，松开停止。\n仅对被抓住的那一侧生效，且需对方在「液体」设置中开启乳汁。");
                ImGui.EndTable();
            }
            if(Group("手机", "##keysphone")) {
                    changed |= KeyRow(18, "镜头瞄准（自拍）", ref config.PhoneAimKey, true, false, ref none, "自拍模式：按住它并转动视角——手机停在原位，仅转动镜头朝向\n（向下倾可拍全身）。松开后保持当前朝向；轻按一下恢复对准脸部。");
                ImGui.EndTable();
            }
            if(Group("玩具", "##keystoys")) {
                    changed |= KeyRow(17, "停止所有玩具", ref config.ToysStopKey, true, false, ref none, "立即停止所有玩具并关闭玩具功能（齿轮设置中的“玩具”页）。\n不受其他按键的职业、界面布局或拔刀条件限制——仅在文本框（含聊天框）打字时不触发。\n“玩具”页里的停止按钮与 /slappy toys stop 随时可用。");
                ImGui.EndTable();
            }
            return changed;
        }

        private static int KeyDefault(int which) => which switch {
            1 => (int)Dalamud.Game.ClientState.Keys.VirtualKey.MENU, 2 => (int)Dalamud.Game.ClientState.Keys.VirtualKey.CONTROL,
            10 => 0x01, 11 => 0x02, 12 => 0x04, _ => 0,
        };

        private bool KeyRow(int which, string label, ref int key, bool clearable, bool hasMode, ref bool toggle, string tip) {
            var changed = false;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            if(ImGui.IsItemHovered()) PluginTip.Text(tip);
            ImGui.TableNextColumn();
            // (the crouch key, the kiss key: only half of it - the other half's what goes with it, greyed out: the wheel,
            // the left hand's button)
            var withWheel = which is 9 or 8;
            var keyWidth = withWheel ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
            // (the undress key, the carry key: the other way round - what goes with it first, greyed out: the grab key held
            // on someone; your target)
            if(which is 7 or 13 or 16 or 23) {
                var half = (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2;
                ImGui.BeginDisabled();
                ImGui.Button((which == 7 ? "抓取" : "目标") + $"###with{which}", new Vector2(half, 0));
                ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("+");
                ImGui.SameLine();
                keyWidth = -1;
            }
            BindingButton(which,key,keyWidth);
            if(withWheel) {
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("+");
                ImGui.SameLine();
                ImGui.BeginDisabled();
                ImGui.Button((which == 9 ? "滚轮" : Plugin.ComboLabel(plugin.config.LeftHandKey)) + $"###with{which}", new Vector2(-1, 0));
                ImGui.EndDisabled();
            }
            ImGui.TableNextColumn();
            // held down only while held, or pressed once on / once off
            if(hasMode && ImGui.Button((toggle ? "切换" : "按住") + $"###Mode{which}", new Vector2(-1, 0))) { toggle = !toggle; changed = true; }
            if(hasMode && ImGui.IsItemHovered()) PluginTip.Text(which == 8
                ? "按住：松开鼠标时亲吻结束。切换：松开后保持——再按一次该键结束。点击可切换模式。"
                : "按住：键按住时生效。切换：按一次开、再按一次关。点击可切换模式。");
            ImGui.TableNextColumn();
            if(clearable && key != 0 && ImGui.SmallButton($"清除##clear{which}")) { key = 0; changed = true; }
            // (the ones that can't be unset: back to what they start as)
            if(!clearable && KeyDefault(which) is var start and not 0 && key != start && ImGui.SmallButton($"重置##reset{which}")) { key = start; changed = true; }
            return changed;
        }

        /// <summary>The row just drawn: its status note hidden (on screen, toast, server info bar), in the column beside the key.</summary>
        private static bool HideNoteTick(int which, ref bool hide) {
            ImGui.TableSetColumnIndex(2);
            var hit = UiToggle($"隐藏提示##hidenote{which}", ref hide);
            if(ImGui.IsItemHovered()) PluginTip.Text("不显示此模式的状态提示");
            return hit;
        }

        private void CaptureKey(Settings config) {
            var (done, cancelled, combo) = plugin.CaptureCombo();
            capturingSoFar = combo;
            if(!done) return;
            var which = plugin.CapturingKey;
            plugin.CapturingKey = 0;
            capturingSoFar = 0;
            if(cancelled) return;
            if(which == 2) config.GroupKey = combo;
            else if(which == 3) config.HandLockKey = combo;
            else if(which == 4) config.UpDownMirrorKey = combo;
            else if(which == 5) config.HoldHandsKey = combo;
            else if(which == 6) config.LetGoKey = combo;
            else if(which == 7) config.UndressKey = combo;
            else if(which == 8) config.KissKey = combo;
            else if(which == 15) config.LipKissKey = combo;
            else if(which == 9) config.CrouchKey = combo;
            else if(which == 10) config.LeftHandKey = combo;
            else if(which == 11) config.RightHandKey = combo;
            else if(which == 12) config.SlideKey = combo;
            else if(which == 13) config.CarryKey = combo;
            else if(which == 14) config.LeashKey = combo;
            else if(which == 16) config.HugKey = combo;
            else if(which == 17) config.ToysStopKey = combo;
            else if(which == 18) config.PhoneAimKey = combo;
            else if(which == 19) config.ClimaxKey = combo;
            else if(which == 20) config.CumKey = combo;
            else if(which == 21) config.CumAimKey = combo;
            else if(which == 22) config.MilkKey = combo;
            else if(which == 23) config.TailDragKey = combo;
            else if(which == 24) { config.ToyMotionKey = combo; plugin.NoteCombos(); }
            else config.Key = combo;
            plugin.Save();
        }


        // ---------------------------------------------------------------- the DPS window (DpsWindows.cs draws it with this)
        //
        // Three sections, top to bottom, in the order they're needed: NOW (what's going on with you - each its own row, its
        // spot switchable, how deep / how fast, its own x; Stop all), START (give or receive, then the spots as words -
        // wrapping to the window's width), SETTINGS (presets, the spots' setup, then the dropdowns - scrolling in whatever
        // height's left). Every piece drawn the same way: rounded, the window's own colours, no raw widgets among them.

        private readonly Dictionary<int, (string[] Names, int Current, Action<int> Set)> rowPicks = new();
        private readonly Dictionary<int, Action> rowCogs = new();
        private readonly Dictionary<int, (string[] Names, int Current, Action<int> Set)> rowModes = new();   // (a row's modes: where the depth goes - Grab Tits)
        internal static string[] CarryOrderNames => carryOrderNames ??= Array.ConvertAll(CarryData.Order, k => CarryData.Names[k]);
        private static string[]? carryOrderNames;
        private static readonly string[] DpsWindowSpots = { "阴部", "后庭", "口部", "左手", "右手", "乳交" };
        private static readonly int[] DpsTileOrder = { 0, 1, 2, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] DpsShortSpots = { "阴部", "后庭", "口部", "左手", "右手", "乳交" };
        private static readonly Vector4 DpsPink = new(1f, 0.55f, 0.78f, 1f);
        internal static readonly Vector4 DpsPinkLit = new(0.72f, 0.28f, 0.52f, 1f);

        /// <summary>The DPS window's insides, at the width it has (DpsWindows.cs sizes and scales it).</summary>
        internal bool DrawDpsWindow(float width) => DpsWindowBody(width);

        /// <summary>A section's name: small capitals, muted - and where its right end is, for what goes there.</summary>
        private static void DpsSectionLabel(string text) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            BigText(draw, at, text, Muted, 0.78f);
            ImGui.Dummy(new Vector2(1, ImGui.GetFontSize() * 0.78f + 3 * Scale));
        }

        /// <summary>A small on / off switch with its words to its left.</summary>
        internal static bool DpsSwitch(string id, string label, ref bool value, Vector2 rightEnd) {
            var draw = ImGui.GetWindowDrawList();
            var size = new Vector2(36 * Scale, 18 * Scale);
            var labelSize = ImGui.CalcTextSize(label);
            var at = rightEnd - new Vector2(size.X, 0);
            draw.AddText(new Vector2(at.X - labelSize.X - 8 * Scale, at.Y + (size.Y - labelSize.Y) / 2), ImGui.GetColorU32(Soft), label);
            ImGui.SetCursorScreenPos(new Vector2(at.X - labelSize.X - 8 * Scale, at.Y));
            var buttonId = "##" + id;
            var pressed = ImGui.InvisibleButton(buttonId, new Vector2(size.X + labelSize.X + 8 * Scale, size.Y));
            if(pressed) value = !value;
            DrawToggleTrack(buttonId,value,pressed,at,size.X,size.Y);
            return pressed;
        }

        internal static bool DpsPill(string id, string label, Vector2 size, Vector4 fill) =>
            ActionButton("##" + id,null,label,size,true,Coral,fill);

        internal static bool ToyButton(string id, string label, Vector2 size, bool active) =>
            active ? DpsHazardPill(id, label, size) :
                ActionButton("##" + id, FontAwesomeIcon.Flask, label, size, false, Coral, DpsPinkLit);

        private static readonly Vector4 HazardYellow = new(1f, 0.8f, 0.1f, 1f);
        private static readonly Vector4 HazardBlack = new(0.07f, 0.07f, 0.07f, 1f);
        private static readonly Vector4 HazardStripe = new(0.1f, 0.08f, 0.02f, 0.38f);   // (the bars: dark, see-through - the yellow and the word still read)

        /// <summary>Hazard stripes - black bars on the slant - over a rectangle (clipped to it).</summary>
        private static void HazardStripes(ImDrawListPtr draw, Vector2 min, Vector2 max) {
            var bar = 7 * Scale;
            var step = bar * 2;
            var height = max.Y - min.Y;
            draw.PushClipRect(min, max, true);
            for(var x = min.X - height; x < max.X + step; x += step)
                draw.AddQuadFilled(new Vector2(x, max.Y), new Vector2(x + bar, max.Y), new Vector2(x + bar + height, min.Y), new Vector2(x + height, min.Y), ImGui.GetColorU32(HazardStripe));
            draw.PopClipRect();
        }

        /// <summary>The test toy's button while it's out: yellow and black like a hazard zone - its word on a clear patch.</summary>
        internal static bool DpsHazardPill(string id, string label, Vector2 size) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##" + id, size);
            var draw = ImGui.GetWindowDrawList();
            var rounding = 5 * Scale;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(ImGui.IsItemHovered() ? HazardYellow * new Vector4(1.08f, 1.08f, 1.08f, 1f) : HazardYellow), rounding);
            HazardStripes(draw, at + new Vector2(rounding * 0.5f, 0), at + size - new Vector2(rounding * 0.5f, 0));
            var text = ImGui.CalcTextSize(label);
            IconText(draw, at + new Vector2((size.X - text.X) / 2 - 3 * Scale, size.Y / 2), FontAwesomeIcon.Flask, HazardBlack, .92f);
            draw.AddText(at + (size - text) / 2 + new Vector2(11 * Scale, 0), ImGui.GetColorU32(HazardBlack), label);
            return pressed;
        }

        /// <summary>The test toy's dropdown: yellow, its name in black, hazard stripes past it.</summary>
        internal static bool DpsHazardHeader(string label) {
            ImGui.PushStyleColor(ImGuiCol.Header, HazardYellow);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, HazardYellow * new Vector4(1.08f, 1.08f, 1.08f, 1f));
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, HazardYellow);
            ImGui.PushStyleColor(ImGuiCol.Text, HazardBlack);
            var open = ImGui.CollapsingHeader(label);
            ImGui.PopStyleColor(4);
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            HazardStripes(ImGui.GetWindowDrawList(), min, max);
            return open;
        }

        /// <summary>Give or receive: one switch, both words (what TOP / BOT mean, said plainly) - drawn where the cursor is;
        /// its width out. Shared by the DPS window and the main window's DPS.</summary>
        private bool DpsRoleSwitch(float most, out float totalWidth) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var bottom = config.CompactBottom;
            var segment = new Vector2(MathF.Min(100 * Scale, (most - 4 * Scale) / 2), ImGui.GetFrameHeight() + 2 * Scale);
            var segAt = ImGui.GetCursorScreenPos();
            totalWidth = segment.X * 2 + 4 * Scale;
            draw.AddRectFilled(segAt, segAt + new Vector2(totalWidth, segment.Y), ImGui.GetColorU32(CardBg), segment.Y / 2);
            draw.AddRect(segAt, segAt + new Vector2(totalWidth, segment.Y), ImGui.GetColorU32(TileBg), segment.Y / 2, ImDrawFlags.None, 1.5f * Scale);
            for(var side = 0; side < 2; side++) {
                var picked = side == 1 == bottom;
                var at = segAt + new Vector2(2 * Scale + side * segment.X, 2 * Scale);
                var size = segment - new Vector2(0, 4 * Scale);
                ImGui.SetCursorScreenPos(at);
                if(ImGui.InvisibleButton($"##dpsrole{side}", size) && !picked) { config.CompactBottom = side == 1; changed = true; }
                var hovered = ImGui.IsItemHovered();
                if(picked) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(side == 0 ? AmberLit : DpsPinkLit), size.Y / 2);
                else if(hovered) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(TileHover), size.Y / 2);
                var word = side == 0 ? "给予" : "接受";
                var wordSize = ImGui.CalcTextSize(word);
                draw.AddText(at + (size - wordSize) / 2, ImGui.GetColorU32(picked ? White : Muted), word);
                Tip(side == 0 ? "给予（攻）：你的插入目标的——/slappy top <部位>" : "接受（受）：目标的插入你的——/slappy bot <部位>");
            }
            ImGui.SetCursorScreenPos(segAt + new Vector2(0, segment.Y));
            return changed;
        }

        /// <summary>The dropdowns' bars in the DPS windows: thin, a muted violet apart from the settings' grey boxes.</summary>
        internal static void DpsHeaderStyle(bool push) {
            if(push) {
                ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.29f, 0.23f, 0.40f, 1f));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.36f, 0.29f, 0.49f, 1f));
                ImGui.PushStyleColor(ImGuiCol.HeaderActive, new Vector4(0.41f, 0.33f, 0.55f, 1f));
                ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 4 * UiScale);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6 * UiScale, 2 * UiScale));
                ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 3 * UiScale));
            } else {
                ImGui.PopStyleVar(3);
                ImGui.PopStyleColor(3);
            }
        }

        /// <summary>A dropdown drawn as the rest are: rounded, the tiles' colour.</summary>
        internal static void DpsComboStyle(bool push) {
            if(push) {
                ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(12 * Scale, ImGui.GetStyle().FramePadding.Y));
                ImGui.PushStyleColor(ImGuiCol.FrameBg, TileBg);
                ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, TileHover);
                ImGui.PushStyleColor(ImGuiCol.Button, TileBg);
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, TileHover);
            } else {
                ImGui.PopStyleColor(4);
                ImGui.PopStyleVar(2);
            }
        }

        internal float dpsWantHeight;   // (how tall the DPS window's insides want to be, everything open shown whole - its window fits that, up to a cap)

        private bool DpsWindowBody(float width) {
            var config = plugin.config;
            var changed = false;
            dpsWantHeight = 0f;
            if(SelfLalafell) {
                plugin.dpsPicking = -1;
                plugin.dpsPropOn = false;
                ImGui.TextDisabled("拉拉肥无法使用动态插入系统。");
                return false;
            }
            var draw = ImGui.GetWindowDrawList();
            var left = ImGui.GetCursorScreenPos().X;
            var gap = 5 * Scale;

            // ---------------------------------------------------------------- NOW
            // (Slide: its speed set right there - whose hand or mouth, which of its speeds; Word: what it's doing, before the number)
            float closeAtX(Vector2 rowAt, float rowWidth) => rowAt.X + rowWidth - 20 * Scale - 6 * Scale;
            var rows = new List<(string Who, Vector4 Edge, int Which, Action<int>? Switch, string? Rate, float? Deep, Action? End, (nint Owner, int Kind)? Slide, string Word)>();
            if(SelfActor() is { } me) {
                foreach(var (from, on, which, _) in plugin.dpsNow) {
                    // (GPose: every one posed there - whoever's in it)
                    var posed = Client.IsGPosing;
                    if(!posed && from != me.Address && on != me.Address) continue;
                    // (fingering her: the hand's the one giving, she's taking - the other way round from a shaft)
                    var fingers = DpsHand(which) && plugin.FingeringNow(from, on, which);
                    var giving = fingers ? on == me.Address : from == me.Address;
                    var other = giving ? (fingers ? from : on) : (fingers ? on : from);
                    // (a posed hand: whose hand it is first - the one doing it)
                    var who = posed ? (from == on ? $"{plugin.ShownNameOf(from)}，对自己" : DpsHand(which) || plugin.DpsPoseRim(from, on, which) ? $"{plugin.ShownNameOf(on)}  →  {plugin.ShownNameOf(from)}" : $"{plugin.ShownNameOf(from)}  →  {plugin.ShownNameOf(on)}")
                        : from == on ? "你，对自己" : giving ? $"你  →  {plugin.ShownNameOf(other)}" : $"{plugin.ShownNameOf(other)}  →  你";
                    Action<int>? sw = plugin.CanSwitchDps(from, on, which) ? hole => plugin.SwitchDps(from, on, which, hole) : null;
                    var (f, o, w) = (from, on, which);
                    if(DpsHand(which)) {
                        var hand = which - DpsLeftHand;
                        var speed = on == me.Address ? (config.HandStrokes is { Length: 2 } strokes ? strokes[hand].Speed : 0f)
                            : plugin.RemoteFor(on)?.Hands[hand] is { Stroking: true } held ? held.StrokeSpeed : 0f;
                        // (fingering her, not stroking: said so)
                        rows.Add((who, giving ? Amber : DpsPink, which, sw, fingers ? (speed > 0 ? $"指交 {speed:0} 次/分" : "指交中") : speed > 0 ? $"{speed:0} 次/分" : "撸动中", null, () => plugin.DpsEnd(f, o, w),
                            plugin.RateSlides(on, hand) ? (on, hand) : null, fingers ? "指交 " : string.Empty));
                    } else if(which == 2) {
                        // (the mouth, moved by its owner's settings: its speed - licking: nothing's in anything, no depth)
                        var moved = false; var licks = false;
                        foreach(var oral in plugin.oralNow) if(oral.From == from && oral.On == on) { moved = true; licks = oral.Lick; break; }
                        if(!moved) licks = plugin.OralLicked(from, on, which);
                        var kind = licks ? Plugin.RateLick : Plugin.RateBob;
                        rows.Add((who, giving ? Amber : DpsPink, which, sw, licks ? "舔穴中" : null, licks ? null : plugin.DpsInsideNow(from, on, which) ?? 0f, () => plugin.DpsEnd(f, o, w),
                            moved && plugin.RateSlides(on, kind) ? (on, kind) : null, licks ? "舔舐 " : string.Empty));
                    } else rows.Add((who, giving ? Amber : DpsPink, which, sw, null, plugin.DpsInsideNow(from, on, which) ?? 0f, () => plugin.DpsEnd(f, o, w), null, string.Empty));
                }
                if(plugin.dpsPropOn && plugin.dpsPropShown is >= 0 and <= 2 and var propAt)
                    rows.Add(("测试玩具  →  你", Teal, propAt, null, null, plugin.dpsPropDeep, () => plugin.dpsPropOn = false, null, string.Empty));
                else if(plugin.dpsPropOn && plugin.dpsPropShown is >= 3 and <= 5 and var propHands) {
                    // (in your hands: which - their stroke speed)
                    var hand = propHands == 4 ? 1 : 0;
                    var speed = config.HandStrokes is { Length: 2 } toyStrokes && toyStrokes[hand] != null ? toyStrokes[hand].Speed : 0f;
                    rows.Add(("你  →  测试玩具", Teal, propHands == 4 ? DpsRightHand : DpsLeftHand, null, propHands == 5 ? "双手" : $"{speed:0} 次/分", null, () => plugin.dpsPropOn = false, null, string.Empty));
                }
            }
            // (GPose: the other things posed there - one carried, a leash, a balloon: ended here too)
            rowPicks.Clear();
            rowCogs.Clear();
            rowModes.Clear();
            // (Grab Tits: your hands on them - what they do, picked where the depth would be)
            if(plugin.GrabbingTits) {
                rowModes[rows.Count] = (Plugin.GrabTitsModeNames, plugin.config.GrabTitsMode, to => { plugin.SetGrabTitsMode(to); });
                rows.Add((plugin.GrabTitsWho, Amber, -1, null, null, null, () => plugin.ToggleGrabTits(), null, "抓胸"));
            }
            // (the toy remote: yours on someone's toys, a pair's on yours - RemoteToy.cs)
            foreach(var (remoteLabel, remoteStop) in plugin.RemoteToyRows()) rows.Add((remoteLabel, DpsPink, -1, null, null, null, remoteStop, null, "玩具遥控"));
            if(Client.IsGPosing) {
                foreach(var carry in plugin.sceneCarries.ToArray()) {
                    var (c, d, sc) = (carry.Carrier, carry.One.Target, carry);
                    // (the way of carrying: picked here - the carrier's own list isn't up for an actor)
                    rowPicks[rows.Count] = (CarryOrderNames, Math.Max(Array.IndexOf(CarryData.Order, sc.One.Kind), 0), to => sc.One.Kind = CarryData.Order[to]);
                    // (the cog: where the carried one is, off where that way has them - as the carry window's sliders)
                    rowCogs[rows.Count] = () => {
                        void Slide(string label, ref float value, float most, string format) {
                            ImGui.SetNextItemWidth(150 * Scale);
                            ImGui.DragFloat(label, ref value, Plugin.CarryDragStep(most > 10f ? 0.2f : 0.001f), -most, most, format);
                        }
                        ImGui.TextDisabled("被抱起者：位置");
                        Slide("左 / 右##scx", ref sc.Nudge.X, 2f, "%.3f 米");
                        Slide("上 / 下##scy", ref sc.Nudge.Y, 2f, "%.3f 米");
                        Slide("前 / 后##scz", ref sc.Nudge.Z, 2f, "%.3f 米");
                        ImGui.TextDisabled("旋转");
                        Slide("前倾 / 后仰##scrx", ref sc.Turn.X, 180f, "%.1f\u00b0");
                        Slide("转向##scry", ref sc.Turn.Y, 180f, "%.1f\u00b0");
                        Slide("侧倾##scrz", ref sc.Turn.Z, 180f, "%.1f\u00b0");
                        if(ImGui.Button("重置##screset")) { sc.Nudge = default; sc.Turn = default; }
                    };
                    rows.Add(($"{plugin.ShownNameOf(c)}  →  {plugin.ShownNameOf(d)}", Teal, -1, null, null, null, () => plugin.SceneCarryRemove(c, d), null, "抱起"));
                }
                foreach(var (giver, receiver, hold) in plugin.GposeHandHolds()) {
                    var (g, r, h) = (giver, receiver, hold);
                    rowPicks[rows.Count] = (Plugin.SceneHoldNames, plugin.SceneHoldPick(g, r), to => plugin.SceneHoldPickSet(g, r, to));
                    rows.Add(($"{plugin.ShownNameOf(g)}  →  {plugin.ShownNameOf(r)}", Teal, -1, null, null, null, () => h.Releasing = true, null, "牵手"));
                }
                foreach(var (holder, line) in plugin.poseLeashes.ToArray()) {
                    var (h, l) = (holder, line.Actor);
                    var ln = line;
                    // (the cog: this leash's own - its length, the hand it's in, its look, its clip - and the chain's, all of them)
                    rowCogs[rows.Count] = () => {
                        var config = plugin.config;
                        var length = Math.Max((int)MathF.Round(ln.Length * 100), 10);
                        ImGui.SetNextItemWidth(150 * Scale);
                        if(ImGui.SliderInt(ln.Balloon ? "气球绳长##plen" : "链条长度##plen", ref length, 10, 100, "%d%%")) ln.Length = Math.Clamp(length / 100f, 0.1f, 1f);
                        if(ImGui.Button($"{(ln.Side == 0 ? "左手" : "右手")}##pside")) { ln.Side = 1 - ln.Side; plugin.PoseLeashesChanged(); }
                        if(ImGui.IsItemHovered()) PluginTip.Action("换手");
                        if(!ln.Balloon) {
                            ImGui.SetNextItemWidth(150 * Scale);
                            if(ImGui.BeginCombo("外观##plook", LeashSkinName(ln.Skin))) {
                                foreach(var (skinId, skinName, _) in LeashSkins)
                                    if(ImGui.Selectable(skinName, skinId == SkinPart(ln.Skin)) && skinId != SkinPart(ln.Skin))
                                        plugin.PoseLeashAdd(h, l, ln.Side, KnownSkin(LookKey(TypePart(ln.Skin), skinId, HandlePart(ln.Skin))));
                                ImGui.EndCombo();
                            }
                            if(ln.SpotRest != null && ImGui.Button("扣回原位##pclip")) { ln.SpotRest = null; ln.SpotOut = 0; }
                        }
                        ImGui.Separator();
                        var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                        ImGui.SetNextItemWidth(150 * Scale);
                        if(ImGui.SliderInt(ln.Balloon ? "气球缩放##pscale" : "链条缩放##pscale", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                        if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                        if(!ln.Balloon) {
                            var off = (int)MathF.Round(config.LeashClearance * 100);
                            ImGui.SetNextItemWidth(150 * Scale);
                            if(ImGui.SliderInt("远离身体##pclear", ref off, 0, 50, "%d 厘米")) config.LeashClearance = Math.Clamp(off / 100f, 0f, 0.5f);
                            if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                            ImGui.TextDisabled("按住 Ctrl 点击 / 拖动被拴者：调整扣子位置。");
                        }
                    };
                    rows.Add(($"{plugin.ShownNameOf(h)}  →  {plugin.ShownNameOf(l)}", Teal, -1, null, null, null, () => plugin.GposeLeashRemove(h, l), null, line.Balloon ? "气球" : "牵引绳"));
                }
            }
            for(var i = 0; i < rows.Count; i++) {
                var (who, edge, which, sw, rate, deep, end, slide, word) = rows[i];
                var at = ImGui.GetCursorScreenPos();
                var height = ImGui.GetFrameHeight() + 6 * Scale;
                draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBg), 6 * Scale);
                draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(edge), 6 * Scale, ImDrawFlags.RoundCornersLeft);
                var textY = at.Y + (height - ImGui.GetTextLineHeight()) / 2;
                var x = at.X + 10 * Scale;
                // (who into whom)
                var whoWidth = MathF.Min(ImGui.CalcTextSize(who).X, width * 0.38f);
                ImGui.PushClipRect(new Vector2(x, at.Y), new Vector2(x + whoWidth, at.Y + height), true);
                draw.AddText(new Vector2(x, textY), ImGui.GetColorU32(White), who);
                ImGui.PopClipRect();
                x += whoWidth + 12 * Scale;
                // (the spot: switchable - one you started - or just its name)
                var spotWidth = ImGui.CalcTextSize("右手").X + ImGui.GetFrameHeight() + 28 * Scale;
                ImGui.SetCursorScreenPos(new Vector2(x, at.Y + (height - ImGui.GetFrameHeight()) / 2));
                if(sw is { } doSwitch) {
                    DpsComboStyle(true);
                    ImGui.SetNextItemWidth(spotWidth);
                    var current = which;
                    if(ImGui.Combo($"##dpsnowspot{i}", ref current, DpsWindowSpots, DpsWindowSpots.Length) && current != which) doSwitch(current);
                    DpsComboStyle(false);
                    Tip("立刻换到另一个部位——按现在的状态直接生效");
                } else if(rowPicks.TryGetValue(i, out var pick)) {
                    // (not a DPS, with ways to it - carried, a hand held: which way)
                    DpsComboStyle(true);
                    spotWidth = 0;
                    foreach(var name in pick.Names) spotWidth = MathF.Max(spotWidth, ImGui.CalcTextSize(name).X);
                    spotWidth = MathF.Min(spotWidth + ImGui.GetFrameHeight() + 28 * Scale, at.X + width - x - 110 * Scale);
                    ImGui.SetNextItemWidth(spotWidth);
                    var current = pick.Current;
                    if(ImGui.Combo($"##dpsnowpick{i}", ref current, pick.Names, pick.Names.Length) && current != pick.Current) pick.Set(current);
                    DpsComboStyle(false);
                    var wordSize = ImGui.CalcTextSize(word);
                    draw.AddText(new Vector2(closeAtX(at, width) - 12 * Scale - wordSize.X, textY), ImGui.GetColorU32(Soft), word);
                } else {
                    var chipText = which < 0 ? word : DpsWindowSpots[Math.Clamp(which, 0, 5)];   // (not a DPS: what it is)
                    var chip = new Vector2(ImGui.CalcTextSize(chipText).X + 24 * Scale, ImGui.GetFrameHeight());
                    var chipAt = ImGui.GetCursorScreenPos();
                    draw.AddRectFilled(chipAt, chipAt + chip, ImGui.GetColorU32(TileBg), chip.Y / 2);
                    draw.AddText(chipAt + new Vector2(12 * Scale, (chip.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(Soft), chipText);
                    spotWidth = chip.X;
                }
                x += spotWidth + 14 * Scale;
                // (the cog: this one's own settings - a carry's, a leash's)
                if(rowCogs.TryGetValue(i, out var cogBody)) {
                    var cog = 20 * Scale;
                    var cogAt = new Vector2(x - 6 * Scale, at.Y + (height - cog) / 2);
                    ImGui.SetCursorScreenPos(cogAt);
                    // (named by the row, not its place: a row coming or going above leaves an open one on its own)
                    var cogId = $"{word}|{who}";
                    if(ImGui.InvisibleButton($"##dpsnowcog{cogId}", new Vector2(cog, cog))) ImGui.OpenPopup($"##dpsnowcogpop{cogId}");
                    if(ImGui.IsItemHovered()) draw.AddCircleFilled(cogAt + new Vector2(cog / 2, cog / 2), cog / 2, ImGui.GetColorU32(TileHover), 20);
                    IconText(draw, cogAt + new Vector2(cog / 2, cog / 2), FontAwesomeIcon.Cog, ImGui.IsItemHovered() ? White : Muted, 0.8f);
                    Tip("此项的单独设置");
                    ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8 * Scale);
                    ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
                    ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, ImGui.GetFrameHeight() / 2);
                    if(PluginTip.BeginPopup($"##dpsnowcogpop{cogId}")) { cogBody(); PluginTip.EndPopup(); }
                    ImGui.PopStyleVar(3);
                    x += cog + 4 * Scale;
                }
                // (the x: this one over)
                var close = 20 * Scale;
                var closeAt = new Vector2(at.X + width - close - 6 * Scale, at.Y + (height - close) / 2);
                ImGui.SetCursorScreenPos(closeAt);
                if(ImGui.InvisibleButton($"##dpsnowend{i}", new Vector2(close, close))) end?.Invoke();
                if(ImGui.IsItemHovered()) draw.AddCircleFilled(closeAt + new Vector2(close / 2, close / 2), close / 2, ImGui.GetColorU32(TileHover), 20);
                IconText(draw, closeAt + new Vector2(close / 2, close / 2), FontAwesomeIcon.Times, ImGui.IsItemHovered() ? White : Muted, 0.8f);
                Tip("结束这一项");
                // (how deep - a bar and the centimetres - or how fast)
                var metricRight = closeAt.X - 12 * Scale;
                if(rowModes.TryGetValue(i, out var modes) && metricRight - x > 44 * Scale) {
                    // (its modes: picked right here)
                    var comboWidth = 0f;
                    foreach(var name in modes.Names) comboWidth = MathF.Max(comboWidth, ImGui.CalcTextSize(name).X);
                    comboWidth = MathF.Min(comboWidth + ImGui.GetFrameHeight() + 28 * Scale, metricRight - x);
                    ImGui.SetCursorScreenPos(new Vector2(metricRight - comboWidth, at.Y + (height - ImGui.GetFrameHeight()) / 2));
                    DpsComboStyle(true);
                    ImGui.SetNextItemWidth(comboWidth);
                    var current = modes.Current;
                    if(ImGui.Combo($"##dpsnowmode{i}", ref current, modes.Names, modes.Names.Length) && current != modes.Current) modes.Set(current);
                    DpsComboStyle(false);
                    Tip("手部动作模式——循环：依次切换每种动作");
                    // (how fast: in the room left of the modes)
                    var speedRight = metricRight - comboWidth - 8 * Scale;
                    if(speedRight - x > 40 * Scale) {
                        var speedWidth = MathF.Min(speedRight - x, 170 * Scale);
                        ImGui.SetCursorScreenPos(new Vector2(speedRight - speedWidth, at.Y + (height - ImGui.GetFrameHeight()) / 2));
                        ImGui.SetNextItemWidth(speedWidth);
                        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
                        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, ImGui.GetFrameHeight() / 2);
                        var speed = Math.Clamp(plugin.config.GrabTitsSpeed, 0.25f, 3f) * 100f;
                        var speedFormat = ImGui.CalcTextSize("速度 300%").X + 14 * Scale <= speedWidth ? "速度 %.0f%%" : "%.0f%%";
                        if(ImGui.SliderFloat($"##dpsnowspeed{i}", ref speed, 25f, 300f, speedFormat)) plugin.config.GrabTitsSpeed = Math.Clamp(speed / 100f, 0.25f, 3f);
                        if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                        if(ImGui.IsItemHovered() && !ImGui.GetIO().KeyCtrl && ImGui.GetIO().MouseWheel != 0) { plugin.config.GrabTitsSpeed = Math.Clamp(MathF.Round((speed + ImGui.GetIO().MouseWheel * 5f) / 5f) * 5f / 100f, 0.25f, 3f); plugin.Save(); }
                        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { plugin.config.GrabTitsSpeed = 1f; plugin.Save(); }
                        ImGui.PopStyleVar(2);
                        if(ImGui.IsItemHovered()) PluginTip.Show("手部速度", null, ("恢复为 100%", "右键"));
                    }
                } else if(slide is { } sliding && metricRight - x > 44 * Scale) {
                    // (its speed, set right here - by you or the one it's with: both see it)
                    var right = metricRight;
                    var sliderLeft = x;
                    float sliderWidth;
                    if(deep is { } bobbed) {
                        // (a shaft in the mouth: how deep still - the centimetres, and the bar if there's room)
                        var label = $"{bobbed * 100f:0.0} 厘米";
                        draw.AddText(new Vector2(right - ImGui.CalcTextSize(label).X, textY), ImGui.GetColorU32(Soft), label);
                        right -= ImGui.CalcTextSize("00.0 厘米").X + 8 * Scale;
                        var room = right - x;
                        sliderWidth = room >= 150 * Scale ? Math.Clamp(room - 60 * Scale, 90 * Scale, 150 * Scale) : MathF.Max(room, 30 * Scale);
                        float barLeft = x + sliderWidth + 8 * Scale, barRight = right;
                        if(barRight - barLeft > 20 * Scale) {
                            var barY = at.Y + height / 2 - 3 * Scale;
                            var share = Math.Clamp(bobbed / 0.25f, 0f, 1f);
                            draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barRight, barY + 6 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
                            if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + (barRight - barLeft) * share, barY + 6 * Scale),
                                ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
                            DepthMarks(draw, $"dpsrow{who}{which}", bobbed, barLeft, barY - 0.5f * Scale, barRight - barLeft);
                        }
                    } else {
                        sliderWidth = MathF.Min(right - x, 170 * Scale);
                        sliderLeft = right - sliderWidth;
                        if(DpsHand(which) && sliderLeft - x > 18 * Scale) IconText(draw, new Vector2(sliderLeft - 12 * Scale, at.Y + height / 2), FontAwesomeIcon.HandPaper, Muted, 0.75f);
                    }
                    var (least, most) = Plugin.RateRange[sliding.Kind];
                    var shown = plugin.RateShown(sliding.Owner, sliding.Kind);
                    var value = float.IsFinite(shown) ? Math.Clamp(shown, least, most) : least;
                    // (what it's doing said too, where it fits)
                    var format = ImGui.CalcTextSize($"{word}000 次/分").X + 14 * Scale <= sliderWidth ? $"{word}%.0f 次/分" : ImGui.CalcTextSize("000 次/分").X + 14 * Scale <= sliderWidth ? "%.0f 次/分" : "%.0f";
                    ImGui.SetCursorScreenPos(new Vector2(sliderLeft, at.Y + (height - ImGui.GetFrameHeight()) / 2));
                    ImGui.SetNextItemWidth(sliderWidth);
                    ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
                    ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, ImGui.GetFrameHeight() / 2);
                    if(ImGui.SliderFloat($"##dpsnowrate{i}", ref value, least, most, format)) plugin.RateChange(sliding.Owner, sliding.Kind, value);
                    ImGui.PopStyleVar(2);
                    if(ImGui.IsItemHovered() && !ImGui.GetIO().KeyCtrl && ImGui.GetIO().MouseWheel != 0) plugin.RateChange(sliding.Owner, sliding.Kind, MathF.Round((value + ImGui.GetIO().MouseWheel * 5f) / 5f) * 5f);
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) plugin.RateReset(sliding.Owner, sliding.Kind);
                    if(ImGui.IsItemHovered()) {
                        const string note = "你和搭档双方都可以调节速度。";
                        if(plugin.RateMine(sliding.Owner, sliding.Kind))
                            PluginTip.Show(null, note, ("调节速度", "滚轮"), ("恢复默认", "右键"));
                        else PluginTip.Show(null, note, ("调节速度", "滚轮"));
                    }
                } else if(rate != null) {
                    var rateSize = ImGui.CalcTextSize(rate);
                    draw.AddText(new Vector2(metricRight - rateSize.X, textY), ImGui.GetColorU32(Soft), rate);
                    if(DpsHand(which)) IconText(draw, new Vector2(metricRight - rateSize.X - 14 * Scale, at.Y + height / 2), FontAwesomeIcon.HandPaper, Muted, 0.75f);
                } else if(deep is { } inside) {
                    var label = $"{(inside * 100f):0.0} 厘米";
                    var labelWidth = ImGui.CalcTextSize("00.0 厘米").X;
                    draw.AddText(new Vector2(metricRight - ImGui.CalcTextSize(label).X, textY), ImGui.GetColorU32(Soft), label);
                    var barRight = metricRight - labelWidth - 10 * Scale;
                    var barLeft = MathF.Max(x, barRight - 140 * Scale);
                    if(barRight - barLeft > 20 * Scale) {
                        var barY = at.Y + height / 2 - 3 * Scale;
                        var share = Math.Clamp(inside / 0.25f, 0f, 1f);
                        draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barRight, barY + 6 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
                        if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + (barRight - barLeft) * share, barY + 6 * Scale),
                            ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
                        DepthMarks(draw, $"dpsrow{who}{which}", inside, barLeft, barY - 0.5f * Scale, barRight - barLeft);
                    }
                }
                ImGui.SetCursorScreenPos(new Vector2(left, at.Y + height + 3 * Scale));
            }
            if(rows.Count > 0) ImGui.Dummy(new Vector2(1, 4 * Scale));

            // ---------------------------------------------------------------- START
            if(!Client.IsGPosing) {
                // (give or receive on the left - Auto align on the right, the same line)
                var bottom = config.CompactBottom;
                var segAt = ImGui.GetCursorScreenPos();
                // (the heart at the right, as tall as the two rows beside it - its buttons out; the rows narrower by it)
                var tileHeight = ImGui.GetFrameHeight() + 2 * Scale;
                var segHeight = ImGui.GetFrameHeight() + 2 * Scale;
                var heartSize = segHeight + gap + tileHeight;
                var inner = width - heartSize - gap * 1.5f;
                changed |= DpsRoleSwitch(inner, out var segmentWidth);
                bottom = config.CompactBottom;
                var segment = new Vector2(segmentWidth / 2 - 2 * Scale, segHeight);
                var afterSwitch = ImGui.GetCursorScreenPos();
                ImGui.SetCursorScreenPos(new Vector2(left + width - heartSize, segAt.Y));
                HeartRound("dpswindow", heartSize);
                changed |= DpsSwitch("dpsautoalign", "自动对齐", ref config.AutoAlign, new Vector2(left + inner, segAt.Y + (segment.Y - 18 * Scale) / 2));
                Tip("开始前先与对方对齐——SimpleHeels 会移动你，动画也会与对方同步。");
                // (Toys: right after Give / Receive - lit while one's held)
                var toysSize = new Vector2(ImGui.CalcTextSize("玩具").X + 36 * Scale, segment.Y);
                var toysAt = new Vector2(segAt.X + segmentWidth + 8 * Scale, segAt.Y);
                ImGui.SetCursorScreenPos(toysAt);
                if(ToyButton("dpstoybox", "玩具", toysSize, plugin.toyboxWindow?.IsOpen == true || plugin.HoldingToys)) plugin.toyboxWindow?.Toggle();
                Tip("可拿在左手或右手的互动玩具");
                if(rows.Count > 0) {
                    // (Stop all: between the switch and Auto align - only while something's going on)
                    var stopSize = new Vector2(ImGui.CalcTextSize("停止").X + 14 * Scale, ImGui.GetTextLineHeight() + 4 * Scale);
                    var alignWidth = ImGui.CalcTextSize("自动对齐").X + 8 * Scale + 36 * Scale;
                    var stopX = MathF.Max(toysAt.X + toysSize.X + 6 * Scale, left + inner - alignWidth - 22 * Scale - stopSize.X);
                    ImGui.SetCursorScreenPos(new Vector2(stopX, segAt.Y + (segment.Y - stopSize.Y) / 2));
                    if(DpsPill("dpsstopall", "停止", stopSize, Stop)) { plugin.DpsStopAll(); plugin.dpsPropOn = false; }
                    Tip("结束所有与你有关的进行中项目——你的，以及别人在你身上的。");
                }
                ImGui.SetCursorScreenPos(afterSwitch);
                ImGui.SetCursorScreenPos(new Vector2(left, segAt.Y + segment.Y + gap));
                // (the spots: short words, as many across as fit - the rest wrap)
                var least = 58 * Scale;
                var across = Math.Clamp((int)MathF.Floor((inner + gap) / (least + gap)), 1, 6);
                var tile = (inner - gap * (across - 1)) / across;
                var spotsAt = ImGui.GetCursorScreenPos();
                for(var k = 0; k < DpsTileOrder.Length; k++) {
                    var which = DpsTileOrder[k];
                    var column = k % across;
                    var row = k / across;
                    ImGui.SetCursorScreenPos(spotsAt + new Vector2(column * (tile + gap), row * (tileHeight + gap)));
                    var lit = (bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which)) || (which == DpsTits && plugin.GrabbingTits);   // (as the main window's)
                    if(TextTile($"dpsgo{(bottom ? "r" : "g")}{which}", DpsShortSpots[which], tile, tileHeight, lit, bottom ? DpsPinkLit : AmberLit)) DpsSpotClicked(which, bottom);
                    BindPopup($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                DpsPartPicker();
                var spotRows = (DpsTileOrder.Length + across - 1) / across;
                ImGui.SetCursorScreenPos(new Vector2(left, spotsAt.Y + spotRows * (tileHeight + gap) + 3 * Scale));
                // (how fast you and your partner go - right-click: back to 100%)
                changed |= DpsSpeedSlider(width, "你和搭档的动作速度");
                ImGui.SetCursorScreenPos(new Vector2(left, ImGui.GetCursorScreenPos().Y + 3 * Scale));
            } else {
                plugin.optionsWindow.DpsPose();
                ImGui.Dummy(new Vector2(1, 8 * Scale));
            }

            // ---------------------------------------------------------------- SETTINGS
            {
                // (a thin bar like the dropdowns below - no taller: a touch of colour at its left, its name, the arrow after it)
                var barAt = ImGui.GetCursorScreenPos();
                var open = config.DpsSettingsOpen;
                var barHeight = ImGui.GetFontSize() + 4 * Scale;
                var word = "设置";
                var wordSize = ImGui.CalcTextSize(word);
                var barWidth = wordSize.X + 40 * Scale;
                var pressed = ImGui.InvisibleButton("##dpssettingsfold", new Vector2(barWidth, barHeight));
                var hovered = ImGui.IsItemHovered();
                if(hovered) draw.AddRectFilled(barAt, barAt + new Vector2(barWidth, barHeight), ImGui.GetColorU32(TileBg), 4 * Scale);
                draw.AddRectFilled(barAt, barAt + new Vector2(3 * Scale, barHeight), ImGui.GetColorU32(new Vector4(0.55f, 0.45f, 0.78f, 1f)), 2 * Scale);
                draw.AddText(barAt + new Vector2(10 * Scale, (barHeight - wordSize.Y) / 2), ImGui.GetColorU32(hovered ? White : Soft), word);
                IconText(draw, barAt + new Vector2(10 * Scale + wordSize.X + 10 * Scale, barHeight / 2), open ? FontAwesomeIcon.CaretDown : FontAwesomeIcon.CaretRight, hovered ? White : Soft, 0.8f);
                if(pressed) { config.DpsSettingsOpen = !open; changed = true; }
                // (at the bar's right: whether a DPS starting brings this window up)
                changed |= DpsSwitch("dpsautoopen", "自动打开", ref config.DpsAutoOpen, new Vector2(left + width, barAt.Y + (barHeight - 18 * Scale) / 2));
                Tip("DPS 开始时自动打开此窗口");
                // (between the two: everyone in a DPS around you started over together - as /slappy sync)
                {
                    var syncLabel = "同步动画";
                    var syncSize = new Vector2(ImGui.CalcTextSize(syncLabel).X + 36 * Scale, barHeight);
                    var from = barAt.X + barWidth + 8 * Scale;
                    var to = left + width - 36 * Scale - ImGui.CalcTextSize("自动打开").X - 16 * Scale;
                    if(to - from >= barHeight) {
                        var compact = to - from < syncSize.X;
                        if(compact) syncSize.X = barHeight;
                        ImGui.SetCursorScreenPos(new Vector2(from + (to - from - syncSize.X) / 2, barAt.Y));
                        if(ActionButton("##dpssyncanims", FontAwesomeIcon.Sync, compact ? null : syncLabel, syncSize, false, Sky, TileBg)) plugin.AnimSyncCommand();
                        Tip("让附近所有参与 DPS 的角色同时从头播放动画，仅影响你的画面。");
                    }
                }
                ImGui.SetCursorScreenPos(new Vector2(left, barAt.Y + barHeight + 4 * Scale));
                if(!open) return changed;   // (folded: just its name)
                // (GPose, or an actor of yours about: whose settings these are - yours, or an actor's own - above the presets)
                plugin.DrawGposeProfilePicker(Scale);
                // (one row: the presets and Save on the left - the test toy and your spots' setup on the right; the toy lit while
                // it's out - its settings then a dropdown of their own, first among the rest)
                {
                    var pillHeight = ImGui.GetFrameHeight();
                    var setupLabel = "配置穴";
                    var setupSize = new Vector2(ImGui.CalcTextSize(setupLabel).X + 36 * Scale, pillHeight);
                    var toyLabel = "测试玩具";
                    var toySize = new Vector2(ImGui.CalcTextSize(toyLabel).X + 36 * Scale, pillHeight);
                    var rowAt = ImGui.GetCursorScreenPos();
                    var rightWidth = setupSize.X + gap + toySize.X;
                    DpsComboStyle(true);
                    var saveWidth = OptionsWindow.PresetSaveWidth;
                    var presetWidth = MathF.Max(40 * Scale, width - rightWidth - gap * 2 - saveWidth - ImGui.GetStyle().ItemSpacing.X);
                    changed |= plugin.DpsPresetsBar(Scale, presetWidth / Scale, false);
                    DpsComboStyle(false);
                    var presetEnd = ImGui.GetCursorScreenPos();
                    ImGui.SetCursorScreenPos(new Vector2(left + width - setupSize.X, rowAt.Y));
                    if(ActionButton("##dpssetup", FontAwesomeIcon.SlidersH, setupLabel, setupSize, false, Amber, TileBg)) plugin.dpsConfigWindow.Toggle();
                    Tip("你的部位在哪里、如何进入");
                    ImGui.SetCursorScreenPos(new Vector2(left + width - setupSize.X - gap - toySize.X, rowAt.Y));
                    var toyOn = plugin.dpsPropOn;
                    if(ToyButton("dpstoy", toyLabel, toySize, toyOn)) plugin.dpsPropOn = !toyOn;
                    Tip(toyOn ? "收起测试玩具" : "一根只在你屏幕上出现的粉色玩具，自己进出——你会像对配对玩家那样对它作出反应");
                    ImGui.SetCursorScreenPos(new Vector2(left, MathF.Max(presetEnd.Y, rowAt.Y + pillHeight + 4 * Scale)));
                }
                plugin.optionsWindow.DpsSearchBox(width);
                // (the sections: thin dropdowns, each lit while in use - scrolling in whatever height the window has left)
                var rest = MathF.Max(ImGui.GetContentRegionAvail().Y, 60 * Scale);
                var sectionsTop = ImGui.GetCursorPosY();
                if(ImGui.BeginChild("##dpssections", new Vector2(width, rest), false)) {
                    DpsHeaderStyle(true);
                    ImGui.PushItemWidth(MathF.Min(200 * Scale, width - 120 * Scale));
                    changed |= plugin.optionsWindow.DpsResults(config);
                    ImGui.PopItemWidth();
                    DpsHeaderStyle(false);
                    dpsWantHeight = sectionsTop + ImGui.GetCursorPosY();   // (all of what's open in there, whole)
                }
                ImGui.EndChild();
            }
            return changed;
        }

        private int capturingSoFar;

    }
}
