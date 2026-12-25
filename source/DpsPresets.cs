using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>A saved DPS setup: its settings (as text) and, made in GPose, who gives into whose spot there (by name).</summary>
public sealed class DpsPreset {
    public string Name = string.Empty;
    public string Settings = "{}";
    public List<DpsPresetPair> Pairs = new();
}

public sealed class DpsPresetPair {
    public string Giver = string.Empty, Receiver = string.Empty;
    public int Spot;
    public int Kind;   // (a hand: 1 fingering her pussy, 2 the butthole; a mouth: 2 a rimjob - 0, or saved before it was kept: neither)
}

// DPS presets (the DPS window, above its dropdowns): every DPS setting saved under a name - and in GPose who's posed into
// whom - loaded again (in GPose: the pairs found again by name among the actors there), or deleted (asked first).
public sealed partial class Plugin {
    // (what a preset holds: every DPS setting - the DPS window's, its dropdowns', your spots, your hands' strokes, dangling;
    // not where things were picked on a body (the penis's tip, the liquids' spots), nor how far sounds are heard)
    private static readonly string[] DpsPresetFields = {
        "AutoAlign", "PlapOn", "PlapBoost", "PlapSound", "RoomEcho", "JiggleOn", "JiggleStrength", "JigglePartStyle", "ReactOn", "ReactStrength",
        "BellyDepthFrom", "BellyDepthTo", "MouthOpens", "MouthJaw", "ThroatOn", "ThroatStrength", "ThroatDepthFrom", "ThroatDepthTo",
        "BjSucks", "BjGags", "BjVolume", "BjGagVolume", "BjSuckSound", "BjGagSound", "ButtholeOpens", "ButtholeStrength", "PussyOpens", "PussyStrength", "PussyGapes", "ButtholeGapes", "BellyFills", "PenisSoftens", "PenisRests", "PenisPhysicsOn", "BallPhysics", "BallDroop", "BallDroopMost", "BallLower", "PenisStaysHard", "PenisSoftAfterCums", "BallsShrink", "PenisSwingUp", "PenisSwingDown", "PenisSwingSides", "PenisSoftOut", "PenisSoftUp",
        "TitsMove", "TitsBob", "TitsDepth", "TitsMirror", "TitsCrouch", "OralBob", "OralBobSpeed", "OralBobFrom", "OralBobTo", "OralLick", "OralLickSpeed", "OralLickLength", "OralLickGap", "OralRimGap", "OralTongue", "OralLickVolume",
        "FacesOn", "FaceStrength", "FaceStyle", "FaceTongue", "FaceTongueLift", "FaceTongueSide", "FaceGiverStyle", "FaceGiverTongue", "FaceDrool", "FaceLipRest", "FaceTongueRest",
        "MoanOn", "MoanVoice", "MoanVoiceMale", "MoanGender", "MoanVolume", "MoanRate",
        "KnotOn", "KnotAtCm", "KnotGiveCm", "DangleParts", "DangleNoLeft", "DangleNoRight", "DangleStrength", "DangleStyle", "HandStrokes", "DpsHoles",
        "CumColor", "CumGlow", "CumThickness", "CumRopeThickMin", "CumRopeThickMax", "CumDistanceMin", "CumDistanceMax", "CumEyeClose", "CumDroplets", "CumSplats", "CumAmount", "CumSpread", "DpsSpeed",
        // (sounds: on and how loud - how far they're heard is yours alone, not in it)
        "SndStrokeOn", "SndStrokeVolume", "SndFingerOn", "SndFingerVolume", "SndTitsOn", "SndTitsVolume", "SndSquelchOn", "SndSquelchVolume",
        "SndThrobOn", "SndThrobVolume", "SndHeartOn", "SndHeartVolume",
        // (climax, liquids - not the spots picked on a body: those are the body's)
        "ClimaxUi", "HeartScale", "HeartOpacity",
        "SquirtOnClimax", "LactateOnClimax", "MilkDrips", "PussyDrips", "MilkDripsDps", "MilkThickness", "SquirtThickness",
        "SquirtAim", "MilkAim", "SquirtAimSide", "MilkAimSide", "SquirtPower", "MilkPower",
        // (penis, dangling, Grab Tits, the test toy)
        "PenisPermaSoft", "PermaDangle", "GrabTitsMode", "GrabTitsSpeed", "DpsToySpeed", "DpsToySize",
        // (cages: squirting in them - which cages are on is kept apart, "CagesOn")
        "CageSquirt", "CageSquirtStyle",
    };
    private static readonly JsonSerializerOptions DpsPresetJson = new() { IncludeFields = true };

    private string dpsPresetName = string.Empty;
    private int dpsPresetPicked = -1;
    private DpsPreset? pendingDpsPresetDelete;

