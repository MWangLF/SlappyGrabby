using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace GrabbySlappy;

// DPS line-up: before a DPS starts, you're moved (SimpleHeels' temp offset and rotation) so the shaft's bone sits on the
// spot's - the pussy's, the butthole's, or the lips' middle. Both animations held at their first frame while it's
// measured, nothing of ours on the bones (no dangle, no DPS yet); then the DPS starts. Its end: the offset goes again.
public sealed partial class Plugin {
    private sealed class LineUpJob {
        public Vector2? ButtonOrigin;
        public nint Partner;
        public string Ident = string.Empty;
        public int Which;
        public bool Bottom;
        public double Started;
        public long ReadyFrame;
        public bool Zeroed;
        public Vector3 Auto;
        public float AutoRotation, Gain = 1f;
        public float? OffsetYaw, LastRotationError;
        public Vector3? LastDelta;
        public (float Command, float Error)? RotationSample;
        public (Vector3 Command, Vector3 Bone)? MoveSample;
        public (Vector3 Auto, float Rotation, float Error)? Best;
        public int Passes, SettleTries;
    }

    private LineUpJob? lineUp;
    private (nint Partner, int Which, bool Bottom)? linedUpFor;   // (the offset in place for this DPS - restored when it ends)
    private bool lineUpHeelsMissingSaid;
    // (what the render hook saw last: your bone and theirs, and which way each faces)
    private readonly object lineUpGate = new();
    private (long Frame, bool Ok, Vector3 From, Vector3 To, float MyYaw, float TheirYaw, float MyRotation) lineUpSeen;
    private readonly Dictionary<nint, float> lineUpFrozen = new();   // (animation controls held still: their speed before)
    private readonly HashSet<nint> lineUpFrozenActors = new();       // (whose they are - let go of once it's over)

    // (a DPS with you that's just kicked in: both your animations started over together, on your screen - theirs does the same)
    // (each DPS pair, when last seen: gone a moment - redrawn, a frame unresolved - isn't new when it's back)
    private readonly Dictionary<(nint From, nint On), double> dpsWereOn = new();
    // (each one in a DPS: their model, last seen - a new one is a redraw (Mare, Glamourer: on your screen only), their
    // animation started again with it; their chain started over together a moment later, once it's drawn)
    private readonly Dictionary<nint, (nint Draw, double Seen)> dpsDraws = new();
    private readonly Dictionary<nint, double> dpsRedrawSyncAt = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<(nint A, nint B)> animSyncs = new();

    private void ClearDpsWatch() {
        dpsNow = [];
        dpsWereOn.Clear();
        dpsDraws.Clear();
        dpsRedrawSyncAt.Clear();
        animSyncs.Clear();
    }

