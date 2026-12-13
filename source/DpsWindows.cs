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

        public DpsWindow(Plugin plugin) : base("DPS###GrabbySlappyDpsWindow", ImGuiWindowFlags.NoCollapse) {
            this.plugin = plugin;
            Size = new Vector2(540, 560);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(380, 260), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        public override void Draw() {
            if(plugin.settingsWindow.DrawDpsWindow(ImGui.GetContentRegionAvail().X)) plugin.Save();
        }
    }

    // Your spots' setup: freely resizable window with crisp native fonts and scrolling.
    private sealed class DpsConfigWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;

        public DpsConfigWindow(Plugin plugin) : base("部位设置###GrabbySlappyDpsConfig", ImGuiWindowFlags.NoCollapse) {
            this.plugin = plugin;
            Size = new Vector2(440, 460);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(340, 220), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        public override void OnOpen() { plugin.optionsWindow.collapseSpots = true; }

        public override void Draw() {
            var global = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            SettingsWindow.DpsHeaderStyle(true);
            ImGui.PushItemWidth(MathF.Min(200 * global, MathF.Max(120 * global, ImGui.GetContentRegionAvail().X - 130 * global)));
            try {
                if(plugin.optionsWindow.DpsConfig(plugin.config)) plugin.Save();
            } finally {
                ImGui.PopItemWidth();
                SettingsWindow.DpsHeaderStyle(false);
            }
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
