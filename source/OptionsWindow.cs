using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.GposeActions;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

/// <summary>One hand's strokes in a hand DPS (HandDps.cs).</summary>
public sealed class HandStroke {
    public float Speed = 80f;     // strokes a minute
    public float Amount = 0.6f;   // how much of the shaft each goes along (0.1 - 1)
    public int From;              // where round it: 0 the side (where the arm comes from), 1 the top, 2 underneath
    public float Left, Up;        // moved off the shaft: left / right, up / down of it (metres)
    public float FingerLeft, FingerHigh, FingerForward;   // fingering, moved off her pussy: toward her left / right, up / down her, her front / her back (metres, 5 cm at most)
    public float Thick;           // the shaft taken as this much thicker for the grip (metres, on its radius)
    public int Thumb;             // the thumb toward: 0 the tip, 1 the base
    public int Motion;                // on a penis: 0 by itself (tapped if it's the flaccid one), 1 always stroked, 2 always tapped
    public float PatSpeed = 60f;      // a flaccid penis: pats a minute
    public float PatStrength = 0.5f;  // ...how hard (0.1 - 1)
    public float PatTurn, PatTilt, PatRoll;    // ...the hand turned round them (from their left / right), tilted, rolled (degrees)
    public float PatLeft, PatUp, PatForward;   // ...the hand moved: toward their left / up / out in front (metres)
    public float ElbowStroke, ElbowFinger, ElbowPat;   // the elbow swung round the arm's line - stroking, fingering, tapping (degrees; HandDpsEdit.cs)
}

