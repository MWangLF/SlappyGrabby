using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// GPose: each actor there its own DPS settings - picked at the top of the DPS settings window ("Editing: You / ..."),
// each starting as a copy of yours. Shown on that actor as a pair's are: their settings put in the same form a pair's
// plugin sends (StyleFor) - so everything that goes by a pair's settings goes by these. Forgotten when GPose ends; the
// preset bar saves and loads them like your own (while that actor's picked).
public sealed partial class Plugin {
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, Settings> gposeSettings = new();     // (each actor's own - edited in the window)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, RemotePlayer> gposeStyles = new();   // (...the same, as a pair's would come)
    internal nint gposeEditing;                                             // (the actor whose settings the window shows - 0: yours)
    private bool gposeProfilesWas;
    private string? gposeMineBefore;   // (your DPS settings as they were going into GPose - back to them coming out)
    // (what's GPose's only: the DPS window's settings - a preset's - and the climax UI's, the tip's)
    private static readonly string[] GposeOnlyFields = DpsPresetFields.Concat(new[] {
        "ClimaxUi", "HeartScale", "HeartOpacity", "CumShowTip", "DripTipAlong", "DripTipUp", "DripTipSide",
        "CumTipAlong", "CumTipUp", "CumTipSide", "CumTipPitch", "CumTipYaw", "CumTipAlongF", "CumTipUpF", "CumTipSideF", "CumTipPitchF", "CumTipYawF",
    }).Distinct().ToArray();

