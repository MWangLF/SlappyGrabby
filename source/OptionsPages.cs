using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed partial class OptionsWindow {
        private enum Page { General, Keys, Grab, Consent, Clothing, Dps, Walk, Sound, Toys }
        private static readonly (Page Page, string Label, FontAwesomeIcon Icon)[] Tabs = {
            (Page.General, "通用", FontAwesomeIcon.SlidersH), (Page.Keys, "按键", FontAwesomeIcon.Keyboard),
            (Page.Grab, "抓取", FontAwesomeIcon.HandPaper), (Page.Consent, "授权", FontAwesomeIcon.ShieldAlt),
            (Page.Clothing, "脱衣", FontAwesomeIcon.Tshirt), (Page.Dps, "DPS", FontAwesomeIcon.Heartbeat),
            (Page.Walk, "行走", FontAwesomeIcon.Walking), (Page.Sound, "音效", FontAwesomeIcon.VolumeUp),
            (Page.Toys, "玩具", FontAwesomeIcon.Plug),
        };
        private static float Scale => UiTheme.Scale;
        private Page page;
        private bool folded, resizePending;
        private Vector2 openSize = new(640, 620);
        internal bool collapseSpots = true;

        public OptionsWindow(Plugin plugin) : base("Slappy & Grabby - 设置###GrabbySlappyOptions",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            Size = new Vector2(640, 620);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(360, 240), MaximumSize = new Vector2(4000, 4000) };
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
            if(!folded) openSize = ImGui.GetWindowSize() / Scale;
            folded = !folded;
            resizePending = true;
        }

        public override void OnClose() { if(folded) Fold(); }
        public override void PreOpenCheck() {
            if(!IsOpen || !resizePending) return;
            Size = folded ? new Vector2(MathF.Min(openSize.X, 430), 70) : openSize;
            SizeCondition = ImGuiCond.Always;
            var fixedBar = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings;
            Flags = folded ? Flags | fixedBar : Flags & ~fixedBar;
            SizeConstraints = folded ? null : new WindowSizeConstraints { MinimumSize = new Vector2(360, 240), MaximumSize = new Vector2(4000, 4000) };
            resizePending = false;
        }

        public override void Draw() {
            var config = plugin.config;
            var barOnly = folded;
            if(!barOnly) SizeCondition = ImGuiCond.FirstUseEver;
            var changed = UiTheme.WindowHeader(config, "设置", () => IsOpen = false, Fold, barOnly);
            if(barOnly) {
                if(changed) plugin.Save();
                return;
            }
            Navigation();
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 7 * Scale);
            Rule();

            // A separate child per page keeps its scroll position without scrolling the window chrome.
            var footer = 32 * Scale + 3 * ImGui.GetStyle().ItemSpacing.Y + 1;
            var height = MathF.Max(1, ImGui.GetContentRegionAvail().Y - footer);
            var flags = page is Page.Dps or Page.Keys or Page.Toys ? ImGuiWindowFlags.HorizontalScrollbar : ImGuiWindowFlags.None;
            ImGui.PushStyleColor(ImGuiCol.ChildBg, Vector4.Zero);
            var visible = ImGui.BeginChild($"##options_{page}", new Vector2(0, height), false, flags);
            ImGui.PopStyleColor();
            if(visible) {
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 10 * Scale);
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
            Rule();
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 4 * Scale);
            Footer();
            if(changed) plugin.Save();
        }

        private void Navigation() {
            var s = Scale;
            var width = ImGui.GetContentRegionAvail().X;
            var step = width / Tabs.Length;
            var height = MathF.Min(ImGui.GetContentRegionAvail().Y * 0.36f, 60 * s);
            height = MathF.Max(40 * s, height);
            var origin = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            var tile = new Vector2(MathF.Max(1, step - (step < 45 * s ? 1 : 4 * s)), height);
            for(var i = 0; i < Tabs.Length; i++) {
                var (tab, label, icon) = Tabs[i];
                var pos = origin + new Vector2(step * i + (step - tile.X) / 2, 0);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton($"##optionsTab{i}", tile)) page = tab;
                var hovered = ImGui.IsItemHovered();
                if(page == tab || hovered) draw.AddRectFilled(pos, pos + tile, ImGui.GetColorU32(page == tab ? UiTheme.AccentSoft : UiTheme.CardBg), 13 * s);
                var colour = page == tab ? UiTheme.Violet : hovered ? UiTheme.Text : UiTheme.TextMuted;
                var center = pos + tile * 0.5f;
                SettingsWindow.IconText(draw, center - new Vector2(0, height * 0.19f), icon, colour, height < 50 * s ? 0.9f : 1.12f);
                var size = ImGui.CalcTextSize(label);
                var ratio = MathF.Min(1, MathF.Min((tile.X - 2) / size.X, height * 0.42f / size.Y));
                draw.AddText(ImGui.GetFont(), ImGui.GetFontSize() * ratio, center + new Vector2(0, height * 0.21f) - size * ratio / 2, ImGui.GetColorU32(colour), label);
            }
            ImGui.SetCursorScreenPos(origin);
            ImGui.Dummy(new Vector2(width, height));
        }

        private void Footer() {
            var s = Scale;
            var pos = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var draw = ImGui.GetWindowDrawList();
            SettingsWindow.IconText(draw, pos + new Vector2(11, 16) * s, FontAwesomeIcon.CheckCircle, UiTheme.Success, 1f);
            draw.AddText(pos + new Vector2(27 * s, 16 * s - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(UiTheme.TextMuted), "更改自动保存");
            var helpWidth = MathF.Max(110 * s, ImGui.CalcTextSize("使用引导").X + 50 * s);
            ImGui.SetCursorScreenPos(pos + new Vector2(width - helpWidth, 0));
            if(UiTheme.SoftButton("optionsGuide", "使用引导", FontAwesomeIcon.QuestionCircle, helpWidth)) plugin.introWindow.IsOpen = true;
        }

        private static void Rule() {
            var pos = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(UiTheme.InnerAvailWidth, 0), ImGui.GetColorU32(UiTheme.Border));
            ImGui.Dummy(new Vector2(0, 1));
        }

        private static void Title(string title, string? hint = null) {
            var width = UiTheme.InnerAvailWidth;
            ImGui.Spacing();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(title);
            if(hint == null) return;
            var offset = width - ImGui.CalcTextSize(hint).X;
            if(offset >= ImGui.CalcTextSize(title).X + 12 * Scale) ImGui.SameLine(ImGui.GetCursorPosX() + offset);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + UiTheme.InnerAvailWidth);
            ImGui.TextColored(UiTheme.TextMuted, hint);
            ImGui.PopTextWrapPos();
        }

        private static void Tip(string text) {
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(text);
        }

        private static bool General(Settings config) {
            var dark = config.PurpleTheme;
            var s = Scale;
            var at = ImGui.GetCursorScreenPos();
            var size = new Vector2(UiTheme.InnerAvailWidth, MathF.Max(78 * s, ImGui.GetTextLineHeight() * 2 + 24 * s));
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(UiTheme.AccentSoft), 16 * s);
            var middle = at + new Vector2(16 * s, size.Y / 2);
            draw.AddText(middle - new Vector2(0, ImGui.GetTextLineHeight() + 4 * s), ImGui.GetColorU32(UiTheme.Text), dark ? "雾紫  ·  暗色" : "白桃粉  ·  亮色");
            var hint = $"点击左上角的小猫，切换为{(dark ? "亮色" : "暗色")}主题";
            if(ImGui.CalcTextSize(hint).X + 120 * s > size.X) hint = "点击左上角的小猫切换主题";
            draw.AddText(middle + new Vector2(0, 4 * s), ImGui.GetColorU32(UiTheme.Violet), hint);
            var cat = at + new Vector2(size.X - MathF.Min(80 * s, size.X * 0.15f), size.Y / 2);
            if(size.X > 410 * s) UiTheme.Mascots(cat, true);
            else UiTheme.Cat(cat, 54 * s, dark, true);
            ImGui.Dummy(size);
            Title("生效范围", "战斗中和 PvP 中始终停用");
            ImGui.BeginDisabled(!config.Enabled);
            bool changed;
            using(UiTheme.Card("opt_general_core", dark, 14)) {
                changed = UiTheme.SwitchRow("集体动作中启用", ref config.InGpose);
                Tip("在集体动作中也可以抓取和拍打。");
                Rule();
                changed |= UiTheme.SwitchRow("副本中启用", ref config.InDuty);
                Tip("允许在副本的非战斗状态下抓取和拍打。副本或 PvP 中无法被牵着走或拴着走。");
            }
            ImGui.EndDisabled();
            Title("界面与功能");
            using(UiTheme.Card("opt_general_ui", dark, 14)) {
                var chat = !config.ChatMuted;
                if(UiTheme.SwitchRow("显示聊天提示", ref chat)) { ChatQuiet = config.ChatMuted = !chat; changed = true; }
                Tip("在聊天框显示命令结果和请求等信息。关闭后仍会显示命令列表。");
                Rule();
                changed |= UiTheme.SwitchRow(UiTheme.InnerAvailWidth < 320 * s ? "信息栏显示附近配对人数" : "在服务器信息栏显示附近配对人数", ref config.ServerInfoBar);
                Rule();
                changed |= UiTheme.SwitchRow("动态插入系统（18+）", ref config.DpsOn);
                Tip("关闭后，你不会参与或看到配对玩家的 DPS 互动。");
            }
            return changed;
        }

        private static bool Grab(Settings config) {
            bool changed;
            Title("姿势与移动");
            using(UiTheme.Card("opt_grab", config.PurpleTheme)) {
                changed = UiTheme.SwitchRow("弯腰或跪下抓取（实验性）", ref config.GrabCrouchOn, "抓取点太低或太远时，自动调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("弯腰或跪下亲吻", ref config.KissCrouch, "亲吻时根据对方的高度调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("自动走近目标", ref config.GrabApproach, "只在伸手够不到目标时靠近。");
                Rule();
                changed |= UiTheme.SwitchRow("转向抓取对象", ref config.GrabTwist, "抓取时让身体朝向对方。");
            }
            Title("抓取范围");
            using(UiTheme.Card("opt_grab_range", config.PurpleTheme))
                changed |= UiTheme.SwitchRow("忽略我的头发", ref config.HairOff, "抓取头发时，手会落在下方的头部。");
            return changed;
        }

        private static readonly string[] ConsentLabels = { "直接允许", "每次询问", "自动拒绝" };

        private static bool ConsentRow(string label, FontAwesomeIcon icon, ref bool allow, ref bool deny) {
            var s = Scale;
            var width = UiTheme.InnerAvailWidth;
            var start = ImGui.GetCursorPosX();
            var controls = MathF.Min(width - 88 * s, MathF.Max(300 * s, width * 0.65f));
            SettingsWindow.IconText(ImGui.GetWindowDrawList(), ImGui.GetCursorScreenPos() + new Vector2(11, 17) * s, icon, UiTheme.Violet, 1f);
            ImGui.SetCursorPosX(start + 32 * s);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(start + width - controls);
            // Existing profiles can have both flags set. Allow takes precedence until the user changes the choice.
            var state = allow ? 0 : deny ? 2 : 1;
            if(!UiTheme.Segments(label, ConsentLabels, ref state, controls, consent: true)) return false;
            allow = state == 0;
            deny = state == 2;
            return true;
        }

        private static bool Consent(Settings config) {
            Title("默认授权", "仅用于没有单独设置授权的配对");
            bool changed;
            using(UiTheme.Card("opt_consent", config.PurpleTheme)) {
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
                changed |= ConsentRow("DPS", FontAwesomeIcon.Heartbeat, ref config.DefDpsOk, ref config.AutoDenyDps);
            }
            ImGui.Spacing();
            using(UiTheme.Card("opt_touch", config.PurpleTheme))
                changed |= UiTheme.SwitchRow("允许触碰", ref config.DefTouchOk, "控制对方能否抓取或拍打你。牵手单独设置。");
            return changed;
        }

        // Keep the native slider for dragging, keyboard navigation and Ctrl+click text entry.
        private static bool Slider(string label, ref float value, float min, float max, string unit, bool seconds = false) {
            var s = Scale;
            var start = ImGui.GetCursorPosX();
            var width = UiTheme.InnerAvailWidth;
            var caption = MathF.Max(ImGui.CalcTextSize(label).X + 10 * s, MathF.Min(160 * s, width * 0.28f));
            var badge = MathF.Min(82 * s, width * 0.24f);
            var track = MathF.Max(60 * s, width - caption - badge - 12 * s);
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
            var a = ImGui.GetItemRectMin();
            var b = ImGui.GetItemRectMax();
            var center = (a.Y + b.Y) / 2;
            if(!editing || !ImGui.IsItemActive()) {
                if(editing) draw.AddRectFilled(a, b, ImGui.GetColorU32(UiTheme.CardBg));
                var left = a.X + 8 * s;
                var right = b.X - 8 * s;
                var x = left + (right - left) * Math.Clamp((value - min) / (max - min), 0, 1);
                var accent = ImGui.GetColorU32(UiTheme.Accent);
                draw.AddLine(new Vector2(left, center), new Vector2(right, center), ImGui.GetColorU32(UiTheme.Border), 5 * s);
                draw.AddLine(new Vector2(left, center), new Vector2(x, center), accent, 5 * s);
                draw.AddCircleFilled(new Vector2(x, center), (ImGui.IsItemHovered() ? 9 : 8) * s, accent);
                draw.AddCircleFilled(new Vector2(x, center), 5 * s, ImGui.GetColorU32(UiTheme.CardBg));
            }
            var text = value.ToString(seconds ? "F2" : "F0") + unit;
            var size = new Vector2(badge, b.Y - a.Y);
            var pos = new Vector2(b.X + 12 * s, a.Y);
            draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(ImGuiCol.FrameBg), 8 * s);
            draw.AddText(pos + (size - ImGui.CalcTextSize(text)) / 2, ImGui.GetColorU32(UiTheme.Text), text);
            return changed;
        }

        private static bool Walking(Settings config) {
            Title("跟随行走", "仅在牵手时生效，不含牵引绳");
            bool changed;
            var late = Math.Clamp(config.DelayedFollowSeconds, 0.05f, 1f);
            using(UiTheme.Card("opt_walking", config.PurpleTheme, 14)) {
                changed = UiTheme.SwitchRow("延迟随机跟随（实验性）", ref config.DelayedFollowing, "跟随对方起步、转向和停下时，加入轻微的随机延迟。");
                Tip("只影响自己的跟随方式，对方无需开启。双方行走路线和停下的位置保持一致。");
                Rule();
                ImGui.BeginDisabled(!config.DelayedFollowing);
                if(Slider("延迟量", ref late, 0.05f, 1f, " 秒", true)) { config.DelayedFollowSeconds = late; changed = true; }
                Tip("实际延迟会在此基础上随机浮动。按住 Ctrl 点击可直接输入数值。");
                var start = ImGui.GetItemRectMin().X;
                var end = ImGui.GetItemRectMax().X;
                var y = ImGui.GetCursorScreenPos().Y;
                var draw = ImGui.GetWindowDrawList();
                draw.AddText(new Vector2(start, y), ImGui.GetColorU32(UiTheme.TextMuted), "0.05 秒");
                draw.AddText(new Vector2(end - ImGui.CalcTextSize("1.00 秒").X, y), ImGui.GetColorU32(UiTheme.TextMuted), "1.00 秒");
                ImGui.Dummy(new Vector2(0, ImGui.GetTextLineHeight()));
                ImGui.EndDisabled();
            }
            ImGui.Spacing();
            FollowDiagram(config.PurpleTheme, config.DelayedFollowing ? late : 0);
            return changed;
        }

        private static void FollowDiagram(bool dark, float seconds) {
            var draw = ImGui.GetWindowDrawList();
            var s = Scale;
            var at = ImGui.GetCursorScreenPos();
            var size = new Vector2(UiTheme.InnerAvailWidth, 176 * s);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(UiTheme.AccentSoft), 16 * s);
            var accent = ImGui.GetColorU32(UiTheme.Violet);
            draw.AddText(at + new Vector2(18, 18) * s, ImGui.GetColorU32(UiTheme.Text), "跟随示意");
            var hint = seconds > 0 ? "同一路线，稍晚起步" : "同步起步";
            draw.AddText(at + new Vector2(size.X - ImGui.CalcTextSize(hint).X - 18 * s, 18 * s), accent, hint);
            var center = at + new Vector2(size.X / 2, 93 * s);
            var length = MathF.Min(size.X * 0.42f, 230 * s);
            for(float x = -length; x < length - 6 * s; x += 14 * s)
                draw.AddLine(center + new Vector2(x, 0), center + new Vector2(x + 6 * s, 0), accent, 2 * s);
            draw.AddCircleFilled(center - new Vector2(length, 0), 4 * s, accent);
            SettingsWindow.IconText(draw, center + new Vector2(length, 0), FontAwesomeIcon.ChevronRight, UiTheme.Accent, 0.85f);
            var distance = MathF.Min(length - 36 * s, (68 + seconds * 51) * s);
            var delay = seconds > 0 ? $"约 {seconds:F2} 秒" : "无延迟";
            draw.AddText(center - new Vector2(ImGui.CalcTextSize(delay).X / 2, 29 * s), accent, delay);
            Actor(-distance, "我");
            Actor(distance, "对方");
            ImGui.Dummy(size);

            void Actor(float offset, string name) {
                var p = center + new Vector2(offset, 0);
                draw.AddCircleFilled(p, 27 * s, ImGui.GetColorU32(UiTheme.CardBg));
                UiTheme.Cat(p, 36 * s, offset < 0 && dark, offset > 0);
                draw.AddText(p + new Vector2(-ImGui.CalcTextSize(name).X / 2, 39 * s), ImGui.GetColorU32(UiTheme.Text), name);
            }
        }

        // Also used by the introduction window.
        internal static bool Sound(Settings config) {
            var changed = false;
            Title("音量与距离", "音量以游戏音效设置为基础");
            using(UiTheme.Card("opt_volume", config.PurpleTheme, 14)) {
                var percent = MathF.Round(config.SoundVolume * 100);
                if(Slider("音量", ref percent, 0, 200, "%")) { config.SoundVolume = percent / 100; changed = true; }
                Tip("在游戏自带音效音量的基础上叠加。");
                Rule();
                var meters = MathF.Round(config.SoundDistance);
                if(Slider("距镜头最远距离", ref meters, 5, 35, " 米")) { config.SoundDistance = meters; changed = true; }
                Tip("声音会随距离减弱，超出该距离则完全静音。");
            }
            Title("音效来源", "切出窗口时跟随游戏的静音设置");
            using(UiTheme.Card("opt_sound", config.PurpleTheme)) {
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
                ImGui.Indent(22 * Scale);
                changed |= UiTheme.SwitchRow("其他人的 DPS 音效", ref config.SoundDpsOthers);
                Tip("关闭后，只听见你和与你处于同一场景的配对玩家的 DPS 音效。");
                ImGui.Unindent(22 * Scale);
                ImGui.EndDisabled();
            }
            return changed;
        }
    }
}
