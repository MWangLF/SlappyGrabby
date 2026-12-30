using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Lets the DPS window switch between editing your own settings and an individual GPose or local actor's.</summary>
internal sealed class DpsProfiles(ActorSettings actorSettings, DpsActors dpsActors, Pairs pairs, Action<nint> rebuildStyle) {
    /// <summary>Whose spots Configure Holes shows: in GPose the actor picked (or you there) - else yours.</summary>
    internal nint HoleActor => actorSettings.EditedActor != 0 && actorSettings.SceneMode ? actorSettings.EditedActor : Client.IsGPosing ? SelfActor()?.Address ?? 0 : Objects.LocalPlayer?.Address ?? 0;

    internal void Refresh(Settings target) {
        if(target != actorSettings.Yours() && actorSettings.EditedActor != 0) rebuildStyle(actorSettings.EditedActor);
    }

    /// <summary>(The DPS settings window, in GPose) whose settings it shows: yours, or one of the actors' here.</summary>
    internal void DrawGposeProfilePicker(float scale) {
        if(!actorSettings.SceneMode) return;
        var me = SelfActor()?.Address ?? 0;
        var actors = dpsActors.DpsPoseActors();
        string NameHere(nint who) { foreach(var (address, name) in actors) if(address == who) return name; return pairs.NameOf(who); }
        if(actorSettings.EditedActor != 0 && !actors.Any(a => a.Address == actorSettings.EditedActor)) actorSettings.Edit(0);
        // (an actor's, not yours: said so, in the theme's rose accent)
        var theirs = actorSettings.EditedActor != 0;
        if(theirs) ImGui.TextColored(UiTheme.Rose, "正在编辑演员："); else ImGui.TextUnformatted("当前编辑：");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(220 * scale);
        if(theirs) { ImGui.PushStyleColor(ImGuiCol.FrameBg, UiTheme.AccentSoft); ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, UiTheme.TileHover); }
        var open = ImGui.BeginCombo("##gposeediting", actorSettings.EditedActor == 0 ? "你" : NameHere(actorSettings.EditedActor) + (actorSettings.HasOwn(actorSettings.EditedActor) ? "" : "（沿用你的设置）"));
        if(theirs) ImGui.PopStyleColor(2);
        if(open) {
            if(ImGui.Selectable("你", actorSettings.EditedActor == 0)) actorSettings.Edit(0);
            foreach(var (address, name) in actors)
                if(ImGui.Selectable($"{name}{(actorSettings.HasOwn(address) ? " *" : "")}##gposeactor{address}", actorSettings.EditedActor == address)) actorSettings.Edit(address);
            ImGui.EndCombo();
        }
        if(ImGui.IsItemHovered()) PluginTip.Text(Client.IsGPosing ? "仅限集体动作：退出集体动作后，对你或演员的 DPS 设置修改将会恢复。\n如需保留，请在选中状态下保存为预设。"
            : "选择编辑你自己的还是某位演员的 DPS 设置。\n演员设置不会自动保存——如需保留，请在选中该演员时保存为预设。");
        ImGui.Spacing();
    }

    /// <summary>Draw the settings picked in the DPS window. An actor's changes go straight onto that actor.</summary>
    internal bool DrawDpsSettingsFor(Func<Settings, bool> draw) {
        var actor = actorSettings.EditedActor;
        if(actor == 0 || !actorSettings.SceneMode || actorSettings.Own(actor) is not { } own) return draw(actorSettings.Yours());
        var changed = draw(own);
        if(changed) rebuildStyle(actor);
        return changed;
    }
}

// The DPS window opens on /slappy dps and can open automatically, but not while Plappy holds you.
// Its "DPS configurations" (top right): DPS itself, your spots, the test prop.
// The DPS window: any shape you drag it to - wider or narrower, taller or shorter, each on its own - at Dalamud's own
// size, as other windows are: nothing in it grows or shrinks. What's in it reflows instead: the spots wrap to fit, the
// settings scroll in whatever height is left.
internal sealed class DpsWindow : PanelWindow {
    private readonly Lazy<DpsPanel> panel;
    private readonly ActorSettings actorSettings;
    private readonly LineUps lineUps;
    private readonly SceneAligns sceneAligns;
    private readonly Scene scene;
    private readonly AnimationSync animationSync;
    private readonly Action save;
    private readonly ActorsPanel actorsPanel;
    private readonly Action<Vector2, Vector2, bool, float> drawGposeDrawer;
    private bool dpsWindowWasIn;
    private float alignDrawerShown;   // (how far out the drawer is: 0 in - 1 out)
    private bool AlignShowing => alignDrawerShown > 0.01f;

