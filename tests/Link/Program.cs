using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;

// Only synthetic players, with different home worlds while visiting the same current world.
namespace Dalamud.Game.ClientState.Conditions { enum ConditionFlag { InCombat } }
namespace Dalamud.Game.ClientState.Objects.Enums { enum ObjectKind { Pc, EventNpc } }
namespace Dalamud.Game.ClientState.Objects.SubKinds {
    record Text(string TextValue) { internal string ExtractText() => TextValue; }
    record World(uint RowId, Text Name) { internal World Value => this; }
    record IPlayerCharacter(nint Address, uint EntityId, Text Name, World HomeWorld, ObjectKind ObjectKind = ObjectKind.Pc) {
        internal World CurrentWorld => new(20, new("Visit"));
        internal int ObjectIndex => (int)Address;
    }
}

namespace GrabbySlappy {
    internal enum ZoneKind { Skin, Butt, Breasts, Belly }
    internal enum TouchArea { None, Back }
    internal sealed record ZoneDef(int Kind) { internal static readonly ZoneDef[] All = [new(1), new(2)]; }
    internal sealed record DpsHole;
    internal static class DpsLink {
        internal const int Tits = 5;
        internal static bool Hand(int which) => which is 3 or 4;
    }

    internal sealed class Settings {
        internal bool Enabled = true, CorruptionClimax = true, CorruptionBreed = true, CorruptionArousal = true, DpsOn = true, InDuty = false;
        internal bool CorruptionExposure = false;
        internal bool ZoneOn(int kind) => kind == 1;
    }

    internal sealed class DpsSide {
        internal List<(string To, int Hole, bool Bottom)> Links = [("mine", 0, false)];
        internal List<string> Accepts = [], Denies = [];
    }

    internal sealed class ClimaxSide {
        internal int ClimaxStarts;
    }

    internal sealed class RemotePlayer {
        internal string Uid = "pair";
        internal nint Owner = 2, BoundActor = 2;
        internal ClimaxSide Climax = new();
        internal DpsSide Dps = new();
    }

    internal sealed class Pairs {
        internal readonly Dictionary<string, RemotePlayer> ByCode = new();
        internal IEnumerable<RemotePlayer> All => ByCode.Values;
        internal RemotePlayer? For(nint actor) => ByCode.Values.FirstOrDefault(r => r.Owner == actor || r.BoundActor == actor);
    }

    internal sealed record PeerInfo(string Zone, string Ident);

    internal sealed class PairRoster {
        internal readonly Dictionary<string, PeerInfo> Peers = new() { ["pair"] = new("20:9", "Other11") };
        internal bool Authorized = true;
        internal bool OwnerOf(string uid, out nint actor) { actor = 2; return Authorized; }
    }

    internal sealed class DpsList : List<(nint From, nint On, int Which, DpsHole Hole)> { }

    internal sealed class Scene {
        internal DpsList Dps = [(2, 1, 0, new())];
        internal readonly List<(nint From, nint On, int Which, bool Finger)> Strokes = [];
    }

    internal sealed record MyDps(nint Target, string To, int Hole, bool Bottom, int FarSince = -1, int LostSince = -1, int GoneSince = -1);

    internal sealed class DpsSession {
        internal readonly List<MyDps> MyDps = [];
        internal bool MatchMineForCapture(string ident, nint real, nint owner, Func<int, bool, bool> match, out bool matchedMine) {
            matchedMine = false;
            foreach(var d in MyDps) {
                if((d.Target != real && d.Target != owner) || d.To != ident) continue;
                if(!match(d.Hole, !d.Bottom)) return false;
                matchedMine = true;
            }
            return true;
        }
        internal bool MatchesConsented(nint real, nint owner, string ident, int which, bool receiving) =>
            MyDps.Any(d => (d.Target == real || d.Target == owner) && d.To == ident && d.Hole == which && d.Bottom == receiving);
    }

    internal sealed class DpsSpeeds {
        internal List<nint> Group() => [1, 2];
    }

    internal sealed class TestToy { internal bool On; internal nint Actor; }
    internal sealed class TestCopy { internal nint Address; }
    internal sealed class Sequence { internal bool SequenceOn; internal nint WatchedLead; }
    internal sealed class TimelineRecorder { internal nint TimelineSubject = 1; }
    internal sealed class Companions {
        internal nint Copy;
        internal nint PairCopyOf(nint actor) => Copy;
        internal nint PairOfCopy(nint actor) => actor == Copy ? 2 : 0;
    }

