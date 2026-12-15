using System.Runtime.CompilerServices;
using GrabbySlappy;
using static GrabbySlappy.LinkKind;

internal static class Program {
    private const long T = 10_000;
    private const int Self = 1, Actor = 2;
    private const string Caller = "GrabbySlappyUI";
    private static readonly LinkSession Session = new(11, 12, 13, Self, 14, LinkOption.Climax | LinkOption.Breed | LinkOption.Arousal);
    private static readonly LinkPeer Peer = new(new object(), Actor, 22, "peer");
    private static readonly LinkProfile Active = new(true, "Local", "WorldA", false, false);

    private sealed class Api : ICorruptionApi {
        internal LinkProfile State = Active;
        internal bool Absent = true;
        internal string? Result, ThrowAt;
        internal Action? OnProfile;
        internal readonly List<string> Calls = [];
        internal readonly List<(string Operation, string Plugin, double Value, string Name, string World)> Writes = [];

        private void Record(string operation) {
            Calls.Add(operation);
            if(ThrowAt == operation) throw new InvalidOperationException(operation);
        }
        public LinkProfile Profile() {
            Record(nameof(Profile));
            OnProfile?.Invoke();
            return State;
        }
        public bool CummyAbsent() {
            Record(nameof(CummyAbsent));
            return Absent;
        }
        private string Write(string operation, string result, string plugin, double value = 0, string name = "", string world = "") {
            Writes.Add((operation, plugin, value, name, world));
            Record(operation);
            return Result ?? result;
        }
        public string Climax(string plugin) => Write(nameof(Climax), "climaxed", plugin);
        public string Breed(string name, string world, string plugin, double factor) => Write(nameof(Breed), "bred", plugin, factor, name, world);
        public string Arousal(double amount, string plugin) => Write(nameof(Arousal), "ok", plugin, amount);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null) {
        if(!condition) throw new InvalidOperationException(expression);
    }
    private static CorruptionEvents Open(bool allowBreed = true) {
        var core = new CorruptionEvents();
        core.Open(Session, allowBreed);
        Check(core.Epoch > 0);
        return core;
    }
    private static LinkEvent Event(this CorruptionEvents core, LinkKind kind, long at = T, int serial = 1) =>
        new(core.Epoch, at, kind, kind == Local ? Self : Actor, Self, Peer: kind == Local ? null : Peer,
            Serial: kind is Remote or Slap ? serial : 0);
    private static void Packet(this CorruptionEvents core, int serial, bool inside = true, bool replay = false, long at = T) =>
        core.Observe(core.Event(Remote, at, serial), inside, replay);
    private static LinkEvent Pop(this CorruptionEvents core, long now = T, bool afterDps = false) {
        Check(core.Take(now, afterDps, out var e));
        return e;
    }
    private static void Empty(this CorruptionEvents core, long now = T) {
        Check(!core.Take(now, false, out _));
        Check(!core.Take(now, true, out _));
    }
    private static LinkEvent Confirmed(this CorruptionEvents core) {
        core.Packet(0);
        core.Packet(1);
        core.Confirm(core.Pop(afterDps: true));
        var e = core.Pop();
        Check(e == core.Event(Remote));
        return e;
    }
    private static string? Send(this CorruptionEvents core, LinkEvent e, Api api, long now = T,
        string name = "Local", string world = "WorldA", string partner = "Partner", string home = "WorldB") =>
        core.Dispatch(e, now, api, name, world, partner, home);

    private static void OpenAndClose() {
        var core = new CorruptionEvents();
        Check(core.Epoch == 0);
        foreach(var invalid in new[] { Session with { Self = 0 }, Session with { Character = 0 }, Session with { Options = LinkOption.None } }) {
            core.Open(invalid, true);
            Check(core.Epoch == 0);
            core.Observe(core.Event(Local));
            core.Empty();
        }
        core.Open(Session, true);
        var first = core.Event(Local);
        Check(first.Epoch != 0);
        core.Observe(first);
        core.Open(Session, true);
        Check(core.Epoch == first.Epoch && core.Pop() == first);
        core.Open(Session with { Options = LinkOption.None }, false);
        Check(core.Epoch == 0);
        core.Open(Session with { Options = LinkOption.Climax }, true);
        Check(core.Epoch != 0 && core.Epoch != first.Epoch);
        core.Observe(first with { At = T + 500 });
        core.Observe(core.Event(Impact));
        core.Observe(core.Event(Slap));
        core.Packet(0);
        core.Packet(1);
        core.Empty(T + 500);
        core.Open(Session with { Options = LinkOption.Breed }, true);
        core.Observe(core.Event(Local, T + 500));
        core.Empty(T + 500);
    }

