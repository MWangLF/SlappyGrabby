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
    private readonly Action<Vector2, Vector2, uint, bool, float> drawGposeDrawer;
    private bool dpsWindowWasIn;
    private float alignDrawerShown, alignTabHeat, alignDrawerContentH;   // (how far out the drawer is: 0 in - 1 out)
    private Vector2 queuedHostPos, queuedHostSize;
    private uint queuedHostId;
    private int queuedHostFrame = -1;

    internal DpsWindow(Lazy<DpsPanel> panel, ActorSettings actorSettings, LineUps lineUps, SceneAligns sceneAligns, Scene scene, AnimationSync animationSync,
        Action save, ActorsPanel actorsPanel, Action<Vector2, Vector2, uint, bool, float> drawGposeDrawer)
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

    protected override bool ManageFrontOrder => true;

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
        queuedHostPos = ImGui.GetWindowPos();
        queuedHostSize = ImGui.GetWindowSize();
        queuedHostId = ImGuiP.GetCurrentWindow().ID;
        queuedHostFrame = ImGui.GetFrameCount();
    }

    /// <summary>Draw all attached DPS side drawers after windows so panel motion/fade applies in lockstep.</summary>
    internal void DrawQueuedDrawers() {
        if(GameGui.GameUiHidden || queuedHostFrame != ImGui.GetFrameCount()) {
            if(!GameGui.GameUiHidden) actorsPanel.DrawExternalWindows();
            return;
        }
        var animating = Panel.HasMotionThisFrame || Panel.Animating;
        var first = ImGui.GetCurrentContext().WindowsActiveCount;
        var alignBottom = DrawAlignDrawer(queuedHostPos, queuedHostSize, queuedHostId, animating);
        actorsPanel.Draw(queuedHostPos, queuedHostSize, queuedHostId, animating, alignBottom);
        drawGposeDrawer(queuedHostPos, queuedHostSize, queuedHostId, animating, MathF.Max(alignBottom, actorsPanel.Bottom));
        if(Panel.HasMotionThisFrame)
            Panel.ApplyMotionToAttached(first, ImGui.GetCurrentContext().WindowsActiveCount);
    }

    /// <summary>Themed frosted side ear tab + seamless concave-shoulder align nudge drawer on the DPS window.</summary>
    private float DrawAlignDrawer(Vector2 windowAt, Vector2 windowSize, uint hostWindowId, bool noInputs) {
        // (GPose: none - actors are placed there with a posing tool)
        if(Client.IsGPosing) { alignDrawerShown = 0f; return 0f; }
        var posing = false;
        var subject = posing ? sceneAligns.NudgeFor(actorSettings.EditedActor, actorSettings.GposeSelfCopy()?.Address ?? 0) : 0;
        var dark = UiHost.Dark;
        var s = UiTheme.Scale;
        var dt = UiTheme.DeltaTime;
        alignDrawerShown = Math.Clamp(alignDrawerShown + (lineUps.DrawerOpen ? dt : -dt) / 0.18f, 0f, 1f);
        var t = alignDrawerShown * alignDrawerShown * (3f - 2f * alignDrawerShown);

        var side = ActorsPanel.DrawerSide(windowAt);
        var right = side > 0;
        var edgeX = right ? windowAt.X + windowSize.X : windowAt.X;
        var pad = MathF.Round(12f * s);
        var headerH = MathF.Round(28f * s);
        var panelW = MathF.Round(272f * s);
        var visibleW = MathF.Round(panelW * t);
        var ready = posing ? subject != 0 : lineUps.NudgeReady;
        var minH = MathF.Round(176f * s);
        var desiredH = alignDrawerContentH > 1f ? MathF.Ceiling(pad + headerH + MathF.Round(8f * s) + alignDrawerContentH + pad) : MathF.Round(210f * s);
        var view = ImGui.GetMainViewport();
        var top = MathF.Floor(windowAt.Y + MathF.Round(24f * s));
        var screenMaxH = MathF.Max(minH, view.Pos.Y + view.Size.Y - top - MathF.Round(16f * s));
        var panelH = Math.Clamp(desiredH, minH, screenMaxH);

        const ImGuiWindowFlags baseFlags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav |
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking;
        var drawerFlags = noInputs ? baseFlags | ImGuiWindowFlags.NoInputs : baseFlags;

        using var theme = UiTheme.PushWindow(dark);
        var panelOn = t > 0.01f;
        var shown = false;
        uint drawerWindowId = 0;

        if(panelOn) {
            var panelX = right ? edgeX : edgeX - visibleW;
            UiTheme.PinToMainViewport();
            ImGui.SetNextWindowPos(UiTheme.Snap(new Vector2(panelX, top)), ImGuiCond.Always);
            ImGui.SetNextWindowSize(new Vector2(MathF.Max(visibleW, 1f), panelH), ImGuiCond.Always);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
            shown = ImGui.Begin("##dpsaligndrawer", drawerFlags);
            ImGui.PopStyleVar(3);

            if(shown) {
                drawerWindowId = ImGuiP.GetCurrentWindow().ID;
                var ctx = ImGui.GetCurrentContext();
                if(!noInputs && !ctx.HoveredWindow.IsNull && UiSideTabs.RootIdOf(ctx.HoveredWindow) == drawerWindowId &&
                   (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) || ImGui.IsMouseClicked(ImGuiMouseButton.Middle))) {
                    UiSideTabs.BringToFrontById(hostWindowId);
                }
                ActorsPanel.DrawerKeepAboveId(hostWindowId);

                var draw = ImGui.GetWindowDrawList();
                var at = ImGui.GetWindowPos();
                var rounding = MathF.Round(10f * s);
                var parentR = MathF.Round(10f * s);
                var shoulderMax = MathF.Round(10f * s);
                var shoulderTop = Math.Clamp(at.Y - (windowAt.Y + parentR), 0f, shoulderMax);
                var shoulderBot = Math.Clamp((windowAt.Y + windowSize.Y - parentR) - (at.Y + panelH), 0f, shoulderMax);

                draw.PushClipRectFullScreen();
                ActorsPanel.DrawDrawerShell(draw, edgeX, at.Y, at.Y + panelH, visibleW, side, shoulderTop, shoulderBot, rounding, 1f, t);
                draw.PopClipRect();

                var contentAlpha = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
                var slideX = right ? pad - panelW * (1f - t) : pad;
                var innerW = MathF.Floor(panelW - pad * 2f);
                ImGui.PushStyleVar(ImGuiStyleVar.Alpha, contentAlpha);
                if(noInputs) { ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f); ImGui.BeginDisabled(); }
                try {
                    var (by, turn) = posing ? sceneAligns.NudgeOf(subject) : (lineUps.Nudge, lineUps.NudgeTurn);
                    var changed = false;

                    // Header bar
                    var headY = MathF.Floor(pad);
                    var headMid = MathF.Floor(at.Y + headY + headerH * 0.5f);
                    var btnSide = MathF.Round(22f * s);
                    UiTheme.DrawIcon(draw, Dalamud.Interface.FontAwesomeIcon.ArrowsAlt, new Vector2(at.X + slideX + MathF.Round(8f * s), headMid), ready ? UiTheme.Highlight : UiTheme.TextMuted);
                    var titleX = at.X + slideX + MathF.Round(22f * s);
                    const string titleText = "对齐微调";
                    var titleSz = ImGui.CalcTextSize(titleText);
                    draw.AddText(UiTheme.Snap(new Vector2(titleX, headMid - titleSz.Y * 0.5f)), ImGui.GetColorU32(UiTheme.Text), titleText);
                    ImGui.SetCursorPos(new Vector2(slideX, headY));
                    ImGui.Dummy(new Vector2(titleX - (at.X + slideX) + titleSz.X, headerH));
                    UiTheme.Hint(posing ? "在自动对齐的基础上微调所选演员的位置与朝向。"
                        : ready ? "在自动对齐的基础上微调你的位置与朝向。" : "仅在 DPS 进行中可用（需启用 SimpleHeels）。");

                    ImGui.BeginDisabled(!ready);
                    ImGui.SetCursorPos(new Vector2(slideX + innerW - btnSide * 2f - MathF.Round(4f * s), headY + MathF.Floor((headerH - btnSide) * 0.5f)));
                    if(UiTheme.ToolButton("alignnudge_reset", Dalamud.Interface.FontAwesomeIcon.Undo, "重置本次微调（保留自动对齐结果）", btnSide)) {
                        by = Vector3.Zero;
                        turn = 0f;
                        changed = true;
                    }
                    ImGui.EndDisabled();

                    ImGui.SetCursorPos(new Vector2(slideX + innerW - btnSide, headY + MathF.Floor((headerH - btnSide) * 0.5f)));
                    if(UiTheme.ToolButton("align_collapse", right ? Dalamud.Interface.FontAwesomeIcon.ChevronLeft : Dalamud.Interface.FontAwesomeIcon.ChevronRight, "收起对齐微调", btnSide))
                        lineUps.Drawer(false);

                    var ruleY = MathF.Floor(at.Y + pad + headerH + MathF.Round(2f * s));
                    draw.AddLine(new Vector2(at.X + slideX, ruleY), new Vector2(at.X + slideX + innerW, ruleY), ImGui.GetColorU32(UiTheme.Separator), 1f);

                    // Controls card inside fixed-width scroll area so slide-out never squishes card width
                    var bodyTop = pad + headerH + MathF.Round(8f * s);
                    var bodyH = MathF.Max(24f, panelH - bodyTop - pad);
                    ImGui.SetCursorPos(new Vector2(slideX, bodyTop));
                    if(UiTheme.BeginScrollArea("##align_drawer_scroll", new Vector2(innerW, bodyH), out _, shadowPad: MathF.Round(6f * s))) {
                        var yStart = ImGui.GetCursorPosY();
                        using(UiTheme.Card("align_drawer_card", dark, padding: 10f)) {
                            var cardW = UiTheme.InnerAvailWidth;
                            var labelW = MathF.Round(54f * s);
                            var ctrlW = MathF.Max(70f * s, cardW - labelW);
                            ImGui.BeginDisabled(!ready);
                            void Row(string label, string id, ref float value, float speed, string format) {
                                var rowX = ImGui.GetCursorPosX();
                                ImGui.AlignTextToFramePadding();
                                ImGui.TextColored(UiTheme.TextSoft, label);
                                ImGui.SameLine(rowX + labelW);
                                ImGui.SetNextItemWidth(ctrlW);
                                changed |= ImGui.DragFloat($"##{id}", ref value, speed, 0f, 0f, format);
                                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { value = 0f; changed = true; }
                                UiTheme.Hint(ready ? "左右拖动调整，Shift 加速，Alt 精调。\nCtrl + 左键输入数值，右键归零。" : "仅在 DPS 进行中可用（需启用 SimpleHeels）。");
                            }
                            Row("下 / 上", "aligny", ref by.Y, 0.05f, "%.2f 厘米");
                            Row("后 / 前", "alignz", ref by.Z, 0.05f, "%.2f 厘米");
                            Row("左 / 右", "alignx", ref by.X, 0.05f, "%.2f 厘米");
                            Row("旋转", "alignturn", ref turn, 0.1f, "%.1f°");
                            turn = WrapDegrees(turn);
                            ImGui.EndDisabled();
                            if(!ready) {
                                ImGui.Spacing();
                                ImGui.TextColored(UiTheme.TextMuted, "参与 DPS 后可调节（需 SimpleHeels）");
                            }
                        }
                        var measured = ImGui.GetCursorPosY() - yStart + MathF.Round(8f * s);
                        if(measured > 1f) alignDrawerContentH = measured;
                    }
                    UiTheme.EndScrollArea();

                    if(changed && ready && posing) sceneAligns.Nudge(subject, by, turn);
                    else if(changed && ready) lineUps.Put(by, turn);
                } finally {
                    if(noInputs) { ImGui.EndDisabled(); ImGui.PopStyleVar(); }
                    ImGui.PopStyleVar();
                }
            }
            ImGui.End();
        }

        // Frosted side ear tab (top position, above Actors ear tab)
        var tabW = MathF.Round(30f * s);
        var earPad = MathF.Round(4f * s);
        var halfH = MathF.Round(16f * s);
        var anchorX = edgeX + side * visibleW;
        var anchorY = MathF.Floor(top + MathF.Round(20f * s));
        var boxMin = new Vector2(right ? anchorX : anchorX - tabW, anchorY - halfH);
        var boxMax = boxMin + new Vector2(tabW, halfH * 2f);
        var winMin = UiTheme.Snap(boxMin - new Vector2(right ? 0f : earPad, earPad));
        var winMax = new Vector2(MathF.Ceiling(boxMax.X + (right ? earPad : 0f)), MathF.Ceiling(boxMax.Y + earPad));

        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(winMin, ImGuiCond.Always);
        ImGui.SetNextWindowSize(winMax - winMin, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        var tabShown = ImGui.Begin("##dpsaligntab", drawerFlags);
        ImGui.PopStyleVar(4);

        if(tabShown) {
            ActorsPanel.DrawerKeepAboveId(shown ? drawerWindowId : hostWindowId);
            var tabDraw = ImGui.GetWindowDrawList();
            bool hovered = false;
            if(!noInputs) {
                var hitId = ImGui.GetID("##aligndrawertab");
                var hit = new ImRect(winMin, winMax);
                hovered = ImGuiP.ItemAdd(hit, hitId) && ImGuiP.ItemHoverable(hit, hitId);
                if(hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) lineUps.Drawer(!lineUps.DrawerOpen);
            }
            var targetHeat = hovered ? 1f : 0f;
            alignTabHeat += (targetHeat - alignTabHeat) * (1f - MathF.Exp(-15.7f * dt));

            tabDraw.PushClipRectFullScreen();
            var anchor = new Vector2(anchorX, anchorY);
            UiSideTabs.DrawEarFace(tabDraw, anchor, side, alignTabHeat, 1f);
            var badgeCenter = anchor + new Vector2(side * 15.5f * s, 0f);
            var badgeR = 11.2f * s * (1f + 0.06f * alignTabHeat);
            UiSideTabs.DrawFrostedBadge(tabDraw, badgeCenter, badgeR, alignTabHeat, 1f);
            var pointsLeft = right ? lineUps.DrawerOpen : !lineUps.DrawerOpen;
            var icon = lineUps.DrawerOpen
                ? (pointsLeft ? Dalamud.Interface.FontAwesomeIcon.ChevronLeft : Dalamud.Interface.FontAwesomeIcon.ChevronRight)
                : Dalamud.Interface.FontAwesomeIcon.ArrowsAlt;
            var iconColor = UiTheme.Mix(ready ? UiTheme.Highlight : UiTheme.TextMuted, UiTheme.OnAccent, alignTabHeat);
            UiSideTabs.DrawBadgeIcon(tabDraw, icon, badgeCenter, 13.0f, 1f, iconColor);
            tabDraw.PopClipRect();

            if(hovered) UiTheme.CursorHint(lineUps.DrawerOpen ? "收起对齐微调" : "对齐微调 · 在 DPS 期间微调位置与朝向");
        }
        ImGui.End();

        return shown ? top + panelH : 0f;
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
