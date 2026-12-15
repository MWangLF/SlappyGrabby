using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

// run.py inserts each revision's declarations and SendHands payload expression.
sealed class Fixture : IWire {
    private sealed class RemotePlayer {
        public string Uid = "peer";
        public nint Owner = 0;
// FIELDS
    }
    private readonly RemotePlayer peer = new() { Carry = { Said = false } };
    private int climaxSyncCount, climaxStartCount;
    private bool climaxStartInside, SelfLalafell;
    private int floodSentCount, holeDripCount;
    private int floodSentHole = 1, holeDripHole = 2;
    private bool floodSentExtreme = false, holeDripStringy = true;

    // No plugin, game objects, replay engine, IPC or downstream effects.
    private bool autoReplaying => false;
    private long LinkEpoch => 7;
    private readonly HashSet<RemotePlayer> actionOrigins = new();
    private void NoteActionOrigins(RemotePlayer remote, bool sequence) { }
    private readonly List<(RemotePlayer Peer, int Serial, bool Inside)> observations = new();
    private void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside) => observations.Add((remote, started, inside));
    private void ReceiveFloodSync(RemotePlayer remote, JsonElement d) { }
    private void ReceiveHoleDrip(RemotePlayer remote, JsonElement d) { }

    private sealed class Pair { public string Uid = ""; public bool HandsOk = false; }
    private sealed class Settings {
        public readonly List<Pair> SyncPairs = new();
        public bool BallPhysics = true, PenisPhysicsOn = true, PenisSoftens = true, BallsShrink = false;
        public float BallDroop = 50, BallDroopMost = 75, BallLower = 1, PenisSwingUp = 22, PenisSwingDown = 66;
#if WIRE1297
        public float PenisSwingSides = 48, PenisSoftOut = -1.25f, PenisSoftUp = 2.5f;
        public bool LipsOffsetSet;
        public Vector3 LipsOffset;
#endif
    }
    private readonly Settings config = new();
    private float penisSoftSent = 0.61f;
    private bool penisHeldSoft = true;
    private int penisHardCount = 8;

    // Only the pose inputs are synthetic. CarryState and ReceiveCarry own the wire layout.
    private sealed class CarryFit {
        public int Kind;
        public bool Near, Snapped;
        public Vector3 Nudge, Turn;
        public readonly string[] Joint = new string[4];
        public readonly Vector3[] At = new Vector3[4], Out = new Vector3[4];
    }
    private readonly List<(string To, int Kind, int Slot, CarryFit? Fit)> carries = new();
    private readonly Dictionary<string, RemotePlayer> remotes = new();
    private readonly Dictionary<string, DateTime> carryDenied = new();
    private static class CarryData { public static readonly int[] Poses = [0, 1]; }
    private static (string Joint, Vector3 At) CarryNominal(int kind, int spot, bool near, float t) => ("joint", default);
    private static Vector3 SafeNormal(Vector3 v, Vector3 fallback) => v == default ? fallback : Vector3.Normalize(v);
    private static string MyIdent() => "mine";
    private static string IdentOf(nint actor) => "";
    private static bool CarryAccepted(string uid) => false;
    private static object? CarryOf(nint actor) => null;

    // Empty synthetic roster. The native consent builder still emits live denials.
    private readonly Dictionary<string, DateTime> handsDenied = new(), handsUnticked = new();
    private readonly Dictionary<string, (bool Online, string Zone)> syncPeers = new();
    private string lastHere = "", syncUid = "mine";
    private static class Objects { public static Person? LocalPlayer => null; }
    private sealed class Person { public (int RowId, string Name) CurrentWorld => (0, ""); }
    private static class Client { public static int TerritoryType => 0; }
    private static class Log { public static void Warning(string message) { } }
    private bool holdHandsDown = false;
    private nint holdHandsWith = 0;
    private sealed class Mode { public bool On; }
    private readonly Mode holdHandsMode = new();
    private static bool IAcceptHands(string uid) => false;
    private static bool HandsWhitelisted(string uid) => false;
    private static bool HandsAgreed(RemotePlayer remote) => false;
    private static RemotePlayer? RemoteFor(nint actor) => null;
    private static void Save() => throw new InvalidOperationException("Unexpected save");
    private static void ReleaseHandsOn(nint actor) { }
    private static nint PairOfCopy(nint actor) => 0;
    private static string NameOf(nint actor) => "";
    private static void Say(string text) { }
    private double holdNudgeAt;
    private static nint HandPartner() => 0;
    private static int NudgeKind(nint partner, bool facing) => 0;
    private static Vector3 HoldNudge(int slot, int kind) => new((slot + 1) * 0.25f, 0, -(slot + 1) * 0.25f);