    private static void LocalMerge() {
        var slow = Open();
        var provider = new Api();
        slow.Observe(slow.Event(Local));
        Check(slow.Dispatch(slow.Pop(), T, provider, "Local", "WorldA", "", "", () => T + 501) == null);
        Check(provider.Writes.Count == 0);
        var core = Open();
        var api = new Api();
        core.Observe(core.Event(Local) with { From = Actor, On = 3 });
        core.Observe(core.Event(Local));
        core.Observe(core.Event(Local) with { Peer = Peer, Sequence = true });
        core.Observe(core.Event(Local, T + 499));
        var first = core.Pop(T + 499);
        Check(first == core.Event(Local));
        Check(core.Send(first, api, T + 499) == "已同步本人高潮");
        core.Empty(T + 499);
        Check(api.Writes.Single() == ("Climax", Caller, 0d, "", ""));
        core.Reset();
        core.Open(Session, true);
        core.Observe(core.Event(Local, T + 499));
        core.Empty(T + 499);
        var next = core.Event(Local, T + 500) with { Peer = Peer, Sequence = true };
        core.Observe(next);
        Check(core.Pop(T + 500) == next);
    }

    private static void RemoteSerials() {
        var core = Open();
        core.Packet(-1);
        core.Packet(7);
        core.Packet(7);
        core.Packet(4);
        core.Packet(6);
        core.Packet(7);
        core.Empty();
        core.Packet(15, replay: true);
        core.Packet(15);
        core.Packet(16, inside: false);
        core.Packet(16);
        core.Empty();
        core.Packet(30);
        core.Packet(30);
        core.Packet(29);
        Check(core.Pop(afterDps: true).Serial == 30);
        core.Empty();
        core.Packet(31);
        core.Packet(32);
        var newest = core.Pop(afterDps: true);
        Check(newest.Serial == 32);
        core.Confirm(newest);
        core.Packet(33, inside: false);
        core.Empty();
        core.Observe(core.Event(Remote, serial: 34) with { Peer = null }, inside: true);
        core.Observe(core.Event(Remote, serial: 34) with { On = 3 }, inside: true);
        core.Observe(core.Event(Remote, serial: 34) with { Peer = Peer with { Instance = new object() } }, inside: true);
        core.Empty();
        core.Packet(34);
        Check(core.Pop(afterDps: true).Serial == 34);
    }

    private static void IndependentPeers() {
        var core = Open();
        var api = new Api();
        var other = core.Event(Remote) with { From = 3, Peer = new LinkPeer(new object(), 3, 33, "other") };
        core.Packet(0);
        core.Observe(other with { Serial = 0 }, inside: true);
        core.Packet(1);
        core.Observe(other, inside: true);
        core.Confirm(core.Pop(afterDps: true));
        core.Confirm(core.Pop(afterDps: true));
        var old = core.Pop();
        Check(old == core.Event(Remote));
        core.Packet(2, replay: true);
        Check(core.Send(old, api) == null && api.Calls.Count == 0);
        Check(core.Pop() == other);
        core.Empty();
    }

