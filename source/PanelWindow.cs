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
        if(GameGui.GameUiHidden || settingsWindow.VisibleHome is not { } home) {
            sideTabs.CancelDrag();
            return;
        }
        var id = sideTabs.Draw(home, config.PurpleTheme, HideTab);
        if(id == null) return;
        if(id == kissPanel.Id) RestoreKiss();
        else panels[id].ShowPanel();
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
        private bool blockedInput;
        internal bool PanelVisible => IsOpen && !Panel.Docked && !Panel.Animating;

        protected PanelWindow(Plugin plugin, string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) : base(name, flags) {
            this.plugin = plugin;
            var separator = name.IndexOf("###", StringComparison.Ordinal);
            var id = separator < 0 ? name : name[(separator + 3)..];
            Panel = new(id, plugin.sideTabs);
            plugin.panels.Add(id, this);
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
            blockedInput = Panel.Animating;
            if(blockedInput) {
                originalFlags = Flags;
                Flags |= ImGuiWindowFlags.NoInputs;
            }
        }

        public sealed override void PostDraw() {
            if(blockedInput) Flags = originalFlags;
            themeScope?.Dispose();
            themeScope = null;
            if(IsOpen && Panel.AfterEnd(plugin.settingsWindow.DockBounds)) IsOpen = false;
        }

        public sealed override void Draw() {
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
                        _ when this == plugin.balloonWindow => ("气球", UiTheme.BalloonIcon),
                        _ => (title, icon ?? FontAwesomeIcon.Cog),
                    };
                    if(!plugin.settingsWindow.PanelVisible) plugin.settingsWindow.OpenMain();
                    Panel.Dock(label, glyph);
                });
        }
    }
}
