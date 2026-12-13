using System;
using System.Collections.Generic;
using System.Text.Json;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace GrabbySlappy;

// The DPS window's Speed (0 to 200%): how fast you and whoever's in a DPS with you play it - the animation each of you
// plays (only the one that is the DPS: the face's and ears' own little ones left be), the two kept in step. Shared:
// your partner's plugin plays it at your speed too, unless they've set one of their own. The climax sequence starts
// from it - already going fast, it comes on fast.
public sealed partial class Plugin {
    private readonly Dictionary<nint, float> dpsSpeedOwn = new();   // (each animation's own speed, before ours)
    // (the speed's one for the whole group: whoever changes it last, everyone in it goes by - and sees it. Each change
    // counted and sent; a pair's newer change taken on as yours. Back to 100% as a DPS starts and ends)
    private int dpsSpeedSeq;
    private float dpsSpeedSeen = 1f;
    private bool dpsSpeedInGroup;
    // The existing slider changes config.DpsSpeed. Keep its public value fixed while only local poses use it.
    private float? speedBeforeLocalDps;
    private readonly Dictionary<nint, (LocalDpsPartner Partner, nint Actor, nint Animation, float Last)> localDpsControls = new();

    private unsafe void ReleaseLocalDpsControl(nint pointer) {
        if(!localDpsControls.Remove(pointer, out var saved) || !dpsSpeedOwn.Remove(pointer, out var original) || !WorldSteady()) return;
        if(saved.Actor == saved.Partner.Self) {
            if(Objects.LocalPlayer is not { } me || me.Address != saved.Actor || me.EntityId != saved.Partner.SelfEntity) return;
        } else if(!SameLocalActor(saved.Partner.Actor)) return;
        // A redraw can replace a control while leaving both the actor and its address unchanged.
        if(!AnimationControls(saved.Actor).Contains(pointer)) return;
        var control = (hkaDefaultAnimationControl*)pointer;
        if((nint)control->hkaAnimationControl.Binding.ptr->Animation.ptr == saved.Animation && control->PlaybackSpeed == saved.Last)
            control->PlaybackSpeed = original;
    }

    private void ResetLocalDpsSpeed(nint onlyActor = 0) {
        if(onlyActor == 0 && speedBeforeLocalDps is { } shared) {
            speedBeforeLocalDps = null;
            config.DpsSpeed = shared;
        }
        if(localDpsControls.Count == 0) return;
        foreach(var pointer in new List<nint>(localDpsControls.Keys))
            if(onlyActor == 0 || localDpsControls[pointer].Actor == onlyActor) ReleaseLocalDpsControl(pointer);
    }

    /// <summary>The speed the DPS goes at now: yours - or, left at 100%, a partner's who set one.</summary>
    private float DpsSpeedNow(List<nint> group) {
        var mine = Math.Clamp(config.DpsSpeed, 0f, 2f);
        if(MathF.Abs(mine - 1f) > 0.005f) return mine;
        foreach(var actor in group)
            if(StyleFor(actor) is { } remote && MathF.Abs(remote.DpsSpeed - 1f) > 0.005f) return remote.DpsSpeed;
        return 1f;
    }

    /// <summary>You and whoever's in a DPS with you (your copy too, if it's in one with you).</summary>
    private List<nint> DpsSpeedGroup() {
        var group = new List<nint>();
        var me = SelfActor()?.Address ?? 0;
        if(me == 0) return group;
        foreach(var link in dpsNow) {
            // Local actors are added only for playback below, never to the shared speed or sequence group.
            if(link.Local != null) continue;
            var (from, on, _, _) = link;
            if(from != me && on != me) continue;
            if(!group.Contains(from)) group.Add(from);
            if(!group.Contains(on)) group.Add(on);
        }
        return group;
    }

