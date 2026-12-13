using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed partial class SettingsWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;

        public SettingsWindow(Plugin plugin) : base($"Slappy & Grabby {BuildVersion}###GrabbySlappy") {
            this.plugin = plugin;
            ConfigureSize();
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: !mini); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        internal static Vector4 White => UiTheme.Text;
        internal static Vector4 Coral => UiTheme.Violet;
        internal static Vector4 CoralLit => UiTheme.Accent;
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
        internal static Vector4 TileHover => UiTheme.TileHoverFor(UiTheme.CurrentDark);
        internal static Vector4 CardBorder => UiTheme.BorderFor(UiTheme.CurrentDark);
        internal static Vector4 ActiveBorder => UiTheme.BorderActiveFor(UiTheme.CurrentDark);
        internal static Vector4 Stop => UiTheme.Danger;
        internal static Vector4 StopHover => UiTheme.DangerHover;

        private int keysDrawnFrame = -1;
        internal bool CaptureVisible => keysDrawnFrame >= ImGui.GetFrameCount() - 1;

        public override void OnOpen() {
            if(!plugin.config.IntroSeen) plugin.introWindow.IsOpen = true;
        }

        private void DrawInteractTab(float width) {
            DrawActivity(width);
            // ---- Together actions
            var together = new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
                ("hold", FontAwesomeIcon.HandHoldingHeart, "牵手", plugin.AnyHandHeld(), plugin.HoldCommand, "牵起目标的手（5 米内）——再按一次：松手。没有目标时：松开所有人。（/slappy hold）"),
                ("carry", FontAwesomeIcon.PeopleCarry, "抱起", plugin.carries.Count > 0, () => plugin.CarryCommand(), "抱起目标（站在对方旁边）——配对玩家会先征求同意，也可以是 NPC，最多同时抱四个。\n对着已抱着的人使用：放下。没有目标时：打开你抱着谁的列表。（/slappy carry）"),
                ("kiss", FontAwesomeIcon.Kiss, "亲吻目标", plugin.kissTimedOn != 0, plugin.KissTargetCommand, "与身旁的目标轻轻一吻——配对玩家会先征求同意，除非对方始终允许你。（/slappy kiss target）"),
                ("hug", FontAwesomeIcon.Heart, "拥抱", plugin.hugOn != 0, plugin.HugCommand, "从你站的位置伸臂抱住目标——再按一次：松开。（/slappy hug）"),
                ("leash", FontAwesomeIcon.Link, "牵引绳", plugin.leashLines.Count > 0 || plugin.leashCarry, () => plugin.LeashCommand(null), "选一条牵引绳拿在手里，然后按住 Ctrl 或 Alt 点击近处的人把它扣上。（/slappy leash）"),
            };
            DrawActions(width, "同行", together, true);

            // ---- Fun actions
            var fun = new (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] {
                ("fight", FontAwesomeIcon.FistRaised, "打斗", plugin.fightOn, () => plugin.FightCommand(string.Empty), "与目标打一场——或打开打斗菜单。（/slappy fight）"),
                ("phone", FontAwesomeIcon.MobileAlt, "手机", plugin.phoneUp, plugin.PhoneCommand, "手里拿一台手机——自拍、后置摄像头，或看自己拿着它。完成度很低！（/slappy phone）"),
                ("dangle", FontAwesomeIcon.Feather, "布娃娃", (plugin.config.DangleParts & LooseAll) != 0, plugin.dangleWindow.Toggle, "选择哪些肢体松垂。（/slappy dangle）"),
            };
            DrawActions(width, "娱乐", fun, false);
        }

        private bool DrawDpsTab(float width) {
            var config = plugin.config;
            var changed = false;
            var s = Scale;

            BeginCard(Amber);
            {
                var inner = width - CardInset * 2;
                var gap = 6f * s;
                var rowLeft = ImGui.GetCursorScreenPos().X;
                var rowTop = ImGui.GetCursorScreenPos();

                // Role switch + quick buttons to full DPS window & hole config
                var btnH = ImGui.GetFrameHeight() + 2f * s;
                var openBtnW = ImGui.CalcTextSize("完整 DPS 窗口").X + 22f * s;
                var cfgBtnW = ImGui.CalcTextSize("部位设置").X + 20f * s;
                var switchMax = MathF.Max(140f * s, inner - openBtnW - cfgBtnW - gap * 2f);
                var wrapButtons = inner < 380f * s;

                changed |= DpsRoleSwitch(wrapButtons ? inner : switchMax, out _);
                var bottom = config.CompactBottom;
                var afterSwitch = ImGui.GetCursorScreenPos();

                if(wrapButtons) {
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft, afterSwitch.Y + gap));
                    var halfBtn = (inner - gap) * 0.5f;
                    if(DpsPill("open_dps_win", "完整 DPS 窗口", new Vector2(halfBtn, btnH), UiTheme.Accent)) plugin.dpsWindow.Toggle();
                    Tip("打开完整 DPS 窗口——正在进行的、测试玩具、晃动、音效、叫声与预设");
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft + halfBtn + gap, afterSwitch.Y + gap));
                    if(DpsPill("open_dps_cfg", "部位设置", new Vector2(halfBtn, btnH), TileBg, quiet: true)) plugin.dpsConfigWindow.Toggle();
                    Tip("打开部位位置与深度设置");
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft, afterSwitch.Y + gap + btnH + gap * 1.4f));
                } else {
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft + inner - openBtnW - cfgBtnW - gap, rowTop.Y));
                    if(DpsPill("open_dps_win", "完整 DPS 窗口", new Vector2(openBtnW, btnH), UiTheme.Accent)) plugin.dpsWindow.Toggle();
                    Tip("打开完整 DPS 窗口——正在进行的、测试玩具、晃动、音效、叫声与预设");
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft + inner - cfgBtnW, rowTop.Y));
                    if(DpsPill("open_dps_cfg", "部位设置", new Vector2(cfgBtnW, btnH), TileBg, quiet: true)) plugin.dpsConfigWindow.Toggle();
                    Tip("打开部位位置与深度设置");
                    ImGui.SetCursorScreenPos(new Vector2(rowLeft, afterSwitch.Y + gap * 1.4f));
                }

                // 5 spot tiles (responsive grid)
                var least = 76f * s;
                var across = Math.Clamp((int)MathF.Floor((inner + gap) / (least + gap)), 1, 5);
                var tileW = (inner - gap * (across - 1)) / across;
                var tileH = 40f * s;
                var spotsAt = ImGui.GetCursorScreenPos();
                for(var which = 0; which < 5; which++) {
                    ImGui.SetCursorScreenPos(spotsAt + new Vector2(which % across * (tileW + gap), which / across * (tileH + gap)));
                    var lit = bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which);
                    if(TextTile($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], tileW, tileH, lit, bottom ? DpsPinkLit : AmberLit)) plugin.DpsCommand(which, bottom);
                    Tip(bottom ? $"/slappy bot：目标的插入你的{DpsNames[which]}（右键可复制命令）" : $"/slappy top：你的插入目标的{DpsNames[which]}（右键可复制命令）");
                    BindPopup($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                var rows = (5 + across - 1) / across;
                ImGui.SetCursorScreenPos(new Vector2(rowLeft, spotsAt.Y + rows * tileH + (rows - 1) * gap + 6f * s));
                // DPS speed slider right inside the DPS tab (right-click: 100%)
                var speedW = MathF.Max(80f * s, inner - ImGui.CalcTextSize("速度").X - ImGui.GetStyle().ItemInnerSpacing.X);
                ImGui.SetNextItemWidth(speedW);
                var speedPct = (int)MathF.Round(Math.Clamp(config.DpsSpeed, 0f, 2f) * 100f);
                if(ImGui.SliderInt("速度##tabdpsspeed", ref speedPct, 0, 200, "%d%%")) { config.DpsSpeed = Math.Clamp(speedPct / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.DpsSpeed = 1f; changed = true; }
                Tip("你和搭档的动作速度（右键恢复 100%）");
                ImGui.Dummy(new Vector2(1, 2f * s));
            }
            EndCard(width);

            // Live DPS entries summary right inside the tab
            if(SelfActor() is { } me) {
                var activeList = new List<(nint From, nint On, int Which)>();
                foreach(var (from, on, which, _) in plugin.dpsNow)
                    if(from == me.Address || on == me.Address) activeList.Add((from, on, which));
                if(activeList.Count > 0) {
                    BeginCard(DpsPink);
                    CardTitle("进行中的 DPS", DpsPink);
                    nowRight = CardInsetLeft + width - CardInset * 2;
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
                    EndCard(width);
                }
            }
            return changed;
        }

        /// <summary>STOP ALL: everything lets go - DPS, the phone, dangling limbs (not the penis), a fight too.</summary>
        private void StopAll() {
            plugin.LetGoOfEverything("settings button");
            if(plugin.hugOn != 0) plugin.HugRelease();
            if(plugin.phoneUp) plugin.PutPhoneAway();
            // (the limbs stop hanging loose - the penis's dangle stays as it's set)
            if((plugin.config.DangleParts & LooseAll & ~LoosePenis) != 0) { plugin.config.DangleParts &= LoosePenis; plugin.Save(); }
            if(plugin.fightOn) plugin.FightCommand("leave");
            Say("[Slappy & Grabby] 已全部停止。");
        }

        // ---------------------------------------------------------------- right-click: the button's key and command

        private static int TileKey(string id) => id switch { "hold" => 5, "carry" => 13, "kiss" => 15, "hug" => 16, "leash" => 14, _ => 0 };
        private static string TileCommand(string id) => id switch {
            "hold" => "/slappy hold", "carry" => "/slappy carry", "kiss" => "/slappy kiss target", "hug" => "/slappy hug",
            "leash" => "/slappy leash", "fight" => "/slappy fight", "phone" => "/slappy phone", "dangle" => "/slappy dangle", _ => string.Empty,
        };
        private static string DpsCommandText(int which, bool bottom) =>
            $"/slappy {(bottom ? "bot" : "top")} {(which switch { 0 => "pussy", 1 => "butthole", 2 => "mouth", DpsLeftHand => "lhand", _ => "rhand" })}";

        /// <summary>The button just drawn, right-clicked: its keybind (set it there) and its command.</summary>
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
            ImGui.EndPopup();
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
                ImGui.PushFont(Dalamud.Interface.UiBuilder.IconFont);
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
            var bottom = ImGui.GetCursorScreenPos().Y + CardInset * 0.4f;
            draw.ChannelsSetCurrent(0);
            var rounding = 10 * Scale;
            draw.AddRectFilled(cardTop, new Vector2(cardTop.X + width, bottom), ImGui.GetColorU32(CardBg), rounding);
            draw.AddRectFilled(cardTop, new Vector2(cardTop.X + 3 * Scale, bottom), ImGui.GetColorU32(cardAccent), rounding, ImDrawFlags.RoundCornersLeft);
            draw.AddRect(cardTop, new Vector2(cardTop.X + width, bottom), ImGui.GetColorU32(CardBorder), rounding, ImDrawFlags.None, 1f);
            draw.ChannelsMerge();
            ImGui.SetCursorScreenPos(new Vector2(cardTop.X, bottom + 8 * Scale));
        }

        private static void CardTitle(string title, Vector4 colour) {
            var at = ImGui.GetCursorScreenPos();
            var label = title.ToUpperInvariant();
            ImGui.GetWindowDrawList().AddText(at, ImGui.GetColorU32(colour), label);
            ImGui.Dummy(new Vector2(ImGui.CalcTextSize(label).X, ImGui.GetTextLineHeight() + 4 * Scale));
        }

        /// <summary>A tile with just its name.</summary>
        internal static bool TextTile(string id, string label, float width, float height, bool lit, Vector4 litColour) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##ttile" + id, new Vector2(width, height));
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            UiTheme.Shadow(at, new Vector2(width, height), 8 * Scale, ImGui.IsItemActive(), hovered);
            var bg = lit ? (hovered ? litColour * new Vector4(1.15f, 1.15f, 1.15f, 1f) : litColour) : hovered ? TileHover : TileBg;
            if(ImGui.IsItemActive()) bg *= new Vector4(0.85f, 0.85f, 0.85f, 1f);
            draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(bg), 8 * Scale);
            draw.AddRect(at, at + new Vector2(width, height), ImGui.GetColorU32(lit || hovered ? ActiveBorder : CardBorder), 8 * Scale, ImDrawFlags.None, 1f);
            var size = ImGui.CalcTextSize(label);
            draw.AddText(at + (new Vector2(width, height) - size) / 2, ImGui.GetColorU32(lit ? UiTheme.OnAccent : Soft), label);
            return pressed;
        }

        /// <summary>A round button with an icon in it.</summary>
        internal static bool RoundIcon(string id, FontAwesomeIcon icon, float size) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##round" + id, new Vector2(size, size));
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = hovered ? TileHover : TileBg;
            var centre = at + new Vector2(size / 2, size / 2);
            draw.AddCircleFilled(centre, size / 2, ImGui.GetColorU32(bg), 24);
            draw.AddCircle(centre, size / 2, ImGui.GetColorU32(hovered ? ActiveBorder : CardBorder), 24, 1f);
            IconText(draw, centre, icon, hovered ? White : Soft, 0.95f);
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

        /// <summary>Text drawn cleanly at native font size to avoid blurry bitmap scaling.</summary>
        internal static void BigText(ImDrawListPtr draw, Vector2 at, string text, Vector4 colour, float scale) =>
            draw.AddText(at, ImGui.GetColorU32(colour), text);

        /// <summary>An icon drawn centred on a point.</summary>
        internal static void IconText(ImDrawListPtr draw, Vector2 centre, FontAwesomeIcon icon, Vector4 colour, float scale) {
            if(UiTheme.GlyphAt(draw, centre, UiTheme.Artwork(icon), colour, scale * 19 * Scale)) return;
            ImGui.PushFont(Dalamud.Interface.UiBuilder.IconFont);
            var text = icon.ToIconString();
            var clamped = Math.Clamp(scale, 0.8f, 1.25f);
            var fontSize = ImGui.GetFontSize() * clamped;
            var size = ImGui.CalcTextSize(text) * clamped;
            draw.AddText(ImGui.GetFont(), fontSize, centre - size / 2, ImGui.GetColorU32(colour), text);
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
                if(hovered) ImGui.SetTooltip(tip);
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
            else config.Key = combo;
            plugin.Save();
        }


        // ---------------------------------------------------------------- the DPS window (DpsWindows.cs draws it with this)
        //
        // Three sections, top to bottom, in the order they're needed: NOW (what's going on with you - each its own row, its
        // spot switchable, how deep / how fast, its own x; Stop all), START (give or receive, then the spots as words -
        // wrapping to the window's width), SETTINGS (presets, the spots' setup, then the dropdowns - scrolling in whatever
        // height's left). Every piece drawn the same way: rounded, the window's own colours, no raw widgets among them.

        private static readonly string[] DpsWindowSpots = { "阴部", "后庭", "口部", "左手", "右手" };
        private static Vector4 DpsPink => UiTheme.Rose;
        private static Vector4 DpsPinkLit => UiTheme.RoseLit;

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
        private static bool DpsSwitch(string id, string label, ref bool value, Vector2 rightEnd) {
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

        /// <summary>A rounded button with words - filled in its colour, or quiet.</summary>
        private static bool DpsPill(string id, string label, Vector2 size, Vector4 fill, bool quiet = false) {
            var at = ImGui.GetCursorScreenPos();
            var pressed = ImGui.InvisibleButton("##" + id, size);
            var hovered = ImGui.IsItemHovered();
            var draw = ImGui.GetWindowDrawList();
            var bg = fill == Stop ? UiTheme.DangerSoft : quiet ? (hovered ? TileHover : TileBg) : hovered ? fill * new Vector4(1.12f, 1.12f, 1.12f, 1f) : fill;
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(bg), size.Y / 2);
            draw.AddRect(at, at + size, ImGui.GetColorU32(hovered || !quiet ? ActiveBorder : CardBorder), size.Y / 2, ImDrawFlags.None, 1f);
            var text = ImGui.CalcTextSize(label);
            draw.AddText(at + (size - text) / 2, ImGui.GetColorU32(quiet ? UiTheme.Text : fill == Stop ? UiTheme.Danger : UiTheme.OnAccent), label);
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
            draw.AddRectFilled(segAt, segAt + new Vector2(totalWidth, segment.Y), ImGui.GetColorU32(UiTheme.CurrentDark ? UiTheme.ChildBg : CardBg), segment.Y / 2);
            draw.AddRect(segAt, segAt + new Vector2(totalWidth, segment.Y), ImGui.GetColorU32(CardBorder), segment.Y / 2, ImDrawFlags.None, 1f);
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
                draw.AddText(at + (size - wordSize) / 2, ImGui.GetColorU32(picked ? UiTheme.OnAccent : Muted), word);
                Tip(side == 0 ? "给予（攻）：你的插入目标的——/slappy top <部位>" : "接受（受）：目标的插入你的——/slappy bot <部位>");
            }
            ImGui.SetCursorScreenPos(segAt + new Vector2(0, segment.Y));
            return changed;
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
        private static void DpsComboStyle(bool push) {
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
            var rows = new List<(string Who, Vector4 Edge, int Which, Action<int>? Switch, string? Rate, float? Deep, Action? End)>();
            if(SelfActor() is { } me) {
                foreach(var (from, on, which, _) in plugin.dpsNow) {
                    if(from != me.Address && on != me.Address) continue;
                    // (fingering her: the hand's the one giving, she's taking - the other way round from a shaft)
                    var fingers = DpsHand(which) && plugin.FingeringNow(from, on, which);
                    var giving = fingers ? on == me.Address : from == me.Address;
                    var other = giving ? (fingers ? from : on) : (fingers ? on : from);
                    var who = from == on ? "你对自己" : giving ? $"你  →  {plugin.NameOf(other)}" : $"{plugin.NameOf(other)}  →  你";
                    Action<int>? sw = plugin.CanSwitchDps(from, on, which) ? hole => plugin.SwitchDps(from, on, which, hole) : null;
                    var (f, o, w) = (from, on, which);
                    if(DpsHand(which)) {
                        var hand = which - DpsLeftHand;
                        var speed = on == me.Address ? (config.HandStrokes is { Length: 2 } strokes ? strokes[hand].Speed : 0f)
                            : plugin.RemoteFor(on)?.Hands[hand] is { Stroking: true } held ? held.StrokeSpeed : 0f;
                        // (fingering her, not stroking: said so)
                        rows.Add((who, giving ? Amber : DpsPink, which, sw, fingers ? (speed > 0 ? $"指交 {speed:0} 次/分" : "指交中") : speed > 0 ? $"{speed:0} 次/分" : "撸动中", null, () => plugin.DpsEnd(f, o, w)));
                    } else rows.Add((who, giving ? Amber : DpsPink, which, sw, null, plugin.DpsInsideNow(from, on, which) ?? 0f, () => plugin.DpsEnd(f, o, w)));
                }
                if(plugin.dpsPropOn && plugin.dpsPropShown is >= 0 and <= 2 and var propAt)
                    rows.Add(("测试玩具  →  你", Teal, propAt, null, null, plugin.dpsPropDeep, () => plugin.dpsPropOn = false));
                else if(plugin.dpsPropOn && plugin.dpsPropShown is >= 3 and <= 5 and var propHands) {
                    // (in your hands: which - their stroke speed)
                    var hand = propHands == 4 ? 1 : 0;
                    var speed = config.HandStrokes is { Length: 2 } toyStrokes && toyStrokes[hand] != null ? toyStrokes[hand].Speed : 0f;
                    rows.Add(("你  →  测试玩具", Teal, propHands == 4 ? DpsRightHand : DpsLeftHand, null, propHands == 5 ? "双手" : $"{speed:0} 次/分", null, () => plugin.dpsPropOn = false));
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
                var (who, edge, which, sw, rate, deep, end) = rows[i];
                var at = ImGui.GetCursorScreenPos();
                var height = ImGui.GetFrameHeight() + 6 * Scale;
                draw.AddRectFilled(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBg), 8 * Scale);
                draw.AddRectFilled(at, at + new Vector2(3 * Scale, height), ImGui.GetColorU32(edge), 8 * Scale, ImDrawFlags.RoundCornersLeft);
                draw.AddRect(at, at + new Vector2(width, height), ImGui.GetColorU32(CardBorder), 8 * Scale, ImDrawFlags.None, 1f);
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
                } else {
                    var chip = new Vector2(ImGui.CalcTextSize(DpsWindowSpots[Math.Clamp(which, 0, 4)]).X + 24 * Scale, ImGui.GetFrameHeight());
                    var chipAt = ImGui.GetCursorScreenPos();
                    draw.AddRectFilled(chipAt, chipAt + chip, ImGui.GetColorU32(TileBg), chip.Y / 2);
                    draw.AddRect(chipAt, chipAt + chip, ImGui.GetColorU32(CardBorder), chip.Y / 2, ImDrawFlags.None, 1f);
                    draw.AddText(chipAt + new Vector2(12 * Scale, (chip.Y - ImGui.GetTextLineHeight()) / 2), ImGui.GetColorU32(Soft), DpsWindowSpots[Math.Clamp(which, 0, 4)]);
                    spotWidth = chip.X;
                }
                x += spotWidth + 14 * Scale;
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
                if(rate != null) {
                    var rateSize = ImGui.CalcTextSize(rate);
                    draw.AddText(new Vector2(metricRight - rateSize.X, textY), ImGui.GetColorU32(Soft), rate);
                    IconText(draw, new Vector2(metricRight - rateSize.X - 14 * Scale, at.Y + height / 2), FontAwesomeIcon.HandPaper, Muted, 0.75f);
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
                // (give or receive on the left - Auto align on the right, the same line)
                var bottom = config.CompactBottom;
                var segAt = ImGui.GetCursorScreenPos();
                changed |= DpsRoleSwitch(width, out var segmentWidth);
                bottom = config.CompactBottom;
                var segment = new Vector2(segmentWidth / 2 - 2 * Scale, ImGui.GetFrameHeight() + 2 * Scale);
                var afterSwitch = ImGui.GetCursorScreenPos();
                changed |= DpsSwitch("dpsautoalign", "自动对齐", ref config.AutoAlign, new Vector2(left + width, segAt.Y + (segment.Y - 18 * Scale) / 2));
                Tip("开始前先与对方对齐——SimpleHeels 会移动你，动画也会与对方同步。");
                if(rows.Count > 0) {
                    // (Stop all: between the switch and Auto align - only while something's going on)
                    var stopSize = new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetTextLineHeight() + 4 * Scale);
                    var alignWidth = ImGui.CalcTextSize("自动对齐").X + 8 * Scale + 36 * Scale;
                    var stopX = MathF.Max(segAt.X + segmentWidth + 8 * Scale, left + width - alignWidth - 14 * Scale - stopSize.X);
                    ImGui.SetCursorScreenPos(new Vector2(stopX, segAt.Y + (segment.Y - stopSize.Y) / 2));
                    if(DpsPill("dpsstopall", "全部停止", stopSize, Stop)) { plugin.DpsStopAll(); plugin.dpsPropOn = false; }
                    Tip("结束所有与你有关的进行中项目——你的，以及别人在你身上的。");
                }
                ImGui.SetCursorScreenPos(afterSwitch);
                ImGui.SetCursorScreenPos(new Vector2(left, segAt.Y + segment.Y + gap));
                // (the spots: words, as many across as fit - the rest wrap)
                var least = 74 * Scale;
                var across = Math.Clamp((int)MathF.Floor((width + gap) / (least + gap)), 1, 5);
                var tile = (width - gap * (across - 1)) / across;
                var tileHeight = ImGui.GetFrameHeight() + 8 * Scale;
                var spotsAt = ImGui.GetCursorScreenPos();
                for(var which = 0; which < 5; which++) {
                    var column = which % across;
                    var row = which / across;
                    ImGui.SetCursorScreenPos(spotsAt + new Vector2(column * (tile + gap), row * (tileHeight + gap)));
                    var lit = bottom ? plugin.ReceivingIn(which) : plugin.GivingIn(which);
                    if(TextTile($"dpsgo{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], tile, tileHeight, lit, bottom ? DpsPinkLit : AmberLit)) plugin.DpsCommand(which, bottom);
                    BindPopup($"{(bottom ? "r" : "g")}{which}", DpsWindowSpots[which], 0, DpsCommandText(which, bottom));
                }
                var spotRows = (5 + across - 1) / across;
                ImGui.SetCursorScreenPos(new Vector2(left, spotsAt.Y + spotRows * (tileHeight + gap) + 3 * Scale));
                // (how fast you and your partner go - right-click: back to 100%)
                ImGui.SetNextItemWidth(MathF.Max(80 * Scale, width - ImGui.CalcTextSize("速度").X - ImGui.GetStyle().ItemInnerSpacing.X));
                var speedPercent = (int)MathF.Round(Math.Clamp(config.DpsSpeed, 0f, 2f) * 100f);
                if(ImGui.SliderInt("速度##dpsspeed", ref speedPercent, 0, 200, "%d%%")) { config.DpsSpeed = Math.Clamp(speedPercent / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.DpsSpeed = 1f; changed = true; }
                Tip("你和搭档的动作速度（右键恢复 100%）");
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
                // (at the bar's right: whether a DPS starting brings this window up)
                changed |= DpsSwitch("dpsautoopen", "自动打开", ref config.DpsAutoOpen, new Vector2(left + width, barAt.Y + (barHeight - 18 * Scale) / 2));
                Tip("DPS 开始时自动打开此窗口");
                ImGui.SetCursorScreenPos(new Vector2(left, barAt.Y + barHeight + 4 * Scale));
                if(!open) return changed;   // (folded: just its name)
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
                // (GPose: whose settings the dropdowns below show - yours, or an actor's own)
                plugin.DrawGposeProfilePicker(Scale);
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
