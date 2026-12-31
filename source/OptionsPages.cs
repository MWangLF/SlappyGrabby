using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

/// <summary>Top-icon themed settings window preserving ui-purple styling with all 0.2.13.0 options and Corruption controls.</summary>
internal sealed partial class OptionsWindow : PanelWindow {
    internal sealed record UiExtras(Func<CorruptionLink> Corruption, Func<PerfWindowView> PerfWindow,
        Func<IntroWindow> IntroWindow, Func<DpsWindow> DpsWindow, Func<StatsWindow> StatsWindow,
        Func<KeyBindings> Bindings, Func<bool> IsBlocked);

    // Keeps enum members expected by PluginLinks.cs and StatsPage/DpsSetup.
    private enum Page { General, Keys, Grab, Consent, Clothing, DPS, Toys, Walking, Sound, Stats, Dependencies, Notifications, Diagnostics }

    private static readonly (Page Page, string Label, FontAwesomeIcon Icon, bool Nsfw)[] AllTabs = {
        (Page.General, "通用", FontAwesomeIcon.SlidersH, false),
        (Page.Keys, "按键", FontAwesomeIcon.Keyboard, false),
        (Page.Grab, "抓取", FontAwesomeIcon.HandPaper, false),
        (Page.Consent, "授权", FontAwesomeIcon.ShieldAlt, false),
        (Page.Clothing, "脱衣", FontAwesomeIcon.Tshirt, true),
        (Page.DPS, "DPS", FontAwesomeIcon.Fire, true),
        (Page.Toys, "玩具", FontAwesomeIcon.Plug, true),
        (Page.Walking, "行走", FontAwesomeIcon.Walking, false),
        (Page.Sound, "音效", FontAwesomeIcon.VolumeUp, false),
        (Page.Stats, "统计", FontAwesomeIcon.ChartBar, false),
        (Page.Dependencies, "插件", FontAwesomeIcon.PuzzlePiece, false),
    };

    // Catalog entries used by DpsSearch.cs for filtering DPS collapsible sections.
    private sealed record Option(int Detail, string Index);
    private static readonly Option[] Catalog = {
        new(0, "手部 hands stroke finger tapping motion speed offset thumb grip thickness left right 撸动 指交 拍弄"),
        new(3, "晃动 jiggle physics reactions strength 物理 身体反应"),
        new(4, "隆起 bulge belly depth 腹部 深度"),
        new(5, "口交 blowjob oral jaw mouth throat 头部起伏 喉部"),
        new(16, "乳交 titjob chest breasts 胸部"),
        new(15, "舔穴 licking rimjob pussy anus 阴部 后庭 舌头"),
        new(6, "后庭 butthole anus opening gape belly filling strength 张开 腹部 填充 强度"),
        new(7, "阴部 pussy opening gape belly filling strength 张开 腹部 填充 强度"),
        new(8, "面部表情 facial expressions face reactions tongue drool 吐舌 口水"),
        new(10, "卡点位置 knot lock 卡点"),
        new(14, "高潮 climax heart sequence 心形"),
        new(18, "液体 liquids milk squirt floor fade droplets ropes puddles dynamic filling internal 喷液 乳汁 滴奶 地面 淡化 液滴 丝束 积液 动态填充 体内"),
        new(12, "射精 cum drip test 颜色 丝束 液滴"),
        new(13, "柱体 shaft cage chastity soft customize+ spacing resting bend curve 弯曲 贞操锁"),
        new(11, "布娃娃 dangling limbs dangle 松垂"),
        new(17, "音效 sounds audio volume moan echo impact slap gag distance range pitch voice mute 撞击 叫声 混响"),
    };

