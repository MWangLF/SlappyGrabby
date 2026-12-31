using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Draws per-pair mute speaker buttons, recent sound activity indicators, and custom permission tooltips.</summary>
internal sealed class PairAudioUi(Settings config, Consents consents, PairList pairList, PairSounds pairSounds) {
    internal static bool Speaker(string id, bool muted) =>
        Look.PairButton(id, muted ? FontAwesomeIcon.VolumeMute : FontAwesomeIcon.VolumeUp,
            muted ? new Vector4(1f, 0.35f, 0.35f, 1f) : null);

    internal bool VisibleMuted(List<PairRow> visiblePairs) {
        foreach(var row in visiblePairs)
            if(!pairSounds.Muted(row.AudioKey,row.Direct != null,row.CustomPermissions)) return false;
        return visiblePairs.Count > 0;
    }

    // Apply to the displayed snapshot only. Do not change inheritance for absent or future pairs.
    internal void SetVisibleMuted(List<PairRow> visiblePairs, bool muted) {
        foreach(var row in visiblePairs) {
            var direct = row.Direct != null;
            if(pairSounds.Muted(row.AudioKey,direct,row.CustomPermissions) == muted) continue;
            bool? value = pairSounds.Inherited(direct,row.CustomPermissions) == muted ? null : muted;
            pairSounds.SetOverride(row.AudioKey,value,direct ? null : row.Name);
            if(muted) pairSounds.Stop(row.AudioKey);
        }
    }

    internal bool PairIndicators(string key, SyncPair? direct, ref bool changed, string? autoName = null) {
        var choices = consents.ReadChoices(direct, direct == null ? pairList.AutoPrefShown(key) : null);
        var customized = (choices with { Paused = false }) != consents.ReadChoices(null, null);
        var muted = pairSounds.Muted(key, direct != null, customized);
        if(!muted && pairSounds.HeardUntil(key) is > 0 and var until) {
            var age = Environment.TickCount64 - until;
            if(age < 30000) {
                ImGui.SameLine();
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - 2 * ImGui.GetFrameHeight());
                var size = new Vector2(ImGui.GetFrameHeight());
                var center = ImGui.GetCursorScreenPos() + size / 2;
                if(ImGui.InvisibleButton("##muteActiveSound", size)) {
                    pairSounds.Mute(key, true, autoName);
                    changed = true;
                    muted = true;
                } else {
                    var hovered = ImGui.IsItemHovered();
                    Look.IconText(ImGui.GetWindowDrawList(), center, FontAwesomeIcon.VolumeUp,
                        hovered ? new Vector4(0.75f, 1f, 0.75f, 1f) : new Vector4(0.5f, 1f, 0.5f, 1f), 1f);
                    if(hovered) {
                        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                        var activity = age <= 0 ? "正在播放音效" : $"上次发声于 {Math.Max(1, age / 1000)} 秒前";
                        PluginTip.Show(activity, null, ("静音该玩家", "左键"));
                    }
                }
            }
        }
        if(customized) {
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.GetFrameHeight());
            Look.PairGlyph(FontAwesomeIcon.InfoCircle, new Vector4(1f, 0.88f, 0.46f, 1f));
            if(ImGui.IsItemHovered()) {
                PluginTip.Begin();
                using(SharpFonts.Icon()) ImGui.TextUnformatted(FontAwesomeIcon.UserShield.ToIconString());
                ImGui.SameLine();
                ImGui.TextUnformatted("配对权限");
                PermissionSummary(choices);
                PluginTip.End();
            }
        }
        return muted;
    }

    internal bool PairSpeaker(string key, bool muted, string? autoName = null) {
        ImGui.SameLine();
        var toggle = Speaker("pairSound", muted);
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Action(muted ? "取消静音" : "静音");
        if(!toggle && !reset) return false;
        pairSounds.Mute(key, reset ? null : !muted, autoName);
        return true;
    }

    private void PermissionSummary(PairChoices p) {
        var allowed = new List<string>();
        var ask = new List<string>();
        var blocked = new List<string>();
        void Add(string name, bool enabled, bool deny) =>
            (enabled ? allowed : deny ? blocked : ask).Add(name);
        Add("Hands", p.Hands, config.AutoDenyHands && !config.DefHandsOk);
        Add("Leash", p.Leash, config.AutoDenyLeash && !config.DefLeashOk);
        Add("Carry", p.Carry, config.AutoDenyCarry && !config.DefCarryOk);
        Add(p.Dps && !p.Lewd ? "18+ carry and leashes (via DPS)" : "18+ carry and leashes", p.Lewd || p.Dps, consents.DeclinesDps);
        Add("Kiss", p.Kiss, config.AutoDenyKiss && !config.DefKissOk);
        Add("Undress", p.Undress, consents.DeclinesUndress);
        Add("DPS", p.Dps, consents.DeclinesDps);
        Add("掐颈", p.Choke, consents.DeclinesChoke);
        var emotes = p.PairEmotes ?? config.PairEmotes;
        Add("双人动作", emotes == Settings.EmotePolicy.Allow, emotes == Settings.EmotePolicy.Deny);
        var animations = p.AnimSync ?? config.AnimSync;
        Add("动画同步", animations == Settings.EmotePolicy.Allow, animations == Settings.EmotePolicy.Deny);
        Add("Touch", p.Touch, true);
        Add("投掷物", p.Throws, true);
        Add("18+ fluids", p.Fluids, true);
        Section("已允许", allowed, FontAwesomeIcon.Check, new Vector4(0.58f, 0.88f, 0.62f, 1f));
        Section("先询问", ask, FontAwesomeIcon.QuestionCircle, new Vector4(1f, 0.88f, 0.46f, 1f));
        Section("已禁用", blocked, FontAwesomeIcon.Times, new Vector4(1f, 0.55f, 0.52f, 1f));
        static void Section(string title, List<string> entries, FontAwesomeIcon icon, Vector4 color) {
            if(entries.Count == 0) return;
            ImGui.Separator();
            ImGui.TextDisabled(title);
            foreach(var entry in entries) {
                Look.PairGlyph(icon, color);
                ImGui.SameLine();
                ImGui.TextUnformatted(entry);
            }
        }
    }
}
