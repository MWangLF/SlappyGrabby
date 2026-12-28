using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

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

/// <summary>What a piece of clothing turns into when it's taken off (nothing, unless picked) - and its dyes.</summary>
public sealed class UndressPiece {
    public uint Item;        // (the game's item; 0: nothing)
    public byte Dye1, Dye2;  // (the game's dyes; 0: none)
}

// Equipment choices shared with the undress logic.
public sealed partial class Plugin {
    // (Glamourer's slots: ears 9, neck 10, wrists 11, right ring 12, left ring 14)
    private static readonly (int Slot, string Name)[] UndressExtras = { (9, "耳环"), (10, "项链"), (11, "手镯"), (12, "右指环"), (14, "左指环"), (UndressFacewear, "面饰") };
    private const int UndressFacewear = 100;   // (not one of Glamourer's equipment slots: its "bonus item" - glasses and the like; no dyes)
    // (every row, named and ordered as Glamourer's own equipment list)
    private static readonly (int Slot, string Name)[] UndressRows = {
        (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部"), (9, "耳部"), (10, "颈部"), (11, "腕部"), (12, "右指环"), (14, "左指环"), (UndressFacewear, "面饰"),
    };
    private static readonly (int Slot, string Name)[] UndressPieceNames = { (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部") };

    /// <summary>The area whose undressing changes this slot (0: none - it stays on). As it comes: clothes with their own area, accessories stay on.</summary>
    private static int UndressGoesWith(Settings config, int slot) => GoesWith(config.UndressWith, slot);
    private static int GoesWith(Dictionary<int, int> with, int slot) =>
        with.TryGetValue(slot, out var picked) ? picked : UndressSlotKnown(slot) ? slot : 0;

    private Dictionary<int, List<(uint Id, string Name)>>? wearables;     // per slot, by name
    private Dictionary<uint, string>? wearableNames;
    private List<(byte Id, string Name, Vector4 Colour)>? dyes;

    private const string UndressSmallclothes = "内衣（NPC）";
    private static uint UndressSmallclothesId(int slot) => uint.MaxValue - 256u - (uint)slot;   // (as Glamourer numbers it)

    /// <summary>The game's clothes per slot and its dyes, read once.</summary>
    private void LoadWearables() {
        if(wearables != null) return;
        var bySlot = new Dictionary<int, List<(uint, string)>>();
        foreach(var (slot, _) in UndressRows) bySlot[slot] = new List<(uint, string)>();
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
            // (Glamourer's own "内衣（NPC）" - not an item in the game's list: its made-up id for each slot, first in the list)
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
            Log.Warning($"[undress] the game's clothes couldn't be read: {ex.Message}");
        }
        wearables = bySlot;
        wearableNames = names;
        dyes = dyeList;
    }

    private sealed partial class OptionsWindow : PanelWindow {
        internal static readonly Vector4 SoundLit = new(1f, 0.55f, 0.82f, 1f);
        private string itemFind = string.Empty, dyeFind = string.Empty;
        private const int MostShown = 250;

        // (GPose: who's picked as the giver / the receiver, and the spot)
        private nint poseGiver, poseReceiver;
        private int poseAction;
        // (Type: 0 a shaft in a spot (Hole: which); 1 a hand (Hole: 0 left, 1 right - Kind: 0 a stroke, 1 fingering her pussy, 2 the butthole);
        // 2 carried; 3 a hand held; 4 a leash; 5 a balloon; 6 a rimjob - the giver's mouth)
        // (IPC gives an action by its place here - IpcGpose.cs: a new one goes last)
        internal static readonly (string Label, int Type, int Hole, int Kind)[] PoseActions = {
            ("阴部", 0, 0, 0), ("后庭", 0, 1, 0), ("口部", 0, 2, 0), ("舔后庭", 6, 0, 0), ("乳交", 0, DpsTits, 0),
            ("右手撸动", 1, 1, 0), ("左手撸动", 1, 0, 0), ("右手阴部指交", 1, 1, 1), ("左手阴部指交", 1, 0, 1), ("右手后庭指交", 1, 1, 2), ("左手后庭指交", 1, 0, 2),
            ("抱起", 2, 0, 0), ("牵手", 3, 0, 0), ("牵引绳", 4, 0, 0), ("气球", 5, 0, 0),
        };

        // ---------------------------------------------------------------- DPS (the dynamic penetration system)

        // (the order they're listed in)
        private static readonly int[] DpsOrder = { 0, 2, 1 };
        private static readonly int[] DpsGoOrder = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };
        private static readonly string[] DpsGoNames = Array.ConvertAll(DpsGoOrder, which => DpsNames[which]);

        private enum DpsGroup { Target, Body, Sound, Effects, All }
        private static readonly string[] GroupNames = { "目标互动", "身体", "声音与表情", "其他效果" };
        private static readonly string[] ShortGroupNames = { "目标", "身体", "声音表情", "效果" };
        private int dpsGroup;
        private bool showAdultStats;

        private bool DpsUnavailable() {
            if(!SelfLalafell) return false;
            plugin.dpsPicking = -1;
            plugin.dpsPropOn = false;
            ImGui.TextDisabled("拉拉肥无法使用动态插入系统。");
            return true;
        }

        // GPose also calls this entry point in an auto-sized window. Keep all sections visible there.
        internal bool Dps(Settings config) {
            if(DpsUnavailable()) return false;
            var s = Scale;
            var rowTop = ImGui.GetCursorPosY();
            var rowX = ImGui.GetCursorPosX();
            var rowWidth = UiTheme.InnerAvailWidth;
            var buttonH = MathF.Round(26f * s);
            var label = "自动对齐";
            var labelSize = ImGui.CalcTextSize(label);
            var swSize = new Vector2(MathF.Round(32f * s), MathF.Round(18f * s));
            // (the switch and its label centred against the DPS config button beside it)
            ImGui.SetCursorPos(new Vector2(rowX, rowTop + MathF.Floor((buttonH - labelSize.Y) * 0.5f)));
            ImGui.TextUnformatted(label);
            ImGui.SetCursorPos(new Vector2(rowX + labelSize.X + 9f * s, rowTop + MathF.Floor((buttonH - swSize.Y) * 0.5f)));
            var changed = UiTheme.Switch(label, ref config.AutoAlign);
            var buttonX = labelSize.X + swSize.X + 25f * s;
            if(buttonX + ImGui.CalcTextSize("完整 DPS").X + 38f * s > rowWidth) {
                rowTop += buttonH + ImGui.GetStyle().ItemSpacing.Y;
                buttonX = 0f;
            }
            ImGui.SetCursorPos(new Vector2(rowX + buttonX, rowTop));
            if(UiTheme.SoftButton("dpsconfig", "完整 DPS", FontAwesomeIcon.Cog)) plugin.dpsWindow.ShowPanel(UiPanelState.ButtonCenter);
            UiTheme.Hint("在完整 DPS 窗口中展开「设置」，即可打开「部位设置」。");
            ImGui.SetCursorPos(new Vector2(rowX, rowTop + buttonH + ImGui.GetStyle().ItemSpacing.Y));
            if(!Client.IsGPosing) DpsTarget();
            var saveWidth = ImGui.CalcTextSize("保存").X + 2f * ImGui.GetStyle().FramePadding.X + ImGui.GetStyle().ItemSpacing.X;
            var comboWidth = MathF.Floor(UiTheme.InnerAvailWidth - saveWidth);
            changed |= plugin.DpsPresetsBar(Scale, Math.Clamp(comboWidth / Scale, 1f, 220f));
            changed |= DpsSections(config);
            DpsPose();
            return changed;
        }

        private bool DpsPage(Settings config) {
            if(DpsUnavailable()) return false;
            var s = Scale;
            var width = UiTheme.InnerAvailWidth;
            var buttonWidth = ImGui.CalcTextSize("完整 DPS").X + 48 * s;
            var btnH = MathF.Round(26f * s);
            var headerAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
            UiTheme.CenteredTextAt(headerAt, btnH, "DPS 设置（18+）");
            ImGui.SetCursorScreenPos(new Vector2(headerAt.X + width - buttonWidth, headerAt.Y));
            if(UiTheme.SoftButton("dpsconfig", "完整 DPS", FontAwesomeIcon.Cog, buttonWidth, btnH)) plugin.dpsWindow.ShowPanel(UiPanelState.ButtonCenter);
            UiTheme.Hint("在完整 DPS 窗口中展开「设置」，即可打开「部位设置」。");
            ImGui.SetCursorScreenPos(new Vector2(headerAt.X, headerAt.Y + btnH + ImGui.GetStyle().ItemSpacing.Y));
            if(Client.IsGPosing) {
                plugin.FollowGposeTarget();
                plugin.DrawGposeProfilePicker(s);
            }
            return plugin.DrawDpsSettingsFor(DpsGroups);
        }

        private bool DpsGroups(Settings config) {
            var s = Scale;
            bool changed;
            using(UiTheme.Card("opt_dps_preset", UiTheme.CurrentDark, 12)) {
                var width = UiTheme.InnerAvailWidth;
                var save = ImGui.CalcTextSize("保存").X + 2 * ImGui.GetStyle().FramePadding.X + ImGui.GetStyle().ItemSpacing.X;
                var align = ImGui.CalcTextSize("自动对齐").X + 66 * s;
                var wrap = width < save + align + 140 * s;
                var combo = Math.Clamp(width - save - (wrap ? 0 : align), 1f, 270 * s);
                var start = ImGui.GetCursorPosX();
                changed = InlineSwitch("自动对齐", ref config.AutoAlign, wrap ? 0f : ImGui.GetFrameHeight());
                if(!wrap) {
                    ImGui.SameLine();
                    ImGui.SetCursorPosX(start + width - combo - save);
                }
                changed |= plugin.DpsPresetsBar(s, combo / s);
            }
            ImGui.Spacing();
            var shortLabels = UiTheme.InnerAvailWidth < GroupNames.Length * (ImGui.CalcTextSize("声音与表情").X + 20 * s);
            UiTheme.Segments("dpsGroups", shortLabels ? ShortGroupNames : GroupNames, ref dpsGroup);
            ImGui.Spacing();
            if((DpsGroup)dpsGroup == DpsGroup.Target) {
                if(!Client.IsGPosing) DpsTarget();
                DpsPose();
            } else changed |= DpsSections(config, (DpsGroup)dpsGroup);
            return changed;
        }

        private void DpsTarget() {
            Title("与你的目标");
            using var card = UiTheme.Card("opt_dps_target", UiTheme.CurrentDark);
            var s = Scale;
            var start = ImGui.GetCursorPosX();
            var width = UiTheme.InnerAvailWidth;
            var labelWidth = MathF.Max(32 * s, ImGui.CalcTextSize("攻").X + 8 * s);
            var spotH = MathF.Round(26 * s);
            for(var role = 0; role < 2; role++) {
                var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                UiTheme.CenteredTextAt(rowAt, spotH, role == 0 ? "攻" : "受");
                Tip(role == 0 ? "你是攻方，目标是受方。" : "目标是攻方，你是受方。");
                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + labelWidth, rowAt.Y));
                plugin.settingsWindow.DrawDpsSpots(width - labelWidth, spotH, role == 1, targetOrder: DpsGoOrder, drawPicker: false);
                ImGui.SetCursorPosX(start);
                Rule();
            }
            plugin.settingsWindow.DrawDpsPartPicker();
            if(UiTheme.SoftButton("dpsstop", "停止", FontAwesomeIcon.Stop, danger: true)) plugin.DpsStopAll();
            Tip("结束你和其他人正在进行的动作。也可用 /slappy stop，或走开 5 米。");
            const string note = "选中目标后使用，配对玩家需授权。";
            if(width >= ImGui.GetItemRectSize().X + ImGui.GetStyle().ItemSpacing.X + ImGui.CalcTextSize(note).X)
                UiTheme.SameLineCenteredText(note, UiTheme.TextMuted);
            else
                ImGui.TextColored(UiTheme.TextMuted, note);
            Rule();
            plugin.settingsWindow.DrawCumGroup(width);
        }

