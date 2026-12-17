using System;
using System.Collections.Generic;
using System.Text.Json;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace GrabbySlappy;

// The DPS window's Speed (0 to 400%): how fast you and whoever's in a DPS with you play it - the animation each of you
// plays (only the one that is the DPS: the face's and ears' own little ones left be), the two kept in step. Shared:
// your partner's plugin plays it at your speed too, unless they've set one of their own. The climax sequence starts
// from it - already going fast, it comes on fast.
public sealed partial class Plugin {
    private readonly Dictionary<nint, float> dpsSpeedOwn = new();   // (each animation's own speed, before ours)
    private readonly Dictionary<nint, nint> dpsSpeedWhose = new();  // (whose animation each is - to put it back once the DPS is over)
    // (the speed's one for the whole group: whoever changes it last, everyone in it goes by - and sees it. Each change
    // counted and sent; a pair's newer change taken on as yours. Back to 100% as a DPS starts and ends)
    private int dpsSpeedSeq;
    private float dpsSpeedSeen = 1f;
    private bool dpsSpeedInGroup;

    /// <summary>The speed the DPS goes at now: yours - or, left at 100%, a partner's who set one.</summary>
    private float DpsSpeedNow(List<nint> group) {
        var mine = Math.Clamp(config.DpsSpeed, 0f, 4f);
        if(MathF.Abs(mine - 1f) > 0.005f || Client.IsGPosing) return mine;   // (GPose: the slider's, for every DPS posed there)
        // (a pair's changes are taken on as yours - so yours it is: their old one, not caught up yet, isn't. An older
        // plugin's, that doesn't count its changes - or an actor of yours set to its own: theirs, left at 100% here)
        foreach(var actor in group)
            if(StyleFor(actor) is { } remote && (remote.DpsSpeedSeq < 0 || RemoteFor(actor) == null) && MathF.Abs(remote.DpsSpeed - 1f) > 0.005f) return remote.DpsSpeed;
        return 1f;
    }

    /// <summary>You and whoever's in a DPS with you (your copy too, if it's in one with you).</summary>
    private List<nint> DpsSpeedGroup() {
        var group = new List<nint>();
        var me = SelfActor()?.Address ?? 0;
        if(me == 0) return group;
        if(Client.IsGPosing) {   // (GPose: every DPS posed there - yours or not)
            foreach(var (from, on, _, _) in dpsNow) {
                if(!group.Contains(from)) group.Add(from);
                if(!group.Contains(on)) group.Add(on);
            }
            return group;
        }
        return DpsChainOf(me, withSelf: false);
    }

    /// <summary>Everyone in a DPS chain with this one - in them, them in, and on through whoever those are in or have in
    /// them (two in one, one of them in a third: all three). Empty: in none.</summary>
    private List<nint> DpsChainOf(nint who, bool withSelf) {
        var group = new List<nint>();
        if(who == 0) return group;
        var queue = new Queue<nint>();
        queue.Enqueue(who);
        var seen = new HashSet<nint> { who };
        while(queue.Count > 0) {
            var at = queue.Dequeue();
            foreach(var (from, on, _, _) in dpsNow) {
                var other = from == at ? on : on == at ? from : 0;
                if(other == 0 || !seen.Add(other)) continue;
                queue.Enqueue(other);
            }
        }
        if(seen.Count == 1 && !withSelf) return group;
        group.Add(who);
        foreach(var a in seen) if(a != who) group.Add(a);
        return group;
    }

    /// <summary>(Every frame, UI - after the sequence) the DPS played at the speed set; back as it was when it's over.</summary>
    private unsafe void UpdateDpsSpeed() {
        var group = config.Enabled ? DpsSpeedGroup() : new List<nint>();
        // (a DPS started or over: 100% again)
        if((group.Count > 0) != dpsSpeedInGroup) {
            dpsSpeedInGroup = group.Count > 0;
            if(MathF.Abs(config.DpsSpeed - 1f) > 0.005f) { config.DpsSpeed = 1f; Save(); }
            dpsSpeedSeen = 1f;
            foreach(var r in remotes.Values) r.DpsSpeedSeqSeen = r.DpsSpeedSeq;   // (their changes before this: not taken on)
        }
        // (changed here - the slider, the heart's wheel: counted, sent)
        if(MathF.Abs(config.DpsSpeed - dpsSpeedSeen) > 0.0001f) { dpsSpeedSeq++; dpsSpeedSeen = config.DpsSpeed; }
        // (a pair in it with you changed it since: theirs taken on - shown here too)
        foreach(var actor in group)
            if(RemoteFor(actor) is { DpsSpeedSeq: >= 0 } r && r.DpsSpeedSeq != r.DpsSpeedSeqSeen) {
                r.DpsSpeedSeqSeen = r.DpsSpeedSeq;
                if(MathF.Abs(config.DpsSpeed - r.DpsSpeed) > 0.0001f) { config.DpsSpeed = r.DpsSpeed; dpsSpeedSeen = r.DpsSpeed; }
            }
        // each DPS chain on your screen at its speed: yours - and, near you, others' (pairs': the speed they're going at,
        // as they see it). One the sequence has: left to it
        var wanted = new Dictionary<nint, float>();
        var live = new Dictionary<nint, nint>();
        var done = new HashSet<nint>();
        var sequenced = SequenceOn ? new HashSet<nint>(TimelineGroup(SequenceLead())) : null;
        void Chain(List<nint> chain, float speed) {
            var inSequence = sequenced != null && chain.Exists(sequenced.Contains);
            foreach(var actor in chain) {
                done.Add(actor);
                var controls = AnimationControls(actor);
                foreach(var pointer in controls) live[pointer] = actor;
                if(inSequence || TimelineBase(actor, out _, out var leadLength) == null) continue;
                foreach(var pointer in controls) {
                    var c = (hkaDefaultAnimationControl*)pointer;
                    if(MathF.Abs(c->hkaAnimationControl.Binding.ptr->Animation.ptr->Duration - leadLength) < 0.05f) wanted[pointer] = speed;
                }
            }
        }
        if(group.Count > 0) Chain(group, DpsSpeedNow(group));
        if(config.Enabled && !Client.IsGPosing)
            foreach(var (from, _, _, _) in dpsNow) {
                if(done.Contains(from)) continue;
                var chain = DpsChainOf(from, withSelf: true);
                Chain(chain, ChainSpeed(chain));
            }
        RestoreDpsSpeeds(live, wanted, sequenced != null);
        foreach(var (pointer, speed) in wanted) {
            if(MathF.Abs(speed - 1f) <= 0.005f) continue;
            var c = (hkaDefaultAnimationControl*)pointer;
            if(!dpsSpeedOwn.TryGetValue(pointer, out var own)) {
                own = float.IsFinite(c->PlaybackSpeed) && c->PlaybackSpeed > 0 ? c->PlaybackSpeed : 1f;
                dpsSpeedOwn[pointer] = own;
                dpsSpeedWhose[pointer] = live[pointer];
            }
            c->PlaybackSpeed = own * speed;
        }
    }

