using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed partial class OptionsWindow {
        private enum Page { General, Keys, Grab, Consent, Clothing, Dps, Toys, Walk, Sound, Stats, Dependencies }

        private static readonly (Page Page, string Label, FontAwesomeIcon Icon)[] Tabs = {
            (Page.General, "通用", FontAwesomeIcon.SlidersH),
            (Page.Keys, "按键", FontAwesomeIcon.Keyboard),
            (Page.Grab, "抓取", FontAwesomeIcon.HandPaper),
            (Page.Consent, "授权", FontAwesomeIcon.ShieldAlt),
            (Page.Clothing, "脱衣", FontAwesomeIcon.Tshirt),
            (Page.Dps, "DPS", FontAwesomeIcon.Fire),
            (Page.Toys, "玩具", FontAwesomeIcon.Plug),
            (Page.Walk, "行走", FontAwesomeIcon.Walking),
            (Page.Sound, "音效", FontAwesomeIcon.VolumeUp),
            (Page.Stats, "统计", FontAwesomeIcon.ChartBar),
            (Page.Dependencies, "插件", FontAwesomeIcon.PuzzlePiece),
        };

        private static readonly Vector2 MinOptionsSize = new(640, 440);
        private static float Scale => UiTheme.Scale;
        private Page page;
        private Page lastDrawnPage;
        private BezierTween navSlide;
        private BezierTween pageContentFade;
        private readonly Vector2 openSize = new(680, 600);
        internal bool collapseSpots = true;

        public OptionsWindow(Plugin plugin) : base(plugin, "Slappy & Grabby - 设置###GrabbySlappyOptions",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
            Size = openSize;
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = MinOptionsSize, MaximumSize = new Vector2(4000, 4000) };
        }

        public override void OnOpen() => collapseSpots = true;
        public void ShowDps() => Show(Page.Dps);
        public void ShowGeneral() => Show(Page.General);
        public void ShowKeys(Vector2 button) => Show(Page.Keys, button);

        private void Show(Page target, Vector2? button = null) {
            page = target;
            ShowPanel(button);
        }

        public override void OnClose() {
            statsResetStep = 0;
            UiTheme.CancelTooltip();
        }

        protected override void DrawPanel() {
            var config = plugin.config;
            var s = Scale;
            var changed = UiTheme.WindowHeader(config, "设置", Panel.Close);

            var totalW = MathF.Floor(ImGui.GetContentRegionAvail().X);
            Navigation(totalW);
            if(page != Page.Stats) statsResetStep = 0;
            UiTheme.PanelRule();

            var footerH = MathF.Round(34f * s);
            var ruleGap = MathF.Round(2f * s);
            var bodyOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var bodyH = MathF.Max(80f, MathF.Floor(ImGui.GetContentRegionAvail().Y - footerH - ruleGap - MathF.Round(6f * s)));
            var shadowPad = MathF.Round(8f * s);

            // Transparent scrollable body with unclipped shadow gutter & animated edge scrollbar
            if(page != lastDrawnPage) {
                lastDrawnPage = page;
                pageContentFade.ResetFrom(0f, 1f, 0.11f);
            }
            var pageAlpha = pageContentFade.Step(1f, UiTheme.DeltaTime, 0.11f, CurveMode.EaseOut);
            if(UiTheme.BeginScrollArea($"##options_{page}", new Vector2(totalW, bodyH), out _, shadowPad: shadowPad)) {
                var pushedFade = pageAlpha < 0.995f;
                if(pushedFade) {
                    ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * pageAlpha);
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round((1f - pageAlpha) * 4f * s));
                }
                ImGui.BeginDisabled(page is not (Page.General or Page.Stats or Page.Dependencies) && !config.Enabled);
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
                    Page.Stats => Stats(),
                    Page.Dependencies => DependenciesPage(),
                    _ => false,
                };
                ImGui.EndDisabled();
                if(pushedFade) ImGui.PopStyleVar();
            }
            UiTheme.EndScrollArea();

            ImGui.SetCursorScreenPos(new Vector2(bodyOrigin.X, bodyOrigin.Y + bodyH + ruleGap));
            UiTheme.PanelRule();
            Footer(totalW, footerH);
            if(changed) plugin.Save();
        }

        private int statsResetStep;

        private bool Stats() {
            Title("本地统计");
            bool changed;
            using(UiTheme.Card("opt_stats", UiTheme.CurrentDark)) {
                changed = UiTheme.SwitchRow("记录统计数据##statson", ref plugin.mainConfig.StatsOn,
                    "仅保存在本地。关闭后停止计数，保留已有记录。");
                Rule();
                if(UiTheme.SoftButton("statsshow", "查看统计", FontAwesomeIcon.ChartBar)) plugin.statsWindow.TogglePanel(UiPanelState.ButtonCenter);
            }
            changed |= HonorificSection(plugin.mainConfig);
            ImGui.Spacing();
            Title("重置统计");
            using(UiTheme.Card("opt_stats_reset", UiTheme.CurrentDark)) {
                if(statsResetStep == 0) {
                    ImGui.TextColored(UiTheme.TextMuted, "普通版和 UI 版共用统计数据，清零会同时影响两版。");
                    if(UiTheme.SoftButton("statsreset", "重置统计", FontAwesomeIcon.Redo, danger: true)) statsResetStep = 1;
                } else {
                    var final = statsResetStep == 2;
                    ImGui.TextColored(final ? UiTheme.Danger : UiTheme.Warning, final ? "确定要清零吗？此操作无法撤销。" : "要将所有统计数据清零吗？");
                    if(UiTheme.SoftButton(final ? "statsreset2" : "statsreset1", final ? "全部清零" : "是，重置", danger: true)) {
                        if(final) {
                            plugin.ResetStats();
                            statsResetStep = 0;
                            if(plugin.blocked == null) Say("[Slappy & Grabby] 统计数据已清零。");
                        } else statsResetStep = 2;
                    }
                    ImGui.SameLine();
                    if(UiTheme.SoftButton("statscancel", "取消")) statsResetStep = 0;
                }
            }
            return changed;
        }

        private void Navigation(float width) {
            var s = Scale;
            var origin = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var gap = MathF.Round(4f * s);
            var height = MathF.Round(50f * s);
            var count = Tabs.Length;
            var tileW = MathF.Floor((width - gap * (count - 1)) / count);
            var step = tileW + gap;

            var slideX = navSlide.Step((int)page, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut);
            var indMin = UiTheme.Snap(origin + new Vector2(slideX * step, 0f));
            var indMax = indMin + new Vector2(tileW, height);
            var activeBg = UiTheme.SelectedBackground;
            var activeInk = UiTheme.SelectedText;
            UiTheme.DrawBevelBox(draw, indMin, indMax, activeBg, Vector4.Zero,
                UiTheme.ControlRounding, pressed: false, shadow: true);

            for(var i = 0; i < count; i++) {
                var (tab, label, icon) = Tabs[i];
                var w = i == count - 1 ? MathF.Max(tileW, width - i * step) : tileW;
                var pos = UiTheme.Snap(origin + new Vector2(i * step, 0f));
                var tile = new Vector2(w, height);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton($"##optionsTab{i}", tile)) page = tab;
                var active = page == tab;
                var hovered = ImGui.IsItemHovered();
                if(!active && hovered)
                    draw.AddRectFilled(pos, pos + tile, ImGui.GetColorU32(UiTheme.TileHover), UiTheme.ControlRounding);
                var colour = active ? activeInk : hovered ? UiTheme.Text : UiTheme.TextMuted;
                var centerX = MathF.Floor(pos.X + w * 0.5f);
                UiTheme.DrawIcon(draw, icon, new Vector2(centerX, pos.Y + MathF.Round(height * 0.34f)), colour);
                var labelSz = ImGui.CalcTextSize(label);
                draw.AddText(UiTheme.Snap(new Vector2(centerX - labelSz.X * 0.5f, pos.Y + MathF.Round(height * 0.58f))),
                    ImGui.GetColorU32(colour), label);
            }

            ImGui.SetCursorScreenPos(origin);
            ImGui.Dummy(new Vector2(width, height + MathF.Round(4f * s)));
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
                plugin.introWindow.ShowPanel(UiPanelState.ButtonCenter);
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

        private bool General(Settings config) {
            var dark = config.PurpleTheme;
            var s = Scale;
            var changed = false;

            // Clickable theme banner with mascots matching original layout
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var h = MathF.Round(MathF.Max(68f * s, ImGui.GetTextLineHeight() * 2f + 24f * s));
            var draw = ImGui.GetWindowDrawList();
            if(ImGui.InvisibleButton("##themeBanner", new Vector2(width, h))) {
                UiTheme.ToggleTheme(config);
                changed = true;
            }
            var hovered = ImGui.IsItemHovered();
            var bannerBg = hovered ? UiTheme.Mix(UiTheme.AccentSoft, UiTheme.Accent, 0.08f) : UiTheme.AccentSoft;
            UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, h), bannerBg, hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle,
                UiTheme.CardRounding, ImGui.IsItemActive(), shadow: true, hovered: hovered);
            var midY = MathF.Floor(at.Y + h * 0.5f);
            var line = ImGui.GetTextLineHeight();
            var textRoom = MathF.Max(160f, width - MathF.Round(160f * s));
            dark = UiTheme.ThemeDarkAt(new Vector2(at.X + 60f * s, midY));
            UiTheme.Label(draw, new Vector2(at.X + MathF.Round(14f * s), MathF.Floor(midY - line * 0.55f)), textRoom,
                dark ? "雾紫  ·  暗色" : "白桃粉  ·  亮色", UiTheme.Text);
            UiTheme.Label(draw, new Vector2(at.X + MathF.Round(14f * s), MathF.Floor(midY + line * 0.55f)), textRoom,
                $"点击左上角的小猫，切换为{(dark ? "亮色" : "暗色")}主题", UiTheme.Violet);
            UiTheme.Mascots(new Vector2(at.X + width - MathF.Round(72f * s), midY), true);

            Title("生效范围", "战斗中和 PvP 中始终停用");
            ImGui.BeginDisabled(!config.Enabled);
            using(UiTheme.Card("opt_general_core", dark, 12f)) {
                changed |= UiTheme.SwitchRow("集体动作中启用", ref config.InGpose);
                Tip("在集体动作中也可以抓取和拍打。");
                Rule();
                changed |= UiTheme.SwitchRow("副本中启用", ref config.InDuty);
                Tip("允许在副本的非战斗状态下抓取和拍打。副本或 PvP 中无法被牵着走或拴着走。");
            }
            ImGui.EndDisabled();

            Title("界面与功能");
            using(UiTheme.Card("opt_general_ui", dark, 12f)) {
                var chat = !config.ChatMuted;
                if(UiTheme.SwitchRow("显示聊天提示", ref chat)) { ChatQuiet = config.ChatMuted = !chat; changed = true; }
                Tip("在聊天框显示命令结果和请求等信息。关闭后仍会显示命令列表。");
                Rule();
                changed |= UiTheme.SwitchRow("在服务器信息栏显示附近配对人数", ref config.ServerInfoBar);
                Rule();
                changed |= UiTheme.SwitchRow("动态插入系统（18+）", ref config.DpsOn);
                Tip("关闭后，你不会参与或看到配对玩家的 DPS 互动。");
                Rule();
                changed |= UiTheme.SwitchRow("POV+ 调整（第一人称下隐藏头部）", ref config.PovHead, "第一人称视角下将头部缩小并下移到颈部，仅本机可见。");
                Tip("在第一人称视角下将自己的头部（头发、脸部、耳朵、帽子）缩小并下移到颈部，\n避免使用 POV+ 等第一人称插件看身体时看到头部内部。仅在你的屏幕上生效。");
                if(config.PovHead) {
                    var sink = Math.Clamp(config.PovHeadSink, -50f, 100f);
                    if(Slider("头部下移", ref sink, -50f, 100f, " 厘米")) { config.PovHeadSink = sink; changed = true; }
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.PovHeadSink = 15f; changed = true; }
                    Tip("右键：恢复默认（15 厘米）。");
                    var size = Math.Clamp(config.PovHeadSize, 1f, 100f);
                    if(Slider("头部大小", ref size, 1f, 100f, "%")) { config.PovHeadSize = size; changed = true; }
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.PovHeadSize = 1f; changed = true; }
                    Tip("右键：恢复默认（1%）。");
                }
            }
            Title("RP 道具");
            using(UiTheme.Card("opt_general_rp", dark, 12f)) {
                changed |= UiTheme.SwitchRow("道具气泡", ref config.RpBubble, "在屏幕上显示当前手持道具的快捷气泡。点击使用，悬停展开更多，拖动移动位置，滚轮缩放大小。");
                if(config.RpBubble) {
                    Rule();
                    var bubbleScale = Math.Clamp(config.RpBubbleScale, Plugin.BubbleLeast, Plugin.BubbleMost) * 100f;
                    if(Slider("气泡大小", ref bubbleScale, Plugin.BubbleLeast * 100f, Plugin.BubbleMost * 100f, "%")) { config.RpBubbleScale = Math.Clamp(bubbleScale / 100f, Plugin.BubbleLeast, Plugin.BubbleMost); changed = true; }
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.RpBubbleScale = 1f; changed = true; }
                    Tip("也可以直接在气泡上滚动鼠标滚轮调整。右键：恢复默认（100%）。");
                    Rule();
                    var bubbleOpacity = Math.Clamp(config.RpBubbleOpacity, 0.1f, 1f) * 100f;
                    if(Slider("气泡透明度", ref bubbleOpacity, 10f, 100f, "%")) { config.RpBubbleOpacity = Math.Clamp(bubbleOpacity / 100f, 0.1f, 1f); changed = true; }
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.RpBubbleOpacity = 1f; changed = true; }
                    Tip("右键：恢复默认（100%）。");
                }
                Rule();
                changed |= UiTheme.SwitchRow("轻量模型", ref config.RpLoose, "用于道具、手机、玩具、牵引绳和液体，可同时容纳更多物体。若不显示请关闭此项。");
            }
            Title("Corruption 联动", plugin.linkStatus);
            using(UiTheme.Card("opt_general_corruption", dark, 12f)) {
                changed |= UiTheme.SwitchRow("同步本人高潮", ref config.CorruptionClimax);
                Rule();
                changed |= UiTheme.SwitchRow("允许 Slappy 触发受孕判定", ref config.CorruptionBreed);
                Tip("仅限已授权的对应互动。Cummy 运行或状态不明时跳过。手动停用 Cummy 后可重新加载 UI 版。完成判定不代表已怀孕。");
                Rule();
                changed |= UiTheme.SwitchRow("互动增加兴奋度", ref config.CorruptionArousal);
                Tip("拍打和撞击合计每 5 秒最多增加 1 点。");
                Rule();
                changed |= UiTheme.SwitchRow("向兼容版同步痕迹和滴落", ref config.CorruptionExposure);
                Tip("痕迹和滴落同步需独立授权，仅对 Corruption 兼容版生效。受孕判定仍由「允许 Slappy 触发受孕判定」单独控制。使用原版时，其他联动保持不变。");
                Rule();
                ImGui.TextWrapped("角色级授权  /corr → 设置 → 其他插件 → 允许其他插件控制 Corruption");
                ImGui.TextWrapped("最近结果  " + plugin.linkResult);
            }
            return changed;
        }

        private static bool Grab(Settings config) {
            var changed = false;
            Title("预览", "实时 3D 手部预览（开发中）");
            using(UiTheme.Card("opt_grab_preview", config.PurpleTheme, 12f)) {
                ImGui.BeginDisabled(!config.UseHands);
                changed |= UiTheme.SwitchRow("抓取手部预览", ref config.ShowHandPreview, "瞄准抓取或拍打时显示手部将会落下的位置（会消耗更多性能）。");
                ImGui.EndDisabled();
                if(!config.UseHands) Tip("请先启用「用手抓取」。");
                Rule();
                changed |= UiTheme.SwitchRow("姿势调整手部预览", ref config.ShowPosePreview, "悬停手势或玩具的手部时高亮显示，方便拖动；关闭则显示圆圈。");
                Rule();
                ImGui.BeginDisabled(!config.ShowHandPreview && !config.ShowPosePreview);
                var previewColor = config.HandPreviewColor;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("预览颜色");
                ImGui.SameLine(MathF.Max(ImGui.CalcTextSize("超出范围颜色").X + 16f * Scale, UiTheme.InnerAvailWidth * 0.42f));
                ImGui.SetNextItemWidth(MathF.Min(180f * Scale, ImGui.GetContentRegionAvail().X));
                if(ImGui.ColorEdit3("##handpreviewcolor", ref previewColor, ImGuiColorEditFlags.NoInputs)) { config.HandPreviewColor = previewColor; changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.HandPreviewColor = SettingsDefaults.HandPreviewColor; changed = true; }
                Tip("左键选色，右键恢复默认。");
                ImGui.SameLine(0, 20f * Scale);
                var farColor = config.HandPreviewFarColor;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("超出范围颜色");
                ImGui.SameLine();
                if(ImGui.ColorEdit3("##handpreviewfarcolor", ref farColor, ImGuiColorEditFlags.NoInputs)) { config.HandPreviewFarColor = farColor; changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.HandPreviewFarColor = SettingsDefaults.HandPreviewFarColor; changed = true; }
                Tip("超出距离时预览会以此颜色脉冲闪烁。左键选色，右键恢复默认。");
                ImGui.EndDisabled();
            }
            Title("姿势与移动");
            using(UiTheme.Card("opt_grab", config.PurpleTheme, 12f)) {
                changed |= UiTheme.SwitchRow("弯腰或跪下抓取（实验性）", ref config.GrabCrouchOn, "抓取点太低或太远时，自动调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("弯腰或跪下亲吻", ref config.KissCrouch, "亲吻时根据对方的高度调整姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("手搭物体", ref config.GrabObjects, "扶住周围的墙壁、桌子等物体。俯身键 + 滚轮：俯身靠上去。悬停脚部或膝盖可调整腿部姿势。");
                Rule();
                changed |= UiTheme.SwitchRow("自动走近目标", ref config.GrabApproach, "只在伸手够不到目标时靠近。");
                Rule();
                changed |= UiTheme.SwitchRow("转向抓取对象", ref config.GrabTwist, "抓取时让身体朝向对方。");
            }
            Title("体型适配", "由 APE 自动测量当前体型");
            using(UiTheme.Card("opt_grab_body", config.PurpleTheme, 12f)) {
                changed |= UiTheme.SwitchRow("适配角色体型", ref config.MeasuredSpots, "夹子、玩具、射精与 DPS 自动适配角色当前体型（含体型 Mod）。");
            }
            Title("抓取范围");
            using(UiTheme.Card("opt_grab_range", config.PurpleTheme, 12f)) {
                changed |= UiTheme.SwitchRow("可抓头发（拉、拍、握住一缕）", ref config.Hair, "关闭后，任何人的头发都抓不到。");
                Rule();
                changed |= UiTheme.SwitchRow("忽略我的头发", ref config.HairOff, "别人抓你的头发时，手会落在下方的头部。");
            }
            return changed;
        }

        private static readonly string[] ConsentLabels = { "直接允许", "每次询问", "自动拒绝" };

        private static bool ConsentRow(string label, FontAwesomeIcon icon, ref bool allow, ref bool deny) {
            var s = Scale;
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var controls = MathF.Floor(MathF.Min(width - 96f * s, MathF.Max(280f * s, width * 0.62f)));
            var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var rowH = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
            UiTheme.DrawIcon(ImGui.GetWindowDrawList(), icon, new Vector2(pos.X + MathF.Round(9f * s), pos.Y + rowH * 0.5f), UiTheme.Highlight);
            UiTheme.CenteredTextAt(new Vector2(pos.X + MathF.Round(24f * s), pos.Y), rowH, label);
            ImGui.SetCursorScreenPos(new Vector2(pos.X + width - controls, pos.Y));
            var state = allow ? 0 : deny ? 2 : 1;
            if(!UiTheme.Segments(label, ConsentLabels, ref state, controls, consent: true)) return false;
            allow = state == 0;
            deny = state == 2;
            return true;
        }

        private static readonly string[] ConsentModes = { "Dalamud 弹出提示", "居中窗口" };
        private static readonly string[] ConsentSounds = { "无", "音效 1", "音效 2", "音效 3", "音效 4", "音效 5", "音效 6", "音效 7", "音效 8",
                                                           "音效 9", "音效 10", "音效 11", "音效 12", "音效 13", "音效 14", "音效 15", "音效 16" };

        internal static bool Consent(Settings config) {
            Title("授权提示方式");
            bool changed;
            using(UiTheme.Card("opt_consent_mode", config.PurpleTheme, 12f)) {
                var s = Scale;
                var start = ImGui.GetCursorPosX();
                var labelWidth = MathF.Min(MathF.Floor(UiTheme.InnerAvailWidth * 0.45f), ImGui.CalcTextSize("授权请求方式").X + 12f * s);
                var mode = (int)config.ConsentNotifications;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("授权请求方式");
                ImGui.SameLine(start + labelWidth);
                changed = UiTheme.Combo("##consentnotifications", ref mode, ConsentModes, MathF.Max(90f * s, UiTheme.InnerAvailWidth - labelWidth));
                if(changed) config.ConsentNotifications = (Settings.ConsentDisplay)mode;
                Tip("Dalamud 弹出提示：在屏幕角落弹出提示，关闭即视为拒绝。\n居中窗口：在屏幕中央显示授权请求。");
                if(config.ConsentNotifications == Settings.ConsentDisplay.DalamudToast)
                    ImGui.TextColored(UiTheme.TextMuted, "关闭弹出提示即视为拒绝。");
                Rule();
                var sound = Math.Clamp(config.ConsentSound, 0, ConsentSounds.Length - 1);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("授权提示音");
                ImGui.SameLine(start + labelWidth);
                if(UiTheme.Combo("##consentsound", ref sound, ConsentSounds, MathF.Max(90f * s, UiTheme.InnerAvailWidth - labelWidth))) {
                    config.ConsentSound = sound;
                    PlayConsentSound(sound);
                    changed = true;
                }
                Tip("收到新的授权请求时播放的游戏聊天提示音（<se.1>–<se.16>），选择「无」则静音。");
            }
            ImGui.Spacing();
            Title("默认授权", "仅用于没有单独设置授权的配对");
            using(UiTheme.Card("opt_consent", config.PurpleTheme, 12f)) {
                changed |= ConsentRow("牵手", FontAwesomeIcon.HandPaper, ref config.DefHandsOk, ref config.AutoDenyHands);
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
                Rule();
                {
                    var s = Scale;
                    var width = MathF.Floor(UiTheme.InnerAvailWidth);
                    var controls = MathF.Floor(MathF.Min(width - 96f * s, MathF.Max(280f * s, width * 0.62f)));
                    var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var rowH = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
                    UiTheme.DrawIcon(ImGui.GetWindowDrawList(), FontAwesomeIcon.UserFriends, new Vector2(pos.X + MathF.Round(9f * s), pos.Y + rowH * 0.5f), UiTheme.Highlight);
                    UiTheme.CenteredTextAt(new Vector2(pos.X + MathF.Round(24f * s), pos.Y), rowH, "双人动作");
                    ImGui.SetCursorScreenPos(new Vector2(pos.X + width - controls, pos.Y));
                    var emoteState = (int)config.PairEmotes;
                    if(UiTheme.Segments("双人动作", ConsentLabels, ref emoteState, controls, consent: true)) {
                        config.PairEmotes = (Settings.EmotePolicy)emoteState;
                        changed = true;
                    }
                    Tip("允许：双手空闲时自动加入。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");
                }
                Rule();
                {
                    var s = Scale;
                    var width = MathF.Floor(UiTheme.InnerAvailWidth);
                    var controls = MathF.Floor(MathF.Min(width - 96f * s, MathF.Max(280f * s, width * 0.62f)));
                    var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var rowH = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
                    UiTheme.DrawIcon(ImGui.GetWindowDrawList(), FontAwesomeIcon.Film, new Vector2(pos.X + MathF.Round(9f * s), pos.Y + rowH * 0.5f), UiTheme.Highlight);
                    UiTheme.CenteredTextAt(new Vector2(pos.X + MathF.Round(24f * s), pos.Y), rowH, "动画同步");
                    ImGui.SetCursorScreenPos(new Vector2(pos.X + width - controls, pos.Y));
                    var animState = (int)config.AnimSync;
                    if(UiTheme.Segments("动画同步", ConsentLabels, ref animState, controls, consent: true)) {
                        config.AnimSync = (Settings.EmotePolicy)animState;
                        changed = true;
                    }
                    Tip("允许：自动与配对玩家一起播放动画（如 Plappy）。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");
                }
            }
            ImGui.Spacing();
            using(UiTheme.Card("opt_touch", config.PurpleTheme, 12f))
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
            using(UiTheme.Card("opt_walking", config.PurpleTheme, 12f)) {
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
            var size = new Vector2(MathF.Floor(UiTheme.InnerAvailWidth), MathF.Round(134f * s));
            UiTheme.DrawBevelBox(draw, at, at + size, UiTheme.AccentSoft, UiTheme.BorderSubtle, UiTheme.CardRounding, shadow: true);
            var accent = ImGui.GetColorU32(UiTheme.Violet);
            draw.AddText(UiTheme.Snap(at + new Vector2(14f, 12f) * s), ImGui.GetColorU32(UiTheme.Text), "跟随示意");
            var hint = seconds > 0 ? "同一路线，稍晚起步" : "同步起步";
            draw.AddText(UiTheme.Snap(new Vector2(at.X + size.X - ImGui.CalcTextSize(hint).X - 14f * s, at.Y + 12f * s)), accent, hint);

            var center = UiTheme.Snap(at + new Vector2(size.X * 0.5f, 74f * s));
            var length = MathF.Min(size.X * 0.38f, 190f * s);
            for(float x = -length; x < length - 6f * s; x += 12f * s)
                draw.AddLine(center + new Vector2(x, 0f), center + new Vector2(x + 5f * s, 0f), accent, MathF.Max(1.5f, 1.8f * s));
            draw.AddCircleFilled(center - new Vector2(length, 0f), MathF.Round(3f * s), accent, 10);
            UiTheme.DrawIcon(draw, FontAwesomeIcon.ChevronRight, center + new Vector2(length, 0f), UiTheme.Accent);

            var distance = MathF.Min(length - 30f * s, (54f + seconds * 44f) * s);
            var delay = seconds > 0 ? $"约 {seconds:F2} 秒" : "无延迟";
            draw.AddText(UiTheme.Snap(center - new Vector2(ImGui.CalcTextSize(delay).X * 0.5f, 24f * s)), accent, delay);

            Actor(-distance, "我");
            Actor(distance, "对方");
            ImGui.Dummy(size);

            void Actor(float offset, string name) {
                var p = UiTheme.Snap(center + new Vector2(offset, 0f));
                var r = MathF.Round(20f * s);
                draw.AddCircleFilled(p + new Vector2(0f, 2f * s), r + 1f, ImGui.GetColorU32(UiTheme.DropShadow), 24);
                draw.AddCircleFilled(p, r, ImGui.GetColorU32(UiTheme.CardBg), 24);
                draw.AddCircle(p, r, ImGui.GetColorU32(UiTheme.BorderSubtle), 24, 1f);
                UiTheme.Cat(p, MathF.Round(26f * s), offset < 0 && dark, offset > 0);
                draw.AddText(UiTheme.Snap(p + new Vector2(-ImGui.CalcTextSize(name).X * 0.5f, r + 6f * s)), ImGui.GetColorU32(UiTheme.TextSoft), name);
            }
        }

        // Also used by the introduction window.
        internal static bool Sound(Settings config) {
            var changed = false;
            Title("音量与距离", "音量以游戏音效设置为基础");
            using(UiTheme.Card("opt_volume", config.PurpleTheme, 12f)) {
                var percent = MathF.Round(config.SoundVolume * 100f);
                if(Slider("音量", ref percent, 0f, 200f, "%")) { config.SoundVolume = percent / 100f; changed = true; }
                Tip("在游戏自带音效音量的基础上叠加。");
                Rule();
                var meters = MathF.Round(config.SoundDistance);
                if(Slider("距镜头最远距离", ref meters, 5f, 35f, " 米")) { config.SoundDistance = meters; changed = true; }
                Tip("声音会随距离减弱，超出该距离则完全静音。");
            }
            Title("音效来源", "切出窗口时跟随游戏的静音设置");
            using(UiTheme.Card("opt_sound", config.PurpleTheme, 12f)) {
                changed |= UiTheme.SwitchRow("牵引绳与链子", ref config.SoundLeash);
                Rule();
                ImGui.BeginDisabled(!config.SoundLeash);
                ImGui.Indent(18f * Scale);
                changed |= UiTheme.SwitchRow("移动时的链条碰撞声", ref config.SoundChainMoving);
                Tip("走路、跳舞时链条牵引绳摆动发出的轻脆碰撞声。\n关闭：仅保留扣上、弹出、晃动和猛拉时的声音。");
                var leashPercent = MathF.Round(Math.Clamp(config.SoundLeashVolume, 0f, 2f) * 100f);
                if(Slider("牵引绳音量", ref leashPercent, 0f, 200f, "%")) { config.SoundLeashVolume = leashPercent / 100f; changed = true; }
                Tip("牵引绳相关音效的音量——在上方总音量基础上叠加。");
                ImGui.Unindent(18f * Scale);
                ImGui.EndDisabled();
                Rule();
                changed |= UiTheme.SwitchRow("拍打", ref config.SoundSlaps);
                Rule();
                changed |= UiTheme.SwitchRow("RP 道具", ref config.RpSounds, "打火机、开瓶、倒酒、进食、球类与飞镖等音效。");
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
