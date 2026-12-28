using System;
using System.Collections.Generic;
using System.Globalization;
using OralSet = (bool Bob, float BobSpeed, float BobFrom, float BobTo, bool Lick, float LickSpeed, float LickLength, bool Tongue, float LickVolume);
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using GrabbySlappy;

// run.py inserts each revision's declarations and SendHands payload expression.
sealed class Fixture : IWire {
    private sealed class RemotePlayer {
        public string Uid = "peer";
        public nint Owner = 0;
// FIELDS
#if WIRE1464
        public int SquirtStarts = -1, MilkStarts = -1;
        public volatile int MilkByHand;
        public bool MilkDripping, PussyDripping;
        public FluidLook? Fluids;
        public (int Hole, Vector3 At, float Width)[] Puddles = Array.Empty<(int, Vector3, float)>();
        public readonly HashSet<string> HandDenies = new();
#endif
    }
    private readonly RemotePlayer peer = new() { Carry = { Said = false } };
    private int climaxSyncCount, climaxStartCount;
    private bool climaxStartInside, SelfLalafell;
    private int floodSentCount, holeDripCount;
    private int floodSentHole = 1, holeDripHole = 2;
    private bool floodSentExtreme = false, holeDripStringy = true;

    // No plugin, game objects, replay engine, IPC or downstream effects.
    private bool autoReplaying => false;
    private bool directReplaying => false;
    private long LinkEpoch => 7;
    private readonly HashSet<RemotePlayer> actionOrigins = new();
    private void NoteActionOrigins(RemotePlayer remote, bool sequence) { }
    private readonly List<(RemotePlayer Peer, int Serial, bool Inside)> observations = new();
    private void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside) => observations.Add((remote, started, inside));
#if EXPOSURE && WIRE1356
    public bool Fresh { get; private set; }
    private void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside, JsonElement packet, bool fresh) {
        if(packet.TryGetProperty("cl", out var row) && row[0].GetInt32() != started) throw new Exception("event packet mismatch");
        Fresh = fresh;
        ObserveRemoteClimax(remote, started, inside);
    }
#endif
    private void ReceiveFloodSync(RemotePlayer remote, JsonElement d) { }
    private void ReceiveHoleDrip(RemotePlayer remote, JsonElement d) { }
#if WIRE1356
    private string SoloSeqState() => string.Empty;
    private string ReceiverState() => string.Empty;
    private void ReceiveSoloSeq(RemotePlayer remote, JsonElement d) { }
    private void ReceiveReceiver(RemotePlayer remote, JsonElement d) { }
    private string RateState() => string.Empty;
    private OralSet OralMine() => OralSettingsOf(config);
