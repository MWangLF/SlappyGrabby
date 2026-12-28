using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed partial class SettingsWindow : PanelWindow {

        public SettingsWindow(Plugin plugin) : base(plugin, $"Slappy & Grabby {BuildVersion}###GrabbySlappy") {
            ConfigureSize();
        }

        internal static Vector4 White => UiTheme.Text;
        internal static Vector4 Coral => UiTheme.Violet;
        internal static Vector4 CoralLit => UiTheme.Accent;
        internal static Vector4 Violet => UiTheme.Violet;
        internal static Vector4 VioletLit => UiTheme.Accent;
        internal static Vector4 Teal => UiTheme.Iris;
        internal static Vector4 TealLit => UiTheme.IrisLit;
        internal static Vector4 Amber => UiTheme.Orchid;
        internal static Vector4 AmberLit => UiTheme.OrchidLit;
        internal static Vector4 Sky => UiTheme.Ice;
        internal static Vector4 Muted => UiTheme.TextMuted;
        internal static Vector4 Soft => UiTheme.TextSoft;
        internal static Vector4 Good => UiTheme.Success;
        internal static Vector4 Wait => UiTheme.Warning;
        internal static Vector4 CardBg => UiTheme.CardBgFor(UiTheme.CurrentDark);
        internal static Vector4 TileBg => UiTheme.TileBgFor(UiTheme.CurrentDark);
        internal static Vector4 ActionBackground => TileBg;
        internal static Vector4 TileHover => UiTheme.TileHoverFor(UiTheme.CurrentDark);
        internal static Vector4 ChromeHover => UiTheme.TileHover;
        internal static Vector4 ChromeActive => UiTheme.AccentSoft;
        internal static Vector4 CardBorder => UiTheme.BorderFor(UiTheme.CurrentDark);
        internal static Vector4 ActiveBorder => UiTheme.BorderActiveFor(UiTheme.CurrentDark);
        internal static Vector4 Stop => UiTheme.Danger;
        internal static Vector4 StopHover => UiTheme.DangerHover;

        internal static bool ActionTile(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
            bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = false) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##action" + id, size);
            var hovered = ImGui.IsItemHovered();
            var active = ImGui.IsItemActive();
            var draw = ImGui.GetWindowDrawList();
            var bg = lit ? (coloured ? fill : Vector4.Lerp(UiTheme.CardBg, fill, 0.35f)) : UiTheme.TileBg;
            if(hovered) bg = active ? UiTheme.AccentSoft : Vector4.Lerp(bg, UiTheme.TileHover, 0.55f);
            var round = UiTheme.ControlRounding;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), round);
            draw.AddRect(at, at + size, ImGui.GetColorU32(lit ? accent : hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle), round);
            var color = missing && !hovered ? Muted : lit && coloured ? UiTheme.OnAccent : White;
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

        internal static bool ActionButton(string id, FontAwesomeIcon? icon, string? text, Vector2 size,
            bool lit, Vector4 accent, Vector4 fill, bool missing = false, bool coloured = false) =>
            ActionTile(id.StartsWith("##", StringComparison.Ordinal) ? id[2..] : id, icon, text, size, lit, accent, fill, missing, coloured);

        internal static void CardBack(ImDrawListPtr draw, Vector2 min, Vector2 max, Vector4 accent) {
            UiTheme.DrawBevelBox(draw, min, max, UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, pressed: false, shadow: true);
            draw.AddRectFilled(min, new Vector2(min.X + 3 * Scale, max.Y), ImGui.GetColorU32(accent), UiTheme.CardRounding, ImDrawFlags.RoundCornersLeft);
        }

        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] TogetherTiles(Plugin plugin) => new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
            ("hold", FontAwesomeIcon.HandHoldingHeart, "牵手", plugin.AnyHandHeld(), () => plugin.HoldCommand(UiPanelState.ButtonCenter), "牵起目标的手（5 米内）——再按一次：松手。没有目标时：松开所有人。（/slappy hold）"),
            ("carry", FontAwesomeIcon.PeopleCarry, "抱起", plugin.carries.Exists(c => c.On), () => plugin.CarryCommand(button: UiPanelState.ButtonCenter), "抱起目标（站在对方旁边）——配对玩家会先征求同意，也可以是 NPC，最多同时抱四个。\n对着已抱着的人使用：放下。没有目标时：打开你抱着谁的列表。（/slappy carry）"),
            ("kiss", FontAwesomeIcon.Kiss, "亲吻目标", plugin.kissTimedOn != 0 && plugin.kissTimedEnd != DateTime.MaxValue, plugin.KissTargetCommand, "与身旁的目标轻轻一吻——配对玩家会先征求同意，除非对方始终允许你。（/slappy kiss target）"),
            ("hug", FontAwesomeIcon.Heart, "拥抱", plugin.hugOn != 0, plugin.HugCommand, "从你站的位置伸臂抱住目标——再按一次：松开。（/slappy hug）"),
            ("leash", FontAwesomeIcon.Link, "牵引绳", plugin.leashLines.Count > 0 || plugin.leashCarry, () => plugin.LeashCommand(null, UiPanelState.ButtonCenter), "选一条牵引绳拿在手里，然后按住 Ctrl 或 Alt 点击近处的人把它扣上。（/slappy leash）"),
        };

        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] FunTiles(Plugin plugin) => new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
            ("fight", FontAwesomeIcon.FistRaised, "打斗", plugin.fightOn, () => plugin.FightCommand(string.Empty), "与目标打一场——或打开打斗菜单。（/slappy fight）"),
            ("phone", FontAwesomeIcon.MobileAlt, "手机", plugin.phoneUp, plugin.PhoneCommand, "手里拿一台手机——自拍、后置摄像头，或看自己拿着它。（/slappy phone）"),
            ("dangle", FontAwesomeIcon.Feather, "布娃娃", (plugin.config.DangleParts & LooseAll) != 0, () => plugin.dangleWindow.TogglePanel(UiPanelState.ButtonCenter), "选择哪些肢体松垂。（/slappy dangle）"),
            ("balloon", UiTheme.BalloonIcon, "气球", plugin.leashLines.Exists(l => l.Balloon), plugin.BalloonButton, "用绳子把你的目标挂在你手上方，像气球一样飘着——可以是 NPC 或配对玩家。\n没有选中目标时：打开气球窗口。（/slappy balloon）"),
        };

        internal static (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] CharacterTiles(Plugin plugin) {
            var faceLit = plugin.mainConfig.IdleFace != 0 || (plugin.mainConfig.IdleFaceCombine && plugin.mainConfig.IdleFaceMouth != 0);
            var signsLit = plugin.characterSign.Kind != Gesture.None || plugin.duoState != null;
            return new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
                ("face", FontAwesomeIcon.Smile, "待机表情", faceLit, () => plugin.idleFaceWindow.TogglePanel(UiPanelState.ButtonCenter), "选择平时保持的待机表情（非 DPS 状态下生效，附近配对玩家可见）。（/slappy faces 或 /slappy face <名称>）"),
                ("signs", FontAwesomeIcon.HandPaper, "手势", signsLit, () => plugin.signsWindow.TogglePanel(UiPanelState.ButtonCenter), "抬起单手或双手做手势与双人动作（支持挑逗手势与 3D 拖动编辑）。（/slappy signs 或 /slappy sign <名称>）"),
                ("props", FontAwesomeIcon.GlassMartiniAlt, "RP 道具", plugin.RpAnyMine, () => plugin.rpWindow.TogglePanel(UiPanelState.ButtonCenter), "饮品、零食、烟具、球类、摄像机等：拿在手里并使用它们。（/slappy props）"),
                ("status", FontAwesomeIcon.CommentDots, "状态", plugin.myStatus != 0, () => plugin.statusWindow.TogglePanel(UiPanelState.ButtonCenter), "在名字上方显示状态（暂离、摸鱼等），附近的配对玩家也能看到。（/slappy status 或 /slappy status <名称>）"),
            };
        }

        internal static (bool Waiting, bool Missing) TileNow(Plugin plugin, string id, bool lit) {
            var waiting = id == "carry" && plugin.carries.Exists(c => !c.On && c.To.Length > 0) ||
                id == "kiss" && plugin.kissTimedOn != 0 && plugin.kissTimedEnd == DateTime.MaxValue;
            var needsTarget = id == "kiss" && plugin.kissTimedOn == 0 || id is "hug" or "tail" && !lit;
            return (waiting, needsTarget && Targets.Target == null);
        }

        private static readonly (int Which, string Letter, string Name)[] CompactSpots = {
            (0, "阴", "阴部"), (1, "后", "后庭"), (2, "口", "口部"), (DpsTits, "胸", "胸部"), (DpsLeftHand, "左", "左手"), (DpsRightHand, "右", "右手"),
        };

        internal static (string Letter, string Name) Spot(int which) {
            foreach(var spot in CompactSpots) if(spot.Which == which) return (spot.Letter, spot.Name);
            return ("?", DpsNames[which]);
        }

        internal static bool TileOnTarget(string id) => id is not ("phone" or "dangle" or "leash" or "face" or "signs" or "props");

        internal static int TileKeyCombo(Plugin plugin, string id) => id switch {
            "hold" => plugin.config.HoldHandsKey, "carry" => plugin.config.CarryKey, "tail" => plugin.config.TailDragKey, "kiss" => plugin.config.LipKissKey,
            "hug" => plugin.config.HugKey, "leash" => plugin.config.LeashKey, _ => 0,
        };

        private int keysDrawnFrame = -1;
        private int captureCancelledFrame = -1;
        internal bool CaptureVisible => keysDrawnFrame >= ImGui.GetFrameCount() - 1;

        public override void OnOpen() {
            if(!plugin.config.IntroSeen) plugin.introWindow.OpenIfClosed();
        }

        private void DrawInteractTab(float width) {
            DrawActivity(width);
            DrawActions(width, "同行", TogetherTiles(plugin), true);
            DrawActions(width, "娱乐", FunTiles(plugin), false);
            DrawActions(width, "角色", CharacterTiles(plugin), false);
        }

        private bool DrawDpsTab(float width) {
            var config = plugin.config;
            var changed = false;
            var s = Scale;

            using(UiTheme.Card("tab_dps_main", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var gap = MathF.Round(5f * s);
                var rowTop = UiTheme.Snap(ImGui.GetCursorScreenPos());

                var btnH = MathF.Round(26f * s);
                var hasPlappy = plugin.PluginHere(Plappy).Opens;
                var toyBoxLit = plugin.toyboxWindow?.PanelActive == true || plugin.HoldingToys;
                var plappyLit = plugin.AnimOn || plugin.AnimAsks().Count > 0;
                var toyBtnW = MathF.Round(ImGui.CalcTextSize("玩具").X + 20f * s);
                var openBtnW = MathF.Round(ImGui.CalcTextSize("完整 DPS").X + 22f * s);
                var syncBtnW = MathF.Round(ImGui.CalcTextSize("同步动画").X + 18f * s);
                var plappyBtnW = hasPlappy ? btnH : 0f;
                var rightBtnsW = toyBtnW + openBtnW + syncBtnW + (hasPlappy ? plappyBtnW + gap : 0f) + gap * 2f;
                var switchW = MathF.Floor(inner - rightBtnsW - gap);
                var wrap = switchW < 2f * ImGui.CalcTextSize("给予").X + 24f * s;
                if(wrap) switchW = inner;
                ImGui.BeginDisabled(Client.IsGPosing);
                changed |= DpsRoleSwitch(switchW, mainTab: true);
                ImGui.EndDisabled();
                var bottom = config.CompactBottom;
                var afterSwitch = ImGui.GetCursorScreenPos();
                if(wrap) rowTop.Y = afterSwitch.Y;

                var cursorX = rowTop.X + inner - rightBtnsW;
                if(hasPlappy) {
                    ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
                    if(UiTheme.ToolButton("tab_dps_plappy", FontAwesomeIcon.Film, "Plappy 动作库：挑选双人动画并与配对玩家一起播放。（/plappy）", btnH, plappyLit)) OpenPlugin(Plappy);
                    cursorX += plappyBtnW + gap;
                }
                ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
                if(UiTheme.SoftButton("tab_dps_toybox", "玩具", width: toyBtnW, height: btnH, primary: toyBoxLit)) plugin.toyboxWindow?.TogglePanel(UiPanelState.ButtonCenter);
                Tip("可拿在左手或右手的互动玩具。");
                cursorX += toyBtnW + gap;
                ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
                if(UiTheme.SoftButton("open_dps_win", "完整 DPS", width: openBtnW, height: btnH, primary: true)) plugin.dpsWindow.TogglePanel(UiPanelState.ButtonCenter);
                Tip("打开完整 DPS 窗口，展开「设置」可找到「部位设置」。");
                cursorX += openBtnW + gap;
                ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
                if(UiTheme.SoftButton("dpssyncanims", "同步动画", width: syncBtnW, height: btnH)) plugin.AnimSyncCommand();
                Tip("让附近所有参与 DPS 的角色同时从头播放动画，仅影响你的画面。");
                ImGui.SetCursorScreenPos(new Vector2(rowTop.X, MathF.Max(afterSwitch.Y, rowTop.Y + btnH + gap)));

                if(Client.IsGPosing) {
                    if(!SelfLalafell) plugin.optionsWindow.DpsPose();
                } else {
                    DrawDpsSpots(inner, MathF.Round(32f * s), bottom, mainTab: true);
                    changed |= DpsSpeedAndHeart(inner);
                    DrawCumGroup(inner, mainTab: true);
                    DrawAlignmentSection(inner);
                }
            }

            if(SelfActor() is { } me) {
                var activeList = new List<(nint From, nint On, int Which)>();
                foreach(var (from, on, which, _) in plugin.dpsNow)
                    if(from == me.Address || on == me.Address) activeList.Add((from, on, which));
                if(activeList.Count > 0 || plugin.GrabbingTits) {
                    ImGui.Spacing();
                    using(UiTheme.Card("tab_dps_live", config.PurpleTheme, 12f)) {
                        CardTitle("进行中的 DPS", DpsPink);
                        nowRight = ImGui.GetCursorPosX() + UiTheme.InnerAvailWidth;
                        foreach(var (from, on, which) in activeList) {
                            var fingers = DpsHand(which) && plugin.FingeringNow(from, on, which);
                            var giving = fingers ? on == me.Address : from == me.Address;
                            var other = giving ? (fingers ? from : on) : (fingers ? on : from);
                            var who = from == on ? "你对自己" : giving ? $"你 → {plugin.NameOf(other)}" : $"{plugin.NameOf(other)} → 你";
                            var spot = DpsWindowSpots[Math.Clamp(which, 0, DpsWindowSpots.Length - 1)];
                            if(fingers) spot += "（指交）";
                            float? deep = DpsHand(which) ? null : plugin.DpsInsideNow(from, on, which);
                            if(NowRow(FontAwesomeIcon.Fire, spot, who, deep, $"dpsrow_{from:X}_{on:X}_{which}")) plugin.DpsEnd(from, on, which);
                        }
                        if(plugin.GrabbingTits && NowRow(FontAwesomeIcon.Fire, "抓胸", plugin.GrabTitsWho, null, "dpsrow_grabtits")) plugin.ToggleGrabTits();
                    }
                }
            }
            return changed;
        }

        /// <summary>STOP ALL: everything lets go - DPS, the phone, dangling limbs (not the penis), a fight too.</summary>
        private void StopAll() {
            plugin.LetGoOfEverything("settings button");
            if(plugin.hugOn != 0) plugin.HugRelease();
            if(plugin.phoneUp) plugin.PutPhoneAway();
            plugin.PutPropsAway();
            // (your sign and your face too - unless they're set to be kept)
            if(!plugin.mainConfig.PreserveSign) plugin.LowerSign();
            if(!plugin.mainConfig.PreserveEmotion && (plugin.mainConfig.IdleFace != 0 || plugin.mainConfig.IdleFaceMouth != 0)) {
                plugin.WearIdleFace(0);
                plugin.mainConfig.IdleFaceMouth = 0;
                plugin.Save();
            }
            plugin.StopDangleUnlessKept();
            if(plugin.fightOn) plugin.FightCommand("leave");
            Say("[Slappy & Grabby] 已全部停止。");
        }

        // ---------------------------------------------------------------- right-click: the button's key and command

        private static int TileKey(string id) => id switch { "hold" => 5, "carry" => 13, "tail" => 23, "kiss" => 15, "hug" => 16, "leash" => 14, _ => 0 };
        private static string TileCommand(string id) => id switch {
            "hold" => "/slappy hold", "carry" => "/slappy carry", "tail" => "/slappy tail", "kiss" => "/slappy kiss target", "hug" => "/slappy hug",
            "leash" => "/slappy leash", "fight" => "/slappy fight", "phone" => "/slappy phone", "dangle" => "/slappy dangle", "balloon" => "/slappy balloon",
            "face" => "/slappy faces", "signs" => "/slappy signs", "props" => "/slappy props", "status" => "/slappy status", "plappy" => "/plappy", _ => string.Empty,
        };
        private static string DpsCommandText(int which, bool bottom) =>
            $"/slappy {(bottom ? "bot" : "top")} {(which switch { 0 => "pussy", 1 => "butthole", 2 => "mouth", DpsTits => "tits", DpsLeftHand => "lhand", DpsRightHand => "rhand", _ => throw new ArgumentOutOfRangeException(nameof(which)) })}";

        private void CommandMenu(string id, string name, string command, bool mainTab) {
            if(mainTab) {
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) OpenBindMenu(id, name, 0, command);
            } else BindPopup(id, name, 0, command);
        }

        internal void DrawCumGroup(float width, bool mainTab = false) {
            if(SelfLalafell || Client.IsGPosing) return;
            const string toggle = "切换目标分组", clear = "清空分组";
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var toggleW = MathF.Min(width, ImGui.CalcTextSize(toggle).X + 20 * Scale);
            var clearW = MathF.Min(width, ImGui.CalcTextSize(clear).X + 20 * Scale);
            if(UiTheme.SoftButton("cumgroup", toggle, width: toggleW) && !UiTheme.IsContextMenuOpen) plugin.CumGroupToggle();
            Tip("将配对目标加入或移出射精分组。组内无需开始 DPS 即可互相射精。\n/slappy group（右键可复制命令）");
            CommandMenu("cumgroup", toggle, "/slappy group", mainTab);
            if(plugin.cumGroup.Count == 0) return;
            var together = width >= toggleW + gap + clearW;
            if(together) ImGui.SameLine();
            if(UiTheme.SoftButton("cumgroupclear", clear, width: clearW) && !UiTheme.IsContextMenuOpen) plugin.CumGroupClear();
            Tip("移除你添加的所有成员。\n/slappy group clear（右键可复制命令）");
            CommandMenu("cumgroupclear", clear, "/slappy group clear", mainTab);
            var count = $"已添加 {plugin.cumGroup.Count} 人";
            if(width >= (together ? toggleW + gap : 0) + clearW + gap + ImGui.CalcTextSize(count).X)
                UiTheme.SameLineCenteredText(count, Muted);
            else
                ImGui.TextColored(Muted, count);
        }

        // (the mouth, a hand: clicked - which part, picked from a little list: in front, or the butthole)
        private int partPickWhich = -1;
        private uint partPickHost;
        private bool partPickBottom, partPickOpen;

        /// <summary>A spot's tile clicked: the mouth, hands and breasts ask which mode first - the rest start at once.</summary>
        private void DpsSpotClicked(int which, bool bottom) {
            if(which != 2 && !DpsHand(which) && which != DpsTits) { plugin.DpsCommand(which, bottom, UiPanelState.ButtonCenter); return; }
            partPickWhich = which;
            partPickBottom = bottom;
            partPickHost = ImGui.GetID("##dpspart_scope");
            partPickOpen = true;
        }

        /// <summary>The part picker, under the tile clicked (drawn once a frame per host window, wherever DPS tiles are).</summary>
        internal void DrawDpsPartPicker() {
            var host = ImGui.GetID("##dpspart_scope");
            if(partPickOpen && partPickHost == host) { UiTheme.OpenPopup("##dpspart"); partPickOpen = false; }
            if(partPickHost != 0 && partPickHost != host) return;
            if(!UiTheme.BeginPopup("##dpspart", 160 * Scale)) return;
            var which = partPickWhich;
            // (the breasts: your hands on them - or a titjob)
            if(which == DpsTits) {
                ImGui.TextDisabled("胸部");
                var titjob = partPickBottom ? plugin.ReceivingIn(DpsTits) : plugin.GivingIn(DpsTits);
                if(ImGui.Selectable("抓胸##titsgrab", plugin.GrabbingTits)) { plugin.ToggleGrabTits(UiPanelState.ButtonCenter); UiTheme.CloseCurrentPopup(); }
                UiTheme.Hint(plugin.GrabbingTits ? "松手。" : "用双手抓住目标的胸部（未选中目标时为自己）——\n揉捏、揉转、拉扯和上下晃动。");
                if(ImGui.Selectable("乳交##titsjob", titjob)) {
                    if(titjob) plugin.DpsStopSpot(DpsTits, partPickBottom);
                    else plugin.DpsCommand(DpsTits, partPickBottom, UiPanelState.ButtonCenter);
                    UiTheme.CloseCurrentPopup();
                }
                if(plugin.GrabbingTits || titjob) {
                    ImGui.Separator();
                    if(ImGui.Selectable("停止##titsstop")) {
                        if(plugin.GrabbingTits) plugin.ToggleGrabTits();
                        if(titjob) plugin.DpsStopSpot(DpsTits, partPickBottom);
                        UiTheme.CloseCurrentPopup();
                    }
                }
                UiTheme.EndPopup();
                return;
            }
            var going = plugin.DpsAnalGoing(which, partPickBottom);
            var front = plugin.DpsFrontWord(which, partPickBottom);
            ImGui.TextDisabled(which == 2 ? "嘴对准" : DpsHand(which) ? (which == DpsLeftHand ? "左手对准" : "右手对准") : DpsNames[which]);
            // (your hand on a penis: stroked - or tapped, whether it's read as the flaccid one or not)
            var tapPick = DpsHand(which) && plugin.HandIsMine(partPickBottom);
            var tapping = tapPick && plugin.HandMotionOf(which) == 2;
            if(ImGui.Selectable($"{front}##partfront", going == false && !tapping)) {
                if(going == false && !tapping) plugin.DpsStopSpot(which, partPickBottom);
                else {
                    if(tapPick) plugin.SetHandMotion(which, 1);
                    if(going != false) plugin.DpsCommand(which, partPickBottom, false, UiPanelState.ButtonCenter);
                }
                UiTheme.CloseCurrentPopup();
            }
            if(tapPick && ImGui.Selectable("拍弄##parttap", going == false && tapping)) {
                if(going == false && tapping) plugin.DpsStopSpot(which, partPickBottom);
                else {
                    plugin.SetHandMotion(which, 2);
                    if(going != false) plugin.DpsCommand(which, partPickBottom, false, UiPanelState.ButtonCenter);
                }
                UiTheme.CloseCurrentPopup();
            }
            if(tapPick) UiTheme.Hint("用手拍弄而非撸动。");
            if(ImGui.Selectable($"后庭##partback", going == true)) {
                if(going == true) plugin.DpsStopSpot(which, partPickBottom);
                else plugin.DpsCommand(which, partPickBottom, true, UiPanelState.ButtonCenter);
                UiTheme.CloseCurrentPopup();
            }
            if(going != null) {
                ImGui.Separator();
                if(ImGui.Selectable("停止##partstop")) { plugin.DpsStopSpot(which, partPickBottom); UiTheme.CloseCurrentPopup(); }
            }
            UiTheme.EndPopup();
        }

        /// <summary>(The climax heart) its popup, opened by a right-click: the heart's, Cum's or Aimed cum's keybind and command.</summary>
        internal void HeartBindPopup(string popup, int which) {
            var (name, command) = which switch { 20 => ("单独高潮", "/slappy cum"), 21 => ("定向射精", "/slappy cum aim"), _ => ("DPS 高潮", "/slappy dps climax") };
            if(!UiTheme.BeginPopup(popup, ImGui.CalcTextSize("命令：" + command + "复制").X + 60 * Scale)) return;
            plugin.heartBindDrawnFrame = ImGui.GetFrameCount();
            var config = plugin.config;
            ImGui.TextColored(Soft, name);
            ImGui.Separator();
            if((plugin.CapturingKey != 0 || plugin.CaptureMouseGuard > 0) && keysDrawnFrame != ImGui.GetFrameCount()) {
                plugin.CaptureGuardTick();
                if(plugin.CapturingKey != 0) CaptureKey(config);
                keysDrawnFrame = ImGui.GetFrameCount();
            }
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
            var cmdRow = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var btnH = MathF.Round(26f * Scale);
            var gap = ImGui.GetStyle().ItemSpacing.X;
            UiTheme.CenteredTextAt(cmdRow, btnH, "命令：", Muted);
            var cmdX = cmdRow.X + ImGui.CalcTextSize("命令：").X + gap;
            UiTheme.CenteredTextAt(new Vector2(cmdX, cmdRow.Y), btnH, command);
            ImGui.SetCursorScreenPos(new Vector2(cmdX + ImGui.CalcTextSize(command).X + gap, cmdRow.Y));
            if(UiTheme.SoftButton("heartbindcopy", "复制", height: btnH)) { ImGui.SetClipboardText(command); UiTheme.CloseCurrentPopup(); }
            UiTheme.EndPopup();
        }

        /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
        private void BindPopup(string id, string name, int key, string command) {
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) UiTheme.OpenPopup("##bind" + id);
            if(!UiTheme.BeginPopup("##bind" + id, ImGui.CalcTextSize("命令：" + command + "复制").X + 60 * Scale)) return;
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
                    23 => KeyRow(23, "按键", ref config.TailDragKey, true, false, ref none, "目标：牵着尾巴拖动——或松手。"),
                    15 => KeyRow(15, "按键", ref config.LipKissKey, true, false, ref none, config.LipKissToggle ? "按一下：与目标唇吻——再按一下：结束亲吻。" : "按住：与目标唇吻。"),
                    16 => KeyRow(16, "按键", ref config.HugKey, true, false, ref none, "抱住目标——再按一次：松开。"),
                    14 => KeyRow(14, "按键", ref config.LeashKey, true, false, ref none, "牵引绳菜单。"),
                    _ => false,
                };
                ImGui.EndTable();
                if(changed) plugin.Save();
            } else ImGui.TextColored(Muted, "这一项没有按键。");
            if(command.Length > 0) {
                ImGui.Spacing();
                var cmdRow = UiTheme.Snap(ImGui.GetCursorScreenPos());
                var btnH = MathF.Round(26f * Scale);
                var gap = ImGui.GetStyle().ItemSpacing.X;
                UiTheme.CenteredTextAt(cmdRow, btnH, "命令：", Muted);
                var cmdX = cmdRow.X + ImGui.CalcTextSize("命令：").X + gap;
                UiTheme.CenteredTextAt(new Vector2(cmdX, cmdRow.Y), btnH, command);
                ImGui.SetCursorScreenPos(new Vector2(cmdX + ImGui.CalcTextSize(command).X + gap, cmdRow.Y));
                if(UiTheme.SoftButton("bindcopy" + id, "复制", height: btnH)) {
                    ImGui.SetClipboardText(command);
                    UiTheme.CloseCurrentPopup();
                }
            }
            UiTheme.EndPopup();
        }

        // ---------------------------------------------------------------- right now: its rows

        private float nowRight;   // (where the rows end - STOP ALL's beside them)

        /// <summary>One row: its icon, what (muted), the rest - a depth bar if there is one - and an x if it can end.</summary>
        private bool NowRow(FontAwesomeIcon icon, string what, string rest, float? deep, string? endId = null, (int Current, Action<int> Switch)? pick = null) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            var line = ImGui.GetTextLineHeight();
            IconText(draw, at + new Vector2(8 * Scale, line / 2), icon, Coral, 0.9f);
            ImGui.SetCursorScreenPos(at + new Vector2(24 * Scale, 0));
            ImGui.TextColored(Muted, what);
            var col = MathF.Max(110f * Scale, 24f * Scale + ImGui.CalcTextSize(what).X + 10f * Scale);
            ImGui.SameLine(CardInsetLeft + col);
            // (wrapped short of STOP ALL - and of the x, if there is one)
            ImGui.PushTextWrapPos(nowRight - (endId != null ? 24 * Scale : 0f));
            ImGui.PushStyleColor(ImGuiCol.Text, Soft);
            ImGui.TextUnformatted(rest);
            ImGui.PopStyleColor();
            ImGui.PopTextWrapPos();
            if(pick is { } choose) {
                ImGui.SameLine(0, 4f * Scale);
                var current = choose.Current;
                var comboW = MathF.Round(ImGui.CalcTextSize("后庭").X + 28f * Scale);
                if(DpsSpotCombo("##spot" + endId, ref current, comboW) && current != choose.Current) choose.Switch(current);
                Tip("立刻换到另一个部位——按现在的状态直接生效");
            }
            var ended = false;
            if(endId != null) {
                var close = MathF.Round(20f * Scale);
                var closeAt = UiTheme.Snap(new Vector2(ImGui.GetWindowPos().X + nowRight - close, at.Y + (line - close) * 0.5f));
                var after = ImGui.GetCursorScreenPos();
                ImGui.SetCursorScreenPos(closeAt);
                ended = ImGui.InvisibleButton("##nowend_" + endId, new Vector2(close, close));
                var hov = ImGui.IsItemHovered();
                if(hov) draw.AddCircleFilled(closeAt + new Vector2(close * 0.5f, close * 0.5f), close * 0.5f, ImGui.GetColorU32(TileHover), 20);
                IconText(draw, closeAt + new Vector2(close * 0.5f, close * 0.5f), FontAwesomeIcon.Times, hov ? White : Muted, 0.8f);
                Tip("结束这一项");
                ImGui.SetCursorScreenPos(after);
            }
            if(deep is { } inside) {
                // (how deep: a bar under it, and the centimetres)
                var windowX = ImGui.GetWindowPos().X;
                var barLeft = windowX + CardInsetLeft + col;
                var barY = ImGui.GetCursorScreenPos().Y + 2 * Scale;
                var barWidth = MathF.Max(40 * Scale, windowX + nowRight - barLeft - 80 * Scale);
                var share = Math.Clamp(inside / 0.25f, 0f, 1f);
                draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
                var barStart = UiTheme.CurrentDark ? UiTheme.Accent : Coral;
                if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth * share, barY + 5 * Scale),
                    ImGui.GetColorU32(barStart), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(barStart));
                draw.AddRect(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * Scale), ImGui.GetColorU32(CardBorder), 3 * Scale, ImDrawFlags.None, 1f);
                draw.AddText(new Vector2(barLeft + barWidth + 8 * Scale, barY - line / 2 + 3 * Scale), ImGui.GetColorU32(Muted), "深 " + (inside * 100f).ToString("0.0") + " 厘米");
                ImGui.Dummy(new Vector2(1, 9 * Scale));
            }
            return ended;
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
            var bottom = MathF.Ceiling(ImGui.GetCursorScreenPos().Y + CardInset * 0.4f);
            draw.ChannelsSetCurrent(0);
            var rounding = UiTheme.CardRounding;
            UiTheme.DrawBevelBox(draw, cardTop, new Vector2(cardTop.X + width, bottom), CardBg, UiTheme.BorderSubtle, rounding, shadow: true);
            draw.AddRectFilled(UiTheme.Snap(cardTop) + new Vector2(1f, 3f), UiTheme.Snap(new Vector2(cardTop.X + MathF.Round(3f * Scale), bottom - 3f)),
                ImGui.GetColorU32(cardAccent), MathF.Round(1.5f * Scale));
            draw.ChannelsMerge();
            ImGui.SetCursorScreenPos(new Vector2(cardTop.X, bottom + MathF.Round(6f * Scale)));
        }

        private static void CardTitle(string title, Vector4 colour) {
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var label = title.ToUpperInvariant();
            ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(colour), label);
            ImGui.Dummy(new Vector2(ImGui.CalcTextSize(label).X, ImGui.GetTextLineHeight() + MathF.Round(4f * Scale)));
        }

        /// <summary>A crisp beveled tile with its label.</summary>
        internal static bool TextTile(string id, string label, float width, float height, bool lit, Vector4 litColour) {
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var sz = new Vector2(MathF.Round(width), MathF.Round(height));
            var hovKey = ImGui.GetID("##ttile_h_" + id);
            var pressed = ImGui.InvisibleButton("##ttile" + id, sz);
            var hovered = ImGui.IsItemHovered();
            var down = ImGui.IsItemActive();
            var h = UiTheme.HoverLevel(hovKey, hovered, down);
            var draw = ImGui.GetWindowDrawList();
            var r = UiTheme.ControlRounding;
            Vector4 bg, border, ink;
            if(lit) {
                var mix = down ? 0.34f : float.Lerp(UiTheme.CurrentDark ? 0.22f : 0.16f, 0.28f, h);
                bg = Vector4.Lerp(CardBg, litColour, mix);
                border = Vector4.Lerp(litColour, UiTheme.Highlight, h);
                ink = UiTheme.Text;
            } else {
                bg = down ? UiTheme.AccentSoft : Vector4.Lerp(TileBg, TileHover, h);
                border = Vector4.Lerp(UiTheme.BorderSubtle, ActiveBorder, h);
                ink = Vector4.Lerp(Soft, White, h);
            }
            var drawPos = down ? at + new Vector2(0, 1f) : at;
            UiTheme.DrawBevelBox(draw, drawPos, drawPos + sz, bg, border, r, down, shadow: true, borderWidth: lit ? 1.25f : 1f, hovered: hovered);
            var size = ImGui.CalcTextSize(label);
            draw.AddText(UiTheme.Snap(drawPos + (sz - size) * 0.5f), ImGui.GetColorU32(ink), label);
            return pressed;
        }

        /// <summary>A round button with an icon in it.</summary>
        internal static bool RoundIcon(string id, FontAwesomeIcon icon, float size) {
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var sz = new Vector2(MathF.Round(size));
            var pressed = ImGui.InvisibleButton("##round" + id, sz);
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = hovered ? TileHover : TileBg;
            var centre = at + sz * 0.5f;
            draw.AddCircleFilled(centre, sz.X * 0.5f, ImGui.GetColorU32(bg), 24);
            draw.AddCircle(centre, sz.X * 0.5f, ImGui.GetColorU32(hovered ? ActiveBorder : CardBorder), 24, 1f);
            UiTheme.DrawIcon(draw, icon, centre, hovered ? White : Soft);
            return pressed;
        }

        /// <summary>A pill: a rounded label (outlined) - or, with a fill and a height, a pill-shaped button.</summary>
        internal static bool Pill(string text, Vector4 colour, Vector4? fill = null, float height = 0) {
            var size = ImGui.CalcTextSize(text);
            var pad = new Vector2(MathF.Round(8f * Scale), MathF.Round(2f * Scale));
            var box = new Vector2(MathF.Round(size.X + pad.X * 2f), MathF.Round(height > 0 ? height : size.Y + pad.Y * 2f));
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var pressed = fill != null && ImGui.InvisibleButton("##pill" + text, box);
            if(fill == null) ImGui.Dummy(box);
            var draw = ImGui.GetWindowDrawList();
            var r = UiTheme.ControlRounding;
            if(fill is { } f) UiTheme.DrawBevelBox(draw, at, at + box, ImGui.IsItemHovered() ? Vector4.Lerp(f, UiTheme.OnAccent, 0.1f) : f, ActiveBorder, r, ImGui.IsItemActive(), shadow: false);
            else draw.AddRect(at, at + box, ImGui.GetColorU32(colour), r, ImDrawFlags.None, 1f);
            draw.AddText(UiTheme.Snap(at + (box - size) * 0.5f), ImGui.GetColorU32(colour), text);
            return pressed;
        }

        /// <summary>Text drawn cleanly at native font size to avoid blurry bitmap scaling.</summary>
        internal static void BigText(ImDrawListPtr draw, Vector2 at, string text, Vector4 colour, float scale) =>
            draw.AddText(UiTheme.Snap(at), ImGui.GetColorU32(colour), text);

        /// <summary>A crisp SharpFonts FontAwesome icon drawn centred on a point at the requested scale.</summary>
        internal static void IconText(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
            if(icon == UiTheme.BalloonIcon) { UiTheme.DrawIcon(draw, icon, centre, colour, scale); return; }
            SharpFonts.PushIcon();
            try {
                var text = icon.ToIconString();
                var fontSize = ImGui.GetFontSize() * scale;
                var font = SharpFonts.For(fontSize, true);
                var at = centre - ImGui.CalcTextSize(text) * scale / 2;
                unsafe {
                    var glyph = font.FindGlyph(text[0]);
                    if(glyph != null && font.FontSize > 0) {
                        var k = fontSize / font.FontSize;
                        at = centre - new Vector2(glyph->X0 + glyph->X1, glyph->Y0 + glyph->Y1) * (k / 2);
                    }
                }
                draw.AddText(font, fontSize, UiTheme.Snap(at), ImGui.GetColorU32(colour), text);
            } finally {
                ImGui.PopFont();
            }
        }

        // The main DPS tab and the standalone window share this row. GPose has its own speed slider.
        private bool DpsSpeedAndHeart(float width) {
            var side = MathF.Round(ImGui.GetFrameHeight());
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var lit = plugin.heartForced;
            if(UiTheme.ToolButton("dpsheart", FontAwesomeIcon.Heart,
                lit ? "收起心形悬浮面板（/slappy climax）" : "显示心形悬浮面板（/slappy climax）", side, active: lit))
                plugin.HeartToggle();
            ImGui.SameLine(0, gap);
            return DpsSpeedSlider(width - side - gap, "你和搭档的动作速度（右键恢复 100%）");
        }

        /// <summary>The DPS's speed: 0 to 400% (right-click: 100%).</summary>
        internal bool DpsSpeedSlider(float width, string tip) {
            // (yours, always - the same one the heart's wheel turns; not an actor's picked in GPose)
            var changed = false;
            ImGui.SetNextItemWidth(MathF.Max(1f, width - ImGui.CalcTextSize("速度").X - ImGui.GetStyle().ItemInnerSpacing.X));
            var speedPercent = (int)MathF.Round(Math.Clamp(plugin.DpsSpeedSet, 0f, 4f) * 100f);
            if(ImGui.SliderInt("速度##dpsspeed", ref speedPercent, 0, 400, "%d%%", ImGuiSliderFlags.AlwaysClamp)) { plugin.DpsSpeedSet = speedPercent / 100f; changed = true; }
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { plugin.DpsSpeedSet = 1f; changed = true; }
            // (the wheel over it: as over the heart - 5% a notch)
            if(ImGui.IsItemHovered() && ImGui.GetIO().MouseWheel != 0) { plugin.DpsSpeedSet = MathF.Round((plugin.DpsSpeedSet + ImGui.GetIO().MouseWheel * 0.05f) * 20f) / 20f; changed = true; }
            Tip(tip);
            return changed;
        }

        internal static void Tip(string text) => UiTheme.Hint(text);

        /// <summary>This build's version (x.x.xxx).</summary>
        private static string BuildVersion => typeof(Plugin).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

        internal const string DiscordInvite = "https://discord.gg/bKswgraKvh";
        internal const string KofiLink = "https://ko-fi.com/candyappleffxiv";
        internal const string KofiTip = "插件是免费的，但开发要花时间、服务器也要花钱——如果愿意，请支持一下";
        internal static readonly Vector4 DiscordBlue = new(0.345f, 0.396f, 0.949f, 1f);
        internal static readonly Vector4 KofiOrange = new(1f, 0.506f, 0.247f, 1f);

        /// <summary>Discord (the top half, blue) over Ko-Fi (the bottom half, orange) - one button split across.</summary>
        internal static void SplitLinks(float width, float height) {
            var at = ImGui.GetCursorScreenPos();
            var half = new Vector2(width, height / 2);
            var draw = ImGui.GetWindowDrawList();
            var rounding = 8 * Scale;
            Half("discord", "Discord", DiscordBlue, at, ImDrawFlags.RoundCornersTop, DiscordInvite, "加入 Discord（会在浏览器中打开）");
            Half("kofi", "Ko-Fi", KofiOrange, at + new Vector2(0, half.Y), ImDrawFlags.RoundCornersBottom, KofiLink, KofiTip);
            draw.AddRect(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBorder), rounding, ImDrawFlags.None, 1f);
            ImGui.SetCursorScreenPos(at + new Vector2(0, height));
            ImGui.Dummy(new Vector2(width, 0));

            void Half(string id, string text, Vector4 colour, Vector2 corner, ImDrawFlags corners, string link, string tip) {
                ImGui.SetCursorScreenPos(corner);
                if(ImGui.InvisibleButton("##link" + id, half)) Dalamud.Utility.Util.OpenLink(link);
                var hovered = ImGui.IsItemHovered();
                draw.AddRectFilled(corner, corner + half, ImGui.GetColorU32(hovered ? colour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : colour), rounding, corners);
                var size = ImGui.CalcTextSize(text);
                draw.AddText(corner + (half - size) / 2, ImGui.GetColorU32(Vector4.One), text);
                if(hovered) UiTheme.CursorHint(tip);
            }
        }

        internal static float Scale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;

        private static void Section(string title) {
            ImGui.Spacing();
            ImGui.TextColored(Coral, title);
            ImGui.Separator();
            ImGui.Spacing();
        }

        private void CaptureKey(Settings config) {
            var (done, cancelled, combo) = plugin.CaptureCombo();
            capturingSoFar = combo;
            if(!done) return;
            var which = plugin.CapturingKey;
            plugin.CapturingKey = 0;
            capturingSoFar = 0;
            if(cancelled) { captureCancelledFrame = ImGui.GetFrameCount(); return; }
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

        // Labels use the actual spot ID. Button and combo positions are display indices only.
        internal static string[] CarryOrderNames => carryOrderNames ??= Array.ConvertAll(CarryData.Order, k => CarryData.Names[k]);
        private static string[]? carryOrderNames;
        private static readonly string[] DpsWindowSpots = { "阴部", "后庭", "口部", "左手", "右手", "胸部" };
        private static readonly int[] DpsTileOrder = { 0, 1, 2, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] DpsTileNames = Array.ConvertAll(DpsTileOrder, which => DpsWindowSpots[which]);

        private static bool DpsSpotCombo(string id, ref int which, float width) {
            var index = Array.IndexOf(DpsTileOrder, which);
            if(!UiTheme.Combo(id, ref index, DpsTileNames, width)) return false;
            which = DpsTileOrder[index];
            return true;
        }

        internal void DrawDpsSpots(float width, float height, bool bottom, bool mainTab = false, int[]? targetOrder = null, bool drawPicker = true) {
            var order = targetOrder ?? DpsTileOrder;
            var origin = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var gap = MathF.Round((targetOrder == null ? 5 : 6) * Scale);
            var least = ImGui.CalcTextSize("胸部").X + 14 * Scale;
            var across = Math.Clamp((int)((width + gap) / (least + gap)), 1, order.Length);
            // Keep the last row balanced and distribute rounding over each row.
            while(order.Length % across != 0) across--;
            var pitch = (width + gap) / across;
            for(var k = 0; k < order.Length; k++) {
                var which = order[k];
                var col = k % across;
                var x = MathF.Round(col * pitch);
                var tile = MathF.Max(1f, MathF.Round((col + 1) * pitch) - x - gap);
                ImGui.SetCursorScreenPos(origin + new Vector2(x, k / across * (height + gap)));
                var id = $"{(bottom ? "r" : "g")}{which}";
                var label = targetOrder == null ? DpsWindowSpots[which] : DpsNames[which];
                var lit = (bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which)) || (which == DpsTits && plugin.GrabbingTits);
                var pressed = targetOrder != null
                    ? UiTheme.SoftButton($"dpsgo{(bottom ? 1 : 0)}{which}", label, width: tile, height: height)
                    : TextTile(mainTab ? id : "dpsgo" + id, label, tile, height,
                        lit, bottom ? DpsPinkLit : AmberLit);
                if(pressed && !UiTheme.IsContextMenuOpen && plugin.quickDrag == null) DpsSpotClicked(which, bottom);
                plugin.QuickDragSource($"dps:{(bottom ? "bot" : "top")}:{which}");
                var command = DpsCommandText(which, bottom);
                var action = which == DpsTits ? (bottom ? "抓胸 / 你为目标乳交" : "抓胸 / 目标为你乳交")
                    : bottom ? $"目标的插入你的{label}" : $"你的插入目标的{label}";
                Tip($"{action}\n{command}（右键可复制命令）");
                CommandMenu(id, label, command, mainTab);
            }
            ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + order.Length / across * (height + gap)));
            if(drawPicker) DrawDpsPartPicker();
        }
        internal static Vector4 DpsPink => UiTheme.Rose;
        internal static Vector4 DpsPinkLit => UiTheme.RoseLit;

        /// <summary>The DPS window's insides, at the width it has (DpsWindows.cs sizes it).</summary>
        internal bool DrawDpsWindow(float width) => DpsWindowBody(width);

        /// <summary>A section's name: muted label.</summary>
        private static void DpsSectionLabel(string text) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            draw.AddText(at, ImGui.GetColorU32(Muted), text);
            ImGui.Dummy(new Vector2(1, ImGui.GetTextLineHeight() + 3 * Scale));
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
            var onBg = UiTheme.Accent;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(on ? onBg : TileBg), size.Y / 2);
            draw.AddRect(at, at + size, ImGui.GetColorU32(on ? ActiveBorder : CardBorder), size.Y / 2, ImDrawFlags.None, 1f);
            draw.AddCircleFilled(at + new Vector2(on ? size.X - size.Y / 2 : size.Y / 2, size.Y / 2), size.Y / 2 - 2 * Scale, ImGui.GetColorU32(on ? UiTheme.OnAccent : Vector4.One), 20);
            return pressed;
        }

        /// <summary>A beveled button with words - filled in its colour, or quiet.</summary>
        internal static bool DpsPill(string id, string label, Vector2 size, Vector4 fill, bool quiet = false) {
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            size = new Vector2(MathF.Round(size.X), MathF.Round(size.Y));
            var pressed = ImGui.InvisibleButton("##" + id, size);
            var hovered = ImGui.IsItemHovered();
            var down = ImGui.IsItemActive();
            var draw = ImGui.GetWindowDrawList();
            var danger = fill == Stop;
            var bg = danger ? (hovered ? Vector4.Lerp(UiTheme.DangerSoft, UiTheme.Danger, 0.16f) : UiTheme.DangerSoft)
                : quiet ? (hovered ? TileHover : TileBg)
                : hovered ? Vector4.Lerp(fill, UiTheme.OnAccent, 0.12f) : fill;
            var border = danger ? UiTheme.WithAlpha(UiTheme.Danger, hovered ? 0.72f : 0.30f) : quiet ? (hovered ? ActiveBorder : UiTheme.BorderSubtle) : Vector4.Zero;
            var drawPos = down ? at + new Vector2(0, 1f) : at;
            UiTheme.DrawBevelBox(draw, drawPos, drawPos + size, bg, border, UiTheme.ControlRounding, down, shadow: true, hovered: hovered);
            var text = ImGui.CalcTextSize(label);
            draw.AddText(UiTheme.Snap(drawPos + (size - text) * 0.5f), ImGui.GetColorU32(quiet ? UiTheme.Text : danger ? UiTheme.Danger : UiTheme.OnAccent), label);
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
        private static bool DpsHazardPill(string id, string label, Vector2 size) {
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
        private static bool DpsHazardHeader(string label) {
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

        internal void DpsToyButton(Vector2 size) {
            var on = plugin.dpsPropOn;
            if(on ? DpsHazardPill("dpstoy", "测试玩具", size) : DpsPill("dpstoy", "测试玩具", size, DpsPinkLit, true)) plugin.dpsPropOn = !on;
            Tip(on ? "收起测试玩具" : "仅在你的屏幕上显示，可用于测试部位、速度和偏移。");
        }

        internal bool DpsToySection() {
            if(!plugin.dpsPropOn || !DpsHazardHeader("测试玩具###dpstoysettings")) return false;
            return plugin.optionsWindow.DpsToySettings(plugin.mainConfig);
        }

        private static readonly string[] ShortRoles = { "给予", "接受" };
        private static readonly string[] FullRoles = { "给予（攻）", "接受（受）" };

        private bool DpsRoleSwitch(float width, bool mainTab = false) {
            var config = plugin.config;
            var labels = mainTab && width >= 2f * ImGui.CalcTextSize(FullRoles[0]).X + 24f * Scale ? FullRoles : ShortRoles;
            var idx = config.CompactBottom ? 1 : 0;
            if(!UiTheme.Segments(mainTab ? "tab_dps_role" : "dpswin_role", labels, ref idx, width)) return false;
            config.CompactBottom = idx == 1;
            return true;
        }

        /// <summary>The dropdowns' bars in the DPS windows: sleek rounded violet bars.</summary>
        internal static void DpsHeaderStyle(bool push) {
            if(push) {
                ImGui.PushStyleColor(ImGuiCol.Header, UiTheme.Header);
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, UiTheme.HeaderHovered);
                ImGui.PushStyleColor(ImGuiCol.HeaderActive, UiTheme.AccentSoft);
                ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 6 * UiScale);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8 * UiScale, 4 * UiScale));
                ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 4 * UiScale));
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
            var rows = new List<(string Who, Vector4 Edge, int Which, Action<int>? Switch, string? Rate, float? Deep, Action? End, (nint Owner, int Kind)? Slide, string Word)>();
            var rowPicks = new Dictionary<int, (string[] Names, int Current, Action<int> Set)>();
            var rowCogs = new Dictionary<int, Action>();
            var rowModes = new Dictionary<int, (string[] Names, int Current, Action<int> Set)>();   // (a row's modes: where the depth goes - Grab Tits)
            if(SelfActor() is { } me) {
                foreach(var (from, on, which, _) in plugin.dpsNow) {
                    // (GPose: every one posed there - whoever's in it)
                    var posed = Client.IsGPosing;
                    if(!posed && from != me.Address && on != me.Address) continue;
                    // (fingering her: the hand's the one giving, she's taking - the other way round from a shaft)
                    var fingers = DpsHand(which) && plugin.FingeringNow(from, on, which);
                    var giving = fingers ? on == me.Address : from == me.Address;
                    var other = giving ? (fingers ? from : on) : (fingers ? on : from);
                    var who = posed ? (from == on ? $"{plugin.ShownNameOf(from)}，对自己" : DpsHand(which) || plugin.DpsPoseRim(from, on, which) ? $"{plugin.ShownNameOf(on)}  →  {plugin.ShownNameOf(from)}" : $"{plugin.ShownNameOf(from)}  →  {plugin.ShownNameOf(on)}")
                        : from == on ? "你对自己" : giving ? $"你  →  {plugin.ShownNameOf(other)}" : $"{plugin.ShownNameOf(other)}  →  你";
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
                        var moved = false; var licks = false;
                        foreach(var oral in plugin.oralNow) if(oral.From == from && oral.On == on) { moved = true; licks = oral.Lick; break; }
                        if(!moved) licks = plugin.OralLicked(from, on, which);
                        var kind = licks ? Plugin.RateLick : Plugin.RateBob;
                        rows.Add((who, giving ? Amber : DpsPink, which, sw, licks ? "舔穴中" : null, licks ? null : plugin.DpsInsideNow(from, on, which), () => plugin.DpsEnd(f, o, w),
                            moved && plugin.RateSlides(on, kind) ? (on, kind) : null, licks ? "舔舐 " : string.Empty));
                    } else rows.Add((who, giving ? Amber : DpsPink, which, sw, null, plugin.DpsInsideNow(from, on, which), () => plugin.DpsEnd(f, o, w), null, string.Empty));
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
            // (Grab Tits: your hands on them - what they do, picked where the depth would be)
            if(plugin.GrabbingTits) {
                rowModes[rows.Count] = (Plugin.GrabTitsModeNames, plugin.config.GrabTitsMode, to => { plugin.SetGrabTitsMode(to); });
                rows.Add((plugin.GrabTitsWho, Amber, -1, null, null, null, () => plugin.ToggleGrabTits(), null, "抓胸"));
            }
            // (the toy remote: yours on someone's toys, a pair's on yours - RemoteToy.cs)
            foreach(var (remoteLabel, remoteStop) in plugin.RemoteToyRows()) rows.Add((remoteLabel, DpsPink, -1, null, null, null, remoteStop, null, "玩具遥控"));
            // (GPose: the other things posed there - one carried, a leash, a balloon: ended here too)
            if(Client.IsGPosing) {
                foreach(var carry in plugin.sceneCarries.ToArray()) {
                    var (c, d, sc) = (carry.Carrier, carry.One.Target, carry);
                    rowPicks[rows.Count] = (CarryOrderNames, Math.Max(Array.IndexOf(CarryData.Order, sc.One.Kind), 0), to => sc.One.Kind = CarryData.Order[to]);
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
            if(rows.Count > 0 && Client.IsGPosing) {
                // (in GPose, no give / receive line: Stop all at the top right instead)
                var stopSize = new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetTextLineHeight() + 4 * Scale);
                var topAt = ImGui.GetCursorScreenPos();
                ImGui.SetCursorScreenPos(new Vector2(left + width - stopSize.X, topAt.Y));
                if(DpsPill("dpsstopall", "全部停止", stopSize, Stop)) { plugin.DpsStopAll(); plugin.dpsPropOn = false; }
                Tip("结束所有与你有关的进行中项目——你的，以及别人在你身上的。");
                ImGui.SetCursorScreenPos(new Vector2(left, topAt.Y + stopSize.Y + 4 * Scale));
            }
            for(var i = 0; i < rows.Count; i++) {
                var (who, edge, which, sw, rate, deep, end, slide, word) = rows[i];
                var at = ImGui.GetCursorScreenPos();
                var height = ImGui.GetFrameHeight() + 6 * Scale;
                draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBg), 8 * Scale);
                draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(edge), 8 * Scale, ImDrawFlags.RoundCornersLeft);
                draw.AddRect(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBorder), 8 * Scale, ImDrawFlags.None, 1f);
                var textY = at.Y + (height - ImGui.GetTextLineHeight()) / 2;
                var x = at.X + 10 * Scale;
                // (who into whom)
                var spotLabel = which < 0 ? word : DpsWindowSpots[Math.Clamp(which, 0, DpsWindowSpots.Length - 1)];
                var spotWidth = ImGui.CalcTextSize("右手").X + ImGui.GetFrameHeight() + 28 * Scale;
                var metricWidth = rate != null ? ImGui.CalcTextSize(rate).X + 24 * Scale : deep != null ? ImGui.CalcTextSize("000.0 厘米").X : 0f;
                var whoRoom = width - spotWidth - metricWidth - 74 * Scale;
                var whoWidth = MathF.Min(ImGui.CalcTextSize(who).X, Math.Clamp(whoRoom, 1f, width * 0.38f));
                ImGui.PushClipRect(new Vector2(x, at.Y), new Vector2(x + whoWidth, at.Y + height), true);
                draw.AddText(new Vector2(x, textY), ImGui.GetColorU32(White), who);
                ImGui.PopClipRect();
                x += whoWidth + 12 * Scale;
                // (the spot: switchable - one you started - or just its name)
                ImGui.SetCursorScreenPos(new Vector2(x, at.Y + (height - ImGui.GetFrameHeight()) / 2));
                if(sw is { } doSwitch) {
                    var current = which;
                    if(DpsSpotCombo($"##dpsnowspot{i}", ref current, spotWidth) && current != which) doSwitch(current);
                    Tip("立刻换到另一个部位——按现在的状态直接生效");
                } else if(rowPicks.TryGetValue(i, out var pick)) {
                    spotWidth = 0;
                    foreach(var name in pick.Names) spotWidth = MathF.Max(spotWidth, ImGui.CalcTextSize(name).X);
                    spotWidth = MathF.Min(spotWidth + ImGui.GetFrameHeight() + 28 * Scale, at.X + width - x - 110 * Scale);
                    var current = pick.Current;
                    if(UiTheme.Combo($"##dpsnowpick{i}", ref current, pick.Names, spotWidth) && current != pick.Current) pick.Set(current);
                } else {
                    var chipText = which < 0 ? word : DpsWindowSpots[Math.Clamp(which, 0, DpsWindowSpots.Length - 1)];
                    var chip = new Vector2(ImGui.CalcTextSize(chipText).X + 24 * Scale, ImGui.GetFrameHeight());
                    var chipAt = ImGui.GetCursorScreenPos();
                    draw.AddRectFilled(chipAt, chipAt + chip, ImGui.GetColorU32(TileBg), chip.Y / 2);
                    draw.AddRect(chipAt, chipAt + chip, ImGui.GetColorU32(CardBorder), chip.Y / 2, ImDrawFlags.None, 1f);
                    draw.AddText(chipAt + new Vector2(12 * Scale, (chip.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(Soft), chipText);
                    spotWidth = chip.X;
                }
                x += spotWidth + 14 * Scale;
                // (the cog: this one's own settings - a carry's, a leash's)
                if(rowCogs.TryGetValue(i, out var cogBody)) {
                    var cog = 20 * Scale;
                    var cogAt = new Vector2(x - 6 * Scale, at.Y + (height - cog) / 2);
                    ImGui.SetCursorScreenPos(cogAt);
                    var cogId = $"{word}|{who}";
                    if(ImGui.InvisibleButton($"##dpsnowcog{cogId}", new Vector2(cog, cog))) UiTheme.OpenPopup($"##dpsnowcogpop{cogId}");
                    if(ImGui.IsItemHovered()) draw.AddCircleFilled(cogAt + new Vector2(cog / 2, cog / 2), cog / 2, ImGui.GetColorU32(TileHover), 20);
                    IconText(draw, cogAt + new Vector2(cog / 2, cog / 2), FontAwesomeIcon.Cog, ImGui.IsItemHovered() ? White : Muted, 0.8f);
                    Tip("此项的单独设置");
                    if(UiTheme.BeginPopup($"##dpsnowcogpop{cogId}", 260 * Scale)) { cogBody(); UiTheme.EndPopup(); }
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
                    var current = modes.Current;
                    if(UiTheme.Combo($"##dpsnowmode{i}", ref current, modes.Names, comboWidth) && current != modes.Current) modes.Set(current);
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
                        if(ImGui.IsItemHovered() && ImGui.GetIO().MouseWheel != 0) { plugin.config.GrabTitsSpeed = Math.Clamp(MathF.Round((speed + ImGui.GetIO().MouseWheel * 5f) / 5f) * 5f / 100f, 0.25f, 3f); plugin.Save(); }
                        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { plugin.config.GrabTitsSpeed = 1f; plugin.Save(); }
                        ImGui.PopStyleVar(2);
                        Tip("手部动作速度——右键：恢复 100%");
                    }
                } else if(slide is { } sliding && metricRight - x > 44 * Scale) {
                    // (its speed, set right here - by you or the one it's with: both see it)
                    var right = metricRight;
                    var sliderLeft = x;
                    float sliderWidth;
                    if(deep is { } bobbed) {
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
                        }
                    } else {
                        sliderWidth = MathF.Min(right - x, 170 * Scale);
                        sliderLeft = right - sliderWidth;
                        if(DpsHand(which) && sliderLeft - x > 18 * Scale) IconText(draw, new Vector2(sliderLeft - 12 * Scale, at.Y + height / 2), FontAwesomeIcon.HandPaper, Muted, 0.75f);
                    }
                    var (least, most) = Plugin.RateRange[sliding.Kind];
                    var shown = plugin.RateShown(sliding.Owner, sliding.Kind);
                    var value = float.IsFinite(shown) ? Math.Clamp(shown, least, most) : least;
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
                        var barStart = UiTheme.CurrentDark ? UiTheme.Accent : Coral;
                        draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barRight, barY + 6 * Scale), ImGui.GetColorU32(TileBg), 3 * Scale);
                        if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + (barRight - barLeft) * share, barY + 6 * Scale),
                            ImGui.GetColorU32(barStart), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(barStart));
                        draw.AddRect(new Vector2(barLeft, barY), new Vector2(barRight, barY + 6 * Scale), ImGui.GetColorU32(CardBorder), 3 * Scale, ImDrawFlags.None, 1f);
                    }
                }
                ImGui.SetCursorScreenPos(new Vector2(left, at.Y + height + 3 * Scale));
            }
            if(rows.Count > 0) ImGui.Dummy(new Vector2(1, 4 * Scale));

            // ---------------------------------------------------------------- START
            if(!Client.IsGPosing) {
                var segAt = ImGui.GetCursorScreenPos();
                var stopSize = new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetTextLineHeight() + 4 * Scale);
                var toysSize = new Vector2(ImGui.CalcTextSize("玩具").X + 24 * Scale, ImGui.GetFrameHeight());
                var alignWidth = ImGui.CalcTextSize("自动对齐").X + 44 * Scale;
                var roleRoom = width - alignWidth - toysSize.X - 16 * Scale - (rows.Count > 0 ? stopSize.X + 14 * Scale : 0f);
                var wrap = roleRoom < 2f * ImGui.CalcTextSize(ShortRoles[0]).X + 24f * Scale;
                var switchW = wrap ? width : MathF.Min(196f * Scale, roleRoom);
                changed |= DpsRoleSwitch(switchW);
                var bottom = config.CompactBottom;
                var rowY = wrap ? ImGui.GetCursorScreenPos().Y : segAt.Y;
                var rowH = MathF.Max(MathF.Max(ImGui.GetItemRectSize().Y, stopSize.Y), toysSize.Y);
                var toysAt = new Vector2(wrap ? left : segAt.X + switchW + 8 * Scale, rowY + (rowH - toysSize.Y) / 2);
                ImGui.SetCursorScreenPos(toysAt);
                var toysLit = plugin.toyboxWindow?.PanelActive == true || plugin.HoldingToys;
                if(DpsPill("dpstoybox", "玩具", toysSize, DpsPinkLit, !toysLit)) plugin.toyboxWindow?.TogglePanel(UiPanelState.ButtonCenter);
                Tip("可拿在左手或右手的互动玩具");
                changed |= DpsSwitch("dpsautoalign", "自动对齐", ref config.AutoAlign, new Vector2(left + width, rowY + (rowH - 18 * Scale) / 2));
                Tip("开始前先与对方对齐——SimpleHeels 会移动你，动画也会与对方同步。");
                if(rows.Count > 0) {
                    var stopX = MathF.Max(toysAt.X + toysSize.X + 6 * Scale, left + width - alignWidth - 14 * Scale - stopSize.X);
                    ImGui.SetCursorScreenPos(new Vector2(stopX, rowY + (rowH - stopSize.Y) / 2));
                    if(DpsPill("dpsstopall", "全部停止", stopSize, Stop)) { plugin.DpsStopAll(); plugin.dpsPropOn = false; }
                    Tip("结束所有与你有关的进行中项目——你的，以及别人在你身上的。");
                }
                ImGui.SetCursorScreenPos(new Vector2(left, rowY + rowH + gap));
                DrawDpsSpots(width, ImGui.GetFrameHeight() + 8 * Scale, bottom);
                ImGui.SetCursorScreenPos(new Vector2(left, ImGui.GetCursorScreenPos().Y + 3 * Scale));
                // (how fast you and your partner go - right-click: back to 100%)
                changed |= DpsSpeedAndHeart(width);
                DrawCumGroup(width);
                ImGui.SetCursorScreenPos(new Vector2(left, ImGui.GetCursorScreenPos().Y + 3 * Scale));
            } else {
                DpsSectionLabel("GPOSE");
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
                // (at the bar's right: whether a DPS or Grab Tits starting brings this window up)
                changed |= DpsSwitch("dpsautoopen", "自动打开", ref config.DpsAutoOpen, new Vector2(left + width, barAt.Y + (barHeight - 18 * Scale) / 2));
                Tip("DPS 或抓胸开始时自动打开此窗口");
                // (between the two: everyone in a DPS around you started over together - as /slappy sync)
                {
                    var syncLabel = "同步动画";
                    var syncW = ImGui.CalcTextSize(syncLabel).X + 34 * Scale;
                    var from = barAt.X + barWidth + 8 * Scale;
                    var to = left + width - 36 * Scale - ImGui.CalcTextSize("自动打开").X - 16 * Scale;
                    if(to - from >= barHeight) {
                        var compact = to - from < syncW;
                        var w = compact ? barHeight : syncW;
                        ImGui.SetCursorScreenPos(new Vector2(from + (to - from - w) * 0.5f, barAt.Y));
                        if(UiTheme.SoftButton("dpswin_syncanims", compact ? string.Empty : syncLabel, FontAwesomeIcon.Sync, w, barHeight))
                            plugin.AnimSyncCommand();
                        Tip("让附近所有参与 DPS 的角色同时从头播放动画，仅影响你的画面。");
                    }
                }
                ImGui.SetCursorScreenPos(new Vector2(left, barAt.Y + barHeight + 4 * Scale));
                if(!open) return changed;
                if(Client.IsGPosing) plugin.FollowGposeTarget();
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
                    var presetWidth = width - saveWidth - ImGui.GetStyle().ItemSpacing.X;
                    var wrap = presetWidth - rightWidth - gap * 2 < 90 * Scale;
                    if(!wrap) presetWidth -= rightWidth + gap * 2;
                    changed |= plugin.DpsPresetsBar(Scale, MathF.Max(1, presetWidth / Scale), false);
                    DpsComboStyle(false);
                    var presetEnd = ImGui.GetCursorScreenPos();
                    if(wrap) rowAt.Y = presetEnd.Y + gap;
                    ImGui.SetCursorScreenPos(new Vector2(left + width - setupSize.X, rowAt.Y));
                    if(DpsPill("dpssetup", setupLabel, setupSize, TileBg, true)) plugin.dpsConfigWindow.TogglePanel(UiPanelState.ButtonCenter);
                    Tip("你的部位在哪里、如何进入");
                    ImGui.SetCursorScreenPos(new Vector2(left + width - rightWidth, rowAt.Y));
                    DpsToyButton(toySize);
                    ImGui.SetCursorScreenPos(new Vector2(left, MathF.Max(presetEnd.Y, rowAt.Y + pillHeight + 4 * Scale)));
                }
                // (GPose: whose settings the dropdowns below show - yours, or an actor's own)
                plugin.DrawGposeProfilePicker(Scale);
                // (the sections: thin dropdowns, each lit while in use - scrolling in whatever height the window has left)
                var rest = MathF.Max(ImGui.GetContentRegionAvail().Y, 60 * Scale);
                var sectionsTop = ImGui.GetCursorPosY();
                if(UiTheme.BeginScrollArea("##dpssections", new Vector2(width, rest), out var secW)) {
                    DpsHeaderStyle(true);
                    ImGui.PushItemWidth(MathF.Min(200 * Scale, secW - 120 * Scale));
                    // (the test toy out: its settings a dropdown of their own, lit - first)
                    changed |= DpsToySection();
                    changed |= plugin.DrawDpsSettingsFor(c => plugin.optionsWindow.DpsSections(c));
                    ImGui.PopItemWidth();
                    DpsHeaderStyle(false);
                    dpsWantHeight = sectionsTop + ImGui.GetCursorPosY();   // (all of what's open in there, whole)
                }
                UiTheme.EndScrollArea();
            }
            return changed;
        }

        private int capturingSoFar;

    }
}
