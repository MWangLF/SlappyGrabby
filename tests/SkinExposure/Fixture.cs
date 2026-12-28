using System;
using System.Collections.Generic;
using System.Numerics;

namespace GrabbySlappy;

// No game assemblies. Actor numbers are keys in this fixture only. The only pointer
// used by the extracted collision methods points to a stack local owned by Main.
public sealed partial class Plugin {
    private const int Me = 1, Sender = 2, Other = 3;
    private static readonly Vector3 Origin = Vector3.UnitY;
    private Vector3 tipAt = Origin;
    private readonly Random climaxRandom = new(71), pullRandom = new(92);
    private sealed class SimClock {
        internal long TickCount64 = 10000;
        internal TimeSpan Elapsed => TimeSpan.FromMilliseconds(TickCount64);
    }
    private readonly SimClock clock = new();
    private SimClock Environment => clock; // ObserveExposureContact uses Environment.TickCount64
    private void Frame(int ms = 10) {
        clock.TickCount64 += ms;
        UpdateTitsCome();
        PoseClimaxShafts();
        ApplyClimax();
    }

    private sealed record Actor(nint Address, uint EntityId) {
        internal ObjectKind ObjectKind => ObjectKind.Pc;
        internal int ObjectIndex => 0;
    }
    private enum ObjectKind { Pc }
    private enum ConditionFlag { InCombat }
    private readonly Dictionary<ConditionFlag, bool> Conditions = new() { [ConditionFlag.InCombat] = false };
    private sealed class Scene : List<Actor> {
        internal Actor LocalPlayer => this[0];
    }
    private readonly Scene Objects = new() { new(Me, 101), new(Sender, 102), new(Other, 103) };
    private Actor? SelfActor() => Objects.LocalPlayer;
    private (bool IsGPosing, bool IsPvP, ushort TerritoryType) Client = (false, false, 1);
    private (bool Enabled, bool InDuty, bool CorruptionExposure, bool CumOn) mainConfig = (true, false, true, true);
    private readonly (bool Enabled, float CumDistance, float CumThickness, int StatFilled) defaults = (true, 1, 1, 0);
    private (bool Enabled, float CumDistance, float CumThickness, int StatFilled) config;
    private string? blocked => null;
    private bool SelfLalafell => false;
    private bool InDuty => false;
    private bool InCutscene => false;
    private bool dpsPropOn => false;
    private bool SequenceOn => false;
    private bool SequenceWatching => false;
    private bool LiveSequenceAt(nint actor) => false;
    private bool WorldSteady() => true;
    private bool DrawIsHuman(nint actor) => true;
    private bool DrawnLalafell(nint actor) => false;
    private bool GposeActorHasPenis(nint actor) => true;
    private bool OralLicked(nint from, nint on, int which) => false;
    private bool HandFingers(nint from, nint on, int which) => false;
    private bool LocalOne(nint actor) => actor != 0 && actor == testClone;
    private nint[] actorAddresses = Array.Empty<nint>();
    private sealed class GposeSelfStub { public nint Address = 0; }
    private GposeSelfStub? GposeSelfCopy() => null;
    private void OtherReceiverStart(nint actor) { }
    private bool? Fingered(nint actor) => null;
    private bool ObjectAlive(nint actor) => actor != 0;
    private nint testClone;
    private nint pullGiver => Sender;
    private int CageSquirtMode(nint actor) => 0;
    private object? CageOf(nint actor) => null;
    private nint ShooterOf(nint from) => from != 0 ? from : SelfActor()?.Address ?? 0;
    private readonly List<(nint From, nint On, int Which, int Hole)> dpsNow = new(), handStrokesNow = new();
    private sealed class RemotePlayer(nint owner) {
        public nint Owner => owner;
        public string Uid = "pair-uid";
        public int ClimaxStarts = 1;
        public (int Count, Vector3 At, uint On, Vector3 Local)? ClimaxAim;
        public string[]? CumGroup;
        public CumStyle? CumStyle;
    }
    private readonly Dictionary<string, RemotePlayer> remotes = new();
    private sealed record TestPeer(string Ident);
    private bool NoFollowHere => false;
    private void UpdateShotRefused() { }
    private static bool TouchRefused(nint actor) => false;
    private static bool PairTouchAllowed(string uid) => true;
    private string IdentOf(nint actor) => actor == Sender ? "Remote" : actor == Me ? "Self" : string.Empty;
    private readonly Dictionary<string, TestPeer> syncPeers = new() { ["pair-uid"] = new("Remote") };
    private RemotePlayer AddSender() => remotes["pair-uid"] = new(Sender);
    private string MyIdent() => "Self";
    private nint PairOfCopy(nint actor) => 0;
    private readonly HashSet<nint> foreignShooters = new();
    private const float ForeignSeen = 15;
    private readonly HashSet<nint> speedGroup = new() { Sender };
    private HashSet<nint> DpsSpeedGroup() => speedGroup;
    private sealed class TitsRun(nint from, float weight) {
        public nint From => from;
        public float Weight => weight;
        public double BuildUntil { get; set; }
    }
    private readonly Dictionary<nint, TitsRun> titsRuns = new();
    private void SoloClimax(nint me, double now) => throw new NotSupportedException("local UI start");
    private readonly bool[] holeFilled = new bool[2];
    private readonly Queue<nint> holeCameIn = new();
    private bool gposeProfilesWas, keptClearAsked, keptCleanSelfAsked;
    private void BellyFillAdd() { }
    private void Count(ref int value) => value++;
    private void MarkGposeFilled(nint actor) { }
    private void RemoteTipDripAfter(nint actor, double time) { }
    private void PenisCame(nint actor) { }
    private void RequestSkin(nint actor) { }
    private void ShrinkForeign(nint actor, double time) { }
    private void ThrobShaft(nint actor, double t) { }
    private void CumEyeHit(nint target, Vector3 at, bool measured = false) { }
    private bool CumStays => false;
    private sealed class KeptBlob { public Vector3 Centre, Stretch, Where; public Quaternion Turn; public string Look = string.Empty; public nint Shooter; }
    private sealed class KeptGroup { public readonly List<KeptBlob> Blobs = new(); public void Add(KeptBlob b) => Blobs.Add(b); }
    private readonly record struct ShotLanding(nint Actor, int Vertex, int Read, Vector3 At, Vector3 Normal, OwnPoint? Own);
    private sealed class OwnPoint { public int Read => 0; public Vector3 RestNormal { get; set; } }
    private unsafe bool OwnPointNow(int body, FakePose* pose, SkinCloud cloud, OwnPoint own, out Vector3 at, out Vector3 normal) { at = default; normal = Vector3.UnitY; return false; }
    private void DropLeftOut() { }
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
    private static string CumLookOf(nint from) => string.Empty;
    private static void TouchNewSkinVertexFlags(SkinVertex v) { v.TwoSided = false; v.Lined = false; v.ArmEnd = false; }
    private readonly Dictionary<string, KeptGroup> keptGroups = new() { ["floor"] = new() };
    private KeptGroup KeptGroupFor(string key, int owner, Vector3 at) => keptGroups[key];
    private static string FloorKey(Vector3 at) => "floor";
    private void KeptAdded(string key, KeptBlob blob) { }
    private readonly Random dripRandom = new(44);
    private bool LoggingOn => false;
    private static class Log { public static void Warning(string line) { } }
    private void KeepStrand(CumStrand strand) => throw new NotSupportedException();
    private void KeepFloorBlob(ShotPiece p, ShotPiece? behind) => throw new NotSupportedException();
    private bool KeepSkinBlob(ShotPiece p, ShotPiece? behind) => throw new NotSupportedException();
    private bool floorDebugOn => true;
    private readonly Queue<(string Kind, Vector3 At, float Floor)> floorLandings = new();
    private float CumFloor(Vector3 at, nint actor) => 0;
    private CumStyle style = new(1, 1, 1, 1, 1, 1, true, 0, default, 1);
    private CumStyle MyCumStyle() => style;
    private CumStyle CumStyleOf(nint actor) => style;
    private float CumAmountMost() => style.Amount;
    private bool EmitterWorld(nint me, out Vector3 at, out Vector3 dir) {
        at = tipAt; dir = Vector3.UnitZ; return true;
    }
    private bool ShooterTip(nint actor, nint me, out Vector3 at, out Vector3 dir) => EmitterWorld(me, out at, out dir);