    internal DpsWindow(Lazy<DpsPanel> panel, ActorSettings actorSettings, LineUps lineUps, SceneAligns sceneAligns, Scene scene, AnimationSync animationSync,
        Action save, ActorsPanel actorsPanel, Action<Vector2, Vector2, bool, float> drawGposeDrawer)
        : base("DPS###GrabbySlappyDpsWindow", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        this.panel = panel;
        this.actorSettings = actorSettings;
        this.lineUps = lineUps;
        this.sceneAligns = sceneAligns;
        this.scene = scene;
        this.animationSync = animationSync;
        this.save = save;
        this.actorsPanel = actorsPanel;
        this.drawGposeDrawer = drawGposeDrawer;
        Size = new Vector2(540, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(460, 120), MaximumSize = new Vector2(4000, 4000) };
    }

    // (closed - even mid DPS: the align nudge in again; opened again it starts in)
    public override void OnClose() { lineUps.Drawer(false); alignDrawerShown = 0f; actorsPanel.Close(); }

    protected override void DrawPanel() {
        PanelHeader("DPS", Dalamud.Interface.FontAwesomeIcon.Fire);
        UiTheme.PanelRule();
        var body = panel.Value;
        var was = SetZoom(1f);
        var size = ImGui.GetWindowSize();
        try {
            if(body.Draw(ImGui.GetContentRegionAvail().X)) save();
        } finally {
            SetZoom(was);
        }
        var want = actorSettings.Yours().DpsSettingsOpen && body.WantHeight > 0 ? body.WantHeight : ImGui.GetCursorPosY();
        var cap = MathF.Min(780 * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale, ImGui.GetMainViewport().Size.Y * 0.85f);
        var fit = MathF.Min(MathF.Ceiling(want + ImGui.GetStyle().WindowPadding.Y), cap);
        if(MathF.Abs(fit - size.Y) > 0.5f) ImGui.SetWindowSize(new Vector2(size.X, fit));
        DrawAlignDrawer(ImGui.GetWindowPos(), ImGui.GetWindowSize());
        actorsPanel.Draw(ImGui.GetWindowPos(), ImGui.GetWindowSize(), AlignShowing);
        drawGposeDrawer(ImGui.GetWindowPos(), ImGui.GetWindowSize(), AlignShowing, actorsPanel.Bottom);
    }

