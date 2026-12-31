using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

internal sealed class DpsHole;
internal enum ObjectKind { Pc }
internal enum ConditionFlag { InCombat }
internal readonly record struct KeptAnchor(bool Known, Vector3 Rest, Vector3 Normal, bool OwnSkin, int Model, int[]? WornThen, bool Sent = false);
internal sealed class OwnPoint { public int Read => 0; public Vector3 RestNormal { get; set; } }
internal sealed class KeptBlob { public bool Pool; public Vector3 Centre, Stretch, Where; public Quaternion Turn; public string Look = string.Empty; public nint Shooter; public FloorFade Fade; public double Updated; }
internal static class DpsLink {
    internal const int Tits = 5, LeftHand = 3, RightHand = 4;
    internal static bool Hand(int which) => which is LeftHand or RightHand;
}

internal static class ByAddress {
    internal static ConcurrentDictionary<nint, T> Shared<T>() => new();
    internal static ConcurrentDictionary<(nint Actor, int Hole), T> Shared<TKey, T>(Func<(nint Actor, int Hole), nint> key) => new();
    internal static void MakeRoom<T>(ConcurrentDictionary<nint, T> map, int limit, nint keep = 0) { }
}

internal static class Spare {
    internal readonly struct Scope : IDisposable { public void Dispose() { } }
    internal static Scope List<T>(out List<T> list) { list = new(); return default; }
    internal static Scope Set<T>(out HashSet<T> set) { set = new(); return default; }
    internal static Scope Array<T>(int count, out T[] arr) { arr = new T[count]; return default; }
    internal static nint[] Same(nint[] was, List<nint> now) => now.ToArray();
}

// Companion partial for ExposureSkin.cs + extracted CorruptionLink methods.
internal sealed partial class CorruptionLink {
    private readonly Plugin p;
    internal CorruptionLink(Plugin plugin) => p = plugin;

    internal CorruptionEvents Events => linkEvents;
    internal void SetFrame(long epoch, nint me, Dictionary<nint, LinkPeer> players) => linkFrame = new(epoch, me, players);

    private Plugin.SimClock Environment => p.clock;
    private Plugin.Config mainConfig => p.mainConfig;
    private bool isBlocked() => p.blocked != null;
    private bool WorldSteady() => p.WorldSteady();
    private Plugin.ClientStub Client => p.Client;
    private Dictionary<ConditionFlag, bool> Conditions => p.Conditions;
    private bool InDuty => p.InDuty;
    private bool InCutscene => p.InCutscene;
    private Plugin.TestToyStub testToy => p.testToy;
    private Plugin.TestCopyStub copyForTests => p.copyForTests;
    private Plugin.SceneObjects Objects => p.Objects;
    private Plugin.SequenceStub sequence => p.sequence;
    private bool LiveSequenceAt(nint actor) => p.LiveSequenceAt(actor);
    private bool DrawIsHuman(nint actor) => p.DrawIsHuman(actor);
    private bool SelfLalafell => p.SelfLalafell;
    private Plugin.SkinCloud? Skin(nint actor) => p.Skin(actor);
}

// No game assemblies. Actor numbers are keys in this fixture only. The only pointer
// used by the extracted collision methods points to a stack local owned by Main.
public sealed partial class Plugin {
    internal const int Me = 1, Sender = 2, Other = 3;
    private const int DpsTits = DpsLink.Tits;
    private const float CumGroupWithin = Within;
    private static bool DpsHand(int which) => DpsLink.Hand(which);
    private static readonly Vector3 Origin = Vector3.UnitY;
    private Vector3 tipAt = Origin;
    private readonly Random climaxRandom = new(71), pullRandom = new(92);

    internal sealed class SimClock {
        internal long TickCount64 = 10000;
        internal TimeSpan Elapsed => TimeSpan.FromMilliseconds(TickCount64);
    }
    internal readonly SimClock clock = new();
    private SimClock Environment => clock;

    private void Frame(int ms = 10) {
        clock.TickCount64 += ms;
        UpdateTitsCome();
        PoseClimaxShafts();
        ApplyClimax();
    }

    internal sealed record Actor(nint Address, uint EntityId) {
        internal ObjectKind ObjectKind => ObjectKind.Pc;
        internal int ObjectIndex => 0;
    }
    internal readonly Dictionary<ConditionFlag, bool> Conditions = new() { [ConditionFlag.InCombat] = false };
    internal sealed class SceneObjects : List<Actor> {
        internal Actor LocalPlayer => this[0];
    }
    internal readonly SceneObjects Objects = new() { new(Me, 101), new(Sender, 102), new(Other, 103) };
    private Actor? SelfActor() => Objects.LocalPlayer;

