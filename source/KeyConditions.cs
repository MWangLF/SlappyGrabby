using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// When the keys work at all: only on the jobs picked (none picked: all of them), only in the HUD layouts ticked (none
// ticked: any), and - if asked - never with your weapon drawn. Not met: no key of ours does anything (KeyCombos.cs).
public sealed partial class Plugin {
    private List<(uint Id, string Short, string Name)>? keyJobs;

    private List<(uint Id, string Short, string Name)> KeyJobs() {
        if(keyJobs != null) return keyJobs;
        var list = new List<(uint, string, string)>();
        try {
            foreach(var job in Data.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>()) {
                var abbreviation = job.Abbreviation.ExtractText();
                if(job.RowId == 0 || abbreviation.Length == 0) continue;
                var name = job.NameEnglish.ExtractText();
                list.Add((job.RowId, abbreviation, name.Length > 0 ? name : abbreviation));
            }
        } catch(Exception e) { Log.Warning($"[keys] couldn't read the jobs: {e.Message}"); }
        return keyJobs = list;
    }

    private string KeyJobsLabel() {
        var picked = config.KeybindJobs;
        if(picked.Count == 0) return "全部";
        var names = new List<string>();
        foreach(var job in KeyJobs()) if(picked.Contains(job.Id)) names.Add(job.Short);
        if(names.Count == 0) return "全部";
        return names.Count <= 5 ? string.Join(", ", names) : string.Join(", ", names.GetRange(0, 5)) + $" +{names.Count - 5}";
    }

    /// <summary>Every frame: whether the keys work now.</summary>
    private unsafe bool KeysAllowedNow() {
        if(Objects.LocalPlayer is not { } self) return true;
        if(config.KeybindJobs.Count > 0 && !config.KeybindJobs.Contains(self.ClassJob.RowId)) return false;
        if(config.KeybindNoWeapon && self.StatusFlags.HasFlag(Dalamud.Game.ClientState.Objects.Enums.StatusFlags.WeaponOut)) return false;
        if((config.KeybindHuds & 15) != 0) {
            try {
                var addons = FFXIVClientStructs.FFXIV.Client.UI.Misc.AddonConfig.Instance();
                if(addons != null && addons->ActiveDataSet != null) {
                    var layout = (int)addons->ActiveDataSet->CurrentHudLayout;
                    if(layout >= 0 && layout < 4 && (config.KeybindHuds & (1 << layout)) == 0) return false;
                }
            } catch(Exception) { }
        }
        return true;
    }

    private string keyJobFind = string.Empty;

    /// <summary>Above the keys: the jobs they work on, and the other conditions.</summary>
    private bool DrawKeyConditions(float scale) {
        var changed = false;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("按键生效条件");
        using var card = UiTheme.Card("keyConditions", config.PurpleTheme, 9f);
        var width = UiTheme.InnerAvailWidth;
        var gap = MathF.Round(8f * scale);
        var labelW = ImGui.CalcTextSize("适用职业").X;
        var extraW = MathF.Round(ImGui.CalcTextSize("额外条件").X + 24f * scale);
        var jobsMin = ImGui.CalcTextSize("全部职业").X + 44f * scale;
        var hudMin = ImGui.CalcTextSize("全部").X + 44f * scale;
        var single = width >= 2 * labelW + jobsMin + hudMin + extraW + 4 * gap;
        var inlineExtra = single || width >= labelW + hudMin + extraW + 2 * gap;
        var inlineJobs = width >= labelW + gap + jobsMin;
        var inlineHuds = width >= labelW + gap + hudMin;
        var spare = width - 2 * labelW - jobsMin - hudMin - extraW - 4 * gap;
        var jobsW = single ? jobsMin + spare * 0.5f : width - (inlineJobs ? labelW + gap : 0);
        var hudW = single ? hudMin + spare * 0.25f : width - (inlineHuds ? labelW + gap : 0) - (inlineExtra ? extraW + gap : 0);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(7f * scale), MathF.Max(3f * scale, MathF.Round((26f * scale - ImGui.GetTextLineHeight()) * 0.5f))));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("适用职业");
        if(inlineJobs) ImGui.SameLine(0, gap);
        ImGui.SetNextItemWidth(jobsW);
        var jobs = config.KeybindJobs.Count == 0 ? "全部职业" : KeyJobsLabel();
        if(ImGui.BeginCombo("##keyjobs", jobs, ImGuiComboFlags.HeightLarge)) {
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##keyjobfind", "搜索...", ref keyJobFind, 32);
            if(ImGui.Selectable("全部", config.KeybindJobs.Count == 0, ImGuiSelectableFlags.DontClosePopups) && config.KeybindJobs.Count > 0) { config.KeybindJobs.Clear(); changed = true; }
            foreach(var job in KeyJobs()) {
                if(keyJobFind.Length > 0 && !job.Name.Contains(keyJobFind, StringComparison.OrdinalIgnoreCase) && !job.Short.Contains(keyJobFind, StringComparison.OrdinalIgnoreCase)) continue;
                var on = config.KeybindJobs.Contains(job.Id);
                if(!ImGui.Selectable($"{job.Name} ({job.Short})##keyjob{job.Id}", on, ImGuiSelectableFlags.DontClosePopups)) continue;
                if(on) config.KeybindJobs.Remove(job.Id); else config.KeybindJobs.Add(job.Id);
                changed = true;
            }
            ImGui.EndCombo();
        }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip(jobs);

        if(single) ImGui.SameLine(0, gap + spare * 0.25f);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("界面布局");
        if(inlineHuds) ImGui.SameLine(0, gap);
        var mask = config.KeybindHuds & 15;
        var layouts = string.Empty;
        for(var i = 0; i < 4; i++)
            if((mask & (1 << i)) != 0) layouts += (layouts.Length == 0 ? "" : ", ") + (i + 1);
        ImGui.SetNextItemWidth(hudW);
        if(ImGui.BeginCombo("##keyhuds", mask is 0 or 15 ? "全部" : layouts)) {
            if(ImGui.Selectable("全部", mask == 0, ImGuiSelectableFlags.DontClosePopups) && mask != 0) {
                config.KeybindHuds &= ~15;
                changed = true;
            }
            for(var i = 0; i < 4; i++) {
                var on = (config.KeybindHuds & (1 << i)) != 0;
                if(!ImGui.Checkbox($"{i + 1}##keyhud{i}", ref on)) continue;
                config.KeybindHuds = on ? config.KeybindHuds | (1 << i) : config.KeybindHuds & ~(1 << i);
                changed = true;
            }
            ImGui.EndCombo();
        }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip(mask == 0 ? "未勾选时适用于全部界面布局。" : $"仅在以下界面布局中生效：{layouts}");
        ImGui.PopStyleVar();

        if(inlineExtra) ImGui.SameLine(0, gap);
        if(UiTheme.SoftButton("keyExtra", "额外条件", width: inlineExtra ? extraW : width)) ImGui.OpenPopup("##keyconditions");
        if(ImGui.IsItemHovered() && config.KeybindNoWeapon) ImGui.SetTooltip("拔出武器时一律不生效");
        if(ImGui.BeginPopup("##keyconditions")) {
            changed |= ImGui.Checkbox("拔出武器时一律不生效", ref config.KeybindNoWeapon);
            ImGui.EndPopup();
        }
        return changed;
    }
}