    internal sealed class TouchConsents {
        internal bool Touch = true;
        internal bool Fluids = true;
        internal bool PairTouchAllowed(string uid) => Touch;
        internal bool PairFluidsAllowed(string uid) => Fluids && Touch;
    }

    internal sealed class Consents {
        internal bool Consent = true;
        internal readonly TouchConsents Touch = new();
        internal bool DpsAccepted(string uid) => Consent;
    }

    internal sealed class ServerLink {
        internal bool AutoReplaying, DirectReplaying;
        internal bool Replaying => AutoReplaying || DirectReplaying;
    }

    internal sealed class RemoteStates {
        internal readonly Dictionary<RemotePlayer, bool> Replay = new();
        internal bool IsReplay(RemotePlayer r) => Replay.TryGetValue(r, out var v) && v;
    }

    internal static class Presence {
        internal static string MyIdent() => "mine";
    }

    internal sealed class CorruptionBridge(object host, Action reset) : ICorruptionApi {
        internal static CorruptionBridge? Last;
        internal readonly List<string> Writes = [];
        internal bool Absent = true, Paused;
        internal ExposureSupport Support = ExposureSupport.V1;
        internal string Reply = "accepted";
        internal readonly List<string> Json = [];
        internal CorruptionBridge Init() { Last = this; return this; }
        public ExposureSupport ExposureApi() { Last = this; return Support; }
        public string ReportExposure(string json) {
            Last = this;
            Json.Add(json);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            Writes.Add($"{r.GetProperty("kind").GetString()}/{r.GetProperty("part").GetString()}/{r.GetProperty("allowBreed").GetBoolean()}");
            if(Reply == "throw") throw new Exception();
            return Reply;
        }
        public LinkProfile Profile() {
            Last = this;
            if(host == null) reset();
            return new(true, "Me", "A", Paused, false);
        }
        public bool CummyAbsent() => Absent;
        internal void ForgetAbsence() { }
        public string Breed(string name, string world, string plugin, double factor) { Writes.Add(name + "@" + world); return "bred"; }
        public string Climax(string plugin) { Writes.Add("local"); return "climaxed"; }
        public string Arousal(double amount, string plugin) { Writes.Add("hit"); return "ok"; }
    }

    internal sealed partial class CorruptionLink {
        internal sealed class Table : List<IPlayerCharacter> { internal IPlayerCharacter LocalPlayer => this[0]; }
        internal static readonly Table Objects = [new(1, 101, new("Me"), new(10, new("A"))), new(2, 102, new("Other"), new(11, new("B")))];
        internal static readonly object Interface = new();
        internal static readonly Dictionary<ConditionFlag, bool> Conditions = new() { [ConditionFlag.InCombat] = false };
        internal static class Framework { internal static bool IsInFrameworkUpdateThread = true; }
        internal static class Client { internal static bool IsGPosing = false, IsPvP = false; internal static uint TerritoryType = 9; }
        internal static class PlayerState { internal static ulong ContentId = 123; }
        internal static bool InDuty, InCutscene, SelfLalafell;
        internal static bool NoFollowHere => InDuty;
        internal static string CharacterIdent(string name, uint world) => name + world;
        internal static bool WorldSteady() => true;
        internal static bool DrawIsHuman(nint who) => who != 0;
        internal static bool DrawnLalafell(nint who) => false;
        internal static bool ObjectAlive(nint who) => who != 0;

        internal sealed record Vertex(ZoneKind Kind, TouchArea Area = TouchArea.None, int MainBone = -1, string PartBone = "", int[]? Bones = null, float[]? Weights = null) {
            internal Vector3 RestNormal => Vector3.UnitZ;
        }
        internal sealed record Patch(int Bone);
        internal sealed class SkinCloud {
            internal List<Vertex> Vertices = [new(ZoneKind.Skin), new(ZoneKind.Butt), new(ZoneKind.Skin, TouchArea.Back), new(ZoneKind.Skin, MainBone: 0)];
            internal Patch[] Patches = [new(0)];
            internal List<string> BoneNames = ["j_asi_e_l"];
        }
        internal static readonly Dictionary<nint, SkinCloud> Skins = new() { [1] = new() };
        internal static SkinCloud? Skin(nint target) => Skins.TryGetValue(target, out var s) ? s : null;
        internal CorruptionBridge? Bridge => corruption;
        internal void InvalidateForTest() => InvalidateCorruptionSession();
    }