    // A control may outlive its DPS or its address may already belong to another actor.
    private unsafe void RestoreDpsSpeeds(Dictionary<nint, nint>? live = null, Dictionary<nint, float>? wanted = null, bool sequenced = false) {
        if(dpsSpeedOwn.Count == 0) return;
        foreach(var pointer in new List<nint>(dpsSpeedOwn.Keys)) {
            var owner = dpsSpeedWhose[pointer];
            var sameOwner = live != null && live.TryGetValue(pointer, out var current)
                ? current == owner : ObjectAlive(owner) && AnimationControls(owner).Contains(pointer);
            if(sameOwner) {
                if(wanted != null && wanted.TryGetValue(pointer, out var keep) && MathF.Abs(keep - 1f) > 0.005f) continue;
                if(sequenced && seqSpeeds.ContainsKey(pointer)) continue;
                ((hkaDefaultAnimationControl*)pointer)->PlaybackSpeed = dpsSpeedOwn[pointer];
            }
            dpsSpeedOwn.Remove(pointer);
            dpsSpeedWhose.Remove(pointer);
        }
    }

    private void StopDpsSpeed() {
        if(WorldSteady()) RestoreDpsSpeeds();
        dpsSpeedOwn.Clear();
        dpsSpeedWhose.Clear();
    }

    /// <summary>A DPS chain near you that you're not in: the speed a pair in it goes at.</summary>
    private float WatchedSpeed(nint who) => ChainSpeed(DpsChainOf(who, withSelf: true));

    /// <summary>A chain you're not in: the speed whoever in it changed it last set - the one changing it (the others take
    /// theirs on only once it's reached them, and send it on: their old one till then). None changed since you came
    /// near: whichever's not at 100%.</summary>
    private float ChainSpeed(List<nint> chain) {
        RemotePlayer? newest = null;
        var anyOff = 1f;
        foreach(var actor in chain) {
            if(RemoteFor(actor) is not { } r) continue;
            if(r.DpsSpeedChangedAt > 0 && (newest == null || r.DpsSpeedChangedAt > newest.DpsSpeedChangedAt)) newest = r;
            if(anyOff == 1f && MathF.Abs(r.DpsSpeed - 1f) > 0.005f) anyOff = r.DpsSpeed;
        }
        return newest?.DpsSpeed ?? anyOff;
    }

    /// <summary>An animation's own speed - not ours on top of it (the sequence goes from this).</summary>
    private float DpsOwnSpeed(nint pointer, float now) => dpsSpeedOwn.TryGetValue(pointer, out var own) ? own : now;

    /// <summary>The speed the sequence builds from: the DPS's, as it's going now.</summary>
    private float SequenceBase() {
        var group = DpsSpeedGroup();
        return group.Count > 0 ? DpsSpeedNow(group) : 1f;
    }

    // (100% sent too: left out, a pair watching took the other one's old speed for it - it's what they're going at)
    private string DpsSpeedState() => !config.DpsOn ? string.Empty :
        FormattableString.Invariant($",\"dsp\":{Math.Clamp(config.DpsSpeed, 0f, 4f):0.##},\"dsq\":{dpsSpeedSeq}");

    private static void ReceiveDpsSpeed(RemotePlayer remote, JsonElement d) {
        remote.DpsSpeed = d.TryGetProperty("dsp", out var s) && s.TryGetSingle(out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 4f) : 1f;
        var seq = d.TryGetProperty("dsq", out var q) && q.TryGetInt32(out var n) ? n : -1;
        if(remote.DpsSpeedSeqSeen < 0 && seq >= 0 && remote.DpsSpeedSeq < 0) remote.DpsSpeedSeqSeen = seq;   // (first heard: not a change)
        if(remote.DpsSpeedSeq >= 0 && seq >= 0 && seq != remote.DpsSpeedSeq) remote.DpsSpeedChangedAt = Environment.TickCount64;   // (changed by them: when)
        remote.DpsSpeedSeq = seq;
    }
}