    internal sealed class ClientStub {
        public bool IsGPosing, IsPvP;
        public ushort TerritoryType = 1;
    }
    internal readonly ClientStub Client = new();

    internal sealed class Config {
        public bool Enabled = true, InDuty = false, CorruptionExposure = true, CumOn = true, DynamicFilling = false;
        public float CumDistance = 1, CumThickness = 1;
        public int StatFilled;
    }
    internal readonly Config mainConfig = new();
    private Config config => mainConfig;
    private Config mine => mainConfig;

    internal string? blocked => null;
    internal bool SelfLalafell => false;
    internal bool InDuty => false;
    internal bool InCutscene => false;
    private bool dpsPropOn => false;
    internal sealed class TestToyStub(Plugin p) { public bool On => p.dpsPropOn; }
    internal readonly TestToyStub testToy;
    internal sealed class TestCopyStub(Plugin p) {
        public nint Address => p.testClone;
        public bool Is(nint actor) => actor != 0 && actor == p.testClone;
    }
    internal readonly TestCopyStub copyForTests;
    internal sealed class SequenceStub { public bool SequenceOn => false; public nint WatchedLead => 0; }
    internal readonly SequenceStub sequence = new();
    internal bool LiveSequenceAt(nint actor) => false;
    internal bool WorldSteady() => true;
    internal bool DrawIsHuman(nint actor) => true;
    private bool DrawnLalafell(nint actor) => false;
    private bool GposeActorHasPenis(nint actor) => true;
    private bool OralLicked(nint from, nint on, int which) => false;
    private bool HandFingers(nint from, nint on, int which) => false;
    private bool localOne(nint actor) => actor != 0 && actor == testClone;
    private nint testClone;
    private nint pullGiver => Sender;
    private bool ObjectAlive(nint actor) => actor != 0;

    internal sealed class PresenceStub(Plugin p) {
        public bool Has(nint actor) => p.ObjectAlive(actor);
        public string MyIdent() => "Self";
    }
    private readonly PresenceStub Presence;

    private readonly List<(nint From, nint On, int Which, int Hole)> dpsNow = new(), handStrokesNow = new();

    internal sealed class ClimaxSide {
        public int ClimaxStarts = 1;
        public (int Count, Vector3 At, uint On, Vector3 Local)? ClimaxAim;
        public string[]? CumGroup;
        public CumStyle? CumStyle;
    }
    internal sealed class RemotePlayer(nint owner) {
        public nint Owner => owner;
        public string Uid = "pair-uid";
        public readonly ClimaxSide Climax = new();
        public int ClimaxStarts { get => Climax.ClimaxStarts; set => Climax.ClimaxStarts = value; }
        public CumStyle? CumStyle => Climax.CumStyle;
    }
    private readonly Dictionary<string, RemotePlayer> remotes = new();
    private RemotePlayer AddSender() => remotes["pair-uid"] = new(Sender);
    private string IdentOf(nint actor) => actor == Sender ? "Remote" : actor == Me ? "Self" : string.Empty;
    private readonly HashSet<nint> speedGroup = new() { Sender };
    private List<nint> Group() => speedGroup.ToList();

    private sealed class TitsRun(nint from, float weight) {
        public nint From => from;
        public float Weight => weight;
        public double BuildUntil { get; set; }
    }
    private readonly Dictionary<nint, TitsRun> titsRuns = new();

    private readonly bool[] holeFilled = new bool[2];
    private void SetHoleFilled(int hole, bool filled) => holeFilled[hole] = filled;
    private readonly int[] dynamicFilled = new int[2];
    private void FillFrom(int hole, nint source) => dynamicFilled[hole]++;
    private bool ModeChanged() => false;
    private void ResetFills() { Array.Clear(holeFilled); Array.Clear(dynamicFilled); ForgetObservedFills(Me); }
    private void PuddleLaid(int hole, DripPool pool) { }
    private readonly Queue<nint> holeCameIn = new();
    private bool gposeProfilesWas;
    private void CameIn(nint actor) => holeCameIn.Enqueue(actor);
    private void BellyFillAdd(Config c) { }
    private void Count(ref int value) => value++;
    private void MarkGposeFilled(nint actor) { }
    private void TipDripAfter(nint actor, double time) { }
    private void PenisCame(nint actor) { }
    private void RequestSkin(nint actor) { }
    private void ThrobShaft(nint actor, double t) { }
    private void StartOtherReceiver(nint actor) { }
    private bool? Fingered(nint actor) => null;
    private void CumEyeHit(nint target, Vector3 at, bool measured = false) { }
    private bool CumStays => false;
    private bool KeptLeftOut(nint actor) => false;
    private void RecordPre(nint actor) { }
    private void Follow(nint actor) { }
    private void Hide(nint actor, int slot) { }
    private static class FluidSlots { public static readonly int[] Shots = [], OthersShots = []; }

