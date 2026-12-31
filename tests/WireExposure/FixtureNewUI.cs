global using static GrabbySlappy.JsonNumbers;
#pragma warning disable 0649
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using GrabbySlappy;
using OralSet = (bool Bob, float BobSpeed, float BobFrom, float BobTo, bool Lick, float LickSpeed, float LickLength, bool Tongue, float LickVolume);

// Extracted modular 0.2.13+ NewUI wire codec fixture implementing IWire.
sealed class NewUI : IWire {
    private const string LeashSkinClassic = "classic";
    internal sealed class TipSettings;
    internal sealed class JetLook {
        public bool SquirtSet, MilkSet;
        public Vector3 SquirtSpot, MilkSpot;
        public float SquirtThick = 1f, MilkThick = 1f, SquirtAim, SquirtSide, MilkAim, MilkSide, SquirtPower = 1f, MilkPower = 1f;
    }
    private sealed class FluidRun { public bool Steady; public double HandUntil = -100, FullUntil = -100; public int Sides = 3; }

    internal sealed class RemotePlayer {
        public string Uid = "peer";
        public nint Owner = 0;
        public readonly CarrySide Carry = new();
        public readonly DpsSide Dps = new();
// REMOTE_SIDES
    }
    private readonly RemotePlayer peer = new() { Carry = { Said = false } };

    // Shared wire inputs manipulated by Send / SendDps
    private int climaxSyncCount, climaxStartCount;
    private bool climaxStartInside;
    private static bool SelfLalafell;
    private int floodSentCount, holeDripCount;
    private int floodSentHole = 1, holeDripHole = 2;
    private bool floodSentExtreme = false, holeDripStringy = true;
    private readonly Settings config = new();
    private Settings mainConfig => config;
    private float penisSoftSent = 0.61f;
    private bool penisHeldSoft = true;
    private int penisHardCount = 8;
    private int seq;
    private int climaxAimCount = -1;
    private Vector3 climaxAimSentAt = new(1.2341f, -2.125f, 3);
    private Vector3 climaxAimSentLocal = new(.12512f, -.25f, .5f);
    private uint climaxAimSentOn = 4294967295;
    private readonly HashSet<string> added = new();
    private readonly List<(string To, int Kind, int Slot, CarryFit? Fit)> carries = new();
    private readonly Dictionary<string, RemotePlayer> remotes = new();
    private readonly Dictionary<string, DateTime> handsDenied = new(), handsUnticked = new();
    private double holdNudgeAt;
    private readonly List<(string To, int Hole, bool Bottom, bool Anal)> dpsRows = new();
    private int squirtSent, milkSent;
    private readonly Dictionary<int, (FluidRun? Squirt, FluidRun? Milk)> fluidRuns = new();
    private readonly ConcurrentQueue<(nint Who, bool Milk)> remoteFluidStarts = new();
    private readonly System.Diagnostics.Stopwatch clock = new();
    private static readonly string page = "", with = "";
    private static string packet = "";
    private static string F(float v) => JsonNumbers.F(v);
    private static float? Finite(JsonElement v) => JsonNumbers.Finite(v);
    private static Vector3? Vec(JsonElement a, int at, int length) => JsonNumbers.Vec(a, at, length);

