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
                    // (GPose: the actor picked's own spots - else yours)
                    var changed = false;
                    if(Client.IsGPosing) {
                        ImGui.TextDisabled(plugin.gposeEditing == 0 ? "你的设置（仅限集体动作）" : $"{plugin.GposeActorName(plugin.gposeEditing)} 的独立设置（仅限集体动作）");
                    }
                    // (hole presets: the three spots saved under a name - loaded again, saved or deleted here)
                    changed |= plugin.HolePresetsBar(s, MathF.Min(200f * s, innerW));
                    ImGui.Spacing();
                    var target = Client.IsGPosing ? plugin.EditingSettings : plugin.config;
                    changed |= plugin.optionsWindow.DpsConfig(target);
                    if(changed) {
                        if(Client.IsGPosing) { if(plugin.gposeEditing != 0) plugin.RebuildStyle(plugin.gposeEditing); }
                        else plugin.Save();
                    }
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