// MEMBERS

    public string Send(Frame frame, Profile profile = Profile.Minimal) {
        (climaxSyncCount, climaxStartCount, climaxStartInside) = (frame.Cx, frame.Cl, frame.Inside);
        SelfLalafell = frame.Suppress;
        (floodSentCount, holeDripCount) = frame.Neighbors ? (4, 5) : (0, 0);
        var state = "{\"v\":1,\"h\":[]";
        if (profile == Profile.Minimal) {
            state += ClimaxSyncState();
        } else {
            var active = profile == Profile.Both;
            var fit = new CarryFit { Kind = 1, Near = true, Nudge = new(0.125f, -0.5f, 1),
                                     Turn = active ? new(12.34f, -45, 200) : default };
            fit.At[0] = new(0.25f, 0, 0);
            fit.Out[0] = Vector3.UnitY;
            carries.Clear();
            carries.Add(("a", 0, 0, null));
            carries.Add(("b", 1, 2, fit));
            holdNudgeAt = profile == Profile.Denial ? 0 : 123.5;
            handsDenied.Clear();
            if (profile != Profile.Offsets) handsDenied.Add("mine", DateTime.MaxValue);
            state += CarryState() + HoldNudgeState() + HandConsentState() + ClimaxSyncState() + PenisSoftState();
#if WIRE1297
            config.LipsOffsetSet = profile != Profile.Denial;
            config.LipsOffset = profile == Profile.Offsets ? default : new(0.01234f, -0.025f, 0.03f);
            state += LipsState();
#endif
        }
        state += "}";
        return /* ENVELOPE */;
    }

    public Outcome Receive(JsonElement d) {
        observations.Clear();
        var initial = peer.ClimaxStarts < 0;
        ReceiveClimaxSync(peer, d);
        ReceivePenisSoft(peer, d);
#if WIRE1297
        ReceiveLips(peer, d);
#endif
        ReceiveCarry(peer, d);
        ReceiveHoldNudge(peer, d);
        ReceiveHandConsent(peer, d);
        var asked = climaxAsked.TryDequeue(out var asker);
        var started = remoteClimaxes.TryDequeue(out var item);
        if ((asked && asker != peer) || (started && item.Remote != peer))
            throw new Exception("Queued a different remote");
        if (!climaxAsked.IsEmpty || !remoteClimaxes.IsEmpty)
            throw new Exception("More than one queue entry per counter in one packet");
#if EXPOSURE
        if (started && (item.Serial != peer.ClimaxStarts || item.Epoch != LinkEpoch))
            throw new Exception("Wrong Exposure queue serial or epoch");
        var hasCl = d.TryGetProperty("cl", out var cl);
        if (observations.Count != (initial || hasCl ? 1 : 0) ||
            (observations.Count == 1 && observations[0] != (peer, peer.ClimaxStarts, hasCl && cl[1].GetInt32() == 1)))
            throw new Exception("Wrong Exposure observer baseline or packet");
#endif
        return new(peer.ClimaxCount, peer.ClimaxStarts, asked, started ? item.Inside : null);
    }

    public NativeState ReadNative(string context) {
        var rows = peer.Carry.Carries;
        if (rows.Count != 2 || rows[0] != ("a", 0, 0, null) || rows[1] is not ("b", 1, 2, { Near: true, Snapped: true } fit) ||
            fit.Nudge != new Vector3(0.125f, -0.5f, 1) || fit.At[0] != new Vector3(0.25f, 0, 0) || fit.Out[0] != Vector3.UnitY)
            throw new Exception($"{context}: cys lost a target, slot or fit");
        if (peer.PenisSoft != (true, false) || !peer.PenisHeldSoft || peer.PenisHardCount != 8 ||
            peer.PenisSoftNow != 0.6f || peer.PenisPhysicsOn != true || peer.Balls != (true, 0.5f, 75f, 0.01f) ||
            peer.PenisSwing is not { Up: 22, Down: 66, Loose: 1 } swing)
            throw new Exception($"{context}: incompatible pd prefix or adjacent fields");
        if (peer.HoldNudges is { } offsets ? peer.HoldNudgeAt != 123.5 || !offsets.SequenceEqual([0.25f,-0.25f,0.5f,-0.5f,0.75f,-0.75f])
                                         : peer.HoldNudgeAt != 0)
            throw new Exception($"{context}: bad hn values or timestamp");
#if WIRE1297
        return new(peer.DeniesMe, peer.HoldNudges != null, peer.LipsOffset, fit.Turn, (swing.Side, swing.Out, swing.Raise));
#else
        return new(peer.DeniesMe, peer.HoldNudges != null, null, fit.Turn, null);
#endif
    }
}