    // Observer & exposure harness
    public bool Fresh { get; private set; }
    private readonly List<(RemotePlayer Peer, int Serial, bool Inside)> observations = new();
    private sealed class LinkStub(NewUI owner) {
        public bool IsReplaying => false;
        public long Epoch => 7;
        public void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside, JsonElement packet, bool fresh) {
            if(packet.TryGetProperty("cl", out var row) && row[0].GetInt32() != started) throw new Exception("event packet mismatch");
            owner.Fresh = fresh;
            owner.observations.Add((remote, started, inside));
        }
    }
    private readonly LinkStub Link;

    // Lightweight adapters so extracted modular methods compile unchanged inside NewUI
    private NewUI flood => this;
    private NewUI drips => this;
    private NewUI jets => this;
    private NewUI cumAim => this;
    private NewUI cumGroup => this;
    private NewUI others => this;
    private NewUI milkKey => this;
    private NewUI bellies => this;
    private NewUI consents => this;
    private NewUI pairs => this;
    private NewUI dps => this;
    private NewUI holds => this;
    private NewUI roster => this;
    private NewUI people => this;
    private NewUI Pairs => this;
    private NewUI puddles => this;

    private string PuddleState => string.Empty;
    private string GrabTitsState() => string.Empty;
    private string MilkKeyState() => string.Empty;
    private void ReceiveFloodSync(RemotePlayer remote, JsonElement d) { }
    private void ReceiveHoleDrip(RemotePlayer remote, JsonElement d) { }
    private static class MilkKey { public static void ReceiveMilkKey(RemotePlayer remote, JsonElement d) { } }
    private static class CumAim { public static void ReceiveCumAim(RemotePlayer remote, JsonElement d) => NewUI.ReceiveCumAim(remote, d); }
    private static class CumGroup { public static void Receive(RemotePlayer remote, JsonElement d) => NewUI.Receive(remote, d); }
    private string SoloSeqState() => string.Empty;
    private string ReceiverState() => string.Empty;
    private void ReceiveSoloSeq(RemotePlayer remote, JsonElement d) { }
    private void ReceiveReceiver(RemotePlayer remote, JsonElement d) { }

    internal sealed class Pair { public string Uid = ""; public bool HandsOk = false; }
    internal sealed class Settings {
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
        public bool CumSplats, TitsMirror;
        public float TitsMove = 1.25f, TitsBob = 2.5f, TitsDepth = -.025f;
        public float OralLickGap = 0f, OralRimGap = 0f;
        public Vector3 SquirtSpot = Vector3.Zero, MilkSpot = Vector3.Zero;
        public bool SquirtSpotSet = false, MilkSpotSet = false;
        public float SquirtThickness = 1f, MilkThickness = 1f, SquirtAim = 0f, SquirtAimSide = 0f, MilkAim = 0f, MilkAimSide = 0f;
        public float SquirtPower = 1f, MilkPower = 1f;
        public bool BallPhysics = true, PenisPhysicsOn = true, PenisSoftens = true, BallsShrink = false;
        public float BallDroop = 50, BallDroopMost = 75, BallLower = 1, PenisSwingUp = 22, PenisSwingDown = 66;
        public float PenisSwingSides = 48, PenisSoftOut = -1.25f, PenisSoftUp = 2.5f;
        public bool LipsOffsetSet;
        public Vector3 LipsOffset;
    }

    private sealed class CarryData { public static readonly int[] Poses = [0, 1]; public const int UpsideDown = 14; }
    private static (string Joint, Vector3 At) CarryNominal(int kind, int spot, bool near, float t) => ("joint", default);
    private static Vector3 SafeNormal(Vector3 v, Vector3 fallback) => v == default ? fallback : Vector3.Normalize(v);
    private static class Presence { public static string MyIdent() => "mine"; }
    private string IdentOf(nint actor) => "";
    private bool CarryAccepted(string uid) => false;
    private bool TailDragAccepted(string uid) => false;
    private bool CarryToldNo(string uid, DateTime now) => false;
    private bool LewdOk(string uid) => true;
    private static bool DragsMyTail(RemotePlayer remote, nint self, bool check) => false;
    private static object? CarryOf(nint actor) => null;

    private IEnumerable<RemotePlayer> All => remotes.Values;
    private readonly Dictionary<string, (bool Online, string Zone)> Peers = new();
    private string Uid => "mine";
    private bool saidHere() => false;
    private bool IAcceptHands(string uid) => false;
    private bool HandsWhitelisted(string uid) => false;
    private bool ConsentSaid(RemotePlayer remote, int without) => true;
    private bool HandsAgreed(RemotePlayer remote) => false;
    private RemotePlayer? For(nint actor) => null;
    private nint RealOf(nint actor) => actor;
    private string NameOf(nint actor) => "";
    private static void Say(string text) { }
    private static string APair(string uid) => uid;
    private static class Log { public static void Event(string tag, string message) { } }
    private static class Objects { public static Person? LocalPlayer => null; }
    private sealed class Person { public nint Address => 0; public (int RowId, string Name) CurrentWorld => (0, ""); }
    private static class Client { public static int TerritoryType => 0; }
    private sealed class HoldHandsKeyStub {
        public bool Down;
        public nint With;
        public void LetGoOf(nint actor) { }
        public bool Stop(nint actor) => false;
    }
    private readonly HoldHandsKeyStub holdHandsKey = new();
    private nint HandPartner() => 0;
    private int NudgeKind(nint partner, bool facing) => 0;
    private Vector3 HoldNudge(int slot, int kind) => new((slot + 1) * 0.25f, 0, -(slot + 1) * 0.25f);

    private int FirstSent => dpsRows.Count > 0 ? 0 : -1;
    private int Count => dpsRows.Count;
    private (string To, int Hole, bool Bottom, bool Anal) RequestAt(int i) => dpsRows[i];
    private bool TurnedAway(RemotePlayer remote, int hole, bool bottom) => false;
    private bool DpsToldNo(string uid) => false;
    private bool DpsAcceptedFor(RemotePlayer remote, int hole, bool bottom) => false;

    private static float[] JiggleSettings(Settings s) => [1, 2, 1, .5f];
    private static int[] JigglePartStyles(Settings s) => [0, 1, 2, 3];
    private static (float, float) BellyDepths(Settings s) => (.1f, .3f);
    private OralSet oralMine(Settings s) => (false, 40, .1f, .5f, false, 50, .04f, false, 1);
    private static class Oral { public static OralSet Clamped(OralSet value) => value; }
    private float BellyFillSent(Settings s) => .5f;
    private static float JiggleMostOf(int part) => part == 3 ? 10 : 3;
    private const int JiggleStyleCount = 6;
    private static readonly int[] BjSuckNames = [0], BjGagNames = [0];
    private const float ThroatDeepest = .4f, BellyDeepest = .6f;

    public NewUI() { Link = new(this); }

