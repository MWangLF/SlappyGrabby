using System;
using System.Collections.Generic;
using System.Numerics;
using SlappyProps;

namespace GrabbySlappy;

// A ball in a hand, on a finger, on its way to the floor and back; a dart in the fingertips: the hand's side of it. How the arm goes: RpBalls.cs.
public sealed partial class Plugin {
    // ---- the hand

    /// <summary>The palm against a ball, the fingers spread round it as far as they go.</summary>
    private static RpGripped RpBallHand(in RpHow how, RpHandForm hand, float radius) {
        var shape = new float[84]; const float skin = RpHandForm.Skin;
        // (its middle: straight out from the palm, a little nearer the fingers)
        var knuckles = (hand.Root[1] + hand.Root[2] + hand.Root[3] + hand.Root[4]) / 4;
        var on = new Vector3(knuckles.X * .72f, knuckles.Y + .13f, knuckles.Z * .6f + hand.Root[1].Z * .12f);
        var at = on + Vector3.UnitY * radius;
        var round = radius + skin * .92f;
        for(var f = 1; f < 5; f++) {
            var swing = f switch { 1 => 11f, 2 => 3f, 3 => -5f, _ => -15f };
            // (each part bent till its end's on it - the ball's skin under the finger's)
            Span<float> bend = stackalloc float[3]; var from = hand.Root[f]; var before = -6f;
            for(var k = 0; k < 3; k++) {
                float best = before, least = float.MaxValue;
                for(var a = before - (k == 0 ? 8 : 2); a < before + 62; a += 1.5f) { var end = from + RpWay(a, swing) * hand.Part[f, k]; var off = MathF.Abs(Vector3.Distance(end, at) - round) + .0006f * MathF.Abs(a - before); if(off < least) (least, best) = (off, a); }
                bend[k] = best; from += RpWay(best, swing) * hand.Part[f, k]; before = best;
            }
            RpSetFinger(shape, hand, f, bend[0], bend[1], bend[2], swing);
        }
        // the thumb: out to its own side, its pad on it
        var way = Vector3.Normalize(new Vector3(.42f, 0, 1)); (Vector3 First, Vector3 Second, float Off) thumb = default; var near = float.MaxValue; Vector3 pads = Vector3.UnitY;
        for(var lift = -.75f; lift < .3f; lift += .05f) for(var out_ = .1f; out_ < 1.1f; out_ += .1f) {
            var d = Vector3.Normalize(new Vector3(out_, 0, 1) * MathF.Cos(lift) + Vector3.UnitY * MathF.Sin(lift)); var spot = at + d * (radius + skin); var got = RpThumbTo(hand, spot, -d); var cost = got.Off * 4 + MathF.Abs(out_ - .45f) * .1f;
            if(cost < near) (near, thumb, pads) = (cost, got, -d);
        }
        RpSetThumb(shape, hand, thumb.First, thumb.Second, pads);
        return new RpGripped(how, shape, at, Vector3.UnitX, Vector3.UnitZ);
    }

    /// <summary>One finger up, the ball on the end of it. The others in the palm, the thumb over them.</summary>
    private static RpGripped RpBallTip(in RpHow how, RpHandForm hand, float radius) {
        var shape = new float[84];
        RpSetFinger(shape, hand, 1, 3, 8, 10, 1);
        for(var f = 2; f < 5; f++) RpSetFinger(shape, hand, f, 66 + 5 * f, 150 + 4 * f, 190 + 4 * f, -2);
        var tip = RpFingerAt(hand, 1, 3, 8, 10, 1, 3); var last = RpFingerAt(hand, 1, 3, 8, 10, 1, 2); var up = Vector3.Normalize(tip - last);
        var knee = RpFingerAt(hand, 2, 76, 158, 198, -2, 1); var thumb = RpThumbTo(hand, knee + new Vector3(.02f, .16f, .02f), -Vector3.UnitY);
        RpSetThumb(shape, hand, thumb.First, thumb.Second, -Vector3.UnitY);
        return new RpGripped(how, shape, tip + up * (radius + .055f), up, RpAcross(up, Vector3.UnitZ, Vector3.UnitY));
    }

    // ---- off the hand: to the floor and up again, up in the air and down again; round and round on a finger