    // Every DPS chain on your screen kept in step: a chain started, someone new in it, or one come into view - all of it
    // (only that chain: any other going near it left as it is) started over together. A pair switching spot isn't new.
    private void WatchDpsStarts() {
        if(!WorldSteady()) return;
        var me = SelfActor()?.Address ?? 0;
        // (by the two of them, whichever spot)
        var now = new HashSet<(nint, nint)>();
        var fresh = new List<nint>();
        var alignOpen = false;
        var at = clock.Elapsed.TotalSeconds;
        foreach(var (from, on, which, _) in dpsNow) {
            if(!now.Add((from, on))) continue;
            var seen = dpsWereOn.TryGetValue((from, on), out var last) && at - last < 2;
            dpsWereOn[(from, on)] = at;
            if(seen) continue;
            fresh.Add(from);
            // (one with you begun - whoever started it: the align nudge out. Not for a hand: the arm reaches)
            alignOpen |= from != on && (from == me || on == me) && !DpsHand(which);
            // (theirs into your mouth, just started: your target dropped - your head stays as the animation has it)
            if(which == 2 && on == me && Objects.LocalPlayer?.Address == me) Targets.Target = null;
        }
        foreach(var gone in dpsWereOn.Where(e => at - e.Value >= 2).Select(e => e.Key).ToList()) dpsWereOn.Remove(gone);
        // (redrawn: their chain started over half a second on - the new model playing by then)
        // UpdateLineUp runs before UpdateDps. Either actor from the previous frame may already be gone.
        // Only read models from the current object table, once per actor even in a chain.
        if(now.Count > 0) {
            var actors = new HashSet<nint>();
            foreach(var (from, on) in now) { actors.Add(from); actors.Add(on); }
            foreach(var obj in Objects) {
                if(actors.Count == 0) break;
                var actor = obj.Address;
                if(!actors.Remove(actor)) continue;
                var draw = DrawOf(actor);
                if(draw == 0) continue;   // (mid redraw: the old one kept till the new one's there)
                if(dpsDraws.TryGetValue(actor, out var was) && was.Draw != draw && at - was.Seen < 2) {
                    dpsRedrawSyncAt[actor] = at + 0.5;
                    if(LoggingOn) Log.Warning($"[animsync] {NameOf(actor)} redrawn - their DPS chain started over in a moment");
                }
                dpsDraws[actor] = (draw, at);
            }
        }
        foreach(var actor in dpsRedrawSyncAt.Where(e => at >= e.Value).Select(e => e.Key).ToList()) {
            dpsRedrawSyncAt.Remove(actor);
            if(ObjectAlive(actor)) fresh.Add(actor);
        }
        foreach(var gone in dpsDraws.Where(e => at - e.Value.Seen >= 2).Select(e => e.Key).ToList()) dpsDraws.Remove(gone);
        if(alignOpen && config.AutoAlign && lineUp == null && !AnimHeld(me)) alignNudgeOpen = true;   // (another plugin places you: nothing to nudge)
        if(fresh.Count == 0 || lineUp != null || !config.AutoAlign) return;
        // (a chain the climax sequence is playing: left to it)
        var sequenced = SequenceOn ? new HashSet<nint>(TimelineGroup(SequenceLead())) : null;
        var synced = new HashSet<nint>();
        foreach(var start in fresh) {
            if(synced.Contains(start)) continue;
            var chain = DpsChainOf(start, withSelf: true);
            if(sequenced != null && chain.Exists(sequenced.Contains)) { synced.UnionWith(chain); continue; }
            // (a GPose pair another plugin put there - IPC: its timing is that plugin's, not started over here)
            var started = 0;
            foreach(var actor in chain) {
                if(!synced.Add(actor)) continue;
                if(dpsPoseByIpc.Any(k => k.Giver == actor || k.Receiver == actor) || TimedByIpc(actor)) continue;
                animSyncs.Enqueue((actor, 0));
                started++;
            }
            if(LoggingOn && started > 0) Log.Warning($"[animsync] a DPS chain of {chain.Count} started over together");
        }
    }

    /// <summary>Their model drawn now (0: none).</summary>
    private static unsafe nint DrawOf(nint actor) => actor == 0 ? 0 : (nint)((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)actor)->DrawObject;

    /// <summary>(/slappy sync) everyone in a DPS around you: their animations started over together - on your screen.</summary>
    internal void AnimSyncCommand() {
        var who = new HashSet<nint>();
        foreach(var (from, on, _, _) in dpsNow) { who.Add(from); who.Add(on); }
        if(who.Count == 0) { Say("[Slappy & Grabby] 你周围没有人在进行 DPS。"); return; }
        who.RemoveWhere(TimedByIpc);
        if(who.Count == 0) { Say("[Slappy & Grabby] 未同步：其他插件正在控制对方动画。"); return; }
        foreach(var actor in who) animSyncs.Enqueue((actor, 0));
        Say($"[Slappy & Grabby] 已同步：{who.Count} 人的 DPS 一起重新开始。");
    }

    /// <summary>Every animation on them back to its start (what's fading out left as it is).</summary>
    private unsafe void RestartAnimations(nint actor) {
        if(actor == 0 || !ObjectAlive(actor)) return;
        foreach(var pointer in AnimationControls(actor)) {
            var control = (hkaDefaultAnimationControl*)pointer;
            if(control->EaseStatus == hkaDefaultAnimationControl.EaseStatusEnum.EasingOut || control->PlaybackSpeed <= 0) continue;
            control->hkaAnimationControl.LocalTime = 0f;
        }
    }

    private const int LineUpSettleFrames = 3;
    private const float LineUpTolerance = 0.001f;
    // (the mouth: the lips' middle this far from the shaft's tip - in the giver's facing axes, as made in Blender)
    private static readonly Vector3 LineUpMouthOffset = new(-0.00447f, -0.01078f, -0.00143f);
    private static readonly string[] LineUpLips = { "j_f_ulip_01_l", "j_f_ulip_01_r", "j_f_dlip_01_l", "j_f_dlip_01_r" };