    private struct FakePose { internal int ModelInSync; }
    private readonly unsafe FakePose* synthetic;
    private unsafe FakePose* Pose(nint actor, out int unused) { unused = 0; return synthetic; }
    private int BodyFor(nint actor) => 0;
    private readonly Dictionary<nint, Vector3> roots = new();
    private bool Root(nint actor, out Vector3 at, out Quaternion turn, out Vector3 scale) {
        at = roots.GetValueOrDefault(actor); turn = Quaternion.Identity; scale = Vector3.One; return true;
    }
    private sealed class SkinCloud {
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
    private readonly record struct KeptAnchor(bool Known, Vector3 Rest, Vector3 Normal, bool OwnSkin, int Model, int[]? WornThen, bool Sent = false);
    private static IEnumerable<int> RestNear(SkinCloud cloud, Vector3 rest) => System.Linq.Enumerable.Range(0, cloud.Vertices.Count);
    private KeptAnchor SkinAnchorOf(nint actor, int read, int vertex) => default;
    private bool SkinPointStill(nint actor, ref int read, ref int vertex, ref int[] around, KeptAnchor anchor) => true;
    private bool SkinPointStill(nint actor, ref int read, ref int vertex, ref int[] around, KeptAnchor anchor, ref OwnPoint? own) => true;
    private readonly Dictionary<nint, SkinCloud> skins = new();
    private void MakePatches(SkinCloud cloud) => throw new NotSupportedException();
    private unsafe bool SkinBoneNow(int body, FakePose* pose, SkinCloud cloud, int bone, out Matrix4x4 transform) {
        transform = Matrix4x4.Identity; return true;
    }
    private unsafe bool SkinPointNow(int body, FakePose* pose, SkinCloud cloud, SkinVertex point, out Vector3 at, out Vector3 normal) {
        at = point.Rest; normal = point.RestNormal; return true;
    }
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
    // Liquids are outside this simulation's scope: their actor hook is a no-op here.
    private void ActorFluidsOnClimax(nint who, double delay = 0.3) { }
    private readonly Sink sink = new();
    private readonly LinkPeer peer = new(new object(), 22, 23, "Fixture");
    private readonly LinkSession session = new(1, 1, 1, Me, 1, LinkOption.Exposure);
    private unsafe Plugin(FakePose* pose) {
        synthetic = pose;
        config = defaults;
        climaxInside = false; cumSource = 0;
        cumShotUntil = 100;
        climaxLastAt = clock.Elapsed.TotalSeconds;
        OpenSession();
    }
    private void OpenSession() {
        linkEvents.Open(session, false, ExposureSupport.V1);
        linkFrame = new(LinkEpoch, Me, new() { [peer.Real] = peer });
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
