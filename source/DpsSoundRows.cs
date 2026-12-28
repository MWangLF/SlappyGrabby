using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// The DPS settings' Sounds: the rows of the DPS's own sounds and of your voice.
/// <param name="yours">Yours, whoever's settings are being drawn: how far off you hear something is nobody else's.</param>
internal sealed class DpsSoundRows(Settings yours, VoiceTakes takes, Sounds sounds) {
    /// <summary>The name of what's in use right now.</summary>
    internal static readonly Vector4 Lit = new(1f, 0.55f, 0.82f, 1f);

    /// <summary>(DPS settings, Sounds) each one on or off, how loud - and how far off it's heard (yours alone).</summary>
    internal bool Own(Settings config, float scale, bool strokeNow, bool titsNow, bool holesNow, bool throbNow, bool heartNow, bool fingerNow) {
        var changed = false;
        void Row(string label, string id, ref bool on, ref float volume, string tip, ref float far, float farOtherwise, bool lit,
            string volumeField, string onField, string? farField = null) {
            changed |= UiToggle($"##{id}on", ref on);
            if(ImGui.IsItemHovered()) PluginTip.Text(tip);
            ImGui.SameLine();
            if(!on) ImGui.BeginDisabled();
            ImGui.SetNextItemWidth(120 * scale);
            var percent = Math.Clamp(volume, 0f, 2f) * 100f;
            if(ImGui.SliderFloat($"##{id}", ref percent, 0f, 200f, "%.0f%%")) { volume = percent / 100f; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(tip);
            if(ResetIcon(config, volumeField, onField)) { volume = (float)typeof(Settings).GetField(volumeField)!.GetValue(config)!; changed = true; }
            if(farField != null) {
                ImGui.SameLine();
                changed |= Far($"##{id}far", ref far, farOtherwise, scale, farField, 90f);
            }
            ImGui.SameLine();
            if(lit) ImGui.TextColored(Lit, label); else ImGui.TextUnformatted(label);
            if(!on) ImGui.EndDisabled();
        }
        var none = 0f;
        Row("撸动", "sndstroke", ref config.SndStrokeOn, ref config.SndStrokeVolume, "用手撸动柱体时每次动作播放的音效。", ref yours.SndStrokeFar, 8f, strokeNow,
            nameof(Settings.SndStrokeVolume), nameof(Settings.SndStrokeOn), nameof(Settings.SndStrokeFar));
        Row("指交", "sndfinger", ref config.SndFingerOn, ref config.SndFingerVolume, "指交时每次推进播放的音效。", ref yours.SndFingerFar, 5f, fingerNow,
            nameof(Settings.SndFingerVolume), nameof(Settings.SndFingerOn), nameof(Settings.SndFingerFar));
        Row("乳交", "sndtits", ref config.SndTitsOn, ref config.SndTitsVolume, "乳交时每次摩擦播放的音效。", ref yours.SndTitsFar, 5f, titsNow,
            nameof(Settings.SndTitsVolume), nameof(Settings.SndTitsOn), nameof(Settings.SndTitsFar));
        Row("湿润", "sndsquelch", ref config.SndSquelchOn, ref config.SndSquelchVolume, "抽离时的水声；湿润度越高，声音越大且越频繁。", ref yours.SndSquelchFar, 3f, holesNow,
            nameof(Settings.SndSquelchVolume), nameof(Settings.SndSquelchOn), nameof(Settings.SndSquelchFar));
        Row("射精", "sndthrob", ref config.SndThrobOn, ref config.SndThrobVolume, "高潮时每次脉动播放的音效。", ref yours.SndThrobFar, 10f, throbNow,
            nameof(Settings.SndThrobVolume), nameof(Settings.SndThrobOn), nameof(Settings.SndThrobFar));
        Row("心跳", "sndheart", ref config.SndHeartOn, ref config.SndHeartVolume, "你触发高潮时的心跳声（仅你自己能听到）。", ref none, 0f, heartNow,
            nameof(Settings.SndHeartVolume), nameof(Settings.SndHeartOn));
        return changed;
    }

    /// <summary>A "heard within" slider: how far from the camera it's still heard - yours alone, never sent.</summary>
    /// <param name="field">The setting <paramref name="far"/> is.</param>
    internal bool Far(string label, ref float far, float otherwise, float scale, string field, float width = 140f) {
        var changed = false;
        ImGui.SetNextItemWidth(width * scale);
        var metres = Sounds.HeardWithin(far, otherwise);
        if(ImGui.SliderFloat(label, ref metres, 0.5f, 40f, "%.1f 米")) { far = metres; changed = true; }
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { far = otherwise; changed = true; }
        // (yours alone: put back in your own settings - written there by the caller's ref too, so read back after)
        if(ResetIcon(yours, field)) { far = (float)typeof(Settings).GetField(field)!.GetValue(yours)!; changed = true; }
        if(ImGui.IsItemHovered()) PluginTip.Show(null, "音量随与镜头的距离衰减。仅影响你自己的听觉。", ($"恢复为 {otherwise:0} 米", "RMB"));
        return changed;
    }

    /// <summary>The DPS window's Moans section.</summary>
    internal bool Moans(Settings config) {
        var changed = false;
        var scale = UiScale;
        const string tip = "在 DPS（攻方或受方）期间播放呻吟声，随动作强度增强。\n声音从头部发出，配对玩家也能听到。";
        changed |= UiToggle("##moanon", ref config.MoanOn);
        if(ImGui.IsItemHovered()) PluginTip.Text(tip);
        ImGui.SameLine();
        if(!config.MoanOn) ImGui.BeginDisabled();
        // (whose voice: as your character is - or the one you've said)
        ImGui.SetNextItemWidth(160 * scale);
        var gender = Math.Clamp(config.MoanGender, 0, 2);
        if(ImGui.Combo("性别##moangender", ref gender, Voices.MoanGenderNames, Voices.MoanGenderNames.Length)) { config.MoanGender = gender; changed = true; }
        changed |= ResetIcon(config, nameof(Settings.MoanOn), nameof(Settings.MoanGender));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetFrameHeight() + ImGui.GetStyle().ItemSpacing.X);
        ImGui.SetNextItemWidth(160 * scale);
        var male = Voices.MaleIn(config);
        var names = male ? Voices.MoanNames[Voices.MoanFemaleCount..] : Voices.MoanNames[..Voices.MoanFemaleCount];
        var voice = male ? Math.Clamp(config.MoanVoiceMale, 0, names.Length - 1) : Math.Clamp(config.MoanVoice, 0, names.Length - 1);
        if(ImGui.Combo("声线##moanvoice", ref voice, names, names.Length)) { if(male) config.MoanVoiceMale = voice; else config.MoanVoice = voice; changed = true; }
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(tip);
        changed |= ResetIcon(config, male ? nameof(Settings.MoanVoiceMale) : nameof(Settings.MoanVoice));
        ImGui.SameLine();
        ImGui.SetNextItemWidth(110 * scale);
        var percent = Math.Clamp(config.MoanVolume, 0f, 2f) * 100f;
        if(ImGui.SliderFloat("##moanvolume", ref percent, 0f, 200f, "%.0f%%")) { config.MoanVolume = Math.Clamp(percent / 100f, 0f, 2f); changed = true; }
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("呻吟音量。");
        changed |= ResetIcon(config, nameof(Settings.MoanVolume));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetFrameHeight() + ImGui.GetStyle().ItemSpacing.X);
        ImGui.SetNextItemWidth(160 * scale);
        var often = Math.Clamp(config.MoanRate, 0.1f, 2f) * 100f;
        if(ImGui.SliderFloat("频率##moanrate", ref often, 10f, 200f, "%.0f%%")) { config.MoanRate = Math.Clamp(often / 100f, 0.1f, 2f); changed = true; }
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("50% 为默认值，数值越高停顿越短。动作与高潮节奏也会影响每次叫声。");
        changed |= ResetIcon(config, nameof(Settings.MoanRate));
        ImGui.SameLine();
        var family = Voices.FamilyIn(config);
        takes.Ready(family);   // (read as soon as it's shown: there by the first click)
        if(ImGui.Button("试听##moantry") && SelfActor() is { } me)
            sounds.PlayOf(family, VoiceTakes.Count(family), Voices.HeadAt(me.Address), Math.Clamp(config.MoanVolume, 0f, 2f), fx: config.RoomEcho, voice: true, far: Sounds.HeardWithin(yours.MoanFar, 13f));
        if(!config.MoanOn) ImGui.EndDisabled();
        return changed;
    }
}
