using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Shared UI host for theme preference, main window docking bounds, and docked side tabs.</summary>
internal static class UiHost {
    private static Settings? config;
    internal static Settings Config => config!;
    internal static bool Dark => config?.PurpleTheme ?? true;
    internal static SettingsWindow? MainWindow { get; set; }
    internal static readonly UiSideTabs SideTabs = new();
    internal static readonly Dictionary<string, PanelWindow> Panels = new(StringComparer.Ordinal);
    internal static UiPanelState KissPanel { get; private set; } = new("GrabbySlappyKiss", SideTabs);
    internal static bool FocusKiss { get; set; }

    internal static void Bind(Settings mainConfig) {
        config = mainConfig;
        MainWindow = null;
        Panels.Clear();
        SideTabs.CancelDrag();
        KissPanel = new("GrabbySlappyKiss", SideTabs);
        FocusKiss = false;
    }

    internal static void Reset() {
        MainWindow = null;
        Panels.Clear();
        SideTabs.CancelDrag();
        KissPanel.Reset();
        FocusKiss = false;
    }

    private static bool HideTab(string id) => id == KissPanel.Id
        ? !KissPanel.Docked || config is not { Enabled: true }
        : !Panels.TryGetValue(id, out var panel) || !panel.Panel.Docked;

    internal static RectF? TabHome => MainWindow is { PanelVisible: true } && !GameGui.GameUiHidden ? MainWindow.DockBounds : null;

    internal static void RestoreKiss() {
        KissPanel.Show(TabHome);
        FocusKiss = true;
    }

    internal static void DrawSideTabs(bool kissMode) {
        // An owner may finish a session while its window isn't drawing.
        foreach(var panel in Panels.Values)
            if(!panel.IsOpen && (panel.Panel.Docked || panel.Panel.Animating)) panel.Panel.Reset();
        if(!kissMode) KissPanel.Reset();
        if(GameGui.GameUiHidden || MainWindow is not { } main) {
            SideTabs.CancelDrag();
            return;
        }
        var dark = Dark;
        if(main.VisibleHome is { } home) {
            var id = SideTabs.Draw(home, dark, HideTab);
            if(id == null) return;
            if(id == KissPanel.Id) RestoreKiss();
            else if(Panels.TryGetValue(id, out var target)) target.ShowPanel();
            return;
        }
        if(main.DrawnMainRect is { } animHome && main.Panel.HasMotionThisFrame) {
            SideTabs.CancelDrag();
            var first = ImGui.GetCurrentContext().WindowsActiveCount;
            SideTabs.Draw(animHome, dark, HideTab, noInputs: true);
            main.Panel.ApplyMotionToAttached(first, ImGui.GetCurrentContext().WindowsActiveCount);
            return;
        }
        if(main.IsModeTransitionActive && main.ModeTransitionContentAlpha > 0.01f) {
            SideTabs.CancelDrag();
            var cur = main.ModeTransitionCurrentRect;
            var mainRect = main.ModeTransitionMainRect;
            var morphHome = new RectF(cur.Min, new Vector2(cur.Max.X, cur.Min.Y + mainRect.Size.Y));
            SideTabs.Draw(morphHome, dark, HideTab, noInputs: true, alpha: main.ModeTransitionContentAlpha, zTarget: cur);
            return;
        }
        SideTabs.CancelDrag();
    }
}

/// <summary>Base themed window with main-viewport pinning, NoDocking isolation, and side-tab docking support.</summary>
internal abstract class PanelWindow : Window {
    internal readonly UiPanelState Panel;
    private IDisposable? themeScope;
    private ImGuiWindowFlags originalFlags;
    private bool flagsOverridden, hostWasFocused;
    protected virtual bool ManageFrontOrder => false;
    internal bool PanelActive => IsOpen && !Panel.Docked;
    internal bool PanelVisible => IsOpen && !Panel.Docked && !Panel.Animating;

    protected PanelWindow(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) : base(name, flags | ImGuiWindowFlags.NoDocking) {
        var separator = name.IndexOf("###", StringComparison.Ordinal);
        var id = separator < 0 ? name : name[(separator + 3)..];
        Panel = new(id, UiHost.SideTabs);
        UiHost.Panels[id] = this;
        AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
        ForceMainWindow = true;
        DisableFadeInFadeOut = true;
    }

    // Automatic opens must not pull an already docked window out of its tab.
    internal void OpenIfClosed(Vector2? button = null) {
        if(IsOpen) return;
        Panel.Open(button);
        IsOpen = true;
    }

    internal void ShowPanel(Vector2? button = null) {
        if(IsOpen) Panel.Show(UiHost.TabHome, button);
        else OpenIfClosed(button);
        RequestFocus = true;
    }

    internal void TogglePanel(Vector2? button = null) {
        if(PanelVisible || Panel.Opening) Panel.Close();
        else ShowPanel(button);
    }

    public override bool DrawConditions() => IsOpen && !Panel.Docked;

