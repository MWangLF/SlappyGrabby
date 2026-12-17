using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed class SettingsWindow : Window {
        private readonly Plugin plugin;

        public SettingsWindow(Plugin plugin) : base($"Slappy & Grabby {BuildVersion}###GrabbySlappy") {
            this.plugin = plugin;
            // (resizable - its shape kept: dragged wider or taller, all of it grows with it, text, tiles, buttons; smaller,
            // all of it shrinks - nothing's ever cut off)
            Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            Size = new Vector2(560, 420);
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        // (how much bigger or smaller than as it comes it's drawn - from how wide the window's been made: 0.7 up to 2)
        private static float zoom = 1f;
        private float baseWidth;
        private const float MinZoom = 0.7f, MaxZoom = 2.5f;
        private float baseHeight;       // (how tall what's in it is, as it comes - last frame's)
        private Vector2 lastSize;       // (the window's size as last set - which side was dragged since)
        private float kept = 1f;        // (how big it's drawn, kept between frames)

        // (the colours it's drawn in: warm - coral, teal, amber on charcoal)
        internal static readonly Vector4 White = new(1f, 1f, 1f, 1f);
        internal static readonly Vector4 Coral = new(1f, 0.45f, 0.4f, 1f);
        internal static readonly Vector4 CoralLit = new(0.84f, 0.3f, 0.27f, 1f);
        internal static readonly Vector4 Teal = new(0.28f, 0.84f, 0.74f, 1f);
        internal static readonly Vector4 TealLit = new(0.12f, 0.56f, 0.49f, 1f);
        internal static readonly Vector4 Amber = new(1f, 0.72f, 0.3f, 1f);
        internal static readonly Vector4 AmberLit = new(0.82f, 0.5f, 0.12f, 1f);
        internal static readonly Vector4 Sky = new(0.45f, 0.72f, 1f, 1f);
        internal static readonly Vector4 Muted = new(0.66f, 0.62f, 0.6f, 1f);
        internal static readonly Vector4 Soft = new(0.93f, 0.9f, 0.87f, 1f);
        internal static readonly Vector4 Good = new(0.5f, 0.92f, 0.55f, 1f);
        internal static readonly Vector4 Wait = new(1f, 0.8f, 0.4f, 1f);
        // (the panels' and tiles' grounds: the Dalamud theme's own - its frames, its buttons)
        internal static Vector4 CardBg => Theme(ImGuiCol.FrameBg);
        internal static Vector4 TileBg => Theme(ImGuiCol.Button);
        internal static Vector4 TileHover => Theme(ImGuiCol.ButtonHovered);
        private static Vector4 Theme(ImGuiCol which) => ImGui.ColorConvertU32ToFloat4(ImGui.GetColorU32(which));
        internal static readonly Vector4 Stop = new(0.78f, 0.14f, 0.16f, 1f);
        internal static readonly Vector4 StopHover = new(0.92f, 0.22f, 0.24f, 1f);

        private bool syncOpen;
        private bool compact;        // (every section folded: the compact window)
        private bool narrow;         // (once compact: the window stays that narrow - sections unfolded wrap into it; dragged wider: the full layout)
        private float lastCardHeight;
        private bool resizing;
        private Vector2 fitChrome, fitNatural;   // (around what's in it / what's in it as it comes - last frame's, for ZoomDrag)
        private (bool, bool) fitLayout;             // (narrow / compact when they were taken: held still while it's dragged)
        private bool dragByWidth;                   // (a drag: by the width, or - the top or bottom dragged - the height; set as it starts)
        private int keysDrawnFrame;  // (the frame the keybinds tab caught keys in - not caught twice)

        // (dragged bigger or smaller: the frame keeps the window's shape, from the smallest it's drawn to the biggest; a bit
        // under the smallest lets the full window fold to the compact one)
        public override void PreDraw() {
            ZoomDrag.Constrain(fitChrome, fitNatural, compact || narrow ? MinZoom : MinZoom - 0.05f, MaxZoom);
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

        // (sync: folded away each time the window opens; the DPS: as you last left it - open to begin with)
        public override void OnOpen() {
            syncOpen = false;
            // (the first time: the introduction over it)
            if(!plugin.config.IntroSeen) plugin.introWindow.IsOpen = true;
        }

        public override void Draw() {
            var config = plugin.config;
            var changed = false;
            var style = ImGui.GetStyle();
            if(!string.IsNullOrEmpty(plugin.hookProblem)) {
                ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), plugin.hookProblem);
                ImGui.Spacing();
            }
            // the width everything's laid out to - worked out from what's in it (not the window's own width: lined up
            // to that, the auto-size could never shrink back)
            var left = ImGui.GetCursorPosX();
            // (its width as it comes - worked out at the font's own size; then everything as much bigger as the window's wider)
            zoom = 1f;
            ImGui.SetWindowFontScale(1f);
            compact = !config.TogetherOpen && !config.FunOpen && !config.DpsSectionOpen && !syncOpen;
            if(compact) narrow = true;
            // (Together, Fun and DPS all unfolded: the big window again - not a tower of them)
            if(narrow && config.TogetherOpen && config.FunOpen && config.DpsSectionOpen) { narrow = false; kept = MathF.Min(kept, 1f); }
            baseWidth = LayoutWidth(config);
            // (how big: from the side that was dragged - its width, or its height - and then the window made just that size)
            var padding = ImGui.GetStyle().WindowPadding;
            var size = ImGui.GetWindowSize();
            var contentTop = ImGui.GetCursorStartPos().Y;
            var fromWidth = (size.X - padding.X * 2) / MathF.Max(baseWidth, 1f);
            var fromHeight = fitNatural.Y > 1f ? (size.Y - contentTop - padding.Y) / fitNatural.Y : fromWidth;
            // (only while it's being resized: otherwise the size stays put - something opening inside just makes it taller)
            var dx = MathF.Abs(size.X - lastSize.X);
            var dy = MathF.Abs(size.Y - lastSize.Y);
            // (being dragged: ZoomDrag keeps the frame the window's shape, so the width says how big - the height only when
            // the top or bottom is dragged)
            var wasResizing = resizing;
            resizing = ImGui.IsMouseDown(ImGuiMouseButton.Left) && (resizing || dx > 0.5f || dy > 0.5f);
            if(resizing && !wasResizing) dragByWidth = dx > 0.5f || dy <= 0.5f;
            var byWidth = resizing ? dragByWidth : dx > 0.5f || dy <= 0.5f;
            if(lastSize == default) kept = Math.Clamp(fromWidth, MinZoom, MaxZoom);
            else if(dx > 0.5f || dy > 0.5f) {
                var wantZoom = byWidth ? fromWidth : fromHeight;
                // (narrow, dragged wider - wide enough for the full layout: the full layout)
                if(narrow && !compact && byWidth && size.X > lastSize.X) {
                    var full = FullLayoutWidth(config);
                    var fullZoom = (size.X - padding.X * 2) / MathF.Max(full, 1f);
                    if(fullZoom >= MinZoom + 0.05f) { narrow = false; baseWidth = full; wantZoom = fullZoom; }
                }
                // (dragged smaller than the full window goes: everything folds - the compact window)
                if(!compact && !narrow && byWidth && wantZoom < MinZoom - 0.02f) {
                    config.TogetherOpen = config.FunOpen = config.DpsSectionOpen = false;
                    syncOpen = false;
                    compact = narrow = true;
                    changed = true;
                    baseWidth = LayoutWidth(config);
                    wantZoom = (size.X - padding.X * 2) / MathF.Max(baseWidth, 1f);
                }
                kept = ZoomDrag.Snap(Math.Clamp(wantZoom, MinZoom, MaxZoom));
            }
            // (Ctrl + the wheel: a tenth bigger or smaller; a size picked either way is what windows not sized yet open at)
            if(ZoomDrag.Wheel(ref kept, MinZoom, MaxZoom) || (wasResizing && !resizing)) { config.LastWindowZoom = kept; changed = true; }
            zoom = kept;
            using var zoomed = SharpFonts.Begin(zoom);
            var layout = baseWidth * zoom;
            plugin.layoutLeft = left;
            plugin.layoutWidth = layout;
            var draw = ImGui.GetWindowDrawList();
            // (a key being set from a button's right-click: caught here, the keybinds tab not open)
            if(plugin.CapturingKey != 0 && ImGui.GetFrameCount() != keysDrawnFrame) { plugin.CaptureGuardTick(); CaptureKey(config); }

            // ---- the header: the badge, the name - and under it whether you're connected; the round buttons at the right
            if(narrow) changed |= CompactHeader(layout);
            else {
                var top = ImGui.GetCursorScreenPos();
                var badge = 42 * Scale;   // (the header's height)
                // (the plugin's on / off switch at the left - its name's in the title bar already)
                changed |= OnOffSwitch(top + new Vector2(2 * Scale, (badge - 20 * Scale) / 2));
                // (the round buttons: stats, keybinds, settings - Dev with the dev key - and Discord)
                var round = 32 * Scale;
                var discordWidth = MathF.Max(ImGui.CalcTextSize("Discord").X, ImGui.CalcTextSize("Ko-Fi").X) + 22 * Scale;
                var count = plugin.IsDev() ? 4 : 3;
                var x = top.X + layout - discordWidth - count * (round + 6 * Scale);
                ImGui.SetCursorScreenPos(new Vector2(x, top.Y + (badge - round) / 2));
                if(plugin.IsDev()) {
                    if(RoundIcon("dev", FontAwesomeIcon.Wrench, round)) plugin.devWindow.Toggle();
                    Tip("开发者工具");
                    ImGui.SameLine(0, 6 * Scale);
                }
                if(RoundIcon("stats", FontAwesomeIcon.ChartBar, round)) plugin.statsWindow.Toggle();
                Tip("你的统计");
                ImGui.SameLine(0, 6 * Scale);
                if(RoundIcon("keys", FontAwesomeIcon.Keyboard, round)) plugin.optionsWindow.ShowKeys();
                Tip("按键——你的键位，以及它们何时生效");
                ImGui.SameLine(0, 6 * Scale);
                if(RoundIcon("settings", FontAwesomeIcon.Cog, round)) plugin.optionsWindow.Toggle();
                Tip("设置——授权、脱衣、音效、亲吻、牵手……");
                // (Discord over Ko-Fi: one button, split across)
                ImGui.SameLine(0, 6 * Scale);
                ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, top.Y));
                SplitLinks(discordWidth, badge);
                // (a line under it all: coral into amber)
                var lineY = top.Y + badge + 10 * Scale;
                draw.AddRectFilledMultiColor(new Vector2(top.X, lineY), new Vector2(top.X + layout, lineY + 2 * Scale),
                    ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
                ImGui.SetCursorScreenPos(new Vector2(top.X, lineY + 12 * Scale));
            }

            // (the plugin off: everything below greyed out)
            ImGui.BeginDisabled(!config.Enabled);
            // ---- right now: what's going on with you - and STOP ALL beside it
            {
                var stopWidth = (narrow ? 34 : 150) * Scale;
                BeginCard(Coral);
                var cardStartY = ImGui.GetCursorPosY();
                CardTitle("当前状态", Coral);
                nowRight = CardInsetLeft + layout - CardInset * 2 - stopWidth - 12 * Scale;
                var anything = false;
                anything |= NowHands();
                // (each with its x: that one over)
                if(plugin.KissingNow(out var kissed)) { if(NowRow(FontAwesomeIcon.Kiss, "亲吻", plugin.NameOf(kissed), null, "kissnow")) plugin.EndKissFromUi(); anything = true; }
                if(plugin.hugOn != 0) { if(NowRow(FontAwesomeIcon.Heart, "拥抱", plugin.NameOf(plugin.hugOn), null, "hugnow")) plugin.HugRelease(); anything = true; }
                foreach(var c in plugin.carries.ToArray()) { if(NowRow(FontAwesomeIcon.PeopleCarry, "抱起", c.Name.Length > 0 ? c.Name : plugin.NameOf(c.Target), null, $"carry{c.Target:X}")) plugin.CarryStopOne(c, string.Empty); anything = true; }
                foreach(var l in plugin.leashLines.ToArray()) { if(NowRow(FontAwesomeIcon.Link, "牵引绳", $"拴着 {plugin.NameOf(l.Actor)}", null, $"leash{l.Actor:X}{l.Slot}")) plugin.UnclipLeash(l.Actor); anything = true; }
                if(plugin.leashLines.Count == 0 && plugin.leashCarry) { if(NowRow(FontAwesomeIcon.Link, "牵引绳", "拿在手里", null, "leashcarry")) { plugin.HideMyLeashNow(); plugin.leashCarry = false; } anything = true; }
                if(plugin.fightOn) { if(NowRow(FontAwesomeIcon.FistRaised, "打斗", "正在进行", null, "fightnow")) plugin.FightCommand("leave"); anything = true; }
                if(plugin.phoneUp) { if(NowRow(FontAwesomeIcon.MobileAlt, "手机", "拿在手里", null, "phonenow")) plugin.PutPhoneAway(); anything = true; }
                if((config.DangleParts & LooseAll) != 0) { if(NowRow(FontAwesomeIcon.Feather, "布娃娃", "肢体松垂中", null, "danglenow")) { config.DangleParts = 0; changed = true; } anything = true; }
                if(!anything) {
                    ImGui.TextColored(Muted, "当前没有进行中的互动。");
                    if(!narrow) ImGui.TextColored(Muted, "选中一个人，再从下面选一个动作。");
                }
                // (STOP ALL: at the card's right, as tall as what's beside it - at least a good big button)
                var rowsEnd = ImGui.GetCursorPosY();
                var height = MathF.Max(rowsEnd - cardStartY - style.ItemSpacing.Y, (narrow ? 44 : 64) * Scale);
                ImGui.SetCursorPos(new Vector2(CardInsetLeft + layout - CardInset * 2 - stopWidth, cardStartY));
                if(narrow ? StopCircle(CardInsetLeft + layout - CardInset * 2, cardStartY, stopWidth) : StopButton(new Vector2(stopWidth, height))) StopAll();
                if(narrow) Tip("全部停止");
                else Tip("全部停止：所有手松开、牵引绳回到手中、抱着的人放下、所有 DPS 结束、\n手机收起、未开启「保持布娃娃」时解除布娃娃效果、退出打斗、没人再跟你同行——并从配对玩家的牵引绳上脱离。\n等同于“全部松开”按键与 /slappy stop。");
                ImGui.SetCursorPosY(MathF.Max(rowsEnd, cardStartY + height + style.ItemSpacing.Y));
                EndCard(layout);
            }

            // ---- together | fun: the commands as tiles, side by side - lit while they're going
            {
                var gap = 8 * Scale;
                var top = ImGui.GetCursorScreenPos();
                var tiles = new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
                    ("hold", FontAwesomeIcon.HandHoldingHeart, "牵手", plugin.AnyHandHeld(), plugin.HoldCommand, "牵起目标的手（5 米内）——再按一次：松手。没有目标时：松开所有人。（/slappy hold）"),
                    ("carry", FontAwesomeIcon.PeopleCarry, "抱起", plugin.carries.Count > 0, () => plugin.CarryCommand(), "抱起目标（站在对方旁边）——配对玩家会先征求同意，也可以是 NPC，最多同时抱四个。\n对着已抱着的人使用：放下。没有目标时：打开你抱着谁的列表。（/slappy carry）"),
                    ("kiss", FontAwesomeIcon.Kiss, "亲吻目标", plugin.kissTimedOn != 0, plugin.KissTargetCommand, "与身旁的目标轻轻一吻——配对玩家会先征求同意，除非对方始终允许你。（/slappy kiss target）"),
                    ("hug", FontAwesomeIcon.Heart, "拥抱", plugin.hugOn != 0, plugin.HugCommand, "从你站的位置伸臂抱住目标——再按一次：松开。（/slappy hug）"),
                    ("leash", FontAwesomeIcon.Link, "牵引绳", plugin.leashLines.Count > 0 || plugin.leashCarry, () => plugin.LeashCommand(null), "选一条牵引绳拿在手里，然后按住 Ctrl 或 Alt 点击近处的人把它扣上。（/slappy leash）"),
                };
                var fun = new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
                    ("fight", FontAwesomeIcon.FistRaised, "打斗", plugin.fightOn, () => plugin.FightCommand(string.Empty), "与目标打一场——或打开打斗菜单。（/slappy fight）"),
                    ("phone", FontAwesomeIcon.MobileAlt, "手机", plugin.phoneUp, plugin.PhoneCommand, "手里拿一台手机——自拍、后置摄像头，或看自己拿着它。完成度很低！（/slappy phone）"),
                    ("dangle", FontAwesomeIcon.Feather, "布娃娃", (config.DangleParts & LooseAll) != 0, plugin.dangleWindow.Toggle, "选择哪些肢体松垂。（/slappy dangle）"),
                    ("balloon", BalloonIcon, "气球", plugin.leashLines.Exists(l => l.Balloon), plugin.BalloonButton, "用绳子把你的目标拴在你手上方，像气球一样飘着——可以是 NPC 或配对玩家。\n没有选中目标时：打开气球窗口。（/slappy balloon）"),
                };
                // (both unfolded: side by side, each as wide as its tiles; one: it across, the other a row of small buttons;
                // folded: rows)
                if(config.TogetherOpen && config.FunOpen && !narrow) {
                    var share = (layout - gap) * tiles.Length / (tiles.Length + fun.Length);
                    changed |= TileCard(top, share, "同行", Coral, CoralLit, tiles, ref config.TogetherOpen);
                    var leftHeight = lastCardHeight;
                    changed |= TileCard(top + new Vector2(share + gap, 0), layout - gap - share, "娱乐", Teal, TealLit, fun, ref config.FunOpen);
                    ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + MathF.Max(leftHeight, lastCardHeight) + 8 * Scale));
                } else {
                    // (the tile width side by side - alone, a card's tiles stay that wide)
                    var sideShare = (layout - gap) * tiles.Length / (tiles.Length + fun.Length);
                    var sideTile = narrow ? float.MaxValue : (sideShare - CardInset * 2 - 6 * Scale * (tiles.Length - 1)) / tiles.Length;
                    if(config.TogetherOpen) {
                        changed |= TileCard(top, layout, "同行", Coral, CoralLit, tiles, ref config.TogetherOpen, sideTile);
                        ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + lastCardHeight + 8 * Scale));
                    } else changed |= CompactTiles("together", "同行", Coral, CoralLit, tiles, ref config.TogetherOpen, layout);
                    var funTop = ImGui.GetCursorScreenPos();
                    if(config.FunOpen) {
                        changed |= TileCard(funTop, layout, "娱乐", Teal, TealLit, fun, ref config.FunOpen, sideTile);
                        ImGui.SetCursorScreenPos(new Vector2(funTop.X, funTop.Y + lastCardHeight + 8 * Scale));
                    } else changed |= CompactTiles("fun", "娱乐", Teal, TealLit, fun, ref config.FunOpen, layout);
                }
            }

            // ---- DPS: yours into their spot (give) or theirs into yours (receive)
            // (folded away like sync: what's going on with you at the right)
            bool giving = false, receiving = false;
            for(var w = 0; w < 5; w++) { giving |= plugin.GivingIn(w); receiving |= plugin.ReceivingIn(w); }
            var dpsSummary = giving && receiving ? "正在给予与接受" : giving ? "正在给予" : receiving ? "正在接受" : string.Empty;
            var dpsOpen = config.DpsSectionOpen;
            if(dpsOpen) SectionBar("dps", FontAwesomeIcon.Fire, "动态插入系统（18+）", dpsSummary, Amber, ref dpsOpen, layout);
            else changed |= CompactDps(ref dpsOpen, layout);
            if(dpsOpen != config.DpsSectionOpen) { config.DpsSectionOpen = dpsOpen; changed = true; }
            if(dpsOpen) {
            BeginCard(Amber);
            {
                var inner = layout - CardInset * 2;
                var gap = 6 * Scale;
                var rowLeft = ImGui.GetCursorScreenPos().X;
                // (give or receive - one switch - and the DPS window's button at the right)
                var round = 28 * Scale;
                var rowTop = ImGui.GetCursorScreenPos();
                // (the heart first - its buttons out - then the switch; the heart centred on the switch's row once it's drawn)
                ImGui.SetCursorScreenPos(rowTop + new Vector2(round + gap, 0));
                changed |= DpsRoleSwitch(inner - round * 2 - gap * 2, out _);
                var bottom = config.CompactBottom;
                var afterSwitch = ImGui.GetCursorScreenPos();
                ImGui.SetCursorScreenPos(new Vector2(rowLeft, rowTop.Y + (afterSwitch.Y - rowTop.Y - round) / 2));
                HeartRound("card", round);
                ImGui.SetCursorScreenPos(new Vector2(rowLeft + inner - round, rowTop.Y + (afterSwitch.Y - rowTop.Y - round) / 2));
                if(RoundIcon("dpssettings", FontAwesomeIcon.SlidersH, round)) plugin.OpenDps(true);
                Tip("DPS 窗口——正在进行的、测试玩具、晃动、音效、叫声和你的部位");
                ImGui.SetCursorScreenPos(new Vector2(rowLeft, afterSwitch.Y + gap));
                // (the spots: words, as many across as fit - the rest wrap)
                var least = 74 * Scale;
                var across = Math.Clamp((int)MathF.Floor((inner + gap) / (least + gap)), 1, 5);
                var tile = (inner - gap * (across - 1)) / across;
                var tileHeight = ImGui.GetFrameHeight() + 8 * Scale;
                var spotsAt = ImGui.GetCursorScreenPos();
                // (four across at most: the hands are one tile, split - L Hand | R Hand - as wide as two of the others, the
                // short words narrower. Too narrow for that: as many across as fit, all the same)
                across = Math.Min(across, 5);
                var oneRow = across == 5;
                tile = oneRow ? (inner - gap * 5) / 6 : (inner - gap * (across - 1)) / across;
                int[] cardOrder = { 0, 1, 2, DpsTits, DpsLeftHand };
                for(var k = 0; k < cardOrder.Length; k++) {
                    var which = cardOrder[k];
                    ImGui.SetCursorScreenPos(spotsAt + (oneRow ? new Vector2(k * (tile + gap), 0) : new Vector2(k % across * (tile + gap), k / across * (tileHeight + gap))));
                    if(which == DpsLeftHand) {
                        var handsWidth = oneRow ? tile * 2 + gap : tile;
                        var litL = bottom ? plugin.ReceivingIn(DpsLeftHand) : plugin.GivingIn(DpsLeftHand);
                        var litR = bottom ? plugin.ReceivingIn(DpsRightHand) : plugin.GivingIn(DpsRightHand);
                        var side = SplitTextTile($"{(bottom ? "r" : "g")}hands", "左手", "右手", handsWidth, tileHeight, litL, litR, bottom ? DpsPinkLit : AmberLit);
                        if(side >= 0) DpsSpotClicked(side == 0 ? DpsLeftHand : DpsRightHand, bottom);
                        continue;
                    }
                    var lit = bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which);
                    if(TextTile($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], tile, tileHeight, lit, bottom ? DpsPinkLit : AmberLit)) DpsSpotClicked(which, bottom);
                    if(which == DpsTits) Tip(bottom ? "/slappy bot tits：你为目标乳交" : "/slappy top tits：目标为你乳交");
                    else Tip(bottom ? $"/slappy bot：目标的插入你的{DpsNames[which]}" : $"/slappy top：你的插入目标的{DpsNames[which]}");
                    BindPopup($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                DpsPartPicker();
                ImGui.SetCursorScreenPos(new Vector2(rowLeft, spotsAt.Y + (oneRow ? 1 : (5 + across - 1) / across) * (tileHeight + gap)));
            }
            EndCard(layout);
            }

            // ---- sync: folded away - its own card, its state at the right
            {
                var summary = !config.SyncEnabled ? "关闭" : plugin.sync?.Status == "已连接" ? "已连接" : "连接中";
                // (its row the same folded or not - how many pairs near you, connected and how many online, in green; unfolded:
                // the settings under it)
                CompactSync(layout);
                if(syncOpen) {
                    BeginCard(Sky);
                    changed |= plugin.DrawSyncSettings();
                    EndCard(layout);
                }
            }

            ImGui.EndDisabled();
            if(changed) plugin.Save();
            // (what's in it, as tall as it is as it comes - and the window just big enough for it all at this size)
            baseHeight = (ImGui.GetCursorPosY() - contentTop) / zoom;
            // (while it's dragged, the shape it started with - unless the layout changed under the mouse: a new font size
            // lays out a hair taller or shorter, and that fed back into the drag could flick between two sizes)
            if(!resizing || fitLayout != (narrow, compact)) {
                fitChrome = new Vector2(padding.X * 2, contentTop + padding.Y);
                fitNatural = new Vector2(baseWidth, baseHeight);
                fitLayout = (narrow, compact);
            }
            var wanted = new Vector2(layout + padding.X * 2, contentTop + baseHeight * zoom + padding.Y);
            wanted = new Vector2(MathF.Round(wanted.X), MathF.Round(wanted.Y));
            // (mid-drag too: a side dragged moves only that side, the rest of the window follows it here)
            if(MathF.Abs(size.X - wanted.X) > 1f || MathF.Abs(size.Y - wanted.Y) > 1f) ImGui.SetWindowSize(wanted);
            lastSize = wanted;
            zoom = 1f;
        }

        /// <summary>STOP ALL: everything lets go - DPS, the phone, dangling limbs (the penis's too - the dynamic penis has
        /// it now), a fight too.</summary>
        private void StopAll() {
            plugin.LetGoOfEverything("settings button");
            if(plugin.phoneUp) plugin.PutPhoneAway();
            // (the limbs stop hanging loose - all of them)
            if((plugin.config.DangleParts & LooseAll) != 0 && !plugin.config.PermaDangle) { plugin.config.DangleParts = 0; plugin.Save(); }
            if(plugin.fightOn) plugin.FightCommand("leave");
            Say("[Slappy & Grabby] 已全部停止。");
        }

        // ---------------------------------------------------------------- the tile cards

        private static float TileCardHeight => (CardPadding * 2 + 24 + 66) * Scale;

        /// <summary>A card of three tiles at a place: its title, its tiles in its colour.</summary>
        private bool TileCard(Vector2 at, float width, string title, Vector4 accent, Vector4 lit, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] tiles, ref bool open, float maxTile = float.MaxValue) {
            var draw = ImGui.GetWindowDrawList();
            var changed = false;
            // (as many across as fit at their names' width - the rest wrap to more rows, the card taller)
            var gap = 6 * Scale;
            var avail = width - CardInset * 2;
            var least = 62 * Scale;
            foreach(var t in tiles) least = MathF.Max(least, ImGui.CalcTextSize(t.Label).X * 1.05f + 14 * Scale);
            // (the big window: all in one row, as they always were - only the narrow one wraps)
            var across = narrow ? Math.Clamp((int)MathF.Floor((avail + gap) / (least + gap)), 1, tiles.Length) : tiles.Length;
            var rows = (tiles.Length + across - 1) / across;
            var tile = MathF.Min((avail - gap * (across - 1)) / across, narrow ? MathF.Max(least * 1.3f, 96 * Scale) : maxTile);
            var tileHeight = 62 * Scale;
            var height = TileCardHeight + (rows - 1) * (tileHeight + gap);
            lastCardHeight = height;
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBg), 10 * Scale);
            draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(accent), 10 * Scale, ImDrawFlags.RoundCornersLeft);
            BigText(draw, at + new Vector2(CardInset, CardInset * 0.8f), title.ToUpperInvariant(), accent, 1.05f);
            for(var i = 0; i < tiles.Length; i++) {
                var column = i % across;
                var row = i / across;
                ImGui.SetCursorScreenPos(at + new Vector2(CardInset + column * (tile + gap), CardInset * 0.8f + 26 * Scale + row * (tileHeight + gap)));
                if(Tile(tiles[i].Id, tiles[i].Icon, tiles[i].Label, tile, tileHeight, tiles[i].Lit, accent, lit)) tiles[i].Do();
                Tip(tiles[i].Tip);
                BindPopup(tiles[i].Id, tiles[i].Label, TileKey(tiles[i].Id), TileCommand(tiles[i].Id));
            }
            // (its chevron, top right: folds it into a row of small buttons)
            var chevron = 22 * Scale;
            ImGui.SetCursorScreenPos(at + new Vector2(width - CardInset - chevron + 6 * Scale, CardInset * 0.8f - 4 * Scale));
            if(ImGui.InvisibleButton("##fold" + title, new Vector2(chevron, chevron))) { open = false; changed = true; }
            IconText(draw, ImGui.GetItemRectMin() + new Vector2(chevron / 2, chevron / 2), FontAwesomeIcon.ChevronUp, ImGui.IsItemHovered() || foldHoveredBefore == "fold" + title ? Soft : Muted, 0.8f);
            // (its title strip, clicked: folds it too)
            if(FoldClick("fold" + title, ImGui.IsMouseHoveringRect(at, at + new Vector2(width, CardInset * 0.8f + 24 * Scale)))) { open = false; changed = true; }
            return changed;
        }


        // ---------------------------------------------------------------- the compact window: rows of small buttons

        private static readonly (int Which, string Letter, string Name)[] CompactSpots = { (0, "阴", "阴部"), (1, "后", "后庭"), (2, "口", "口部"), (DpsTits, "胸", "乳交"), (DpsLeftHand, "左", "左手"), (DpsRightHand, "右", "右手") };

        /// <summary>The plugin's on / off switch (its version on hover) - in the header, big window and small.</summary>
        private bool OnOffSwitch(Vector2 switchAt) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var switchSize = new Vector2(44 * Scale, 20 * Scale);
            ImGui.SetCursorScreenPos(switchAt);
            if(ImGui.InvisibleButton("##compacton", switchSize)) { config.Enabled = !config.Enabled; changed = true; }
            Tip($"整个插件开或关。（版本 {BuildVersion}）");
            var on = config.Enabled;
            draw.AddRectFilled(switchAt, switchAt + switchSize, ImGui.GetColorU32(on ? new Vector4(0.2f, 0.7f, 0.3f, 1f) : TileBg), switchSize.Y / 2);
            var knob = switchSize.Y / 2 - 2 * Scale;
            draw.AddCircleFilled(switchAt + new Vector2(on ? switchSize.X - switchSize.Y / 2 : switchSize.Y / 2, switchSize.Y / 2), knob, ImGui.GetColorU32(White), 20);
            var word = on ? "开" : "关";
            var wordSize = ImGui.CalcTextSize(word) * 0.75f;
            draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * 0.75f, switchAt + new Vector2(on ? 7 * Scale : switchSize.X - wordSize.X - 7 * Scale, (switchSize.Y - wordSize.Y) / 2), ImGui.GetColorU32(White), word);
            return changed;
        }

        /// <summary>The compact header: the name, the plugin's on/off switch, the round buttons, Discord over Ko-Fi.</summary>
        private bool CompactHeader(float layout) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var top = ImGui.GetCursorScreenPos();
            var height = 28 * Scale;
            // (on / off: the whole plugin - at the left, its name's in the title bar already)
            changed |= OnOffSwitch(top + new Vector2(2 * Scale, (height - 20 * Scale) / 2));
            // (the round buttons and the split link at the right)
            var round = 24 * Scale;
            var linkWidth = MathF.Max(ImGui.CalcTextSize("Discord").X, ImGui.CalcTextSize("Ko-Fi").X) + 22 * Scale;   // (as wide as the big header's)
            var count = plugin.IsDev() ? 4 : 3;
            ImGui.SetCursorScreenPos(new Vector2(top.X + layout - linkWidth - count * (round + 5 * Scale), top.Y + (height - round) / 2));
            if(plugin.IsDev()) {
                if(RoundIcon("dev", FontAwesomeIcon.Wrench, round)) plugin.devWindow.Toggle();
                Tip("开发者工具");
                ImGui.SameLine(0, 5 * Scale);
            }
            if(RoundIcon("stats", FontAwesomeIcon.ChartBar, round)) plugin.statsWindow.Toggle();
            Tip("你的统计");
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("keys", FontAwesomeIcon.Keyboard, round)) plugin.optionsWindow.ShowKeys();
            Tip("按键");
            ImGui.SameLine(0, 5 * Scale);
            if(RoundIcon("settings", FontAwesomeIcon.Cog, round)) plugin.optionsWindow.Toggle();
            Tip("设置");
            // (Discord over Ko-Fi, split across - as the big header's, smaller)
            ImGui.SetCursorScreenPos(new Vector2(top.X + layout - linkWidth, top.Y));
            SplitLinks(linkWidth, height, 0.72f);
            var lineY = top.Y + height + 6 * Scale;
            draw.AddRectFilledMultiColor(new Vector2(top.X, lineY), new Vector2(top.X + layout, lineY + 2 * Scale),
                ImGui.GetColorU32(Coral), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Coral));
            ImGui.SetCursorScreenPos(new Vector2(top.X, lineY + 8 * Scale));
            return changed;
        }

        /// <summary>A compact row's card: its colour, its title - the chevron at the right unfolds it. Returns where its
        /// buttons start and how tall it is.</summary>
        private (Vector2 Start, float Height) CompactRowBegin(string id, string title, FontAwesomeIcon? icon, Vector4 accent, ref bool open, float width, ref bool changed) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            var height = 40 * Scale;
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBg), 10 * Scale);
            draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(accent), 10 * Scale, ImDrawFlags.RoundCornersLeft);
            var x = CardInset;
            if(icon is { } i) { IconText(draw, at + new Vector2(x + 7 * Scale, height / 2), i, accent, 0.9f); x += 20 * Scale; }
            var size = ImGui.GetFontSize() * 1.05f;
            BigText(draw, at + new Vector2(x, (height - size) / 2), title, accent, 1.05f);
            x += ImGui.CalcTextSize(title).X * 1.05f + 12 * Scale;
            // (the chevron: unfolds it)
            var chevron = 28 * Scale;
            ImGui.SetCursorScreenPos(at + new Vector2(width - chevron - 6 * Scale, (height - chevron) / 2));
            // (unfolded already - the sync row stays as its own header: the chevron folds it again)
            var wasOpen = open;
            if(ImGui.InvisibleButton("##unfold" + id, new Vector2(chevron, chevron))) { open = !wasOpen; changed = true; }
            IconText(draw, ImGui.GetItemRectMin() + new Vector2(chevron / 2, chevron / 2), wasOpen ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, ImGui.IsItemHovered() || foldHoveredBefore == "row" + id ? Soft : Muted, 0.8f);
            return (at + new Vector2(x, 0), height);
        }

        /// <summary>A compact row's end: a click on its bare part (not between its buttons) unfolds or folds it.</summary>
        private void CompactRowEnd(string id, Vector2 rowAt, float width, float height, ref bool open, ref bool changed, float buttonsFrom = 0, float buttonsTo = 0) {
            var x = ImGui.GetMousePos().X;
            var pad = 4 * Scale;
            var bare = ImGui.IsMouseHoveringRect(rowAt, rowAt + new Vector2(width, height)) && (buttonsTo <= buttonsFrom || x < buttonsFrom - pad || x > buttonsTo + pad);
            if(FoldClick("row" + id, bare)) { open = !open; changed = true; }
            ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + height + 6 * Scale));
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

        /// <summary>One round button split down the middle - two buttons, a letter each (L | R). Which half was clicked out
        /// (-1 none); which half's hovered too, for its tip.</summary>
        private static int SplitRoundTile(string id, string left, string right, float size, bool litLeft, bool litRight, Vector4 litColour, out int hovered) {
            var at = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            var centre = at + new Vector2(size / 2, size / 2);
            var clicked = -1;
            hovered = -1;
            for(var side = 0; side < 2; side++) {
                ImGui.SetCursorScreenPos(at + new Vector2(side * size / 2, 0));
                if(ImGui.InvisibleButton($"##rsplit{id}{side}", new Vector2(size / 2, size))) clicked = side;
                var over = ImGui.IsItemHovered();
                if(over) hovered = side;
                var lit = side == 0 ? litLeft : litRight;
                var bg = lit ? (over ? litColour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : litColour) : over ? TileHover : TileBg;
                // (its half of the circle)
                var from = side == 0 ? MathF.PI / 2 : -MathF.PI / 2;
                draw.PathLineTo(centre);
                draw.PathArcTo(centre, size / 2, from, from + MathF.PI, 16);
                draw.PathFillConvex(ImGui.GetColorU32(bg));
                var letter = side == 0 ? left : right;
                var text = ImGui.CalcTextSize(letter) * 0.95f;
                BigText(draw, centre + new Vector2((side == 0 ? -1 : 1) * size / 4.2f, 0) - text / 2, letter, lit ? White : Soft, 0.95f);
            }
            draw.AddLine(centre - new Vector2(0, size / 2 - 3 * Scale), centre + new Vector2(0, size / 2 - 3 * Scale), ImGui.GetColorU32(new Vector4(0, 0, 0, 0.35f)), 1.5f * Scale);
            ImGui.SetCursorScreenPos(at + new Vector2(size, 0));
            ImGui.Dummy(Vector2.Zero);
            return clicked;
        }

        /// <summary>The heart's button: its buttons out (Cum, Clean up) - or away again. Lit while it's out.</summary>
        private bool HeartRound(string id, float size) {
            var lit = plugin.heartForced;
            var pressed = RoundTile("heart" + id, FontAwesomeIcon.Heart, null, size, lit, DpsPink, DpsPinkLit);
            Tip(lit ? "心形：收起（/slappy climax）" : "心形及其按钮——射精、清理（/slappy climax）");
            if(pressed) plugin.HeartToggle();
            return pressed;
        }

        /// <summary>A wide tile split down the middle - two buttons, words each (Left | Right). Which half was clicked out.</summary>
        private static int SplitTextTile(string id, string left, string right, float width, float height, bool litLeft, bool litRight, Vector4 litColour) {
            var at = ImGui.GetCursorScreenPos();
            var clicked = -1;
            var half = (width - 2 * Scale) / 2;
            ImGui.SetCursorScreenPos(at);
            if(TextTile(id + "l", left, half, height, litLeft, litColour)) clicked = 0;
            ImGui.SetCursorScreenPos(at + new Vector2(half + 2 * Scale, 0));
            if(TextTile(id + "r", right, half, height, litRight, litColour)) clicked = 1;
            return clicked;
        }

        /// <summary>A folded Together / Fun card: its tiles as small round buttons, their names on hover.</summary>
        private bool CompactTiles(string id, string title, Vector4 accent, Vector4 lit, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] tiles, ref bool open, float width) {
            var changed = false;
            var rowAt = ImGui.GetCursorScreenPos();
            var (start, height) = CompactRowBegin(id, title.ToUpperInvariant(), null, accent, ref open, width, ref changed);
            var round = 30 * Scale;
            for(var i = 0; i < tiles.Length; i++) {
                ImGui.SetCursorScreenPos(start + new Vector2(i * (round + 6 * Scale), (height - round) / 2));
                if(RoundTile(id + tiles[i].Id, tiles[i].Icon, null, round, tiles[i].Lit, accent, lit)) tiles[i].Do();
                Tip(tiles[i].Label);
                BindPopup(tiles[i].Id, tiles[i].Label, TileKey(tiles[i].Id), TileCommand(tiles[i].Id));
            }
            CompactRowEnd(id, rowAt, width, height, ref open, ref changed, start.X, start.X + tiles.Length * (round + 6 * Scale) - 6 * Scale);
            return changed;
        }

        /// <summary>The folded DPS: TOP / BOT (a click flips it) and a small button for each spot - P M B L R.</summary>
        private bool CompactDps(ref bool open, float width) {
            var config = plugin.config;
            var changed = false;
            var rowAt = ImGui.GetCursorScreenPos();
            var (start, height) = CompactRowBegin("dps", "DPS（18+）", FontAwesomeIcon.Fire, Amber, ref open, width, ref changed);
            var round = 30 * Scale;
            var bottom = config.CompactBottom;
            var word = bottom ? "受" : "攻";
            // (the heart first - its buttons out)
            ImGui.SetCursorScreenPos(start + new Vector2(0, (height - round) / 2));
            HeartRound("compact", round);
            var pillX = round + 8 * Scale;
            var pill = new Vector2(ImGui.CalcTextSize("攻").X * 1.05f + 26 * Scale, round);
            ImGui.SetCursorScreenPos(start + new Vector2(pillX, (height - round) / 2));
            if(TextTile("dpsflip", word, pill.X, pill.Y, false, AmberLit)) { config.CompactBottom = !bottom; changed = true; }
            Tip(bottom ? "受：对方的插入你的。点击切换为攻。" : "攻：你的插入对方的。点击切换为受。");
            var x = pillX + pill.X + 14 * Scale;
            foreach(var (which, letter, name) in CompactSpots) {
                ImGui.SetCursorScreenPos(start + new Vector2(x, (height - round) / 2));
                if(which == DpsRightHand) continue;   // (drawn with the left: one button, split)
                if(which == DpsTits) continue;        // (no room for it folded: with the rest, opened out)
                if(which == DpsLeftHand) {
                    // (the hands: one round button split down the middle - L | R)
                    var litL = bottom ? plugin.ReceivingIn(DpsLeftHand) : plugin.GivingIn(DpsLeftHand);
                    var litR = bottom ? plugin.ReceivingIn(DpsRightHand) : plugin.GivingIn(DpsRightHand);
                    var side = SplitRoundTile($"dpshands{(bottom ? "r" : "g")}", "L", "R", round, litL, litR, AmberLit, out var over);
                    if(side >= 0) DpsSpotClicked(side == 0 ? DpsLeftHand : DpsRightHand, bottom);
                    if(over >= 0 && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)) ImGui.SetTooltip(over == 0 ? "左手" : "右手");
                    x += round + 6 * Scale;
                    continue;
                }
                var lit = bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which);
                if(RoundTile($"dps{(bottom ? "r" : "g")}{which}", null, letter, round, lit, Amber, AmberLit)) DpsSpotClicked(which, bottom);
                Tip(name);
                BindPopup($"{(bottom ? "r" : "g")}{which}", name, 0, DpsCommandText(which, bottom));
                x += round + 6 * Scale;
            }
            DpsPartPicker();
            CompactRowEnd("dps", rowAt, width, height, ref open, ref changed, start.X, start.X + x - 6 * Scale);
            return changed;
        }

        /// <summary>The folded Sync: how many pairs are near you, and the connection at the right.</summary>
        private void CompactSync(float width) {
            var config = plugin.config;
            var changed = false;
            var draw = ImGui.GetWindowDrawList();
            var rowAt = ImGui.GetCursorScreenPos();
            var near = 0;
            foreach(var remote in plugin.remotes.Values) if(remote.Owner != 0) near++;
            var (_, height) = CompactRowBegin("sync", $"同步（{near}）", FontAwesomeIcon.Wifi, Sky, ref syncOpen, width, ref changed);
            Vector4 colour;
            string status;
            if(!config.Enabled) { status = "Slappy 已关闭"; colour = Muted; }
            else if(!config.SyncEnabled) { status = "关闭"; colour = Muted; }
            else {
                plugin.KeepOnlineCount();
                var state = plugin.SyncStatus;
                var connected = state == "已连接";
                status = connected ? $"已连接  ·  {plugin.onlineText}" : state;
                colour = connected ? Good : Wait;
            }
            var size = ImGui.CalcTextSize(status);
            var textAt = rowAt + new Vector2(width - 40 * Scale - size.X, (height - size.Y) / 2);
            draw.AddCircleFilled(textAt - new Vector2(8 * Scale, -size.Y / 2), 3.5f * Scale, ImGui.GetColorU32(colour));
            draw.AddText(textAt, ImGui.GetColorU32(colour), status);
            CompactRowEnd("sync", rowAt, width, height, ref syncOpen, ref changed);
        }

        // ---------------------------------------------------------------- right-click: the button's key and command

        private static int TileKey(string id) => id switch { "hold" => 5, "carry" => 13, "kiss" => 15, "hug" => 16, "leash" => 14, _ => 0 };
        private static string TileCommand(string id) => id switch {
            "hold" => "/slappy hold", "carry" => "/slappy carry", "kiss" => "/slappy kiss target", "hug" => "/slappy hug",
            "leash" => "/slappy leash", "fight" => "/slappy fight", "phone" => "/slappy phone", "dangle" => "/slappy dangle", _ => string.Empty,
        };
        private static string DpsCommandText(int which, bool bottom) =>
            $"/slappy {(bottom ? "bot" : "top")} {(which switch { 0 => "pussy", 1 => "butthole", 2 => "mouth", DpsLeftHand => "lhand", DpsTits => "tits", _ => "rhand" })}";

        /// <summary>(The climax heart) its popup, opened by a right-click: the heart's, Cum's or Aimed cum's keybind and command.</summary>
        internal void HeartBindPopup(string popup, int which) {
            if(!ImGui.BeginPopup(popup)) return;
            var config = plugin.config;
            var (name, command) = which switch { 20 => ("单独高潮", "/slappy cum"), 21 => ("定向射精", "/slappy cum aim"), _ => ("DPS 高潮", "/slappy dps climax") };
            ImGui.TextColored(Soft, name);
            ImGui.Separator();
            if(plugin.CapturingKey != 0 && keysDrawnFrame != ImGui.GetFrameCount()) { plugin.CaptureGuardTick(); CaptureKey(config); keysDrawnFrame = ImGui.GetFrameCount(); }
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
            ImGui.EndPopup();
        }

        /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
        // (the mouth, a hand: clicked - which part, picked from a little list: in front, or the butthole)
        private int partPickWhich = -1;
        private bool partPickBottom, partPickOpen;

        /// <summary>A spot's tile clicked: the mouth and hands ask which part first - the rest start at once.</summary>
        private void DpsSpotClicked(int which, bool bottom) {
            if(which != 2 && !DpsHand(which)) { plugin.DpsCommand(which, bottom); return; }
            partPickWhich = which;
            partPickBottom = bottom;
            partPickOpen = true;
        }

        /// <summary>The part picker, under the tile clicked (drawn once a frame, wherever DPS tiles are).</summary>
        private void DpsPartPicker() {
            if(partPickOpen) { ImGui.OpenPopup("##dpspart"); partPickOpen = false; }
            if(!ImGui.BeginPopup("##dpspart")) return;
            var which = partPickWhich;
            var going = plugin.DpsAnalGoing(which, partPickBottom);
            var front = plugin.DpsFrontWord(which, partPickBottom);
            ImGui.TextDisabled(which == 2 ? "嘴对准" : DpsHand(which) ? (which == DpsLeftHand ? "左手对准" : "右手对准") : DpsNames[which]);
            if(ImGui.Selectable($"{front}##partfront", going == false)) { if(going != false) plugin.DpsCommand(which, partPickBottom, false); ImGui.CloseCurrentPopup(); }
            if(ImGui.Selectable($"后庭##partback", going == true)) { if(going != true) plugin.DpsCommand(which, partPickBottom, true); ImGui.CloseCurrentPopup(); }
            if(going != null) {
                ImGui.Separator();
                if(ImGui.Selectable("停止##partstop")) { plugin.DpsCommand(which, partPickBottom, going.Value); ImGui.CloseCurrentPopup(); }
            }
            ImGui.EndPopup();
        }

        private void BindPopup(string id, string name, int key, string command) {
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##bind" + id);
            if(!ImGui.BeginPopup("##bind" + id)) return;
            var config = plugin.config;
            ImGui.TextColored(Soft, name);
            ImGui.Separator();
            if(key != 0 && ImGui.BeginTable("##bindtable" + id, 4, ImGuiTableFlags.SizingFixedFit)) {
                ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
                ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
                ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 1);
                ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
                var none = false;
                var changed = key switch {
                    5 => KeyRow(5, "按键", ref config.HoldHandsKey, true, false, ref none, "目标：牵起对方的手——再按一次：松手。"),
                    13 => KeyRow(13, "按键", ref config.CarryKey, true, false, ref none, "目标：抱起——或放下。"),
                    15 => KeyRow(15, "按键", ref config.LipKissKey, true, false, ref none, config.LipKissToggle ? "按一下：与目标唇吻——再按一下：结束亲吻。" : "按住：与目标唇吻。"),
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
            ImGui.EndPopup();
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
                // (fingering: her vagina - there's no penis there)
                var part = h.Finger ? "阴道" : zone.Name;
                var what = h.Leash ? $"拴在 {who} 的牵引绳上" : zone.Kind == ZoneKind.Hand ? $"牵着 {who} 的手" : $"放在 {who} 的{part}";
                if(NowRow(zone.Kind == ZoneKind.Hand ? FontAwesomeIcon.HandHoldingHeart : FontAwesomeIcon.HandPaper, h.Side == 0 ? "左手" : "右手", what, null, $"hand{h.Side}"))
                    plugin.EndHandFromUi(h.Side);
            }
            return any;
        }

        /// <summary>One row: its icon, what (muted), the rest - a depth bar if there is one - and an x if it can end.</summary>
        private bool NowRow(FontAwesomeIcon icon, string what, string rest, float? deep, string? endId = null, (int Current, Action<int> Switch)? pick = null) {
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
                Tip("结束这一项");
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
                ImGui.BeginTooltip();
                ImGui.TextColored(DepthLeast, $"最小：{least * 100f:0.0} 厘米");
                ImGui.TextColored(DepthMost, $"最大：{most * 100f:0.0} 厘米");
                ImGui.EndTooltip();
            }
        }

        // ---------------------------------------------------------------- the pieces it's drawn with

        private const float CardPadding = 12f;
        private static float CardInset => CardPadding * Scale;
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
            var bottom = ImGui.GetCursorScreenPos().Y + CardInset * 0.4f;
            draw.ChannelsSetCurrent(0);
            var rounding = 10 * Scale;
            draw.AddRectFilled(cardTop, new Vector2(cardTop.X + width, bottom), ImGui.GetColorU32(CardBg), rounding);
            draw.AddRectFilled(cardTop, new Vector2(cardTop.X + 3 * Scale, bottom), ImGui.GetColorU32(cardAccent), rounding, ImDrawFlags.RoundCornersLeft);
            draw.ChannelsMerge();
            ImGui.SetCursorScreenPos(new Vector2(cardTop.X, bottom + 8 * Scale));
        }

        private static void CardTitle(string title, Vector4 colour) {
            var at = ImGui.GetCursorScreenPos();
            BigText(ImGui.GetWindowDrawList(), at, title.ToUpperInvariant(), colour, 1.05f);
            ImGui.Dummy(new Vector2(ImGui.CalcTextSize(title.ToUpperInvariant()).X * 1.05f, ImGui.GetFontSize() * 1.05f + 4 * Scale));
        }

        /// <summary>A bar that folds a section open and shut: its icon, its name, a word on how it is - and a chevron.</summary>
        private static bool SectionBar(string id, FontAwesomeIcon icon, string title, string summary, Vector4 accent, ref bool open, float width) {
            var at = ImGui.GetCursorScreenPos();
            var height = 34 * Scale;
            if(ImGui.InvisibleButton("##section" + id, new Vector2(width, height))) open = !open;
            var draw = ImGui.GetWindowDrawList();
            var bg = ImGui.IsItemHovered() ? TileBg : CardBg;
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(bg), 10 * Scale);
            draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(accent), 10 * Scale, ImDrawFlags.RoundCornersLeft);
            IconText(draw, at + new Vector2(CardInset + 8 * Scale, height / 2), icon, accent, 0.95f);
            var size = ImGui.GetFontSize() * 1.05f;
            BigText(draw, at + new Vector2(CardInset + 24 * Scale, (height - size) / 2), title.ToUpperInvariant(), accent, 1.05f);
            var summarySize = ImGui.CalcTextSize(summary);
            draw.AddText(at + new Vector2(width - CardInset - 22 * Scale - summarySize.X, (height - summarySize.Y) / 2), ImGui.GetColorU32(Muted), summary);
            IconText(draw, at + new Vector2(width - CardInset - 6 * Scale, height / 2), open ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown, Muted, 0.8f);
            ImGui.SetCursorScreenPos(new Vector2(at.X, at.Y + height + (open ? 4 : 8) * Scale));
            return open;
        }

        /// <summary>STOP ALL's button: red, the stop hand and its name.</summary>
        /// <summary>The narrow window's STOP ALL: a red circle with a hand at the card's top right - its name on hover.</summary>
        private static bool StopCircle(float right, float top, float size) {
            ImGui.SetCursorPos(new Vector2(right - size, top));
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##stopall", new Vector2(size, size));
            var draw = ImGui.GetWindowDrawList();
            var bg = ImGui.IsItemActive() ? new Vector4(0.6f, 0.08f, 0.1f, 1f) : ImGui.IsItemHovered() ? StopHover : Stop;
            var centre = at + new Vector2(size / 2, size / 2);
            draw.AddCircleFilled(centre, size / 2, ImGui.GetColorU32(bg), 32);
            draw.AddCircle(centre, size / 2, ImGui.GetColorU32(new Vector4(1f, 0.5f, 0.5f, 0.35f)), 32, 1.5f * Scale);
            IconText(draw, centre, FontAwesomeIcon.HandPaper, White, 1.05f);
            return pressed;
        }

        private static bool StopButton(Vector2 size) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##stopall", size);
            var draw = ImGui.GetWindowDrawList();
            var bg = ImGui.IsItemActive() ? new Vector4(0.6f, 0.08f, 0.1f, 1f) : ImGui.IsItemHovered() ? StopHover : Stop;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), 10 * Scale);
            draw.AddRect(at, at + size, ImGui.GetColorU32(new Vector4(1f, 0.5f, 0.5f, 0.35f)), 10 * Scale, ImDrawFlags.None, 1.5f * Scale);
            IconText(draw, at + new Vector2(size.X / 2, size.Y / 2 - 10 * Scale), FontAwesomeIcon.HandPaper, White, 1.5f);
            var textScale = 1.2f;
            var text = ImGui.CalcTextSize("全部停止") * textScale;
            BigText(draw, at + new Vector2((size.X - text.X) / 2, size.Y / 2 + 6 * Scale), "全部停止", White, textScale);
            return pressed;
        }

        /// <summary>A tile: an icon over its name - lit while what it does is going on.</summary>
        private static bool Tile(string id, FontAwesomeIcon icon, string label, float width, float height, bool lit, Vector4 accent, Vector4 litColour) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##tile" + id, new Vector2(width, height));
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = lit ? (hovered ? litColour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : litColour) : hovered ? TileHover : TileBg;
            if(ImGui.IsItemActive()) bg *= new Vector4(0.85f, 0.85f, 0.85f, 1f);
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(bg), 8 * Scale);
            IconText(draw, at + new Vector2(width / 2, height * 0.37f), icon, lit ? White : accent, 1.35f);
            var scale = 1.05f;
            var size = ImGui.CalcTextSize(label) * scale;
            BigText(draw, at + new Vector2((width - size.X) / 2, height * 0.64f), label, lit ? White : Soft, scale);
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
            if(ImGui.IsItemHovered() && ImGui.GetIO().MouseWheel != 0) { plugin.DpsSpeedSet = MathF.Round((plugin.DpsSpeedSet + ImGui.GetIO().MouseWheel * 0.05f) * 20f) / 20f; changed = true; }
            Tip(tip);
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
            ImGui.PopFont();
        }

        internal static void Tip(string text) { if(ImGui.IsItemHovered()) ImGui.SetTooltip(text); }

        /// <summary>This build's version (x.x.xxx).</summary>
        private static string BuildVersion => typeof(Plugin).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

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
                if(hovered) ImGui.SetTooltip(tip);
            }
        }

        /// <summary>How wide the window's contents are: the widest of its rows at their natural size.</summary>
        private float LayoutWidth(Settings config) => compact || narrow ? CompactLayoutWidth() : FullLayoutWidth(config);

        private float CompactLayoutWidth() {
            float Text(string s) => ImGui.CalcTextSize(s).X;
            {
                // (the compact window: its header, the DPS row - the widest of the rows of small buttons)
                var round = 30 * Scale;
                var header = 56 * Scale + (plugin.IsDev() ? 4 : 3) * 30 * Scale + 70 * Scale + 30 * Scale;
                var dps = CardInset + Text("DPS（18+）") * 1.05f + 36 * Scale + Text("攻") + 26 * Scale + 5 * (round + 6 * Scale) + 40 * Scale;
                var together = CardInset + Text("同行") * 1.05f + 20 * Scale + 5 * (round + 6 * Scale) + 40 * Scale;
                return MathF.Max(MathF.Max(header, dps), MathF.Max(together, 330 * Scale));
            }
        }

        private float FullLayoutWidth(Settings config) {
            var style = ImGui.GetStyle();
            float Text(string s) => ImGui.CalcTextSize(s).X;
            float Button(string s) => Text(s) + style.FramePadding.X * 2;
            var width = 0f;
            // sync: its rows and the pairs table
            width = MathF.Max(width, plugin.SyncLayoutWidth());
            // the cards: six tiles across, the header's line
            width = MathF.Max(width, 560 * Scale);
            // (seven tiles across the two cards, each wide enough for its name)
            var tileWidth = 0f;
            foreach(var name in new[] { "牵手", "抱起", "亲吻目标", "拥抱", "牵引绳", "打斗", "手机", "布娃娃", "气球" }) tileWidth = MathF.Max(tileWidth, Text(name) * 1.05f + 14 * Scale);
            width = MathF.Max(width, tileWidth * 8 + 6 * Scale * 6 + CardInset * 4 + 8 * Scale);
            width = MathF.Max(width, 60 * Scale + 44 * Scale + 24 * Scale + Text("Discord") + 30 * Scale + (plugin.IsDev() ? 4 : 3) * 38 * Scale);
            return width;
        }

        internal static float Scale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale * zoom * UiZoom;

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

        /// <summary>(The options window's Keybinds tab:) when the keys work, and the keys - in groups.</summary>
        internal bool DrawKeys(Settings config) {
            var changed = false;
            keysDrawnFrame = ImGui.GetFrameCount();
            plugin.CaptureGuardTick();
            if(plugin.CapturingKey != 0) CaptureKey(config);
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
                ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
                ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
                return true;
            }
            if(Group("手部", "##keyshands")) {
                    changed |= KeyRow(10, "左手（抓取/拍打）", ref config.LeftHandKey, false, false, ref none, "按住抓取键时：用你的左手。");
                    changed |= KeyRow(11, "右手（抓取/拍打）", ref config.RightHandKey, false, false, ref none, "按住抓取键时：用你的右手。");
                    changed |= KeyRow(12, "滑动手掌（手 / 嘴）", ref config.SlideKey, false, false, ref none, "按住时：放在身体上的手——或你的嘴——会跟着鼠标在皮肤上滑动。");
                    changed |= KeyRow(1, "抓取 / 拍打", ref config.Key, false, false, ref none, "按住它并点击身体：轻点是拍打，按住是抓住并拉扯。\n按住时：中键移动手掌，滚轮转动你的手肘。");
                    changed |= KeyRow(2, "双手抓取", ref config.GroupKey, false, false, ref none, "用它代替抓取键：同时抓两侧（两瓣臀部、两胸）。");
                    changed |= KeyRow(3, "手部锁定", ref config.HandLockKey, true, false, ref none, "按一下：松开鼠标后手仍然抓着。\n再按一下：抓取松开（牵手和牵引绳保留——“全部松开”会一并结束）。");
                    changed |= HideNoteTick(3, ref config.HideLockNote);
                    changed |= KeyRow(4, "上下镜像", ref config.UpDownMirrorKey, true, false, ref none, "双手抓取时一侧向上、另一侧向下。");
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
                    changed |= KeyRow(14, "牵引绳", ref config.LeashKey, true, false, ref none, "牵引绳菜单。");
                ImGui.EndTable();
            }
            if(Group("DPS", "##keysdps")) {
                    changed |= KeyRow(19, "DPS 高潮", ref config.ClimaxKey, true, false, ref none, "同大心形按钮：在 DPS 中让同场所有人一起高潮，否则只让自己高潮。（/slappy dps climax）");
                    changed |= KeyRow(20, "单独高潮", ref config.CumKey, true, false, ref none, "同心形按钮的「高潮」：仅自己高潮。（/slappy cum）");
                    changed |= KeyRow(21, "定向射精", ref config.CumAimKey, true, false, ref none, "同心形按钮的「定向射精」：随后点击要射向的位置。（/slappy cum aim）");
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
            if(ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
            ImGui.TableNextColumn();
            var capturing = plugin.CapturingKey == which;
            var shown = capturing ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按键...（Esc：取消）") : Plugin.ComboLabel(key);
            // (the crouch key, the kiss key: only half of it - the other half's what goes with it, greyed out: the wheel,
            // the left hand's button)
            var withWheel = which is 9 or 8;
            var keyWidth = withWheel ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
            // (the undress key, the carry key: the other way round - what goes with it first, greyed out: the grab key held
            // on someone; your target)
            if(which is 7 or 13 or 16) {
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
            if(ImGui.Button(shown + $"###Key{which}", new Vector2(keyWidth, 0)) && plugin.CaptureMouseGuard <= 0)
                plugin.CapturingKey = capturing ? 0 : which;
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
            if(hasMode && ImGui.IsItemHovered()) ImGui.SetTooltip(which == 8
                ? "按住：松开鼠标时亲吻结束。切换：松开后保持——再按一次该键结束。点击可切换模式。"
                : "按住：键按住时生效。切换：按一次开、再按一次关。点击可切换模式。");
            ImGui.TableNextColumn();
            if(clearable && key != 0 && ImGui.SmallButton($"清除##clear{which}")) { key = 0; changed = true; }
            // (the ones that can't be unset: back to what they start as)
            if(!clearable && KeyDefault(which) is var start and not 0 && key != start && ImGui.SmallButton($"重置##reset{which}")) { key = start; changed = true; }
            return changed;
        }

        /// <summary>The row just drawn: its note at the top left ticked away, in the column beside the key.</summary>
        private static bool HideNoteTick(int which, ref bool hide) {
            ImGui.TableSetColumnIndex(2);
            return ImGui.Checkbox($"隐藏提示##hidenote{which}", ref hide);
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
        private static string[] CarryOrderNames => carryOrderNames ??= Array.ConvertAll(CarryData.Order, k => CarryData.Names[k]);
        private static string[]? carryOrderNames;
        private static readonly string[] DpsWindowSpots = { "阴部", "后庭", "口部", "左手", "右手", "乳交" };
        private static readonly int[] DpsTileOrder = { 0, 1, 2, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] DpsShortSpots = { "阴部", "后庭", "口部", "左手", "右手", "乳交" };
        private static readonly Vector4 DpsPink = new(1f, 0.55f, 0.78f, 1f);
        internal static readonly Vector4 DpsPinkLit = new(0.72f, 0.28f, 0.52f, 1f);

        /// <summary>The DPS window's insides, at the width it has (DpsWindows.cs sizes and scales it).</summary>
        internal bool DrawDpsWindow(float width) {
            var keptZoom = zoom;
            zoom = 1f;   // (the helpers' Scale: this window's - its own scale is in UiZoom)
            try { return DpsWindowBody(width); }
            finally { zoom = keptZoom; }
        }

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
            var pressed = ImGui.InvisibleButton("##" + id, new Vector2(size.X + labelSize.X + 8 * Scale, size.Y));
            if(pressed) value = !value;
            var on = value;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(on ? new Vector4(0.2f, 0.7f, 0.3f, 1f) : TileBg), size.Y / 2);
            draw.AddCircleFilled(at + new Vector2(on ? size.X - size.Y / 2 : size.Y / 2, size.Y / 2), size.Y / 2 - 2 * Scale, ImGui.GetColorU32(White), 20);
            return pressed;
        }

        /// <summary>A rounded button with words - filled in its colour, or quiet.</summary>
        internal static bool DpsPill(string id, string label, Vector2 size, Vector4 fill, bool quiet = false) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##" + id, size);
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = quiet ? (hovered ? TileHover : TileBg) : hovered ? fill * new Vector4(1.12f, 1.12f, 1.12f, 1f) : fill;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), size.Y / 2);
            var text = ImGui.CalcTextSize(label);
            draw.AddText(at + (size - text) / 2, ImGui.GetColorU32(White), label);
            return pressed;
        }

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
            var rounding = size.Y / 2;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(ImGui.IsItemHovered() ? HazardYellow * new Vector4(1.08f, 1.08f, 1.08f, 1f) : HazardYellow), rounding);
            HazardStripes(draw, at + new Vector2(rounding * 0.5f, 0), at + size - new Vector2(rounding * 0.5f, 0));
            var text = ImGui.CalcTextSize(label);
            draw.AddText(at + (size - text) / 2, ImGui.GetColorU32(HazardBlack), label);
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
            if(Client.IsGPosing) {
                foreach(var carry in plugin.sceneCarries.ToArray()) {
                    var (c, d, sc) = (carry.Carrier, carry.One.Target, carry);
                    // (the way of carrying: picked here - the carrier's own list isn't up for an actor)
                    rowPicks[rows.Count] = (CarryOrderNames, Math.Max(Array.IndexOf(CarryData.Order, sc.One.Kind), 0), to => sc.One.Kind = CarryData.Order[to]);
                    // (the cog: where the carried one is, off where that way has them - as the carry window's sliders)
                    rowCogs[rows.Count] = () => {
                        void Slide(string label, ref float value, float most, string format) {
                            ImGui.SetNextItemWidth(150 * Scale);
                            ImGui.SliderFloat(label, ref value, -most, most, format);
                        }
                        ImGui.TextDisabled("被抱起者：位置");
                        Slide("左 / 右##scx", ref sc.Nudge.X, 2f, "%.3f 米");
                        Slide("上 / 下##scy", ref sc.Nudge.Y, 2f, "%.3f 米");
                        Slide("前 / 后##scz", ref sc.Nudge.Z, 2f, "%.3f 米");
                        ImGui.TextDisabled("旋转");
                        Slide("前倾 / 后仰##scrx", ref sc.Turn.X, 180f, "%.0f\u00b0");
                        Slide("转向##scry", ref sc.Turn.Y, 180f, "%.0f\u00b0");
                        Slide("侧倾##scrz", ref sc.Turn.Z, 180f, "%.0f\u00b0");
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
                        Tip("拿绳的手——点击切换到另一只手");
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
                    if(ImGui.InvisibleButton($"##dpsnowcog{i}", new Vector2(cog, cog))) ImGui.OpenPopup($"##dpsnowcogpop{i}");
                    if(ImGui.IsItemHovered()) draw.AddCircleFilled(cogAt + new Vector2(cog / 2, cog / 2), cog / 2, ImGui.GetColorU32(TileHover), 20);
                    IconText(draw, cogAt + new Vector2(cog / 2, cog / 2), FontAwesomeIcon.Cog, ImGui.IsItemHovered() ? White : Muted, 0.8f);
                    Tip("此项的单独设置");
                    ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8 * Scale);
                    ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ImGui.GetFrameHeight() / 2);
                    ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, ImGui.GetFrameHeight() / 2);
                    if(ImGui.BeginPopup($"##dpsnowcogpop{i}")) { cogBody(); ImGui.EndPopup(); }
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
                if(slide is { } sliding && metricRight - x > 44 * Scale) {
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
                    if(ImGui.IsItemHovered() && ImGui.GetIO().MouseWheel != 0) plugin.RateChange(sliding.Owner, sliding.Kind, MathF.Round((value + ImGui.GetIO().MouseWheel * 5f) / 5f) * 5f);
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) plugin.RateReset(sliding.Owner, sliding.Kind);
                    Tip(plugin.RateMine(sliding.Owner, sliding.Kind) ? "操作进行中的动作速度——你和对方都可以调整。\n初始值取自设置（右键恢复为设置值）。"
                        : "操作进行中的动作速度——你和对方都可以调整。");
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
                if(rows.Count > 0) {
                    // (Stop all: between the switch and Auto align - only while something's going on)
                    var stopSize = new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetTextLineHeight() + 4 * Scale);
                    var alignWidth = ImGui.CalcTextSize("自动对齐").X + 8 * Scale + 36 * Scale;
                    var stopX = MathF.Max(segAt.X + segmentWidth + 8 * Scale, left + inner - alignWidth - 14 * Scale - stopSize.X);
                    ImGui.SetCursorScreenPos(new Vector2(stopX, segAt.Y + (segment.Y - stopSize.Y) / 2));
                    if(DpsPill("dpsstopall", "全部停止", stopSize, Stop)) { plugin.DpsStopAll(); plugin.dpsPropOn = false; }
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
                    var lit = bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which);
                    if(TextTile($"dpsgo{(bottom ? "r" : "g")}{which}", DpsShortSpots[which], tile, tileHeight, lit, bottom ? DpsPinkLit : AmberLit)) DpsSpotClicked(which, bottom);
                    BindPopup($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                DpsPartPicker();
                var spotRows = (DpsTileOrder.Length + across - 1) / across;
                ImGui.SetCursorScreenPos(new Vector2(left, spotsAt.Y + spotRows * (tileHeight + gap) + 3 * Scale));
                // (how fast you and your partner go - right-click: back to 100%)
                changed |= DpsSpeedSlider(width, "你和搭档的动作速度（右键恢复 100%）");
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
                    var syncSize = new Vector2(ImGui.CalcTextSize(syncLabel).X + 22 * Scale, barHeight);
                    var from = barAt.X + barWidth + 8 * Scale;
                    var to = left + width - 36 * Scale - ImGui.CalcTextSize("自动打开").X - 16 * Scale;
                    if(to - from >= syncSize.X) {
                        ImGui.SetCursorScreenPos(new Vector2(from + (to - from - syncSize.X) / 2, barAt.Y));
                        if(DpsPill("dpssyncanims", syncLabel, syncSize, new Vector4(0.30f, 0.30f, 0.35f, 1f), true)) plugin.AnimSyncCommand();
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
                    var setupLabel = "部位设置";
                    var setupSize = new Vector2(ImGui.CalcTextSize(setupLabel).X + 22 * Scale, pillHeight);
                    var toyLabel = "测试玩具";
                    var toySize = new Vector2(ImGui.CalcTextSize(toyLabel).X + 22 * Scale, pillHeight);
                    var rowAt = ImGui.GetCursorScreenPos();
                    var rightWidth = setupSize.X + gap + toySize.X;
                    DpsComboStyle(true);
                    var saveWidth = ImGui.CalcTextSize("保存").X + ImGui.GetStyle().FramePadding.X * 2;
                    var presetWidth = MathF.Max(90 * Scale, width - rightWidth - gap * 2 - saveWidth - ImGui.GetStyle().ItemSpacing.X);
                    changed |= plugin.DpsPresetsBar(Scale, presetWidth / Scale, false);
                    DpsComboStyle(false);
                    var presetEnd = ImGui.GetCursorScreenPos();
                    ImGui.SetCursorScreenPos(new Vector2(left + width - setupSize.X, rowAt.Y));
                    if(DpsPill("dpssetup", setupLabel, setupSize, TileBg, true)) plugin.dpsConfigWindow.Toggle();
                    Tip("你的部位在哪里、如何进入");
                    ImGui.SetCursorScreenPos(new Vector2(left + width - rightWidth, rowAt.Y));
                    var toyOn = plugin.dpsPropOn;
                    if(toyOn ? DpsHazardPill("dpstoy", toyLabel, toySize) : DpsPill("dpstoy", toyLabel, toySize, DpsPinkLit, true)) plugin.dpsPropOn = !toyOn;
                    Tip(toyOn ? "收起测试玩具" : "一根只在你屏幕上出现的粉色玩具，自己进出——你会像对配对玩家那样对它作出反应");
                    ImGui.SetCursorScreenPos(new Vector2(left, MathF.Max(presetEnd.Y, rowAt.Y + pillHeight + 4 * Scale)));
                }
                // (the sections: thin dropdowns, each lit while in use - scrolling in whatever height the window has left)
                var rest = MathF.Max(ImGui.GetContentRegionAvail().Y, 60 * Scale);
                var sectionsTop = ImGui.GetCursorPosY();
                if(ImGui.BeginChild("##dpssections", new Vector2(width, rest), false)) {
                    DpsHeaderStyle(true);
                    ImGui.PushItemWidth(MathF.Min(200 * Scale, width - 120 * Scale));
                    // (the test toy out: its settings a dropdown of their own, lit - first)
                    if(plugin.dpsPropOn && DpsHazardHeader("测试玩具###dpstoysettings")) {
                        ImGui.Indent();
                        changed |= plugin.optionsWindow.DpsToySettings(config);
                        ImGui.Unindent();
                    }
                    changed |= plugin.DrawDpsSettingsFor(c => plugin.optionsWindow.DpsSections(c));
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
