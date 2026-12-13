using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed partial class OptionsWindow {
        private enum Page { General, Keys, Grab, Consent, Clothing, Dps, Walk, Sound, Toys }

        private static readonly (string Group, (Page Page, string Label, FontAwesomeIcon Icon)[] Items)[] NavGroups = {
            ("基础", new[] {
                (Page.General, "通用", FontAwesomeIcon.SlidersH),
                (Page.Keys, "按键", FontAwesomeIcon.Keyboard),
                (Page.Consent, "授权", FontAwesomeIcon.ShieldAlt),
            }),
            ("互动", new[] {
                (Page.Grab, "抓取", FontAwesomeIcon.HandPaper),
                (Page.Clothing, "脱衣", FontAwesomeIcon.Tshirt),
                (Page.Walk, "行走", FontAwesomeIcon.Walking),
            }),
            ("进阶", new[] {
                (Page.Dps, "DPS 18+", FontAwesomeIcon.Fire),
                (Page.Sound, "音效", FontAwesomeIcon.VolumeUp),
                (Page.Toys, "玩具", FontAwesomeIcon.Plug),
            }),
        };

        private static float Scale => UiTheme.Scale;
        private Page page;
        private bool folded, resizePending;
        private Vector2 openSize = new(584, 492);
        internal bool collapseSpots = true;

        public OptionsWindow(Plugin plugin) : base("Slappy & Grabby - 设置###GrabbySlappyOptions",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
            Size = openSize;
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(468, 380), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() => themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true);
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }
        public override void OnOpen() => collapseSpots = true;
        public void ShowDps() => Show(Page.Dps);
        public void ShowGeneral() => Show(Page.General);
        public void ShowKeys() => Show(Page.Keys);

        private void Show(Page target) {
            page = target;
            if(folded) Fold();
            IsOpen = true;
        }

        private void Fold() {
            UiTheme.CancelTooltip();
            if(!folded) openSize = ImGui.GetWindowSize() / Scale;
            folded = !folded;
            resizePending = true;
        }

        public override void OnClose() { UiTheme.CancelTooltip(); if(folded) Fold(); }

        public override void PreOpenCheck() {
            if(!IsOpen || !resizePending) return;
            Size = folded ? new Vector2(MathF.Min(openSize.X, 340f), 48f) : openSize;
            SizeCondition = ImGuiCond.Always;
            var fixedBar = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings;
            Flags = folded ? Flags | fixedBar : Flags & ~fixedBar;
            SizeConstraints = folded ? null : new WindowSizeConstraints { MinimumSize = new Vector2(468, 380), MaximumSize = new Vector2(4000, 4000) };
            resizePending = false;
        }

        public override void Draw() {
            var config = plugin.config;
            var s = Scale;
            var barOnly = folded;
            if(!barOnly) SizeCondition = ImGuiCond.FirstUseEver;

            var changed = UiTheme.WindowHeader(config, "设置", () => IsOpen = false, Fold, barOnly);
            if(barOnly) {
                if(changed) plugin.Save();
                return;
            }

            UiTheme.PanelRule();

            var footerH = MathF.Round(34f * s);
            var bodyOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var totalW = MathF.Floor(ImGui.GetContentRegionAvail().X);
            var bodyH = MathF.Max(80f, MathF.Floor(ImGui.GetContentRegionAvail().Y - footerH - MathF.Round(6f * s)));
            var gap = MathF.Round(6f * s);
            var navW = MathF.Round(Math.Clamp(totalW * 0.22f, 112f * s, 128f * s));
            var contentW = MathF.Max(160f, totalW - navW - gap);

            // Left grouped sidebar (DJstudio-style: never squeezes or scales fonts when resizing)
            ImGui.SetCursorScreenPos(bodyOrigin);
            ImGui.PushStyleColor(ImGuiCol.ChildBg, UiTheme.SurfaceBg);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, UiTheme.Snap(new Vector2(6f, 6f) * s));
            if(ImGui.BeginChild("##options_nav", new Vector2(navW, bodyH), false))
                DrawSidebar();
            ImGui.EndChild();
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();

            // Right content area (each page keeps its own scroll offset)
            ImGui.SetCursorScreenPos(bodyOrigin + new Vector2(navW + gap, 0f));
            var contentFlags = page is Page.Dps or Page.Keys or Page.Toys ? ImGuiWindowFlags.HorizontalScrollbar : ImGuiWindowFlags.None;
            ImGui.PushStyleColor(ImGuiCol.ChildBg, UiTheme.SurfaceBg);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, UiTheme.Snap(new Vector2(10f, 8f) * s));
            if(ImGui.BeginChild($"##options_{page}", new Vector2(contentW, bodyH), false, contentFlags)) {
                ImGui.BeginDisabled(page != Page.General && !config.Enabled);
                changed |= page switch {
                    Page.General => General(config),
                    Page.Keys => plugin.settingsWindow.DrawKeys(config),
                    Page.Grab => Grab(config),
                    Page.Consent => Consent(config),
                    Page.Clothing => Undress(config),
                    Page.Dps => DpsPage(config),
                    Page.Walk => Walking(config),
                    Page.Sound => Sound(config),
                    Page.Toys => plugin.DrawToys(),
                    _ => false,
                };
                ImGui.EndDisabled();
            }
            ImGui.EndChild();
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();

            ImGui.SetCursorScreenPos(bodyOrigin + new Vector2(0f, bodyH + MathF.Round(5f * s)));
            Footer(totalW, footerH);
            if(changed) plugin.Save();
        }

        private void DrawSidebar() {
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var itemW = MathF.Floor(ImGui.GetContentRegionAvail().X);
            var itemH = MathF.Round(25f * s);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(MathF.Round(4f * s), MathF.Round(3f * s)));

            for(int g = 0; g < NavGroups.Length; g++) {
                var (groupName, items) = NavGroups[g];
                if(g > 0) {
                    var sep = UiTheme.Snap(ImGui.GetCursorScreenPos()) + new Vector2(0f, MathF.Round(2f * s));
                    draw.AddLine(sep + new Vector2(4f * s, 0f), sep + new Vector2(itemW - 4f * s, 0f), ImGui.GetColorU32(UiTheme.Separator), 1f);
                    ImGui.Dummy(new Vector2(0f, MathF.Round(4f * s)));
                }
                ImGui.TextColored(UiTheme.TextMuted, " " + groupName);

                foreach(var (tab, label, icon) in items) {
                    var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var sz = new Vector2(itemW, itemH);
                    if(ImGui.InvisibleButton($"##optNav_{tab}", sz)) page = tab;
                    var active = page == tab;
                    var hovered = ImGui.IsItemHovered();
                    var down = ImGui.IsItemActive();

                    if(active) {
                        var fill = down ? UiTheme.AccentActive : hovered ? UiTheme.AccentHover : UiTheme.Accent;
                        UiTheme.DrawBevelBox(draw, pos, pos + sz, fill, Vector4.Zero,
                            UiTheme.ControlRounding, down, shadow: true, hovered: hovered);
                    } else if(hovered) {
                        draw.AddRectFilled(pos, pos + sz, ImGui.GetColorU32(UiTheme.TileHover), UiTheme.ControlRounding);
                    }

                    var ink = active ? UiTheme.OnAccent : hovered ? UiTheme.Text : UiTheme.TextSoft;
                    var midY = MathF.Floor(pos.Y + itemH * 0.5f);
                    UiTheme.DrawIcon(draw, icon, new Vector2(pos.X + MathF.Round(14f * s), midY), active ? UiTheme.OnAccent : hovered ? UiTheme.Highlight : UiTheme.TextMuted);
                    UiTheme.Label(draw, new Vector2(pos.X + MathF.Round(27f * s), midY), MathF.Max(10f, itemW - MathF.Round(30f * s)), label, ink);
                }
            }
            ImGui.PopStyleVar();
        }

        private void Footer(float width, float height) {
            var s = Scale;
            var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var midY = MathF.Floor(pos.Y + height * 0.5f);
            UiTheme.DrawIcon(draw, FontAwesomeIcon.CheckCircle, new Vector2(pos.X + MathF.Round(8f * s), midY), UiTheme.Success);
            draw.AddText(new Vector2(pos.X + MathF.Round(21f * s), MathF.Floor(midY - ImGui.GetTextLineHeight() * 0.5f)),
                ImGui.GetColorU32(UiTheme.TextMuted), "更改自动保存");

            var helpH = MathF.Round(26f * s);
            var helpW = MathF.Round(MathF.Max(92f * s, ImGui.CalcTextSize("使用引导").X + 36f * s));
            ImGui.SetCursorScreenPos(new Vector2(pos.X + width - helpW, MathF.Floor(midY - helpH * 0.5f)));
            if(UiTheme.SoftButton("optionsGuide", "使用引导", FontAwesomeIcon.QuestionCircle, helpW, helpH))
                plugin.introWindow.IsOpen = true;
            UiTheme.Hint("重新打开新手使用引导");

            ImGui.SetCursorScreenPos(pos);
            ImGui.Dummy(new Vector2(width, height));
        }

        private static void Rule() {
            var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
            ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(MathF.Floor(UiTheme.InnerAvailWidth), 0f), ImGui.GetColorU32(UiTheme.Separator), 1f);
            ImGui.Dummy(new Vector2(0f, 1f));
        }

        private static void Title(string title, string? hint = null) {
            var width = UiTheme.InnerAvailWidth;
            ImGui.Spacing();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(title);
            if(hint == null) return;
            var offset = width - ImGui.CalcTextSize(hint).X;
            if(offset >= ImGui.CalcTextSize(title).X + 12f * Scale) ImGui.SameLine(ImGui.GetCursorPosX() + offset);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + UiTheme.InnerAvailWidth);
            ImGui.TextColored(UiTheme.TextMuted, hint);
            ImGui.PopTextWrapPos();
        }

        private static void Tip(string text) => UiTheme.Hint(text);

        private static bool General(Settings config) {
            var dark = config.PurpleTheme;
            var s = Scale;
            var changed = false;

            // Compact clickable theme banner
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var h = MathF.Round(MathF.Max(50f * s, ImGui.GetTextLineHeight() * 2f + 16f * s));
            var draw = ImGui.GetWindowDrawList();
            if(ImGui.InvisibleButton("##themeBanner", new Vector2(width, h))) {
                config.PurpleTheme = !config.PurpleTheme;
                dark = config.PurpleTheme;
                changed = true;
            }
            var hovered = ImGui.IsItemHovered();
            var bannerBg = Vector4.Lerp(UiTheme.CardBg, UiTheme.Accent, hovered ? 0.16f : 0.10f);
            UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, h), bannerBg, hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle,
                UiTheme.CardRounding, ImGui.IsItemActive(), shadow: true, hovered: hovered);
            var midY = MathF.Floor(at.Y + h * 0.5f);
            var line = ImGui.GetTextLineHeight();
            var textRoom = MathF.Max(80f, width - MathF.Round(66f * s));
            UiTheme.Label(draw, new Vector2(at.X + MathF.Round(12f * s), MathF.Floor(midY - line * 0.48f)), textRoom,
                dark ? "当前主题：雾紫（暗色）" : "当前主题：白桃粉（亮色）", UiTheme.Text);
            UiTheme.Label(draw, new Vector2(at.X + MathF.Round(12f * s), MathF.Floor(midY + line * 0.52f)), textRoom,
                $"点击此处或左上角小猫，切换为{(dark ? "白桃粉亮色" : "雾紫暗色")}", UiTheme.Highlight);
            UiTheme.Cat(new Vector2(at.X + width - MathF.Round(28f * s), midY), MathF.Round(30f * s), dark);

            Title("生效范围", "战斗中和 PvP 中始终停用");
            ImGui.BeginDisabled(!config.Enabled);
            using(UiTheme.Card("opt_general_core", dark, 9f)) {
                changed |= UiTheme.SwitchRow("集体动作中启用", ref config.InGpose);
                Tip("在集体动作中也可以抓取和拍打。");
                Rule();
                changed |= UiTheme.SwitchRow("副本中启用", ref config.InDuty);
                Tip("允许在副本的非战斗状态下抓取和拍打。副本或 PvP 中无法被牵着走或拴着走。");
            }
            ImGui.EndDisabled();

            Title("界面与功能");
            using(UiTheme.Card("opt_general_ui", dark, 9f)) {
                var chat = !config.ChatMuted;
                if(UiTheme.SwitchRow("显示聊天提示", ref chat)) { ChatQuiet = config.ChatMuted = !chat; changed = true; }
                Tip("在聊天框显示命令结果和请求等信息。关闭后仍会显示命令列表。");
                Rule();
                changed |= UiTheme.SwitchRow(UiTheme.InnerAvailWidth < 300f * s ? "信息栏显示附近配对人数" : "在服务器信息栏显示附近配对人数", ref config.ServerInfoBar);
                Rule();
                changed |= UiTheme.SwitchRow("动态插入系统（18+）", ref config.DpsOn);
                Tip("关闭后，你不会参与或看到配对玩家的 DPS 互动。");
            }
            return changed;
        }

        private static bool Grab(Settings config) {
            bool changed;
            Title("姿势与移动");
            using(UiTheme.Card("opt_grab", config.PurpleTheme, 9f)) {
                changed = UiTheme.SwitchRow("弯腰或跪下抓取（实验性）", ref config.GrabCrouchOn, "抓取点太低或太远时，自动调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("弯腰或跪下亲吻", ref config.KissCrouch, "亲吻时根据对方的高度调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("自动走近目标", ref config.GrabApproach, "只在伸手够不到目标时靠近。");
                Rule();
                changed |= UiTheme.SwitchRow("转向抓取对象", ref config.GrabTwist, "抓取时让身体朝向对方。");
            }
            Title("抓取范围");
            using(UiTheme.Card("opt_grab_range", config.PurpleTheme, 9f))
                changed |= UiTheme.SwitchRow("忽略我的头发", ref config.HairOff, "抓取头发时，手会落在下方的头部。");
            return changed;
        }

        private static readonly string[] ConsentLabels = { "直接允许", "每次询问", "自动拒绝" };

        private static bool ConsentRow(string label, FontAwesomeIcon icon, ref bool allow, ref bool deny) {
            var s = Scale;
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var start = ImGui.GetCursorPosX();
            var controls = MathF.Floor(MathF.Min(width - 78f * s, MathF.Max(195f * s, width * 0.62f)));
            var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var rowH = MathF.Round(26f * s);
            UiTheme.DrawIcon(ImGui.GetWindowDrawList(), icon, new Vector2(pos.X + MathF.Round(9f * s), pos.Y + rowH * 0.5f), UiTheme.Highlight);
            ImGui.SetCursorPosX(start + MathF.Round(24f * s));
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(start + width - controls);
            var state = allow ? 0 : deny ? 2 : 1;
            if(!UiTheme.Segments(label, ConsentLabels, ref state, controls, consent: true)) return false;
            allow = state == 0;
            deny = state == 2;
            return true;
        }

        private static bool Consent(Settings config) {
            Title("默认授权", "仅用于没有单独设置授权的配对");
            bool changed;
            using(UiTheme.Card("opt_consent", config.PurpleTheme, 9f)) {
                changed = ConsentRow("牵手", FontAwesomeIcon.HandPaper, ref config.DefHandsOk, ref config.AutoDenyHands);
                Rule();
                changed |= ConsentRow("牵引绳", FontAwesomeIcon.Link, ref config.DefLeashOk, ref config.AutoDenyLeash);
                Rule();
                changed |= ConsentRow("抱起", FontAwesomeIcon.HandsHelping, ref config.DefCarryOk, ref config.AutoDenyCarry);
                Rule();
                changed |= ConsentRow("亲吻", FontAwesomeIcon.Heart, ref config.DefKissOk, ref config.AutoDenyKiss);
                Rule();
                changed |= ConsentRow("脱衣", FontAwesomeIcon.Tshirt, ref config.DefUndressOk, ref config.AutoDenyUndress);
                Rule();
                changed |= ConsentRow("DPS", FontAwesomeIcon.Fire, ref config.DefDpsOk, ref config.AutoDenyDps);
            }
            ImGui.Spacing();
            using(UiTheme.Card("opt_touch", config.PurpleTheme, 9f))
                changed |= UiTheme.SwitchRow("允许触碰", ref config.DefTouchOk, "控制对方能否抓取或拍打你。牵手单独设置。");
            return changed;
        }

        private static bool Slider(string label, ref float value, float min, float max, string unit, bool seconds = false) {
            var s = Scale;
            var start = ImGui.GetCursorPosX();
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var caption = MathF.Round(MathF.Max(ImGui.CalcTextSize(label).X + 8f * s, MathF.Min(132f * s, width * 0.30f)));
            var badge = MathF.Round(MathF.Min(68f * s, width * 0.22f));
            var track = MathF.Max(60f * s, width - caption - badge - MathF.Round(10f * s));
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(start + caption);
            ImGui.SetNextItemWidth(track);
            var editing = ImGui.GetIO().WantTextInput;
            if(!editing) ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 0f);
            var changed = ImGui.SliderFloat("##" + label, ref value, min, max, seconds ? "%.2f" : "%.0f", ImGuiSliderFlags.AlwaysClamp);
            if(!editing) ImGui.PopStyleVar();
            if(changed) value = MathF.Round(value, seconds ? 2 : 0);
            var draw = ImGui.GetWindowDrawList();
            var a = UiTheme.Snap(ImGui.GetItemRectMin());
            var b = UiTheme.Snap(ImGui.GetItemRectMax());
            var center = MathF.Floor((a.Y + b.Y) * 0.5f);
            if(!editing || !ImGui.IsItemActive()) {
                if(editing) draw.AddRectFilled(a, b, ImGui.GetColorU32(UiTheme.CardBg));
                var left = a.X + MathF.Round(7f * s);
                var right = b.X - MathF.Round(7f * s);
                var x = MathF.Round(left + (right - left) * Math.Clamp((value - min) / (max - min), 0f, 1f));
                var trackH = MathF.Round(4f * s);
                draw.AddRectFilled(new Vector2(left, center - trackH * 0.5f), new Vector2(right, center + trackH * 0.5f),
                    ImGui.GetColorU32(UiTheme.Border), trackH * 0.5f);
                draw.AddRectFilled(new Vector2(left, center - trackH * 0.5f), new Vector2(x, center + trackH * 0.5f),
                    ImGui.GetColorU32(UiTheme.Accent), trackH * 0.5f);
                var r = MathF.Round((ImGui.IsItemHovered() ? 7f : 6f) * s);
                draw.AddCircleFilled(new Vector2(x, center), r, ImGui.GetColorU32(UiTheme.Accent), 16);
                draw.AddCircleFilled(new Vector2(x, center), MathF.Max(2f, r - MathF.Round(2.5f * s)), ImGui.GetColorU32(UiTheme.CardBg), 14);
            }
            var text = value.ToString(seconds ? "F2" : "F0") + unit;
            var size = new Vector2(badge, b.Y - a.Y);
            var pos = new Vector2(b.X + MathF.Round(10f * s), a.Y);
            draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(UiTheme.FrameBg), UiTheme.ControlRounding);
            draw.AddRect(pos, pos + size, ImGui.GetColorU32(UiTheme.BorderSubtle), UiTheme.ControlRounding, ImDrawFlags.None, 1f);
            draw.AddText(UiTheme.Snap(pos + (size - ImGui.CalcTextSize(text)) * 0.5f), ImGui.GetColorU32(UiTheme.Text), text);
            return changed;
        }

        private static bool Walking(Settings config) {
            Title("跟随行走", "仅在牵手时生效，不含牵引绳");
            bool changed;
            var late = Math.Clamp(config.DelayedFollowSeconds, 0.05f, 1f);
            using(UiTheme.Card("opt_walking", config.PurpleTheme, 9f)) {
                changed = UiTheme.SwitchRow("延迟随机跟随（实验性）", ref config.DelayedFollowing, "跟随对方起步、转向和停下时，加入轻微的随机延迟。");
                Tip("只影响自己的跟随方式，对方无需开启。双方行走路线和停下的位置保持一致。");
                Rule();
                ImGui.BeginDisabled(!config.DelayedFollowing);
                if(Slider("延迟量", ref late, 0.05f, 1f, " 秒", true)) { config.DelayedFollowSeconds = late; changed = true; }
                Tip("实际延迟会在此基础上随机浮动。按住 Ctrl 点击可直接输入数值。");
                var start = ImGui.GetItemRectMin().X;
                var end = ImGui.GetItemRectMax().X;
                var y = MathF.Floor(ImGui.GetCursorScreenPos().Y);
                var draw = ImGui.GetWindowDrawList();
                draw.AddText(new Vector2(MathF.Floor(start), y), ImGui.GetColorU32(UiTheme.TextMuted), "0.05 秒");
                draw.AddText(new Vector2(MathF.Floor(end - ImGui.CalcTextSize("1.00 秒").X), y), ImGui.GetColorU32(UiTheme.TextMuted), "1.00 秒");
                ImGui.Dummy(new Vector2(0f, ImGui.GetTextLineHeight()));
                ImGui.EndDisabled();
            }
            ImGui.Spacing();
            FollowDiagram(config.PurpleTheme, config.DelayedFollowing ? late : 0f);
            return changed;
        }

        private static void FollowDiagram(bool dark, float seconds) {
            var draw = ImGui.GetWindowDrawList();
            var s = Scale;
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var size = new Vector2(MathF.Floor(UiTheme.InnerAvailWidth), MathF.Round(124f * s));
            UiTheme.DrawBevelBox(draw, at, at + size, UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, shadow: true);
            var accent = ImGui.GetColorU32(UiTheme.Highlight);
            draw.AddText(UiTheme.Snap(at + new Vector2(12f, 10f) * s), ImGui.GetColorU32(UiTheme.Text), "跟随示意");
            var hint = seconds > 0 ? "同一路线，稍晚起步" : "同步起步";
            draw.AddText(UiTheme.Snap(new Vector2(at.X + size.X - ImGui.CalcTextSize(hint).X - 12f * s, at.Y + 10f * s)), accent, hint);

            var center = UiTheme.Snap(at + new Vector2(size.X * 0.5f, 68f * s));
            var length = MathF.Min(size.X * 0.38f, 170f * s);
            for(float x = -length; x < length - 6f * s; x += 12f * s)
                draw.AddLine(center + new Vector2(x, 0f), center + new Vector2(x + 5f * s, 0f), accent, MathF.Max(1.5f, 1.8f * s));
            draw.AddCircleFilled(center - new Vector2(length, 0f), MathF.Round(3f * s), accent, 10);
            UiTheme.DrawIcon(draw, FontAwesomeIcon.ChevronRight, center + new Vector2(length, 0f), UiTheme.Accent);

            var distance = MathF.Min(length - 28f * s, (48f + seconds * 40f) * s);
            var delay = seconds > 0 ? $"约 {seconds:F2} 秒" : "无延迟";
            draw.AddText(UiTheme.Snap(center - new Vector2(ImGui.CalcTextSize(delay).X * 0.5f, 22f * s)), accent, delay);

            Actor(-distance, "我");
            Actor(distance, "对方");
            ImGui.Dummy(size);

            void Actor(float offset, string name) {
                var p = UiTheme.Snap(center + new Vector2(offset, 0f));
                var r = MathF.Round(18f * s);
                draw.AddCircleFilled(p, r, ImGui.GetColorU32(UiTheme.SurfaceBg), 20);
                draw.AddCircle(p, r, ImGui.GetColorU32(UiTheme.Border), 20, 1f);
                UiTheme.Cat(p, MathF.Round(24f * s), offset < 0 && dark, offset > 0);
                draw.AddText(UiTheme.Snap(p + new Vector2(-ImGui.CalcTextSize(name).X * 0.5f, r + 5f * s)), ImGui.GetColorU32(UiTheme.TextSoft), name);
            }
        }

        // Also used by the introduction window.
        internal static bool Sound(Settings config) {
            var changed = false;
            Title("音量与距离", "音量以游戏音效设置为基础");
            using(UiTheme.Card("opt_volume", config.PurpleTheme, 9f)) {
                var percent = MathF.Round(config.SoundVolume * 100f);
                if(Slider("音量", ref percent, 0f, 200f, "%")) { config.SoundVolume = percent / 100f; changed = true; }
                Tip("在游戏自带音效音量的基础上叠加。");
                Rule();
                var meters = MathF.Round(config.SoundDistance);
                if(Slider("距镜头最远距离", ref meters, 5f, 35f, " 米")) { config.SoundDistance = meters; changed = true; }
                Tip("声音会随距离减弱，超出该距离则完全静音。");
            }
            Title("音效来源", "切出窗口时跟随游戏的静音设置");
            using(UiTheme.Card("opt_sound", config.PurpleTheme, 9f)) {
                changed |= UiTheme.SwitchRow("牵引绳与链子", ref config.SoundLeash);
                Rule();
                changed |= UiTheme.SwitchRow("拍打", ref config.SoundSlaps);
                Rule();
                changed |= UiTheme.SwitchRow("亲吻", ref config.SoundKiss);
                Rule();
                changed |= UiTheme.SwitchRow("DPS（18+）", ref config.SoundDps);
                Tip("叫声、撞击、吮吸与干呕。");
                Rule();
                ImGui.BeginDisabled(!config.SoundDps);
                ImGui.Indent(18f * Scale);
                changed |= UiTheme.SwitchRow("其他人的 DPS 音效", ref config.SoundDpsOthers);
                Tip("关闭后，只听见你和与你处于同一场景的配对玩家的 DPS 音效。");
                ImGui.Unindent(18f * Scale);
                ImGui.EndDisabled();
            }
            return changed;
        }
    }
}
