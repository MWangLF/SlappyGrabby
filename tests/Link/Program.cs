using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Conditions;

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
    sealed class CorruptionBridge(object host, Action reset) : ICorruptionApi {
        internal readonly List<string> Writes = [];
        internal bool Absent = true, Paused;
        internal ExposureSupport Support = ExposureSupport.V1;
        internal string Reply = "accepted";
        internal readonly List<string> Json = [];
        public ExposureSupport ExposureApi() => Support;
        public string ReportExposure(string json) {
            Json.Add(json);
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var r = doc.RootElement;
            Writes.Add($"{r.GetProperty("kind").GetString()}/{r.GetProperty("part").GetString()}/{r.GetProperty("allowBreed").GetBoolean()}");
            if(Reply == "throw") throw new Exception();
            return Reply;
        }
        public LinkProfile Profile() {
            if(host == null) reset();
            return new(true, "Me", "A", Paused, false);
        }
        public bool CummyAbsent() => Absent;
        public string Breed(string name, string world, string plugin, double factor) { Writes.Add(name + "@" + world); return "bred"; }
        public string Climax(string plugin) { Writes.Add("local"); return "climaxed"; }
        public string Arousal(double amount, string plugin) { Writes.Add("hit"); return "ok"; }
    }

    public sealed partial class Plugin {
        sealed class Config {
            internal bool Enabled = true, CorruptionClimax = true, CorruptionBreed = true, CorruptionArousal = true, DpsOn = true, InDuty = false;
            internal bool CorruptionExposure = false;
            internal bool ZoneOn(int kind) => kind == 1;
        }
        sealed class Table : List<IPlayerCharacter> { internal IPlayerCharacter LocalPlayer => this[0]; }
        sealed class Side {
            internal List<(string To, int Hole, bool Bottom)> Links = [("mine",0,false)];
            internal List<string> Accepts = [], Denies = [];
        }
        sealed class RemotePlayer {
            internal string Uid = "pair";
            internal nint Owner = 2, BoundActor = 2;
            internal int ClimaxStarts;
            internal Side Dps = new();
        }
        sealed record Origin(bool Replay);
        sealed record MyDps(nint Target, string To, int Hole, bool Bottom, int FarSince = -1, int LostSince = -1, int GoneSince = -1);
        sealed record DpsHole;
        sealed record ZoneDef(int Kind) { internal static readonly ZoneDef[] All = [new(1), new(2)]; }
        static readonly Table Objects = [new(1, 101, new("Me"), new(10, new("A"))), new(2, 102, new("Other"), new(11, new("B")))];
        static readonly object Interface = new();
        static readonly Dictionary<ConditionFlag, bool> Conditions = new() { [ConditionFlag.InCombat] = false };
        static class Framework { internal static bool IsInFrameworkUpdateThread = true; }
        static class Client { internal static bool IsGPosing = false, IsPvP = false; internal static uint TerritoryType = 9; }
        readonly Config mainConfig = new();
        readonly Dictionary<string, (string Zone, string Ident)> syncPeers = new() { ["pair"] = ("20:9", "Other11") };
        readonly Dictionary<string, RemotePlayer> remotes = new();
        readonly Dictionary<RemotePlayer, Origin> actionOrigins = new();
        readonly List<MyDps> myDps = [];
        (nint From,nint On,int Which,DpsHole Hole)[] dpsNow = [(2,1,0,new())];
        string? blocked = null;
        bool autoReplaying, directReplaying, authorized = true, consent = true, touch = true, InDuty = false, InCutscene = false;
        bool SequenceWatching = false, SequenceOn = false, dpsPropOn = false, SelfLalafell = false;
        nint testClone = 0, copy;
        bool NoFollowHere => InDuty;
        static bool DpsHand(int which) => which is 3 or 4;
        static string CharacterIdent(string name, uint world) => name + world;
        static string MyIdent() => "mine";
        static ulong LocalCharacterId() => 123;
        static bool WorldSteady() => true;
        static bool DrawIsHuman(nint who) => who != 0;
        static bool DrawnLalafell(nint who) => false;
        static bool ObjectAlive(nint who) => who != 0;
        static bool LiveSequenceAt(nint who) => false;
        static bool ValidClimaxParticipants(nint who, bool sequence) => who == 1;
        bool DpsAccepted(string uid) => consent;
        bool PairTouchAllowed(string uid) => touch;
        bool TryGetAuthorizedOwner(string uid, out nint actor) { actor = 2; return authorized; }
        nint PairCopyOf(nint actor) => copy;
        nint PairOfCopy(nint actor) => actor == copy ? 2 : 0;
        readonly RemotePlayer other = new();
        Plugin() {
            remotes.Add(other.Uid, other);
            actionOrigins.Add(other,new(false));
            UpdateCorruption();
            Packet(0);
            ValidatePendingClimaxes();
        }
        const int DpsTits = 5;
        void Packet(int id, bool inside = true, string? raw = null) {
            var fresh = id > other.ClimaxStarts;
            other.ClimaxStarts = id;
            var fields = new Dictionary<string, object>();
            if(other.Dps.Links.Count > 0) fields["dpm"] = other.Dps.Links.Select(l => new object[] { l.To, l.Hole, l.Bottom ? 1 : 0 });
            if(other.Dps.Accepts.Count > 0) fields["dpk"] = other.Dps.Accepts;
            if(other.Dps.Denies.Count > 0) fields["dpn"] = other.Dps.Denies;
            using var doc = System.Text.Json.JsonDocument.Parse(raw ?? System.Text.Json.JsonSerializer.Serialize(fields));
            ObserveRemoteClimax(other, id, inside, doc.RootElement, fresh);
        }
        void Exposures(bool breed = true, ExposureSupport support = ExposureSupport.V1) {
            mainConfig.CorruptionExposure = true;
            mainConfig.CorruptionBreed = breed;
            corruption!.Support = support;
            UpdateCorruption();
            ValidatePendingClimaxes();
        }
        ExposureBurst? Shoot(int slot = 3, bool reverse = false) {
            Exposures();
            dpsNow = [(reverse ? 1 : other.Owner, reverse ? other.Owner : 1, slot, new())];
            other.Dps.Links = [("mine", slot, reverse)];
            Packet(1, false);
            ValidatePendingClimaxes();
            var marker = TakeExposureStart(other, 1, LinkEpoch, false);
            if(TakeExposureStart(other, 1, LinkEpoch, false) != null) throw new Exception("reused origin");
            return marker == null ? null : new ExposureBurst(marker.Value);
        }
        void Tick() { ValidatePendingClimaxes(); UpdateCorruption(); }
        static int count;
        static void Scenario(string title, Action<Plugin> act, string? expected = null) {
            var p = new Plugin();
            act(p); p.Tick(); p.Tick();
            var writes = p.corruption!.Writes;
            if(expected == null ? writes.Count != 0 : writes.Count != 1 || writes[0] != expected) throw new Exception(title);
            count++;
        }
        static void Main() {
            Scenario("solo with own hand", p => { p.dpsNow = [(1,1,3,new())]; p.ObserveLocalClimax(1,true,false,false,false); }, "local");
            Scenario("receiver", p => p.ObserveLocalClimax(1,false,true,false,false), "local");
            Scenario("no real start", p => p.ObserveLocalClimax(1,false,false,false,false));
            Scenario("paired active+receiver", p => p.ObserveLocalClimax(1,true,true,true,true), "local");
            Scenario("local consent lost", p => { p.ObserveLocalClimax(1,true,false,false,true); p.consent = false; });
            Scenario("remote initiated", p => { p.Packet(9); p.UpdateCorruption(); if(p.corruption!.Writes.Count != 0) throw new Exception("early dispatch"); }, "Other@B");
            Scenario("zero baseline before welcome", p => { p.ResetCorruption(); p.UpdateCorruption(); p.ValidatePendingClimaxes(); p.Packet(1); }, "Other@B");
            Scenario("no catch-up on reopen", p => { p.ResetCorruption(); p.Packet(1); p.UpdateCorruption(); p.ValidatePendingClimaxes(); p.Packet(1); });
            Scenario("locally initiated", p => { p.consent = false; p.myDps.Add(new(2,"Other11",0,true)); p.other.Dps.Accepts.Add("mine"); p.Packet(1); }, "Other@B");
            Scenario("valid display copy", p => { p.other.Owner = p.copy = 3; p.dpsNow = [(3,1,0,new())]; p.Packet(1); }, "Other@B");
            Scenario("unknown display copy", p => { p.other.Owner = 3; p.dpsNow = [(3,1,0,new())]; p.Packet(1); });
            Scenario("direction", p => { p.Packet(1); p.dpsNow = [(1,2,0,new())]; });
            Scenario("instance replaced", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.remotes["pair"] = new(); });
            Scenario("lost authorization", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.authorized = false; });
            Scenario("lost consent", p => { p.Packet(1); p.ValidatePendingClimaxes(); p.consent = false; });
            Scenario("changed zone", p => { p.Packet(1); p.syncPeers["pair"] = ("20:10", "Other11"); });
            Scenario("replayed", p => { p.autoReplaying = true; p.Packet(2); p.autoReplaying = false; p.Packet(2); });
            Scenario("direct replayed", p => { p.directReplaying = true; p.Packet(2); p.directReplaying = false; p.Packet(2); });
            Scenario("replayed impact", p => { p.actionOrigins[p.other] = new(true); p.ObserveCorruptionImpact(2,1,0); });
            Scenario("blocked by Cummy", p => { p.Packet(1); p.corruption!.Absent = false; p.Tick(); p.corruption.Absent = true; });
            Scenario("paused before call", p => { p.Packet(1); p.corruption!.Paused = true; });
            Scenario("GPose", p => { p.Packet(1); Client.IsGPosing = true; p.Tick(); Client.IsGPosing = false; });
            Scenario("non framework", p => { p.Packet(1); Framework.IsInFrameworkUpdateThread = false; p.Tick(); Framework.IsInFrameworkUpdateThread = true; });
            Scenario("zone change", p => { p.Packet(1); p.TerritoryChanged(11); });
            Scenario("impact and slap", p => { p.ObserveCorruptionImpact(2,1,0); p.ObserveCorruptionSlap(p.other,2,1,31,0); }, "hit");
            Scenario("slap alone", p => p.ObserveCorruptionSlap(p.other,2,1,31,0), "hit");
            Scenario("slap touch revoked", p => { p.ObserveCorruptionSlap(p.other,2,1,31,0); p.touch = false; });
            Scenario("slap disabled zone", p => p.ObserveCorruptionSlap(p.other,2,1,31,1));
            ExposureTests();
            Scenario("NPC", p => { p.Packet(1); Objects[1] = Objects[1] with { ObjectKind = ObjectKind.EventNpc }; });
            Console.WriteLine($"PASS {count} framework and authorization scenarios");
        }
    }
}