    private static void DpsValidation() {
        static bool Unique(params (nint From, nint On, int Which, int Hole)[] scene) =>
            CorruptionEvents.UniqueTarget<int>(scene, Actor, Self);
        Check(!Unique());
        Check(!Unique((3, 4, 0, 0)));
        Check(!Unique((Actor, Self, 1, 0)));
        Check(!Unique((Actor, 3, 0, 0)));
        Check(!Unique((3, Self, 0, 0)));
        Check(!Unique((Actor, Self, 0, 0), (Actor, Self, 0, 1)));
        Check(!Unique((Actor, Self, 0, 0), (Actor, 3, 0, 1)));
        Check(!Unique((3, Self, 0, 1), (Actor, Self, 0, 0)));
        var core = Open();
        var api = new Api();
        core.Packet(0);
        core.Packet(1);
        core.Observe(core.Event(Local));
        Check(core.Pop().Kind == Local);
        Check(!core.Take(T, false, out _));
        Check(!core.Take(T + 1, false, out _));
        var candidate = core.Pop(T + 1, afterDps: true);
        Check(candidate == core.Event(Remote));
        core.Empty(T + 1);
        Check(Unique((3, 4, 1, 0), (Actor, Self, 0, 1)));
        core.Confirm(candidate);
        Check(!core.Take(T + 1, true, out _));
        Check(core.Send(core.Pop(T + 1), api, T + 1) == "已判定，未确认是否怀孕");
        Check(api.Calls.SequenceEqual(["Profile", "CummyAbsent", "Breed"]));
        Check(api.Writes.Single() == ("Breed", Caller, 1d, "Partner", "WorldB"));
        core.Empty(T + 1);
    }

    private static void SharedCapacity() {
        Check(CorruptionEvents.Capacity == 32);
        var core = Open();
        core.Packet(0);
        core.Packet(1);
        for(int i = 0; i < 32; ++i) core.Observe(core.Event(Impact) with { Which = i });
        var candidate = core.Pop(afterDps: true);
        core.Confirm(candidate);
        core.Observe(core.Event(Local));
        for(int i = 0; i < 31; ++i) Check(core.Pop() == (core.Event(Impact) with { Which = i }));
        Check(core.Pop() == candidate);
        core.Empty();
        core.Observe(core.Event(Local));
        Check(core.Pop().Kind == Local);

        core.Packet(2);
        candidate = core.Pop(afterDps: true);
        for(int i = 0; i < 32; ++i) core.Observe(core.Event(Impact));
        core.Confirm(candidate);
        for(int i = 0; i < 32; ++i) Check(core.Pop().Kind == Impact);
        core.Empty();

        // An overflowed serial must stay consumed even after a slot becomes free.
        for(int i = 0; i < 32; ++i) core.Observe(core.Event(Impact));
        core.Packet(3);
        for(int i = 0; i < 32; ++i) Check(core.Pop().Kind == Impact);
        core.Packet(3);
        core.Empty();
    }

    private static void SessionAndProviderChanges() {
        foreach(var next in new[] { Session with { Character = 21 }, Session with { Territory = 23 },
            Session with { World = 24 }, Session with { Self = 25 }, Session with { Entity = 26 }, Session }) {
            var core = Open();
            var api = new Api();
            var old = core.Confirmed();
            core.Packet(2);
            core.Observe(core.Event(Impact));
            if(next == Session) { // Provider unloaded, then a new provider opened the same session.
                core.Reset();
                Check(core.Epoch == 0);
            }
            core.Open(next, true);
            Check(core.Epoch != old.Epoch && core.Epoch != 0);
            core.Confirm(old);
            core.Observe(core.Event(Local) with { Epoch = old.Epoch, On = next.Self });
            core.Empty();
            var baseline = core.Event(Remote, serial: 3) with { On = next.Self };
            core.Observe(baseline, inside: true);
            core.Empty();
            Check(core.Send(old, api) == null && api.Calls.Count == 0);
            core.Observe(baseline with { Serial = 4 }, inside: true);
            Check(core.Pop(afterDps: true).Serial == 4);
        }
        var reloaded = Open();
        var provider = new Api { OnProfile = reloaded.Reset };
        reloaded.Observe(reloaded.Event(Local));
        Check(reloaded.Send(reloaded.Pop(), provider) == null);
        Check(provider.Writes.Count == 0 && reloaded.Epoch == 0);
    }