    private static bool Matches(string index, string[] words) {
        foreach(var word in words)
            if(!index.Contains(word, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private readonly Settings mainConfig;
    private readonly Keys keys;
    private readonly KeyConditions keyConditions;
    private readonly GhostPicture ghosts;
    private readonly OwnToys ownToys;
    private readonly PluginLinks pluginLinks;
    private readonly Lazy<SettingsConnection> connection;
    private readonly StatsPage stats;
    private readonly UndressPage undress;
    private readonly DpsSpotPage spots;
    private readonly DpsDropdowns dropdowns;
    private readonly DpsPages dpsPages;
    private readonly Lazy<DpsSetup> setup;
    private readonly ActorSettings actorSettings;
    private readonly DpsProfiles dpsProfiles;
    private readonly TestToy testToy;
    private readonly Action save;
    private readonly Action<Settings> updateKeyCapture;
    private readonly Action<int, int, float> bindingButton;
    private readonly UiExtras extras;
    private readonly ToySettings toySettings = new();
    private readonly HashSet<int> detailChanges = new();

    private static readonly Vector2 MinOptionsSize = new(640, 440);
    private static readonly Vector2 OpenSize = new(680, 600);
    private static float Scale => UiTheme.Scale;

    private Page page;
    private Page lastDrawnPage;
    private BezierTween navSlide;
    private BezierTween pageContentFade;
    private int statsResetStep;
    private object?[]? told;
    private volatile string supportSaved = string.Empty;

    private static Vector4 Theme(ImGuiCol colour) => ImGui.GetStyle().Colors[(int)colour];
    private static Vector4 TextColour => UiTheme.Text;
    private static Vector4 Secondary => UiTheme.TextMuted;

    private static Vector4 PageColour(Page which) => which switch {
        Page.Consent => UiTheme.Success,
        Page.Notifications => UiTheme.Warning,
        Page.Walking => UiTheme.Iris,
        Page.DPS => UiTheme.Rose,
        Page.Diagnostics => UiTheme.Highlight,
        _ => UiTheme.Accent,
    };

    private static bool IconButton(string id, FontAwesomeIcon icon, string hint, bool selected = false) {
        var ink = icon == FontAwesomeIcon.Star ? Look.Amber : Look.Sky;
        var hit = Look.ActionButton(id, icon, null, new Vector2(ImGui.GetFrameHeight()), selected,
            selected || icon == FontAwesomeIcon.Star ? ink : Look.Soft, UiTheme.Accent);
        if(ImGui.IsItemHovered()) PluginTip.Action(hint);
        return hit;
    }

    internal void OpenConfig() => ShowPanel();

    private static void GroupHeading(string text, Page which) {
        ImGui.Spacing();
        ImGui.TextColored(PageColour(which), text);
        ImGui.Separator();
    }

    internal OptionsWindow(Settings mainConfig, Keys keys, KeyConditions keyConditions, GhostPicture ghosts, OwnToys ownToys,
        PluginLinks pluginLinks, Lazy<SettingsConnection> connection, StatsPage stats, UndressPage undress,
        DpsSpotPage spots, DpsDropdowns dropdowns, DpsPages dpsPages, Lazy<DpsSetup> setup, ActorSettings actorSettings,
        DpsProfiles dpsProfiles, TestToy testToy, Action save, Action<Settings> updateKeyCapture, Action<int, int, float> bindingButton,
        UiExtras extras)
        : base("Slappy & Grabby - 设置###GrabbySlappyOptions",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        this.mainConfig = mainConfig;
        this.keys = keys;
        this.keyConditions = keyConditions;
        this.ghosts = ghosts;
        this.ownToys = ownToys;
        this.pluginLinks = pluginLinks;
        this.connection = connection;
        this.stats = stats;
        this.undress = undress;
        this.spots = spots;
        this.dropdowns = dropdowns;
        this.dpsPages = dpsPages;
        this.setup = setup;
        this.actorSettings = actorSettings;
        this.dpsProfiles = dpsProfiles;
        this.testToy = testToy;
        this.save = save;
        this.updateKeyCapture = updateKeyCapture;
        this.bindingButton = bindingButton;
        this.extras = extras;
        Size = OpenSize;
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = MinOptionsSize, MaximumSize = new Vector2(4000, 4000) };
    }

    public override void OnOpen() {
        told = SupportSettings.Of(mainConfig);
        spots.CollapseSpots();
        detailChanges.Clear();
    }

    public override void OnClose() {
        FlushChanges();
        statsResetStep = 0;
        stats.CancelReset();
        UiTheme.CancelTooltip();
    }

    internal void FlushChanges() => TellChanges();

    private void TellChanges() {
        var now = SupportSettings.Of(mainConfig);
        if(told != null)
            foreach(var line in SupportSettings.Changed(now, told, "was"))
                Log.Act("setting", $"{new OurText(line)}");
        told = now;
    }

    public void ShowDps() => Show(AdultOptions.AdultShown(mainConfig) ? Page.DPS : Page.General);
    public void ShowGeneral() => Show(Page.General);
    public void ShowKeys(Vector2? button = null) => Show(Page.Keys, button);

    private void Show(Page target, Vector2? button = null) {
        page = target;
        ShowPanel(button);
    }

    internal bool EmoteSwitch(ref Settings.EmotePolicy value, float width, bool individual = false) {
        var state = (int)value;
        var changed = UiTheme.Segments(individual ? "PairEmotesPeer" : "PairEmotes", ConsentShortLabels, ref state, width, consent: true);
        if(changed) value = (Settings.EmotePolicy)state;
        if(!individual) UiTheme.Hint("允许：双手空闲时自动加入。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");
        return changed;
    }

    internal bool AnimSwitch(ref Settings.EmotePolicy value, float width) {
        var state = (int)value;
        var changed = UiTheme.Segments("AnimSyncPeer", ConsentShortLabels, ref state, width, consent: true);
        if(changed) value = (Settings.EmotePolicy)state;
        return changed;
    }

    private readonly List<(Page Page, string Label, FontAwesomeIcon Icon)> visibleTabs = new(12);

    protected override void DrawPanel() {
        var config = mainConfig;
        var adult = AdultOptions.AdultShown(config);
        visibleTabs.Clear();
        foreach(var tab in AllTabs)
            if(!tab.Nsfw || adult) visibleTabs.Add((tab.Page, tab.Label, tab.Icon));
        if(!visibleTabs.Exists(t => t.Page == page)) page = Page.General;

        var s = Scale;
        var changed = UiTheme.WindowHeader(config, "设置", Panel.Close);

        var totalW = MathF.Floor(ImGui.GetContentRegionAvail().X);
        Navigation(totalW);
        if(page != Page.Stats) { statsResetStep = 0; stats.CancelReset(); }
        UiTheme.PanelRule();

        var footerH = MathF.Round(34f * s);
        var ruleGap = MathF.Round(2f * s);
        var bodyOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var bodyH = MathF.Max(80f, MathF.Floor(ImGui.GetContentRegionAvail().Y - footerH - ruleGap - MathF.Round(6f * s)));
        var shadowPad = MathF.Round(8f * s);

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
                Page.Keys => extras.Bindings().DrawKeys(),
                Page.Grab => Grab(config),
                Page.Consent => Consent(config),
                Page.Clothing => Clothing(config),
                Page.DPS => DpsPage(config),
                Page.Walking => Walking(config),
                Page.Sound => SoundOptions.Sound(config),
                Page.Toys => toySettings.DrawToys(config, ownToys, UiScale, UiToggle),
                Page.Stats => Stats(config),
                Page.Dependencies => DependenciesAndDiagnostics(config),
                _ => false,
            };
            ImGui.EndDisabled();
            if(pushedFade) ImGui.PopStyleVar();
        }
        UiTheme.EndScrollArea();

        ImGui.SetCursorScreenPos(new Vector2(bodyOrigin.X, bodyOrigin.Y + bodyH + ruleGap));
        UiTheme.PanelRule();
        Footer(totalW, footerH);
        if(changed) {
            TellChanges();
            save();
        }
    }