/// <summary>Draws audio toggles, volume sliders, and hearing distance controls in the settings window.</summary>
internal static class SoundOptions {
    internal static bool Sound(Settings config) {
        var changed = false;
        ImGui.Spacing();
        changed |= UiToggle("牵引绳 / 链子音效##snd", ref config.SoundLeash);
        ImGui.Indent();
        ImGui.BeginDisabled(!config.SoundLeash);
        changed |= UiToggle("移动时的链条碰撞声##snd", ref config.SoundChainMoving);
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("链条牵引绳摆动时（行走、跳舞）的轻脆碰撞声。\n关闭时仅保留扣上、抖动和猛拉音效。");
        ImGui.SetNextItemWidth(220 * Scale);
        var leashPercent = (int)MathF.Round(config.SoundLeashVolume * 100);
        if(ImGui.SliderInt("牵引绳音量##snd", ref leashPercent, 0, 200, "%d%%")) { config.SoundLeashVolume = leashPercent / 100f; changed = true; }
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("牵引绳音效音量，会与下方的主音量滑块相乘。");
        ImGui.EndDisabled();
        ImGui.Unindent();
        changed |= UiToggle("拍打音效##snd", ref config.SoundSlaps);
        changed |= UiToggle("亲吻音效##snd", ref config.SoundKiss);
        if(AdultOptions.AdultShown(config)) {
            changed |= UiToggle("DPS（18+）音效##snd", ref config.SoundDps);
            if(ImGui.IsItemHovered()) PluginTip.Text("叫声、撞击、吮吸与干呕。");
            ImGui.Indent();
            ImGui.BeginDisabled(!config.SoundDps);
            changed |= UiToggle("其他配对的 DPS 音效##snd", ref config.SoundDpsOthers);
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("听到附近与你无关的其他配对之间的 DPS 音效。\n关闭时仅能听到你自己的场景音效。");
            ImGui.EndDisabled();
            ImGui.Unindent();
        }
        ImGui.Spacing();
        ImGui.SetNextItemWidth(220 * Scale);
        var percent = (int)MathF.Round(config.SoundVolume * 100);
        if(ImGui.SliderInt("音量##snd", ref percent, 0, 200, "%d%%")) { config.SoundVolume = percent / 100f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("在游戏自带音效音量的基础上按比例叠加。");
        ImGui.SetNextItemWidth(220 * Scale);
        var meters = (int)MathF.Round(config.SoundDistance);
        if(ImGui.SliderInt("可听距离##snd", ref meters, 5, 35, "%d 米")) { config.SoundDistance = meters; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("距离摄像机的最大可听距离，声音会随距离逐渐减弱。");
        ImGui.TextDisabled("当游戏后台静音生效时（系统设置 > 声音设置）也会自动静音。");
        return changed;
    }
}

/// <summary>Draws the DPS facial expression toggles, style pickers, tongue angles, and drool spot pickers.</summary>
internal sealed class FaceRows(Drool drool, FluidPick fluidPick) {
    /// <summary>The DPS window's Facial expressions section.</summary>
    internal bool DrawFaces(Settings config) {
        var changed = UiToggle("动态表情##faceson", ref config.FacesOn);
        ImGui.SameLine(130 * UiScale);
        ImGui.SetNextItemWidth(160 * UiScale);
        if(!config.FacesOn) ImGui.BeginDisabled();
        var percent = Math.Clamp(config.FaceStrength, 0f, 1.5f) * 100f;
        if(ImGui.SliderFloat("##facestrength", ref percent, 0f, 150f, "%.0f%%")) { config.FaceStrength = Math.Clamp(percent / 100f, 0f, 1.5f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.FacesOn), nameof(Settings.FaceStrength));
        ImGui.AlignTextToFramePadding();
        changed |= DrawFaceRole(config, "攻方", ref config.FaceGiverStyle, ref config.FaceGiverTongue, nameof(Settings.FaceGiverStyle), nameof(Settings.FaceGiverTongue));
        changed |= DrawFaceRole(config, "受方", ref config.FaceStyle, ref config.FaceTongue, nameof(Settings.FaceStyle), nameof(Settings.FaceTongue));
        ImGui.SetCursorPosX(90 * UiScale);
        ImGui.SetNextItemWidth(160 * UiScale);
        changed |= ImGui.SliderFloat("舌头上下##facetonguelift", ref config.FaceTongueLift, -TongueLiftMost, TongueLiftMost, "%+.0f\u00b0");
        changed |= ResetIcon(config, nameof(Settings.FaceTongueLift));
        ImGui.SetCursorPosX(90 * UiScale);
        ImGui.SetNextItemWidth(160 * UiScale);
        changed |= ImGui.SliderFloat("舌头左右##facetongueside", ref config.FaceTongueSide, -TongueLiftMost, TongueLiftMost, "%+.0f\u00b0");
        changed |= ResetIcon(config, nameof(Settings.FaceTongueSide));
        ImGui.SetCursorPosX(90 * UiScale);
        changed |= UiToggle("口水##reactive", ref config.FaceDrool);
        changed |= ResetIcon(config, nameof(Settings.FaceDrool));
        if(config.FaceDrool && config.FacesOn) {
            drool.Shown();
            ImGui.SetCursorPosX(90 * UiScale);
            changed |= DrawDroolPick(config, false);
            ImGui.SameLine();
            changed |= DrawDroolPick(config, true);
        }
        if(!config.FacesOn) ImGui.EndDisabled();
        return changed;
    }

    private bool DrawDroolPick(Settings config, bool tongue) {
        var yours = fluidPick.FluidYours(config);
        var who = fluidPick.FluidPickWho(yours);
        var active = drool.PickingSpot(who, tongue);
        var label = tongue ? "选择舌尖位置" : "选择嘴唇位置";
        ImGui.PushID(label);
        ImGui.BeginDisabled(who == 0 || !config.Enabled || LalaGuard(who));
        if(Look.ToolButton(active ? "取消" : label,active ? Dalamud.Interface.FontAwesomeIcon.Times : Dalamud.Interface.FontAwesomeIcon.Crosshairs,
            ImGui.GetFontSize()*8.5f,Look.PanelAccent,active:active)) {
            if(active) drool.StopPicking(); else drool.PickSpot(who, tongue, yours);
        }
        if(ImGui.IsItemHovered()) PluginTip.Show(label,"标记点会随皮肤一起移动。",(active ? "取消选取" : "选取位置","左键"));
        var reset = ResetIcon(config, tongue ? nameof(Settings.FaceTongueRest) : nameof(Settings.FaceLipRest));
        if(reset) drool.StopPicking();
        ImGui.EndDisabled();
        ImGui.PopID();
        return reset;
    }

    private bool DrawFaceRole(Settings config, string label, ref int id, ref bool tongue, string styleKey, string tongueKey) {
        var changed = false;
        ImGui.PushID(styleKey);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.SameLine(90 * UiScale);
        ImGui.SetNextItemWidth(200 * UiScale);
        var current = ReactiveStyle(id);
        if(ImGui.BeginCombo("##style", current?.Name ?? "自动")) {
            for(var i = 0; i < ExprStyleNames.Length; i++) {
                var choice = i == 0 ? 0 : ExprStyles[i - 1].Id;
                var selected = (current?.Id ?? 0) == choice;
                if(ImGui.Selectable(ExprStyleNames[i], selected)) {
                    PickFaceStyle(choice, ref id, ref tongue);
                    changed = true;
                }
                if(selected) ImGui.SetItemDefaultFocus();
            }
            ImGui.EndCombo();
        }
        changed |= ResetIcon(config, styleKey);
        ImGui.SetCursorPosX(90 * UiScale);
        changed |= UiToggle("吐舌##reactive", ref tongue);
        changed |= ResetIcon(config, tongueKey);
        ImGui.PopID();
        return changed;
    }
}

/// <summary>Caches FFXIV equipment items by slot, facewear, smallclothes entries, and dye colors from Lumina sheets.</summary>
internal sealed class Wearables {
    private Dictionary<int, List<(uint Id, string Name)>>? wearables;     // per slot, by name
    private Dictionary<uint, string>? wearableNames;
    private List<(byte Id, string Name, Vector4 Colour)>? dyes;

    internal string? Name(uint item) => wearableNames?.GetValueOrDefault(item);
    internal ReadOnlySpan<(byte Id, string Name, Vector4 Colour)> Dyes => CollectionsMarshal.AsSpan(dyes);
    internal ReadOnlySpan<(uint Id, string Name)> InSlot(int slot) => CollectionsMarshal.AsSpan(wearables?.GetValueOrDefault(slot));

    internal (Dictionary<int, List<(uint Id, string Name)>>? BySlot, Dictionary<uint, string>? Names) ForCages() {
        LoadWearables();
        return (wearables, wearableNames);
    }

    /// <summary>The game's clothes per slot and its dyes, read once.</summary>
    internal void LoadWearables() {
        if(wearables != null) return;
        var bySlot = new Dictionary<int, List<(uint, string)>>();
        foreach(var (slot, _) in Undressing.Rows) bySlot[slot] = new List<(uint, string)>();
        var names = new Dictionary<uint, string>();
        var dyeList = new List<(byte, string, Vector4)>();
        try {
            foreach(var item in Data.GetExcelSheet<Lumina.Excel.Sheets.Item>()) {
                if(item.RowId == 0 || item.EquipSlotCategory.ValueNullable is not { } category) continue;
                var name = item.Name.ExtractText();
                if(name.Length == 0) continue;
                void Add(int slot) { bySlot[slot].Add((item.RowId, name)); names[item.RowId] = name; }
                if(category.Head == 1) Add(3);
                else if(category.Body == 1) Add(4);
                else if(category.Gloves == 1) Add(5);
                else if(category.Legs == 1) Add(7);
                else if(category.Feet == 1) Add(8);
                else if(category.Ears == 1) Add(9);
                else if(category.Neck == 1) Add(10);
                else if(category.Wrists == 1) Add(11);
                else if(category.FingerR == 1 || category.FingerL == 1) { Add(12); Add(14); }
            }
            // (facewear: its own sheet - kept apart from the items' ids)
            foreach(var glasses in Data.GetExcelSheet<Lumina.Excel.Sheets.Glasses>()) {
                if(glasses.RowId == 0) continue;
                var name = glasses.Name.ExtractText();
                if(name.Length > 0) bySlot[UndressFacewear].Add((glasses.RowId, name));
            }
            foreach(var list in bySlot.Values) list.Sort((a, b) => string.Compare(a.Item2, b.Item2, StringComparison.OrdinalIgnoreCase));
            // (Glamourer's own "Smallclothes (NPC)" - not an item in the game's list: its made-up id for each slot, first in the list)
            foreach(var slot in new[] { 3, 4, 5, 7, 8 }) {
                var smallclothes = UndressSmallclothesId(slot);
                bySlot[slot].Insert(0, (smallclothes, UndressSmallclothes));
                names[smallclothes] = UndressSmallclothes;
            }
            foreach(var stain in Data.GetExcelSheet<Lumina.Excel.Sheets.Stain>()) {
                if(stain.RowId == 0 || stain.RowId > byte.MaxValue) continue;
                var name = stain.Name.ExtractText();
                if(name.Length == 0) continue;
                var c = stain.Color;
                dyeList.Add(((byte)stain.RowId, name, new Vector4(((c >> 16) & 0xFF) / 255f, ((c >> 8) & 0xFF) / 255f, (c & 0xFF) / 255f, 1f)));
            }
        } catch(Exception ex) {
            Log.Warning($"[undress] the game's clothes couldn't be read: {ex}");
        }
        wearables = bySlot;
        wearableNames = names;
        dyes = dyeList;
    }
}

// The options window (the cog in the main window's title bar).
internal sealed partial class OptionsWindow : Window {
    public override void PreDraw() => ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
    public override void PostDraw() => ImGui.PopStyleColor();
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

    internal OptionsWindow(Settings mainConfig, Keys keys, KeyConditions keyConditions, GhostPicture ghosts, OwnToys ownToys,
        PluginLinks pluginLinks, Lazy<SettingsConnection> connection, StatsPage stats, UndressPage undress,
        DpsSpotPage spots, DpsDropdowns dropdowns, DpsPages dpsPages, Lazy<DpsSetup> setup, ActorSettings actorSettings,
        DpsProfiles dpsProfiles, TestToy testToy, Action save, Action<Settings> updateKeyCapture, Action<int, int, float> bindingButton)
        : base("Slappy & Grabby - 设置###GrabbySlappyOptions") {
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
        Size = new Vector2(1040, 620);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(360, 240), MaximumSize = new Vector2(4000, 4000) };
        Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    private static float Scale => UiScale;
    public override void OnOpen() {
        told = SupportSettings.Of(mainConfig);
        spots.CollapseSpots();
        search = indexed = string.Empty;
        resetPage = null;
        drawer = modified = false;
        pendingReset = null;
        detailChanges.Clear();
        scrollTop = true;
    }

    public void ShowKeys() { IsOpen = true; Navigate(Page.Keybinds); }

    // ---------------------------------------------------------------- stats

    internal sealed class StatsPage(Action<bool> open, Action reset, Func<HonorificTitle> title) {
        private HonorificPage? honorificPage;
        private int statsResetStep;   // (the reset: 0 not asked, 1 asked once, 2 asked twice)
        private bool showAdultStats;
        private readonly (int Value, string? Text)[] statNumbers = new (int, string?)[12 + TitleStats.Length];   // (the Honorific page's after the statistics')

        internal void CancelReset() => statsResetStep = 0;
        internal void OpenStats() => open(showAdultStats);

        internal bool HonorificRuns => title().Running;

        internal bool HonorificStats(Settings c) {
            honorificPage ??= new HonorificPage(title());
            return honorificPage.Draw(c, ref showAdultStats, PageColour(Page.Walking), PageColour(Page.DPS), statNumbers.AsSpan(^TitleStats.Length));
        }

        private string StatNumber(int slot, int value) {
            ref var entry = ref statNumbers[slot];
            if(entry.Text == null || entry.Value != value) entry = (value,value.ToString("N0"));
            return entry.Text;
        }

        internal void Stats(Settings c) {
            var width = ImGui.GetContentRegionAvail().X;
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var half = (width-gap)/2;
            var both = AdultOptions.AdultShown(c);
            if(both) {
                if(ToolButton("SFW",FontAwesomeIcon.HandHoldingHeart,half,PageColour(Page.Walking),active: !showAdultStats)) showAdultStats = false;
                ImGui.SameLine();
                if(ToolButton("NSFW",FontAwesomeIcon.Fire,half,PageColour(Page.DPS),active: showAdultStats)) showAdultStats = true;
            }

            var rows = both && showAdultStats ? StatsWindow.nsfw : StatsWindow.sfw;
            var draw = ImGui.GetWindowDrawList();
            var labelWidth = 0f;
            var numberWidth = 0f;
            for(var i=0; i<rows.Length; i++) {
                var row = rows[i];
                labelWidth = MathF.Max(labelWidth,ImGui.CalcTextSize(row.What).X + 2.6f*Em);
                Measure(StatNumber(2*i,row.Given(c)),row.GivenLabel);
                var taken = row.Taken(c);
                if(taken >= 0) Measure(StatNumber(2*i+1,taken),row.TakenLabel);
            }
            void Measure(string value, string caption) {
                numberWidth = MathF.Max(numberWidth,MathF.Max(ImGui.CalcTextSize(value).X,ImGui.CalcTextSize(caption).X)+Em);
            }
            var stacked = width < labelWidth + 2*numberWidth;
            var size = new Vector2(width,(stacked ? 4.3f : 3.0f)*Em);
            for(var i=0; i<rows.Length; i++) {
                var row = rows[i];
                var top = ImGui.GetCursorScreenPos();
                ImGui.Dummy(size);
                if(!ImGui.IsItemVisible()) continue;
                draw.AddRectFilled(top,top+size,ImGui.GetColorU32(Theme(ImGuiCol.FrameBg) with { W = 0.32f }),0.35f*Em);
                var y = stacked ? 0.9f*Em : size.Y/2;
                Look.IconText(draw,top+new Vector2(Em,y),row.Icon,row.Colour,1f);
                draw.AddText(top+new Vector2(2*Em,y-Em/2),ImGui.GetColorU32(TextColour),row.What);
                var start = stacked ? 0 : labelWidth;
                var cell = (width-start)/2;
                var taken = row.Taken(c) >= 0;
                Number(start + cell*(taken ? 0.5f : 1),statNumbers[2*i].Text!,row.GivenLabel);
                if(taken) Number(start + cell*1.5f,statNumbers[2*i+1].Text!,row.TakenLabel);

                void Number(float x,string text,string label) {
                    var baseline = size.Y-2.4f*Em;
                    draw.AddText(top+new Vector2(x-ImGui.CalcTextSize(text).X/2,baseline),ImGui.GetColorU32(TextColour),text);
                    draw.AddText(top+new Vector2(x-ImGui.CalcTextSize(label).X/2,baseline+1.12f*Em),ImGui.GetColorU32(Secondary),label);
                }
            }

            ImGui.Spacing();
            ImGui.Separator();
            if(statsResetStep == 0) {
                if(ToolButton("重置统计",FontAwesomeIcon.Redo,width,Look.Coral)) statsResetStep = 1;
            } else {
                ImGui.TextWrapped(statsResetStep == 1 ? "要将 SFW 和 NSFW 的所有统计数据清零吗？" : "此操作会永久清空全部统计计数，确定继续吗？");
                if(ConfirmReset(statsResetStep == 1 ? "是，重置" : "全部清零",out var cancel)) {
                    if(statsResetStep == 1) statsResetStep = 2;
                    else { reset(); statsResetStep = 0; Say("[Slappy & Grabby] 统计已清零。"); }
                }
                if(cancel) statsResetStep = 0;
            }
        }
    }

    // ---------------------------------------------------------------- consent

    private static readonly string[] ConsentModes = { "Dalamud 弹出提示", "居中弹窗" };
    private static readonly string[] ConsentSounds = { "无", "音效 1", "音效 2", "音效 3", "音效 4", "音效 5", "音效 6", "音效 7", "音效 8",
                                                       "音效 9", "音效 10", "音效 11", "音效 12", "音效 13", "音效 14", "音效 15", "音效 16" };

    // ---------------------------------------------------------------- DPS (the dynamic penetration system)

    internal sealed class DpsSetup(DpsPick dpsPick, TestToy testToy, DpsCommands dpsCommands, DpsPresets dpsPresets,
        DpsPosePage dpsPosePage, CumGroup cumGroup, Window dpsConfigWindow) {
        // (the order they're listed in)
        private static readonly int[] DpsGoOrder = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] SpotNames = { "阴部", "后庭", "口部", "左手", "右手", "胸部" };

        internal void ToggleConfig() => dpsConfigWindow.Toggle();

        internal bool Dps(Settings config) {
            var changed = false;
            ImGui.Spacing();
            if(SelfLalafell) {
                // (none of it for a Lalafell: nothing to set up, nothing shown)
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
                    ImGui.TextColored(PageColour(Page.DPS),role == 0 ? "攻" : "受");
                    if(ImGui.IsItemHovered()) PluginTip.Text(role == 0 ? "你的插入目标的——/slappy top <部位>" : "目标的插入你的——/slappy bot <部位>");
                    for(var n = 0; n < DpsGoOrder.Length; n++) {
                        if(n == 0 || n % columns != 0) ImGui.SameLine();
                        ImGui.SetCursorPosX(left + lead + (n % columns) * (cell + gap));
                        var i = DpsGoOrder[n];
                        if(ImGui.Button(SpotNames[i],new Vector2(cell,row))) dpsCommands.DpsCommand(i,role == 1);
                    }
                    ImGui.PopID();
                }
                ImGui.TextWrapped("先选中一个配对玩家。会先征求对方同意——除非对方已为你允许 DPS。");
                var stopWidth = 6 * Em;
                var groupWidth = available - gap - stopWidth;
                if(ToolButton("停止",FontAwesomeIcon.Stop,stopWidth,Look.Coral)) dpsCommands.DpsStopAll();
                if(ImGui.IsItemHovered()) PluginTip.Text("结束当前所有 DPS 互动。也可使用 /slappy stop。");
                ImGui.SameLine();
                if(ToolButton("切换目标分组",FontAwesomeIcon.Users,groupWidth,PageColour(Page.DPS))) cumGroup.Toggle();
                if(ImGui.IsItemHovered()) PluginTip.Text("将目标加入或移出射精分组。组内无需开始 DPS 即可互相射精（/slappy group）。");
                if(cumGroup.Added > 0) {
                    if(ToolButton("清空分组",FontAwesomeIcon.Times,12*Em,Secondary)) cumGroup.Clear();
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

/// <summary>Draws collapsible DPS settings headers with active-state highlighting, search filtering, and section resets.</summary>
internal sealed class DpsDropdowns(ActorSettings actorSettings) {
    internal readonly record struct Header(int Number, string Title, bool IsNew = false, FontAwesomeIcon ResetIcon = FontAwesomeIcon.Redo);

    private int dpsDetail = -1;
    private bool dpsResetDone;   // (a dropdown's Reset clicked: saved like any change)
    private (int Results, bool Refresh, bool Expand)? filter;

    internal void Filter(int results, bool refresh, bool expand) => filter = (results, refresh, expand);
    internal void EndFilter() => filter = null;

    internal int SelectDetail(int detail) {
        var previous = dpsDetail;
        dpsDetail = detail;
        return previous;
    }

    internal bool TakeReset() {
        var reset = dpsResetDone;
        dpsResetDone = false;
        return reset;
    }

    // The hand editor supplies its own header and colour.
    internal bool DpsSection(Settings config, int index, string label, bool lit, Vector4? litColour = null, bool isNew = false) =>
        Open(config, new(index, label, isNew), lit, litColour);

    /// <summary>One of the DPS settings' sections: its bar (lit while in use) - or, the window showing one at a time,
    /// whether it's the one picked.</summary>
    internal bool Open(Settings config, Header header, bool lit, Vector4? litColour = null) {
        var (index, label, isNew, icon) = header;
        if(dpsDetail >= 0) return index == dpsDetail;
        if(filter is { } search) {
            if((search.Results & (1 << index)) == 0) return false;
            if(search.Refresh) ImGui.SetNextItemOpen(search.Expand, ImGuiCond.Always);
        }
        var colour = litColour ?? new Vector4(0.75f, 0.25f, 0.55f, 0.85f);
        if(lit) {
            ImGui.PushStyleColor(ImGuiCol.Header, colour);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, colour * new Vector4(1.12f, 1.12f, 1.12f, 1f));
        }
        var open = ImGui.CollapsingHeader(label, ImGuiTreeNodeFlags.AllowItemOverlap);   // (Reset over its bar: clicked, not the bar)
        if(lit) ImGui.PopStyleColor(2);
        var barMin = ImGui.GetItemRectMin();
        var barMax = ImGui.GetItemRectMax();
        // (new: a yellow "NEW!" at the bar's far right)
        if(isNew) {
            const string tag = "新!";
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            var size = ImGui.CalcTextSize(tag);
            ImGui.GetWindowDrawList().AddText(new Vector2(max.X - size.X - ImGui.GetStyle().FramePadding.X * 2, min.Y + (max.Y - min.Y - size.Y) / 2), 0xFF33DDFF, tag);
        }
        // (open: Reset at the bar's far right - everything in it back to as it comes)
        if(open && DpsSectionHasReset(index)) {
            var back = ImGui.GetCursorScreenPos();
            var same = DpsSectionIsDefault(index, config, actorSettings.MineToo);
            const string word = "重置";
            var h = barMax.Y - barMin.Y - 4 * Scale;
            var w = ImGui.CalcTextSize(word).X + 36 * Scale;
            var right = barMax.X - (isNew ? ImGui.CalcTextSize("新!").X + ImGui.GetStyle().FramePadding.X * 3 : ImGui.GetStyle().FramePadding.X);
            ImGui.SetCursorScreenPos(new Vector2(right - w, barMin.Y + 2 * Scale));
            ImGui.BeginDisabled(same);
            if(Look.ActionButton($"##dpsreset{index}", icon, word,
                new Vector2(w, h), false, PanelAccent, PanelSelection)) {
                DpsSectionReset(index, config, actorSettings.MineToo);
                dpsResetDone = true;
            }
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                PluginTip.Text(same ? "此分区全部为默认值" : "将此分区全部恢复默认值");
            ImGui.SetCursorScreenPos(back);
        }
        return open;
    }
}

/// <summary>Renders the collapsible DPS configuration sections and tracks which ones are currently active.</summary>
internal sealed class DpsPages(Settings mainConfig, ActorSettings actorSettings, DpsSession dps, HandDpsEdit handDpsEdit,
    HandDps dpsHands, Oral oral, Climaxes climaxes, Func<bool> sequenceOn, DpsSoundRows soundRows, Jets jets, FluidPick fluidPick,
    Drips drips, KeptFluid keptFluid, FaceRows faceRows, DpsShaftPage shaft, DpsSpotPage spots, DpsDropdowns dropdowns) {
    private readonly struct Activity {
        internal bool TakingLow { get; }
        internal bool Low { get; }
        internal bool GivingHand { get; }
        internal bool GivingTits { get; }
        internal bool Hand { get; }
        internal bool Tits { get; }
        internal bool Mouth { get; }
        internal bool Any => Low || Hand || Tits || Mouth;

        internal Activity(DpsSpotPage spots, DpsSession dps, Oral oral) {
            TakingLow = spots.TakingIn(0) || spots.TakingIn(1);
            var givingLow = dps.GivingIn(0) || dps.GivingIn(1);
            Low = TakingLow || givingLow;
            GivingHand = dps.GivingIn(DpsLeftHand) || dps.GivingIn(DpsRightHand);
            GivingTits = dps.GivingIn(DpsTits);
            Hand = GivingHand || spots.TakingIn(DpsLeftHand) || spots.TakingIn(DpsRightHand);
            Tits = GivingTits || spots.TakingIn(DpsTits);
            Mouth = spots.TakingIn(2) || dps.GivingIn(2) || oral.LickingNow();
        }
    }

    private readonly record struct Section(DpsDropdowns.Header Header, Func<Activity, bool> Lit, Func<Settings, bool> Draw);
    private Section[]? sections;

    // The numbers tie each header to its search results and resets, regardless of display order.
    private Section[] MakeSections() => [
        new(new(17, "音效###dpssounds", IsNew: true), now => now.Any || climaxes.ClimaxOn || sequenceOn(), DpsSoundsBody),
        new(new(3, "晃动###dpsjiggle"), now => now.Low, DrawJiggle),
        new(new(4, "隆起###dpsbulge"), now => now.TakingLow, DrawBulge),
        new(new(5, "口交###dpsblowjob"), _ => spots.TakingIn(2) && !oral.LickingNow(), DrawBlowjob),
        new(new(16, "乳交###dpstitjob", IsNew: true), _ => spots.TakingIn(DpsTits), DrawTitjob),
        new(new(15, "舔穴（阴部 / 后庭）###dpslicking", IsNew: true), _ => oral.LickingNow(), DrawLicking),
        new(new(6, "后庭###dpsbutthole"), _ => spots.TakingIn(1), DrawAnus),
        new(new(7, "阴部###dpspussy"), _ => spots.TakingIn(0), DrawPussy),
        new(new(8, "面部表情###dpsfaces", IsNew: true), now => now.Low || dps.GivingIn(2) || now.GivingHand || now.GivingTits, faceRows.DrawFaces),
        new(new(10, "卡点位置（实验性）###dpsknot"), now => now.TakingLow, KnotRows.DrawKnot),
        new(new(14, "高潮###dpsclimax", IsNew: true), _ => climaxes.ClimaxOn, DrawClimax),
        new(new(18, "液体###dpsliquids", IsNew: true), _ => jets.JetsBusy, DrawLiquids),
        // Stroking or sucking someone else alone leaves this one unlit.
        new(new(12, "射精###dpscum"), now => drips.DripTestBusy || climaxes.ClimaxOn || now.Low || now.GivingHand || dps.GivingIn(2) || now.GivingTits, CumSettings),
        new(new(13, "柱体###dpspenis"), _ => climaxes.ClimaxOn, shaft.PenisSettings),
        new(new(11, "布娃娃###dpsdangle"), _ => false, DrawDangling),
    ];

    internal bool DpsSections(Settings config) {
        var changed = handDpsEdit.HandDpsSettings(config, Scale);
        changed |= dropdowns.TakeReset();
        var now = new Activity(spots, dps, oral);
        sections ??= MakeSections();
        foreach(var section in sections) {
            if(!dropdowns.Open(config, section.Header, section.Lit(now))) continue;
            ImGui.Indent();
            changed |= section.Draw(config);
            ImGui.Unindent();
        }
        changed |= dropdowns.TakeReset();
        return changed;
    }

    private static bool DrawJiggle(Settings config) {
        var changed = false;
        JiggleSettings(config);
        var styles = JigglePartStyles(config);
        // (every part's style at once - each can still be changed on its own, on its row)
        var same = styles[0] == styles[1] && styles[1] == styles[2];   // (the belly's in Bulge)
        // (the word over the sliders, the dropdown over the parts' own dropdowns)
        ImGui.SetCursorPosX(110 * Scale);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("风格");
        ImGui.SameLine(110 * Scale + 160 * Scale + 4 * Scale);
        ImGui.SetNextItemWidth(90 * Scale);
        if(ImGui.BeginCombo("##jigglestyleall", same ? JiggleStyleNames[styles[0]] : "混合")) {
            for(var n = 0; n < JiggleStyleNames.Length; n++)
                if(ImGui.Selectable(JiggleStyleNames[n], same && styles[0] == n)) { for(var j = 0; j < 3; j++) styles[j] = n; changed = true; }
            ImGui.EndCombo();
        }
        changed |= ResetIcon(config, $"{nameof(Settings.JigglePartStyle)}[0]", $"{nameof(Settings.JigglePartStyle)}[1]", $"{nameof(Settings.JigglePartStyle)}[2]");
        for(var j = 0; j < 3; j++) {
            changed |= UiToggle($"{JiggleNames[j]}##jiggle{j}", ref config.JiggleOn![j]);
            ImGui.SameLine(110 * Scale);
            ImGui.SetNextItemWidth(160 * Scale);
            var percent = config.JiggleStrength![j] * 100f;
            if(ImGui.SliderFloat($"##jigglestrength{j}", ref percent, 0f, JiggleMostOf(j) * 100f, "%.0f%%")) { config.JiggleStrength[j] = Math.Clamp(percent / 100f, 0f, JiggleMostOf(j)); changed = true; }
            // (how this part jiggles)
            ImGui.SameLine(0, 4 * Scale);
            ImGui.SetNextItemWidth(90 * Scale);
            var style = styles[j];
            if(ImGui.Combo($"##jigglestyle{j}", ref style, JiggleStyleNames, JiggleStyleNames.Length)) { styles[j] = style; changed = true; }
            changed |= ResetIcon(config, $"{nameof(Settings.JiggleOn)}[{j}]", $"{nameof(Settings.JiggleStrength)}[{j}]", $"{nameof(Settings.JigglePartStyle)}[{j}]");
        }
        changed |= UiToggle("身体反应##react", ref config.ReactOn);
        ImGui.SameLine(110 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var reactPercent = config.ReactStrength * 100f;
        if(ImGui.SliderFloat("##reactstrength", ref reactPercent, 0f, 300f, "%.0f%%")) { config.ReactStrength = Math.Clamp(reactPercent / 100f, 0f, 3f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.ReactOn), nameof(Settings.ReactStrength));
        return changed;
    }

    private static bool DrawBulge(Settings config) {
        var changed = false;
        const int belly = 3;
        changed |= UiToggle($"{JiggleNames[belly]}##jiggle{belly}", ref config.JiggleOn![belly]);
        ImGui.SameLine(110 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var bellyPercent = config.JiggleStrength![belly] * 100f;
        if(ImGui.SliderFloat($"##jigglestrength{belly}", ref bellyPercent, 0f, JiggleMostOf(belly) * 100f, "%.0f%%")) { config.JiggleStrength[belly] = Math.Clamp(bellyPercent / 100f, 0f, JiggleMostOf(belly)); changed = true; }
        changed |= ResetIcon(config, $"{nameof(Settings.JiggleOn)}[3]", $"{nameof(Settings.JiggleStrength)}[3]");
        // (the belly: from how deep in it starts, to how deep it's all the way)
        var depthFrom = config.BellyDepthFrom * 100f;
        var depthTo = config.BellyDepthTo * 100f;
        ImGui.SetCursorPosX(110 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("##bellyfrom", ref depthFrom, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthFrom = Math.Clamp(depthFrom / 100f, 0f, BellyDeepest); if(config.BellyDepthTo < config.BellyDepthFrom + 0.01f) config.BellyDepthTo = MathF.Min(config.BellyDepthFrom + 0.01f, BellyDeepest); changed = true; }
        ImGui.SameLine(0, 4 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("深度##bellyto", ref depthTo, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthTo = Math.Clamp(depthTo / 100f, 0f, BellyDeepest); if(config.BellyDepthFrom > config.BellyDepthTo - 0.01f) config.BellyDepthFrom = MathF.Max(config.BellyDepthTo - 0.01f, 0f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.BellyDepthFrom), nameof(Settings.BellyDepthTo));
        return changed;
    }

    private static bool DrawBlowjob(Settings config) {
        var changed = false;
        // (the head bobbing on it by itself: how fast, from how far in to how far)
        changed |= UiToggle("头部起伏##oralbob", ref config.OralBob);
        if(ImGui.IsItemHovered()) PluginTip.Text("口交时头部自动前后起伏。配对玩家会看到你的设置。");
        if(!config.OralBob) ImGui.BeginDisabled();
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var bobSpeed = Math.Clamp(config.OralBobSpeed, 10f, 120f);
        if(ImGui.SliderFloat("##oralbobspeed", ref bobSpeed, 10f, 120f, "%.0f 次/分")) { config.OralBobSpeed = Math.Clamp(bobSpeed, 10f, 120f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.OralBob), nameof(Settings.OralBobSpeed));
        var bobFrom = config.OralBobFrom * 100f;
        var bobTo = config.OralBobTo * 100f;
        ImGui.SetCursorPosX(130 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("##oralbobfrom", ref bobFrom, 2f, 95f, "%.0f%%")) { config.OralBobFrom = Math.Clamp(bobFrom / 100f, 0.02f, 0.93f); if(config.OralBobTo < config.OralBobFrom + 0.02f) config.OralBobTo = MathF.Min(config.OralBobFrom + 0.02f, 0.95f); changed = true; }
        ImGui.SameLine(0, 4 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("深度##oralbobto", ref bobTo, 2f, 95f, "%.0f%%")) { config.OralBobTo = Math.Clamp(bobTo / 100f, 0.04f, 0.95f); if(config.OralBobFrom > config.OralBobTo - 0.02f) config.OralBobFrom = MathF.Max(config.OralBobTo - 0.02f, 0.02f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.OralBobFrom), nameof(Settings.OralBobTo));
        if(!config.OralBob) ImGui.EndDisabled();
        // (the mouth: the face goes with it)
        changed |= UiToggle("张开嘴##mouthopens", ref config.MouthOpens);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        // (how wide: 100% as the shape was made - kept as the jaw's degrees, 18 to the 100%)
        var openPercent = Math.Clamp(config.MouthJaw / 18f, 0.25f, 2f) * 100f;
        if(ImGui.SliderFloat("##mouthjaw", ref openPercent, 25f, 200f, "%.0f%%")) { config.MouthJaw = Math.Clamp(openPercent / 100f, 0.25f, 2f) * 18f; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.MouthOpens), nameof(Settings.MouthJaw));
        changed |= UiToggle("喉部隆起##throaton", ref config.ThroatOn);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var throatPercent = config.ThroatStrength * 100f;
        if(ImGui.SliderFloat("##throatstrength", ref throatPercent, 0f, 300f, "%.0f%%")) { config.ThroatStrength = Math.Clamp(throatPercent / 100f, 0f, 3f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.ThroatOn), nameof(Settings.ThroatStrength));
        // (the throat: from how deep in it starts, to how deep it's all the way - its own, not the belly's)
        var throatFrom = config.ThroatDepthFrom * 100f;
        var throatTo = config.ThroatDepthTo * 100f;
        ImGui.SetCursorPosX(130 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("##throatfrom", ref throatFrom, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthFrom = Math.Clamp(throatFrom / 100f, 0f, ThroatDeepest); if(config.ThroatDepthTo < config.ThroatDepthFrom + 0.01f) config.ThroatDepthTo = MathF.Min(config.ThroatDepthFrom + 0.01f, ThroatDeepest); changed = true; }
        ImGui.SameLine(0, 4 * Scale);
        ImGui.SetNextItemWidth(78 * Scale);
        if(ImGui.SliderFloat("深度##throatto", ref throatTo, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthTo = Math.Clamp(throatTo / 100f, 0f, ThroatDeepest); if(config.ThroatDepthFrom > config.ThroatDepthTo - 0.01f) config.ThroatDepthFrom = MathF.Max(config.ThroatDepthTo - 0.01f, 0f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.ThroatDepthFrom), nameof(Settings.ThroatDepthTo));
        return changed;
    }

    private static bool DrawTitjob(Settings config) {
        var changed = false;
        ImGui.SetNextItemWidth(160 * Scale);
        var titsMove = Math.Clamp(config.TitsMove, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("胸部起伏##titsmove", ref titsMove, 0f, 200f, "%.0f%%")) { config.TitsMove = Math.Clamp(titsMove / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsMove = 0.5f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "胸部沿柱体上下移动的幅度。", ("恢复为 50%", "右键"));
        changed |= ResetIcon(config, nameof(Settings.TitsMove));
        changed |= UiToggle("左右交替##titsmirror", ref config.TitsMirror);
        if(ImGui.IsItemHovered()) PluginTip.Text("一侧向上时另一侧向下交替移动。");
        changed |= ResetIcon(config, nameof(Settings.TitsMirror));
        changed |= UiToggle("自动下蹲对齐柱体##titscrouch", ref config.TitsCrouch);
        if(ImGui.IsItemHovered()) PluginTip.Text("开始时自动下蹲以使胸部对齐柱体。\n可按住俯身下蹲键滚动滚轮微调高度。");
        changed |= ResetIcon(config, nameof(Settings.TitsCrouch));
        ImGui.SetNextItemWidth(160 * Scale);
        var titsBob = Math.Clamp(config.TitsBob, 0f, 3f) * 100f;
        if(ImGui.SliderFloat("身体起伏##titsbob", ref titsBob, 0f, 300f, "%.0f%%")) { config.TitsBob = Math.Clamp(titsBob / 100f, 0f, 3f); changed = true; }
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsBob = 0.25f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "身体随胸部一起起伏的幅度。", ("恢复为 25%", "右键"));
        changed |= ResetIcon(config, nameof(Settings.TitsBob));
        ImGui.SetNextItemWidth(160 * Scale);
        var titsDepth = Math.Clamp(config.TitsDepth, -0.1f, 0.04f) * 100f;
        if(ImGui.SliderFloat("深度##titsdepth", ref titsDepth, -10f, 4f, "%.1f 厘米")) { config.TitsDepth = Math.Clamp(titsDepth / 100f, -0.1f, 0.04f); changed = true; }
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsDepth = 0f; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "柱体埋在双胸之间的深度（数值越大越贴近胸口）。", ("归零", "右键"));
        changed |= ResetIcon(config, nameof(Settings.TitsDepth));
        return changed;
    }

    private static bool DrawLicking(Settings config) {
        var changed = false;
        changed |= UiToggle("舔舐##orallick", ref config.OralLick);
        if(ImGui.IsItemHovered()) PluginTip.Text("位于阴部（无柱体）时头部自动上下舔舐。");
        if(!config.OralLick) ImGui.BeginDisabled();
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var lickSpeed = Math.Clamp(config.OralLickSpeed, 10f, 150f);
        if(ImGui.SliderFloat("##orallickspeed", ref lickSpeed, 10f, 150f, "%.0f 次/分")) { config.OralLickSpeed = Math.Clamp(lickSpeed, 10f, 150f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.OralLick), nameof(Settings.OralLickSpeed));
        // (each lick this long: kept in m - the lips sweep half of it, the head nodding)
        ImGui.SetCursorPosX(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var lickLength = Math.Clamp(config.OralLickLength, 0.01f, 0.1f) * 100f;
        if(ImGui.SliderFloat("长度##orallicklength", ref lickLength, 1f, 10f, "%.0f 厘米")) { config.OralLickLength = Math.Clamp(lickLength / 100f, 0.01f, 0.1f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("每次舔舐的行程长度。头部会轻点、身体微晃，双唇扫过敏感点的距离约为该行程的四分之一。");
        changed |= ResetIcon(config, nameof(Settings.OralLickLength));
        changed |= UiToggle("伸出舌头##oraltongue", ref config.OralTongue);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var lickPercent = Math.Clamp(config.OralLickVolume, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("舔舐声##orallickvolume", ref lickPercent, 0f, 200f, "%.0f%%")) { config.OralLickVolume = Math.Clamp(lickPercent / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("舔舐音效的音量。");
        changed |= ResetIcon(config, nameof(Settings.OralTongue), nameof(Settings.OralLickVolume));
        if(!config.OralLick) ImGui.EndDisabled();
        // (how close the mouth gets - each its own: a pussy, a rimjob; whether it licks by itself or not)
        ImGui.SetCursorPosX(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var gapFront = Math.Clamp(config.OralLickGap, -20f, 20f);
        if(ImGui.SliderFloat("阴部距离##orallickgap", ref gapFront, -20f, 20f, "%.1f 厘米")) { config.OralLickGap = Math.Clamp(gapFront, -20f, 20f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "让嘴部远离对方阴部（负值则更靠近）。", ("归零", "右键"));
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralLickGap = 0f; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.OralLickGap));
        ImGui.SetCursorPosX(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var gapBehind = Math.Clamp(config.OralRimGap, -20f, 20f);
        if(ImGui.SliderFloat("后庭距离##oralrimgap", ref gapBehind, -20f, 20f, "%.1f 厘米")) { config.OralRimGap = Math.Clamp(gapBehind, -20f, 20f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "舔舐后庭时让嘴部远离对方后庭（负值则更靠近）。", ("归零", "右键"));
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralRimGap = 0f; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.OralRimGap));
        return changed;
    }

    private bool DrawClimax(Settings config) {
        var changed = false;
        changed |= UiToggle("启用高潮悬浮按钮##climaxui", ref config.ClimaxUi);
        if(ImGui.IsItemHovered()) PluginTip.Show("心形按钮", "高潮、设置、清理与排出。", ("调节 DPS 速度", "滚轮"));
        changed |= ResetIcon(config, nameof(Settings.ClimaxUi));
        ImGui.SameLine();
        changed |= UiToggle("随游戏界面隐藏##heartuihide", ref mainConfig.HeartHideWithUi);
        if(ImGui.IsItemHovered()) PluginTip.Text("隐藏游戏界面时一同隐藏；关闭时即使隐藏界面也会保持显示。");
        changed |= ResetIcon(mainConfig, nameof(Settings.HeartHideWithUi));
        if(!config.ClimaxUi) ImGui.BeginDisabled();
        ImGui.SetNextItemWidth(220 * Scale);
        var heartSize = (int)MathF.Round(config.HeartScale * 100f);
        if(ImGui.SliderInt("高潮按钮大小##climaxui", ref heartSize, 50, 200, "%d%%")) { config.HeartScale = Math.Clamp(heartSize / 100f, 0.5f, 2f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.HeartScale));
        ImGui.SetNextItemWidth(220 * Scale);
        var heartOpacity = (int)MathF.Round(config.HeartOpacity * 100f);
        if(ImGui.SliderInt("高潮按钮不透明度##climaxui", ref heartOpacity, 10, 100, "%d%%")) { config.HeartOpacity = Math.Clamp(heartOpacity / 100f, 0.1f, 1f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.HeartOpacity));
        if(!config.ClimaxUi) ImGui.EndDisabled();
        return changed;
    }

    private bool DrawLiquids(Settings config) {
        var changed = false;
        // (where the milk comes out - clicked on a nipple, the other mirrored)
        if(ImGui.Button(fluidPick.Picking == 2 ? "正在选择…（Esc 取消）##liqnipple" : "选择乳头位置##liqnipple")) fluidPick.PickFluid(2, config);
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "另一侧胸部会同步使用对应位置。未选择时使用两侧乳尖。", ("选择一侧乳头", "左键"));
        if(config.MilkSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqnipple")) { config.MilkSpotSet = false; changed = true; } }
        ImGui.SetNextItemWidth(160 * Scale);
        var milkThick = Math.Clamp(config.MilkThickness, 0.3f, 6f) * 100f;
        if(ImGui.SliderFloat("乳汁粗细##milkthick", ref milkThick, 30f, 600f, "%.0f%%")) { config.MilkThickness = Math.Clamp(milkThick / 100f, 0.3f, 6f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.MilkThickness));
        changed |= UiToggle("乳交时滴奶##milkdrips", ref config.MilkDrips);
        if(ImGui.IsItemHovered()) PluginTip.Text("乳交时乳头会滴落乳汁。");
        changed |= ResetIcon(config, nameof(Settings.MilkDrips));
        changed |= UiToggle("插入时滴奶##milkdripsdps", ref config.MilkDripsDps);
        if(ImGui.IsItemHovered()) PluginTip.Text("口部、后庭、阴部或柱体持续 DPS 30 秒后，乳头会开始滴落乳汁直到结束。");
        changed |= ResetIcon(config, nameof(Settings.MilkDripsDps));
        changed |= UiToggle("高潮时喷奶##lactateclimax", ref config.LactateOnClimax);
        if(ImGui.IsItemHovered()) PluginTip.Text("高潮时会从胸部喷出乳汁，并在高潮心形按钮上显示「喷奶」按钮\n（射精与喷液不会单独触发泌乳）。");
        changed |= ResetIcon(config, nameof(Settings.LactateOnClimax));
        // (where squirting and the drips come out - clicked on your pussy)
        if(ImGui.Button(fluidPick.Picking == 1 ? "正在选择…（Esc 取消）##liqpussy" : "选择阴部液体位置##liqpussy")) fluidPick.PickFluid(1, config);
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "未选择时使用「配置穴」中的阴部位置。", ("在身上选择位置", "左键"));
        if(config.SquirtSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqpussy")) { config.SquirtSpotSet = false; changed = true; } }
        ImGui.SetNextItemWidth(160 * Scale);
        var pussyThick = Math.Clamp(config.SquirtThickness, 0.3f, 6f) * 100f;
        if(ImGui.SliderFloat("阴部液体粗细##squirtthick", ref pussyThick, 30f, 600f, "%.0f%%")) { config.SquirtThickness = Math.Clamp(pussyThick / 100f, 0.3f, 6f); changed = true; }
        changed |= ResetIcon(config, nameof(Settings.SquirtThickness));
        changed |= UiToggle("阴部滴液##pussydrips", ref config.PussyDrips);
        if(ImGui.IsItemHovered()) PluginTip.Text("指交持续 30 秒后，阴部会开始滴液直到手指抽出。");
        changed |= ResetIcon(config, nameof(Settings.PussyDrips));
        changed |= UiToggle("高潮时喷液##squirtclimax", ref config.SquirtOnClimax);
        if(ImGui.IsItemHovered()) PluginTip.Text("拥有阴部高潮时会喷液——呈水柱喷出，或在内部有插入物时从周围迸溅。");
        changed |= ResetIcon(config, nameof(Settings.SquirtOnClimax));
        ImGui.TextDisabled(actorSettings.EditingAnActor && !fluidPick.FluidYours(config) ? "仅作用于此演员（仅自己可见）。" : "8 米内的配对玩家可见。");
        fluidPick.DrawFluidSpots(config);
        return changed;
    }

    private static bool DrawDangling(Settings config) {
        var changed = false;
        changed |= UiToggle("保持布娃娃##dpspermadangle", ref config.PermaDangle);
        if(ImGui.IsItemHovered()) PluginTip.Text("即使点击「全部松开」或输入 /slappy stop 也不关闭布娃娃效果。");
        changed |= ResetIcon(config, nameof(Settings.PermaDangle));
        changed |= DangleWindow.DrawDangleParts(config, 110f);
        return changed;
    }

    /// <summary>A dropdown inside a section - its name lit while it's in use.</summary>
    private static bool LitTreeNode(string label, bool lit) {
        if(lit) ImGui.PushStyleColor(ImGuiCol.Text, DpsSoundRows.Lit);
        var open = ImGui.TreeNode(label);
        if(lit) ImGui.PopStyleColor();
        return open;
    }

    private Vector3? cumColourEdit;   // (the colour being picked - put on once it's let go of: each new colour is a new model)

    /// <summary>The Cum dropdown: its colour, glow, how solid, how thick - and the test, dripping out of a spot.</summary>
    private bool CumSettings(Settings config) {
        var changed = false;
        changed |= UiToggle("显示精液##cumon", ref mainConfig.CumOn);
        if(ImGui.IsItemHovered()) PluginTip.Text("关闭时仅在你的屏幕上隐藏所有精液（包括你自己和他人的）。");
        changed |= ResetIcon(mainConfig, nameof(Settings.CumOn));
        ImGui.BeginDisabled(!mainConfig.CumOn);
        var colour = cumColourEdit ?? config.CumColor;
        ImGui.SetNextItemWidth(220 * Scale);
        if(ImGui.ColorEdit3("颜色##cum", ref colour, ImGuiColorEditFlags.NoInputs)) cumColourEdit = colour;
        if(cumColourEdit is { } picked && !ImGui.IsItemActive() && !ImGui.IsPopupOpen("##cumpicker", ImGuiPopupFlags.AnyPopupId)) {
            config.CumColor = picked;
            cumColourEdit = null;
            changed = true;
        }
        if(ResetIcon(config, nameof(Settings.CumColor))) { cumColourEdit = null; changed = true; }
        // (ropes only, or droplets with them)
        ImGui.SetNextItemWidth(220 * Scale);
        var style = config.CumDroplets ? 1 : 0;
        if(ImGui.Combo("样式##cum", ref style, CumStyleNames, CumStyleNames.Length)) { config.CumDroplets = style == 1; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.CumDroplets));
        ImGui.SetNextItemWidth(220 * Scale);
        var shape = config.CumSplats ? 1 : 0;
        if(ImGui.Combo("形状##cum", ref shape, CumShapeNames, CumShapeNames.Length)) { config.CumSplats = shape == 1; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.CumSplats));
        ImGui.SetNextItemWidth(220 * Scale);
        var thick = (int)MathF.Round(config.CumThickness * 100f);
        if(ImGui.SliderInt("粗细##cum", ref thick, 40, 200, "%d%%")) { config.CumThickness = Math.Clamp(thick / 100f, 0.4f, 2f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("液滴和滴落的大小。");
        changed |= ResetIcon(config, nameof(Settings.CumThickness));
        // (each rope's thickness: somewhere between the two - on top of the thickness)
        var thin = (int)MathF.Round(config.CumRopeThickMin * 100f);
        var fat = (int)MathF.Round(config.CumRopeThickMax * 100f);
        ImGui.SetNextItemWidth(100 * Scale);
        if(ImGui.SliderInt("##cumropethin", ref thin, 30, 100, "%d%%")) { config.CumRopeThickMin = Math.Clamp(thin / 100f, 0.3f, 1f); if(config.CumRopeThickMax < config.CumRopeThickMin) config.CumRopeThickMax = config.CumRopeThickMin; changed = true; }
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("至");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100 * Scale);
        if(ImGui.SliderInt("丝束粗细##cum", ref fat, 30, 100, "%d%%")) { config.CumRopeThickMax = Math.Clamp(fat / 100f, 0.3f, 1f); if(config.CumRopeThickMin > config.CumRopeThickMax) config.CumRopeThickMin = config.CumRopeThickMax; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("每股射精会在该范围内随机取值粗细。");
        changed |= ResetIcon(config, nameof(Settings.CumRopeThickMin), nameof(Settings.CumRopeThickMax));
        ImGui.SetNextItemWidth(220 * Scale);
        var amountPercent = (int)MathF.Round(config.CumAmount * 100f);
        if(ImGui.SliderInt("总量##cum", ref amountPercent, 25, 300, "%d%%")) { config.CumAmount = Math.Clamp(amountPercent / 100f, 0.25f, 3f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("射出的量。");
        changed |= ResetIcon(config, nameof(Settings.CumAmount));
        // (how far: each throb somewhere between the two)
        var near = (int)MathF.Round(config.CumDistanceMin * 100f);
        var far = (int)MathF.Round(config.CumDistanceMax * 100f);
        ImGui.SetNextItemWidth(100 * Scale);
        if(ImGui.SliderInt("##cumnear", ref near, 10, 150, "%d%%")) { config.CumDistanceMin = Math.Clamp(near / 100f, 0.1f, 1.5f); if(config.CumDistanceMax < config.CumDistanceMin) config.CumDistanceMax = config.CumDistanceMin; changed = true; }
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("至");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100 * Scale);
        if(ImGui.SliderInt("射程##cum", ref far, 10, 150, "%d%%")) { config.CumDistanceMax = Math.Clamp(far / 100f, 0.1f, 1.5f); if(config.CumDistanceMin > config.CumDistanceMax) config.CumDistanceMin = config.CumDistanceMax; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("射出的距离远近。");
        changed |= ResetIcon(config, nameof(Settings.CumDistanceMin), nameof(Settings.CumDistanceMax));
        ImGui.SetNextItemWidth(220 * Scale);
        var spreadPercent = (int)MathF.Round(config.CumSpread * 100f);
        if(ImGui.SliderInt("散布##cum", ref spreadPercent, 0, 100, "%d%%")) { config.CumSpread = Math.Clamp(spreadPercent / 100f, 0f, 1f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("控制射出的散射程度，数值越大角度越散、拉丝越蜿蜒。");
        changed |= ResetIcon(config, nameof(Settings.CumSpread));
        if(UiToggle("被射到脸部时闭眼##cum", ref config.CumEyeClose)) changed = true;
        if(ImGui.IsItemHovered()) PluginTip.Text("精液落在眼睛上或附近时自动闭眼。");
        changed |= ResetIcon(config, nameof(Settings.CumEyeClose));
        ImGui.SameLine();
        ImGui.BeginDisabled(keptFluid.Count == 0);
        if(ImGui.Button("清理##cum")) keptFluid.AskCleanAll();
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        return changed;
    }

    private bool DrawAnus(Settings config) =>
        HoleSettings(config, 1, ref config.ButtholeOpens, ref config.ButtholeStrength, ref config.ButtholeGapes);

    private bool DrawPussy(Settings config) =>
        HoleSettings(config, 0, ref config.PussyOpens, ref config.PussyStrength, ref config.PussyGapes);

    private bool HoleSettings(Settings config, int which, ref bool opens, ref float strength, ref bool gapes) {
        var changed = false;
        // (the pussy's: counted as having one whatever's found on the body - and so no penis: "I have a penis" off)
        if(which == 0) {
            if(UiToggle(actorSettings.EditingAnActor ? "演员拥有阴部##ihavepussy" : "我有阴部##ihavepussy", ref config.IHavePussy)) {
                if(config.IHavePussy) config.IHavePenis = false;
                changed = true;
            }
            if(ImGui.IsItemHovered()) PluginTip.Text("即使未在模型上检测到也始终视为拥有阴部（且无柱体）。\n关闭时自动检测。");
            changed |= ResetIcon(config, nameof(Settings.IHavePussy));
        }
        changed |= UiToggle($"张开##holeopens{which}", ref opens);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var percent = Math.Clamp(strength, 0f, 2f) * 100f;
        if(ImGui.SliderFloat($"##holestrength{which}", ref percent, 0f, 200f, "%.0f%%")) { strength = Math.Clamp(percent / 100f, 0f, 2f); changed = true; }
        changed |= ResetIcon(config, which == 1 ? new[] { nameof(Settings.ButtholeOpens), nameof(Settings.ButtholeStrength) } : new[] { nameof(Settings.PussyOpens), nameof(Settings.PussyStrength) });
        changed |= UiToggle($"自动适配粗细##holesfit{which}", ref mainConfig.HolesFit);
        if(ImGui.IsItemHovered()) PluginTip.Text("根据进入物体的粗细自动张开。");
        changed |= ResetIcon(mainConfig, nameof(Settings.HolesFit));
        changed |= UiToggle($"之后保持张开##holegapes{which}", ref gapes);
        if(ImGui.IsItemHovered()) PluginTip.Text("内射高潮后，或持续使用 2 分钟以上生效。");
        changed |= ResetIcon(config, which == 1 ? nameof(Settings.ButtholeGapes) : nameof(Settings.PussyGapes));
        if(which == 1) {
            changed |= UiToggle("腹部鼓起##bellyfills", ref config.BellyFills);
            if(ImGui.IsItemHovered()) PluginTip.Text("每次内射高潮后腹部隆起。点击“排出”可清空。");
            changed |= ResetIcon(config, nameof(Settings.BellyFills));
        }
        return changed;
    }

    // ---------------------------------------------------------------- Sound

    /// <summary>The DPS's sounds - each on or off, loud, heard how far; impacts, moans, mouth sounds as dropdowns; room
    /// echo. (The DPS settings' Sounds, and the Sound tab's DPS part.)</summary>
    internal bool DpsSoundsBody(Settings config) {
        var now = new Activity(spots, dps, oral);
        var changed = soundRows.Own(config, Scale, now.Hand, now.Tits, now.Low, climaxes.ClimaxOn || sequenceOn(), sequenceOn() || climaxes.SoloSeqOn, dpsHands.FingeringAnyNow());
        if(LitTreeNode("撞击音效##sndimpacts", now.Low)) {
            changed |= DrawImpacts(config);
            ImGui.TreePop();
        }
        if(LitTreeNode("叫声（语音音量）##sndmoans", now.Any)) {
            changed |= DrawMoans(config);
            ImGui.TreePop();
        }
        if(LitTreeNode("口交吮吸与干呕##sndmouth", now.Mouth)) {
            changed |= DrawMouthSounds(config);
            ImGui.TreePop();
        }
        changed |= UiToggle("房间混响##roomecho", ref config.RoomEcho);
        if(ImGui.IsItemHovered()) PluginTip.Text("受方撞击声叠加室内混响与距离闷响效果。\n附近所有人都能听到。");
        changed |= ResetIcon(config, nameof(Settings.RoomEcho));
        return changed;
    }

    private bool DrawImpacts(Settings config) {
        var changed = false;
        const string offReceiver = "撞击声使用受方所选的音效与音量。\n口交互动没有撞击声。";
        changed |= UiToggle("##plapon", ref config.PlapOn);
        if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
        ImGui.SameLine();
        if(!config.PlapOn) ImGui.BeginDisabled();
        ImGui.SetNextItemWidth(160 * Scale);
        var plap = Math.Clamp(config.PlapSound, 0, Plaps.PlapNames.Length - 1);
        if(ImGui.Combo("撞击声##plap", ref plap, Plaps.PlapNames, Plaps.PlapNames.Length)) { config.PlapSound = plap; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
        changed |= ResetIcon(config, nameof(Settings.PlapOn), nameof(Settings.PlapSound));
        // (how loud: 100% is already twice the clips as they come - they're quiet - and it goes to twice that)
        ImGui.SameLine();
        ImGui.SetNextItemWidth(110 * Scale);
        var boost = Math.Clamp(config.PlapBoost, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("##plapboost", ref boost, 0f, 200f, "%.0f%%")) { config.PlapBoost = Math.Clamp(boost / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
        changed |= ResetIcon(config, nameof(Settings.PlapBoost));
        if(!config.PlapOn) ImGui.EndDisabled();
        changed |= soundRows.Far("可听距离##plapfar", ref mainConfig.PlapFar, 16f, Scale, nameof(Settings.PlapFar));
        return changed;
    }

    private bool DrawMoans(Settings config) {
        var changed = soundRows.Moans(config);
        changed |= soundRows.Far("可听距离##moanfar", ref mainConfig.MoanFar, 13f, Scale, nameof(Settings.MoanFar));
        return changed;
    }

    private bool DrawMouthSounds(Settings config) {
        var changed = false;
        // (its sounds: sucking, and gagging past where the throat starts - each on or off, which, how loud)
        changed |= UiToggle("吮吸声##bjsucks", ref config.BjSucks);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var suckPick = Math.Clamp(config.BjSuckSound, 0, BjSuckNames.Length - 1);
        if(ImGui.Combo("##bjsuckpick", ref suckPick, BjSuckNames, BjSuckNames.Length)) { config.BjSuckSound = suckPick; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.BjSucks), nameof(Settings.BjSuckSound));
        ImGui.SameLine(0, 4 * Scale);
        ImGui.SetNextItemWidth(90 * Scale);
        var suckPercent = Math.Clamp(config.BjVolume, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("##bjvolume", ref suckPercent, 0f, 200f, "%.0f%%")) { config.BjVolume = Math.Clamp(suckPercent / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("吮吸音效音量。");
        changed |= ResetIcon(config, nameof(Settings.BjVolume));
        changed |= UiToggle("干呕声##bjgags", ref config.BjGags);
        ImGui.SameLine(130 * Scale);
        ImGui.SetNextItemWidth(160 * Scale);
        var gagPick = Math.Clamp(config.BjGagSound, 0, BjGagNames.Length - 1);
        if(ImGui.Combo("##bjgagpick", ref gagPick, BjGagNames, BjGagNames.Length)) { config.BjGagSound = gagPick; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.BjGags), nameof(Settings.BjGagSound));
        ImGui.SameLine(0, 4 * Scale);
        ImGui.SetNextItemWidth(90 * Scale);
        var gagPercent = Math.Clamp(config.BjGagVolume, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("##bjgagvolume", ref gagPercent, 0f, 200f, "%.0f%%")) { config.BjGagVolume = Math.Clamp(gagPercent / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Text("干呕/呛声效音量。");
        changed |= ResetIcon(config, nameof(Settings.BjGagVolume));
        changed |= soundRows.Far("可听距离（含舔舐）##mouthfar", ref mainConfig.MouthFar, 10f, Scale, nameof(Settings.MouthFar));
        return changed;
    }
}

/// <summary>Draws penis, ball physics, tip opening, and chastity cage settings in the DPS options.</summary>
internal sealed class DpsShaftPage(Settings mainConfig, ActorSettings actorSettings, DpsProfiles dpsProfiles, Cages cages,
    Wearables clothes, PenisModes penisModes, Shafts shafts, ShaftTipPick shaftTipPick, MeasuredTips measuredTips, Action openCages) {
    /// <summary>The Penis dropdown - and at its bottom, the cages set up.</summary>
    internal bool PenisSettings(Settings config) {
        var changed = PenisSettingsBody(config);
        if(!actorSettings.EditingAnActor && ImGui.TreeNode("贞操锁设置##cagesetup")) {
            if(SelfActor() is { } me && cages.CageOf(me.Address) is { } cage)
                ImGui.TextDisabled($"当前穿戴贞操锁：{(cage.Item != 0 && clothes.Name(cage.Item) is { } n ? n : "已配置")}——射精与滴落将从锁孔流出。");
            changed |= UiToggle("锁内喷液##cagesquirt", ref config.CageSquirt);
            if(ImGui.IsItemHovered()) PluginTip.Text("佩戴贞操锁高潮时会从锁孔喷液，而非普通射精。");
            changed |= ResetIcon(config, nameof(Settings.CageSquirt));
            if(config.CageSquirt) {
                ImGui.SameLine();
                ImGui.SetNextItemWidth(110 * Scale);
                changed |= ImGui.Combo("##cagesquirtstyle", ref config.CageSquirtStyle, CageSquirtStyles, CageSquirtStyles.Length);
            }
            if(ImGui.Button("配置贞操锁##setupcages")) openCages();
            if(ImGui.IsItemHovered()) PluginTip.Text("选择作为贞操锁的装备，并设置其锁孔与滴落位置。");
            ImGui.TreePop();
        }
        return changed;
    }

    /// <summary>The Penis dropdown: whether you shoot taking it - and the tip's opening, where the shots come from.</summary>
    private bool PenisSettingsBody(Settings config) {
        var changed = false;
        // (the four toggles: two a row)
        var column = 190 * Scale;
        if(UiToggle(actorSettings.EditingAnActor ? "演员拥有柱体##ihavepenis" : "我有柱体##ihavepenis", ref config.IHavePenis)) {
            if(config.IHavePenis) config.IHavePussy = false;   // (the two: one or the other)
            changed = true;
        }
        if(ImGui.IsItemHovered()) PluginTip.Text("即使未在模型上检测到也始终视为拥有柱体。\n关闭时自动检测。");
        changed |= ResetIcon(config, nameof(Settings.IHavePenis));
        ImGui.SameLine(column);
        changed |= UiToggle("动态软硬##penisrests", ref config.PenisRests);
        if(ImGui.IsItemHovered()) PluginTip.Text("无人触碰时逐渐变软，被触碰时重新变硬。");
        changed |= ResetIcon(config, nameof(Settings.PenisRests));
        changed |= UiToggle("始终保持柔软##penispermasoft", ref config.PenisPermaSoft);
        if(ImGui.IsItemHovered()) PluginTip.Text("即使被触碰或使用也始终保持软态。");
        changed |= ResetIcon(config, nameof(Settings.PenisPermaSoft));
        ImGui.SameLine(column);
        changed |= UiToggle("柱体物理##penisphysicson", ref config.PenisPhysicsOn);
        if(ImGui.IsItemHovered()) PluginTip.Text("移动时随身体晃动弹跳——硬时幅度小，软时幅度大。");
        changed |= ResetIcon(config, nameof(Settings.PenisPhysicsOn));
        // (which one you wear - read off your body, looked at again now: only its opening shown)
        // (an actor's settings shown: its body's, not yours)
        var theirs = actorSettings.EditingAnActor;
        var whose = theirs ? dpsProfiles.HoleActor : SelfActor()?.Address ?? 0;
        var mode = whose != 0 ? penisModes.PenisModeOf(whose) : PenisNone;
        if(whose != 0) RequestSkin(whose);
        ImGui.TextUnformatted(theirs
            ? mode switch { PenisErect => "该演员为硬态柱体。", PenisFlaccid => "该演员为软态柱体。", _ => "未在该演员身上检测到柱体——受方时不会射精。" }
            : mode switch { PenisErect => "已检测到：硬态柱体。", PenisFlaccid => "已检测到：软态柱体。", _ => "未检测到柱体——受方时不会射精。" });
        if(mode == PenisNone) return changed;   // (the ticks above still saved - "I have a penis" matters most just now)
        if(mode == PenisErect) {
            changed |= UiToggle("射精后变软##penissoftens", ref config.PenisSoftens);
            if(ImGui.IsItemHovered()) PluginTip.Text("若仍在被撸动则只变半软，并在 10–20 秒内重新变硬。\n可用 /slappy soft | hard | penis 0-100 手动调整。");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(90 * Scale);
            var cums = config.PenisSoftAfterCums;
            if(ImGui.InputInt("##penissoftcums", ref cums)) { config.PenisSoftAfterCums = Math.Clamp(cums, 1, 10); changed = true; }
            changed |= ResetIcon(config, nameof(Settings.PenisSoftens), nameof(Settings.PenisSoftAfterCums));
            ImGui.SameLine();
            ImGui.TextUnformatted(config.PenisSoftAfterCums == 1 ? "time" : "times");
            if(config.PenisRests) {
                ImGui.SetNextItemWidth(220 * Scale);
                changed |= ImGui.SliderFloat("保持硬度时长##penisstays", ref config.PenisStaysHard, 0.5f, 30f, "%.1f 分钟");
                if(ImGui.IsItemHovered()) PluginTip.Text("放置不管达到该时间后开始变软；触碰、撸动或拍打会使其再次变硬。");
                changed |= ResetIcon(config, nameof(Settings.PenisStaysHard));
            }
            if(ImGui.TreeNode("软态柱体设置##penissoftset")) {
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("朝向腹部##penisup", ref config.PenisSwingUp, 0f, 180f, "%.0f\u00b0");
            if(ImGui.IsItemHovered()) PluginTip.Text("相对勃起角度向躯干方向摆动的最大幅度（站立或躺下时）。");
            changed |= ResetIcon(config, nameof(Settings.PenisSwingUp));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("朝向双腿##penisdown", ref config.PenisSwingDown, 0f, 180f, "%.0f\u00b0");
            if(ImGui.IsItemHovered()) PluginTip.Text("相对勃起角度向双腿方向下垂摆动的最大幅度。");
            changed |= ResetIcon(config, nameof(Settings.PenisSwingDown));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("左 / 右##penisside", ref config.PenisSwingSides, 0f, 180f, "%.0f\u00b0");
            if(ImGui.IsItemHovered()) PluginTip.Text("相对勃起角度向左右摆动的最大幅度。");
            changed |= ResetIcon(config, nameof(Settings.PenisSwingSides));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("向外 / 向内偏移##penissoftout", ref config.PenisSoftOut, -5f, 5f, "%.2f 厘米");
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "将软态柱体向前（+）或向内（-）偏移。", ("输入数值", "Ctrl + 左键"));
            changed |= ResetIcon(config, nameof(Settings.PenisSoftOut));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("向上 / 向下偏移##penissoftup", ref config.PenisSoftUp, -5f, 5f, "%.2f 厘米");
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "将软态柱体向上（+）或向下（-）偏移。", ("输入数值", "Ctrl + 左键"));
            changed |= ResetIcon(config, nameof(Settings.PenisSoftUp));
            if(config == mainConfig) {   // (your own body's: not an actor's settings)
                changed |= UiToggle("保留 Customize+ 骨骼间距（实验性）##penissofttransfer", ref config.PenisSoftTransfer);
                if(ImGui.IsItemHovered()) PluginTip.Text("如果你的 Customize+ 配置调整过柱体骨骼位置，变软时保留该形态，配对玩家也能看到。");
                changed |= ResetIcon(config, nameof(Settings.PenisSoftTransfer));
                if(config.PenisSoftTransfer) {
                    ImGui.Indent();
                    ImGui.TextWrapped(shafts.SoftSpacingSaid);
                    ImGui.SetNextItemWidth(220 * Scale);
                    changed |= ImGui.SliderInt("自然弯曲度##penissoftbend", ref config.PenisSoftBend, 0, 100, "%d%%", ImGuiSliderFlags.AlwaysClamp);
                    if(ImGui.IsItemHovered()) PluginTip.Text("如果柱体变软后垂得过直，可调高此项。\n如果穿模进大腿，可调低此项。");
                    changed |= ResetIcon(config, nameof(Settings.PenisSoftBend));
                    ImGui.Unindent();
                }
            }
            ImGui.TreePop();
            }
        }
        if(ImGui.TreeNode("睾丸##ballsset")) {
        changed |= UiToggle("睾丸物理##ballphysics", ref config.BallPhysics);
        if(ImGui.IsItemHovered()) PluginTip.Text("移动时自然晃动，躺下或弯腰时随重力垂向地面。");
        changed |= ResetIcon(config, nameof(Settings.BallPhysics));
        if(config.BallPhysics) {
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂程度##balldroop", ref config.BallDroop, 0f, 100f, "%.0f%%");
            if(ImGui.IsItemHovered()) PluginTip.Text("躺下或弯腰时朝地面下垂的幅度。");
            changed |= ResetIcon(config, nameof(Settings.BallDroop));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂上限##balldroopmost", ref config.BallDroopMost, 0f, 120f, "%.0f\u00b0");
            if(ImGui.IsItemHovered()) PluginTip.Text("相对正常下垂位置可继续下垂的最大角度。");
            changed |= ResetIcon(config, nameof(Settings.BallDroopMost));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("软态时更低##balllower", ref config.BallLower, 0f, 3f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.BallLower));
        }
        changed |= UiToggle("高潮后收紧##ballsshrink", ref config.BallsShrink);
        if(ImGui.IsItemHovered()) PluginTip.Text("3 分钟后恢复正常。");
        changed |= ResetIcon(config, nameof(Settings.BallsShrink));
        ImGui.TreePop();
        }
        if(!ImGui.TreeNode(mode == PenisFlaccid ? "顶端开口（软态）###penistip" : "顶端开口（硬态）###penistip")) return changed;
        shaftTipPick.SettingsShown();   // (its marker: only while this is open)
        // (the very end: clicked on your model - where drips come out)
        var tipSet = mode == PenisFlaccid ? config.PenisTipSetF : config.PenisTipSet;
        // (an actor's settings shown: picked on the actor, into its own)
        if(ImGui.Button(shaftTipPick.Picking ? (theirs ? "请在演员身上点击顶端...##picktip" : "请在自己身上点击顶端...##picktip") : tipSet ? "重新拾取顶端##picktip" : "拾取顶端##picktip")) {
            shaftTipPick.Toggle(theirs ? dpsProfiles.HoleActor : 0);
        }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "点击柱体最前端以设置滴落起点（蓝点）。", (theirs ? "在演员身上选择" : "在角色身上选择", "左键"));
        ImGui.SameLine();
        if(mode == PenisFlaccid) { if(tipSet && ImGui.Button("清除##cleartip")) { config.PenisTipSetF = false; changed = true; } }
        else if(ImGui.Button("默认##cleartip")) { config.PenisTip = Settings.DefaultPenisTip; config.PenisTipSet = true; changed = true; }
        // (a tip left as it comes, on a measured body, is where its skin ends: the sliders show it from there, and the first
        // one moved puts all of it down as it's shown - so what the slider doesn't move stays where it is)
        var shown = measuredTips.AsSet(whose, config);
        var drip = shown?.Drip ?? new Vector3(config.DripTipAlong, config.DripTipUp, config.DripTipSide);
        var cum = shown?.Cum ?? (mode == PenisFlaccid ? new Vector3(config.CumTipAlongF, config.CumTipUpF, config.CumTipSideF) : new Vector3(config.CumTipAlong, config.CumTipUp, config.CumTipSide));
        var tipMoved = false;
        ImGui.TextDisabled("高潮后滴落相对顶端的偏移（蓝点）：");
        ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##driptip", ref drip.X, -5f, 5f, "%.1f 厘米");
        changed |= ResetIcon(config, nameof(Settings.DripTipAlong));
        ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##driptip", ref drip.Y, -3f, 3f, "%.1f 厘米");
        changed |= ResetIcon(config, nameof(Settings.DripTipUp));
        ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##driptip", ref drip.Z, -3f, 3f, "%.1f 厘米");
        changed |= ResetIcon(config, nameof(Settings.DripTipSide));
        if(ImGui.Button("重置##driptip")) { config.DripTipAlong = 1.5f; config.DripTipUp = -0.8f; config.DripTipSide = -0.2f; changed = true; }
        ImGui.Separator();
        ImGui.TextDisabled("射出起点偏移（粉点）：");
        changed |= UiToggle("显示标记点##cumtip", ref config.CumShowTip);
        if(ImGui.IsItemHovered()) PluginTip.Text("展开本分区时，在射出起点显示粉色圆点及方向线。");
        changed |= ResetIcon(config, nameof(Settings.CumShowTip));
        if(mode == PenisFlaccid) {
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##cumtipf", ref cum.X, -5f, 5f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipAlongF));
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##cumtipf", ref cum.Y, -3f, 3f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipUpF));
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##cumtipf", ref cum.Z, -3f, 3f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipSideF));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtipf", ref config.CumTipPitchF, -180f, 180f, "%.0f\u00b0");
            changed |= ResetIcon(config, nameof(Settings.CumTipPitchF));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtipf", ref config.CumTipYawF, -180f, 180f, "%.0f\u00b0");
            changed |= ResetIcon(config, nameof(Settings.CumTipYawF));
            if(ImGui.Button("重置##cumtipf")) { config.CumTipAlongF = config.CumTipUpF = config.CumTipSideF = config.CumTipPitchF = config.CumTipYawF = 0; changed = true; }
        } else {
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##cumtip", ref cum.X, -5f, 5f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipAlong));
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##cumtip", ref cum.Y, -3f, 3f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipUp));
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##cumtip", ref cum.Z, -3f, 3f, "%.1f 厘米");
            changed |= ResetIcon(config, nameof(Settings.CumTipSide));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtip", ref config.CumTipPitch, -180f, 180f, "%.0f\u00b0");
            changed |= ResetIcon(config, nameof(Settings.CumTipPitch));
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtip", ref config.CumTipYaw, -180f, 180f, "%.0f\u00b0");
            changed |= ResetIcon(config, nameof(Settings.CumTipYaw));
            if(ImGui.Button("重置##cumtip")) { config.CumTipAlong = config.CumTipSide = config.CumTipPitch = config.CumTipYaw = 0; config.CumTipUp = 0.5f; changed = true; }
        }
        if(tipMoved) {
            if(shown is { } was) { if(mode == PenisFlaccid) (config.PenisTipF, config.PenisTipSetF) = (was.Tip, true); else (config.PenisTip, config.PenisTipSet) = (was.Tip, true); }
            (config.DripTipAlong, config.DripTipUp, config.DripTipSide) = (drip.X, drip.Y, drip.Z);
            if(mode == PenisFlaccid) (config.CumTipAlongF, config.CumTipUpF, config.CumTipSideF) = (cum.X, cum.Y, cum.Z);
            else (config.CumTipAlong, config.CumTipUp, config.CumTipSide) = (cum.X, cum.Y, cum.Z);
            changed = true;
        }
        ImGui.TreePop();
        return changed;
    }
}

/// <summary>Draws pussy, anus, and oral hole offset sliders and test toy controls in the DPS options.</summary>
internal sealed class DpsSpotPage(ActorSettings actorSettings, DpsProfiles dpsProfiles, DpsSession dps, DpsPick dpsPick,
    MeasuredSpots measuredSpots, TestToy testToy) {
    private static readonly int[] DpsOrder = { 0, 2, 1 };
    private bool collapseSpots = true;
    internal void CollapseSpots() => collapseSpots = true;

    // (a spot's place, its middle and its end as they were when the slider was taken hold of)
    private (Vector3 At, (Vector3 Mid, Vector3 Inside) Inner) spotHeld;

    /// <summary>A slider of one of a spot's points. One left as it comes, on a measured body, is on its opening and its
    /// canal, or in its mouth: it's moved from there (MeasuredSpots) - so what the slider doesn't move stays where it is.</summary>
    private bool SpotSlider(string label, ref float value, float least, float most, string format, DpsHole hole, int which) {
        var moved = ImGui.SliderFloat(label, ref value, least, most, format);
        if(ImGui.IsItemActivated()) spotHeld = (measuredSpots.At(dpsProfiles.HoleActor, which, hole), measuredSpots.Inner(dpsProfiles.HoleActor, which, hole));
        return moved;
    }

    /// <summary>(Its start moved) the rest kept where it was - but the mouth's: that's where the face has it, wherever the start is.</summary>
    private void KeepSpot(DpsHole hole, int which) {
        if(which != 2) (hole.At, hole.Mid) = (spotHeld.At, spotHeld.Inner.Mid);
    }

    /// <summary>The DPS configurations: DPS itself, your spots (and their markers), the test prop.</summary>
    internal bool DpsConfig(Settings config) {
        var changed = false;
        ImGui.Spacing();
        if(SelfLalafell) {
            // (none of it for a Lalafell: nothing to set up, nothing shown)
            dpsPick.Cancel();
            testToy.Drop();
            ImGui.TextDisabled("动态插入系统（DPS）不支持拉拉菲尔。");
            return false;
        }
        // (DPS itself: on or off in Settings, General - your spots shown on you whenever one's open here)
        ImGui.Spacing();
        var width = 160 * Scale;
        var collapse = collapseSpots;
        collapseSpots = false;
        foreach(var i in DpsOrder) {
            var name = i switch { 0 => "阴部", 1 => "后庭", _ => "口部" };
            if(collapse) ImGui.SetNextItemOpen(false);   // (closed whenever the window's opened)
            var lit = TakingIn(i);   // (yours in use: lit)
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.75f, 0.25f, 0.55f, 0.85f));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.85f, 0.32f, 0.63f, 0.9f));
            }
            var spotOpen = ImGui.CollapsingHeader($"{name}###dpshole{i}");
            if(lit) ImGui.PopStyleColor(2);
            if(!spotOpen) continue;
            dpsPick.Show(i);   // (open: its points are shown on you)
            var hole = HoleIn(config, i);
            ImGui.Indent();
            var picking = dpsPick.Picking(i);
            if(ImGui.Button(picking ? $"点击角色拾取...（Esc 取消）###dpsset{i}" : $"拾取位置###dpsset{i}", new Vector2(190 * Scale, 0)))
                dpsPick.Toggle(i, dpsProfiles.HoleActor, config);
            if(ImGui.IsItemHovered()) PluginTip.Show(null, $"设置{DpsNames[i]}的起始位置。", (Client.IsGPosing || actorSettings.EditingAnActor ? "在演员身上选择" : "在角色身上选择", "左键"));
            ImGui.SameLine();
            if(ImGui.Button($"重置##dpsclear{i}")) { config.DpsHoles![i] = DpsDefault(i); hole = config.DpsHoles[i]; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("重置为默认。");

            // the start: the opening
            ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), "起点（入口）");
            ImGui.SetNextItemWidth(width);
            var centimetres = hole.InOut * 100;
            if(SpotSlider($"内 / 外##dps{i}", ref centimetres, -5f, 5f, "%.1f 厘米", hole, i)) { KeepSpot(hole, i); hole.InOut = centimetres / 100; changed = true; }
            // (the start moved a little: left / right, up / down, forward / back)
            var start = hole.StartBy * 100;
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"左 / 右##dpsstart{i}", ref start.X, -5f, 5f, "%.1f 厘米", hole, i)) { KeepSpot(hole, i); hole.StartBy = start / 100; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"上 / 下##dpsstart{i}", ref start.Y, -5f, 5f, "%.1f 厘米", hole, i)) { KeepSpot(hole, i); hole.StartBy = start / 100; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"前 / 后##dpsstart{i}", ref start.Z, -5f, 5f, "%.1f 厘米", hole, i)) { KeepSpot(hole, i); hole.StartBy = start / 100; changed = true; }

            // the middle: as deep as it goes - past it, it's pushed into itself
            ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), "中段（最大深度；再深会向内顶入）");
            ImGui.SetNextItemWidth(width);
            var along = hole.MidAlong * 100;
            if(SpotSlider($"中段深度位置##dpsmid{i}", ref along, 5f, 95f, "%.0f%%", hole, i)) { hole.Mid = spotHeld.Inner.Mid; hole.MidAlong = along / 100; changed = true; }
            var (off, by) = measuredSpots.Inner(dpsProfiles.HoleActor, i, hole);
            off *= 100; by *= 100;
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"左 / 右##dpsmid{i}", ref off.X, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { X = off.X / 100 }; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"上 / 下##dpsmid{i}", ref off.Y, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { Y = off.Y / 100 }; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"前 / 后##dpsmid{i}", ref off.Z, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { Z = off.Z / 100 }; changed = true; }

            // the end: where inside the body it heads for
            ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), i == 2 ? "终点（目标方向，相对颈部）" : "终点（目标方向，相对腰椎中段）");
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"左 / 右##dpsin{i}", ref by.X, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Inside = spotHeld.Inner.Inside with { X = by.X / 100 }; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"上 / 下##dpsin{i}", ref by.Y, -25f, 25f, "%.1f 厘米", hole, i)) { hole.Inside = spotHeld.Inner.Inside with { Y = by.Y / 100 }; changed = true; }
            ImGui.SetNextItemWidth(width);
            if(SpotSlider($"前 / 后##dpsin{i}", ref by.Z, -20f, 20f, "%.1f 厘米", hole, i)) { hole.Inside = spotHeld.Inner.Inside with { Z = by.Z / 100 }; changed = true; }
            ImGui.Unindent();
            ImGui.Spacing();
        }
        return changed;
    }

    /// <summary>One of your spots in use: something of a pair's in it - or the test prop at it.</summary>
    internal bool TakingIn(int which) => dps.ReceivingIn(which) || (testToy.On && testToy.Shown == which);

    private int propEditSpot;   // (whose offset the test prop's sliders show)

    /// <summary>The test toy's settings (the DPS window, its Test Toy button on): which spot, how fast, how big, and each
    /// spot's own offset for it.</summary>
    internal bool DpsToySettings(Settings config) {
        var changed = false;
        ImGui.SetNextItemWidth(160 * Scale);
        var into = testToy.Hole;
        const string none = "依次循环各部位";
        string[] spotNames = { "阴部", "后庭", "口部", "左手", "右手", "双手" };
        if(ImGui.BeginCombo("插入##dpsprop", into is >= 0 and <= 5 ? spotNames[into] : none)) {
            if(ImGui.Selectable(none, into < 0)) { testToy.Hole = -1; changed = true; }
            for(var i = 0; i < spotNames.Length; i++) {
                if(i == 3) ImGui.Separator();
                if(ImGui.Selectable(spotNames[i], into == i)) { testToy.Hole = i; changed = true; }
            }
            ImGui.EndCombo();
        }
        if(ImGui.IsItemHovered()) PluginTip.Text("选择手部选项时会把玩具拿在身前由双手撸动（可在左手/右手项调整速度与行程）。\n仅自己可见。");
        if(!testToy.On) return changed;
        var inHands = testToy.Hole is >= 3 and <= 5;
        ImGui.SetNextItemWidth(220 * Scale);
        if(!inHands) changed |= ImGui.SliderFloat("次 / 分钟##dpsprop", ref config.DpsToySpeed, 5f, 150f, "%.0f");
        ImGui.SetNextItemWidth(220 * Scale);
        changed |= ImGui.SliderFloat("大小##dpsprop", ref config.DpsToySize, 0.5f, 2f, "%.2f");
        // (each spot's own offset for it: the one it's going into now - or the one picked here)
        var spot = inHands ? 3 : testToy.Hole is >= 0 and <= 2 ? testToy.Hole : testToy.Into >= 0 ? testToy.Into : testToy.Shown is >= 0 and <= 2 ? testToy.Shown : propEditSpot;
        if(spot is >= 0 and <= 3) propEditSpot = spot;
        if(!inHands && propEditSpot == 3) propEditSpot = 0;
        ImGui.Spacing();
        // (its own dropdown in this one - shut till opened; one id whichever spot, so it stays as it was left)
        var offsetLabel = $"玩具偏移（{(propEditSpot switch { 0 => "pussy", 1 => "anus", 2 => "oral", _ => "hands" })}###dpspropoffsetnode";
        if(!ImGui.TreeNodeEx(offsetLabel, ImGuiTreeNodeFlags.SpanAvailWidth)) return changed;
        if(testToy.Hole < 0) ImGui.TextDisabled("（当前生效部位）");
        var by = testToy.Offset(propEditSpot) * 100f;
        var angles = testToy.Angles(propEditSpot);
        var moved = false;
        var reach = propEditSpot == 3 ? 40f : 15f;
        var swing = propEditSpot == 3 ? 180f : 60f;
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("左 / 右##dpspropx", ref by.X, -reach, reach, "%.1f 厘米");
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("下 / 上##dpspropy", ref by.Y, -reach, reach, "%.1f 厘米");
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("后 / 前##dpspropz", ref by.Z, -reach, reach, "%.1f 厘米");
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("俯仰##dpsproptilt", ref angles.X, -swing, swing, "%.0f°");
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("左右转##dpspropturn", ref angles.Y, -swing, swing, "%.0f°");
        ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("翻滚##dpsproproll", ref angles.Z, -180f, 180f, "%.0f°");
        if(ImGui.Button("重置##dpspropoffset")) { by = Vector3.Zero; angles = Vector3.Zero; moved = true; }
        if(moved) { testToy.SetOffset(propEditSpot, by / 100f, angles); changed = true; }
        ImGui.TreePop();
        return changed;
    }
}

/// <summary>Draws the GPose giver, receiver, and action picker for staging posed DPS and pair interactions.</summary>
internal sealed class DpsPosePage(Settings mainConfig, DpsActors dpsActors, PosedDps posedDps, ClimaxHearts hearts,
    TestToy testToy, Carrying carrying, Holds holds, Leashes leashes, Action save, Func<float, string, bool> speedSlider) {
    // (GPose: who's picked as the giver / the receiver, and the spot)
    private nint poseGiver, poseReceiver;
    private int poseAction;

    /// <summary>GPose: givers and receivers picked by hand - any number of givers on a receiver, a giver a receiver too.</summary>
    internal void DpsPose() {
        if(!Client.IsGPosing) { ImGui.TextDisabled("在集体动作中可在此指定攻受双方。"); return; }
        var actors = dpsActors.DpsPoseActors();
        // (a DPS brought in with someone who has no actor here is listed all the same)
        if(actors.Count < 2 && posedDps.All.Count == 0) { ImGui.TextDisabled("集体动作中需要两个角色。"); return; }
        string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return "..."; }
        // (as the rest of the DPS window: rounded, the tiles' colours)
        Look.DpsComboStyle(true);
        try { DpsPoseBody(actors, NameOfActor); } finally { Look.DpsComboStyle(false); }
    }

