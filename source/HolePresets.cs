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
internal sealed class HolePresets(ActorSettings actorSettings, DpsProfiles profiles, Func<nint, string> gposeActorName, Action save) {
    private Settings config => actorSettings.Yours();
    private string holePresetName = string.Empty;
    private int holePresetPicked = -1;
    private int holePresetDelete = -1;
    private bool holePresetDeleteAsk;

    private void Apply(List<HolePreset> presets, int i, Settings target) {
        holePresetPicked = i;
        holePresetName = presets[i].Name;
        target.DpsHoles = new DpsHole[3];
        for(var h = 0; h < 3; h++) target.DpsHoles[h] = presets[i].Holes is { Length: 3 } saved && saved[h] is { Set: true } one ? CopyHole(one) : DpsDefault(h);
        profiles.Refresh(target);
        save();
        Say($"[Slappy & Grabby] 已{(target != config ? $"为 {gposeActorName(actorSettings.EditedActor)} " : string.Empty)}加载穴预设「{presets[i].Name}」。");
    }

    private void Save(List<HolePreset> presets, string name, int existing, Settings target) {
        var preset = new HolePreset { Name = name };
        for(var h = 0; h < 3; h++) preset.Holes[h] = CopyHole(HoleIn(target, h));
        if(existing >= 0) presets[existing] = preset; else presets.Add(preset);
        holePresetPicked = existing >= 0 ? existing : presets.Count - 1;
        save();
        Say($"[Slappy & Grabby] 已保存穴预设「{name}」。");
    }

    private void Remove(List<HolePreset> presets) {
        var gone = presets[holePresetDelete].Name;
        presets.RemoveAt(holePresetDelete);
        if(holePresetPicked == holePresetDelete) holePresetPicked = -1;
        else if(holePresetPicked > holePresetDelete) holePresetPicked--;
        holePresetDelete = -1;
        save();
        Say($"[Slappy & Grabby] 已删除穴预设「{gone}」。");
    }

    /// <summary>(Configure Holes, the GPose window) pick a preset to load the spots, save them as one, delete one.</summary>
    internal bool Draw(float scale, float width = 200f) {
        config.HolePresets ??= new List<HolePreset>();
        var presets = config.HolePresets;
        var target = actorSettings.Editing;   // (GPose: the actor picked's own - else yours)
        if(holePresetPicked >= presets.Count) holePresetPicked = -1;
        var changed = false;
        ImGui.SetNextItemWidth(width * scale);
        if(ImGui.BeginCombo("##holepresets", holePresetPicked >= 0 ? presets[holePresetPicked].Name : "穴预设")) {
            if(presets.Count == 0) ImGui.TextDisabled("还没有保存过。");
            for(var i = 0; i < presets.Count; i++) {
                ImGui.PushID(i);
                var deleteWidth = ImGui.CalcTextSize("删除").X + ImGui.GetStyle().FramePadding.X * 2;
                if(ImGui.Selectable(presets[i].Name, i == holePresetPicked, ImGuiSelectableFlags.None, new Vector2(ImGui.GetContentRegionAvail().X - deleteWidth - ImGui.GetStyle().ItemSpacing.X, 0))) {
                    Apply(presets, i, target);
                    changed = true;
                }
                ImGui.SameLine();
                if(ImGui.SmallButton("删除")) { holePresetDelete = i; holePresetDeleteAsk = true; ImGui.CloseCurrentPopup(); }
                ImGui.PopID();
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        if(ImGui.Button("保存##holepresetsave")) { if(holePresetName.Length == 0) holePresetName = $"穴 {presets.Count + 1}"; ImGui.OpenPopup("##holepresetname"); }
        if(PluginTip.BeginPopup("##holepresetname")) {
            ImGui.TextUnformatted("将穴位位置保存为：");
            ImGui.SetNextItemWidth(220 * scale);
            if(ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
            var enter = ImGui.InputText("##holepresetnameinput", ref holePresetName, 64, ImGuiInputTextFlags.EnterReturnsTrue);
            var name = holePresetName.Trim();
            var existing = presets.FindIndex(p => p.Name == name);
            if(existing >= 0) ImGui.TextDisabled("名称已存在，保存将会覆盖原预设。");
            if(name.Length == 0) ImGui.BeginDisabled();
            if((ImGui.Button(existing >= 0 ? "覆盖" : "保存") || enter) && name.Length > 0) {
                Save(presets, name, existing, target);
                ImGui.CloseCurrentPopup();
            }
            if(name.Length == 0) ImGui.EndDisabled();
            ImGui.SameLine();
            if(ImGui.Button("取消##holepresetcancel")) ImGui.CloseCurrentPopup();
            PluginTip.EndPopup();
        }
        if(holePresetDeleteAsk) { holePresetDeleteAsk = false; ImGui.OpenPopup("##holepresetdelete"); }
        if(PluginTip.BeginPopup("##holepresetdelete")) {
            if(holePresetDelete < 0 || holePresetDelete >= presets.Count) ImGui.CloseCurrentPopup();
            else {
                ImGui.TextUnformatted($"确定删除穴预设「{presets[holePresetDelete].Name}」？此操作无法撤销。");
                ImGui.Spacing();
                if(ImGui.Button("删除##holepresetyes", new Vector2(90 * scale, 0))) {
                    Remove(presets);
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine();
                if(ImGui.Button("取消##holepresetno", new Vector2(90 * scale, 0))) { holePresetDelete = -1; ImGui.CloseCurrentPopup(); }
            }
            PluginTip.EndPopup();
        } else if(!holePresetDeleteAsk) holePresetDelete = -1;
        return changed;
    }
}