    /// <summary>(The DPS window, auto align on) the drawer at its left: an arrow tab just under its title bar that slides
    /// it out - your nudge on the line-up's offset, moved and turned. Out by itself when a line-up's done; in again by the
    /// arrow. Drawn in the theme's own colours, as small as what's in it.</summary>
    private void DrawAlignDrawer(Vector2 windowAt, Vector2 windowSize) {
        // (GPose: none - actors are placed there with a posing tool)
        if(Client.IsGPosing) { alignDrawerShown = 0f; return; }
        var posing = false;
        var subject = posing ? sceneAligns.NudgeFor(actorSettings.EditedActor, actorSettings.GposeSelfCopy()?.Address ?? 0) : 0;
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.1f);
        alignDrawerShown = Math.Clamp(alignDrawerShown + (lineUps.DrawerOpen ? dt : -dt) / 0.18f, 0f, 1f);
        var t = alignDrawerShown * alignDrawerShown * (3f - 2f * alignDrawerShown);   // (eased in and out)
        // (sized to what's in it: a title row, four sliders - the labels' width and a slider each)
        var pad = 8f * scale;
        var row = ImGui.GetFrameHeight();
        var gap = style.ItemSpacing.Y;
        var sliderWidth = 110f * scale;
        var labelWidth = ImGui.CalcTextSize("后 / 前").X;
        var panel = pad + sliderWidth + style.ItemInnerSpacing.X + labelWidth + pad;
        var height = pad + row * 5 + gap * 4 + pad;
        var tab = 16f * scale;
        var tabHeight = 40f * scale;
        var width = tab + panel * t;
        // (just under the title bar - where it is whatever's open below)
        var top = windowAt.Y + ImGui.GetFontSize() + style.FramePadding.Y * 2 + 4f * scale;
        // (no room for it on the left - the window near the screen's left edge: on the right instead)
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (tab + panel) < view.Pos.X;
        ImGui.SetNextWindowPos(new Vector2(right ? windowAt.X + windowSize.X : windowAt.X - width, top), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(width, t > 0.01f ? height : tabHeight), ImGuiCond.Always);
        UiTheme.PinToMainViewport();
        using var theme = UiTheme.PushWindow(UiHost.Dark, floating: true);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0, 0, 0, 0));
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking;
        var shown = ImGui.Begin("##dpsaligndrawer", flags);
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        if(!shown) { ImGui.End(); return; }
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetWindowPos();
        var rounding = style.WindowRounding;
        // the panel: sliding out from behind the DPS window - the theme's window colour and border
        var outerCorners = right ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersLeft;
        if(t > 0.01f) {
            var panelAt = at + new Vector2(right ? tab : 0f, 0f);
            var panelEnd = panelAt + new Vector2(panel * t, height);
            draw.AddRectFilled(panelAt, panelEnd, ImGui.GetColorU32(ImGuiCol.WindowBg), rounding, outerCorners);
            if(style.WindowBorderSize > 0) draw.AddRect(panelAt, panelEnd, ImGui.GetColorU32(ImGuiCol.Border), rounding, outerCorners, style.WindowBorderSize);
            // (its content slides with it: out from under the DPS window)
            var x = right ? tab + pad - panel * (1f - t) : pad - panel * (1f - t);
            var ready = posing ? subject != 0 : lineUps.NudgeReady;
            ImGui.SetCursorPos(new Vector2(x, pad));
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("对齐微调");
            if(ImGui.IsItemHovered()) PluginTip.Text(posing ? "在自动对齐的基础上微调所选演员的位置与朝向。"
                : ready ? "在自动对齐的基础上微调你的位置与朝向。" : "仅在 DPS 进行中可用。");
            var changed = false;
            var (by, turn) = posing ? sceneAligns.NudgeOf(subject) : (lineUps.Nudge, lineUps.NudgeTurn);
            ImGui.BeginDisabled(!ready);
            var resetWidth = ImGui.CalcTextSize("重置").X + style.FramePadding.X * 2;
            ImGui.SameLine(x + panel - pad * 2 - resetWidth);
            if(ImGui.Button("重置##alignnudge")) { by = Vector3.Zero; turn = 0f; changed = true; }
            // (as SimpleHeels' own temp offset: dragged - fine, no end to it - or Ctrl + click to type a number)
            void Row(string label, string id, ref float value, float speed, string format) {
                ImGui.SetCursorPosX(x);
                ImGui.SetNextItemWidth(sliderWidth);
                changed |= ImGui.DragFloat($"{label}##{id}", ref value, speed, 0f, 0f, format);
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "左右拖动以调整。", ("加速", "Shift + 拖动"), ("精调", "Alt + 拖动"), ("输入数值", "Ctrl + 左键"));
            }
            Row("下 / 上", "aligny", ref by.Y, 0.05f, "%.2f 厘米");
            Row("后 / 前", "alignz", ref by.Z, 0.05f, "%.2f 厘米");
            Row("左 / 右", "alignx", ref by.X, 0.05f, "%.2f 厘米");
            Row("旋转", "alignturn", ref turn, 0.1f, "%.1f°");
            turn = WrapDegrees(turn);
            ImGui.EndDisabled();
            if(changed && ready && posing) sceneAligns.Nudge(subject, by, turn);
            else if(changed && ready) lineUps.Put(by, turn);
        }
        // the tab: the arrow at the DPS window's edge, at the top - out it points in, in it points out
        var tabAt = at + new Vector2(right ? 0f : width - tab, 0f);
        var tabSize = new Vector2(tab, tabHeight);
        ImGui.SetCursorScreenPos(tabAt);
        if(ImGui.InvisibleButton("##aligndrawertab", tabSize)) lineUps.Drawer(!lineUps.DrawerOpen);
        var hovered = ImGui.IsItemHovered();
        draw.AddRectFilled(tabAt, tabAt + tabSize, ImGui.GetColorU32(hovered ? ImGuiCol.ButtonHovered : ImGuiCol.Button), rounding, outerCorners);
        // (pointing the way it'll go: out, away from the DPS window - in, back toward it)
        var pointsLeft = right ? lineUps.DrawerOpen : !lineUps.DrawerOpen;
        Look.IconText(draw, tabAt + tabSize / 2, pointsLeft ? Dalamud.Interface.FontAwesomeIcon.ChevronLeft : Dalamud.Interface.FontAwesomeIcon.ChevronRight, style.Colors[(int)ImGuiCol.Text], 0.8f);
        if(hovered) PluginTip.Text(lineUps.DrawerOpen ? "隐藏对齐微调" : "对齐微调：在 DPS 期间微调位置与朝向");
        ImGui.End();
    }

    /// <summary>Plappy has its own controls while it holds you, including on entry to GPose.</summary>
    internal void AutoOpen() {
        if(!animationSync.HoldsYou) OpenIfClosed();
    }

    /// <summary>Remember the start even when suppressed, so letting go won't open the window later.</summary>
    internal void Follow(nint self) {
        var inIt = scene.Dps.Has(self);
        if(inIt && !dpsWindowWasIn && actorSettings.Yours().DpsAutoOpen) AutoOpen();
        dpsWindowWasIn = inIt;
    }
}