    public sealed partial class Plugin {
        internal readonly Settings mainConfig = new();
        internal readonly Pairs pairs = new();
        internal readonly PairRoster roster = new();
        internal readonly Scene scene = new();
        internal readonly DpsSession dps = new();
        internal readonly DpsSpeeds speeds = new();
        internal readonly TestToy testToy = new();
        internal readonly TestCopy copyForTests = new();
        internal readonly Sequence sequence = new();
        internal readonly TimelineRecorder timeline = new();
        internal readonly Companions companions = new();
        internal readonly Consents consents = new();
        internal readonly ServerLink serverLink = new();
        internal readonly RemoteStates remoteStates = new();
        internal readonly RemotePlayer other = new();
        internal readonly CorruptionLink link;
        internal bool blocked;

        internal CorruptionBridge? corruption => link.Bridge;
        internal long LinkEpoch => link.Epoch;
        internal void UpdateCorruption() => link.Update();
        internal void ValidatePendingClimaxes() => link.ValidatePendingClimaxes();
        internal void ResetCorruption() => link.Reset();
        internal void TerritoryChanged(uint t) => link.TerritoryChanged(t);
        internal void InvalidateCorruptionSession() => link.InvalidateForTest();
        internal void ObserveLocalClimax(nint me, bool a, bool r, bool i, bool s) => link.ObserveLocalClimax(me, a, r, i, s);
        internal void ObserveCorruptionImpact(nint f, nint o, int w) => link.ObserveCorruptionImpact(f, o, w);
        internal void ObserveCorruptionSlap(RemotePlayer r, nint s, nint t, int id, int z) => link.ObserveCorruptionSlap(r, s, t, id, z);
        internal void ObserveExposureState(LinkKind k, int w = 0) => link.ObserveExposureState(k, w);
        internal void NoteSkinContact(ExposureBurst? b, nint f, nint t, int v) => link.NoteSkinContact(b, f, t, v);
        internal LinkEvent? TakeExposureStart(RemotePlayer r, int s, long e, bool i) => link.TakeExposureStart(r, s, e, i);

        internal Plugin() {
            CorruptionLink.Objects[1] = new(2, 102, new("Other"), new(11, new("B")));
            pairs.ByCode[other.Uid] = other;
            remoteStates.Replay[other] = false;
            link = new CorruptionLink(mainConfig, () => blocked, pairs, roster, scene, dps, speeds, testToy, copyForTests,
                sequence, timeline, companions, consents, serverLink, remoteStates);
            UpdateCorruption();
            Packet(0);
            ValidatePendingClimaxes();
        }

        internal void Packet(int id, bool inside = true, string? raw = null) {
            var fresh = id > other.Climax.ClimaxStarts;
            other.Climax.ClimaxStarts = id;
            var fields = new Dictionary<string, object>();
            if(other.Dps.Links.Count > 0) fields["dpm"] = other.Dps.Links.Select(l => new object[] { l.To, l.Hole, l.Bottom ? 1 : 0 });
            if(other.Dps.Accepts.Count > 0) fields["dpk"] = other.Dps.Accepts;
            if(other.Dps.Denies.Count > 0) fields["dpn"] = other.Dps.Denies;
            using var doc = JsonDocument.Parse(raw ?? JsonSerializer.Serialize(fields));
            link.ObserveRemoteClimax(other, id, inside, doc.RootElement, fresh);
        }

        internal void Exposures(bool breed = true, ExposureSupport support = ExposureSupport.V1) {
            mainConfig.CorruptionExposure = true;
            mainConfig.CorruptionBreed = breed;
            corruption!.Support = support;
            UpdateCorruption();
            ValidatePendingClimaxes();
        }

        internal ExposureBurst? Shoot(int slot = 3, bool reverse = false) {
            Exposures();
            scene.Dps = [(reverse ? 1 : other.Owner, reverse ? other.Owner : 1, slot, new())];
            other.Dps.Links = [("mine", slot, reverse)];
            Packet(1, false);
            ValidatePendingClimaxes();
            var marker = TakeExposureStart(other, 1, LinkEpoch, false);
            if(TakeExposureStart(other, 1, LinkEpoch, false) != null) throw new Exception("reused origin");
            return marker == null ? null : new ExposureBurst(marker.Value);
        }

        internal void Tick() { ValidatePendingClimaxes(); UpdateCorruption(); }
        internal static int count;
        internal static void Scenario(string title, Action<Plugin> act, string? expected = null) {
            var p = new Plugin();
            act(p); p.Tick(); p.Tick();
            var writes = p.corruption!.Writes;
            if(expected == null ? writes.Count != 0 : writes.Count != 1 || writes[0] != expected) throw new Exception(title);
            count++;
        }