    private string DpsPresetSave() {
        var values = new Dictionary<string, object?>();
        foreach(var name in DpsPresetFields)
            if(typeof(Settings).GetField(name, BindingFlags.Public | BindingFlags.Instance) is { } field) values[name] = field.GetValue(EditingSettings);
        // (the cages switched on: by their ids - the cages themselves stay in your settings)
        values["CagesOn"] = (EditingSettings.Cages ?? new List<CageSetup>()).Where(c => c.On).Select(c => c.Id).ToList();
        return JsonSerializer.Serialize(values, DpsPresetJson);
    }

    private void DpsPresetLoad(DpsPreset preset) {
        var target = EditingSettings;   // (GPose: the actor picked's own - else yours)
        try {
            using var doc = JsonDocument.Parse(preset.Settings);
            // (every DPS setting: as the preset has it - one it doesn't have (saved before it was a setting, or unreadable):
            // as it comes, not left as it was)
            foreach(var name in DpsPresetFields) {
                if(typeof(Settings).GetField(name, BindingFlags.Public | BindingFlags.Instance) is not { } field) continue;
                var read = false;
                if(doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(name, out var value))
                    try { if(value.Deserialize(field.FieldType, DpsPresetJson) is { } got) { field.SetValue(target, got); read = true; } } catch(Exception) { }
                if(!read) ResetPut(target, SettingsDefaults, name);
            }
            // (the cages: on as the preset saved them - one saved before cages, or not in it: off)
            var cagesOn = new HashSet<string>();
            if(doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("CagesOn", out var on) && on.ValueKind == JsonValueKind.Array)
                foreach(var id in on.EnumerateArray()) if(id.ValueKind == JsonValueKind.String && id.GetString() is { } s) cagesOn.Add(s);
            foreach(var cage in target.Cages ?? new List<CageSetup>()) cage.On = cagesOn.Contains(cage.Id);
        } catch(Exception ex) { Log.Warning($"[dps presets] {preset.Name} couldn't be read: {ex.Message}"); }
        if(target != mainConfig && gposeEditing != 0) RebuildStyle(gposeEditing);
        // (in GPose: its pairs, found again by name among the actors here)
        if(Client.IsGPosing && preset.Pairs.Count > 0) {
            var actors = DpsPoseActors();
            nint Find(string name) { foreach(var (address, actorName) in actors) if(actorName == name) return address; return 0; }
            dpsPose.Clear();
            dpsPoseKinds.Clear();
            var missing = 0;
            foreach(var pair in preset.Pairs) {
                var giver = Find(pair.Giver);
                var receiver = Find(pair.Receiver);
                if(giver == 0 || receiver == 0) { missing++; continue; }
                DpsPoseAdd(giver, receiver, pair.Spot);
                if(pair.Kind is 1 or 2 && dpsPose.Contains((giver, receiver, pair.Spot))) dpsPoseKinds[(giver, receiver, pair.Spot)] = pair.Kind;
            }
            if(missing > 0) Say($"[Slappy & Grabby] 预设 \"{preset.Name}\"：有 {missing} 组配对不在这里（按名字找）。");
        }
        Save();
        Say($"[Slappy & Grabby] 已载入 DPS 预设 \"{preset.Name}\"。");
    }

    /// <summary>The settings shown now - and in GPose who's posed into whom - saved under that name (over the one that has it).</summary>
    private void DpsPresetSaveAs(string name) {
        var presets = mainConfig.DpsPresets ??= new List<DpsPreset>();
        var existing = presets.FindIndex(p => p.Name == name);
        var preset = new DpsPreset { Name = name, Settings = DpsPresetSave() };
        if(Client.IsGPosing) {
            var actors = DpsPoseActors();
            string NameHere(nint who) { foreach(var (address, actorName) in actors) if(address == who) return actorName; return NameOf(who); }
            foreach(var (giver, receiver, spot) in dpsPose)
                preset.Pairs.Add(new DpsPresetPair { Giver = NameHere(giver), Receiver = NameHere(receiver), Spot = spot, Kind = dpsPoseKinds.GetValueOrDefault((giver, receiver, spot)) });
        }
        if(existing >= 0) presets[existing] = preset; else presets.Add(preset);
        dpsPresetPicked = existing >= 0 ? existing : presets.Count - 1;
        Save();
        Say($"[Slappy & Grabby] 已保存 DPS 预设 \"{name}\"。");
    }

    private void DpsPresetRemove(int at) {
        if(mainConfig.DpsPresets is not { } presets) return;
        var gone = presets[at].Name;
        presets.RemoveAt(at);
        if(dpsPresetPicked == at) dpsPresetPicked = -1;
        else if(dpsPresetPicked > at) dpsPresetPicked--;
        pendingDpsPresetDelete = null;   // (one being asked about: its place may be another's now)
        Save();
        Say($"[Slappy & Grabby] 已删除 DPS 预设 \"{gone}\"。");
    }

