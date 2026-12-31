using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

// When the keys work at all: only on the jobs picked (none picked: all of them), only in the HUD layouts ticked (none
// ticked: any), and - if asked - never with your weapon drawn. Not met: no key of ours does anything (KeyCombos.cs).
internal sealed partial class Keys {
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
}

/// <summary>Draws job, HUD layout, sheathed-weapon, and game-override filters controlling when plugin keybinds fire.</summary>
internal sealed class KeyConditions(Settings config) {
    private List<(uint Id, string Short, string Name)>? keyJobs;

    internal void Warm() => KeyJobs();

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
        } catch(Exception e) { Log.Warning($"[keys] couldn't read the jobs: {e}"); }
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

    private string keyJobFind = string.Empty;

    internal const string OverrideGameKeybindsTip =
        "屏蔽 Slappy 已绑定快捷键对应的游戏原生操作。\n" +
        "例如：将手部锁定绑定到 L 后，按下 L 只会锁定双手而不会打开通讯贝。\n" +
        "仅在 Slappy 快捷键生效时拦截，打字时不受影响。鼠标按键与 Ctrl/Alt/Shift 不受影响。";

    /// <summary>Above the keys: the jobs they work on, and the other conditions.</summary>
    internal bool DrawKeyConditions(float scale) {
        var changed = false;
        var openExtra = false;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("按键生效条件");
        using(UiTheme.Card("keyConditions", config.PurpleTheme, 12f)) {
            var width = UiTheme.InnerAvailWidth;
            var gap = MathF.Round(8f * scale);
            var labelW = ImGui.CalcTextSize("适用职业").X;
            var extraW = MathF.Round(ImGui.CalcTextSize("额外条件").X + 24f * scale);
            var jobsMin = ImGui.CalcTextSize("全部职业").X + 44f * scale;
            var hudMin = ImGui.CalcTextSize("全部").X + 44f * scale;
            var spare = MathF.Max(0f, width - 2 * labelW - jobsMin - hudMin - extraW - 4 * gap);
            var jobsW = MathF.Floor(jobsMin + spare * 0.5f);
            var hudW = MathF.Floor(hudMin + spare * 0.25f);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(7f * scale), MathF.Max(3f * scale, MathF.Round((26f * scale - ImGui.GetTextLineHeight()) * 0.5f))));
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("适用职业");
            ImGui.SameLine(0, gap);
            var jobs = config.KeybindJobs.Count == 0 ? "全部职业" : KeyJobsLabel();
            if(UiTheme.BeginAnimatedCombo("##keyjobs", jobs, jobsW, maxHeight: 280f, minPopupWidth: MathF.Max(jobsW, 210f * scale))) {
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
                UiTheme.EndAnimatedCombo();
            }
            UiTheme.Hint(jobs);

            ImGui.SameLine(0, gap + spare * 0.25f);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("界面布局");
            ImGui.SameLine(0, gap);
            var mask = config.KeybindHuds & 15;
            var layouts = string.Empty;
            for(var i = 0; i < 4; i++)
                if((mask & (1 << i)) != 0) layouts += (layouts.Length == 0 ? "" : ", ") + (i + 1);
            if(UiTheme.BeginAnimatedCombo("##keyhuds", mask is 0 or 15 ? "全部" : layouts, hudW, maxHeight: 190f, minPopupWidth: MathF.Max(hudW, 110f * scale))) {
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
                UiTheme.EndAnimatedCombo();
            }
            UiTheme.Hint(mask == 0 ? "未勾选时适用于全部界面布局。" : $"仅在以下界面布局中生效：{layouts}");
            ImGui.PopStyleVar();

            ImGui.SameLine(0, gap);
            if(UiTheme.SoftButton("keyExtra", "额外条件", width: extraW)) openExtra = true;
            if(config.KeybindNoWeapon || config.OverrideGameKeybinds) {
                var notes = new List<string>();
                if(config.KeybindNoWeapon) notes.Add("拔出武器时不生效");
                if(config.OverrideGameKeybinds) notes.Add("覆盖游戏按键已开启");
                UiTheme.Hint(string.Join("\n", notes));
            }
        }
        if(openExtra) UiTheme.OpenPopup("##keyconditions");
        if(UiTheme.BeginPopup("##keyconditions", 230f * scale)) {
            changed |= UiToggle("拔出武器时不生效", ref config.KeybindNoWeapon);
            changed |= Look.PermissionCheck("覆盖游戏按键", FontAwesomeIcon.Keyboard, ref config.OverrideGameKeybinds);
            UiTheme.Hint(OverrideGameKeybindsTip);
            UiTheme.EndPopup();
        }
        return changed;
    }

    internal bool JobPicker(float width) {
        var changed = false;
        ImGui.SetNextItemWidth(width);
        if(ImGui.BeginCombo("##keyjobs", KeyJobsLabel(), ImGuiComboFlags.HeightLarge)) {
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);   // (not -1: the list is as wide as what's in it, a pixel less each frame)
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
        return changed;
    }

    private static readonly string[] HudNames = { "1", "2", "3", "4" };
    internal bool HudPicker(float width) {
        var changed = false;
        var gap = ImGui.GetStyle().ItemInnerSpacing.X;
        var size = new System.Numerics.Vector2((width - gap*3)/4, ImGui.GetFrameHeight());
        for(var i=0; i<4; i++) {
            if(i > 0) ImGui.SameLine(0,gap);
            var on = (config.KeybindHuds & (1 << i)) != 0;
            if(on) ImGui.PushStyleColor(ImGuiCol.Button,ImGui.GetColorU32(ImGuiCol.HeaderActive));
            if(ImGui.Button(HudNames[i],size)) {
                config.KeybindHuds ^= 1 << i;
                changed = true;
            }
            if(on) ImGui.PopStyleColor();
        }
        return changed;
    }
}
