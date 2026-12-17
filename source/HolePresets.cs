using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>A saved set of spots (Configure Holes): pussy, butthole, mouth - as set up.</summary>
public sealed class HolePreset {
    public string Name = string.Empty;
    public DpsHole?[] Holes = new DpsHole?[3];
}

// Hole presets (Configure Holes, at its top): the three spots saved under a name, loaded again or deleted (asked first).
// In GPose they load into the actor picked - its spots for GPose only - and can be saved from there too.
public sealed partial class Plugin {
    private string holePresetName = string.Empty;
    private int holePresetPicked = -1;
    private HolePreset? pendingHolePresetDelete;

    private static DpsHole CopyHole(DpsHole h) => new() {
        Set = h.Set, At = h.At, Way = h.Way, InOut = h.InOut, Tilt = h.Tilt, Turn = h.Turn, StartBy = h.StartBy,
        MidAlong = h.MidAlong, Mid = h.Mid, Inside = h.Inside,
    };

    /// <summary>One of these settings' spots - as it comes until set up.</summary>
    private static DpsHole HoleIn(Settings s, int which) {
        if(DpsHand(which)) return DpsHandSpot;
        if(which == DpsTits) return DpsTitsSpot;
        if(s.DpsHoles == null || s.DpsHoles.Length != 3) s.DpsHoles = new DpsHole[3];
        if(s.DpsHoles[which] is not { Set: true }) s.DpsHoles[which] = DpsDefault(which);
        return s.DpsHoles[which];
    }

    /// <summary>Whose spots Configure Holes shows: in GPose the actor picked (or you there) - else yours.</summary>
    internal nint HoleActor => gposeEditing != 0 && SceneMode ? gposeEditing : Client.IsGPosing ? SelfActor()?.Address ?? 0 : Objects.LocalPlayer?.Address ?? 0;

    /// <summary>(Configure Holes, the GPose window) pick a preset to load the spots, save them as one, delete one.</summary>
    internal bool HolePresetsBar(float scale, float width = 200f) {
        mainConfig.HolePresets ??= new List<HolePreset>();
        var presets = mainConfig.HolePresets;
        var askDelete = false;
        var target = EditingSettings;   // (GPose: the actor picked's own - else yours)
        if(holePresetPicked >= presets.Count) holePresetPicked = -1;
        var changed = false;
        var preview = holePresetPicked >= 0 ? presets[holePresetPicked].Name : "穴预设";
        if(UiTheme.BeginAnimatedCombo("##holepresets", preview, width * scale, maxHeight: 240f, minPopupWidth: width * scale)) {
            if(presets.Count == 0) ImGui.TextDisabled("还没有保存过。");
            for(var i = 0; i < presets.Count; i++) {
                ImGui.PushID(i);
                var deleteWidth = ImGui.CalcTextSize("删除").X + ImGui.GetStyle().FramePadding.X * 2;
                if(ImGui.Selectable(presets[i].Name, i == holePresetPicked, ImGuiSelectableFlags.None, new Vector2(ImGui.GetContentRegionAvail().X - deleteWidth - ImGui.GetStyle().ItemSpacing.X, 0))) {
                    holePresetPicked = i;
                    holePresetName = presets[i].Name;
                    target.DpsHoles = new DpsHole[3];
                    for(var h = 0; h < 3; h++) target.DpsHoles[h] = presets[i].Holes is { Length: 3 } saved && saved[h] is { Set: true } one ? CopyHole(one) : DpsDefault(h);
                    if(target != mainConfig && gposeEditing != 0) RebuildStyle(gposeEditing);
                    Save();
                    Say($"[Slappy & Grabby] 已载入穴预设“{presets[i].Name}”{(target != mainConfig ? $"（{GposeActorName(gposeEditing)}）" : string.Empty)}。");
                    changed = true;
                    UiTheme.CloseCurrentCombo();
                }
                ImGui.SameLine();
                if(ImGui.SmallButton("删除")) { pendingHolePresetDelete = presets[i]; askDelete = true; UiTheme.CloseCurrentCombo(); }
                ImGui.PopID();
            }
            UiTheme.EndAnimatedCombo();
        }
        ImGui.SameLine();
        if(ImGui.Button("保存##holepresetsave")) { if(holePresetName.Length == 0) holePresetName = $"穴 {presets.Count + 1}"; UiTheme.OpenPopup("##holepresetname"); }
        if(UiTheme.BeginPopup("##holepresetname", 240f * scale)) {
            ImGui.TextUnformatted("把这些位置保存为：");
            ImGui.SetNextItemWidth(220 * scale);
            if(UiTheme.IsPopupAppearing) ImGui.SetKeyboardFocusHere();
            var enter = ImGui.InputText("##holepresetnameinput", ref holePresetName, 64, ImGuiInputTextFlags.EnterReturnsTrue);
            var name = holePresetName.Trim();
            var existing = presets.FindIndex(p => p.Name == name);
            if(existing >= 0) ImGui.TextDisabled("（这个名字已被占用：会覆盖保存）");
            if(name.Length == 0) ImGui.BeginDisabled();
            if((UiTheme.SoftButton("holepreset_save_ok", existing >= 0 ? "覆盖保存" : "保存", primary: true) || enter) && name.Length > 0) {
                var preset = new HolePreset { Name = name };
                for(var h = 0; h < 3; h++) preset.Holes[h] = CopyHole(HoleIn(target, h));
                if(existing >= 0) presets[existing] = preset; else presets.Add(preset);
                holePresetPicked = existing >= 0 ? existing : presets.Count - 1;
                Save();
                Say($"[Slappy & Grabby] 已保存穴预设“{name}”。");
                UiTheme.CloseCurrentPopup();
            }
            if(name.Length == 0) ImGui.EndDisabled();
            ImGui.SameLine();
            if(UiTheme.SoftButton("holepresetcancel", "取消")) UiTheme.CloseCurrentPopup();
            UiTheme.EndPopup();
        }
        if(askDelete) UiTheme.OpenPopup("##holepresetdelete");
        if(UiTheme.BeginPopup("##holepresetdelete", 220f * scale)) {
            // Multiple windows can draw this bar. Only the open confirmation owns the selection.
            var holePresetDelete = pendingHolePresetDelete == null ? -1 : presets.IndexOf(pendingHolePresetDelete);
            if(holePresetDelete < 0) UiTheme.CloseCurrentPopup();
            else {
                ImGui.TextUnformatted($"删除穴预设“{presets[holePresetDelete].Name}”？此操作无法撤销。");
                ImGui.Spacing();
                if(UiTheme.SoftButton("holepresetyes", "删除", width: 90 * scale, danger: true)) {
                    var gone = presets[holePresetDelete].Name;
                    presets.RemoveAt(holePresetDelete);
                    if(holePresetPicked == holePresetDelete) holePresetPicked = -1;
                    else if(holePresetPicked > holePresetDelete) holePresetPicked--;
                    pendingHolePresetDelete = null;
                    Save();
                    Say($"[Slappy & Grabby] 已删除穴预设“{gone}”。");
                    UiTheme.CloseCurrentPopup();
                }
                ImGui.SameLine();
                if(UiTheme.SoftButton("holepresetno", "取消", width: 90 * scale)) { pendingHolePresetDelete = null; UiTheme.CloseCurrentPopup(); }
            }
            UiTheme.EndPopup();
        }
        if(!UiTheme.AnyPopupVisible) pendingHolePresetDelete = null;
        return changed;
    }
}