        static void Main() {
            Scenario("solo with own hand", p => { p.scene.Dps = [(1, 1, 3, new())]; p.ObserveLocalClimax(1, true, false, false, false); }, "local");
            Scenario("receiver", p => p.ObserveLocalClimax(1, false, true, false, false), "local");
            Scenario("no real start", p => p.ObserveLocalClimax(1, false, false, false, false));
            Scenario("paired active+receiver", p => p.ObserveLocalClimax(1, true, true, true, true), "local");
            Scenario("local consent lost", p => { p.ObserveLocalClimax(1, true, false, false, true); p.consents.Consent = false; });
            Scenario("remote initiated", p => { p.Packet(9); p.UpdateCorruption(); if(p.corruption!.Writes.Count != 0) throw new Exception("early dispatch"); }, "Other@B");
            Scenario("zero baseline before welcome", p => { p.ResetCorruption(); p.UpdateCorruption(); p.ValidatePendingClimaxes(); p.Packet(1); }, "Other@B");
            Scenario("no catch-up on reopen", p => { p.ResetCorruption(); p.Packet(1); p.UpdateCorruption(); p.ValidatePendingClimaxes(); p.Packet(1); });
            Scenario("locally initiated", p => { p.consents.Consent = false; p.dps.MyDps.Add(new(2, "Other11", 0, true)); p.other.Dps.Accepts.Add("mine"); p.Packet(1); }, "Other@B");
            Scenario("valid display copy", p => { p.other.Owner = p.companions.Copy = 3; p.scene.Dps = [(3, 1, 0, new())]; p.Packet(1); }, "Other@B");
            Scenario("unknown display copy", p => { p.other.Owner = 3; p.scene.Dps = [(3, 1, 0, new())]; p.Packet(1); });
            Scenario("direction", p => { p.Packet(1); p.scene.Dps = [(1, 2, 0, new())]; });
            Scenario("instance replaced", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.pairs.ByCode["pair"] = new(); });
            Scenario("lost authorization", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.roster.Authorized = false; });
            Scenario("lost consent", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.consents.Consent = false; });
            Scenario("changed zone", p => { p.Packet(1); p.roster.Peers["pair"] = new("20:10", "Other11"); });
            Scenario("replayed", p => { p.serverLink.AutoReplaying = true; p.Packet(2); p.serverLink.AutoReplaying = false; p.Packet(2); });
            Scenario("direct replayed", p => { p.serverLink.DirectReplaying = true; p.Packet(2); p.serverLink.DirectReplaying = false; p.Packet(2); });
            Scenario("replayed impact", p => { p.remoteStates.Replay[p.other] = true; p.ObserveCorruptionImpact(2, 1, 0); });
            Scenario("blocked by Cummy", p => { p.Packet(1); p.corruption!.Absent = false; p.Tick(); p.corruption.Absent = true; });
            Scenario("paused before call", p => { p.Packet(1); p.corruption!.Paused = true; });
            Scenario("GPose", p => { p.Packet(1); CorruptionLink.Client.IsGPosing = true; p.Tick(); CorruptionLink.Client.IsGPosing = false; });
            Scenario("non framework", p => { p.Packet(1); CorruptionLink.Framework.IsInFrameworkUpdateThread = false; p.Tick(); CorruptionLink.Framework.IsInFrameworkUpdateThread = true; });
            Scenario("zone change", p => { p.Packet(1); p.TerritoryChanged(11); });
            Scenario("impact and slap", p => { p.ObserveCorruptionImpact(2, 1, 0); p.ObserveCorruptionSlap(p.other, 2, 1, 31, 0); }, "hit");
            Scenario("slap alone", p => p.ObserveCorruptionSlap(p.other, 2, 1, 31, 0), "hit");
            Scenario("slap touch revoked", p => { p.ObserveCorruptionSlap(p.other, 2, 1, 31, 0); p.consents.Touch.Touch = false; });
            Scenario("slap disabled zone", p => p.ObserveCorruptionSlap(p.other, 2, 1, 31, 1));
            ExposureTests();
            Scenario("NPC", p => { p.Packet(1); CorruptionLink.Objects[1] = CorruptionLink.Objects[1] with { ObjectKind = ObjectKind.EventNpc }; });
            Console.WriteLine($"PASS {count} framework and authorization scenarios");
        }
    }
}