    private void DpsPoseBody(List<(nint Address, string Name)> actors, Func<nint, string> NameOfActor) {
        // (the room to the right of it: the climax heart, brought up and put away)
        {
            var back = ImGui.GetCursorPos();
            var side = ImGui.GetFrameHeight() * 2 + ImGui.GetStyle().ItemSpacing.Y;
            var rightEdge = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
            if(rightEdge - side > back.X + 330 * Scale) {
                ImGui.SetCursorPos(new Vector2(rightEdge - side, back.Y));
                var up = hearts.HeartForced;
                var pressed = Look.ActionButton("##dpsposeheart", Dalamud.Interface.FontAwesomeIcon.Heart,
                    null, new Vector2(side), up, Look.Coral, PanelSelection);
                if(pressed) hearts.HeartToggle();
                if(ImGui.IsItemHovered()) PluginTip.Text(up ? "隐藏高潮心形按钮" : "显示高潮心形按钮");
                ImGui.SetCursorPos(back);
            }
        }
        void Pick(string label, ref nint picked) {
            // (the eye: that one targeted in GPose - to see who's who)
            var known = picked != 0 && NameOfActor(picked) != "...";
            if(!known) ImGui.BeginDisabled();
            bool look;
            try {
                using var iconFont = SharpFonts.Icon();
                look = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Eye)}##eye{label}");
            } finally { if(!known) ImGui.EndDisabled(); }
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("在集体动作中选中对方。");
            if(look && known) dpsActors.DpsPoseTarget(picked);
            ImGui.SameLine();
            ImGui.SetNextItemWidth(190 * Scale);
            if(!ImGui.BeginCombo(label, NameOfActor(picked))) return;
            foreach(var (address, name) in actors) if(ImGui.Selectable($"{name}##{address}", address == picked)) picked = address;
            ImGui.EndCombo();
        }
        Pick("攻方##dpspose", ref poseGiver);
        // (Stop all: to the right of who gives and receives)
        ImGui.SameLine();
        // (what's posed here - not what you have going with a pair out of GPose: that's kept, and goes on after)
        if(Look.DpsPill("dpsposestop", "全部停止", new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetFrameHeight()), Look.Stop)) { posedDps.Clear(); testToy.Drop(); }
        if(ImGui.IsItemHovered()) PluginTip.Text("停止集体动作中全部已摆设的互动。");
        Pick("受方##dpspose", ref poseReceiver);
        // (what the giver does with the receiver: a DPS - or one of the other things two of them do)
        poseAction = Math.Clamp(poseAction, 0, PoseActions.Length - 1);
        ImGui.SetNextItemWidth(190 * Scale);
        if(ImGui.BeginCombo("动作##dpspose", PoseActions[poseAction].Label)) {
            ImGui.TextDisabled("DPS");
            for(var i = 0; i < PoseActions.Length; i++) {
                if(i > 0 && PoseActions[i].Type is >= 2 and <= 5 && PoseActions[i - 1].Type is < 2 or 6) { ImGui.Separator(); ImGui.TextDisabled("其他"); }
                if(ImGui.Selectable($"{PoseActions[i].Label}##poseaction{i}", i == poseAction)) poseAction = i;
            }
            ImGui.EndCombo();
        }
        var action = PoseActions[poseAction];
        var ok = poseGiver != 0 && poseReceiver != 0 && (poseGiver != poseReceiver || action.Type == 1) && NameOfActor(poseGiver) != "..." && NameOfActor(poseReceiver) != "...";
        if(!ok) ImGui.BeginDisabled();
        if(ImGui.Button("添加##dpspose", new Vector2(90 * Scale, 0))) {
            switch(action.Type) {
                case 0: posedDps.Add(poseGiver, poseReceiver, action.Hole); break;                      // (the giver's, into the receiver's spot)
                case 1: posedDps.DpsPoseAddHand(poseGiver, poseReceiver, action.Hole, action.Kind); break;      // (the giver's hand, on the receiver)
                case 2: carrying.SceneCarryAdd(poseGiver, poseReceiver); break;
                case 3: holds.GposeHandHold(poseGiver, poseReceiver); break;
                case 4: leashes.GposeLeashAdd(poseGiver, poseReceiver, false); break;
                case 5: leashes.GposeLeashAdd(poseGiver, poseReceiver, true); break;
                case 6: posedDps.DpsPoseAddRim(poseGiver, poseReceiver); break;                                 // (the giver's mouth, on the receiver's anus)
            }
        }
        if(!ok) ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("DPS：将攻方连接到受方所选部位（或将攻方的手放到受方身上）。\n其他：抱起、牵手、牵引绳或气球化受方。\n进行中的互动会显示在顶部列表中，可直接切换姿势或停止。");
        ImGui.SameLine();
        if(ImGui.Button("全部清除##dpspose")) posedDps.Clear();
        // (added with it on: the giver's put there - turned as the receiver faces, its shaft's bone on the spot's)
        // (the switch, as out of GPose)
        ImGui.SameLine();
        {
            var auto = mainConfig.AutoAlign;
            var at = ImGui.GetCursorScreenPos();
            var wide = ImGui.CalcTextSize("自动对齐").X + 8 * Scale + 36 * Scale;
            if(Look.DpsSwitch("dpsposeautoalign", "自动对齐", ref auto, new Vector2(at.X + 6 * Scale + wide, at.Y + (ImGui.GetFrameHeight() - 18 * Scale) / 2))) { mainConfig.AutoAlign = auto; save(); }
        }
        if(ImGui.IsItemHovered()) PluginTip.Text("添加阴部或后庭互动时自动移动并转向攻方以对齐受方。\n之后还可用对齐微调精细调整位置。");
        // (every DPS posed here at this speed - under Add, over the list)
        speedSlider(ImGui.GetContentRegionAvail().X, "全部集体动作 DPS 互动的播放速度");
        // (each one going: in the rows at the top of the window - ended there)
    }
}