#endif

    private sealed class Pair { public string Uid = ""; public bool HandsOk = false; }
    private sealed class Settings {
        public readonly List<Pair> SyncPairs = new();
        public bool DpsOn = true, CumDroplets = true;
        public DpsHole[] DpsHoles = [];
        public float DpsSpeed = 1, CumThickness = 1.5f, CumAmount = 2.25f, CumSpread = .75f;
        public float CumDistanceMin = .25f, CumDistanceMax = 1, CumRopeThickMin = .5f, CumRopeThickMax = 1;
        public Vector3 CumColor = new(.25f, .5f, .875f);
        public bool MouthOpens = true, ThroatOn = false, BjSucks = false, BjGags = false;
        public float MouthJaw = 20, ThroatStrength = 1, ThroatDepthFrom = .1f, ThroatDepthTo = .2f;
        public int BjSuckSound = 0, BjGagSound = 0;
        public float BjVolume = 1, BjGagVolume = 1, PussyStrength = 1, ButtholeStrength = 1;
        public bool PussyOpens = true, ButtholeOpens = true, PussyGapes = false, ButtholeGapes = true;
#if WIRE1356
        public bool CumSplats, TitsMirror;
        public float TitsMove = 1.25f, TitsBob = 2.5f, TitsDepth = -.025f;
        public float OralLickGap = 0f, OralRimGap = 0f;
#endif
#if WIRE1464
        public Vector3 SquirtSpot = Vector3.Zero, MilkSpot = Vector3.Zero;
        public bool SquirtSpotSet = false, MilkSpotSet = false;
        public float SquirtThickness = 1f, MilkThickness = 1f, SquirtAim = 0f, SquirtAimSide = 0f, MilkAim = 0f, MilkAimSide = 0f;
        public float SquirtPower = 1f, MilkPower = 1f;
#endif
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
    private static class CarryData { public static readonly int[] Poses = [0, 1]; public const int UpsideDown = 14; }
    private static (string Joint, Vector3 At) CarryNominal(int kind, int spot, bool near, float t) => ("joint", default);
    private static Vector3 SafeNormal(Vector3 v, Vector3 fallback) => v == default ? fallback : Vector3.Normalize(v);
    private static string MyIdent() => "mine";
    private static string IdentOf(nint actor) => "";
    private static bool CarryAccepted(string uid) => false;
    private static bool LewdOk(string uid) => true;
    private static bool ConsentSaid(RemotePlayer remote) => true;
    private static bool DragsMyTail(RemotePlayer remote, nint self, bool check) => false;
    private static bool TailDragAccepted(string uid) => false;
    private static object? CarryOf(nint actor) => null;

    // Empty synthetic roster. The native consent builder still emits live denials.
    private readonly Dictionary<string, DateTime> handsDenied = new(), handsUnticked = new();
    private readonly Dictionary<string, (bool Online, string Zone)> syncPeers = new();
    private string lastHere = "", syncUid = "mine";
    private static class Objects { public static Person? LocalPlayer => null; }
    private sealed class Person { public nint Address => 0; public (int RowId, string Name) CurrentWorld => (0, ""); }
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

    // Fixed adjacent inputs, with the complete native Jiggle, Dps, speed and style codecs.
    private sealed record MyDpsRow(string To, int Hole, bool Bottom) { public bool Anal { get; set; } }
    private readonly List<MyDpsRow> myDps = new();
    private readonly Dictionary<string, DateTime> dpsDenied = new();
    private readonly Dictionary<int, nint> dpsHeld = new();
    private static bool DpsTurnedAway(Dictionary<int, nint> held, RemotePlayer remote, int hole, bool bottom) => false;
    private static bool DpsAccepted(string uid) => false;
    private static bool DpsAcceptedFor(RemotePlayer remote, int hole, bool bottom) => false;
    private int dpsSpeedSeq;
    private static float[] JiggleSettings(Settings s) => [1, 2, 1, .5f];
    private static int[] JigglePartStyles(Settings s) => [0, 1, 2, 3];
    private static (float, float) BellyDepths(Settings s) => (.1f, .3f);
    private static OralSet OralSettingsOf(Settings s) => (false, 40, .1f, .5f, false, 50, .04f, false, 1);
    private static OralSet OralClamped(OralSet value) => value;
    private static float JiggleMostOf(int part) => part == 3 ? 10 : 3;
    private static readonly int[] JiggleStyles = new int[6], BjSuckNames = [0], BjGagNames = [0];
    private const float ThroatDeepest = .4f, BellyDeepest = .6f, BellyFillSent = .5f;
#if WIRE1356
    private readonly HashSet<string> cumGroup = new();
    private int climaxAimCount = -1;
    private Vector3 climaxAimSentAt = new(1.2341f, -2.125f, 3);
    private Vector3 climaxAimSentLocal = new(.12512f, -.25f, .5f);
    private uint climaxAimSentOn = 4294967295;
#endif
#if WIRE1464
    private const string page = "";
    private const string stamp = "";
    private readonly HashSet<string> handsUntickTaken = new();
    private readonly System.Diagnostics.Stopwatch clock = new();
    private string GrabTitsState() => string.Empty;
    private string MilkKeyState() => string.Empty;
    private void ReceiveGrabTits(RemotePlayer remote, JsonElement d) { }
    private static void ReceiveMilkKey(RemotePlayer remote, JsonElement d) { }
    private readonly Settings mainConfig = new();
    private int squirtSent = 0, milkSent = 0;
    private string puddleState = string.Empty;
    private readonly FluidRun squirtRun = new(), milkRun = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<(nint Who, bool Milk)> remoteFluidStarts = new();
    private const float CumPuddleMost = 4f;
    private sealed class FluidRun { public bool Steady = false; public double HandUntil = -100, FullUntil = -100; public int Sides = 3; }
    private sealed class FluidLook {
        public bool SquirtSet = false, MilkSet = false;
        public Vector3 SquirtSpot = Vector3.Zero, MilkSpot = Vector3.Zero;
        public float SquirtThick = 1f, MilkThick = 1f, SquirtAim = 0f, SquirtSide = 0f, MilkAim = 0f, MilkSide = 0f, SquirtPower = 1f, MilkPower = 1f;
    }
    private static string F2(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
#endif

// MEMBERS

    public string SendDps(Frame frame, float speed, int seq, bool active, string[] group) {
        (climaxSyncCount, climaxStartCount, climaxStartInside) = (frame.Cx, frame.Cl, frame.Inside);
        SelfLalafell = frame.Suppress;
        (floodSentCount, holeDripCount) = (0, 0);
        (config.DpsSpeed, dpsSpeedSeq) = (speed, seq);
        myDps.Clear();
#if WIRE1356
        climaxAimCount = active ? frame.Cl : frame.Cl - 1;
        cumGroup.Clear();
        cumGroup.UnionWith(group);
        config.CumSplats = config.TitsMirror = active;
        if(active && !frame.Suppress) myDps.Add(new("mine", 5, true));
#endif
        if(!frame.Suppress) myDps.Add(new("other", 4, false));
        var state = "{\"v\":1,\"h\":[]" + DpsState() + JiggleState() + DpsSpeedState() + ClimaxSyncState() + CumStyleState() + "}";
        return /* ENVELOPE */;
    }

    public DpsPacket ReadDps() {
        var links = string.Join(",", peer.Dps.Links.Select(l => $"{l.To}/{l.Hole}/{l.Bottom}"));
        var s = peer.CumStyle;
        var splats = false;
        (int, Vector3, uint, Vector3)? aim = null;
        (float, float, float, bool)? motion = null;
        string? group = null;
#if WIRE1356
        splats = s?.Splats == true;
        aim = peer.ClimaxAim;
        motion = peer.Tits;
        if(peer.CumGroup != null) group = string.Join(",", peer.CumGroup);
#endif
        return new(links, peer.DpsSpeed, peer.DpsSpeedSeq, peer.DpsSpeedSeqSeen, aim, group, motion,
            s == null ? null : new(s.Thickness, s.Amount, s.DistanceMin, s.DistanceMax, s.RopeMin, s.RopeMax,
                                    s.Droplets, s.Spread, s.Color, s.Solid, splats));
    }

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
        ReceiveJiggle(peer, d);
        ReceiveDpsSpeed(peer, d);
        ReceiveClimaxSync(peer, d);
        ReceiveCumStyle(peer, d);
        ReceivePenisSoft(peer, d);
#if WIRE1297
        ReceiveLips(peer, d);
#endif
        ReceiveDps(peer, d);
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
