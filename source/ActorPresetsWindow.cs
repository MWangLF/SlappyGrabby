using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>The actor presets as the player sees them: in the spawn menu, and in a window where they're edited.</summary>
internal sealed class ActorPresetsWindow(ActorPresets presets, Actors ownActors) {
    private bool open;
    private ActorPreset? edited;
    private string search = string.Empty;
    private List<(Guid Id, string Name)> collections = new(), designs = new(), profiles = new();
    private List<(string From, ActorPreset Preset)> ofOthers = new();

    /// <summary>(The spawn menu opening) Plappy's and Instant Edit's read again.</summary>
    internal void ReadOfOthers() => ofOthers = presets.OfOthers();

    private void ReadChoices() => (collections, designs, profiles) = presets.Choices();

    /// <summary>(The spawn menu) the presets: yours, then Plappy's and Instant Edit's - and the editor.</summary>
    internal void DrawMenu() {
        ImGui.Separator();
        ActorPreset? spawn = null;
        foreach(var preset in presets.Mine)
            if(ImGui.Selectable($"{preset.Name}##preset{preset.Id}")) spawn = preset;
        foreach(var (from, preset) in ofOthers)
            if(ImGui.Selectable($"{preset.Name} ({from})##theirs{preset.Id}")) spawn = preset;
        if(ImGui.Selectable("编辑预设……")) { open = true; edited = null; ReadChoices(); }
        if(spawn != null) ownActors.SpawnActorPreset(spawn);
    }

    internal void Draw() {
        if(!open) return;
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowSize(new Vector2(380, 340) * scale, ImGuiCond.FirstUseEver);
        UiTheme.PinToMainViewport();
        using var theme = UiTheme.PushWindow(UiHost.Dark, floating: true);
        if(ImGui.Begin("演员预设##slappyactorpresets", ref open, ImGuiWindowFlags.NoDocking)) {
            ActorPreset? gone = null, copy = null;
            foreach(var preset in presets.Mine) {
                ImGui.PushID(preset.Id.ToString());
                if(ImGui.SmallButton("编辑")) { edited = preset.Copy(); ReadChoices(); }
                ImGui.SameLine();
                if(ImGui.SmallButton("删除") && ImGui.GetIO().KeyCtrl) gone = preset;
                if(ImGui.IsItemHovered()) PluginTip.Text("按住 Ctrl 点击即可删除。");
                ImGui.SameLine();
                ImGui.TextUnformatted(preset.Name);
                ImGui.PopID();
            }
            foreach(var (from, preset) in ofOthers) {
                ImGui.PushID($"theirs{preset.Id}");
                if(ImGui.SmallButton("复制")) copy = preset;
                if(ImGui.IsItemHovered()) PluginTip.Text($"可在此自由修改，不会影响 {from} 中的原预设。");
                ImGui.SameLine();
                ImGui.TextUnformatted($"{preset.Name} ({from})");
                ImGui.PopID();
            }
            if(gone != null) {
                ownActors.RemoveOfPreset(gone.Id);
                if(edited?.Id == gone.Id) edited = null;
                presets.Delete(gone);
                ReadOfOthers();
            }
            if(copy != null) {
                presets.CopyIn(copy);
                ReadOfOthers();
            }
            ImGui.Separator();
            if(edited == null) {
                if(ImGui.Button("添加预设")) { edited = new ActorPreset { Id = Guid.NewGuid() }; ReadChoices(); }
            } else DrawEditor(edited);
        }
        ImGui.End();
    }

    private void DrawEditor(ActorPreset preset) {
        var name = preset.Name;
        if(ImGui.InputTextWithHint("名称", "名字 姓氏", ref name, 40)) preset.Name = name;
        var problem = presets.Problem(preset.Name, preset.Id);
        if(problem != null) ImGui.TextColored(UiTheme.Warning, problem);
        preset.Collection = Pick("合集", "按 Penumbra 分配", preset.Collection, collections);
        preset.Design = Pick("外观设计", "无", preset.Design, designs);
        preset.Profile = Pick("体型配置", "无", preset.Profile, profiles);
        ImGui.BeginDisabled(problem != null);
        if(UiTheme.SoftButton("preset_save", "保存", primary: true)) {
            preset.Name = preset.Name.Trim();
            ownActors.RemoveOfPreset(preset.Id);
            edited = null;
            presets.Keep(preset);
            ReadOfOthers();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if(UiTheme.SoftButton("preset_cancel", "取消")) edited = null;
        ImGui.TextColored(UiTheme.TextMuted, "当该演员在场时，其预设合集会在 Penumbra 中分配给此名称，\n演员消失后自动收回。");
    }

    private ActorLink? Pick(string label, string none, ActorLink? now, List<(Guid Id, string Name)> all) {
        // (nothing to pick from: the other plugin may just not be running)
        var shown = now == null ? none : all.Any(a => a.Id == now.Id) ? all.First(a => a.Id == now.Id).Name : all.Count == 0 ? now.Name : $"{now.Name}（已不存在）";
        if(!ImGui.BeginCombo(label, shown, ImGuiComboFlags.HeightLarge)) return now;
        if(ImGui.IsWindowAppearing()) search = string.Empty;
        ImGui.InputTextWithHint("##search", "搜索", ref search, 60);
        if(ImGui.Selectable(none, now == null)) now = null;
        foreach(var (id, name) in all)
            if(name.Contains(search, StringComparison.CurrentCultureIgnoreCase) && ImGui.Selectable($"{name}##{id}", id == now?.Id))
                now = new ActorLink { Id = id, Name = name };
        ImGui.EndCombo();
        return now;
    }
}