    private static string[] LineUpShaft(int which) => new[] { which == 2 ? "iv_ochinko_f" : "iv_ochinko_d" };
    private static string[] LineUpHole(int which) => which switch { 0 => new[] { "iv_omanko" }, 1 => new[] { "iv_koumon" }, DpsTits => new[] { "j_mune_l", "j_mune_r" }, _ => LineUpLips };

    internal bool LineUpBusy => lineUp != null;
    internal bool LineUpFor(nint actor) => lineUp is { } job && (actor == job.Partner || actor == (Objects.LocalPlayer?.Address ?? 0));

    private static string HeelsSet(Vector3 offset, float degrees) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"/heels temp set height {offset.Y:0.#####} forward {offset.Z:0.#####} left {offset.X:0.#####} rotate {degrees:0.###} silent");
    private const string HeelsReset = "/heels temp reset";

    private static bool Heels(string command) {
        try { return Commands.ProcessCommand(command); } catch(Exception) { return false; }
    }

    /// <summary>(A Give / Receive) lined up first - then the DPS. Without SimpleHeels: straight to the DPS.</summary>
    private void LineUpThenDps(nint who, string ident, int which, bool bottom, Vector2? button) {
        if(lineUp != null) CancelLineUp(false);
        // (auto align off - or already in a DPS with someone else, lined up for them: straight to it, the offset left as it is)
        var me = Objects.LocalPlayer?.Address ?? 0;
        var another = false;
        foreach(var (from, on, _, _) in dpsNow) if((from == me && on != who) || (on == me && from != who)) { another = true; break; }
        // (a hand: the arm reaches it - nothing to line up; the mouth, the breasts: the body goes to it itself - the head
        // leans in, you crouch to it - so neither's moved)
        // (another plugin's animation on either of you: placed by it - AnimSync.cs)
        if(!config.AutoAlign || another || DpsHand(which) || which == 2 || which == DpsTits || AnimHeld(me) || AnimHeld(who)) {
            if(which == 2 && bottom) Targets.Target = null;
            DpsBegin(who, ident, which, bottom, button);
            return;
        }
        // (it in your mouth: no target - a target turns the head to it, and the lips with it)
        if(which == 2 && bottom) Targets.Target = null;
        if(!ResetLineUpOffset(force: true)) {
            if(!lineUpHeelsMissingSaid) { lineUpHeelsMissingSaid = true; Say("[Slappy & Grabby] 没有安装或启用 SimpleHeels——DPS 将在未对齐的情况下开始。"); }
            DpsBegin(who, ident, which, bottom, button);
            return;
        }
        // (what would bend the shaft or the spot meanwhile: off - the DPS that'd be ended anyway)
        foreach(var old in myDps.ToArray())
            if((!bottom && !old.Bottom) || (bottom && old.Bottom && old.Hole == which) || old.Target == who) DpsStop(old, string.Empty);
        // (yours going in: hard at once - it's lined up by its hard shape)
        if(!bottom && me != 0) softSnapHard.Enqueue(SelfActor()?.Address ?? me);
        lineUp = new LineUpJob { ButtonOrigin = button, Partner = who, Ident = ident, Which = which, Bottom = bottom, Started = clock.Elapsed.TotalSeconds, ReadyFrame = renderFrame + LineUpSettleFrames };
        Say($"[Slappy & Grabby] 正在与 {NameOf(who)} 对齐……");
    }

    // Stop-all also calls this on disable/logout, when there may be no further UpdateLineUp.
    internal void CancelLineUp(bool say = true) {
        var busy = lineUp != null;
        lineUp = null;
        ResetLineUpOffset(force: busy);
        alignDpsSeenAt = double.MinValue;
        alignInDpsWas = false;
        alignNudgeOpen = false;
        if(busy && say) Say("[Slappy & Grabby] 已停止对齐。");
    }

    private bool ResetLineUpOffset(bool force = false) {
        var reset = force || linedUpFor != null || alignNudgeOwn || alignLeft != null;
        linedUpFor = null;
        alignBase = null;
        alignLeft = null;
        alignNudgeOwn = false;
        alignNudge = Vector3.Zero;
        alignNudgeTurn = 0f;
        return !reset || Heels(HeelsReset);
    }

    private (Vector3 Auto, float Rotation)? alignBase;
    private (Vector3 Auto, float Rotation)? alignLeft;   // (chained onto another DPS after the first ended: nudged on from here, still reset on full exit)
    internal Vector3 alignNudge;   // centimetres, in SimpleHeels' left/up/forward axes
    internal float alignNudgeTurn; // degrees
    internal bool alignNudgeOpen;
    private bool alignNudgeOwn;   // a temporary offset applied without an automatic line-up
    private bool alignInDpsWas;
    private double alignDpsSeenAt = double.MinValue;     // (a DPS with you last seen - yours, or one someone else started)
    private bool AlignInDps => myDps.Count > 0 || clock.Elapsed.TotalSeconds - alignDpsSeenAt < DpsGraceSeconds;   // (gone a moment isn't over)
    internal bool AlignNudgeReady => config.Enabled && config.DpsOn && !Client.IsGPosing && lineUp == null && (linedUpFor != null || AlignInDps) && !AnimHeld(Objects.LocalPlayer?.Address ?? 0);

    internal void AlignNudgeApply() {
        if(!AlignNudgeReady) return;
        alignInDpsWas = true; // The first edit can precede the next UpdateLineUp.
        var carried = alignBase ?? alignLeft;
        if(carried == null && alignNudge == Vector3.Zero && MathF.Abs(alignNudgeTurn) <= 0.001f) {
            if(alignNudgeOwn) ResetLineUpOffset();
            return;
        }
        var (offset, rotation) = carried ?? (Vector3.Zero, 0f);
        if(Heels(HeelsSet(offset + alignNudge / 100f, WrapDegrees(rotation + alignNudgeTurn))))
            alignNudgeOwn = carried == null;
    }

    private void WatchAlignNudge() {
        if(Client.IsGPosing) return;   // (left as it is, for after)
        var me = SelfActor()?.Address ?? 0;
        if(me != 0) foreach(var (from, on, _, _) in dpsNow) if(from == me || on == me) { alignDpsSeenAt = clock.Elapsed.TotalSeconds; break; }
        var inDps = AlignInDps || lineUp != null;
        if(!inDps && (alignInDpsWas || alignNudgeOwn || linedUpFor != null || alignLeft != null)) {
            ResetLineUpOffset();
            alignNudgeOpen = false;
        } else if(linedUpFor is { } done && !myDps.Any(m => m.Target == done.Partner && m.Hole == done.Which && m.Bottom == done.Bottom)) {
            // (another DPS with you is still going: keep the offset to nudge on from, still reset when all DPS end)
            alignLeft = alignBase is { } b ? (b.Auto + alignNudge / 100f, WrapDegrees(b.Rotation + alignNudgeTurn)) : null;
            linedUpFor = null;
            alignBase = null;
            alignNudgeOwn = false;
            alignNudge = Vector3.Zero;
            alignNudgeTurn = 0f;
        }
        alignInDpsWas = inDps;
    }

    /// <summary>(The render hook, before anything of ours) the two held at their first frame - and their bones read.</summary>
    private unsafe void LineUpRender() {
        while(animSyncs.TryDequeue(out var pair)) { RestartAnimations(pair.A); RestartAnimations(pair.B); }
        var job = lineUp;
        var me = Objects.LocalPlayer?.Address ?? 0;
        if(job == null || me == 0) { if(lineUpFrozen.Count > 0) LineUpRelease(); return; }
        LineUpHold(me);
        LineUpHold(job.Partner);
        if(!ObjectAlive(job.Partner)) { lock(lineUpGate) lineUpSeen = (renderFrame, false, default, default, 0, 0, 0); return; }
        var ok = BonesCenter(me, job.Bottom ? LineUpHole(job.Which) : LineUpShaft(job.Which), out var from, out var myYaw) &
                 BonesCenter(job.Partner, job.Bottom ? LineUpShaft(job.Which) : LineUpHole(job.Which), out var to, out var theirYaw);
        var rotation = ((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)me)->Rotation;
        lock(lineUpGate) lineUpSeen = (renderFrame, ok, from, to, myYaw, theirYaw, rotation);
    }

    /// <summary>Every animation on them held at its start.</summary>
    private unsafe void LineUpHold(nint actor) {
        if(actor == 0 || !ObjectAlive(actor)) return;
        lineUpFrozenActors.Add(actor);
        foreach(var pointer in AnimationControls(actor)) {
            var control = (hkaDefaultAnimationControl*)pointer;
            if(!lineUpFrozen.ContainsKey(pointer)) {
                if(!float.IsFinite(control->PlaybackSpeed)) continue;
                lineUpFrozen[pointer] = DpsOwnSpeed(pointer, control->PlaybackSpeed);
            }
            control->hkaAnimationControl.LocalTime = 0f;
            control->PlaybackSpeed = 0f;
        }
    }

    /// <summary>Let go: playing on from the start, together (only what's still the same animation, still held by us).</summary>
    private unsafe void LineUpRelease() {
        var live = new HashSet<nint>();
        foreach(var actor in lineUpFrozenActors) if(ObjectAlive(actor)) live.UnionWith(AnimationControls(actor, includeEasedOut: true));
        lineUpFrozenActors.Clear();
        foreach(var (pointer, speed) in lineUpFrozen) {
            if(!live.Contains(pointer)) continue;
            var control = (hkaDefaultAnimationControl*)pointer;
            if(control->PlaybackSpeed == 0f) control->PlaybackSpeed = speed;
        }
        lineUpFrozen.Clear();
    }

    private static unsafe List<nint> AnimationControls(nint actor, bool includeEasedOut = false) {
        var result = new List<nint>();
        if(actor == 0) return result;
        var draw = ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return result;
        var skeleton = ((CharacterBase*)draw)->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null || skeleton->PartialSkeletonCount > 64) return result;
        for(var p = 0; p < skeleton->PartialSkeletonCount; p++)
            for(var bank = 0; bank < 2; bank++) {
                var animated = skeleton->PartialSkeletons[p].GetHavokAnimatedSkeleton(bank);
                if(animated == null) continue;
                for(var i = 0; i < animated->AnimationControls.Length; i++) {
                    var c = animated->AnimationControls[i].Value;
                    if(c == null || c->hkaAnimationControl.Binding.ptr == null || c->hkaAnimationControl.Binding.ptr->Animation.ptr == null) continue;
                    if(!includeEasedOut && c->EaseStatus == hkaDefaultAnimationControl.EaseStatusEnum.EasedOut) continue;
                    if(!result.Contains((nint)c)) result.Add((nint)c);
                }
            }
        return result;
    }

    /// <summary>The middle of these bones (world) - as the game posed them - and which way the character faces.</summary>
    private static unsafe bool BonesCenter(nint actor, string[] names, out Vector3 center, out float yaw) {
        center = Vector3.Zero;
        yaw = 0;
        if(actor == 0) return false;
        var draw = ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return false;
        var skeleton = ((CharacterBase*)draw)->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null || skeleton->PartialSkeletonCount > 64) return false;
        var transform = skeleton->Transform;
        Quaternion rotation = transform.Rotation;
        var forward = Vector3.Transform(Vector3.UnitZ, rotation);
        yaw = MathF.Atan2(forward.X, forward.Z);
        if(!float.IsFinite(yaw)) return false;
        foreach(var name in names) {
            var found = false;
            for(var p = 0; p < skeleton->PartialSkeletonCount && !found; p++) {
                var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
                if(pose == null || pose->Skeleton == null || pose->Skeleton->Bones.Length > 4096) continue;
                var bones = pose->Skeleton->Bones;
                for(var i = 0; i < bones.Length; i++) {
                    if(bones[i].Name.String != name) continue;
                    if(i >= pose->ModelPose.Length) return false;
                    var t = pose->ModelPose[i].Translation;
                    center += (Vector3)transform.Position + Vector3.Transform(new Vector3(t.X, t.Y, t.Z) * (Vector3)transform.Scale, rotation);
                    found = true;
                    break;
                }
            }
            if(!found) return false;
        }
        center /= names.Length;
        return names.Length > 0 && float.IsFinite(center.X) && float.IsFinite(center.Y) && float.IsFinite(center.Z);
    }

    /// <summary>(Every frame) the line-up, a step on: turned to face as they do, then moved till the bones meet.</summary>
    private void UpdateLineUp() {
        // (the DPS it was for: over - the offset goes)
        if(!config.DpsOn && (lineUp != null || linedUpFor != null || alignNudgeOwn || alignLeft != null)) CancelLineUp(false);
        WatchAlignNudge();
        WatchDpsStarts();
        if(lineUp is not { } job) return;
        var me = Objects.LocalPlayer;
        if(Client.IsGPosing || NoFollowHere) { CancelLineUp(false); return; }
        if(me == null || !ObjectAlive(job.Partner)) { Fail("对方不在了。"); return; }
        if(clock.Elapsed.TotalSeconds - job.Started > 20) { Fail("花的时间太长了。"); return; }
        (long Frame, bool Ok, Vector3 From, Vector3 To, float MyYaw, float TheirYaw, float MyRotation) seen;
        lock(lineUpGate) seen = lineUpSeen;
        if(seen.Frame < job.ReadyFrame) return;
        if(!seen.Ok) { Fail(job.Bottom ? $"{NameOf(job.Partner)} 的身体没有柱体骨骼——或者你的没有{DpsNames[job.Which]}骨骼。" : $"你的身体没有柱体骨骼——或者 {NameOf(job.Partner)} 的没有{DpsNames[job.Which]}骨骼。"); return; }
        if(!job.Zeroed) { job.Zeroed = true; job.ReadyFrame = seen.Frame + LineUpSettleFrames; return; }
        // (a measured body: the spot's side moved as far as its own is off the usual one - MeasuredBody.cs HoleAt, MeasuredRests)
        if(job.Bottom) seen.From += LineUpShift(me.Address, job.Which);
        else seen.To += LineUpShift(job.Partner, job.Which);

        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, seen.TheirYaw);
        var target = job.Which == DpsTits ? (job.Bottom ? seen.To + Vector3.Transform(TitsData.LineUpOffset, turn) : seen.To - Vector3.Transform(TitsData.LineUpOffset, turn))
            : job.Which != 2 ? seen.To
            : job.Bottom ? seen.To + Vector3.Transform(LineUpMouthOffset, turn)    // (your lips: by their tip)
            : seen.To - Vector3.Transform(LineUpMouthOffset, turn);               // (your tip: by their lips)
        var rotationError = AngleDelta(seen.TheirYaw, seen.MyYaw) * 180f / MathF.PI;
        if((target - seen.From).Length() > 4f) { Fail("两人离得太远——靠近一些。"); return; }
        // (two readings in a row that agree: it's stopped changing)
        var settle = target - seen.From;
        if(job.LastDelta is not { } lastDelta || Vector3.Distance(lastDelta, settle) > 0.0005f || job.LastRotationError is not { } lastRot || MathF.Abs(lastRot - rotationError) > 0.05f) {
            job.LastDelta = settle;
            job.LastRotationError = rotationError;
            if(++job.SettleTries <= 15) { job.ReadyFrame = seen.Frame + LineUpSettleFrames; return; }
        }
        job.LastDelta = null;
        job.LastRotationError = null;
        job.SettleTries = 0;
        if(++job.Passes > 10) {
            if(job.Best is { } best && best.Error < 0.05f) { job.Auto = best.Auto; job.AutoRotation = best.Rotation; Finish(job); }
            else Fail("有一方一直在动。");
            return;
        }
        // (turned first - turning moves every bone; how much a turn really turns, learned)
        if(job.RotationSample is { } sample && MathF.Abs(job.AutoRotation - sample.Command) > 0.05f) {
            var gain = (sample.Error - rotationError) / (job.AutoRotation - sample.Command);
            if(float.IsFinite(gain) && MathF.Abs(gain) > 0.2f && MathF.Abs(gain) < 5f) job.Gain = gain;
        }
        if(MathF.Abs(rotationError) > 0.1f) {
            job.RotationSample = (job.AutoRotation, rotationError);
            job.AutoRotation = WrapDegrees(job.AutoRotation + rotationError / job.Gain);
            job.MoveSample = null;
            Send(job, seen.Frame);
            return;
        }
        // (which way SimpleHeels' forward / left really go: from how far the last move moved the bone)
        if(job.MoveSample is { } move) {
            var moved = seen.From - move.Bone;
            if(new Vector2(moved.X, moved.Z).Length() > 0.005f && new Vector2(move.Command.X, move.Command.Z).Length() > 0.005f)
                job.OffsetYaw = MathF.Atan2(moved.X, moved.Z) - MathF.Atan2(move.Command.X, move.Command.Z);
        }
        var yaw = job.OffsetYaw ?? seen.MyRotation;
        var delta = Vector3.Transform(target - seen.From, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -yaw));
        if(job.Best is not { } bestSoFar || delta.Length() < bestSoFar.Error) job.Best = (job.Auto, job.AutoRotation, delta.Length());
        if(delta.Length() > LineUpTolerance) {
            job.MoveSample = (delta, seen.From);
            job.Auto += delta;
            Send(job, seen.Frame);
            return;
        }
        Finish(job);

        void Send(LineUpJob j, long frame) {
            if(!Heels(HeelsSet(j.Auto, j.AutoRotation))) { Fail("SimpleHeels 没有生效。"); return; }
            j.ReadyFrame = frame + LineUpSettleFrames;
        }
        void Fail(string why) {
            var failed = lineUp;
            lineUp = null;
            Heels(HeelsReset);
            Say($"[Slappy & Grabby] 无法为你对齐：{why}DPS 将按当前状态开始。");
            if(failed != null && ObjectAlive(failed.Partner) && !Client.IsGPosing && !NoFollowHere && config.DpsOn) DpsBegin(failed.Partner, failed.Ident, failed.Which, failed.Bottom, failed.ButtonOrigin);
        }
        void Finish(LineUpJob j) {
            lineUp = null;
            alignLeft = null;
            Heels(HeelsSet(j.Auto, j.AutoRotation));
            linedUpFor = (j.Partner, j.Which, j.Bottom);
            alignBase = (j.Auto, j.AutoRotation);
            alignNudge = Vector3.Zero;
            alignNudgeTurn = 0f;
            alignNudgeOpen = true;
            if(LoggingOn) Log.Debug($"[lineup] done: offset {j.Auto} rotate {j.AutoRotation:0.00} in {j.Passes} passes");
            DpsBegin(j.Partner, j.Ident, j.Which, j.Bottom, j.ButtonOrigin);
        }
    }

    /// <summary>How far (world) the bend's way into a pussy / butthole is from where it'd be on a body not measured: its spot
    /// left as it comes put on the measured opening (HoleAt). None for the other spots, a spot moved, or not measured.
    /// <paramref name="given"/>: that spot's, instead of the one it has.</summary>
    private Vector3 LineUpHoleShift(nint actor, int which, DpsHole? given = null) {
        if(!config.MeasuredSpots || which is not (0 or 1)) return Vector3.Zero;
        var hole = given ?? DpsHoleFor(actor, which);
        return LineUpTurned(actor, which, HoleAt(actor, which, hole) - hole.At);
    }

    /// <summary>The same for a mouth and breasts too: how far (world) the measured ones are from where the bones they're lined up
    /// by have them.</summary>
    private Vector3 LineUpShift(nint actor, int which) => which switch {
        0 or 1 => LineUpHoleShift(actor, which),
        2 => LineUpTurned(actor, which, MeasuredAsk(actor)?.Rests?.LipsBy ?? Vector3.Zero),
        DpsTits => LineUpTurned(actor, which, MeasuredAsk(actor)?.Rests?.BreastsBy ?? Vector3.Zero),
        _ => Vector3.Zero,
    };

    /// <summary>A way in the space of a spot's bone, as that bone's turned now (world) - none over 10 cm.</summary>
    private unsafe Vector3 LineUpTurned(nint actor, int which, Vector3 moved) {
        if(moved.LengthSquared() < 1e-8f) return Vector3.Zero;
        var pose = Pose(actor, out _);
        if(pose == null || !Read(pose, BoneIndex(HandBody(actor), pose, DpsBone(which)), out _, out var boneTurn) || !Root(actor, out _, out var rootTurn, out var rootScale)) return Vector3.Zero;
        var shift = Vector3.Transform(Vector3.Transform(moved, boneTurn) * rootScale, rootTurn);
        return float.IsFinite(shift.X + shift.Y + shift.Z) && shift.Length() < 0.1f ? shift : Vector3.Zero;
    }

    private static float AngleDelta(float a, float b) {
        var delta = (a - b) % MathF.Tau;
        if(delta > MathF.PI) delta -= MathF.Tau;
        if(delta < -MathF.PI) delta += MathF.Tau;
        return delta;
    }

    private static float WrapDegrees(float degrees) {
        var wrapped = (degrees + 180f) % 360f;
        if(wrapped < 0) wrapped += 360f;
        return wrapped - 180f;
    }
}