    private static void Lifetime() {
        Check(CorruptionEvents.LifetimeMs == 500);
        var core = Open();
        var api = new Api();
        core.Observe(core.Event(Impact, T + 1));
        core.Empty();
        core.Observe(core.Event(Impact));
        core.Empty(T + 501);
        core.Packet(0);
        core.Packet(1);
        core.Empty(T + 501);
        core.Packet(2, at: T + 501);
        core.Confirm(core.Pop(T + 1001, afterDps: true));
        core.Empty(T + 1002);
        core.Observe(core.Event(Local, T + 1002));
        var held = core.Pop(T + 1002);
        Check(core.Send(held, api, T + 1503) == null && api.Calls.Count == 0);
        core.Observe(core.Event(Local, T + 1503));
        Check(core.Send(core.Pop(T + 2003), api, T + 2003) == "已同步本人高潮");
    }

    private static void CummyAndPartner() {
        var core = Open(allowBreed: false);
        core.Packet(0);
        core.Packet(1);
        core.Open(Session, true);
        core.Packet(1);
        core.Empty();
        core.Packet(2);
        core.Confirm(core.Pop(afterDps: true));
        core.Open(Session, false);
        core.Empty();
        foreach(var (absent, partner, home) in new[] { (false, "Partner", "WorldB"), (true, "", "WorldB"), (true, "Partner", "") }) {
            core = Open();
            var api = new Api { Absent = absent };
            Check(core.Send(core.Confirmed(), api, partner: partner, home: home) == "已跳过受孕判定");
            Check(api.Writes.Count == 0 && api.Calls.Contains("CummyAbsent") == !absent);
            api.Absent = true;
            core.Packet(1);
            core.Empty();
        }
    }

    private static void ProfileGuards() {
        foreach(var (state, reason) in new[] {
            (Active with { Ready = false }, "角色未就绪"), (Active with { Paused = true }, "已暂停"),
            (Active with { Hidden = true }, "已隐藏"), (Active with { Name = "Other" }, "角色不匹配"),
            (Active with { World = "WorldB" }, "角色不匹配") }) {
            var core = Open();
            var api = new Api { State = state };
            var remote = core.Confirmed();
            core.Observe(core.Event(Impact));
            Check(core.Send(remote, api) == reason);
            Check(api.Calls.SequenceEqual(["Profile"]) && core.Epoch == 0);
            core.Open(Session, true);
            core.Empty();
        }
        foreach(var (name, world) in new[] { ("", "WorldA"), ("Local", "") }) {
            var core = Open();
            var api = new Api { State = Active with { Name = name, World = world } };
            core.Observe(core.Event(Local));
            Check(core.Send(core.Pop(), api, name: name, world: world) == "角色不匹配");
            Check(api.Writes.Count == 0 && core.Epoch == 0);
        }
    }

    private static void RejectionConsumesAttempt() {
        foreach(var (result, message) in new[] { ("not-allowed", "当前角色未授权"), ("paused", "已暂停"),
            ("hidden", "已隐藏"), ("limited", "达到频率上限"), ("error", "接口不可用"), ("unknown", "未执行") }) {
            var core = Open();
            var api = new Api { Result = result };
            Check(core.Send(core.Confirmed(), api) == message);
            core.Packet(1);
            core.Empty();
            Check(api.Writes.Count == 1);
        }
        var local = Open();
        var denied = new Api { Result = "not-allowed" };
        local.Observe(local.Event(Local));
        Check(local.Send(local.Pop(), denied) == "当前角色未授权");
        local.Observe(local.Event(Local, T + 499));
        local.Empty(T + 499);
        Check(denied.Writes.Count == 1);
    }

    private static void ExceptionClearsPending() {
        foreach(var operation in new[] { "Profile", "CummyAbsent", "Breed", "Climax", "Arousal" }) {
            var core = Open();
            var api = new Api { ThrowAt = operation };
            LinkEvent e;
            if(operation is "Climax" or "Arousal") {
                core.Observe(core.Event(operation == "Climax" ? Local : Impact));
                e = core.Pop();
            } else e = core.Confirmed();
            core.Observe(core.Event(Impact));
            Check(core.Send(e, api) == "接口不可用" && core.Epoch == 0);
            Check(api.Calls.Last() == operation && api.Calls.Count(x => x == operation) == 1);
            Check(api.Writes.Count == (operation is "Profile" or "CummyAbsent" ? 0 : 1));
            core.Open(Session, true);
            core.Packet(1);
            if(operation == "Arousal") core.Observe(core.Event(Impact));
            core.Empty();
        }
    }