// Your spots' setup: at Dalamud's own size like the DPS window (nothing grows or shrinks), its dropdowns the same thin
// violet bars; as big as what's open in it.
internal sealed class DpsConfigWindow : PanelWindow {
    public override void PreDraw() {
        base.PreDraw();
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
    }
    protected override void OnPostDrawBeforeTheme() => ImGui.PopStyleColor();
    private readonly DpsSpotPage spots;
    private readonly ActorSettings actorSettings;
    private readonly DpsProfiles profiles;
    private readonly HolePresets presets;
    private readonly HoleSeeThrough seeThrough;
    private readonly TestToy testToy;
    private readonly Action save;

    internal DpsConfigWindow(DpsSpotPage spots, ActorSettings actorSettings, DpsProfiles profiles, HolePresets presets,
        HoleSeeThrough seeThrough, TestToy testToy, Action save)
        : base("部位设置###GrabbySlappyDpsConfig", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        this.spots = spots;
        this.actorSettings = actorSettings;
        this.profiles = profiles;
        this.presets = presets;
        this.seeThrough = seeThrough;
        this.testToy = testToy;
        this.save = save;
        Size = new Vector2(420, 120);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(320, 60), MaximumSize = new Vector2(4000, 4000) };
    }

    public override void OnOpen() => spots.CollapseSpots();

    // (the see-through's only while this window's up)
    public override void OnClose() => seeThrough.Off();

    protected override void DrawPanel() {
        PanelHeader("部位设置", Dalamud.Interface.FontAwesomeIcon.SlidersH);
        UiTheme.PanelRule();
        var was = SetZoom(1f);
        var size = ImGui.GetWindowSize();
        var global = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        // (its width's yours - its height follows what's open, up to most of the screen; past that it scrolls)
        var cap = MathF.Min(780 * global, ImGui.GetMainViewport().Size.Y * 0.85f);
        var childTop = ImGui.GetCursorPosY();
        var want = 0f;
        Look.DpsHeaderStyle(true);
        ImGui.PushItemWidth(MathF.Min(200 * global, ImGui.GetContentRegionAvail().X - 130 * global));
        try {
            if(ImGui.BeginChild("##spotsscroll", new Vector2(0, MathF.Max(ImGui.GetContentRegionAvail().Y, 20 * global)), false)) {
                // (GPose: whose spots - yours or an actor's own, GPose only; presets of them loaded and saved either way)
                actorSettings.FollowGposeTarget();
                // (one row: how see-through the character whose spots these are is drawn - on the right, the test toy, as
                // the DPS window's)
                {
                    var pillHeight = ImGui.GetFrameHeight();
                    var toyLabel = "测试玩具";
                    var toySize = new Vector2(ImGui.CalcTextSize(toyLabel).X + 36 * global, pillHeight);
                    var rowAt = ImGui.GetCursorScreenPos();
                    var full = ImGui.GetContentRegionAvail().X;
                    ImGui.TextUnformatted("透明度");
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(MathF.Max(60 * global, full - ImGui.GetCursorPosX() - toySize.X - 12 * global));
                    var percent = seeThrough.Percent;
                    if(ImGui.SliderFloat("##holeseethrough", ref percent, 0f, 85f, "%.0f%%")) seeThrough.Set(percent);
                    if(ImGui.IsItemHovered()) PluginTip.Text("将角色设为半透明以便调整穴位位置（仅在你本机画面且本窗口打开时生效）。");
                    if(!SelfLalafell || Client.IsGPosing) {   // (as the presets: no DPS for a Lalafell outside GPose)
                        ImGui.SetCursorScreenPos(new Vector2(rowAt.X + full - toySize.X, rowAt.Y));
                        var toyOn = testToy.On;
                        if(Look.ToyButton("holetoy", toyLabel, toySize, toyOn)) testToy.Toggle();
                        if(ImGui.IsItemHovered()) PluginTip.Text(toyOn ? "隐藏测试玩具" : "一个自动移动的测试玩具，仅对你自己可见，你的角色会像面对配对玩家一样做出反应。");
                    }
                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + pillHeight + ImGui.GetStyle().ItemSpacing.Y));
                }
                profiles.DrawGposeProfilePicker(global);
                // (the test toy out: its settings the same dropdown as the DPS window's - the same settings, both at once)
                if(testToy.On && (!SelfLalafell || Client.IsGPosing) && Look.DpsHazardHeader("测试玩具###holetoysettings")) {
                    ImGui.Indent();
                    if(spots.DpsToySettings(actorSettings.Yours())) save();   // (as the DPS window: yours)
                    ImGui.Unindent();
                }
                if(!SelfLalafell || Client.IsGPosing) { presets.Draw(global); ImGui.Spacing(); }
                if(profiles.DrawDpsSettingsFor(spots.DpsConfig)) save();
                want = ImGui.GetCursorPosY();
            }
            ImGui.EndChild();
        } finally {
            ImGui.PopItemWidth();
            Look.DpsHeaderStyle(false);
            SetZoom(was);
        }
        var fit = MathF.Min(MathF.Ceiling(childTop + want + ImGui.GetStyle().WindowPadding.Y), cap);
        if(MathF.Abs(fit - size.Y) > 0.5f) ImGui.SetWindowSize(new Vector2(size.X, fit));
    }
}