        // The main DPS window calls the one-argument overload. Its section set never depends on the options tab.
        internal bool DpsSections(Settings config) => DpsSections(config, DpsGroup.All);

        private bool DpsSections(Settings config, DpsGroup group) {
            var body = group is DpsGroup.All or DpsGroup.Body;
            var sound = group is DpsGroup.All or DpsGroup.Sound;
            var effects = group is DpsGroup.All or DpsGroup.Effects;
            var changed = false;
            if(body) changed |= plugin.HandDpsSettings(config, Scale);
            if(dpsResetDone) { dpsResetDone = false; changed = true; }
            // (lit while they're in use: something in your pussy or butthole - or yours in someone's)
            var takingLow = TakingIn(0) || TakingIn(1);
            var givingLow = plugin.GivingIn(0) || plugin.GivingIn(1);
            var givingHand = plugin.GivingIn(DpsLeftHand) || plugin.GivingIn(DpsRightHand);
            var reacting = takingLow || givingLow || givingHand || plugin.GivingIn(2) || plugin.GivingIn(DpsTits);
            if(group == DpsGroup.Sound) ImGui.SetNextItemOpen(true, ImGuiCond.Once);
            var handNow = givingHand || TakingIn(DpsLeftHand) || TakingIn(DpsRightHand);
            var titsNow = plugin.GivingIn(DpsTits) || TakingIn(DpsTits);
            var mouthNow = TakingIn(2) || plugin.GivingIn(2) || plugin.LickingNow();
            var anyNow = takingLow || givingLow || handNow || titsNow || mouthNow;
            if(sound && DpsSection(17, "音效###dpssounds", anyNow || plugin.ClimaxOn || plugin.SequenceOn, isNew: true)) {
                ImGui.Indent();
                changed |= DpsSoundsBody(config, handNow, titsNow, mouthNow, takingLow || givingLow);
                ImGui.Unindent();
            }
            if(body && DpsSection(3, "晃动###dpsjiggle", takingLow || givingLow)) {
                ImGui.Indent();
                JiggleSettings(config);
                var styles = JigglePartStyles(config);
                // (every part's style at once - each can still be changed on its own, on its row)
                var same = styles[0] == styles[1] && styles[1] == styles[2];   // (the belly's in Bulge)
                // (the word over the sliders, the dropdown over the parts' own dropdowns)
                ImGui.SetCursorPosX(110 * Scale);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("风格");
                ImGui.SameLine(110 * Scale + 160 * Scale + 4 * Scale);
                var allStyle = same ? styles[0] : -1;
                var allItems = new string[JiggleStyleNames.Length + 1];
                Array.Copy(JiggleStyleNames, allItems, JiggleStyleNames.Length);
                allItems[JiggleStyleNames.Length] = "混合";
                var allIdx = same ? styles[0] : JiggleStyleNames.Length;
                if(UiTheme.Combo("##jigglestyleall", ref allIdx, allItems, 90 * Scale) && allIdx < JiggleStyleNames.Length) {
                    for(var j = 0; j < 3; j++) styles[j] = allIdx;
                    changed = true;
                }
                changed |= plugin.ResetIcon("JigglePartStyle[0]", "JigglePartStyle[1]", "JigglePartStyle[2]");
                for(var j = 0; j < 3; j++) {
                    changed |= ImGui.Checkbox($"{JiggleNames[j]}##jiggle{j}", ref config.JiggleOn![j]);
                    ImGui.SameLine(110 * Scale);
                    ImGui.SetNextItemWidth(160 * Scale);
                    var percent = config.JiggleStrength![j] * 100f;
                    if(ImGui.SliderFloat($"##jigglestrength{j}", ref percent, 0f, JiggleMostOf(j) * 100f, "%.0f%%")) { config.JiggleStrength[j] = Math.Clamp(percent / 100f, 0f, JiggleMostOf(j)); changed = true; }
                    // (how this part jiggles)
                    ImGui.SameLine(0, 4 * Scale);
                    var style = styles[j];
                    if(UiTheme.Combo($"##jigglestyle{j}", ref style, JiggleStyleNames, 90 * Scale)) { styles[j] = style; changed = true; }
                    changed |= plugin.ResetIcon($"JiggleOn[{j}]", $"JiggleStrength[{j}]", $"JigglePartStyle[{j}]");
                }
                changed |= ImGui.Checkbox("身体反应##react", ref config.ReactOn);
                ImGui.SameLine(110 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var reactPercent = config.ReactStrength * 100f;
                if(ImGui.SliderFloat("##reactstrength", ref reactPercent, 0f, 300f, "%.0f%%")) { config.ReactStrength = Math.Clamp(reactPercent / 100f, 0f, 3f); changed = true; }
                changed |= plugin.ResetIcon("ReactOn", "ReactStrength");
                ImGui.Unindent();
            }
            if(body && DpsSection(4, "隆起###dpsbulge", takingLow)) {
                ImGui.Indent();
                const int belly = 3;
                changed |= ImGui.Checkbox($"{JiggleNames[belly]}##jiggle{belly}", ref config.JiggleOn![belly]);
                ImGui.SameLine(110 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var bellyPercent = config.JiggleStrength![belly] * 100f;
                if(ImGui.SliderFloat($"##jigglestrength{belly}", ref bellyPercent, 0f, JiggleMostOf(belly) * 100f, "%.0f%%")) { config.JiggleStrength[belly] = Math.Clamp(bellyPercent / 100f, 0f, JiggleMostOf(belly)); changed = true; }
                changed |= plugin.ResetIcon("JiggleOn[3]", "JiggleStrength[3]");
                // (the belly: from how deep in it starts, to how deep it's all the way)
                var depthFrom = config.BellyDepthFrom * 100f;
                var depthTo = config.BellyDepthTo * 100f;
                ImGui.SetCursorPosX(110 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##bellyfrom", ref depthFrom, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthFrom = Math.Clamp(depthFrom / 100f, 0f, BellyDeepest); if(config.BellyDepthTo < config.BellyDepthFrom + 0.01f) config.BellyDepthTo = MathF.Min(config.BellyDepthFrom + 0.01f, BellyDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##bellyto", ref depthTo, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthTo = Math.Clamp(depthTo / 100f, 0f, BellyDeepest); if(config.BellyDepthFrom > config.BellyDepthTo - 0.01f) config.BellyDepthFrom = MathF.Max(config.BellyDepthTo - 0.01f, 0f); changed = true; }
                changed |= plugin.ResetIcon("BellyDepthFrom", "BellyDepthTo");
                ImGui.Unindent();
            }
            // The two mouth actions have separate in-use indicators.
            var licking = plugin.LickingNow();
            var mouthBusy = TakingIn(2) && !licking;
            if(body && DpsSection(5, "口交###dpsblowjob", mouthBusy)) {
                ImGui.Indent();
                // (the mouth: the face goes with it)
                changed |= ImGui.Checkbox("张开嘴##mouthopens", ref config.MouthOpens);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                // (how wide: 100% as the shape was made - kept as the jaw's degrees, 18 to the 100%)
                var openPercent = Math.Clamp(config.MouthJaw / 18f, 0.25f, 2f) * 100f;
                if(ImGui.SliderFloat("##mouthjaw", ref openPercent, 25f, 200f, "%.0f%%")) { config.MouthJaw = Math.Clamp(openPercent / 100f, 0.25f, 2f) * 18f; changed = true; }
                changed |= plugin.ResetIcon("MouthOpens", "MouthJaw");
                changed |= ImGui.Checkbox("喉部隆起##throaton", ref config.ThroatOn);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var throatPercent = config.ThroatStrength * 100f;
                if(ImGui.SliderFloat("##throatstrength", ref throatPercent, 0f, 300f, "%.0f%%")) { config.ThroatStrength = Math.Clamp(throatPercent / 100f, 0f, 3f); changed = true; }
                changed |= plugin.ResetIcon("ThroatOn", "ThroatStrength");
                // (the throat: from how deep in it starts, to how deep it's all the way - its own, not the belly's)
                var throatFrom = config.ThroatDepthFrom * 100f;
                var throatTo = config.ThroatDepthTo * 100f;
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##throatfrom", ref throatFrom, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthFrom = Math.Clamp(throatFrom / 100f, 0f, ThroatDeepest); if(config.ThroatDepthTo < config.ThroatDepthFrom + 0.01f) config.ThroatDepthTo = MathF.Min(config.ThroatDepthFrom + 0.01f, ThroatDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##throatto", ref throatTo, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthTo = Math.Clamp(throatTo / 100f, 0f, ThroatDeepest); if(config.ThroatDepthFrom > config.ThroatDepthTo - 0.01f) config.ThroatDepthFrom = MathF.Max(config.ThroatDepthTo - 0.01f, 0f); changed = true; }
                changed |= plugin.ResetIcon("ThroatDepthFrom", "ThroatDepthTo");
                ImGui.Spacing();
                var oralLabelW = 130 * Scale;
                changed |= ImGui.Checkbox("头部起伏##oralbob", ref config.OralBob);
                UiTheme.Hint("头部会自己在柱体上前后起伏。配对玩家也会看到你设置的速度与深度。");
                ImGui.BeginDisabled(!config.OralBob);
                ImGui.SameLine(oralLabelW);
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                var bobSpeed = Math.Clamp(config.OralBobSpeed, 10f, 120f);
                if(ImGui.SliderFloat("##oralbobspeed", ref bobSpeed, 10f, 120f, "%.0f 次/分")) { config.OralBobSpeed = Math.Clamp(bobSpeed, 10f, 120f); changed = true; }
                changed |= plugin.ResetIcon("OralBobSpeed");
                // (its depths: from this much of the shaft in, to this much - two shares of its length)
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "起止深度");
                UiTheme.Hint("两个数值均为柱体长度的百分比，终点至少比起点深 2%。");
                ImGui.SameLine(oralLabelW);
                var depthW = MathF.Floor((MathF.Min(160f * Scale, UiTheme.InnerAvailWidth) - 4f * Scale) / 2f);
                var bobFrom = Math.Clamp(config.OralBobFrom * 100f, 2f, 93f);
                ImGui.SetNextItemWidth(depthW);
                var fromChanged = ImGui.SliderFloat("##oralbobfrom", ref bobFrom, 2f, 93f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(depthW);
                var bobTo = Math.Clamp(config.OralBobTo * 100f, bobFrom + 2f, 95f);
                var toChanged = ImGui.SliderFloat("##oralbobto", ref bobTo, 4f, 95f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
                if(fromChanged || toChanged) {
                    config.OralBobFrom = MathF.Min(bobFrom, bobTo - 2f) / 100f;
                    config.OralBobTo = bobTo / 100f;
                    changed = true;
                }
                changed |= plugin.ResetIcon("OralBobFrom", "OralBobTo");
                ImGui.EndDisabled();
                ImGui.Unindent();
            }
            if(body && DpsSection(15, "舔穴###dpslicking", licking)) {
                ImGui.Indent();
                var oralLabelW = 130 * Scale;
                changed |= ImGui.Checkbox("舔舐##orallick", ref config.OralLick);
                UiTheme.Hint("对方没有可见柱体时，头部会自动上下舔舐。");
                ImGui.BeginDisabled(!config.OralLick);
                ImGui.SameLine(oralLabelW);
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                var lickSpeed = Math.Clamp(config.OralLickSpeed, 10f, 150f);
                if(ImGui.SliderFloat("##orallickspeed", ref lickSpeed, 10f, 150f, "%.0f 次/分")) { config.OralLickSpeed = Math.Clamp(lickSpeed, 10f, 150f); changed = true; }
                changed |= plugin.ResetIcon("OralLick", "OralLickSpeed");
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "每次长度");
                ImGui.SameLine(oralLabelW);
                var lickLength = Math.Clamp(config.OralLickLength, 0.01f, 0.1f) * 100f;
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                if(ImGui.SliderFloat("##orallicklength", ref lickLength, 1f, 10f, "%.1f 厘米")) { config.OralLickLength = Math.Clamp(lickLength / 100f, 0.01f, 0.1f); changed = true; }
                changed |= plugin.ResetIcon("OralLickLength");
                changed |= ImGui.Checkbox("伸舌##oraltongue", ref config.OralTongue);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "舔舐音量");
                ImGui.SameLine(oralLabelW);
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                var lickVolume = Math.Clamp(config.OralLickVolume, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("##orallickvolume", ref lickVolume, 0f, 200f, "%.0f%%")) { config.OralLickVolume = Math.Clamp(lickVolume / 100f, 0f, 2f); changed = true; }
                changed |= plugin.ResetIcon("OralTongue", "OralLickVolume");
                ImGui.EndDisabled();
                // (how close the mouth gets - each its own: a pussy, a rimjob; whether it licks by itself or not)
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "距离（阴部）");
                Tip("调整嘴与阴部之间的距离：数值越大离得越远，小于 0 时贴得更近。右键归零。");
                ImGui.SameLine(oralLabelW);
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                var gapFront = Math.Clamp(config.OralLickGap, -20f, 20f);
                if(ImGui.SliderFloat("##orallickgap", ref gapFront, -20f, 20f, "%.1f 厘米")) { config.OralLickGap = Math.Clamp(gapFront, -20f, 20f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralLickGap = 0f; changed = true; }
                changed |= plugin.ResetIcon("OralLickGap");
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "距离（后庭）");
                Tip("舔后庭时调整嘴与后庭之间的距离：数值越大离得越远，小于 0 时贴得更近。右键归零。");
                ImGui.SameLine(oralLabelW);
                ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
                var gapBehind = Math.Clamp(config.OralRimGap, -20f, 20f);
                if(ImGui.SliderFloat("##oralrimgap", ref gapBehind, -20f, 20f, "%.1f 厘米")) { config.OralRimGap = Math.Clamp(gapBehind, -20f, 20f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralRimGap = 0f; changed = true; }
                changed |= plugin.ResetIcon("OralRimGap");
                ImGui.Unindent();
            }
            if(body && DpsSection(16, "乳交###dpstitjob", plugin.ReceivingIn(DpsTits), isNew: true)) {
                ImGui.Indent();
                changed |= TitsSettings(config);
                ImGui.Unindent();
            }
            // (the butthole, the pussy: they open round it - each lit while something's in it)
            if(body) changed |= HoleHeader(6, "后庭###dpsbutthole", 1, ref config.ButtholeOpens, ref config.ButtholeStrength, ref config.ButtholeGapes, config);
            if(body) changed |= HoleHeader(7, "阴部###dpspussy", 0, ref config.PussyOpens, ref config.PussyStrength, ref config.PussyGapes, null, config);
            if(sound && DpsSection(8, "面部表情###dpsfaces", reacting)) {
                ImGui.Indent();
                changed |= plugin.DrawFaces();
                ImGui.Unindent();
            }
            if(effects && DpsSection(10, "卡点位置（实验性）###dpsknot", takingLow)) {
                ImGui.Indent();
                changed |= plugin.DrawKnot();
                ImGui.Unindent();
            }
            if(effects && DpsSection(14, "高潮###dpsclimax", plugin.ClimaxOn, isNew: true)) {
                ImGui.Indent();
                changed |= ImGui.Checkbox("启用高潮悬浮按钮##climaxui", ref config.ClimaxUi);
                Tip("心形悬浮按钮：高潮、设置、清理、排出——滚轮可调 DPS 速度。");
                changed |= plugin.ResetIcon("ClimaxUi");
                ImGui.SameLine();
                changed |= ImGui.Checkbox("随游戏界面隐藏##heartuihide", ref plugin.mainConfig.HeartHideWithUi);
                Tip("随游戏界面一起隐藏。关闭后，即使隐藏游戏 UI 也会继续显示。");
                changed |= plugin.ResetIconMine("HeartHideWithUi");
                if(!config.ClimaxUi) ImGui.BeginDisabled();
                ImGui.SetNextItemWidth(220 * Scale);
                var heartSize = (int)MathF.Round(config.HeartScale * 100f);
                if(ImGui.SliderInt("高潮按钮大小##climaxui", ref heartSize, 50, 200, "%d%%")) { config.HeartScale = Math.Clamp(heartSize / 100f, 0.5f, 2f); changed = true; }
                changed |= plugin.ResetIcon("HeartScale");
                ImGui.SetNextItemWidth(220 * Scale);
                var heartOpacity = (int)MathF.Round(config.HeartOpacity * 100f);
                if(ImGui.SliderInt("高潮按钮不透明度##climaxui", ref heartOpacity, 10, 100, "%d%%")) { config.HeartOpacity = Math.Clamp(heartOpacity / 100f, 0.1f, 1f); changed = true; }
                changed |= plugin.ResetIcon("HeartOpacity");
                if(!config.ClimaxUi) ImGui.EndDisabled();
                ImGui.Unindent();
            }
            if(effects && DpsSection(18, "液体###dpsliquids", plugin.SquirtBusy || plugin.MilkBusy, isNew: true)) {
                ImGui.Indent();
                // (where the milk comes out - clicked on a nipple, the other mirrored)
                if(ImGui.Button(plugin.fluidPicking == 2 ? "正在选择…（Esc 取消）##liqnipple" : "选择乳头位置##liqnipple")) plugin.fluidPicking = plugin.fluidPicking == 2 ? 0 : 2;
                Tip("点击一侧乳头——另一侧会同步到对应位置。未选择时使用两侧乳尖。");
                if(config.MilkSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqnipple")) { config.MilkSpotSet = false; changed = true; } }
                ImGui.SetNextItemWidth(160 * Scale);
                var milkThick = Math.Clamp(config.MilkThickness, 0.3f, 6f) * 100f;
                if(ImGui.SliderFloat("乳汁粗细##milkthick", ref milkThick, 30f, 600f, "%.0f%%")) { config.MilkThickness = Math.Clamp(milkThick / 100f, 0.3f, 6f); changed = true; }
                changed |= plugin.ResetIcon("MilkThickness");
                changed |= ImGui.Checkbox("乳交时滴奶##milkdrips", ref config.MilkDrips);
                Tip("胸部夹住柱体期间，乳头会滴出乳汁。");
                changed |= plugin.ResetIcon("MilkDrips");
                changed |= ImGui.Checkbox("插入时滴奶##milkdripsdps", ref config.MilkDripsDps);
                Tip("任何使用你的口部、后庭、阴部或柱体的 DPS 持续半分钟后，乳头开始滴奶——直到结束。");
                changed |= plugin.ResetIcon("MilkDripsDps");
                changed |= ImGui.Checkbox("高潮时喷奶##lactateclimax", ref config.LactateOnClimax);
                Tip("高潮时胸部会喷出乳汁——心形旁也会出现「喷奶」按钮（与「高潮 / 喷液」并列；单独触发高潮或喷液不会带出乳汁）。");
                changed |= plugin.ResetIcon("LactateOnClimax");
                // (where squirting and the drips come out - clicked on your pussy)
                if(ImGui.Button(plugin.fluidPicking == 1 ? "正在选择…（Esc 取消）##liqpussy" : "选择阴部液体位置##liqpussy")) plugin.fluidPicking = plugin.fluidPicking == 1 ? 0 : 1;
                Tip("点击身体上液体喷出的位置。未选择时使用配置穴中的阴部位置。");
                if(config.SquirtSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqpussy")) { config.SquirtSpotSet = false; changed = true; } }
                ImGui.SetNextItemWidth(160 * Scale);
                var pussyThick = Math.Clamp(config.SquirtThickness, 0.3f, 6f) * 100f;
                if(ImGui.SliderFloat("阴部液体粗细##squirtthick", ref pussyThick, 30f, 600f, "%.0f%%")) { config.SquirtThickness = Math.Clamp(pussyThick / 100f, 0.3f, 6f); changed = true; }
                changed |= plugin.ResetIcon("SquirtThickness");
                changed |= ImGui.Checkbox("阴部滴液##pussydrips", ref config.PussyDrips);
                Tip("被手指抚弄半分钟后，阴部开始滴液——直到手指离开。");
                changed |= plugin.ResetIcon("PussyDrips");
                changed |= ImGui.Checkbox("高潮时喷液##squirtclimax", ref config.SquirtOnClimax);
                Tip("拥有阴部时：高潮会让你喷液——呈水柱状，或在插入物周围喷溅。");
                changed |= plugin.ResetIcon("SquirtOnClimax");
                ImGui.TextDisabled(plugin.EditingAnActor ? "该演员的设置——仅在你屏幕上显示。" : "8 米内的配对玩家可以看到。");
                plugin.DrawFluidSpots();   // (the picked spots shown while this is open)
                ImGui.Unindent();
            }
            if(effects && DpsSection(12, "射精###dpscum", plugin.DripTestBusy || plugin.ClimaxOn || reacting)) {
                ImGui.Indent();
                changed |= CumSettings(config);
                ImGui.Unindent();
            }
            if(body && DpsSection(13, "柱体###dpspenis", plugin.ClimaxOn)) {
                ImGui.Indent();
                changed |= PenisSettings(config);
                ImGui.Unindent();
            }
            if(effects && DpsSection(11, "布娃娃###dpsdangle", false)) {
                ImGui.Indent();
                changed |= ImGui.Checkbox("保持布娃娃##dpspermadangle", ref config.PermaDangle);
                Tip("使用「全部停止」或 /slappy stop 时，保留当前的布娃娃效果。");
                changed |= plugin.ResetIcon("PermaDangle");
                changed |= plugin.DrawDangleParts(110f);
                ImGui.Unindent();
            }
            if(dpsResetDone) { dpsResetDone = false; changed = true; }
            return changed;
        }

        // (the DPS window's settings as a list on the left and the one picked on the right: just that one's settings drawn,
        // no bars - and each one's "in use" kept for the list)
        internal int dpsDetail = -1;
        internal bool dpsResetDone;   // (a dropdown's Reset clicked: saved like any change)
        internal static readonly string[] DpsSectionNames = { "手部", "", "音效", "晃动", "顶起", "口交", "后庭", "阴部", "表情", "叫声", "卡点位置", "布娃娃", "射精", "柱体", "高潮", "舔穴", "乳交", "音效", "液体" };
        internal readonly bool[] dpsSectionLit = new bool[DpsSectionNames.Length];

        /// <summary>One of the DPS settings' sections: its bar (lit while in use) - or, the window showing one at a time,
        /// whether it's the one picked.</summary>
        internal bool DpsSection(int index, string label, bool lit, Vector4? litColour = null, bool isNew = false) {
            if(index >= 0 && index < dpsSectionLit.Length) dpsSectionLit[index] = lit;
            if(dpsDetail >= 0) return index == dpsDetail;
            var colour = litColour ?? UiTheme.Rose;
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, Vector4.Lerp(UiTheme.CardBg, colour, 0.25f));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Vector4.Lerp(UiTheme.CardBg, colour, 0.36f));
            }
            // A borderless child has no padding even if its parent pushes WindowPadding.
            var headerShift = MathF.Max(0f, MathF.Floor(ImGui.GetCursorStartPos().X * 0.5f - 0.5f));
            var headerX = ImGui.GetCursorPosX();
            if(headerShift > 0f) ImGui.SetCursorPosX(headerX + headerShift);
            var open = ImGui.CollapsingHeader(label, ImGuiTreeNodeFlags.AllowItemOverlap);
            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            if(headerShift > 0f) ImGui.SetCursorPosX(headerX);
            if(lit) ImGui.PopStyleColor(2);
            // (new: rounded accent pill at the bar's far right)
            if(isNew) {
                const string tag = "新!";
                var size = ImGui.CalcTextSize(tag);
                var padX = 6f * Scale;
                var padY = 1.5f * Scale;
                var pillW = size.X + padX * 2f;
                var pillH = MathF.Min(max.Y - min.Y - 2f * Scale, size.Y + padY * 2f);
                var pillMin = new Vector2(max.X - pillW - 6f * Scale, min.Y + (max.Y - min.Y - pillH) * 0.5f);
                var draw = ImGui.GetWindowDrawList();
                var badgeBg = UiTheme.AccentSoft;
                var badgeText = UiTheme.Violet;
                draw.AddRectFilled(pillMin, pillMin + new Vector2(pillW, pillH), ImGui.GetColorU32(badgeBg), pillH * 0.5f);
                draw.AddText(new Vector2(pillMin.X + padX, pillMin.Y + (pillH - size.Y) * 0.5f), ImGui.GetColorU32(badgeText), tag);
            }
            // (open: Reset at the bar's far right - everything in it back to as it comes)
            if(open && plugin.DpsSectionHasReset(index)) {
                var back = ImGui.GetCursorScreenPos();
                var same = plugin.DpsSectionIsDefault(index);
                const string word = "重置";
                var h = MathF.Max(16f * Scale, MathF.Min(max.Y - min.Y - 4f * Scale, 22f * Scale));
                var w = MathF.Round(ImGui.CalcTextSize(word).X + 18f * Scale);
                var right = max.X - (isNew ? 46f * Scale : 8f * Scale);
                ImGui.SetCursorScreenPos(new Vector2(right - w, MathF.Round(min.Y + (max.Y - min.Y - h) * 0.5f)));
                var pressed = false;
                if(same) ImGui.BeginDisabled();
                if(UiTheme.SoftButton($"dpsreset{index}", word, width: w, height: h)) pressed = true;
                if(same) ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Tip(same ? "此分区全部为默认值" : "将此分区全部还原默认值");
                if(pressed && !same) { plugin.DpsSectionReset(index); dpsResetDone = true; }
                ImGui.SetCursorScreenPos(back);
            }
            return open;
        }

        private bool TitsSettings(Settings config) {
            var width = Math.Clamp(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("胸部起伏").X - ImGui.GetStyle().ItemInnerSpacing.X, 1f, 160 * Scale);
            // The displayed units are percent and cm. The settings use factors and metres.
            bool Slider(string label, ref float value, float min, float max, float reset, string format, string tip) {
                var display = Math.Clamp(value * 100f, min, max);
                ImGui.SetNextItemWidth(width);
                var edited = ImGui.SliderFloat(label, ref display, min, max, format, ImGuiSliderFlags.AlwaysClamp);
                var restore = ImGui.IsItemClicked(ImGuiMouseButton.Right);
                if(restore) value = reset;
                else if(edited) value = Math.Clamp(display, min, max) / 100f;
                Tip(tip);
                return edited || restore;
            }
            var changed = Slider("胸部起伏##titsmove", ref config.TitsMove, 0f, 200f, 0.5f, "%.0f%%", "调整胸部上下移动的幅度，右键恢复为 50%。");
            changed |= plugin.ResetIcon("TitsMove");
            changed |= UiTheme.SwitchRow("左右交替##titsmirror", ref config.TitsMirror, reset: () => plugin.ResetIcon("TitsMirror"));
            Tip("一侧上升时，另一侧下降。");
            changed |= UiTheme.SwitchRow("下蹲贴近柱体##titscrouch", ref config.TitsCrouch, reset: () => plugin.ResetIcon("TitsCrouch"));
            Tip("开始时自动下蹲，让胸部贴近柱体。\n按住俯身下蹲键并滚动滚轮可继续调整。");
            changed |= Slider("身体起伏##titsbob", ref config.TitsBob, 0f, 300f, 0.25f, "%.0f%%", "调整身体随胸部起伏的幅度，右键恢复为 25%。");
            changed |= plugin.ResetIcon("TitsBob");
            changed |= Slider("深度##titsdepth", ref config.TitsDepth, -10f, 4f, 0f, "%.1f 厘米", "调整柱体在乳沟中的深度。数值越大越贴近胸口，右键归零。");
            changed |= plugin.ResetIcon("TitsDepth");
            return changed;
        }

        /// <summary>DPS 音效：操作与高潮音效、撞击声、叫声、口交声、房间混响与可听距离。</summary>
        private bool DpsSoundsBody(Settings config, bool handNow, bool titsNow, bool mouthNow, bool lowNow) {
            var changed = plugin.DpsSoundSettings(config, Scale, handNow, titsNow, lowNow, plugin.ClimaxOn || plugin.SequenceOn, plugin.SequenceOn || plugin.SoloSeqOn, plugin.FingeringAnyNow());
            const string offReceiver = "撞击声来自被插入的一方，使用对方设定的音量。口部没有声音。";
            changed |= ImGui.Checkbox("启用撞击声##plap", ref config.PlapOn);
            Tip(offReceiver);
            ImGui.BeginDisabled(!config.PlapOn);
            var width = MathF.Min(200 * Scale, ImGui.CalcItemWidth());
            var plap = Math.Clamp(config.PlapSound, 0, PlapNames.Length - 1);
            if(UiTheme.Combo("音效##plap", ref plap, PlapNames, width)) { config.PlapSound = plap; changed = true; }
            Tip(offReceiver);
            changed |= plugin.ResetIcon("PlapOn", "PlapSound");
            var boost = Math.Clamp(config.PlapBoost, 0f, 2f) * 100f;
            ImGui.SetNextItemWidth(width);
            if(ImGui.SliderFloat("音量##plap", ref boost, 0f, 200f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp)) {
                config.PlapBoost = MathF.Round(boost) / 100f;
                changed = true;
            }
            Tip(offReceiver);
            changed |= plugin.ResetIcon("PlapBoost");
            ImGui.EndDisabled();
            changed |= plugin.SoundFarSlider("撞击可听距离##plapfar", ref plugin.mainConfig.PlapFar, 16f, Scale, reset: "PlapFar");
            changed |= plugin.DrawMoans();
            changed |= plugin.SoundFarSlider("叫声可听距离##moanfar", ref plugin.mainConfig.MoanFar, 13f, Scale, reset: "MoanFar");
            changed |= ImGui.Checkbox("吮吸声##bjsucks", ref config.BjSucks);
            ImGui.SameLine(130 * Scale);
            var suckPick = Math.Clamp(config.BjSuckSound, 0, BjSuckNames.Length - 1);
            if(UiTheme.Combo("##bjsuckpick", ref suckPick, BjSuckNames, 160 * Scale)) { config.BjSuckSound = suckPick; changed = true; }
            changed |= plugin.ResetIcon("BjSucks", "BjSuckSound");
            ImGui.SameLine(0, 4 * Scale);
            ImGui.SetNextItemWidth(90 * Scale);
            var suckPercent = Math.Clamp(config.BjVolume, 0f, 2f) * 100f;
            if(ImGui.SliderFloat("##bjvolume", ref suckPercent, 0f, 200f, "%.0f%%")) { config.BjVolume = Math.Clamp(suckPercent / 100f, 0f, 2f); changed = true; }
            Tip("音量大小：数值越高越响，越低越轻。");
            changed |= plugin.ResetIcon("BjVolume");
            changed |= ImGui.Checkbox("干呕声##bjgags", ref config.BjGags);
            ImGui.SameLine(130 * Scale);
            var gagPick = Math.Clamp(config.BjGagSound, 0, BjGagNames.Length - 1);
            if(UiTheme.Combo("##bjgagpick", ref gagPick, BjGagNames, 160 * Scale)) { config.BjGagSound = gagPick; changed = true; }
            changed |= plugin.ResetIcon("BjGags", "BjGagSound");
            ImGui.SameLine(0, 4 * Scale);
            ImGui.SetNextItemWidth(90 * Scale);
            var gagPercent = Math.Clamp(config.BjGagVolume, 0f, 2f) * 100f;
            if(ImGui.SliderFloat("##bjgagvolume", ref gagPercent, 0f, 200f, "%.0f%%")) { config.BjGagVolume = Math.Clamp(gagPercent / 100f, 0f, 2f); changed = true; }
            Tip("音量大小：数值越高越响，越低越轻。");
            changed |= plugin.ResetIcon("BjGagVolume");
            changed |= plugin.SoundFarSlider("口交与舔穴可听距离##mouthfar", ref plugin.mainConfig.MouthFar, 10f, Scale, reset: "MouthFar");
            changed |= ImGui.Checkbox("房间混响##roomecho", ref config.RoomEcho);
            Tip("你的撞击声会带上轻微回声，距离越远越闷。其他人听到的也是这样。");
            changed |= plugin.ResetIcon("RoomEcho");
            return changed;
        }

        private Vector3? cumColourEdit;   // (the colour being picked - put on once it's let go of: each new colour is a new model)

        /// <summary>The Cum dropdown: its colour, glow, how solid, how thick - and the test, dripping out of a spot.</summary>
        private bool CumSettings(Settings config) {
            var changed = UiTheme.SwitchRow("显示精液##cumon", ref plugin.mainConfig.CumOn, reset: () => plugin.ResetIconMine("CumOn"));
            UiTheme.Hint("关闭后清除本机画面上的精液效果，不会向 Corruption 发送清理指令。");
            ImGui.BeginDisabled(!plugin.mainConfig.CumOn);
            var colour = cumColourEdit ?? config.CumColor;
            ImGui.SetNextItemWidth(220 * Scale);
            if(ImGui.ColorEdit3("颜色##cum", ref colour, ImGuiColorEditFlags.NoInputs)) cumColourEdit = colour;
            if(cumColourEdit is { } picked && !ImGui.IsItemActive() && !ImGui.IsPopupOpen("##cumpicker", ImGuiPopupFlags.AnyPopupId)) {
                config.CumColor = picked;
                cumColourEdit = null;
                changed = true;
            }
            if(plugin.ResetIcon("CumColor")) { cumColourEdit = null; changed = true; }
            // (ropes only, or droplets with them)
            var comboWidth = Math.Clamp(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("形状").X - ImGui.GetStyle().ItemInnerSpacing.X, 1f, 220 * Scale);
            var style = config.CumDroplets ? 1 : 0;
            if(UiTheme.Combo("样式##cum", ref style, CumStyleNames, comboWidth)) { config.CumDroplets = style == 1; changed = true; }
            changed |= plugin.ResetIcon("CumDroplets");
            var shape = config.CumSplats ? 1 : 0;
            if(UiTheme.Combo("形状##cum", ref shape, CumShapeNames, comboWidth)) { config.CumSplats = shape == 1; changed = true; }
            changed |= plugin.ResetIcon("CumSplats");
            ImGui.SetNextItemWidth(comboWidth);
            var thick = (int)MathF.Round(config.CumThickness * 100f);
            if(ImGui.SliderInt("粗细##cum", ref thick, 40, 200, "%d%%")) { config.CumThickness = Math.Clamp(thick / 100f, 0.4f, 2f); changed = true; }
            Tip("液滴和滴落的大小。");
            changed |= plugin.ResetIcon("CumThickness");
            // (each rope's thickness: somewhere between the two - on top of the thickness)
            var rangeLabels = ImGui.CalcTextSize("至丝束粗细").X + 2 * ImGui.GetStyle().ItemSpacing.X + ImGui.GetStyle().ItemInnerSpacing.X;
            var rangeWidth = Math.Clamp(MathF.Floor((UiTheme.InnerAvailWidth - rangeLabels) * 0.5f), 1f, 100 * Scale);
            var thin = (int)MathF.Round(config.CumRopeThickMin * 100f);
            var fat = (int)MathF.Round(config.CumRopeThickMax * 100f);
            ImGui.SetNextItemWidth(rangeWidth);
            if(ImGui.SliderInt("##cumropethin", ref thin, 30, 100, "%d%%")) { config.CumRopeThickMin = Math.Clamp(thin / 100f, 0.3f, 1f); if(config.CumRopeThickMax < config.CumRopeThickMin) config.CumRopeThickMax = config.CumRopeThickMin; changed = true; }
            Tip("每道射束的粗细会在这两个值之间随机变化。");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("至");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(rangeWidth);
            if(ImGui.SliderInt("丝束粗细##cum", ref fat, 30, 100, "%d%%")) { config.CumRopeThickMax = Math.Clamp(fat / 100f, 0.3f, 1f); if(config.CumRopeThickMin > config.CumRopeThickMax) config.CumRopeThickMin = config.CumRopeThickMax; changed = true; }
            Tip("每道射束的粗细会在这两个值之间随机变化。");
            changed |= plugin.ResetIcon("CumRopeThickMin", "CumRopeThickMax");
            ImGui.SetNextItemWidth(comboWidth);
            var amountPercent = (int)MathF.Round(config.CumAmount * 100f);
            if(ImGui.SliderInt("总量##cum", ref amountPercent, 25, 300, "%d%%")) { config.CumAmount = Math.Clamp(amountPercent / 100f, 0.25f, 3f); changed = true; }
            Tip("射出的量。");
            changed |= plugin.ResetIcon("CumAmount");
            // (how far: each throb somewhere between the two)
            var near = (int)MathF.Round(config.CumDistanceMin * 100f);
            var far = (int)MathF.Round(config.CumDistanceMax * 100f);
            ImGui.SetNextItemWidth(rangeWidth);
            if(ImGui.SliderInt("##cumnear", ref near, 10, 150, "%d%%")) { config.CumDistanceMin = Math.Clamp(near / 100f, 0.1f, 1.5f); if(config.CumDistanceMax < config.CumDistanceMin) config.CumDistanceMax = config.CumDistanceMin; changed = true; }
            Tip("射出的距离远近。");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("至");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(rangeWidth);
            if(ImGui.SliderInt("射程##cum", ref far, 10, 150, "%d%%")) { config.CumDistanceMax = Math.Clamp(far / 100f, 0.1f, 1.5f); if(config.CumDistanceMin > config.CumDistanceMax) config.CumDistanceMin = config.CumDistanceMax; changed = true; }
            Tip("射出的距离远近。");
            changed |= plugin.ResetIcon("CumDistanceMin", "CumDistanceMax");
            ImGui.SetNextItemWidth(comboWidth);
            var spreadPercent = (int)MathF.Round(config.CumSpread * 100f);
            if(ImGui.SliderInt("散布##cum", ref spreadPercent, 0, 100, "%d%%")) { config.CumSpread = Math.Clamp(spreadPercent / 100f, 0f, 1f); changed = true; }
            Tip("射束的分散程度——每道朝向略有不同，轨迹更曲折。");
            changed |= plugin.ResetIcon("CumSpread");
            if(ImGui.Checkbox("入眼时闭眼反应##cum", ref config.CumEyeClose)) changed = true;
            Tip("落在眼睛上或眼周时会自动闭上那只眼。");
            changed |= plugin.ResetIcon("CumEyeClose");
            ImGui.SameLine();
            ImGui.BeginDisabled(plugin.KeptCount == 0);
            if(ImGui.Button("清理##cum")) plugin.CleanUpCum();
            ImGui.EndDisabled();
            ImGui.EndDisabled();
            return changed;
        }

        internal static readonly string[] CumStyleNames = { "仅丝束", "丝束 + 液滴" };
        internal static readonly string[] CumShapeNames = { "平滑", "飞溅" };

        internal static readonly string[] CageSquirtStyles = { "水柱", "喷溅" };

        /// <summary>The Penis dropdown - and at its bottom, the cages set up.</summary>
        private bool PenisSettings(Settings config) {
            var changed = PenisSettingsBody(config);
            if(!plugin.EditingAnActor && ImGui.TreeNode("贞操锁设置##cagesetup")) {
                if(SelfActor() is { } me && plugin.CageOf(me.Address) is { } cage)
                    ImGui.TextDisabled($"已穿戴贞操锁：{(cage.Item != 0 && plugin.wearableNames != null && plugin.wearableNames.TryGetValue(cage.Item, out var n) ? n : "已配置")}——射精与滴落从锁孔流出。");
                changed |= UiTheme.SwitchRow("锁内喷液##cagesquirt", ref config.CageSquirt, reset: () => plugin.ResetIcon("CageSquirt"));
                UiTheme.Hint("穿戴贞操锁高潮时：从锁孔喷出透明液体而非精液。");
                if(config.CageSquirt) {
                    changed |= UiTheme.Combo("喷液方式##cagesquirtstyle", ref config.CageSquirtStyle, CageSquirtStyles, 130 * Scale);
                }
                if(UiTheme.SoftButton("setupcages", "配置贞操锁", FontAwesomeIcon.Lock)) plugin.cageWindow.ShowPanel();
                UiTheme.Hint("选择作为贞操锁的装备，并设置每件的锁孔与滴落位置。");
                ImGui.TreePop();
            }
            return changed;
        }

        /// <summary>The Penis dropdown: whether you shoot taking it - and the tip's opening, where the shots come from.</summary>
        private bool PenisSettingsBody(Settings config) {
            var changed = false;
            if(UiTheme.SwitchRow(plugin.EditingAnActor ? "该演员有柱体##ihavepenis" : "我有柱体##ihavepenis", ref config.IHavePenis, reset: () => plugin.ResetIcon("IHavePenis"))) {
                if(config.IHavePenis) config.IHavePussy = false;   // (the two: one or the other)
                changed = true;
            }
            UiTheme.Hint("即使身上未检测到，也始终视为拥有柱体。\n关闭：照常从角色模型检测。");
            changed |= ImGui.Checkbox("动态软硬##penisrests", ref config.PenisRests);
            Tip("无人触碰时逐渐变软，被触碰时重新变硬。");
            changed |= plugin.ResetIcon("PenisRests");
            changed |= UiTheme.SwitchRow("始终保持柔软##penispermasoft", ref config.PenisPermaSoft, reset: () => plugin.ResetIcon("PenisPermaSoft"));
            UiTheme.Hint("开启后，即使被触碰或使用也会保持柔软。");
            changed |= ImGui.Checkbox("柱体物理##penisphysicson", ref config.PenisPhysicsOn);
            Tip("移动时随身体晃动弹跳——硬时幅度小，软时幅度大。");
            changed |= plugin.ResetIcon("PenisPhysicsOn");
            // (which one you wear - read off your body, looked at again now: only its opening shown)
            // (an actor's settings shown: its body's, not yours)
            var theirs = plugin.EditingAnActor;
            var whose = theirs ? plugin.HoleActor : SelfActor()?.Address ?? 0;
            var mode = whose != 0 ? plugin.PenisModeOf(whose) : PenisNone;
            if(whose != 0) plugin.RequestSkin(whose);
            ImGui.TextUnformatted(theirs
                ? mode switch { PenisErect => "该演员佩戴的是硬态柱体模型。", PenisFlaccid => "该演员佩戴的是软态柱体模型。", _ => "未检测到柱体——该演员承受时不会触发射精。" }
                : mode switch { PenisErect => "当前佩戴的是硬态柱体模型。", PenisFlaccid => "当前佩戴的是软态柱体模型。", _ => "未检测到柱体——承受时不会触发射精。" });
            if(mode == PenisNone) return changed;
            if(mode == PenisErect) {
                changed |= ImGui.Checkbox("高潮后变软，次数：##penissoftens", ref config.PenisSoftens);
                Tip("如果仍在撸动，只会半软——10–20 秒后再次变硬。也可用 /slappy soft | hard | penis 0-100 手动设置。");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(90 * Scale);
                var cums = config.PenisSoftAfterCums;
                if(ImGui.InputInt("##penissoftcums", ref cums)) { config.PenisSoftAfterCums = Math.Clamp(cums, 1, 10); changed = true; }
                changed |= plugin.ResetIcon("PenisSoftens", "PenisSoftAfterCums");
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("次");
                if(config.PenisRests) {
                    ImGui.SetNextItemWidth(220 * Scale);
                    changed |= ImGui.SliderFloat("保持硬度时长##penisstays", ref config.PenisStaysHard, 0.5f, 30f, "%.1f 分钟");
                    Tip("无人触碰超过这段时间后会开始变软。触碰、撸动或拍打会再次变硬。");
                    changed |= plugin.ResetIcon("PenisStaysHard");
                }
                ImGui.TextColored(UiTheme.TextMuted, "软态设置");
                var swingWidth = Math.Clamp(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("向外 / 向内偏移").X - ImGui.GetStyle().ItemInnerSpacing.X, 80 * Scale, 220 * Scale);
                void SoftSlider(string label, string reset, ref float value, string hint, bool offset = false) {
                    ImGui.SetNextItemWidth(swingWidth);
                    changed |= ImGui.SliderFloat(label, ref value, offset ? -5f : 0f, offset ? 5f : 180f,
                        offset ? "%.2f 厘米" : "%.0f\u00b0", ImGuiSliderFlags.AlwaysClamp);
                    Tip(hint);
                    changed |= plugin.ResetIcon(reset);
                }
                SoftSlider("朝向腹部##penisup", "PenisSwingUp", ref config.PenisSwingUp, "站立或躺下时，相对硬态朝向能向上身方向偏转的最大角度。");
                SoftSlider("朝向双腿##penisdown", "PenisSwingDown", ref config.PenisSwingDown, "相对硬态朝向能向双腿方向下垂的最大角度。");
                SoftSlider("左 / 右##penisside", "PenisSwingSides", ref config.PenisSwingSides, "相对硬态朝向能向左或向右摆动的最大角度。");
                SoftSlider("向外 / 向内偏移##penissoftout", "PenisSoftOut", ref config.PenisSoftOut, "软态时，正值向身体外侧偏移，负值向内偏移。按住 Ctrl 点击可输入数值。", true);
                SoftSlider("向上 / 向下偏移##penissoftup", "PenisSoftUp", ref config.PenisSoftUp, "软态时，正值向上偏移，负值向下偏移。按住 Ctrl 点击可输入数值。", true);
            }
            ImGui.Spacing();
            ImGui.TextDisabled("睾丸：");
            changed |= ImGui.Checkbox("睾丸物理##ballphysics", ref config.BallPhysics);
            Tip("移动时随身体晃动，躺下或弯腰时随重力下垂。");
            changed |= plugin.ResetIcon("BallPhysics");
            if(config.BallPhysics) {
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂程度##balldroop", ref config.BallDroop, 0f, 100f, "%.0f%%");
                Tip("躺下或弯腰时朝地面下垂的幅度。");
                changed |= plugin.ResetIcon("BallDroop");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂上限##balldroopmost", ref config.BallDroopMost, 0f, 120f, "%.0f\u00b0");
                Tip("相对正常悬挂位置最多能偏转的角度。");
                changed |= plugin.ResetIcon("BallDroopMost");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("软态时更低##balllower", ref config.BallLower, 0f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("BallLower");
            }
            changed |= ImGui.Checkbox("高潮后收紧##ballsshrink", ref config.BallsShrink);
            Tip("3 分钟后恢复正常。");
            changed |= plugin.ResetIcon("BallsShrink");
            ImGui.Spacing();
            if(!ImGui.TreeNode(mode == PenisFlaccid ? "顶端开口（软态）###penistip" : "顶端开口（硬态）###penistip")) return changed;
            plugin.penisSettingsSeenAt = Environment.TickCount64;   // (its marker: only while this is open)
            // (the very end: clicked on your model - where drips come out)
            var tipSet = mode == PenisFlaccid ? config.PenisTipSetF : config.PenisTipSet;
            if(ImGui.Button(plugin.penisTipPicking ? (theirs ? "请在演员身上点击顶端...##picktip" : "请在自己身上点击顶端...##picktip") : tipSet ? "重新拾取顶端##picktip" : "拾取顶端##picktip")) {
                plugin.lipsPicking = false;
                plugin.penisTipPicking = !plugin.penisTipPicking;
                plugin.penisTipFor = theirs ? plugin.HoleActor : 0;
            }
            Tip(theirs ? "点击演员柱体的最前端：滴落液会从此处流出（蓝点）。" : "点击你角色柱体的最前端：滴落液会从此处流出（蓝点）。");
            ImGui.SameLine();
            if(mode == PenisFlaccid) { if(tipSet && ImGui.Button("清除##cleartip")) { config.PenisTipSetF = false; changed = true; } }
            else if(ImGui.Button("默认##cleartip")) { config.PenisTip = Settings.DefaultPenisTip; config.PenisTipSet = true; changed = true; }
            // (a tip left as it comes, on a measured body, is where its skin ends: the sliders show it from there, and the first
            // one moved puts all of it down as it's shown - so what the slider doesn't move stays where it is)
            var shown = plugin.MeasuredTipAsSet(whose, config);
            var drip = shown?.Drip ?? new Vector3(config.DripTipAlong, config.DripTipUp, config.DripTipSide);
            var cum = shown?.Cum ?? (mode == PenisFlaccid ? new Vector3(config.CumTipAlongF, config.CumTipUpF, config.CumTipSideF) : new Vector3(config.CumTipAlong, config.CumTipUp, config.CumTipSide));
            var tipMoved = false;
            ImGui.TextDisabled("高潮后滴落偏移（相对顶端蓝点）：");
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##driptip", ref drip.X, -5f, 5f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipAlong");
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##driptip", ref drip.Y, -3f, 3f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipUp");
            ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##driptip", ref drip.Z, -3f, 3f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipSide");
            if(ImGui.Button("重置##driptip")) { config.DripTipAlong = 1.5f; config.DripTipUp = -0.8f; config.DripTipSide = -0.2f; changed = true; }
            ImGui.Separator();
            ImGui.TextDisabled("射精起点位置（粉点）：");
            changed |= ImGui.Checkbox("显示标记##cumtip", ref config.CumShowTip);
            Tip("在射精起点显示粉色圆点及方向线。仅在展开此项时显示。");
            changed |= plugin.ResetIcon("CumShowTip");
            if(mode == PenisFlaccid) {
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##cumtipf", ref cum.X, -5f, 5f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipAlongF");
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##cumtipf", ref cum.Y, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipUpF");
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##cumtipf", ref cum.Z, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipSideF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtipf", ref config.CumTipPitchF, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipPitchF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtipf", ref config.CumTipYawF, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipYawF");
                if(ImGui.Button("重置##cumtipf")) { config.CumTipAlongF = config.CumTipUpF = config.CumTipSideF = config.CumTipPitchF = config.CumTipYawF = 0; changed = true; }
            } else {
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("沿轴向##cumtip", ref cum.X, -5f, 5f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipAlong");
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("下 / 上##cumtip", ref cum.Y, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipUp");
                ImGui.SetNextItemWidth(220 * Scale); tipMoved |= ImGui.SliderFloat("左 / 右##cumtip", ref cum.Z, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipSide");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtip", ref config.CumTipPitch, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipPitch");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtip", ref config.CumTipYaw, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipYaw");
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

        /// <summary>A dropdown, lit while what it's about is going on.</summary>
        private static bool LitHeader(string label, bool lit) {
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.75f, 0.25f, 0.55f, 0.85f));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.85f, 0.32f, 0.63f, 0.9f));
            }
            var open = ImGui.CollapsingHeader(label);
            if(lit) ImGui.PopStyleColor(2);
            return open;
        }

        /// <summary>A spot's own dropdown: whether it opens round it, and how much - lit while something's in it.</summary>
        private bool HoleHeader(int section, string label, int which, ref bool opens, ref float strength, ref bool gapes, Settings? belly, Settings? pussyOf = null) {
            var changed = false;
            if(!DpsSection(section, label, TakingIn(which))) return false;
            ImGui.Indent();
            // (the pussy's: counted as having one whatever's found on the body - and so no penis: "I have a penis" off)
            if(pussyOf != null) {
                if(UiTheme.SwitchRow(plugin.EditingAnActor ? "该演员有阴部##ihavepussy" : "我有阴部##ihavepussy", ref pussyOf.IHavePussy, reset: () => plugin.ResetIcon("IHavePussy"))) {
                    if(pussyOf.IHavePussy) pussyOf.IHavePenis = false;
                    changed = true;
                }
                Tip("即使身上未检测到，也始终视为拥有阴部（且无柱体）。\n关闭：照常从角色模型检测。");
            }
            var x = ImGui.GetCursorPosX();
            var width = UiTheme.InnerAvailWidth;
            changed |= ImGui.Checkbox($"张开##holeopens{which}", ref opens);
            var sliderX = MathF.Max(130 * Scale, x + ImGui.GetItemRectSize().X + ImGui.GetStyle().ItemSpacing.X);
            if(x + width - sliderX >= 80 * Scale) ImGui.SameLine(sliderX);
            ImGui.SetNextItemWidth(MathF.Min(160 * Scale, UiTheme.InnerAvailWidth));
            var percent = Math.Clamp(strength, 0f, 2f) * 100f;
            if(ImGui.SliderFloat($"##holestrength{which}", ref percent, 0f, 200f, "%.0f%%")) { strength = Math.Clamp(percent / 100f, 0f, 2f); changed = true; }
            changed |= plugin.ResetIcon(which == 1 ? new[] { "ButtholeOpens", "ButtholeStrength" } : new[] { "PussyOpens", "PussyStrength" });
            changed |= UiTheme.SwitchRow($"自动适配粗细##holesfit{which}", ref plugin.mainConfig.HolesFit, reset: () => plugin.ResetIconMine("HolesFit"));
            Tip("根据插入物的实际粗细调整张开程度。此开关对两个部位和所有角色生效。");
            changed |= ImGui.Checkbox($"之后保持张开##holegapes{which}", ref gapes);
            Tip("内射高潮后，或持续使用 2 分钟以上生效。");
            changed |= plugin.ResetIcon(which == 1 ? "ButtholeGapes" : "PussyGapes");
            if(belly != null) {
                changed |= ImGui.Checkbox("腹部鼓起##bellyfills", ref belly.BellyFills);
                Tip("每次内射高潮后腹部隆起。点击“排出”可清空。");
                changed |= plugin.ResetIcon("BellyFills");
            }
            ImGui.Unindent();
            return changed;
        }

        // (a spot's place, its middle and its end as they were when the slider was taken hold of)
        private (Vector3 At, (Vector3 Mid, Vector3 Inside) Inner) spotHeld;

        /// <summary>A slider of one of a spot's points. One left as it comes, on a measured body, is on its opening and its
        /// canal, or in its mouth: it's moved from there (HoleAt, HoleInner) - so what the slider doesn't move stays where it is.</summary>
        private bool SpotSlider(string label, ref float value, float least, float most, string format, DpsHole hole, int which) {
            var moved = ImGui.SliderFloat(label, ref value, least, most, format);
            if(ImGui.IsItemActivated()) spotHeld = (plugin.HoleAt(plugin.HoleActor, which, hole), plugin.HoleInner(plugin.HoleActor, which, hole));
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
                plugin.dpsPicking = -1;
                plugin.dpsPropOn = false;
                ImGui.TextDisabled("拉拉肥无法使用动态插入系统。");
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
                plugin.dpsShowMask |= 1 << i;   // (open: its points are shown on you)
                var hole = HoleIn(config, i);
                ImGui.Indent();
                var picking = plugin.dpsPicking == i;
                if(ImGui.Button(picking ? $"在身上点选...（Esc）###dpsset{i}" : $"点选它的位置###dpsset{i}", new Vector2(190 * Scale, 0))) {
                    plugin.dpsPicking = picking ? -1 : i;
                    // (GPose: into the actor picked's own spots - whose body the click lands on)
                    if(!picking) { plugin.lipsPicking = false; plugin.dpsPickActor = plugin.HoleActor; plugin.dpsPickSettings = config; }
                }
                Tip(Client.IsGPosing || plugin.EditingAnActor
                    ? $"然后在演员身上点击{DpsNames[i]}的位置：起点就设在那里。"
                    : $"然后在你自己身上点击{DpsNames[i]}的位置：起点就设在那里。");
                ImGui.SameLine();
                if(ImGui.Button($"重置##dpsclear{i}")) { config.DpsHoles![i] = DpsDefault(i); hole = config.DpsHoles[i]; changed = true; }
                Tip("恢复默认设置。");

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
                ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), "中点（最深的位置——超过这里就会被压回自身）");
                ImGui.SetNextItemWidth(width);
                var along = hole.MidAlong * 100;
                if(SpotSlider($"到终点的距离##dpsmid{i}", ref along, 5f, 95f, "%.0f%%", hole, i)) { hole.Mid = spotHeld.Inner.Mid; hole.MidAlong = along / 100; changed = true; }
                var (off, by) = plugin.HoleInner(plugin.HoleActor, i, hole);
                off *= 100; by *= 100;
                ImGui.SetNextItemWidth(width);
                if(SpotSlider($"左 / 右##dpsmid{i}", ref off.X, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { X = off.X / 100 }; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(SpotSlider($"上 / 下##dpsmid{i}", ref off.Y, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { Y = off.Y / 100 }; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(SpotSlider($"前 / 后##dpsmid{i}", ref off.Z, -15f, 15f, "%.1f 厘米", hole, i)) { hole.Mid = spotHeld.Inner.Mid with { Z = off.Z / 100 }; changed = true; }

                // the end: where inside the body it heads for
                ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), i == 2 ? "终点（朝向的位置——从颈部算起）" : "终点（朝向的位置——从脊柱中点算起）");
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

        /// <summary>GPose: givers and receivers picked by hand - any number of givers on a receiver, a giver a receiver too;
        /// and other scene actions (hands, rimjob, carry, hand hold, leash, balloon).</summary>
        internal void DpsPose() {
            ImGui.Spacing();
            ImGui.TextColored(UiTheme.Violet, "集体动作");
            ImGui.Separator();
            if(!Client.IsGPosing) { ImGui.TextDisabled("在集体动作中，谁攻谁受在这里指定。"); return; }
            var actors = plugin.DpsPoseActors();
            if(actors.Count < 2 && plugin.dpsPose.Count == 0 && plugin.sceneCarries.Count == 0 && plugin.GposeHandHolds().Count == 0 && plugin.poseLeashes.Count == 0) { ImGui.TextDisabled("集体动作中需要两个角色。"); return; }
            float ComboWidth() => Math.Clamp(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("动作").X - ImGui.GetStyle().ItemInnerSpacing.X, 1f, 190 * Scale);
            string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return plugin.ShownNameOf(a); }
            void Pick(string label, ref nint picked) {
                // (the eye: that one targeted in GPose - to see who's who)
                var known = picked != 0 && NameOfActor(picked) != "...";
                if(!known) ImGui.BeginDisabled();
                ImGui.PushFont(Dalamud.Interface.UiBuilder.IconFont);
                var look = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Eye)}##eye{label}");
                ImGui.PopFont();
                if(!known) ImGui.EndDisabled();
                Tip("在集体动作中选中对方。");
                if(look && known) plugin.DpsPoseTarget(picked);
                ImGui.SameLine();
                var actorNames = new string[actors.Count];
                var aIdx = -1;
                for(var k = 0; k < actors.Count; k++) {
                    actorNames[k] = actors[k].Name;
                    if(actors[k].Address == picked) aIdx = k;
                }
                if(UiTheme.Combo(label, ref aIdx, actorNames, ComboWidth()) && aIdx >= 0 && aIdx < actors.Count) picked = actors[aIdx].Address;
            }
            Pick("攻方##dpspose", ref poseGiver);
            Pick("受方##dpspose", ref poseReceiver);
            poseAction = Math.Clamp(poseAction, 0, PoseActions.Length - 1);
            var actionLabels = Array.ConvertAll(PoseActions, a => a.Label);
            var actionIdx = poseAction;
            if(UiTheme.Combo("动作##dpspose", ref actionIdx, actionLabels, ComboWidth())) poseAction = Math.Clamp(actionIdx, 0, PoseActions.Length - 1);
            var action = PoseActions[poseAction];
            var ok = poseGiver != 0 && poseReceiver != 0 && (poseGiver != poseReceiver || action.Type == 1) && NameOfActor(poseGiver) != "..." && NameOfActor(poseReceiver) != "...";
            if(!ok) ImGui.BeginDisabled();
            var width = UiTheme.InnerAvailWidth;
            if(UiTheme.SoftButton("dpsposeadd", "添加", width: 90 * Scale, primary: true)) {
                switch(action.Type) {
                    case 0: plugin.DpsPoseAdd(poseGiver, poseReceiver, action.Hole); break;
                    case 1: plugin.DpsPoseAddHand(poseGiver, poseReceiver, action.Hole, action.Kind); break;
                    case 2: plugin.SceneCarryAdd(poseGiver, poseReceiver); break;
                    case 3: plugin.GposeHandHold(poseGiver, poseReceiver); break;
                    case 4: plugin.GposeLeashAdd(poseGiver, poseReceiver, false); break;
                    case 5: plugin.GposeLeashAdd(poseGiver, poseReceiver, true); break;
                    case 6: plugin.DpsPoseAddRim(poseGiver, poseReceiver); break;
                }
            }
            if(!ok) ImGui.EndDisabled();
            Tip("DPS：攻方的柱体插入受方的部位；手部：攻方的手放在受方身上；舔后庭：攻方的嘴。\n其他：抱起、牵手、拴上牵引绳或变成气球。\n动作可在进行中列表（完整 DPS 窗口顶部）单独调整或结束。");
            if(width >= 110 * Scale + ImGui.GetStyle().ItemSpacing.X + ImGui.CalcTextSize("全部清除").X) ImGui.SameLine();
            if(UiTheme.SoftButton("dpsposeclear", "全部清除", danger: true)) {
                plugin.dpsPose.Clear();
                plugin.sceneCarries.Clear();
                foreach(var (_, _, h) in plugin.GposeHandHolds()) h.Releasing = true;
                foreach(var (holder, line) in plugin.poseLeashes.ToArray()) plugin.GposeLeashRemove(holder, line.Actor);
            }
            if(UiTheme.SwitchRow("自动对齐##dpsposeautoalign", ref plugin.mainConfig.AutoAlign)) plugin.Save();
            Tip("添加阴部或后庭动作时：攻方会被移动并转向对准该部位。\n对齐微调可在集体动作中从该位置继续微调。");
            plugin.settingsWindow.DpsSpeedSlider(width, "这里所有 DPS 的动作速度（右键恢复 100%）");
            var remove = -1;
            for(var i = 0; i < plugin.dpsPose.Count; i++) {
                var (giver, receiver, spot) = plugin.dpsPose[i];
                if(ImGui.SmallButton($"x##dpsposex{i}")) remove = i;
                var btnMinY = ImGui.GetItemRectMin().Y;
                var btnH = ImGui.GetItemRectSize().Y;
                ImGui.SameLine();
                ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, UiTheme.CenterTextY(btnMinY, btnH)));
                var rim = plugin.DpsPoseRim(giver, receiver, spot);
                var text = rim ? $"{NameOfActor(receiver)} 舔 {NameOfActor(giver)} 的后庭"
                    : DpsHand(spot) ? $"{NameOfActor(receiver)} 的{DpsNames[spot]} → {NameOfActor(giver)}"
                    : spot == DpsTits ? $"{NameOfActor(receiver)} 为 {NameOfActor(giver)} 乳交"
                    : $"{NameOfActor(giver)}  →  {NameOfActor(receiver)} 的 {DpsNames[spot]}";
                var room = UiTheme.InnerAvailWidth;
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + room);
                ImGui.TextUnformatted(text);
                ImGui.PopTextWrapPos();
                if(!DpsHand(spot) && spot != DpsTits && !rim && plugin.DpsInsideNow(giver, receiver, spot) is { } inside) {
                    if(room >= ImGui.CalcTextSize(text).X + ImGui.GetStyle().ItemSpacing.X + 110 * Scale) {
                        ImGui.SameLine();
                        ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, UiTheme.CenterTextY(btnMinY, btnH)));
                    }
                    ImGui.ProgressBar(Math.Clamp(inside / 0.25f, 0f, 1f), new Vector2(MathF.Min(110 * Scale, UiTheme.InnerAvailWidth), ImGui.GetTextLineHeight()), $"{(inside * 100f):0.0} 厘米");
                }
            }
            if(remove >= 0) plugin.dpsPose.RemoveAt(remove);
            {
                var ci = 0;
                foreach(var carry in plugin.sceneCarries.ToArray()) {
                    if(ImGui.SmallButton($"x##scenecarry{ci++}")) plugin.SceneCarryRemove(carry.Carrier, carry.One.Target);
                    UiTheme.SameLineCenteredText($"{NameOfActor(carry.Carrier)} 抱起 {NameOfActor(carry.One.Target)}");
                }
                var hi = 0;
                foreach(var (g, r, h) in plugin.GposeHandHolds()) {
                    if(ImGui.SmallButton($"x##scenehold{hi++}")) h.Releasing = true;
                    UiTheme.SameLineCenteredText($"{NameOfActor(g)} 牵 {NameOfActor(r)} 的手");
                }
                var li = 0;
                foreach(var (holder, line) in plugin.poseLeashes.ToArray()) {
                    if(ImGui.SmallButton($"x##poseleash{li++}")) plugin.GposeLeashRemove(holder, line.Actor);
                    UiTheme.SameLineCenteredText($"{NameOfActor(holder)} → {NameOfActor(line.Actor)}（{(line.Balloon ? "气球" : "牵引绳")}）");
                }
            }
        }

        /// <summary>One of your spots in use: something of a pair's in it - or the test prop at it.</summary>
        private bool TakingIn(int which) => plugin.ReceivingIn(which) || (plugin.dpsPropOn && plugin.dpsPropShown == which);

        private int propEditSpot;   // (whose offset the test prop's sliders show)

        /// <summary>The test toy's settings (the DPS window, its Test Toy button on): which spot, how fast, how big, and each
        /// spot's own offset for it.</summary>
        internal bool DpsToySettings(Settings config) {
            ImGui.Indent();
            bool changed;
            var sliderWidth = Math.Clamp(UiTheme.InnerAvailWidth - ImGui.CalcTextSize("每分钟抽动").X - ImGui.GetStyle().ItemInnerSpacing.X, 1f, 220 * Scale);
            try { changed = DpsToyControls(config, sliderWidth); }
            finally { ImGui.Unindent(); }
            if(!plugin.dpsPropOn) return changed;
            var part = propEditSpot switch { 0 => "阴部", 1 => "后庭", 2 => "口部", _ => "手部" };
            if(!ImGui.CollapsingHeader($"玩具偏移（{part}）###dpspropoffsetnode")) return changed;
            ImGui.Indent();
            try { changed |= DpsToyOffsets(sliderWidth); }
            finally { ImGui.Unindent(); }
            return changed;
        }

        private bool DpsToyControls(Settings config, float sliderWidth) {
            var changed = false;
            var into = plugin.dpsPropHole;
            string[] allSpots = { "依次进入每个部位", "阴部", "后庭", "口部", "左手", "右手", "双手" };
            var toyIdx = into is >= 0 and <= 5 ? into + 1 : 0;
            if(UiTheme.Combo("插入##dpsprop", ref toyIdx, allSpots, 175 * Scale)) {
                plugin.dpsPropHole = toyIdx == 0 ? -1 : toyIdx - 1;
                changed = true;
            }
            UiTheme.Hint("手：举在你面前，由你自己的手撸动——速度和幅度在「左手 / 右手」设置里。仅在你的屏幕上。");
            if(!plugin.dpsPropOn) return changed;
            var inHands = plugin.dpsPropHole is >= 3 and <= 5;
            if(!inHands) {
                ImGui.SetNextItemWidth(sliderWidth);
                changed |= ImGui.SliderFloat("每分钟抽动##dpsprop", ref config.DpsToySpeed, 5f, 150f, "%.0f");
            }
            ImGui.SetNextItemWidth(sliderWidth);
            changed |= ImGui.SliderFloat("大小##dpsprop", ref config.DpsToySize, 0.5f, 2f, "%.2f");
            // (each spot's own offset for it: the one it's going into now - or the one picked here)
            var spot = inHands ? 3 : plugin.dpsPropHole is >= 0 and <= 2 ? plugin.dpsPropHole : plugin.dpsPropInto >= 0 ? plugin.dpsPropInto : plugin.dpsPropShown is >= 0 and <= 2 ? plugin.dpsPropShown : propEditSpot;
            if(spot is >= 0 and <= 3) propEditSpot = spot;
            if(!inHands && propEditSpot == 3) propEditSpot = 0;
            return changed;
        }

        private bool DpsToyOffsets(float sliderWidth) {
            if(plugin.dpsPropHole < 0) ImGui.TextDisabled("（玩具当前所在的部位）");
            var by = plugin.DpsPropOffset(propEditSpot) * 100f;
            var angles = plugin.DpsPropAngles(propEditSpot);
            var moved = false;
            var reach = propEditSpot == 3 ? 40f : 15f;
            var swing = propEditSpot == 3 ? 180f : 60f;
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("左 / 右##dpspropx", ref by.X, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("下 / 上##dpspropy", ref by.Y, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("后 / 前##dpspropz", ref by.Z, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("俯仰##dpsproptilt", ref angles.X, -swing, swing, "%.0f°");
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("左右转##dpspropturn", ref angles.Y, -swing, swing, "%.0f°");
            ImGui.SetNextItemWidth(sliderWidth); moved |= ImGui.SliderFloat("翻滚##dpsproproll", ref angles.Z, -180f, 180f, "%.0f°");
            if(ImGui.Button("重置##dpspropoffset")) { by = Vector3.Zero; angles = Vector3.Zero; moved = true; }
            if(moved) plugin.SetDpsPropOffset(propEditSpot, by / 100f, angles);
            return moved;
        }

        // ---------------------------------------------------------------- Undress

        private static readonly string[] Layers = { "裸体层", "内衣层" };
        private int layer;

        private static bool InlineSwitch(string label, ref bool value, float rowHeight = 0f) =>
            UiTheme.InlineSwitch(label, label, ref value, gap: 9f, rowHeight: rowHeight);

        private bool Undress(Settings config) {
            plugin.LoadWearables();
            var s = Scale;
            var width = UiTheme.InnerAvailWidth;
            var start = ImGui.GetCursorPosX();
            var partialWidth = ImGui.CalcTextSize("局部脱衣").X + 48 * s;
            var switches = partialWidth + ImGui.CalcTextSize("启用内衣层").X + 68 * s;
            var segH = MathF.Round(MathF.Max(26f * s, ImGui.GetTextLineHeight() + 9f * s));
            UiTheme.Segments("undresslayer", Layers, ref layer, MathF.Max(160 * s, MathF.Min(width - switches - 16 * s, width * 0.42f)));
            ImGui.SameLine(start + width - switches);
            var changed = InlineSwitch("启用内衣层", ref config.UnderwearOn, segH);
            Tip("开启后，衣服会先脱成内衣层，再脱一次才到裸体层。");
            ImGui.SameLine(start + width - partialWidth);
            changed |= InlineSwitch("局部脱衣", ref config.PartialUndress, segH);
            Tip("当你的 Mod 提供了对应部件选项时，只脱下手所在位置的局部衣物。");
            var underwear = layer == 1;
            Title(underwear ? "内衣层装备替换" : "裸体层装备替换", "通过 Glamourer 更改自己角色的外观");
            var listHeight = MathF.Max(155 * s, ImGui.GetContentRegionAvail().Y - 46 * s);
            // Keep restore actions outside the scrollable rows and elevate the list card with a soft shadow.
            if(UiTheme.BeginScrollArea(underwear ? "##underwearRows" : "##undressRows", new Vector2(width, listHeight), out _, cardBg: true)) {
                ImGui.BeginDisabled(underwear && !config.UnderwearOn);
                changed |= UndressList(underwear ? config.UnderwearAs : config.UndressAs, underwear ? config.UnderwearWith : config.UndressWith);
                ImGui.EndDisabled();
            }
            UiTheme.EndScrollArea();
            ImGui.Spacing();
            var actions = MathF.Min(width, 240f * s);
            var footerAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var btnH = MathF.Round(28f * s);
            var btnGap = MathF.Round(6f * s);
            var targetW = MathF.Floor(actions * 0.46f);
            UiTheme.CenteredTextAt(footerAt, btnH, $"共 {UndressRows.Length} 个部位", UiTheme.TextMuted);
            ImGui.SetCursorScreenPos(new Vector2(footerAt.X + width - actions, footerAt.Y));
            if(UiTheme.SoftButton("dressTarget", "为目标穿好", width: targetW, height: btnH)) plugin.RedressTargetCommand();
            Tip("只为当前目标穿回衣物（配对玩家按授权处理）。");
            ImGui.SetCursorScreenPos(new Vector2(footerAt.X + width - actions + targetW + btnGap, footerAt.Y));
            if(UiTheme.SoftButton("redress", "重新穿好", FontAwesomeIcon.Redo, width: MathF.Floor(actions * 0.54f - btnGap), height: btnH, primary: true)) plugin.RedressCommand();
            Tip("把自己脱下的衣物穿回，保留后来手动换过的部位。");
            return changed;
        }

        private bool UndressList(Dictionary<int, UndressPiece> wearAs, Dictionary<int, int> wearWith) {
            var s = Scale;
            var start = ImGui.GetCursorPosX();
            var width = UiTheme.InnerAvailWidth;
            var square = ImGui.GetFrameHeight();
            var dyeBlock = square * 2 + ImGui.GetStyle().ItemInnerSpacing.X;
            var nameWidth = ImGui.CalcTextSize("右指环").X + 14 * s;
            var linkWidth = MathF.Max(ImGui.CalcTextSize("随身体一起脱下").X + square + 16 * s, width * 0.31f);
            const bool compact = false;
            var linkX = start + width - linkWidth;
            var dyeX = linkX - 16 * s - dyeBlock;
            var itemWidth = MathF.Max(100 * s, dyeX - start - nameWidth - 10 * s);
            var changed = false;
            if(!compact) {
                ImGui.TextColored(UiTheme.TextMuted, "部位");
                ImGui.SameLine(start + nameWidth);
                ImGui.TextColored(UiTheme.TextMuted, "替换装备");
                ImGui.SameLine(dyeX);
                ImGui.TextColored(UiTheme.TextMuted, "染色");
                ImGui.SameLine(linkX);
                ImGui.TextColored(UiTheme.TextMuted, "联动部位");
            }
            foreach(var (slot, name) in UndressRows) {
                if(!compact || slot != UndressRows[0].Slot) Rule();
                wearAs.TryGetValue(slot, out var piece);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(name);
                ImGui.SameLine(start + nameWidth);
                if(ItemCombo(slot, piece?.Item ?? 0, itemWidth, out var item)) {
                    if(item == 0 && (piece == null || piece.Dye1 == 0 && piece.Dye2 == 0)) { wearAs.Remove(slot); piece = null; }
                    else { piece = PieceFor(wearAs, slot); piece.Item = item; }
                    changed = true;
                }
                if(slot != UndressFacewear) {
                    ImGui.SameLine(dyeX);
                    if(DyeSquare($"##dye1{slot}", piece?.Dye1 ?? 0, square, out var dye1)) { PieceFor(wearAs, slot).Dye1 = dye1; changed = true; }
                    ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
                    if(DyeSquare($"##dye2{slot}", piece?.Dye2 ?? 0, square, out var dye2)) { PieceFor(wearAs, slot).Dye2 = dye2; changed = true; }
                }
                if(compact) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextMuted, "联动");
                    ImGui.SameLine(start + nameWidth);
                } else ImGui.SameLine(linkX);
                var goesWith = GoesWith(wearWith, slot);
                var linkItems = new string[UndressPieceNames.Length + 1];
                linkItems[0] = "保持穿着";
                var linkIdx = 0;
                for(var k = 0; k < UndressPieceNames.Length; k++) {
                    linkItems[k + 1] = $"随{UndressPieceNames[k].Name}一起脱下";
                    if(UndressPieceNames[k].Slot == goesWith) linkIdx = k + 1;
                }
                if(UiTheme.Combo($"##with{slot}", ref linkIdx, linkItems, compact ? width - nameWidth : linkWidth)) {
                    SetGoesWith(wearWith, slot, linkIdx == 0 ? 0 : UndressPieceNames[linkIdx - 1].Slot);
                    changed = true;
                }
                Tip("选择脱下哪个部位时连带改变这一格。");
            }
            return changed;
        }

        /// <summary>A dye as Glamourer shows it: a square of its colour - click: pick one (with a search), right-click: none.</summary>
        private bool DyeSquare(string id, byte current, float size, out byte picked) {
            picked = current;
            var done = false;
            var colour = UiTheme.TileBg;
            var shown = "无染色";
            if(current != 0 && plugin.dyes != null) foreach(var d in plugin.dyes) if(d.Id == current) { colour = d.Colour; shown = d.Name; break; }
            if(ImGui.ColorButton(id, colour, ImGuiColorEditFlags.NoTooltip, new Vector2(size, size))) { dyeFind = string.Empty; UiTheme.OpenPopup(id + "pick"); }
            if(current == 0) {
                var inset = new Vector2(size * 0.24f, size * 0.76f);
                ImGui.GetWindowDrawList().AddLine(ImGui.GetItemRectMin() + inset, ImGui.GetItemRectMax() - inset, ImGui.GetColorU32(UiTheme.TextMuted), 1.5f * Scale);
            }
            UiTheme.Hint(shown);
            if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; done = true; }
            if(UiTheme.BeginPopup(id + "pick", 240f * Scale)) {
                if(UiTheme.IsPopupAppearing) ImGui.SetKeyboardFocusHere();
                ImGui.SetNextItemWidth(220 * Scale);
                ImGui.InputTextWithHint("##finddye", "搜索...", ref dyeFind, 32);
                if(UiTheme.BeginScrollArea("##dyelist", new Vector2(220 * Scale, 280 * Scale), out _)) {
                    if(ImGui.Selectable("无染色", current == 0)) { picked = 0; done = true; UiTheme.CloseCurrentPopup(); }
                    if(plugin.dyes != null) {
                        var swatch = ImGui.GetTextLineHeight();
                        foreach(var (dye, name, dyeColour) in plugin.dyes) {
                            if(dyeFind.Length > 0 && !name.Contains(dyeFind, StringComparison.OrdinalIgnoreCase)) continue;
                            ImGui.ColorButton($"##sw{dye}", dyeColour, ImGuiColorEditFlags.NoTooltip, new Vector2(swatch, swatch));
                            ImGui.SameLine();
                            if(ImGui.Selectable($"{name}##{dye}", dye == current)) { picked = dye; done = true; UiTheme.CloseCurrentPopup(); }
                        }
                    }
                }
                UiTheme.EndScrollArea();
                UiTheme.EndPopup();
            }
            return done;
        }

        /// <summary>(Kept only when it isn't the slot's default.)</summary>
        private static void SetGoesWith(Dictionary<int, int> with, int slot, int with_) {
            if(with_ == (UndressSlotKnown(slot) ? slot : 0)) with.Remove(slot);
            else with[slot] = with_;
        }

        private static UndressPiece PieceFor(Dictionary<int, UndressPiece> wearAs, int slot) {
            if(!wearAs.TryGetValue(slot, out var piece) || piece == null) wearAs[slot] = piece = new UndressPiece();
            return piece;
        }

        private static string PieceName(int slot) {
            foreach(var (s, name) in UndressPieceNames) if(s == slot) return name;
            return "保持穿着";
        }

        /// <summary>A piece's clothes to pick from, with a search box.</summary>
        private bool ItemCombo(int slot, uint current, float width, out uint picked) {
            picked = current;
            var done = false;
            var shown = current == 0 ? "无" : $"物品 {current}";
            if(current != 0 && slot == UndressFacewear) {
                if(plugin.wearables != null && plugin.wearables.TryGetValue(slot, out var faces)) foreach(var (id, name) in faces) if(id == current) { shown = name; break; }
            } else if(current != 0 && plugin.wearableNames != null && plugin.wearableNames.TryGetValue(current, out var n)) shown = n;
            var open = UiTheme.BeginAnimatedCombo($"##item{slot}", shown, width, maxHeight: 280f, minPopupWidth: MathF.Max(width, 230f * Scale));
            if(!open) {
                if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; return true; }
                return false;
            }
            if(UiTheme.IsComboAppearing) { itemFind = string.Empty; ImGui.SetKeyboardFocusHere(); }
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##finditem", "搜索...", ref itemFind, 64);
            if(ImGui.Selectable("无", current == 0)) { picked = 0; done = true; UiTheme.CloseCurrentCombo(); }
            var count = 0;
            if(plugin.wearables != null && plugin.wearables.TryGetValue(slot, out var list)) {
                foreach(var (id, name) in list) {
                    if(itemFind.Length > 0 && !name.Contains(itemFind, StringComparison.OrdinalIgnoreCase)) continue;
                    if(++count > MostShown) { ImGui.TextDisabled("... 还有更多——输入关键词缩小范围"); break; }
                    if(ImGui.Selectable($"{name}##{id}", id == current)) { picked = id; done = true; UiTheme.CloseCurrentCombo(); }
                }
            }
            UiTheme.EndAnimatedCombo();
            return done;
        }
    }
}
