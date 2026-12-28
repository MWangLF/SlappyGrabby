using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private readonly UiSideTabs sideTabs = new();
    private readonly Dictionary<string, PanelWindow> panels = new();
    private UiPanelState kissPanel = null!;
    private bool focusKiss;

    private bool HideTab(string id) => id == kissPanel.Id
        ? !kissPanel.Docked || !config.Enabled
        : !panels[id].Panel.Docked;

    private void DrawSideTabs() {
        // An owner may finish a session while its window isn't drawing.
        foreach(var panel in panels.Values)
            if(!panel.IsOpen && (panel.Panel.Docked || panel.Panel.Animating)) panel.Panel.Reset();
        if(!kissMode) kissPanel.Reset();
        if(GameGui.GameUiHidden) {
            sideTabs.CancelDrag();
            return;
        }
        if(settingsWindow.VisibleHome is { } home) {
            var id = sideTabs.Draw(home, config.PurpleTheme, HideTab);
            if(id == null) return;
            if(id == kissPanel.Id) RestoreKiss();
            else panels[id].ShowPanel();
            return;
        }
        if(settingsWindow.DrawnMainRect is { } animHome && settingsWindow.Panel.HasMotionThisFrame) {
            sideTabs.CancelDrag();
            var first = ImGui.GetCurrentContext().WindowsActiveCount;
            sideTabs.Draw(animHome, config.PurpleTheme, HideTab, noInputs: true);
            settingsWindow.Panel.ApplyMotionToAttached(first, ImGui.GetCurrentContext().WindowsActiveCount);
            return;
        }
        if(settingsWindow.IsModeTransitionActive && settingsWindow.ModeTransitionContentAlpha > 0.01f) {
            sideTabs.CancelDrag();
            var cur = settingsWindow.ModeTransitionCurrentRect;
            var main = settingsWindow.ModeTransitionMainRect;
            var morphHome = new RectF(cur.Min, new Vector2(cur.Max.X, cur.Min.Y + main.Size.Y));
            sideTabs.Draw(morphHome, config.PurpleTheme, HideTab, noInputs: true, alpha: settingsWindow.ModeTransitionContentAlpha, zTarget: cur);
            return;
        }
        sideTabs.CancelDrag();
    }

    private RectF? TabHome => settingsWindow.PanelVisible && !GameGui.GameUiHidden ? settingsWindow.DockBounds : null;

    private void RestoreKiss() {
        kissPanel.Show(TabHome);
        focusKiss = true;
    }

    internal abstract class PanelWindow : Window {
        protected readonly Plugin plugin;
        internal readonly UiPanelState Panel;
        private IDisposable? themeScope;
        private ImGuiWindowFlags originalFlags;
        private bool flagsOverridden, hostWasFocused;
        protected virtual bool ManageFrontOrder => false;
        internal bool PanelActive => IsOpen && !Panel.Docked;
        internal bool PanelVisible => IsOpen && !Panel.Docked && !Panel.Animating;

        protected PanelWindow(Plugin plugin, string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) : base(name, flags | ImGuiWindowFlags.NoDocking) {
            this.plugin = plugin;
            var separator = name.IndexOf("###", StringComparison.Ordinal);
            var id = separator < 0 ? name : name[(separator + 3)..];
            Panel = new(id, plugin.sideTabs);
            plugin.panels.Add(id, this);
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
            if(IsOpen) Panel.Show(plugin.TabHome, button);
            else OpenIfClosed(button);
            RequestFocus = true;
        }

        internal void TogglePanel(Vector2? button = null) {
            if(PanelVisible || Panel.Opening) Panel.Close();
            else ShowPanel(button);
        }

        public override bool DrawConditions() => IsOpen && !Panel.Docked;

        public override void PreDraw() {
            Panel.BeforeBegin();
            themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true);
            originalFlags = Flags;
            flagsOverridden = Panel.Animating || ManageFrontOrder;
            if(Panel.Animating) Flags |= ImGuiWindowFlags.NoInputs;
            if(ManageFrontOrder) Flags |= ImGuiWindowFlags.NoBringToFrontOnFocus;
        }

        public sealed override void PostDraw() {
            if(flagsOverridden) { Flags = originalFlags; flagsOverridden = false; }
            themeScope?.Dispose();
            themeScope = null;
            if(IsOpen && Panel.AfterEnd(plugin.settingsWindow.DockBounds)) IsOpen = false;
            if(!IsOpen || Panel.Docked) hostWasFocused = false;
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
            UiTheme.SubWindowHeader(title, Panel.Close, icon, doubleClickClose: this is StatsWindow,
                minimize: this is StatsWindow ? null : () => {
                    var (label, glyph) = this switch {
                        IntroWindow => ("引导", FontAwesomeIcon.QuestionCircle),
                        TimelineWindow => ("时间轴", FontAwesomeIcon.Clock),
                        DevWindow => ("开发", FontAwesomeIcon.Wrench),
                        TuningWindow => ("调试", FontAwesomeIcon.SlidersH),
                        DpsDevWindow => ("DPS 测试", FontAwesomeIcon.Tint),
                        DpsWindow => ("DPS", FontAwesomeIcon.Fire),
                        GposeWindow => ("集体动作", FontAwesomeIcon.Camera),
                        LeashPickWindow => ("选绳", FontAwesomeIcon.Link),
                        RpPropsWindow => ("道具", FontAwesomeIcon.GlassMartiniAlt),
                        ToyboxWindow => ("玩具", FontAwesomeIcon.BoxOpen),
                        PerfWindowView => ("性能", FontAwesomeIcon.TachometerAlt),
                        QuickBarWindow => ("快捷栏", FontAwesomeIcon.GripHorizontal),
                        QuickPickWindow => ("选动作", FontAwesomeIcon.PlusSquare),
                        StatusWindow => ("状态", FontAwesomeIcon.CommentDots),
                        _ when this == plugin.balloonWindow => ("气球", UiTheme.BalloonIcon),
                        _ => (title, icon ?? FontAwesomeIcon.Cog),
                    };
                    if(!plugin.settingsWindow.PanelVisible) plugin.settingsWindow.OpenMain();
                    Panel.Dock(label, glyph);
                });
        }
    }
}