// Configure Holes' see-through: the character whose spots are being set (you - in GPose, the actor picked) drawn faded,
// only here (the game's own fade of the model: nothing sent) and only while the window's visibly shown
internal sealed class HoleSeeThrough(ActorSettings actorSettings) {
    private float holeSeeThrough = 0.7f;   // (how solid: 1 not faded at all - 30% see-through to start with)
    private nint holeSeeThroughOn;        // (who's faded now - 0: no one)
    private float priorAlpha, appliedAlpha;

    internal float Percent => (1f - holeSeeThrough) * 100f;
    internal void Set(float percent) => holeSeeThrough = 1f - Math.Clamp(percent, 0f, 85f) / 100f;

    /// <summary>(Every UI frame) the one whose spots these are faded as the slider says while the panel is visible -
    /// whoever was before, or when docked / UI hidden / disabled, restored without overwriting an external fade.</summary>
    internal unsafe void Apply(bool panelVisible, bool enabled) {
        if(!WorldSteady()) { holeSeeThroughOn = 0; return; }
        var who = panelVisible && !GameGui.GameUiHidden && enabled && (!SelfLalafell || Client.IsGPosing) && holeSeeThrough < 0.999f
            ? (actorSettings.SceneMode && actorSettings.EditedActor != 0 ? actorSettings.EditedActor : SelfActor()?.Address ?? 0) : 0;
        if(holeSeeThroughOn != 0 && holeSeeThroughOn != who) Off();
        if(who == 0 || !ObjectAlive(who)) { holeSeeThroughOn = 0; return; }
        // (the character's own fade - the game draws its model from it every frame, so the model's own was put straight back)
        var chara = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)who;
        if(holeSeeThroughOn == 0) priorAlpha = chara->Alpha;
        if(MathF.Abs(chara->Alpha - holeSeeThrough) > 0.005f) chara->Alpha = holeSeeThrough;
        appliedAlpha = chara->Alpha;
        holeSeeThroughOn = who;
    }

    /// <summary>The see-through let go: whoever it faded, restored to priorAlpha unless another fade took over.</summary>
    internal unsafe void Off() {
        var who = holeSeeThroughOn;
        holeSeeThroughOn = 0;
        if(who == 0 || !WorldSteady() || !ObjectAlive(who)) return;
        var chara = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)who;
        if(chara->Alpha == appliedAlpha) chara->Alpha = priorAlpha;
    }
}