// MEMBERS

    private static string Envelope(string stateText) {
        packet = stateText;
        string? outJson = null;
        bool send(string s) { outJson = s; return true; }
        /* ENVELOPE */;
        return outJson!;
    }

    private void AppendLiquidEvents(StringBuilder sb) {
        if(SelfLalafell) return;
        if(floodSentCount > 0) sb.Append(FloodSyncState(true, floodSentCount, -1));
        if(holeDripCount > 0) sb.Append(HoleDripState());
    }

    public string SendDps(Frame frame, float speed, int seqNum, bool active, string[] group) {
        (climaxSyncCount, climaxStartCount, climaxStartInside) = (frame.Cx, frame.Cl, frame.Inside);
        SelfLalafell = frame.Suppress;
        (floodSentCount, holeDripCount) = (0, 0);
        (config.DpsSpeed, seq) = (speed, seqNum);
        dpsRows.Clear();
        climaxAimCount = active ? frame.Cl : frame.Cl - 1;
        added.Clear();
        added.UnionWith(group);
        config.CumSplats = config.TitsMirror = active;
        if(active && !frame.Suppress) dpsRows.Add(("mine", 5, true, false));
        if(!frame.Suppress) dpsRows.Add(("other", 4, false, false));
        var sb = new StringBuilder("{\"v\":1,\"h\":[]");
        DpsStateWrite(sb, config);
        JiggleState(sb, config);
        sb.Append(DpsSpeedState(config));
        ClimaxSyncState(sb);
        CumStyleStateWrite(sb, config);
        sb.Append('}');
        return Envelope(sb.ToString());
    }

    public DpsPacket ReadDps() {
        var links = string.Join(",", peer.Dps.Links.Select(l => $"{l.To}/{l.Hole}/{l.Bottom}"));
        var s = peer.Climax.CumStyle;
        var splats = s?.Splats == true;
        var aim = peer.Climax.ClimaxAim;
        var motion = peer.Breasts.Tits;
        string? group = peer.Climax.CumGroup != null ? string.Join(",", peer.Climax.CumGroup) : null;
        return new(links, peer.Speed.DpsSpeed, peer.Speed.DpsSpeedSeq, peer.Speed.DpsSpeedSeqSeen, aim, group, motion,
            s == null ? null : new(s.Thickness, s.Amount, s.DistanceMin, s.DistanceMax, s.RopeMin, s.RopeMax,
                                    s.Droplets, s.Spread, s.Color, s.Solid, splats));
    }

    public string Send(Frame frame, Profile profile = Profile.Minimal) {
        (climaxSyncCount, climaxStartCount, climaxStartInside) = (frame.Cx, frame.Cl, frame.Inside);
        SelfLalafell = frame.Suppress;
        (floodSentCount, holeDripCount) = frame.Neighbors ? (4, 5) : (0, 0);
        var sb = new StringBuilder("{\"v\":1,\"h\":[]");
        if(profile == Profile.Minimal) {
            AppendLiquidEvents(sb);
            ClimaxSyncState(sb);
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
            if(profile != Profile.Offsets) handsDenied.Add("mine", DateTime.MaxValue);
            sb.Append(CarryState()).Append(HoldNudgeState());
            HandConsentStateWrite(sb, 0);
            AppendLiquidEvents(sb);
            ClimaxSyncState(sb);
            PenisSoftState(sb, config);
            config.LipsOffsetSet = profile != Profile.Denial;
            config.LipsOffset = profile == Profile.Offsets ? default : new(0.01234f, -0.025f, 0.03f);
            sb.Append(LipsState(config));
        }
        sb.Append('}');
        return Envelope(sb.ToString());
    }

    public Outcome Receive(JsonElement d) {
        observations.Clear();
        var initial = peer.Climax.ClimaxStarts < 0;
        ReceiveJiggle(peer, d);
        DpsSpeedReceive(peer, d);
        ReceiveClimaxSync(peer, d);
        CumStyleReceive(peer, d);
        ReceivePenisSoft(peer, d);
        ReceiveLips(peer, d);
        DpsReceive(peer, d);
        ReceiveCarry(peer, d);
        ReceiveHoldNudge(peer, d);
        HandConsentReceive(peer, d);
        var asked = climaxAsked.TryDequeue(out var asker);
        var started = remoteClimaxes.TryDequeue(out var item);
        if((asked && asker.Remote != peer) || (started && item.Remote != peer))
            throw new Exception("Queued a different remote");
        if(!climaxAsked.IsEmpty || !remoteClimaxes.IsEmpty)
            throw new Exception("More than one queue entry per counter in one packet");
        if(started && (item.Serial != peer.Climax.ClimaxStarts || item.Epoch != Link.Epoch))
            throw new Exception("Wrong Exposure queue serial or epoch");
        var hasCl = d.TryGetProperty("cl", out var cl);
        if(observations.Count != (initial || hasCl ? 1 : 0) ||
            (observations.Count == 1 && observations[0] != (peer, peer.Climax.ClimaxStarts, hasCl && cl[1].GetInt32() == 1)))
            throw new Exception("Wrong Exposure observer baseline or packet");
        return new(peer.Climax.ClimaxCount, peer.Climax.ClimaxStarts, asked, started ? item.Inside : null);
    }

    public NativeState ReadNative(string context) {
        var rows = peer.Carry.Carries;
        if(rows.Count != 2 || rows[0] != ("a", 0, 0, null) || rows[1] is not ("b", 1, 2, { Near: true, Snapped: true } fit) ||
            fit.Nudge != new Vector3(0.125f, -0.5f, 1) || fit.At[0] != new Vector3(0.25f, 0, 0) || fit.Out[0] != Vector3.UnitY)
            throw new Exception($"{context}: cys lost a target, slot or fit");
        if(peer.Soft.PenisSoft != (true, false) || !peer.Soft.PenisHeldSoft || peer.Soft.PenisHardCount != 8 ||
            peer.Soft.PenisSoftNow != 0.6f || peer.Soft.PenisPhysicsOn != true || peer.Soft.Balls != (true, 0.5f, 75f, 0.01f) ||
            peer.Soft.PenisSwing is not { Up: 22, Down: 66, Loose: 1 } swing)
            throw new Exception($"{context}: incompatible pd prefix or adjacent fields");
        if(peer.Holding.HoldNudges is { } offsets ? peer.Holding.HoldNudgeAt != 123.5 || !offsets.SequenceEqual([0.25f,-0.25f,0.5f,-0.5f,0.75f,-0.75f])
                                         : peer.Holding.HoldNudgeAt != 0)
            throw new Exception($"{context}: bad hn values or timestamp");
        return new(peer.Consent.DeniesMe, peer.Holding.HoldNudges != null, peer.Kiss.LipsOffset, fit.Turn, (swing.Side, swing.Out, swing.Raise));
    }
}