    private static void ArousalWindow() {
        var core = Open();
        var api = new Api();
        foreach(var kind in new[] { Impact, Slap }) {
            core.Observe(core.Event(kind), replay: true);
            core.Observe(core.Event(kind) with { Peer = null });
            core.Observe(core.Event(kind) with { From = Self });
            core.Observe(core.Event(kind) with { On = 3 });
        }
        core.Observe(core.Event(Slap, serial: 0));
        core.Empty();
        core.Observe(core.Event(Slap));
        core.Observe(core.Event(Slap));
        core.Observe(core.Event(Impact));
        const long sent = T + 200;
        Check(core.Send(core.Pop(sent), api, sent) == "兴奋度 +1");
        var overlap = core.Pop(sent);
        Check(overlap.Kind == Impact && core.Send(overlap, api, sent) == null);
        core.Empty(sent);
        Check(api.Writes.Single() == ("Arousal", Caller, 1d, "", ""));
        Check(api.Calls.SequenceEqual(["Profile", "Arousal"]));
        core.Observe(core.Event(Slap, sent + 4999, 2));
        core.Observe(core.Event(Impact, sent + 4999));
        core.Empty(sent + 4999);
        core.Observe(core.Event(Slap, sent + 5000, 2));
        core.Observe(core.Event(Slap, sent + 5000, 1));
        core.Empty(sent + 5000);
        api.Result = "limited";
        core.Observe(core.Event(Impact, sent + 5000) with { From = Self, On = Actor });
        Check(core.Send(core.Pop(sent + 5000), api, sent + 5000) == "达到频率上限");
        core.Reset();
        core.Open(Session, true);
        core.Observe(core.Event(Slap, sent + 9999, 3));
        core.Empty(sent + 9999);
        api.Result = null;
        core.Observe(core.Event(Slap, sent + 10000, 4));
        Check(core.Send(core.Pop(sent + 10000), api, sent + 10000) == "兴奋度 +1");
        Check(api.Writes.Count == 3 && api.Writes.All(x => x.Operation == "Arousal" && x.Value == 1));
    }

    // Additional stress case for the bounded per-peer history. No new key is added after reaching the limit.
    private static void SlapHistoryBoundary() {
        foreach(int count in new[] { 127, 128 }) {
            var core = Open();
            var api = new Api();
            var peers = Enumerable.Range(2, count).Select(i => new LinkPeer(new object(), i, (uint)i, $"peer{i}")).ToArray();
            var now = T;
            void SlapFrom(LinkPeer peer, int serial) {
                core.Observe(core.Event(Slap, now, serial) with { From = peer.Real, Peer = peer });
            }
            foreach(var peer in peers) {
                SlapFrom(peer, 1);
                Check(core.Send(core.Pop(now), api, now) == "兴奋度 +1");
                now += 5000;
            }
            SlapFrom(peers[0], 2);
            Check(core.Send(core.Pop(now), api, now) == "兴奋度 +1");
            now += 5000;
            SlapFrom(peers[1], 1);
            if(core.Take(now, false, out var duplicate))
                throw new InvalidOperationException($"{count} peers, duplicate {duplicate.Peer?.Ident} serial {duplicate.Serial} entered ready queue");
        }
    }

    public static int Main(string[] args) {
        List<Action> tests = [OpenAndClose, LocalMerge, RemoteSerials, IndependentPeers, DpsValidation, SharedCapacity,
            SessionAndProviderChanges, Lifetime, CummyAndPartner, ProfileGuards, RejectionConsumesAttempt,
            ExceptionClearsPending, ArousalWindow];
        if(args.Contains("--stress")) tests.Add(SlapHistoryBoundary);
        int failed = 0;
        foreach(var test in tests) {
            try { test(); Console.WriteLine($"PASS {test.Method.Name}"); }
            catch(Exception ex) { failed++; Console.Error.WriteLine($"FAIL {test.Method.Name} {ex}"); }
        }
        Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed");
        return failed == 0 ? 0 : 1;
    }
}