    public override void PreDraw() {
        UiTheme.PinToMainViewport();
        Panel.BeforeBegin();
        themeScope = UiTheme.PushWindow(UiHost.Dark, panel: true);
        originalFlags = Flags;
        flagsOverridden = Panel.Animating || ManageFrontOrder;
        if(Panel.Animating) Flags |= ImGuiWindowFlags.NoInputs;
        if(ManageFrontOrder) Flags |= ImGuiWindowFlags.NoBringToFrontOnFocus;
    }

    protected virtual void OnPostDrawBeforeTheme() { }
    protected virtual void OnPostDrawAfterEnd() { }

    public sealed override void PostDraw() {
        OnPostDrawBeforeTheme();
        if(flagsOverridden) { Flags = originalFlags; flagsOverridden = false; }
        themeScope?.Dispose();
        themeScope = null;
        if(IsOpen && Panel.AfterEnd(UiHost.MainWindow?.DockBounds)) IsOpen = false;
        if(!IsOpen || Panel.Docked) hostWasFocused = false;
        OnPostDrawAfterEnd();
    }

    private void UpdateHostFrontOrder() {
        var win = ImGuiP.GetCurrentWindow();
        var ctx = ImGui.GetCurrentContext();
        var rootId = win.ID;
        bool focused = !ctx.NavWindow.IsNull && UiSideTabs.RootIdOf(ctx.NavWindow) == rootId;
        bool hovered = !ctx.HoveredWindow.IsNull && UiSideTabs.RootIdOf(ctx.HoveredWindow) == rootId;
        bool clicked = hovered && (ImGui.IsMouseClicked(ImGuiMouseButton.Left)
            || ImGui.IsMouseClicked(ImGuiMouseButton.Right)
            || ImGui.IsMouseClicked(ImGuiMouseButton.Middle));
        bool moving = !ctx.MovingWindow.IsNull && UiSideTabs.RootIdOf(ctx.MovingWindow) == rootId;
        bool shouldRaise = clicked || moving || win.Appearing || (focused && !hostWasFocused);
        hostWasFocused = focused;
        if(shouldRaise) ImGuiP.BringWindowToDisplayFront(win);
    }

    public sealed override void Draw() {
        if(ManageFrontOrder) UpdateHostFrontOrder();
        using var content = Panel.BeginContent();
        DrawPanel();
    }

    protected abstract void DrawPanel();

    protected void PanelHeader(string title, FontAwesomeIcon? icon = null) {
        var isStats = GetType().Name == "StatsWindow";
        UiTheme.SubWindowHeader(title, Panel.Close, icon, doubleClickClose: isStats,
            minimize: isStats ? null : () => {
                var (label, glyph) = GetType().Name switch {
                    "IntroWindow" => ("引导", FontAwesomeIcon.QuestionCircle),
                    "TimelineWindow" => ("时间轴", FontAwesomeIcon.Clock),
                    "DevWindow" => ("开发", FontAwesomeIcon.Wrench),
                    "TuningWindow" => ("调试", FontAwesomeIcon.SlidersH),
                    "DpsDevWindow" => ("DPS 测试", FontAwesomeIcon.Tint),
                    "DpsWindow" => ("DPS", FontAwesomeIcon.Fire),
                    "DpsConfigWindow" => ("部位", FontAwesomeIcon.SlidersH),
                    "GposeWindow" => ("集体动作", FontAwesomeIcon.Camera),
                    "PropsWindow" => ("道具", FontAwesomeIcon.GlassMartiniAlt),
                    "ToyboxWindow" => ("玩具", FontAwesomeIcon.BoxOpen),
                    "RemoteToyWindow" => ("遥控", FontAwesomeIcon.MobileAlt),
                    "PairPermissionsWindow" => ("权限", FontAwesomeIcon.UserShield),
                    "PerfWindowView" => ("性能", FontAwesomeIcon.TachometerAlt),
                    "QuickBarWindow" => ("快捷栏", FontAwesomeIcon.GripHorizontal),
                    "QuickPickWindow" => ("选动作", FontAwesomeIcon.PlusSquare),
                    "StatusWindow" => ("状态", FontAwesomeIcon.CommentDots),
                    "GamesWindow" => ("小游戏", FontAwesomeIcon.Gamepad),
                    "CardMenuWindow" => ("纸牌", FontAwesomeIcon.Clone),
                    "BoardMenuWindow" => ("棋盘", FontAwesomeIcon.Chess),
                    "FireMenuWindow" => ("烟花", FontAwesomeIcon.Fire),
                    "OwedWindow" => ("筹码", FontAwesomeIcon.Coins),
                    "RaceMenuWindow" => ("赛车", FontAwesomeIcon.FlagCheckered),
                    _ when Panel.Id == "GrabbySlappyBalloons" => ("气球", UiTheme.BalloonIcon),
                    _ when Panel.Id == "GrabbySlappyLeashPick" => ("选绳", FontAwesomeIcon.Link),
                    _ when Panel.Id == "GrabbySlappyLeashes" => ("牵引绳", FontAwesomeIcon.Link),
                    _ => (title, icon ?? FontAwesomeIcon.Cog),
                };
                if(UiHost.MainWindow is { PanelVisible: false } main) main.OpenMain();
                Panel.Dock(label, glyph);
            });
    }
}