    private sealed class KeptGroup { public readonly List<KeptBlob> Blobs = new(); public void Add(KeptBlob b) => Blobs.Add(b); }
    private readonly Dictionary<string, KeptGroup> keptGroups = new() { ["floor"] = new() };
    private string KeepOnFloor(KeptBlob blob) { keptGroups["floor"].Add(blob); return "floor"; }
    private bool StillHas(string key, KeptBlob blob) => keptGroups.TryGetValue(key, out var g) && g.Blobs.Contains(blob);
    private void KeepStrand(CumStrand strand) => throw new NotSupportedException();
    private void KeepFloorBlob(ShotPiece p) => throw new NotSupportedException();
    private bool KeepSkinBlob(ShotPiece p) => throw new NotSupportedException();
    private readonly Random dripRandom = new(44);
    private bool LoggingOn => false;
    private static class Log { public static void Trace(string tag, string line) { } public static void Act(string tag, string line) { } }
    private static class store { public static void Shorten(nint shooter, double least, double now) { } }
    private const double ForeignLeast = 10;

    private readonly record struct ShotLanding(nint Actor, int Vertex, int Read, Vector3 At, Vector3 Normal, OwnPoint? Own);
    private unsafe bool OwnPointNow(int body, FakePose* pose, SkinCloud cloud, OwnPoint own, out Vector3 at, out Vector3 normal) { at = default; normal = Vector3.UnitY; return false; }
    private void ShotsAt(nint[] targets) { }
    private void ShotsOver() { }
    private bool ShotHit(nint[] targets, nint shooter, nint skip, Vector3 from, Vector3 to, float reach, out ShotLanding hit) {
        hit = default;
        foreach(var target in targets) {
            if(target == 0 || target == skip) continue;
            if(!ShotHitSkin(target, from, to, reach, target == shooter, out var vertex, out var at, out var normal, out var read, out _)) continue;
            hit = new(target, vertex, read, at, normal, null);
            return true;
        }
        return false;
    }
    private static class ShotHits {
        public static KeptAnchor SkinAnchorOf(nint actor, int read, int vertex) => default;
        public static bool SkinPointStill(nint actor, ref int read, ref int vertex, ref int[] around, KeptAnchor anchor, ref OwnPoint? own) => true;
        public static void ShotSoon(nint actor) { }
        public static nint ShooterOf(nint from) => from != 0 ? from : Me;
    }
    private static int[] SkinAround(nint actor, int vertex) => Array.Empty<int>();
    private readonly Queue<(string Kind, Vector3 At, float Floor)> floorLandings = new();
    private void Landed(string kind, Vector3 at, float floor) => floorLandings.Enqueue((kind, at, floor));
    private float CumFloor(Vector3 at, nint actor) => 0;

    private CumStyle style = new(1, 1, 1, 1, 1, 1, true, 0, default, 1);
    private CumStyle StyleOf(nint actor) => style;
    private string LookOf(nint from) => string.Empty;
    private float CumAmountMost() => style.Amount;
    private bool ShooterTip(nint from, nint me, out Vector3 at, out Vector3 dir) { at = tipAt; dir = Vector3.UnitZ; return true; }
    private bool PenisTipWorld(nint actor, bool drawn, out Vector3 at, out Vector3 dir) => ShooterTip(actor, actor, out at, out dir);

