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

    // Keep five spots on one row. Dalamud scales the minimum with the UI.
    private sealed class DpsWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;

        public DpsWindow(Plugin plugin) : base("DPS###GrabbySlappyDpsWindow",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            Size = new Vector2(540, 560);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(440, 260), MaximumSize = new Vector2(4000, 4000) };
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
    private void DrawHolePresetsRow(float scale) {
        var style = ImGui.GetStyle();
        var space = MathF.Floor(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("保存").X - style.FramePadding.X * 2f - style.ItemSpacing.X);
        HolePresetsBar(scale, Math.Clamp(space / scale, 1f, 200f));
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
        public override void OnClose() => plugin.HoleSeeThroughOff();

        private void DrawPreview(float s) {
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = UiTheme.InnerAvailWidth;
            var toy = new Vector2(ImGui.CalcTextSize("测试玩具").X + 22 * s, ImGui.GetFrameHeight());
            var label = ImGui.CalcTextSize("透明度").X + gap;
            var inline = width >= label + 90 * s + gap + toy.X;
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("透明度");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(MathF.Max(1f, width - label - (inline ? toy.X + gap : 0)));
            var percent = (1f - plugin.holeSeeThrough) * 100f;
            if(ImGui.SliderFloat("##holeseethrough", ref percent, 0f, 85f, "%.0f%%"))
                plugin.holeSeeThrough = 1f - Math.Clamp(percent, 0f, 85f) / 100f;
            UiTheme.Hint("临时调整当前编辑角色的透明度，方便定位。仅在此窗口打开时对你可见。");
            if(inline) ImGui.SameLine();
            plugin.settingsWindow.DpsToyButton(toy);
            if(plugin.settingsWindow.DpsToySection()) plugin.Save();
        }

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
                    if(!SelfLalafell && IsOpen) DrawPreview(s);
                    if(!SelfLalafell || Client.IsGPosing) {
                        plugin.DrawHolePresetsRow(s);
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

    private float holeSeeThrough = 0.7f;
    private nint holeSeeThroughOn;
    private float priorAlpha, appliedAlpha;

    // Use the final picker selection for this frame. Leave another fade alone if it took over.
    private unsafe void HoleSeeThroughApply() {
        if(!WorldSteady()) { holeSeeThroughOn = 0; return; }
        var who = dpsConfigWindow.IsOpen && !GameGui.GameUiHidden && mainConfig.Enabled && !SelfLalafell && holeSeeThrough < 0.999f
            ? HoleActor : 0;
        if(holeSeeThroughOn != 0 && holeSeeThroughOn != who) HoleSeeThroughOff();
        if(who == 0 || !ObjectAlive(who)) { holeSeeThroughOn = 0; return; }
        var actor = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)who;
        if(holeSeeThroughOn == 0) priorAlpha = actor->Alpha;
        if(MathF.Abs(actor->Alpha - holeSeeThrough) > 0.005f) actor->Alpha = holeSeeThrough;
        appliedAlpha = actor->Alpha;
        holeSeeThroughOn = who;
    }

    private unsafe void HoleSeeThroughOff() {
        var who = holeSeeThroughOn;
        holeSeeThroughOn = 0;
        if(who == 0 || !WorldSteady() || !ObjectAlive(who)) return;
        var actor = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)who;
        if(actor->Alpha == appliedAlpha) actor->Alpha = priorAlpha;
    }

    /// <summary>Every frame (after the DPS list's made): a DPS you're in just started - the window up.</summary>
    private void DpsWindowFollow(nint self) {
        var inIt = false;
        foreach(var (from, on, _, _) in dpsNow) if(from == self || on == self) { inIt = true; break; }
        if(inIt && !dpsWindowWasIn && config.DpsAutoOpen) dpsWindow.IsOpen = true;
        dpsWindowWasIn = inIt;
    }
}