    /// <summary>(Every frame, UI - after the sequence) the DPS played at the speed set; back as it was when it's over.</summary>
    private unsafe void UpdateDpsSpeed() {
        var group = config.Enabled ? DpsSpeedGroup() : new List<nint>();
        var localOnly = config.Enabled && group.Count == 0 && myDps.Exists(m => m.Local != null);
        if(!localOnly && speedBeforeLocalDps.HasValue) ResetLocalDpsSpeed();
        // (a DPS started or over: 100% again)
        if((group.Count > 0) != dpsSpeedInGroup) {
            dpsSpeedInGroup = group.Count > 0;
            if(MathF.Abs(config.DpsSpeed - 1f) > 0.005f) { config.DpsSpeed = 1f; Save(); }
            dpsSpeedSeen = 1f;
            foreach(var r in remotes.Values) r.DpsSpeedSeqSeen = r.DpsSpeedSeq;   // (their changes before this: not taken on)
        }
        if(localOnly && !speedBeforeLocalDps.HasValue) {
            speedBeforeLocalDps = config.DpsSpeed;
            config.DpsSpeed = 1f;
        }
        // (changed here - the slider, the heart's wheel: counted, sent)
        if(!localOnly && MathF.Abs(config.DpsSpeed - dpsSpeedSeen) > 0.0001f) { dpsSpeedSeq++; dpsSpeedSeen = config.DpsSpeed; }
        // (a pair in it with you changed it since: theirs taken on - shown here too)
        foreach(var actor in group)
            if(RemoteFor(actor) is { DpsSpeedSeq: >= 0 } r && r.DpsSpeedSeq != r.DpsSpeedSeqSeen) {
                r.DpsSpeedSeqSeen = r.DpsSpeedSeq;
                if(MathF.Abs(config.DpsSpeed - r.DpsSpeed) > 0.0001f) { config.DpsSpeed = r.DpsSpeed; dpsSpeedSeen = r.DpsSpeed; }
            }
        if(SequenceOn) return;   // (the sequence has the speed - it starts from this one)
        var speed = localOnly ? Math.Clamp(config.DpsSpeed, 0f, 2f) : group.Count > 0 ? DpsSpeedNow(group) : 1f;
        // With a real pair present the shared group retains control of the slider. Local actors follow it only here.
        Dictionary<nint, LocalDpsPartner>? locals = null;
        foreach(var link in dpsNow) {
            if(link.Local is not { } local || !LocalDpsReady(local)) continue;
            locals ??= new();
            if(localOnly && locals.TryAdd(local.Self, local)) group.Add(local.Self);
            if(locals.TryAdd(local.Actor.Address, local)) group.Add(local.Actor.Address);
        }
        var controls = new Dictionary<nint, nint>();   // control -> owner
        var live = new HashSet<nint>();
        foreach(var actor in group) {
            var lead = TimelineBase(actor, out _, out var leadLength);
            foreach(var pointer in AnimationControls(actor)) {
                live.Add(pointer);
                var c = (hkaDefaultAnimationControl*)pointer;
                if(lead != null && MathF.Abs(c->hkaAnimationControl.Binding.ptr->Animation.ptr->Duration - leadLength) < 0.05f) controls[pointer] = actor;
            }
        }
        // (the ones no longer playing - or the speed back to 100%: their own speed back)
        foreach(var pointer in new List<nint>(dpsSpeedOwn.Keys)) {
            var keep = controls.TryGetValue(pointer, out var actor) && MathF.Abs(speed - 1f) > 0.005f;
            if(localDpsControls.TryGetValue(pointer, out var saved)) {
                if(keep && saved.Actor == actor && locals != null && locals.TryGetValue(actor, out var current) &&
                   (current == saved.Partner || (actor == current.Self && actor == saved.Partner.Self && current.SelfEntity == saved.Partner.SelfEntity)) &&
                   (nint)((hkaDefaultAnimationControl*)pointer)->hkaAnimationControl.Binding.ptr->Animation.ptr == saved.Animation) continue;
                ReleaseLocalDpsControl(pointer);
            } else if(!keep) {
                if(live.Contains(pointer)) ((hkaDefaultAnimationControl*)pointer)->PlaybackSpeed = dpsSpeedOwn[pointer];
                dpsSpeedOwn.Remove(pointer);
            }
        }
        if(MathF.Abs(speed - 1f) <= 0.005f) return;
        foreach(var (pointer, actor) in controls) {
            var c = (hkaDefaultAnimationControl*)pointer;
            if(!dpsSpeedOwn.TryGetValue(pointer, out var own)) {
                if(locals != null && locals.ContainsKey(actor) && (!float.IsFinite(c->PlaybackSpeed) || c->PlaybackSpeed <= 0)) continue;
                own = float.IsFinite(c->PlaybackSpeed) && c->PlaybackSpeed > 0 ? c->PlaybackSpeed : 1f;
                dpsSpeedOwn[pointer] = own;
            }
            if(locals != null && locals.TryGetValue(actor, out var partner))
                localDpsControls[pointer] = (partner, actor, (nint)c->hkaAnimationControl.Binding.ptr->Animation.ptr, own * speed);
            c->PlaybackSpeed = own * speed;
        }
    }

    /// <summary>An animation's own speed - not ours on top of it (the sequence goes from this).</summary>
    private float DpsOwnSpeed(nint pointer, float now) => dpsSpeedOwn.TryGetValue(pointer, out var own) ? own : now;

    /// <summary>The speed the sequence builds from: the DPS's, as it's going now.</summary>
    private float SequenceBase() {
        var group = DpsSpeedGroup();
        return group.Count > 0 ? DpsSpeedNow(group) : 1f;
    }

    private string DpsSpeedState() {
        if(!config.DpsOn) return string.Empty;
        var shared = speedBeforeLocalDps ?? config.DpsSpeed;
        return (MathF.Abs(shared - 1f) <= 0.005f ? string.Empty : FormattableString.Invariant($",\"dsp\":{Math.Clamp(shared, 0f, 2f):0.##}")) +
            FormattableString.Invariant($",\"dsq\":{dpsSpeedSeq}");
    }

    private static void ReceiveDpsSpeed(RemotePlayer remote, JsonElement d) {
        remote.DpsSpeed = d.TryGetProperty("dsp", out var s) && s.TryGetSingle(out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 2f) : 1f;
        var seq = d.TryGetProperty("dsq", out var q) && q.TryGetInt32(out var n) ? n : -1;
        if(remote.DpsSpeedSeqSeen < 0 && seq >= 0 && remote.DpsSpeedSeq < 0) remote.DpsSpeedSeqSeen = seq;   // (first heard: not a change)
        remote.DpsSpeedSeq = seq;
    }
}