    private void Navigation(float width) {
        var s = Scale;
        var origin = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var draw = ImGui.GetWindowDrawList();
        var gap = MathF.Round(4f * s);
        var height = MathF.Round(50f * s);
        var count = visibleTabs.Count;
        var tileW = MathF.Floor((width - gap * (count - 1)) / count);
        var step = tileW + gap;
        var activeIdx = visibleTabs.FindIndex(t => t.Page == page);
        if(activeIdx < 0) activeIdx = 0;

        var slideX = navSlide.Step(activeIdx, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut);
        var indMin = UiTheme.Snap(origin + new Vector2(slideX * step, 0f));
        var indMax = indMin + new Vector2(tileW, height);
        var activeBg = UiTheme.SelectedBackground;
        var activeInk = UiTheme.SelectedText;
        UiTheme.DrawBevelBox(draw, indMin, indMax, activeBg, Vector4.Zero,
            UiTheme.ControlRounding, pressed: false, shadow: true);

        for(var i = 0; i < count; i++) {
            var (tab, label, icon) = visibleTabs[i];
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
            extras.IntroWindow().ShowPanel(UiPanelState.ButtonCenter);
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

    // ------------------------------------------------------------------ General

    private bool General(Settings config) {
        var dark = config.PurpleTheme;
        var s = Scale;
        var changed = false;

        // Clickable theme banner with mascots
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
            if(config.InGpose) {
                ImGui.Indent(18f * s);
                changed |= UiTheme.SwitchRow("自动选中新生成的演员", ref config.AutoTargetNewActors, "在集体动作中，将新生成的复制体或 MCDF 演员自动设为相机目标。");
                ImGui.Unindent(18f * s);
            }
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
            changed |= UiTheme.SwitchRow("显示配对玩家名牌状态", ref config.ShowStatuses, "在配对玩家名牌上方显示对方选择的状态。");
            if(config.ShowStatuses) {
                ImGui.Indent(18f * s);
                changed |= UiTheme.SwitchRow("显示 18+ 名牌状态", ref config.ShowAdultStatuses, "状态仅作展示，不代表授权，也不会改变任何权限。");
                ImGui.Unindent(18f * s);
            }
            Rule();
            changed |= UiTheme.SwitchRow("显示 18+ 选项", ref config.ShowNsfwOptions, "在窗口与菜单中显示 DPS、脱衣与玩具选项；关闭时来自他人的 18+ 请求也会自动拒绝。");
            Rule();
            {
                var kb = config.RpGameKeyboard is 1 or 2 ? config.RpGameKeyboard : 0;
                var kbNames = new[] { "自动", "QWERTY", "AZERTY" };
                var start = ImGui.GetCursorPosX();
                var labelW = MathF.Min(MathF.Floor(UiTheme.InnerAvailWidth * 0.45f), ImGui.CalcTextSize("小游戏键盘布局").X + 12f * s);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("小游戏键盘布局");
                ImGui.SameLine(start + labelW);
                if(UiTheme.Combo("##rpgamekeyboard", ref kb, kbNames, MathF.Max(110f * s, UiTheme.InnerAvailWidth - labelW))) {
                    config.RpGameKeyboard = kb;
                    changed = true;
                }
                Tip("「自动」跟随 Windows 设置。也可选择 QWERTY（WASD）或 AZERTY（ZQSD）以修正赛车操控与键位提示。");
            }
            Rule();
            changed |= UiTheme.SwitchRow("游玩小游戏时隐藏界面栏", ref config.RpGameHidesHud, "赛车或坐上牌桌/棋桌/台球桌时自动隐藏血条、目标栏和热键栏，不会隐藏聊天框。");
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
                var bubbleScale = Math.Clamp(config.RpBubbleScale, BubbleLeast, BubbleMost) * 100f;
                if(Slider("气泡大小", ref bubbleScale, BubbleLeast * 100f, BubbleMost * 100f, "%")) {
                    config.RpBubbleScale = Math.Clamp(bubbleScale / 100f, BubbleLeast, BubbleMost);
                    changed = true;
                }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.RpBubbleScale = 1f; changed = true; }
                Tip("也可以直接在气泡上滚动鼠标滚轮调整。右键：恢复默认（100%）。");
                Rule();
                var bubbleOpacity = Math.Clamp(config.RpBubbleOpacity, 0.1f, 1f) * 100f;
                if(Slider("气泡透明度", ref bubbleOpacity, 10f, 100f, "%")) {
                    config.RpBubbleOpacity = Math.Clamp(bubbleOpacity / 100f, 0.1f, 1f);
                    changed = true;
                }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.RpBubbleOpacity = 1f; changed = true; }
                Tip("右键：恢复默认（100%）。");
            }
            Rule();
            changed |= UiTheme.SwitchRow("轻量模型", ref config.RpLoose, "用于道具、手机、玩具、牵引绳和液体，可同时容纳更多物体。若不显示请关闭此项。");
            Rule();
            changed |= UiTheme.SwitchRow("提前下载道具模型", ref config.FetchPropsAhead, "关闭后，仅在你或附近玩家首次使用某个道具时才下载。");
            Rule();
            changed |= UiTheme.SwitchRow("下载进度气泡", ref config.FetchBubble, "下载道具时在屏幕上显示进度气泡，可拖动移动位置。");
            Rule();
            changed |= UiTheme.SwitchRow("水下与蒸汽镜头效果", ref config.RpRooms, "镜头浸入泳池、浴桶或桑拿房时的画面效果，仅对你本机生效。");
            Rule();
            changed |= UiTheme.SwitchRow("湿润皮肤", ref config.RpWetSkin, "出水后与身处桑拿房时的皮肤水润效果。");
        }

        var corr = extras.Corruption();
        Title("Corruption 联动", corr.Status);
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
            ImGui.TextWrapped("最近结果  " + corr.LastResult);
        }
        return changed;
    }

    // ------------------------------------------------------------------ Grab

    private static bool Grab(Settings config) {
        var changed = false;
        Title("画面绘制与预览", "用于手部预览、烟雾、倒酒液流与屏幕效果");
        using(UiTheme.Card("opt_grab_preview", config.PurpleTheme, 12f)) {
            changed |= UiTheme.SwitchRow("在游戏画面中绘制", ref config.DrawInPicture, "用于手部预览、烟雾、倒酒液流以及醉酒/抽嗨/咖啡因画面效果。如果因此崩溃请关闭此项。");
            Rule();
            ImGui.BeginDisabled(!config.DrawInPicture || !config.UseHands);
            changed |= UiTheme.SwitchRow("抓取手部预览", ref config.ShowHandPreview, "瞄准抓取或拍打时显示手部将会落下的位置（会消耗更多性能）。");
            ImGui.EndDisabled();
            if(!config.DrawInPicture) Tip("请先启用「在游戏画面中绘制」。");
            else if(!config.UseHands) Tip("请先启用「用手抓取」。");
            Rule();
            ImGui.BeginDisabled(!config.DrawInPicture);
            changed |= UiTheme.SwitchRow("姿势调整手部预览", ref config.ShowPosePreview, "悬停手势或玩具的手部时高亮显示，方便拖动；关闭则显示圆圈。");
            ImGui.EndDisabled();
            if(!config.DrawInPicture) Tip("请先启用「在游戏画面中绘制」。");
            Rule();
            ImGui.BeginDisabled(!config.DrawInPicture || (!config.ShowHandPreview && !config.ShowPosePreview));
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

    // ------------------------------------------------------------------ Consent

    private static readonly string[] ConsentLabels = { "直接允许", "每次询问", "自动拒绝" };
    private static readonly string[] ConsentShortLabels = { "允许", "询问", "拒绝" };
    private static readonly string[] ConsentModes = { "Dalamud 弹出提示", "居中窗口" };
    private static readonly string[] ConsentSounds = { "无", "音效 1", "音效 2", "音效 3", "音效 4", "音效 5", "音效 6", "音效 7", "音效 8",
                                                       "音效 9", "音效 10", "音效 11", "音效 12", "音效 13", "音效 14", "音效 15", "音效 16" };

    private static bool ConsentSegmentRow(string label, FontAwesomeIcon icon, ref int state) {
        var s = Scale;
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var rowH = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
        var labelW = MathF.Max(88f * s, MathF.Round(24f * s + ImGui.CalcTextSize("动画同步").X + 10f * s));
        var avail = width - labelW;
        UiTheme.DrawIcon(ImGui.GetWindowDrawList(), icon, new Vector2(pos.X + MathF.Round(9f * s), pos.Y + rowH * 0.5f), UiTheme.Highlight);
        UiTheme.CenteredTextAt(new Vector2(pos.X + MathF.Round(24f * s), pos.Y), rowH, label);
        if(avail >= 216f * s) {
            var controls = MathF.Floor(MathF.Min(avail, MathF.Max(230f * s, width * 0.62f)));
            ImGui.SetCursorScreenPos(new Vector2(pos.X + width - controls, pos.Y));
            return UiTheme.Segments(label, ConsentLabels, ref state, controls, consent: true);
        }
        if(avail >= 142f * s) {
            var controls = MathF.Floor(avail);
            ImGui.SetCursorScreenPos(new Vector2(pos.X + width - controls, pos.Y));
            return UiTheme.Segments(label, ConsentShortLabels, ref state, controls, consent: true);
        }
        ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + rowH + ImGui.GetStyle().ItemSpacing.Y));
        return UiTheme.Segments(label, ConsentShortLabels, ref state, width, consent: true);
    }

    private static bool ConsentRow(string label, FontAwesomeIcon icon, ref bool allow, ref bool deny) {
        var state = allow ? 0 : deny ? 2 : 1;
        if(!ConsentSegmentRow(label, icon, ref state)) return false;
        allow = state == 0;
        deny = state == 2;
        return true;
    }

    internal bool Consent(Settings config) {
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
                Consents.PlayConsentSound(sound);
                changed = true;
            }
            Tip("收到新的授权请求时播放的游戏聊天提示音（<se.1>–<se.16>），选择「无」则静音。");
        }
        ImGui.Spacing();
        Title("默认授权", "仅用于没有单独设置授权的配对");
        using(UiTheme.Card("opt_consent", config.PurpleTheme, 12f)) {
            var adult = AdultOptions.AdultShown(config);
            changed |= ConsentRow("牵手", FontAwesomeIcon.HandPaper, ref config.DefHandsOk, ref config.AutoDenyHands);
            Rule();
            changed |= ConsentRow("牵引绳", FontAwesomeIcon.Link, ref config.DefLeashOk, ref config.AutoDenyLeash);
            Rule();
            changed |= ConsentRow("抱起", FontAwesomeIcon.HandsHelping, ref config.DefCarryOk, ref config.AutoDenyCarry);
            Rule();
            changed |= ConsentRow("亲吻", FontAwesomeIcon.Heart, ref config.DefKissOk, ref config.AutoDenyKiss);
            if(adult) {
                Rule();
                changed |= ConsentRow("脱衣", FontAwesomeIcon.Tshirt, ref config.DefUndressOk, ref config.AutoDenyUndress);
                Rule();
                changed |= ConsentRow("DPS", FontAwesomeIcon.Fire, ref config.DefDpsOk, ref config.AutoDenyDps);
            }
            Rule();
            {
                var emoteState = (int)config.PairEmotes;
                if(ConsentSegmentRow("双人动作", FontAwesomeIcon.UserFriends, ref emoteState)) {
                    config.PairEmotes = (Settings.EmotePolicy)emoteState;
                    changed = true;
                }
                Tip("允许：双手空闲时自动加入。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");
            }
            Rule();
            {
                var animState = (int)config.AnimSync;
                if(ConsentSegmentRow("动画同步", FontAwesomeIcon.Film, ref animState)) {
                    config.AnimSync = (Settings.EmotePolicy)animState;
                    changed = true;
                }
                Tip("允许：自动与配对玩家一起播放动画（如 Plappy）。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");
            }
        }
        ImGui.Spacing();
        Title("即时互动权限", "无需弹窗询问的直接权限");
        using(UiTheme.Card("opt_touch", config.PurpleTheme, 12f)) {
            changed |= UiTheme.SwitchRow("允许触碰", ref config.DefTouchOk, "控制对方能否抓取或拍打你。牵手单独设置。");
            Rule();
            var throws = config.DefThrows;
            if(UiTheme.SwitchRow("允许投掷物", ref throws, "控制他人投掷的 RP 道具能否砸中你。")) {
                config.DefThrows = throws;
                changed = true;
            }
            if(AdultOptions.AdultShown(config)) {
                Rule();
                var fluids = config.DefFluids;
                if(UiTheme.SwitchRow("允许 18+ 液体", ref fluids, "控制他人的精液或 18+ 液体能否落在你身上。")) {
                    config.DefFluids = fluids;
                    changed = true;
                }
            }
        }
        return changed;
    }

    // ------------------------------------------------------------------ Clothing & DPS

    private bool Clothing(Settings config) {
        var changed = false;
        using(UiTheme.Card("opt_undress_mode", config.PurpleTheme, 12f)) {
            changed |= UiTheme.SwitchRow("局部脱衣", ref config.PartialUndress, "只隐藏手所在位置的局部衣物（需要服装 Mod 提供对应局部部件选项）。");
        }
        ImGui.Spacing();
        using(UiTheme.Card("opt_undress_layers", config.PurpleTheme, 12f))
            changed |= undress.Undress(config);
        return changed;
    }

    private bool DpsPage(Settings config) {
        var changed = false;
        Title("行为");
        using(UiTheme.Card("opt_dps_behavior", config.PurpleTheme, 12f)) {
            changed |= UiTheme.SwitchRow("自动对齐", ref config.AutoAlign, "攻受双方开始互动时通过 SimpleHeels 自动对齐位置并同步重新开始动画。");
            Rule();
            changed |= UiTheme.SwitchRow("自动打开 DPS 窗口", ref config.DpsAutoOpen, "开始互动时自动打开 DPS 窗口。");
            Rule();
            ImGui.BeginDisabled(!config.MeasuredSpots);
            var start = ImGui.GetCursorPosX();
            var labelW = MathF.Min(MathF.Floor(UiTheme.InnerAvailWidth * 0.45f), ImGui.CalcTextSize("空闲手搭在对方身上").X + 12f * Scale);
            var rest = Math.Clamp(config.DpsRestHands, 0, RestingHands.DpsRestNames.Length - 1);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("空闲手搭在对方身上");
            ImGui.SameLine(start + labelW);
            if(UiTheme.Combo("##dpsresthands", ref rest, RestingHands.DpsRestNames, MathF.Max(110f * Scale, UiTheme.InnerAvailWidth - labelW))) {
                config.DpsRestHands = rest;
                changed = true;
            }
            ImGui.EndDisabled();
            Tip(config.MeasuredSpots
                ? "实验性功能。DPS 期间空闲的手自动放置的位置；手动移开后直到本次 DPS 结束都不会再放回。"
                : "请先在「抓取」中启用「适配角色体型」。");
        }
        ImGui.Spacing();
        using(UiTheme.Card("opt_dps_setup", config.PurpleTheme, 12f))
            changed |= setup.Value.Dps(config);
        ImGui.Spacing();
        using(UiTheme.Card("opt_dps_details", config.PurpleTheme, 12f)) {
            DpsSearchBox(UiTheme.InnerAvailWidth);
            ImGui.Spacing();
            changed |= DpsResults(config);
        }
        return changed;
    }

    // ------------------------------------------------------------------ Walking

    private static bool Walking(Settings config) {
        Title("跟随行走", "穿门跨区与牵手跟随行为");
        var changed = false;
        var late = Math.Clamp(config.DelayedFollowSeconds, 0.05f, 1f);
        using(UiTheme.Card("opt_walking", config.PurpleTheme, 12f)) {
            ImGui.BeginDisabled(!config.WalkWithPair);
            changed |= UiTheme.SwitchRow("跟随穿门与跨区", ref config.FollowThroughDoors, "当领路人穿过门、切换区域或使用以太之光时，自动跟随前往。");
            ImGui.EndDisabled();
            Tip(config.WalkWithPair
                ? "角色会自动走过去并在游戏菜单中选择对应路线，仅使用免费路线；手动移动或按 Esc 可随时停止。\n需要双方均开启此项。被你领路的伙伴会收到你的去向。"
                : "请先在主窗「同步」菜单启用「与牵我手的配对玩家一起走」。");
            Rule();
            changed |= UiTheme.SwitchRow("延迟随机跟随（实验性）", ref config.DelayedFollowing, "跟随对方起步、转向和停下时，加入轻微的随机延迟。");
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

    // ------------------------------------------------------------------ Stats & Honorific

    private static readonly string[] HonorificTriggerNames = { "计数增加时显示", "始终依次轮播" };
    private static readonly string[] HonorificPosNames = { "名字上方", "名字下方" };
    private static readonly string[] HonorificGlowNames = { "无", "单色", "渐变样式" };

    private bool Stats(Settings config) {
        Title("本地统计");
        var changed = false;
        using(UiTheme.Card("opt_stats", UiTheme.CurrentDark, 12f)) {
            changed |= UiTheme.SwitchRow("记录统计数据##statson", ref config.StatsOn, "仅保存在本地。关闭后停止计数，保留已有记录。");
            Rule();
            if(UiTheme.SoftButton("statsshow", "查看统计", FontAwesomeIcon.ChartBar)) extras.StatsWindow().TogglePanel(UiPanelState.ButtonCenter);
        }

        Title("Honorific 统计称号", stats.HonorificRuns ? "Honorific 运行中" : "需要运行 Honorific 插件");
        using(UiTheme.Card("opt_honorific", UiTheme.CurrentDark, 12f)) {
            changed |= UiTheme.SwitchRow("将统计显示为称号", ref config.HonorificOn, "通过 Honorific 在名牌上显示勾选的统计数据。任何同步插件中与你同步的玩家都能看到，显示期间会临时替换原称号。");
            if(config.HonorificOn) {
                var s = Scale;
                var start = ImGui.GetCursorPosX();
                var labelW = MathF.Min(MathF.Floor(UiTheme.InnerAvailWidth * 0.42f), ImGui.CalcTextSize("Honorific 赞助者").X + 12f * s);
                var ctrlW = MathF.Max(110f * s, UiTheme.InnerAvailWidth - labelW);
                Rule();
                var trigger = config.HonorificAlways ? 1 : 0;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("显示时机");
                ImGui.SameLine(start + labelW);
                if(UiTheme.Combo("##hon_trigger", ref trigger, HonorificTriggerNames, ctrlW)) { config.HonorificAlways = trigger != 0; changed = true; }
                if(!config.HonorificAlways) {
                    var secs = (float)Math.Clamp(config.HonorificSeconds, 1, 5);
                    if(Slider("显示时长", ref secs, 1f, 5f, " 秒")) { config.HonorificSeconds = (int)MathF.Round(secs); changed = true; }
                }
                Rule();
                var pos = config.HonorificUnder ? 1 : 0;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("称号位置");
                ImGui.SameLine(start + labelW);
                if(UiTheme.Combo("##hon_pos", ref pos, HonorificPosNames, ctrlW)) { config.HonorificUnder = pos != 0; changed = true; }
                Rule();
                changed |= UiTheme.SwitchRow("自定义文字颜色", ref config.HonorificColourOn, "关闭时使用游戏默认称号颜色。");
                if(config.HonorificColourOn) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted("文字颜色");
                    ImGui.SameLine(start + labelW);
                    if(ImGui.ColorEdit3("##hon_color", ref config.HonorificColour, ImGuiColorEditFlags.NoInputs)) changed = true;
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.HonorificColour = SettingsDefaults.HonorificColour; changed = true; }
                }
                Rule();
                var glow = Math.Clamp(config.HonorificGlowKind, 0, HonorificGlowNames.Length - 1);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("描边发光");
                ImGui.SameLine(start + labelW);
                if(UiTheme.Combo("##hon_glow", ref glow, HonorificGlowNames, ctrlW)) { config.HonorificGlowKind = glow; changed = true; }
                if(HonorificPage.ShowsGradient(config)) {
                    changed |= UiTheme.SwitchRow("Honorific 赞助者", ref config.HonorificSupporter, "渐变效果仅对赞助 Honorific 作者的用户开放。");
                    if(config.HonorificSupporter) {
                        var grad = Math.Clamp(config.HonorificGradient + 1, 0, StatTitle.GradientNames.Length - 1);
                        ImGui.AlignTextToFramePadding();
                        ImGui.TextUnformatted("渐变样式");
                        ImGui.SameLine(start + labelW);
                        if(UiTheme.Combo("##hon_grad", ref grad, StatTitle.GradientNames, ctrlW)) { config.HonorificGradient = grad - 1; changed = true; }
                        var mot = Math.Clamp(config.HonorificMotion, 0, StatTitle.Motions.Length - 1);
                        ImGui.AlignTextToFramePadding();
                        ImGui.TextUnformatted("动画效果");
                        ImGui.SameLine(start + labelW);
                        if(UiTheme.Combo("##hon_mot", ref mot, StatTitle.Motions, ctrlW)) { config.HonorificMotion = mot; changed = true; }
                    }
                }
                if(config.HonorificGlowKind == GlowOne || HonorificPage.ShowsTwoColours(config)) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted("发光颜色");
                    ImGui.SameLine(start + labelW);
                    if(ImGui.ColorEdit3("##hon_glow1", ref config.HonorificGlow, ImGuiColorEditFlags.NoInputs)) changed = true;
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.HonorificGlow = SettingsDefaults.HonorificGlow; changed = true; }
                }
                if(HonorificPage.ShowsTwoColours(config)) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted("第二发光颜色");
                    ImGui.SameLine(start + labelW);
                    if(ImGui.ColorEdit3("##hon_glow2", ref config.HonorificGlow2, ImGuiColorEditFlags.NoInputs)) changed = true;
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.HonorificGlow2 = SettingsDefaults.HonorificGlow2; changed = true; }
                }
                Rule();
                changed |= stats.HonorificStats(config);
            }
        }

        ImGui.Spacing();
        Title("重置统计");
        using(UiTheme.Card("opt_stats_reset", UiTheme.CurrentDark, 12f)) {
            if(statsResetStep == 0) {
                ImGui.TextColored(UiTheme.TextMuted, "普通版和 UI 版共用统计数据，清零会同时影响两版。");
                if(UiTheme.SoftButton("statsreset", "重置统计", FontAwesomeIcon.Redo, danger: true)) statsResetStep = 1;
            } else {
                var final = statsResetStep == 2;
                ImGui.TextColored(final ? UiTheme.Danger : UiTheme.Warning, final ? "确定要清零吗？此操作无法撤销。" : "要将所有统计数据清零吗？");
                if(UiTheme.SoftButton(final ? "statsreset2" : "statsreset1", final ? "全部清零" : "是，重置", danger: true)) {
                    if(final) {
                        stats.ResetAll();
                        statsResetStep = 0;
                        if(!extras.IsBlocked()) Say("[Slappy & Grabby] 统计数据已清零。");
                    } else statsResetStep = 2;
                }
                ImGui.SameLine();
                if(UiTheme.SoftButton("statscancel", "取消")) statsResetStep = 0;
            }
        }
        return changed;
    }

    // ------------------------------------------------------------------ Dependencies & Support Diagnostics

    private static readonly string[] Providers = { "Lightless", "PlayerSync", "Snowcloak" };

    private static string Diagnostics(string state, bool autoPair, string detected) {
        var status = state switch {
            "已连接" or "连接中..." or "登录中..." or "离线" or "Slappy 已关闭" or
            "等待你的角色" or "同步服务器地址无效" => state,
            _ => "未连接"
        };
        return $"Slappy & Grabby {PluginInfo.BuildVersion}\n同步：{status}\n自动配对：{(autoPair ? "开" : "关")}\n检测到的联动插件：{detected}";
    }

    private string Summary(Settings c) {
        var state = !c.Enabled ? "Slappy 已关闭" : !c.SyncEnabled ? "离线" : connection.Value.SyncStatus;
        var connected = state == "已连接";
        var report = connection.Value.Report;
        var integrations = !c.AutoPair ? "自动配对已关闭" : !connected ? "离线" :
            Client.IsGPosing || (DateTime.UtcNow - report.At).TotalSeconds > 5 ? "未检测" :
            report.Responded.Count == 0 ? "未检测到" : string.Join("  /  ", report.Responded);
        return Diagnostics(state, c.AutoPair, integrations);
    }

    private bool DependenciesAndDiagnostics(Settings config) {
        Title("Slappy 联动插件", "均为可选插件；未安装时仅对应联动功能不可用");
        using(UiTheme.Card("opt_deps", UiTheme.CurrentDark, 12f))
            Dependencies();

        ImGui.Spacing();
        Title("诊断与支持日志", "反馈问题时使用（不含角色名、同步码与密钥）");
        using(UiTheme.Card("opt_diag", UiTheme.CurrentDark, 12f)) {
            var state = !config.Enabled ? "Slappy 已关闭" : !config.SyncEnabled ? "离线" : connection.Value.SyncStatus;
            var connected = state == "已连接";
            var (direct, auto) = connection.Value.Nearby(connected);
            ImGui.TextColored(connected ? UiTheme.Success : UiTheme.TextMuted, $"同步状态：{state}（附近 {direct + auto} 人：直连 {direct} / 自动 {auto}）");
            var report = connection.Value.Report;
            if(config.AutoPair && connected && !Client.IsGPosing && (DateTime.UtcNow - report.At).TotalSeconds <= 5) {
                var parts = new List<string>(Providers.Length);
                foreach(var name in Providers) {
                    var status = report.Active.Contains(name) ? "活跃" : report.Responded.Contains(name) ? "就绪" : "—";
                    parts.Add($"{name}：{status}");
                }
                ImGui.TextColored(UiTheme.TextMuted, "自动配对提供商：" + string.Join("  ·  ", parts));
            }
            Rule();
            ImGui.TextWrapped("反馈问题时请附上支持日志文件。它记录最近三次会话的操作、异常与修改过的设置，不包含任何角色名、同步码或密钥。遇到问题时可先输入 /slappy mark 打上时间标记。");
            ImGui.Spacing();
            if(UiTheme.SoftButton("saveSupportLog", "保存支持日志", FontAwesomeIcon.Save, primary: true)) {
                supportSaved = "正在保存...";
                if(SupportLog.Now is not { } log) supportSaved = "当前没有可保存的支持日志。";
                else log.Save(connection.Value.SupportHeader(Summary(config)), (path, ex) => {
                    supportSaved = path == null ? $"保存失败：{ex?.Message}" : $"已保存为 {System.IO.Path.GetFileName(path)}。";
                    if(path != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{path}\""));
                });
            }
            Tip("保存为单个脱敏文件并在文件夹中选中显示。");
            ImGui.SameLine();
            if(UiTheme.SoftButton("copyDiagSummary", "复制诊断摘要", FontAwesomeIcon.Copy)) {
                ImGui.SetClipboardText(Summary(config));
                supportSaved = "已复制诊断摘要。";
            }
            Tip("复制版本号、同步状态、自动配对及检测到的同步插件。");
            if(supportSaved.Length > 0) {
                ImGui.Spacing();
                ImGui.TextWrapped(supportSaved);
            }
        }
        return false;
    }

    // ------------------------------------------------------------------ Shared Slider & Nested Types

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

    internal sealed class StatsPage(Action<bool> open, Action reset, Func<HonorificTitle> title) {
        private HonorificPage? honorificPage;
        private int statsResetStep;
        private bool showAdultStats;
        private readonly (int Value, string? Text)[] statNumbers = new (int, string?)[12 + TitleStats.Length];

        internal void CancelReset() => statsResetStep = 0;
        internal void OpenStats() => open(showAdultStats);
        internal void ResetAll() => reset();
        internal bool HonorificRuns => title().Running;

        internal bool HonorificStats(Settings c) {
            honorificPage ??= new HonorificPage(title());
            return honorificPage.Draw(c, ref showAdultStats, PageColour(Page.Walking), PageColour(Page.DPS), statNumbers.AsSpan(^TitleStats.Length));
        }
    }

    internal sealed class DpsSetup(DpsPick dpsPick, TestToy testToy, DpsCommands dpsCommands, DpsPresets dpsPresets,
        DpsPosePage dpsPosePage, CumGroup cumGroup, Window dpsConfigWindow) {
        private static readonly int[] DpsGoOrder = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] SpotNames = { "阴部", "后庭", "口部", "左手", "右手", "胸部" };

        internal void ToggleConfig() {
            if(dpsConfigWindow is PanelWindow p) p.TogglePanel(UiPanelState.ButtonCenter);
            else dpsConfigWindow.Toggle();
        }

        internal bool Dps(Settings config) {
            var changed = false;
            ImGui.Spacing();
            if(SelfLalafell) {
                dpsPick.Cancel();
                testToy.Drop();
                ImGui.TextDisabled("动态插入系统（DPS）不支持拉拉菲尔。");
                return false;
            }
            var available = ImGui.GetContentRegionAvail().X;
            var gap = ImGui.GetStyle().ItemSpacing.X;
            if(!Client.IsGPosing) {
                GroupHeading("与你的目标", Page.DPS);
                var lead = 3.2f * Em;
                var columns = available - lead >= 6 * (4.8f * Em + gap) ? 6 : 3;
                var cell = (available - lead - (columns - 1) * gap) / columns;
                var row = ImGui.GetFrameHeight();
                var left = ImGui.GetCursorPosX();
                for(var role = 0; role < 2; role++) {
                    ImGui.PushID(role);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(PageColour(Page.DPS), role == 0 ? "攻" : "受");
                    if(ImGui.IsItemHovered()) PluginTip.Text(role == 0 ? "你的插入目标的——/slappy top <部位>" : "目标的插入你的——/slappy bot <部位>");
                    for(var n = 0; n < DpsGoOrder.Length; n++) {
                        if(n == 0 || n % columns != 0) ImGui.SameLine();
                        ImGui.SetCursorPosX(left + lead + (n % columns) * (cell + gap));
                        var i = DpsGoOrder[n];
                        if(ImGui.Button(SpotNames[i], new Vector2(cell, row))) dpsCommands.DpsCommand(i, role == 1);
                    }
                    ImGui.PopID();
                }
                ImGui.TextWrapped("先选中一个配对玩家。会先征求对方同意——除非对方已为你允许 DPS。");
                var stopWidth = 6 * Em;
                var groupWidth = available - gap - stopWidth;
                if(ToolButton("停止", FontAwesomeIcon.Stop, stopWidth, Look.Coral)) dpsCommands.DpsStopAll();
                if(ImGui.IsItemHovered()) PluginTip.Text("结束当前所有 DPS 互动。也可使用 /slappy stop。");
                ImGui.SameLine();
                if(ToolButton("切换目标分组", FontAwesomeIcon.Users, groupWidth, PageColour(Page.DPS))) cumGroup.Toggle();
                if(ImGui.IsItemHovered()) PluginTip.Text("将目标加入或移出射精分组。组内无需开始 DPS 即可互相射精（/slappy group）。");
                if(cumGroup.Added > 0) {
                    if(ToolButton("清空分组", FontAwesomeIcon.Times, 12 * Em, Secondary)) cumGroup.Clear();
                    ImGui.SameLine();
                    ImGui.TextDisabled($"已添加 {cumGroup.Added} 人");
                }
            }
            GroupHeading("预设", Page.DPS);
            changed |= dpsPresets.Draw(Scale, (available - gap - PresetSaveWidth) / Scale);
            dpsPosePage.DpsPose();
            return changed;
        }
    }
}