    private struct FakePose { internal int ModelInSync; }
    private readonly unsafe FakePose* synthetic;
    private unsafe FakePose* Pose(nint actor, out int unused) { unused = 0; return synthetic; }
    private int BodyFor(nint actor) => 0;
    private readonly Dictionary<nint, Vector3> roots = new();
    private bool Root(nint actor, out Vector3 at, out Quaternion turn, out Vector3 scale) {
        at = roots.GetValueOrDefault(actor); turn = Quaternion.Identity; scale = Vector3.One; return true;
    }
    internal sealed class SkinCloud {
        internal bool Done = true;
        internal int Read = 1;
        internal Dictionary<long, List<int>>? RestGrid = null;
        internal readonly List<string> BoneNames = new();
        internal readonly Dictionary<string, (Vector3 At, Quaternion Turn)> Rest = new();
        internal readonly List<SkinVertex> Vertices = new();
        internal (int Bone, Vector3 Local, float Radius)[]? Patches = [];
        internal int[][] PatchPoints = [];
        internal int[] LoosePoints = [];
        internal bool[]? GenitalBone;
        internal int[] FrameStamp = [];
    }
    private readonly Dictionary<nint, SkinCloud> skins = new();
    internal SkinCloud? Skin(nint actor) => skins.GetValueOrDefault(actor);
    private void MakePatches(SkinCloud cloud) => throw new NotSupportedException();
    private sealed class SkinNowStub {
        public void Forget(nint actor) { }
        public unsafe bool SkinBoneNow(int body, FakePose* pose, SkinCloud cloud, int bone, out Matrix4x4 transform) {
            transform = Matrix4x4.Identity; return true;
        }
        public unsafe bool SkinPointNow(int body, FakePose* pose, SkinCloud cloud, SkinVertex point, out Vector3 at, out Vector3 normal) {
            at = point.Rest; normal = point.RestNormal; return true;
        }
    }
    private readonly SkinNowStub skinNow = new();
    private SkinVertex Vertex(Vector3 at, nint actor = Me, string bone = "j_ude_a_l") {
        if(!skins.TryGetValue(actor, out var cloud)) skins[actor] = cloud = new();
        var i = cloud.Vertices.Count;
        cloud.BoneNames.Add(bone);
        cloud.Rest[bone] = (default, Quaternion.Identity);
        cloud.GenitalBone = null;
        cloud.Patches = [.. cloud.Patches!, (i, at, 0.04f)];
        cloud.PatchPoints = [.. cloud.PatchPoints, new[] { i }];
        var point = new SkinVertex { Index = i, MainBone = i, Rest = at, RestNormal = -Vector3.UnitZ,
            Kind = ZoneKind.Skin, Area = TouchArea.None, Bones = [i], Weights = [1f], OwnSkin = true, Model = 0 };
        cloud.Vertices.Add(point);
        return point;
    }

    // Adapters letting modular extracted code compile cleanly inside Plugin
    private Plugin shots => this;
    private Plugin climaxes => this;
    private Plugin hits => this;
    private Plugin shotHits => this;
    private Plugin fluidLooks => this;
    private Plugin keptFluid => this;
    private Plugin kept => this;
    private Plugin floorDebug => this;
    private Plugin cumAim => this;
    private Plugin eyes => this;
    private Plugin propModels => this;
    private Plugin opening => this;
    private Plugin dpsSpeeds => this;
    private Plugin bellies => this;
    private Plugin drips => this;
    private Plugin flood => this;
    private Plugin openHoles => this;
    private Plugin strings => this;
    private Plugin shafts => this;
    private Plugin cages => this;
    private Plugin jets => this;
    private Plugin tits => this;
    private Plugin others => this;
    private Plugin Names => this;
    private string Who(nint actor) => IdentOf(actor);
    private Plugin DpsFingers => this;
    private Plugin dpsFingers => this;
    private Plugin StatCounts => this;
    private Plugin pairs => this;
    private Plugin whose => this;
    private Plugin cumGroupObj => this;

    // Scene/Needs adapters
    private sealed class SceneAdapter(Plugin p) {
        public IReadOnlyList<(nint From, nint On, int Which, int Hole)> Dps => p.dpsNow;
        public IReadOnlyList<(nint From, nint On, int Which, int Hole)> Strokes => p.handStrokesNow;
        public nint[] Actors => Array.Empty<nint>();
        public bool IsActor(nint actor) => false;
    }
    private readonly SceneAdapter scene;

    private sealed class NeedsAdapter(Plugin p) {
        public bool CumOn() => p.mainConfig.CumOn;
        public int CageSquirtMode(nint actor) => 0;
        public bool Caged(nint actor) => false;
        public nint? SelfCopy() => null;
        public void AddComing(List<nint> list) { foreach(var o in p.otherClimaxes) if(!list.Contains(o.Actor)) list.Add(o.Actor); }
        public bool LocalOrPair(nint actor) => actor == Me || actor == Sender || p.remotes.Values.Any(r => r.Owner == actor);
        public bool Refused(nint actor) => false;
        public bool Allowed(string uid) => true;
    }
    private readonly NeedsAdapter needs;