// Undress - laid out as Glamourer's equipment list (dyes, item, slot): what each slot becomes once it's "off" - nothing,
//   unless something's picked, with its dyes; and each accessory can go with a piece: off (or swapped) when that piece is.
//   All of it is about YOUR character: it's your own game that takes your clothes off (Undress.cs).
internal sealed class UndressPage(Undressing undressing, UndressControls undressControls, Wearables clothes) {
    private string itemFind = string.Empty, dyeFind = string.Empty;
    private const int MostShown = 250;
    private bool underwearShown;   // (which layer the tab shows: naked or underwear)

    internal bool Undress(Settings config) {
        var changed = false;
        clothes.LoadWearables();
        ImGui.Spacing();
        // the two layers: a button each (top left) - the one shown, highlighted
        foreach(var (label, underwear) in new[] { ("裸体层", false), ("内衣层", true) }) {
            if(underwear) ImGui.SameLine();
            var selected = underwearShown == underwear;
            if(selected) {
                ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ImGui.GetColorU32(ImGuiCol.ButtonActive));
            }
            if(ImGui.Button($"{label}##undresslayer")) underwearShown = underwear;
            if(selected) ImGui.PopStyleColor(2);
        }
        ImGui.Separator();
        ImGui.Spacing();
        var wearAs = underwearShown ? config.UnderwearAs : config.UndressAs;
        var wearWith = underwearShown ? config.UnderwearWith : config.UndressWith;
        if(underwearShown) {
            changed |= UiToggle("启用内衣层", ref config.UnderwearOn);
            ImGui.TextDisabled("开启后，脱衣会先切换到此内衣层，再次脱衣再切换到裸体层。");
            ImGui.Spacing();
            if(!config.UnderwearOn) ImGui.BeginDisabled();
        }
        ImGui.TextDisabled(underwearShown ? "选择角色各装备槽在切换为内衣层时要变成的外观（通过 Glamourer）。"
            : "选择角色各装备槽在脱衣时要变成的外观（通过 Glamourer）。");
        ImGui.Spacing();
        var style = ImGui.GetStyle();
        var square = ImGui.GetFrameHeight();
        var itemWidth = 300 * Scale;
        var labelWidth = 90 * Scale;
        foreach(var (slot, name) in Undressing.Rows) {
            wearAs.TryGetValue(slot, out var piece);
            // the two dyes (facewear has none)
            if(slot == UndressFacewear) ImGui.Dummy(new Vector2(square * 2 + style.ItemInnerSpacing.X, square));
            else {
                if(DyeSquare($"##dye1{slot}", piece?.Dye1 ?? 0, false, square, out var dye1)) { PieceFor(wearAs, slot).Dye1 = dye1; changed = true; }
                ImGui.SameLine(0, style.ItemInnerSpacing.X);
                if(DyeSquare($"##dye2{slot}", piece?.Dye2 ?? 0, false, square, out var dye2)) { PieceFor(wearAs, slot).Dye2 = dye2; changed = true; }
            }
            // the item
            ImGui.SameLine(0, style.ItemInnerSpacing.X);
            ImGui.SetNextItemWidth(itemWidth);
            if(ItemCombo(slot, piece?.Item ?? 0, out var item)) {
                // (nothing: its dyes kept - a "nothing" can still have dyeable bits)
                if(item == 0 && (piece == null || piece.Dye1 == 0 && piece.Dye2 == 0)) wearAs.Remove(slot);
                else PieceFor(wearAs, slot).Item = item;
                changed = true;
            }
            // the slot's name (as Glamourer's: a small plate)
            ImGui.SameLine(0, style.ItemInnerSpacing.X);
            ImGui.BeginDisabled();
            ImGui.Button($"{name}##slot{slot}", new Vector2(labelWidth, 0));
            ImGui.EndDisabled();
            // what it comes off with (a piece of clothing: itself, unless picked otherwise; an accessory: stays on)
            {
                var goesWith = GoesWith(wearWith, slot);
                ImGui.SameLine(0, style.ItemSpacing.X);
                ImGui.SetNextItemWidth(150 * Scale);
                if(ImGui.BeginCombo($"##with{slot}", goesWith == 0 ? "保持穿着" : $"随{PieceName(goesWith)}一起脱下")) {
                    if(ImGui.Selectable("保持穿着", goesWith == 0)) { SetGoesWith(wearWith, slot, 0); changed = true; }
                    foreach(var (pieceSlot, pieceName) in Undressing.Pieces)
                        if(ImGui.Selectable($"随{pieceName}一起脱下", goesWith == pieceSlot)) { SetGoesWith(wearWith, slot, pieceSlot); changed = true; }
                    ImGui.EndCombo();
                }
                if(ImGui.IsItemHovered()) PluginTip.Text("抓取哪个身体区域会触发该装备槽脱衣。");
            }
        }
        if(underwearShown && !config.UnderwearOn) ImGui.EndDisabled();
        ImGui.Spacing();
        if(ImGui.Button("重新穿好")) undressing.RedressCommand();
        if(ImGui.IsItemHovered()) PluginTip.Text("恢复脱衣前原本的穿着（等同于 /slappy redress）。");
        ImGui.SameLine();
        if(ImGui.Button("为目标穿好")) undressControls.RedressTargetCommand();
        if(ImGui.IsItemHovered()) PluginTip.Text("请求选中的配对玩家重新穿回原外观（等同于 /slappy dress target）。\n除非对方已允许你为其脱衣，否则会先征求同意。");
        return changed;
    }

    /// <summary>A dye as Glamourer shows it: a square of its colour - click: pick one (with a search), right-click: none.</summary>
    private bool DyeSquare(string id, byte current, bool disabled, float size, out byte picked) {
        picked = current;
        var done = false;
        var colour = new Vector4(0.13f, 0.13f, 0.13f, 1f);
        var shown = "无染色";
        if(current != 0) foreach(var d in clothes.Dyes) if(d.Id == current) { colour = d.Colour; shown = d.Name; break; }
        if(disabled) ImGui.BeginDisabled();
        if(ImGui.ColorButton(id, colour, ImGuiColorEditFlags.NoTooltip, new Vector2(size, size))) { dyeFind = string.Empty; ImGui.OpenPopup(id + "pick"); }
        if(disabled) ImGui.EndDisabled();
        else {
            if(ImGui.IsItemHovered()) PluginTip.Text(shown);
            if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; done = true; }
        }
        if(PluginTip.BeginPopup(id + "pick")) {
            if(ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
            ImGui.SetNextItemWidth(220 * Scale);
            ImGui.InputTextWithHint("##finddye", "搜索...", ref dyeFind, 32);
            if(ImGui.BeginChild("##dyelist", new Vector2(220 * Scale, 300 * Scale), false)) {
                if(ImGui.Selectable("无染色", current == 0)) { picked = 0; done = true; ImGui.CloseCurrentPopup(); }
                if(!clothes.Dyes.IsEmpty) {
                    var swatch = ImGui.GetTextLineHeight();
                    foreach(var (dye, name, dyeColour) in clothes.Dyes) {
                        if(dyeFind.Length > 0 && !name.Contains(dyeFind, StringComparison.OrdinalIgnoreCase)) continue;
                        ImGui.ColorButton($"##sw{dye}", dyeColour, ImGuiColorEditFlags.NoTooltip, new Vector2(swatch, swatch));
                        ImGui.SameLine();
                        if(ImGui.Selectable($"{name}##{dye}", dye == current)) { picked = dye; done = true; ImGui.CloseCurrentPopup(); }
                    }
                }
            }
            ImGui.EndChild();
            PluginTip.EndPopup();
        }
        return done;
    }

    /// <summary>A piece's clothes to pick from, with a search box.</summary>
    private bool ItemCombo(int slot, uint current, out uint picked) {
        picked = current;
        var done = false;
        var shown = current == 0 ? "无" : $"物品 {current}";
        if(current != 0 && slot == UndressFacewear) {
            foreach(var (id, name) in clothes.InSlot(slot)) if(id == current) { shown = name; break; }
        } else if(current != 0 && clothes.Name(current) is { } n) shown = n;
        if(!ImGui.BeginCombo($"##item{slot}", shown, ImGuiComboFlags.HeightLarge)) {
            if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; return true; }
            return false;
        }
        if(ImGui.IsWindowAppearing()) { itemFind = string.Empty; ImGui.SetKeyboardFocusHere(); }
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##finditem", "搜索...", ref itemFind, 64);
        if(ImGui.Selectable("无", current == 0)) { picked = 0; done = true; }
        var count = 0;
        foreach(var (id, name) in clothes.InSlot(slot)) {
            if(itemFind.Length > 0 && !name.Contains(itemFind, StringComparison.OrdinalIgnoreCase)) continue;
            if(++count > MostShown) { ImGui.TextDisabled("……更多结果，请输入关键词筛选"); break; }
            if(ImGui.Selectable($"{name}##{id}", id == current)) { picked = id; done = true; }
        }
        ImGui.EndCombo();
        return done;
    }
}