    private string GposeMineSnapshot() {
        var values = new Dictionary<string, object?>();
        foreach(var name in GposeOnlyFields)
            if(typeof(Settings).GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance) is { } field) values[name] = field.GetValue(mainConfig);
        return JsonSerializer.Serialize(values, DpsPresetJson);
    }

    /// <summary>Your DPS settings put back as they were going into GPose (into these settings).</summary>
    private void GposeMineRestore(Settings into) {
        if(gposeMineBefore == null) return;
        using var doc = JsonDocument.Parse(gposeMineBefore);
        foreach(var property in doc.RootElement.EnumerateObject())
            if(typeof(Settings).GetField(property.Name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance) is { } field)
                field.SetValue(into, property.Value.Deserialize(field.FieldType, DpsPresetJson));
    }

    // Only these fields are replaced. Never fall back to a blank Settings when saving a profile.
    private Settings PersistentSettings() {
        if(gposeMineBefore == null) return mainConfig;
        var copy = mainConfig.ShallowCopy();
        GposeMineRestore(copy);
        return copy;
    }

    private static readonly Newtonsoft.Json.JsonSerializerSettings ProfileJson = new() {
        ObjectCreationHandling = Newtonsoft.Json.ObjectCreationHandling.Replace,
        TypeNameHandling = Newtonsoft.Json.TypeNameHandling.Auto,
    };

    /// <summary>This actor's settings: its own in GPose, if it has some - else yours.</summary>
    private Settings SettingsFor(nint actor) =>
        actor != 0 && !gposeSettings.IsEmpty && SceneMode && gposeSettings.TryGetValue(actor, out var own) ? own : mainConfig;

    /// <summary>What this actor's settings are, as a pair's come: its own in GPose - else the pair's (or none).</summary>
    private RemotePlayer? StyleFor(nint actor) =>
        actor != 0 && !gposeStyles.IsEmpty && SceneMode && gposeStyles.TryGetValue(actor, out var own) ? own :
        RemoteFor(actor) ?? (actor != 0 && !gposePairs.IsEmpty && gposePairs.TryGetValue(actor, out var pair) ? pair : null);

    /// <summary>(GPose) Whether this actor's penis is dynamic: its own settings say so - or, your own character there (no
    /// settings of its own), yours. Anyone else: left as their model has it.</summary>
    private bool GposePenisOn(nint actor) {
        if(gposeSettings.TryGetValue(actor, out var own)) return own.PenisRests || own.PenisPhysicsOn;
        return mainConfig.PenisRests || mainConfig.PenisPhysicsOn;   // (no settings of its own: yours - every actor posed there)
    }

    /// <summary>(GPose) Your own character as posed there (its copy of you).</summary>
    private bool GposeSelf(nint actor) {
        if(!Client.IsGPosing || SelfActor() is not { } self) return false;
        // (only the one the plugin goes by as you - every other actor, a clone of you too, is one of its own)
        return actor == self.Address;
    }

    /// <summary>Whether this one goes by your own settings: you - but in GPose, not the actor you're posing as if it's
    /// been given settings of its own (they go by those).</summary>
    private bool MineFor(nint actor) => actor != 0 && SelfActor()?.Address == actor && !(Client.IsGPosing && gposeStyles.ContainsKey(actor));

    /// <summary>(GPose) An actor's name as the DPS lists show it - one with none: "Actor 206".</summary>
    internal string GposeActorName(nint actor) {
        foreach(var (address, name) in DpsPoseActors()) if(address == actor) return name;
        foreach(var o in Objects) if(o.Address == actor) return o.Name.TextValue.Length > 0 ? o.Name.TextValue : $"Actor {o.ObjectIndex}";
        return "-";
    }

    // A pending click is bound to both the actor and the settings instance it started with.
    private void CancelHolePick() {
        dpsPicking = -1;
        dpsPickActor = 0;
        dpsPickSettings = null;
    }

    internal void GposeEditActor(nint actor) {
        if(gposeEditing != actor) CancelHolePick();
        gposeEditing = actor;
        if(actor != 0 && !gposeSettings.ContainsKey(actor)) {
            gposeSettings[actor] = CopyOfMySettings();
            RebuildStyle(actor);
        }
    }

    private nint gposeTargetSeen = -1;   // (the GPose target when whose settings are edited last followed it)

    /// <summary>(GPose: the DPS tab, Configure Holes) whose settings are edited follows the actor you target - picked
    /// by hand in the meantime: kept till the target changes.</summary>
    internal void FollowGposeTarget() {
        if(!Client.IsGPosing) { gposeTargetSeen = -1; return; }
        var picked = Targets.GPoseTarget is Dalamud.Game.ClientState.Objects.Types.ICharacter t && t.ObjectIndex >= 200 ? t.Address : 0;
        if(picked == gposeTargetSeen) return;
        gposeTargetSeen = picked;
        // (yourself there: your own settings - "You"; given some of its own there (over IPC): those - they're what it goes by)
        var ownThere = gposeSettings.TryGetValue(picked, out var own) && !ReferenceEquals(own, mainConfig);
        GposeEditActor(picked != 0 && picked == (GposeSelfCopy()?.Address ?? 0) && !ownThere ? 0 : picked);
    }

    /// <summary>/slappy test gpose: whose DPS settings are whose, said in chat - each actor, the one being edited, a few
    /// of each one's settings (and which settings object - the same number twice: the same settings).</summary>
    internal void GposeSettingsDebug() {
        if(!Client.IsGPosing) { Chat.Print("[Slappy & Grabby] 当前不在集体动作中。"); return; }
        static string Of(Settings s) =>
            $"#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(s) % 10000} moans {(s.MoanOn ? "on" : "off")} v{s.MoanVoice}, plap {s.PlapSound}, cum ({s.CumColor.X:0.00},{s.CumColor.Y:0.00},{s.CumColor.Z:0.00}), dyn.penis {(s.PenisRests ? "on" : "off")}, jiggle {string.Join("", Array.ConvertAll(s.JiggleOn ?? Array.Empty<bool>(), b => b ? "1" : "0"))}";
        var target = Targets.GPoseTarget?.Address ?? 0;
        Chat.Print($"[gpose] you: {Of(mainConfig)}");
        Chat.Print($"[gpose] editing: {(gposeEditing == 0 ? "you" : GposeActorName(gposeEditing))}, GPose target: {(target == 0 ? "none" : GposeActorName(target))}");
        foreach(var o in Objects) {
            if(o.ObjectIndex < 200 || o is not Dalamud.Game.ClientState.Objects.Types.ICharacter) continue;
            var a = o.Address;
            var own = gposeSettings.TryGetValue(a, out var s) ? Of(s) : "no settings of its own (yours / none)";
            Chat.Print($"[gpose] {o.ObjectIndex} {GposeActorName(a)}{(GposeSelf(a) ? " (you)" : "")}{(a == gposeEditing ? " [editing]" : "")}: {own}{(gposeStyles.ContainsKey(a) ? "" : (gposeSettings.ContainsKey(a) ? " - NOT APPLIED" : ""))}");
        }
    }

    /// <summary>The settings the DPS window shows now: the GPose actor picked's own - else yours.</summary>
    private Settings EditingSettings => gposeEditing != 0 && SceneMode && gposeSettings.TryGetValue(gposeEditing, out var own) ? own : mainConfig;

    /// <summary>The DPS settings shown now are an actor's own - not yours.</summary>
    internal bool EditingAnActor => gposeEditing != 0 && SceneMode && gposeSettings.ContainsKey(gposeEditing);

    /// <summary>(UI, every frame) GPose over: every actor's own settings forgotten.</summary>
    private void UpdateGposeProfiles() {
        var posing = Client.IsGPosing;
        if(!posing) {
            gposeTargetSeen = -1;
            if(gposeProfilesWas) { CancelHolePick(); CleanUpCum(); gposeFilled.Clear(); fillDrips.Clear(); }   // (out of GPose: the fluid there gone - it's not where it was)
            // (an actor of your own out here keeps its own settings while it's there - Actors.cs; GPose's go with GPose)
            if(!gposeSettings.IsEmpty)
                foreach(var gone in gposeSettings.Keys.Where(a => !IsActor(a) || !ObjectAlive(a)).ToList()) { gposeSettings.TryRemove(gone, out _); gposeStyles.TryRemove(gone, out _); }
            if(!gposeStyles.IsEmpty)
                foreach(var gone in gposeStyles.Keys.Where(a => !gposeSettings.ContainsKey(a)).ToList()) gposeStyles.TryRemove(gone, out _);
            if(gposeEditing != 0 && !IsActor(gposeEditing)) gposeEditing = 0;
            if(!gposePairs.IsEmpty) gposePairs.Clear();
            // (out of GPose: yours as they were before it)
            if(gposeMineBefore != null) { GposeMineRestore(mainConfig); gposeMineBefore = null; Save(); }
            gposeProfilesWas = false;
            return;
        }
        if(!gposeProfilesWas) { CancelHolePick(); gposeMineBefore = GposeMineSnapshot(); CleanUpCum(); gposeFilled.Clear(); fillDrips.Clear(); }   // (into GPose: yours kept as they are - and the fluid lying about gone: its stand-ins showed up there as nameless actors)
        gposeProfilesWas = true;
        if(!gposeSettings.IsEmpty)
            foreach(var gone in gposeSettings.Keys.Where(a => !ObjectAlive(a)).ToList()) { gposeSettings.TryRemove(gone, out _); gposeStyles.TryRemove(gone, out _); if(gposeEditing == gone) GposeEditActor(0); }
        if(gposeEditing != 0 && !ObjectAlive(gposeEditing)) GposeEditActor(0);
        GposePairsFind();
        // World clicks are processed before the windows draw, including on a target change.
        if(dpsPicking >= 0) {
            FollowGposeTarget();
            if(dpsPickActor != HoleActor || dpsPickSettings != EditingSettings) CancelHolePick();
        }
    }

    // (GPose: a pair's actor there - the same name - goes by that pair's settings, as they sent them; till it's given
    // settings of its own there)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, RemotePlayer> gposePairs = new();
    private double gposePairsAt = -10;

    /// <summary>(GPose, now and then) which actors there are your pairs' - by name.</summary>
    private void GposePairsFind() {
        var now = clock.Elapsed.TotalSeconds;
        if(now - gposePairsAt < 0.5) return;
        gposePairsAt = now;
        Dictionary<string, RemotePlayer>? byName = null;
        foreach(var remote in remotes.Values) {
            if(remote.Owner == 0 || !ObjectAlive(remote.Owner)) continue;
            var name = NameOf(remote.Owner);
            if(name.Length > 0) (byName ??= new())[name] = remote;
        }
        var found = new Dictionary<nint, RemotePlayer>();
        if(byName != null)
            foreach(var obj in Objects)
                if(obj.ObjectIndex >= 200 && obj is Dalamud.Game.ClientState.Objects.Types.ICharacter && !IsActor(obj.Address) && byName.TryGetValue(obj.Name.TextValue, out var theirs)) found[obj.Address] = theirs;
        foreach(var gone in gposePairs.Keys) if(!found.ContainsKey(gone)) gposePairs.TryRemove(gone, out _);
        foreach(var (actor, theirs) in found) gposePairs[actor] = theirs;
    }

    /// <summary>A copy of your settings, for an actor to start from.</summary>
    private Settings CopyOfMySettings() {
        try {
            var text = Newtonsoft.Json.JsonConvert.SerializeObject(mainConfig, ProfileJson);
            return Newtonsoft.Json.JsonConvert.DeserializeObject<Settings>(text, ProfileJson) ?? new Settings();
        } catch(Exception ex) {
            Log.Warning($"[gpose settings] couldn't copy yours: {ex.Message}");
            return new Settings();
        }
    }

    private long gposeSelfMirroredAt;

    /// <summary>(GPose, every frame.) Your own character there while you pose as someone else: just another actor then,
    /// with no settings to go by - so it goes by yours (the very same ones: changed, it follows). Posed as again: yours
    /// as ever, and this is taken off.</summary>
    private void GposeSelfMirror() {
        if(GposeSelfCopy() is not { } me) return;
        var mirrored = gposeSettings.TryGetValue(me.Address, out var has) && ReferenceEquals(has, mainConfig);
        if(SelfActor()?.Address == me.Address) {
            if(mirrored) { gposeSettings.TryRemove(me.Address, out _); gposeStyles.TryRemove(me.Address, out _); }
            return;
        }
        if(has != null && !mirrored) return;   // (given settings of its own: those)
        var now = Environment.TickCount64;
        if(mirrored && gposeStyles.ContainsKey(me.Address) && now - gposeSelfMirroredAt < 500) return;
        gposeSelfMirroredAt = now;
        gposeSettings[me.Address] = mainConfig;
        RebuildStyle(me.Address, true);
    }

    /// <summary>That actor's settings, put in the form a pair's come in - what the bodies go by.</summary>
    private string gposeSelfMirrorJson = string.Empty;
    private void RebuildStyle(nint actor, bool mirror = false) {
        if(!mirror) ipcSettingsTouched = true;
        if(!gposeSettings.TryGetValue(actor, out var own)) { gposeStyles.TryRemove(actor, out _); return; }
        string json;
        var saved = config;
        config = own;
        try {
            json = "{\"v\":1" + DangleState() + JiggleState() + ReactState() + PlapState() + KnotState() + TipState() + MoanState() + FaceMoodState(own) + DpsSpeedState() + CumStyleState() + PenisSoftState() + LipsState() + "}";
        } finally { config = saved; }
        // (your own, mirrored: built again only when something's changed - what's going on it (how soft, how full) is kept)
        if(mirror) {
            if(json == gposeSelfMirrorJson && gposeStyles.ContainsKey(actor)) return;
            gposeSelfMirrorJson = json;
        }
        try {
            using var doc = JsonDocument.Parse(json);
            var d = doc.RootElement;
            var style = new RemotePlayer { Owner = actor };
            ReceiveDangle(style, d);
            ReceiveJiggle(style, d);
            ReceiveReact(style, d);
            ReceivePlap(style, d);
            ReceiveKnot(style, d);
            ReceiveTip(style, d);
            ReceiveMoan(style, d);
            ReceiveFaceMood(style, d);
            ReceiveDpsSpeed(style, d);
            ReceiveCumStyle(style, d);
            ReceivePenisSoft(style, d);
            ReceiveLips(style, d);
            // (yours, not settings: not theirs)
            style.BellyFill = 0f;
            style.PenisSoftNow = null;
            style.PenisHeldSoft = false;
            style.PenisHardCount = 0;
            style.PenisHardSeen = -1;
            gposeStyles[actor] = style;
        } catch(Exception ex) { Log.Warning($"[gpose settings] {NameOf(actor)}: {ex.Message}"); }
    }

    /// <summary>(The DPS settings window, in GPose) whose settings it shows: yours, or one of the actors' here.</summary>
    internal void DrawGposeProfilePicker(float scale) {
        if(!SceneMode) return;
        var actors = DpsPoseActors();
        var selected = actors.FindIndex(a => a.Address == gposeEditing);
        if(gposeEditing != 0 && selected < 0) GposeEditActor(0);
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(gposeEditing != 0 ? new Vector4(1f, 0.45f, 0.75f, 1f) : UiTheme.TextMuted, gposeEditing != 0 ? "正在编辑演员：" : "当前编辑：");
        ImGui.SameLine();
        const string reset = "恢复与我相同";
        var resetWidth = MathF.Ceiling(ImGui.CalcTextSize(reset).X + 20f * scale);
        var room = UiTheme.InnerAvailWidth;
        var withReset = room - resetWidth - ImGui.GetStyle().ItemSpacing.X;
        var inline = gposeEditing != 0 && withReset >= 110f * scale;
        var comboW = MathF.Floor(MathF.Min(220f * scale, inline ? withReset : room));
        var preview = gposeEditing == 0 ? "你自己" : actors[selected].Name;
        if(UiTheme.BeginAnimatedCombo("##gposeediting", preview, comboW, maxHeight: 220f, minPopupWidth: 220f * scale)) {
            if(ImGui.Selectable("你自己", gposeEditing == 0)) { GposeEditActor(0); UiTheme.CloseCurrentCombo(); }
            foreach(var (address, name) in actors)
                if(ImGui.Selectable($"{name}{(gposeSettings.ContainsKey(address) ? " *" : "")}##gposeactor{address}", gposeEditing == address)) {
                    GposeEditActor(address);
                    UiTheme.CloseCurrentCombo();
                }
            UiTheme.EndAnimatedCombo();
        }
        UiTheme.Hint("仅限集体动作：为你自己和场上每个演员单独调整 DPS 设置——退出集体动作后会自动恢复。\n选中某角色时，可用预设栏保存或载入。");
        if(gposeEditing != 0 && gposeSettings.ContainsKey(gposeEditing)) {
            if(inline) ImGui.SameLine();
            if(UiTheme.SoftButton("gposereset", reset, width: resetWidth)) {
                CancelHolePick();
                gposeSettings[gposeEditing] = CopyOfMySettings();
                RebuildStyle(gposeEditing);
            }
            UiTheme.Hint("重新将此角色的设置重置为你当前设置的副本。");
        }
        ImGui.Spacing();
    }

    /// <summary>(The DPS settings window) its settings drawn - for the actor picked in GPose: theirs, edited in place of
    /// yours while it's drawn (nothing of yours touched or saved).</summary>
    internal bool DrawDpsSettingsFor(Func<Settings, bool> draw) {
        var actor = gposeEditing;
        if(actor == 0 || !SceneMode || !gposeSettings.TryGetValue(actor, out var own)) return draw(config);
        bool changed;
        config = own;
        try { changed = draw(own); }
        finally { config = mainConfig; }
        if(changed) RebuildStyle(actor);
        return changed;
    }
}