    /// <summary>(The DPS window, above its dropdowns) pick a preset to load it, save the settings as one, delete one.</summary>
    internal bool DpsPresetsBar(float scale, float width = 220f, bool big = false) {
        // (yours - kept in your settings even while a GPose actor's are being edited)
        mainConfig.DpsPresets ??= new List<DpsPreset>();
        var presets = mainConfig.DpsPresets;
        var askDelete = false;
        if(dpsPresetPicked >= presets.Count) dpsPresetPicked = -1;
        var changed = false;
        if(UiTheme.BeginAnimatedCombo("##dpspresets", dpsPresetPicked >= 0 ? presets[dpsPresetPicked].Name : "预设", width * scale, maxHeight: 240f, minPopupWidth: MathF.Max(width * scale, 210f * scale))) {
            if(presets.Count == 0) ImGui.TextDisabled("还没有保存过。");
            for(var i = 0; i < presets.Count; i++) {
                ImGui.PushID(i);
                var deleteWidth = ImGui.CalcTextSize("删除").X + ImGui.GetStyle().FramePadding.X * 2;
                if(ImGui.Selectable(presets[i].Name, i == dpsPresetPicked, ImGuiSelectableFlags.None, new Vector2(ImGui.GetContentRegionAvail().X - deleteWidth - ImGui.GetStyle().ItemSpacing.X, 0))) {
                    dpsPresetPicked = i;
                    dpsPresetName = presets[i].Name;
                    DpsPresetLoad(presets[i]);
                    changed = true;
                    UiTheme.CloseCurrentCombo();
                }
                ImGui.SameLine();
                if(ImGui.SmallButton("删除")) { pendingDpsPresetDelete = presets[i]; askDelete = true; UiTheme.CloseCurrentCombo(); }
                ImGui.PopID();
            }
            UiTheme.EndAnimatedCombo();
        }
        ImGui.SameLine();
        if(ImGui.Button((big ? "保存" : "保存") + "##dpspresetsave")) { if(dpsPresetName.Length == 0) dpsPresetName = $"预设 {presets.Count + 1}"; UiTheme.OpenPopup("##dpspresetname"); }
        if(UiTheme.BeginPopup("##dpspresetname", 240f * scale)) {
            ImGui.TextUnformatted(Client.IsGPosing && dpsPose.Count > 0 ? "把 DPS 设置保存为（在集体动作里连谁插在谁身上一起保存）：" : "把 DPS 设置保存为：");
            ImGui.SetNextItemWidth(220 * scale);
            if(UiTheme.IsPopupAppearing) ImGui.SetKeyboardFocusHere();
            var enter = ImGui.InputText("##dpspresetnameinput", ref dpsPresetName, 64, ImGuiInputTextFlags.EnterReturnsTrue);
            var name = dpsPresetName.Trim();
            var existing = presets.FindIndex(p => p.Name == name);
            if(existing >= 0) ImGui.TextDisabled("（这个名字已被占用：会覆盖保存）");
            if(name.Length == 0) ImGui.BeginDisabled();
            if((UiTheme.SoftButton("dpspreset_save_ok", existing >= 0 ? "覆盖保存" : "保存", primary: true) || enter) && name.Length > 0) {
                DpsPresetSaveAs(name);
                UiTheme.CloseCurrentPopup();
            }
            if(name.Length == 0) ImGui.EndDisabled();
            ImGui.SameLine();
            if(UiTheme.SoftButton("dpspresetcancel", "取消")) UiTheme.CloseCurrentPopup();
            UiTheme.EndPopup();
        }
        // deleting one: asked first
        if(askDelete) UiTheme.OpenPopup("##dpspresetdelete");
        if(UiTheme.BeginPopup("##dpspresetdelete", 220f * scale)) {
            // Multiple windows can draw this bar. Only the open confirmation owns the selection.
            var dpsPresetDelete = pendingDpsPresetDelete == null ? -1 : presets.IndexOf(pendingDpsPresetDelete);
            if(dpsPresetDelete < 0) UiTheme.CloseCurrentPopup();
            else {
                ImGui.TextUnformatted($"删除预设 \"{presets[dpsPresetDelete].Name}\"？无法撤销。");
                ImGui.Spacing();
                if(UiTheme.SoftButton("dpspresetyes", "删除", width: 90 * scale, danger: true)) {
                    DpsPresetRemove(dpsPresetDelete);
                    pendingDpsPresetDelete = null;
                    UiTheme.CloseCurrentPopup();
                }
                ImGui.SameLine();
                if(UiTheme.SoftButton("dpspresetno", "取消", width: 90 * scale)) { pendingDpsPresetDelete = null; UiTheme.CloseCurrentPopup(); }
            }
            UiTheme.EndPopup();
        }
        if(!UiTheme.AnyPopupVisible) pendingDpsPresetDelete = null;
        return changed;
    }
}