    private IEnumerable<RemotePlayer> All => remotes.Values;
    private nint[] Targets(List<nint> list) => list.ToArray();
    private Config Yours() => mainConfig;
    private bool fromHeartButton => false;
    private void ActorFluidsOnClimax(nint who, bool fromHeart) { }
    private static class CumAim { public const float CumAimSpread = Plugin.CumAimSpread; }
    private static readonly double[] ClimaxPulses = ClimaxTimes.ClimaxPulses;
    private readonly Dictionary<nint, (bool Known, Vector3 At, Vector3 Dir)> shooterTips = new();
    private void DropLeftOut() { }
    private int Groups => keptGroups.Count;
    private int CageSquirtMode(nint actor) => 0;
#pragma warning disable 0067
    internal event Action<double, double>? PanelFrame;
    internal event Action<nint, float>? Pulse;
#pragma warning restore 0067

    // Forwarders matching unmodified Program.cs API
    private CorruptionLink Link { get; }
    private CorruptionEvents linkEvents => Link.Events;
    private long LinkEpoch => Link.Epoch;
    private bool LinkAllowed() => Link.LinkAllowed();
    private void NoteSkinContact(ExposureBurst? burst, nint from, nint target, int vertex, Vector3? ownRestNormal = null) =>
        Link.NoteSkinContact(burst, from, target, vertex, ownRestNormal);
    private void OtherClimaxStart(nint actor, bool inside, LinkEvent? source = null) => StartOther(actor, inside, source);
    private void EmitPulse(nint from, int pulse, bool flood, double now, ExposureBurst? exposure = null) => Emit(from, pulse, now, exposure);
    private void MessPiece(Vector3 at, Vector3 speed, float thick, float floor, double now) => Throw(pullGiver, at, speed, thick, floor, now, pullRandom);
    private int FreeShotPieceIndex() => Array.IndexOf(shotPieces, FreeShotPiece());
    private void CleanUpCum() => AskCleanAll(gposeTransition: gposeProfilesWas);
    private void CleanSelfCum() => AskCleanSelf();
    private sealed class CumGroupProxy(Plugin p) {
        public bool Add(string ident) => p.added.Add(ident);
        public nint[] Around => p.around;
        public bool Has(nint actor) => p.Has(actor);
    }
    private readonly CumGroupProxy cumGroup;
    private void UpdateCumGroup() => Update();
    private bool CumGroupHas(nint actor) => Has(actor);
    private int CumGroupCount => Added;

    private sealed class Sink : ICorruptionApi {
        internal readonly List<string> Reports = new();
        public LinkProfile Profile() => new(true, "Self", "Here", false, false);
        public ExposureSupport ExposureApi() => ExposureSupport.V1;
        public string ReportExposure(string json) { Reports.Add(json); return "accepted"; }
        public bool CummyAbsent() => throw new NotSupportedException();
        public string Climax(string plugin) => throw new NotSupportedException();
        public string Breed(string name, string world, string plugin, double factor) => throw new NotSupportedException();
        public string Arousal(double amount, string plugin) => throw new NotSupportedException();
    }
    private readonly Sink sink = new();
    private readonly LinkPeer peer = new(new object(), 22, 23, "Fixture");
    private readonly LinkSession session = new(1, 1, 1, Me, 1, LinkOption.Exposure);

    private unsafe Plugin(FakePose* pose) {
        synthetic = pose;
        testToy = new(this);
        copyForTests = new(this);
        Presence = new(this);
        scene = new(this);
        needs = new(this);
        cumGroup = new(this);
        Link = new(this);
        climaxInside = false;
        Until = 100;
        climaxLastAt = clock.Elapsed.TotalSeconds;
        OpenSession();
    }

    private void OpenSession() {
        linkEvents.Open(session, false, ExposureSupport.V1);
        Link.SetFrame(LinkEpoch, Me, new() { [peer.Real] = peer });
        linkEvents.Observe(new(LinkEpoch, clock.TickCount64, LinkKind.Remote, peer.Real, Me, Peer: peer, Serial: 0), replay: true);
    }

    // Authorized remote start is the input boundary. Real and displayed actors
    // differ to detect attribution accidentally using the wrong one.
    private LinkEvent Start(int serial = 1) {
        linkEvents.Observe(new(LinkEpoch, clock.TickCount64, LinkKind.Remote, peer.Real, Me, Peer: peer, Serial: serial));
        Check(linkEvents.Take(clock.TickCount64, true, out var e) && e.Kind == LinkKind.Burst && e.Ticket != null, "missing candidate");
        return e with { Display = Sender };
    }
}
