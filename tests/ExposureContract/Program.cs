global using System;
global using System.Collections.Generic;
global using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Corruption.Core;
using GrabbySlappy;
using static GrabbySlappy.ExposureSupport;
using static GrabbySlappy.LinkKind;

internal static class Program {
    private const long T = 10000;
    private const int Self = 11, Real = 22, Display = 33;
    private const string Plugin = "GrabbySlappyUI", Name = "合成 来源", World = "测试世界乙";
    private const LinkOption Both = LinkOption.Breed | LinkOption.Exposure;
    private static readonly LinkProfile LocalProfile = new(true, "合成 本机", "测试世界甲", false, false);
    private static readonly string[] Fields = ["v", "plugin", "eventId", "kind", "sourceName", "sourceWorld",
        "part", "remainingSeconds", "allowBreed"];

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? condition = null,
        [CallerLineNumber] int line = 0) {
        if(!ok) throw new InvalidOperationException($"line {line} / {condition}");
    }

    // Keep assertions outside Dispatch, which catches exceptions from all API calls.
    private sealed class Api : ICorruptionApi {
        internal LinkProfile State = LocalProfile;
        internal ExposureSupport Support = V1;
        internal bool Cummy, ThrowReport;
        internal string Reply = "accepted";
        internal int Probes, OtherWrites;
        internal readonly List<string> Reports = [];
        internal readonly List<(string Name, string World, string Plugin, double Factor)> Breeds = [];
        public LinkProfile Profile() => State;
        public bool CummyAbsent() => !Cummy;
        public ExposureSupport ExposureApi() { Probes++; return Support; }
        public string ReportExposure(string json) {
            Reports.Add(json);
            if(ThrowReport) throw new TimeoutException();
            return Reply;
        }
        public string Breed(string name, string world, string plugin, double factor) {
            Breeds.Add((name, world, plugin, factor));
            return "bred";
        }
        public string Climax(string plugin) { OtherWrites++; return "climaxed"; }
        public string Arousal(double amount, string plugin) { OtherWrites++; return "ok"; }
        internal void Counts(int reports = 0, int breeds = 0) {
            if(Reports.Count != reports || Breeds.Count != breeds || OtherWrites != 0)
                throw new InvalidOperationException($"expected Report/Breed/other {reports}/{breeds}/0, got {Reports.Count}/{Breeds.Count}/{OtherWrites}");
            Check(Breeds.All(b => b == (Name, World, Plugin, 1d)));
        }
    }

    private sealed class Fixture {
        internal readonly CorruptionEvents Events = new();
        internal readonly Api Api = new();
        private readonly LinkPeer peer = new(new object(), Real, 44, "synthetic-pair-id");
        private readonly LinkSession session;
        internal Fixture(ExposureSupport support = V1, LinkOption options = Both, bool allowed = true) {
            session = new(55, 66, 77, Self, 88, options);
            Api.Support = support;
            Open(allowed);
        }
        internal void Open(bool allowed = true) => Events.Open(session, allowed,
            session.Options.HasFlag(LinkOption.Exposure) ? Api.Support : Unknown);
        internal void Packet(int serial, bool inside = true, bool replay = false) =>
            Events.Observe(new(Events.Epoch, T, Remote, Real, Self, Peer: peer, Serial: serial), inside, replay);
        internal void State(LinkKind kind, int which = 0) => Events.Observe(new(Events.Epoch, T, kind, Self, Self, which));
        internal LinkEvent Take(bool candidate = false, long now = T) {
            Check(Events.Take(now, candidate, out var e));
            return e;
        }
        internal void Empty() {
            Check(!Events.Take(T, true, out _) && !Events.Take(T, false, out _));
        }
        internal LinkEvent Inside(int which = 0, int serial = 1) {
            Packet(serial - 1);
            Packet(serial);
            var start = Take(true);
            Check(start.Kind == Remote && start.Serial == serial);
            Check(CorruptionEvents.UniqueTarget<int>([(Display, Self, which, 0)], Display, Self, which));
            Events.Confirm(start with { Which = which, Display = Display });
            return Take();
        }
        internal string? Send(LinkEvent e, string name = Name, string world = World) =>
            Events.Dispatch(e, e.At, Api, LocalProfile.Name, LocalProfile.World, name, world);
        internal void ReportTwice(LinkEvent e, string kind, string part, bool breed = false, string? expected = "已同步痕迹状态") {
            var result = Send(e);
            Send(e);
            Api.Counts(reports: 1);
            Verify(Api.Reports.Single(), e, kind, part, breed, kind == "creampie" ? 60 : 0);
            Check(result == expected);
        }
    }

    private static string Encode(LinkEvent e, long elapsed = 0) =>
        ExposureJson.Encode(e, Name, World, true, e.At + elapsed) ?? throw new InvalidOperationException("Encode returned null");

    // The receiver supplies defaults for some fields. Check the raw sender envelope independently.
    private static void Verify(string json, LinkEvent e, string kind, string part, bool breed, int seconds) {
        Check(Encoding.UTF8.GetByteCount(json) <= 2048);
        using var doc = JsonDocument.Parse(json);
        var obj = doc.RootElement;
        Check(obj.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).SequenceEqual(Fields.Order(StringComparer.Ordinal)));
        var id = obj.GetProperty("eventId").GetString()!;
        Check(id == e.Ticket!.Id && id.Length is > 0 and <= 96);
        Check(id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':'));
        var source = kind is "layer" or "creampie";
        var expected = new ExposureEvent(Plugin, id, kind, source ? Name : "", source ? World : "", part, seconds, breed);
        Check(obj.GetProperty("v").GetInt32() == 1 && obj.GetProperty("plugin").GetString() == Plugin);
        Check(obj.GetProperty("kind").GetString() == kind && obj.GetProperty("part").GetString() == part);
        Check(obj.GetProperty("sourceName").GetString() == expected.SourceName && obj.GetProperty("sourceWorld").GetString() == expected.SourceWorld);
        Check(obj.GetProperty("remainingSeconds").GetInt32() == seconds && obj.GetProperty("allowBreed").GetBoolean() == breed);
        Check(ExposureEvent.TryParse(json, out var actual) && actual == expected);
    }

    private static void LayerContact(string part) {
        var f = new Fixture();
        f.Packet(0);
        f.Packet(1, inside: false);
        var start = f.Take(true) with { Display = Display };
        Check(start.Kind == Burst && EncodeInvalid(start));
        var burst = new ExposureBurst(start);
        Check(burst.Contact(Real, Self, start.Epoch, T, part) == null);
        Check(burst.Contact(Display, Real, start.Epoch, T, part) == null);
        Check(burst.Contact(Display, Self, start.Epoch + 1, T, part) == null);
        f.Empty();
        var hit = burst.Contact(Display, Self, start.Epoch, T + 1200, part)!.Value;
        Check(hit.Ticket == start.Ticket && burst.Contact(Display, Self, start.Epoch, T + 1201, part) == null);
        f.Events.Observe(hit);
        f.ReportTwice(f.Take(now: hit.At), "layer", part);
        f.Empty();
    }

    private static bool EncodeInvalid(LinkEvent e) => ExposureJson.Encode(e, Name, World, true, e.At) == null;

    private static void StableIdAndTime() {
        var f = new Fixture();
        var e = f.Inside();
        foreach(var (ms, seconds) in new[] { (0, 60), (999, 60), (1000, 59), (59999, 1) })
            Verify(Encode(e, ms), e, "creampie", CreampieAim.Pussy, true, seconds);
        Check(ExposureJson.Encode(e, Name, World, true, e.At + 60000) == null);
        f.ReportTwice(e, "creampie", CreampieAim.Pussy, true);
        Check(Encode(e) == f.Api.Reports.Single());
        var next = f.Inside(serial: 2);
        Check(next.Ticket!.Id != e.Ticket!.Id);
        Check(f.Send(next) == "已同步痕迹状态");
        f.Api.Counts(2);
        Verify(f.Api.Reports.Last(), next, "creampie", CreampieAim.Pussy, true, 60);
    }

    private static void InvalidInputs() {
        foreach(var bad in new[] { "", " 名", "名 ", "名@区", "名|区", "名/区", "名\\区", "名:区", "名\n字", "名\u200B字", new string('名', 65) }) {
            foreach(bool isName in new[] { true, false }) {
                var f = new Fixture();
                f.Send(f.Inside(), isName ? bad : Name, isName ? World : bad);
                f.Api.Counts();
            }
        }
        var sample = new Fixture().Inside();
        var max = new string('合', 64);
        Check(ExposureEvent.TryParse(ExposureJson.Encode(sample, max, max, true, T), out var parsed) && parsed.SourceName == max && parsed.SourceWorld == max);
        foreach(var which in new[] { -1, 2 }) {
            Check(EncodeInvalid(sample with { Which = which }));
            Check(EncodeInvalid(sample with { Kind = DripEnd, Which = which }));
        }
        foreach(var bad in new[] { CummyParts.FullBody, "CH", "unknown", CreampieAim.Ass, new string('a', 2049) })
            Check(EncodeInvalid(sample with { Kind = Layer, Part = bad }));
        var tooLarge = new Fixture();
        tooLarge.Send(tooLarge.Inside(), new string('名', 2049));
        tooLarge.Api.Counts();
    }

    private static void ParserBoundaries() {
        var json = Encode(new Fixture().Inside());
        foreach(var (key, value) in new (string, JsonNode)[] {
            ("v", 2), ("plugin", "GrabbySlappy"), ("eventId", new string('a', 97)), ("eventId", "测试"),
            ("kind", "Creampie"), ("part", CreampieAim.Pussy.ToUpperInvariant()), ("part", CreampieAim.Ass),
            ("sourceName", ""), ("sourceWorld", ""), ("remainingSeconds", 0), ("remainingSeconds", 61),
            ("allowBreed", "true"), ("xp", 1) }) {
            var bad = JsonNode.Parse(json)!.AsObject();
            bad[key] = value;
            Check(!ExposureEvent.TryParse(bad.ToJsonString(), out _), $"receiver accepted invalid {key}={value}");
        }
        Check(!ExposureEvent.TryParse("{\"v\":1," + json[1..], out _));
        Check(!ExposureEvent.TryParse(json.Replace("\"plugin\"", "\"Plugin\""), out _));
        var raw = JsonNode.Parse(json)!.AsObject();
        raw["eventId"] = new string('a', 96);
        raw["sourceName"] = "NameMarker";
        var localized = raw.ToJsonString().Replace("NameMarker", Name);
        var limit = localized + new string(' ', 2048 - Encoding.UTF8.GetByteCount(localized));
        Check(limit.Length < 2048 && ExposureEvent.TryParse(limit, out _));
        Check(!ExposureEvent.TryParse(limit + " ", out _));
    }

    private static void ReplayAndReload() {
        var f = new Fixture();
        f.Packet(7);
        f.Packet(8, replay: true);
        f.Packet(8);
        f.Packet(6);
        f.Packet(9, inside: false, replay: true);
        f.Packet(9, inside: false);
        f.Empty();
        var old = f.Inside(serial: 10);
        f.State(Clean);
        f.Packet(11);
        f.Events.Reset();
        f.Open();
        Check(f.Events.Epoch != old.Epoch);
        f.Empty();
        f.Packet(11);
        f.Empty();
        var fresh = f.Inside(serial: 12);
        Check(f.Send(old) == null && old.Ticket!.Id != fresh.Ticket!.Id);
        f.Api.Counts();
        f.ReportTwice(fresh, "creampie", CreampieAim.Pussy, true);
        f.Packet(12);
        f.Empty();
    }

    private static void RouteChange() {
        foreach(var (from, to) in new[] { (V1, Missing), (V1, Unknown), (Missing, V1), (Missing, Unknown) }) {
            var f = new Fixture(from);
            var e = f.Inside();
            f.Api.Support = to;
            f.Send(e);
            f.Api.Support = from;
            f.Send(e);
            f.Api.Counts();
        }
    }

    private static void NoExtensionWrites(ExposureSupport support, LinkOption options, bool allowed) {
        var f = new Fixture(support, options, allowed);
        f.Packet(0);
        f.Packet(1);
        f.Empty();
        f.Packet(2, inside: false);
        f.State(Reset);
        f.State(Clean);
        f.State(DripEnd);
        f.Empty();
        f.Api.Counts();
    }

    private static void BreedOnly() {
        var f = new Fixture(V1, LinkOption.Breed);
        f.Send(f.Inside());
        f.Packet(1);
        f.Packet(2, inside: false);
        f.State(Clean);
        f.State(DripEnd);
        f.State(Reset);
        f.Empty();
        Check(f.Api.Probes == 0);
        f.Api.Counts(breeds: 1);
    }

    // Explicit robustness probe beyond the normal one-dispatch-per-dequeue caller.
    private static void BreedOnlyDoubleDispatch() {
        var f = new Fixture(V1, LinkOption.Breed);
        var same = f.Inside();
        f.Send(same);
        f.Api.Counts(breeds: 1);
        f.Send(same);
        f.Api.Counts(breeds: 1);
    }

    private static int Main() {
        int total = 0, failures = 0;
        void Run(string label, Action test) {
            total++;
            try { test(); Console.WriteLine($"PASS {label}"); }
            catch(Exception ex) { failures++; Console.Error.WriteLine($"FAIL {label} / {ex.Message}"); }
        }
        Run("stable ID, distinct starts, 1..60 seconds, v1 + Breed", StableIdAndTime);
        Run("Chinese identity and invalid sender values", InvalidInputs);
        Run("real parser / strict keys, ID, case, UTF-8 2048/2049", ParserBoundaries);
        foreach(var part in new[] { "", CummyParts.Butt, "ch", "bk", "st" })
            Run($"layer '{part}' / first contact only", () => LayerContact(part));
        foreach(var (which, part) in new[] { (0, CreampieAim.Pussy), (1, CreampieAim.Ass) }) {
            Run($"creampie {part}", () => {
                var f = new Fixture();
                f.ReportTwice(f.Inside(which), "creampie", part, which == 0);
            });
            Run($"drip-end {part}", () => {
                var f = new Fixture();
                f.State(DripEnd, which);
                f.ReportTwice(f.Take(), "drip-end", part);
            });
        }
        foreach(var (kind, wire) in new[] { (Clean, "clean"), (Reset, "reset") })
            Run(wire, () => {
                var f = new Fixture();
                f.State(kind);
                f.ReportTwice(f.Take(), wire, "");
            });
        Run("Exposure only", () => {
            var f = new Fixture(options: LinkOption.Exposure);
            f.ReportTwice(f.Inside(), "creampie", CreampieAim.Pussy);
        });
        Run("Cummy installed throughout / status only", () => {
            var f = new Fixture(allowed: false);
            f.Api.Cummy = true;
            f.ReportTwice(f.Inside(), "creampie", CreampieAim.Pussy);
        });
        Run("Cummy present at open, then absent", () => {
            var f = new Fixture(allowed: false);
            var e = f.Inside();
            f.Open(true);
            f.ReportTwice(e, "creampie", CreampieAim.Pussy);
        });
        Run("Cummy present at dispatch", () => {
            var f = new Fixture();
            var e = f.Inside();
            f.Api.Cummy = true;
            f.ReportTwice(e, "creampie", CreampieAim.Pussy);
        });
        Run("missing extension / fallback once", () => {
            var f = new Fixture(Missing);
            var e = f.Inside();
            f.Send(e);
            f.Send(e);
            f.Api.Counts(breeds: 1);
        });
        Run("missing extension + Cummy", () => {
            var f = new Fixture(Missing);
            var e = f.Inside();
            f.Api.Cummy = true;
            f.Send(e);
            f.Api.Cummy = false;
            f.Send(e);
            f.Api.Counts();
        });
        Run("missing + no permission", () => NoExtensionWrites(Missing, Both, false));
        Run("unknown extension", () => NoExtensionWrites(Unknown, Both, true));
        Run("both disabled", () => NoExtensionWrites(V1, LinkOption.None, true));
        Run("route changes before dispatch", RouteChange);
        Run("first packet, replay, reload and stale queues", ReplayAndReload);
        Run("wrong local identity or blocked profile", () => {
            foreach(var state in new[] { LocalProfile with { World = World }, LocalProfile with { Name = Name },
                LocalProfile with { Hidden = true }, LocalProfile with { Paused = true }, LocalProfile with { Ready = false } }) {
                var f = new Fixture();
                f.Api.State = state;
                f.Send(f.Inside());
                Check(f.Events.Epoch == 0);
                f.Api.Counts();
            }
        });
        foreach(var (reply, message) in new[] { ("duplicate", "重复事件已忽略"), ("not-allowed", "接收端未授权"),
            ("invalid", "接收端拒绝数据"), ("ignored", "接收端已忽略"), ("unavailable", "痕迹接口不可用"),
            ("wrong-thread", "痕迹接口不可用"), ("error", "痕迹接口不可用") })
            Run($"{reply} / no retry or fallback", () => {
                var f = new Fixture();
                f.Api.Reply = reply;
                f.ReportTwice(f.Inside(), "creampie", CreampieAim.Pussy, true, message);
            });
        Run("Report throws after submission", () => {
            var f = new Fixture();
            f.Api.ThrowReport = true;
            f.ReportTwice(f.Inside(), "creampie", CreampieAim.Pussy, true, "接口不可用");
            Check(f.Events.Epoch == 0);
        });
        Run("Breed only / no Report or probe, repeated packet", BreedOnly);
        Run("Breed only / direct double Dispatch on one dequeued event", BreedOnlyDoubleDispatch);
        Console.WriteLine($"ExposureContract {total - failures}/{total} passed");
        return failures == 0 ? 0 : 1;
    }
}