    internal sealed class BallAir { public Vector3 From; public bool Up; public Quaternion Rolls = Quaternion.Identity; public float Floor; public int Hits; public bool Down; public double At; public (Vector3 At, Quaternion Turn) Root; public int Seen; public Vector3 Goes; }
    /// <summary>Where it's really seen: not always where the hand has it.</summary>
    private void RpBallOff(RpItem item, ref Vector3 at, ref Quaternion turn, float dt, float? floor) {
        var p = item.P; var air = item.Air ??= new BallAir(); var r = p.Rig.Ball.Length > 0 ? p.Rig.Ball[0] * p.Size : .1f;
        if(p.Side == null) { item.Air = null; return; }
        // (where it left the hand goes along with whoever's it is: walking, running, turning, it's under their hand all the way down, not where that was)
        if(Root((nint)p.Owner, out var stands, out var faces, out _)) {
            var known = air.Seen != 0 && renderFrame - air.Seen <= 2; var goes = known && dt > 1e-4f ? ((stands - air.Root.At) with { Y = 0 }) / dt : Vector3.Zero; if(goes.Length() > 14) goes = Vector3.Zero;
            air.Goes = known ? Vector3.Lerp(air.Goes, goes, 1 - MathF.Exp(-dt * 7)) : Vector3.Zero;
            if(air.Up && known) (air.From, _) = PropOver.Along(air.From, Quaternion.Identity, air.Root, (stands, faces));
            (air.Root, air.Seen) = ((stands, faces), renderFrame);
        }
        if(p.AirAt <= 0) {
            air.Up = false; air.Down = false;
            // (on a finger: round, and never quite still)
            if(p.Pose == 2 && !p.Busy && p.Wind <= 0) {
                var t = (float)(RpClock % 1000); air.Rolls = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 8.6f * dt) * air.Rolls);
                turn = Quaternion.CreateFromYawPitchRoll(0, .035f * MathF.Sin(t * 2.1f), .035f * MathF.Cos(t * 1.7f)) * air.Rolls; at += new Vector3(MathF.Sin(t * 1.7f), 0, MathF.Cos(t * 2.1f)) * (.006f * p.Size); return;
            }
            turn = Quaternion.Normalize(turn * air.Rolls); return;
        }
        if(!air.Up) { air.Up = true; air.Down = false; air.From = item.Shown ? item.DrawnAt : at; air.Floor = floor ?? at.Y - 1; }
        // (up a slope, down steps: the floor that's there by now)
        else if(floor is { } now && MathF.Abs(now - air.Floor) < .7f) air.Floor += (now - air.Floor) * (1 - MathF.Exp(-dt * 14));
        const float g = 9.81f; float all = MathF.Max(p.AirFor, .05f), t_ = p.AirAt * all; Vector3 on;
        if(p.AirDown) {
            var half = all / 2; bool first = t_ < half; float high = MathF.Max((first ? air.From.Y : at.Y) - air.Floor - r, .02f), v = high / half - g * half / 2, s = first ? t_ : all - t_;
            on = Vector3.Lerp(air.From, at, p.AirAt) with { Y = air.Floor + r + MathF.Max(0, high - v * s - g * s * s / 2) };
            if(!first && !air.Down) { air.Down = true; air.Hits++; RpBallKnocks(item, on - Vector3.UnitY * r, MathF.Abs(v) + g * half); }
        } else { var v = (at.Y - air.From.Y) / all + g * all / 2; on = Vector3.Lerp(air.From, at, p.AirAt) with { Y = air.From.Y + v * t_ - g * t_ * t_ / 2 }; }
        // (pushed on ahead a little, on the move)
        var ahead = air.Goes * .055f; if(ahead.Length() > .28f) ahead *= .28f / ahead.Length(); on += ahead * (4 * p.AirAt * (1 - p.AirAt) * (p.AirDown ? 1 : .4f));
        var back = Root((nint)p.Owner, out _, out var facing, out _) ? Vector3.Transform(Vector3.UnitX, facing) : Vector3.UnitX;
        air.Rolls = Quaternion.Normalize(air.Rolls * Quaternion.CreateFromAxisAngle(Vector3.Transform(back, Quaternion.Conjugate(turn)), (p.AirDown ? -5f : 7f) * dt));
        at = on; turn = Quaternion.Normalize(turn * air.Rolls);
    }
    partial void RpBallKnocks(RpItem item, Vector3 at, float speed);

    /// <summary>A ball at the hip: as far out as that is, clothes and all.</summary>
    private float RpBallClear(Prop p, RpArm arm) {
        if(!rpRooms.TryGetValue((nint)p.Owner, out var room)) return 0;
        float wide = 0, y = arm.MidShoulder.Y - .62f * arm.Length;
        for(int i = Math.Max(0, BodyRoom.Bin(y + .10f)), to = Math.Min(BodyRoom.Bins - 1, BodyRoom.Bin(y - .10f)); i <= to; i++) wide = MathF.Max(wide, (p.Side == Hand.Left ? room.Right : room.Left)[i]);
        return wide <= 0 ? 0 : Math.Clamp((wide - .168f) / arm.Length, -.06f, .24f);
    }

    // ---- what they're called, their colours

    internal static readonly string[] RpBallPoses = { "夹在腰侧", "托在手中", "指尖转球" }, RpDartPoses = { "准备投掷", "垂在身侧" }, RpHoopPoses = { "标准高度", "中等高度", "低矮高度" }, RpBoardPoses = { "落地支架", "挂在墙上" };
    private static readonly string[] RpBallTips = { "夹在腋下、靠在腰侧。", "托在张开的手掌上。", "用单根手指旋转球。" }, RpDartTips = { "举在眼侧准备瞄准。", "自然垂在身侧。" }, RpHoopTips = { "3.05 米，标准篮筐高度。", "2.43 米。", "1.80 米，适合拉拉菲尔与扣篮。" }, RpBoardTips = { "立在你放置的位置。", "滑动贴近墙面即可自动挂上。" };
    internal static readonly string[] RpBallDyes = { "球体", "线条", "文字", "其他球片" }, RpVolleyDyes = { "球体", "条纹", "副条纹", "文字" }, RpDartDyes = { "镖身", "镖杆", "镖翼", "花纹" }, RpHoopDyes = { "篮板", "线条", "立柱", "篮圈" }, RpBoardDyes = { "深色区", "浅色区", "红色区", "绿色区" };
    internal static readonly (string Name, string Dyes)[] RpBasketSets = {
        ("经典", "c4602a191210191210c4602a"), ("街头", "c4602af1efe7f1efe71b1c1f"), ("粉色", "ef7fa8fbeef3fbeef3f7b7cd"), ("丁香紫", "9b7fd12a2140f4eefcc3b1ea"), ("暗夜", "1b1c22d9a441d9a4411b1c22"), ("薄荷", "7fd1b9f7fffb1f4a40bfe9dc"), ("红白", "b3122af1efe7f1efe7f1efe7"), ("天蓝", "3f8fd6f1efe7f1efe7a9d3f5"),
    };
    internal static readonly (string Name, string Dyes)[] RpVolleySets = {
        ("沙滩", "f1efe72f6fb3f0bd3a22324f"), ("纯白", "f4f3eff4f3eff4f3ef8b8f96"), ("粉色", "fbeef3f0719ff7b7cd8c2f55"), ("丁香紫", "f4eefc9b7fd1cdbbe84a3680"), ("日落", "f6e3c5e2571ef0bd3a5a2416"), ("薄荷", "f7fffb3f9e84bfe9dc1f4a40"), ("暗夜", "1d1e222f3a5cd9a441e9edf1"),
    };
    internal static readonly (string Name, string Dyes)[] RpDartSets = {
        ("红色", "aeb3bb1b1c20b8242ef2e6cf"), ("黑金", "d9a4411b1c201b1c20d9a441"), ("粉色", "d5d8def0719ff7b7cdffffff"), ("蓝色", "aeb3bb1b1c202f6fb3f1efe7"), ("绿色", "aeb3bb1b1c201f7a46f1efe7"), ("丁香紫", "d5d8de4a3680a98be0ffffff"),
    };
    internal static readonly (string Name, string Dyes)[] RpHoopSets = {
        ("红色", "f1f1eec22b3024262ce2571e"), ("黑色", "1b1c1ff1f1ee17181ac22b30"), ("蓝色", "f1f1ee2f6fb324262ce2571e"), ("粉色", "fbeef3f0719ff1f1eef0719f"), ("木纹", "b98a56f1efe73b2c22e2571e"), ("丁香紫", "f4eefc7f5fc02a21407f5fc0"),
    };
    internal static readonly (string Name, string Dyes)[] RpBoardSets = {
        ("经典", "1c1d1fe8dcbdb3242c1f7a46"), ("蓝红", "1c1d1fe8dcbdb3242c2f6fb3"), ("粉色", "2b1a22fbe3ecf0719fa98be0"), ("金色", "17181ae8dcbdd9a4418a5a32"),
    };
    /// <summary>A ball's, a dart's, a hoop's words. Null: nothing of theirs.</summary>
    internal static (string[] Poses, string[] Tips, string[] Dyes, (string Name, string Dyes)[] Sets)? RpPlayWords(string type) => type switch {
        "rp_basketball" => (RpBallPoses, RpBallTips, RpBallDyes, RpBasketSets), "rp_volleyball" => (RpBallPoses, RpBallTips, RpVolleyDyes, RpVolleySets), "rp_dart" => (RpDartPoses, RpDartTips, RpDartDyes, RpDartSets),
        "rp_hoop" => (RpHoopPoses, RpHoopTips, RpHoopDyes, RpHoopSets), "rp_dartboard" => (RpBoardPoses, RpBoardTips, RpBoardDyes, RpBoardSets), _ => null,
    };
}
