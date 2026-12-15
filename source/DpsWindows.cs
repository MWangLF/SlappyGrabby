using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// The DPS window: up for both of you whenever a DPS starts (and on /slappy dps) - who with, the sound, the jiggle, the
// dangling limbs. Its "DPS configurations" (top right): DPS itself, your spots, the test prop.
public sealed partial class Plugin {
    internal Window dpsWindow = null!, dpsConfigWindow = null!;
    private bool dpsWindowWasIn;

    // The DPS window: any shape you drag it to - wider or narrower, taller or shorter, each on its own - at Dalamud's own
    // size, as other windows are: nothing in it grows or shrinks. What's in it reflows instead: the spots wrap to fit, the
    // settings scroll in whatever height is left.
    private sealed class DpsWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;

        public DpsWindow(Plugin plugin) : base("DPS###GrabbySlappyDpsWindow",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            Size = new Vector2(540, 560);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(380, 260), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        public override void Draw() {
            var s = UiScale;
            UiTheme.SubWindowHeader("DPS（18+）", () => IsOpen = false, Dalamud.Interface.FontAwesomeIcon.Fire);
            UiTheme.PanelRule();
            var avail = ImGui.GetContentRegionAvail();
            if(UiTheme.BeginScrollArea("##dps_win_body", new Vector2(avail.X, MathF.Max(20f, avail.Y)), out var innerW, shadowPad: MathF.Round(8f * s))) {
                if(plugin.settingsWindow.DrawDpsWindow(innerW)) plugin.Save();
            }
            UiTheme.EndScrollArea();
        }
    }

    // HolePresetsBar draws its own Save button and takes an unscaled combo width.
    private void DrawHolePresetsRow(float scale, bool showConfigure) {
        var style = ImGui.GetStyle();
        var gap = style.ItemSpacing.X;
        var padding = style.FramePadding.X * 2f;
        var space = MathF.Floor(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("保存").X - padding - gap);
        var configureWidth = MathF.Ceiling(ImGui.CalcTextSize("配置穴").X + padding + gap);
        var inline = showConfigure && space - configureWidth >= 110f * scale;
        var comboWidth = MathF.Floor(space - (inline ? configureWidth : 0f));
        HolePresetsBar(scale, Math.Clamp(comboWidth / scale, 1f, 200f));
        if(!showConfigure) return;
        if(inline) ImGui.SameLine();
        if(ImGui.Button("配置穴##gposeholes")) dpsConfigWindow.Toggle();
    }

    // Your spots' setup: freely resizable window with crisp native fonts and scrolling.
    private sealed class DpsConfigWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;

        public DpsConfigWindow(Plugin plugin) : base("部位设置###GrabbySlappyDpsConfig",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            Size = new Vector2(440, 460);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(340, 220), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        public override void OnOpen() { plugin.optionsWindow.collapseSpots = true; }

        public override void Draw() {
            var s = UiScale;
            UiTheme.SubWindowHeader("部位设置", () => IsOpen = false, Dalamud.Interface.FontAwesomeIcon.SlidersH);
            UiTheme.PanelRule();
            var avail = ImGui.GetContentRegionAvail();
            if(UiTheme.BeginScrollArea("##dps_cfg_body", new Vector2(avail.X, MathF.Max(20f, avail.Y)), out var innerW, shadowPad: MathF.Round(8f * s))) {
                SettingsWindow.DpsHeaderStyle(true);
                ImGui.PushItemWidth(MathF.Min(200 * s, MathF.Max(120 * s, innerW - 130 * s)));
                try {
                    plugin.FollowGposeTarget();
                    plugin.DrawGposeProfilePicker(s);
                    if(!SelfLalafell || Client.IsGPosing) {
                        plugin.DrawHolePresetsRow(s, showConfigure: false);
                        ImGui.Spacing();
                    }
                    if(plugin.DrawDpsSettingsFor(plugin.optionsWindow.DpsConfig)) plugin.Save();
                } finally {
                    ImGui.PopItemWidth();
                    SettingsWindow.DpsHeaderStyle(false);
                }
            }
            UiTheme.EndScrollArea();
        }
    }

    /// <summary>Every frame (after the DPS list's made): a DPS you're in just started - the window up.</summary>
    private void DpsWindowFollow(nint self) {
        var inIt = false;
        foreach(var (from, on, _, _) in dpsNow) if(from == self || on == self) { inIt = true; break; }
        if(inIt && !dpsWindowWasIn && config.DpsAutoOpen) dpsWindow.IsOpen = true;
        dpsWindowWasIn = inIt;
    }
}
