using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;

enum Profile { Minimal, Both, Offsets, Denial }
record NativeState(bool Denied, bool Offsets, Vector3? Lips, Vector3 Turn, (float Side, float Out, float Raise)? Extra);

record Frame(int Cx, int Cl, bool Inside, bool Suppress = false, bool Neighbors = false);
// Null means no cl entry. False means one entry carrying inside=0.
record Outcome(int Cx, int Cl, bool Asked = false, bool? Inside = null);
record Step(Frame Frame, string Fragment, Outcome Expected);
record Style(float Thickness, float Amount, float Min, float Max, float RopeMin, float RopeMax,
             bool Drops, float Spread, Vector3 Color, float Solid, bool Splats);
record DpsPacket(string Links, float Speed, int Seq, int Seen, (int, Vector3, uint, Vector3)? Aim,
                 string? Group, (float, float, float, bool)? Motion, Style? Style);
interface IWire {
    string Send(Frame frame, Profile profile = Profile.Minimal);
    string SendDps(Frame frame, float speed, int seq, bool active, string[] group);
    DpsPacket ReadDps();
    Outcome Receive(JsonElement d);
    NativeState ReadNative(string context);
}

static class Program {
    static readonly Func<IWire>[] Versions = [
        () => new Upstream1273(), () => new OldUI1274(),
        () => new Upstream1287(), () => new Main1287(),
        () => new UI1275(), () => new UI1288(),
        () => new Upstream1297(), () => new Main1297(), () => new UI1298(),
        () => new Main1356(), () => new NewUI(),
    ];

    // Each series binds a fresh remote. Expected texts and outcomes are independent
    // of the implementations, including when all versions agree on the same mistake.
    static readonly Step[][] Series = [
        [
            new(new(0, 0, true), "", new(0, 0)),
            new(new(1, 0, true), ",\"cx\":1", new(1, 0, true)),
            new(new(1, 0, false), ",\"cx\":1", new(1, 0)),
            new(new(1, 1, false), ",\"cx\":1,\"cl\":[1,0]", new(1, 1, false, false)),
            new(new(1, 1, true), ",\"cx\":1,\"cl\":[1,1]", new(1, 1)),
            new(new(1, 2, true), ",\"cx\":1,\"cl\":[2,1]", new(1, 2, false, true)),
            new(new(9, 2, true), ",\"cx\":9,\"cl\":[2,1]", new(9, 2, true)),
            new(new(9, 12, false), ",\"cx\":9,\"cl\":[12,0]", new(9, 12, false, false)),
            new(new(21, 35, true), ",\"cx\":21,\"cl\":[35,1]", new(21, 35, true, true)),
            new(new(21, 35, true), ",\"cx\":21,\"cl\":[35,1]", new(21, 35)),
        ],
        [
            new(new(3, 7, true), ",\"cx\":3,\"cl\":[7,1]", new(3, 7)),
            new(new(3, 7, true), ",\"cx\":3,\"cl\":[7,1]", new(3, 7)),
            new(new(4, 8, false), ",\"cx\":4,\"cl\":[8,0]", new(4, 8, true, false)),
            // After a nonzero packet omission resets cx but preserves the cl baseline.
            new(new(0, 0, false), "", new(0, 8)),
            new(new(0, 8, true), ",\"cl\":[8,1]", new(0, 8)),
            new(new(0, 9, true), ",\"cl\":[9,1]", new(0, 9, false, true)),
        ],
        [
            new(new(0, 5, false), ",\"cl\":[5,0]", new(0, 5)),
            new(new(1, 6, true, Neighbors: true), ",\"fd\":[4,1,0],\"hd\":[5,2,1],\"cx\":1,\"cl\":[6,1]", new(1, 6, true, true)),
            new(new(2, 7, true, Suppress: true), ",\"cx\":2", new(2, 6, true)),
        ],
        [
            new(new(4, 0, false), ",\"cx\":4", new(4, 0)),
            new(new(4, 1, true), ",\"cx\":4,\"cl\":[1,1]", new(4, 1, false, true)),
        ],
    ];

    static bool Current(IWire wire) => wire is Main1356 or NewUI;
    static bool Modern(IWire wire) => wire is Upstream1297 or Main1297 or UI1298 || Current(wire);

    // Keep both hn properties in native order. Deserializing to a dictionary loses the offsets.
    static void NativePacket(IWire sender, IWire receiver, Profile profile, Step step) {
        var context = $"{sender.GetType()} -> {receiver.GetType()} {profile} {step.Frame}";
        var extended = Modern(sender) && profile == Profile.Both;
        var holdKey = sender is NewUI ? "hnd" : "hn";
        var expected = "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[]" +
            ",\"cys\":[[\"a\",0,0],[\"b\",1,2,[1,0.25,0,0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0.125,-0.5,1]]]" +
            (extended ? ",\"cyr\":[[\"b\",12.3,-45,200]]" : "") +
            (profile != Profile.Denial ? $",\"{holdKey}\":[0.25,-0.25,0.5,-0.5,0.75,-0.75,123.5]" : "") +
            (profile != Profile.Offsets ? ",\"hn\":[\"mine\"]" : "") + FragmentFor(sender, step.Fragment, step.Frame.Suppress) +
            ",\"pb\":[1,50,75,1],\"pp\":1,\"ps\":0.6,\"pd\":[1,0,1,8,0,1,22,66,1" +
            (Modern(sender) ? ",48,-1.25,2.5]" : "]") +
            (extended ? ",\"lpo\":[0.0123,-0.025,0.03]" : "") + "}}";
        var wire = sender.Send(step.Frame, profile);
        if (wire != expected) throw new Exception($"{context}: expected {expected}, got {wire}");
        using var packet = JsonDocument.Parse(wire);
        var outcome = receiver.Receive(packet.RootElement.GetProperty("d"));
        if (outcome != step.Expected) throw new Exception($"{context}: expected {step.Expected}, got {outcome}");

        var readsBoth = receiver is OldUI1274 or UI1275 or UI1288 or UI1298 or NewUI;
        var seesOffsets = sender is NewUI
            ? profile != Profile.Denial && receiver is NewUI
            : profile == Profile.Offsets || (profile == Profile.Both && readsBoth);
        var seesExtensions = extended && Modern(receiver);
        var want = new NativeState(profile != Profile.Offsets, seesOffsets,
            seesExtensions ? new Vector3(0.0123f, -0.025f, 0.03f) : null,
            seesExtensions ? new Vector3(12.3f, -45, 180) : default,
            !Modern(receiver) ? null : Modern(sender) ? (48, -1.25f, 2.5f) : (35, 0, 0));
        var got = receiver.ReadNative(context);
        if (got != want) throw new Exception($"{context}: expected {want}, got {got}");
    }

    static readonly Step Repeat = new(new(1, 1, true), ",\"cx\":1,\"cl\":[1,1]", new(1, 1));
    static readonly (Profile Profile, Step Step)[] NativeSeries = [
        (Profile.Both, new(new(0, 0, false), "", new(0, 0))),
        (Profile.Both, new(Repeat.Frame, Repeat.Fragment, new(1, 1, true, true))),
        (Profile.Both, Repeat), (Profile.Offsets, Repeat), (Profile.Denial, Repeat),
        (Profile.Both, Repeat),
    ];

    static int EdgeCases() {
        var wire = new Main1297().Send(Repeat.Frame, Profile.Both);
        int packets = 0;
        void Check(IWire receiver, string input, NativeState expected) {
            using var packet = JsonDocument.Parse(input);
            var context = $"{receiver.GetType()} edge case {++packets}";
            var outcome = receiver.Receive(packet.RootElement.GetProperty("d"));
            var actual = receiver.ReadNative(context);
            if (outcome != Repeat.Expected || actual != expected)
                throw new Exception($"{context}: expected {expected}, got {actual} and {outcome}");
        }
        // Transitional pd layouts provide side alone. Both offsets require 12 entries.
        foreach (var receiver in Versions.Select(create => create()).Where(Modern)) {
            var expected = new NativeState(true, receiver is UI1298 or NewUI, new(0.0123f, -0.025f, 0.03f), new(12.3f, -45, 180), (48, 0, 0));
            Check(receiver, wire.Replace(",48,-1.25,2.5]", ",48]"), expected);
            Check(receiver, wire.Replace(",48,-1.25,2.5]", ",48,-1.25]"), expected);
            Check(receiver, wire.Replace(",48,-1.25,2.5]", ",200,-7,8]"), expected with { Extra = (180, -5, 5) });
        }
        // The UI must distinguish seven IDs from seven numbers, even with malformed extensions.
        var ui = new NewUI();
        var seven = wire.Replace("[\"mine\"]", "[\"a\",\"b\",\"c\",\"mine\",\"d\",\"e\",\"f\"]");
        var normal = new NativeState(true, true, new(0.0123f, -0.025f, 0.03f), new(12.3f, -45, 180), (48, -1.25f, 2.5f));
        Check(ui, seven, normal);
        Check(ui, seven.Replace("0.0123,-0.025,0.03", "null,0,0").Replace("12.3,-45,200", "0,false,0"),
            normal with { Lips = null, Turn = default });
        Check(ui, seven.Replace(",\"hn\":[0.25,-0.25,0.5,-0.5,0.75,-0.75,123.5]", "")
                       .Replace("0.0123,-0.025,0.03", "1,0,0"), normal with { Offsets = false, Lips = new(0.06f, 0, 0) });
        return packets;
    }

    static readonly Style BaselineStyle = new(1.5f, 2.25f, .25f, 1, .5f, 1, true, .75f, new(.25f, .5f, .875f), .6f, false);
    static readonly (int, Vector3, uint, Vector3) Aim = (1, new(1.234f, -2.125f, 3), uint.MaxValue, new(.1251f, -.25f, .5f));
    const string Jiggle = ""","jg":[1,2,1,0.5],"jgd":[0.1,0.3],"jgs":[0,1,2,3],"mo":[1,20,0,0.1,0.2,0,0,1,0,0,1,0,40,0.1,0.5,0,50,0.04,0,1],"ho":[1,1,1,1],"hg":[0,1],"bf":0.5""";
    static string JiggleFor(IWire wire) => wire is NewUI ? Jiggle.Replace("0,1],\"ho\"", "0,1,0,0],\"ho\"") : Jiggle;
    const string FluidText = ",\"lq\":[0,0,0,0,0,0,0,0,0,0,0,0,1,1,0,0,0,0,1,1,0]";
    static string FragmentFor(IWire sender, string fragment, bool suppress = false) {
        if(sender is not NewUI || suppress) return fragment;
        if(fragment.Length == 0) return FluidText;
        var at = fragment.IndexOf(",\"cx\"", StringComparison.Ordinal);
        if(at < 0) at = fragment.IndexOf(",\"cl\"", StringComparison.Ordinal);
        return at >= 0 ? fragment[..at] + FluidText + fragment[at..] : fragment + FluidText;
    }
    static string DspFieldFor(IWire sender, float input, string speed) {
        if(sender is not NewUI) return speed.Length == 0 ? "" : ",\"dsp\":" + speed;
        return ",\"dsp\":" + (speed.Length > 0 ? speed : Math.Clamp(input, 0f, 4f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
    }
    const string StyleText = ",\"cs\":[1.5,2.25,0.25,1,0.5,1,1,0.75,0.25,0.5,0.875,0.6]";
    const string AimText = ",\"cla\":[1,1.234,-2.125,3,4294967295,0.1251,-0.25,0.5]";

    static void CheckDps(IWire receiver, string context, string json, Outcome counters, DpsPacket expected) {
        using var doc = JsonDocument.Parse(json);
        var outcome = receiver.Receive(doc.RootElement);
        var actual = receiver.ReadDps();
        if (outcome != counters || actual != expected)
            throw new Exception($"{context} -> {receiver.GetType()}: expected {counters} {expected}, got {outcome} {actual}");
    }

    static int DpsSeries(IWire sender, IWire receiver) {
        int count = 0;
        void Send(IWire from, float input, string speed, bool active, Outcome counters) {
            var current = Current(from);
            var both = current && Current(receiver);
            var seq = 11 + count++;
            var groupKey = from is NewUI ? "cgr" : "cg";
            var body = "{\"v\":1,\"h\":[]" + (current && active
                ? ",\"dp\":[\"mine\",5,1],\"dpm\":[[\"mine\",5,1],[\"other\",4,0]]"
                : ",\"dp\":[\"other\",4,0],\"dpm\":[[\"other\",4,0]]") + JiggleFor(from) +
                (current ? active ? ",\"tj\":[1.25,2.5,-0.025,1]" : ",\"tj\":[1.25,2.5,-0.025,0]" : "") +
                DspFieldFor(from, input, speed) + $",\"dsq\":{seq}" +
                FragmentFor(from, counters.Cl == 0 ? "" : Repeat.Fragment) +
                (current && active ? AimText + $",\"{groupKey}\":[\"a-_\",\"b+/=\"]" : "") + StyleText +
                (current && active ? ",\"csp\":1" : "") + "}";
            var wire = from.SendDps(new(counters.Cx, counters.Cl, true), input, seq, active,
                active ? ["", "a-_", "invalid\"", "b+/=", "a-_", new string('x', 129)] : []);
            var expected = "{\"t\":\"state\",\"d\":" + body + "}";
            if (wire != expected) throw new Exception($"{from.GetType()} expected {expected}, got {wire}");
            using var doc = JsonDocument.Parse(wire);
            var readSpeed = speed.Length == 0 ? 1 : Math.Clamp(input, 0, both ? 4 : 2);
            var seesGroup = active && (from is NewUI ? receiver is NewUI : both);
            CheckDps(receiver, $"{from.GetType()} #{seq}", doc.RootElement.GetProperty("d").GetRawText(), counters,
                new(both && active ? "mine/5/True,other/4/False" : "other/4/False", readSpeed, seq, 11,
                    both && active ? Aim : null, seesGroup ? "a-_,b+/=" : null,
                    both ? (1.25f, 2.5f, -.025f, active) : null, BaselineStyle with { Splats = both && active }));
        }
        Send(sender, 1.004f, "", false, new(0, 0));
        Send(sender, 4.75f, Current(sender) ? "4" : "2", true, new(1, 1, true, true));
        Send(sender, 3.25f, Current(sender) ? "3.25" : "2", true, Repeat.Expected);
        Send(Current(sender) ? new UI1298() : new Main1356(), 4, Current(sender) ? "2" : "4", true, Repeat.Expected);
        Send(sender, -1, "0", false, Repeat.Expected);
        return count;
    }

    static int DpsEdges() {
        int count = 0;
        foreach (var create in Versions) {
            var peer = create();
            var empty = new DpsPacket("", 1, -1, -1, null, null, null, null);
            void Check(string fields, DpsPacket want) => CheckDps(peer, $"edge {++count}", "{" + fields + "}", new(0, 0), want);
            Check("\"dp\":[\"mine\",5,1],\"dsp\":8", empty with { Links = Current(peer) ? "mine/5/True" : "", Speed = Current(peer) ? 4 : 2 });
            Check("\"dpm\":[[\"bad\",6],[\"bad\",-1],[\"ok\",2],[\"ok\",2]],\"dsp\":-1", empty with { Links = "ok/2/False", Speed = 0 });
            Check("\"dsp\":1e100,\"cs\":[1.5,2.25,0.25,1,0.5,1,1,0.75],\"csp\":1", empty with {
                Style = BaselineStyle with { Color = new(.93f, .93f, .9f), Solid = .5f, Splats = Current(peer) } });
            Check("\"csp\":1", empty);
            Check("\"dp\":[\"mine\",0,2]", empty with { Links = peer is NewUI ? "" : "mine/0/False" });
            if (!Current(peer)) continue;
            const string prefix = "\"jg\":[1,2,1,0.5],\"tj\":";
            Check(prefix + "[3,-1]", empty with { Motion = (2, 0, 0, false) });
            Check(prefix + "[-1,4,-1]", empty with { Motion = (0, 3, peer is NewUI ? -.1f : -.04f, false) });
            Check(prefix + "[1,2,1,1]", empty with { Motion = (1, 2, .04f, true) });
            Check(prefix + "[1,2,null,true]", empty with { Motion = (1, 2, 0, false) });
            Check(prefix + "[null,2]", empty);
            Check(prefix + "[1,1e100]", empty);
            Check("\"cg\":[0,\"\",\"ok\",null]" + AimText, empty with { Group = "ok", Aim = Aim });
            if (peer is NewUI) {
                Check("\"cgr\":[0,\"\",\"ok\",null]" + AimText, empty with { Group = "ok", Aim = Aim });
                Check("\"cg\":[0,0,0,0,0,0,0,0,1],\"cgr\":[\"ok\"]" + AimText, empty with { Group = "ok", Aim = Aim });
                Check("\"cg\":[0,0,0,0,0,0,0,0,1]", empty);
            }
            Check("\"cg\":[" + string.Join(',', Enumerable.Repeat("\"a\"", 17)) + "],\"cla\":[1,0,0,0,1,4,0,1]", empty);
            foreach (var invalid in new[] { "[1,2]", "[1,0,0,0,-1,0,0,0]", "[1,0,0,0,4294967296,0,0,0]", "[1,0,null,0,1,0,0,0]", "[1,1e500,0,0,1,0,0,0]" })
                Check("\"cla\":" + invalid, empty);
            Check("\"csp\":true" + StyleText, empty with { Style = BaselineStyle });
            string[] ids = [new string('x', 128), .. Enumerable.Range(1, 16).Select(i => $"id{i}")];
            var wire = create().SendDps(new(0, 0, false), 1, 0, true, ids);
            using var packet = JsonDocument.Parse(wire);
            var d = packet.RootElement.GetProperty("d");
            var sentGroupKey = peer is NewUI ? "cgr" : "cg";
            if (d.TryGetProperty("cla", out _) || !d.GetProperty(sentGroupKey).EnumerateArray().Select(e => e.GetString()).SequenceEqual(ids.Take(16)))
                throw new Exception($"{peer.GetType()} zero serial or group limit");
            var suppressed = create().SendDps(new(1, 1, true, Suppress: true), 1, 0, true, ids);
            var suppressedExpected = peer is NewUI
                ? "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[],\"dsp\":1,\"dsq\":0,\"cx\":1}}"
                : "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[],\"dsq\":0,\"cx\":1}}";
            if (suppressed != suppressedExpected) throw new Exception($"{peer.GetType()} suppression");
            count += 2;
        }
        return count;
    }

    static void Main() {
        int pairs = 0, totalPackets = 0;
        foreach (var makeSender in Versions) {
            var sender = makeSender();
            foreach (var makeReceiver in Versions) {
                int packets = 0;
                foreach (var series in Series) {
                    var receiver = makeReceiver();
                    foreach (var step in series) {
                        var context = $"{sender.GetType()} -> {receiver.GetType()} #{++packets} {step.Frame}";
                        var wire = sender.Send(step.Frame);
                        var expected = "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[]" + FragmentFor(sender, step.Fragment, step.Frame.Suppress) + "}}";
                        if (wire != expected) throw new Exception($"{context}: expected {expected}, got {wire}");
                        using var packet = JsonDocument.Parse(wire);
                        var result = receiver.Receive(packet.RootElement.GetProperty("d"));
                        if (result != step.Expected) throw new Exception($"{context}: expected {step.Expected}, got {result}");
                    }
                }
                var peer = makeReceiver();
                foreach (var (profile, step) in NativeSeries) NativePacket(sender, peer, profile, step);
                packets += NativeSeries.Length;
                // Same peer switches formats with unchanged counters. No stale turns, lips or pd tail.
                NativePacket(Modern(sender) ? new UI1288() : new Main1297(), peer, Profile.Both, Repeat);
                packets += DpsSeries(makeSender(), makeReceiver());
                pairs++;
                totalPackets += packets + 1;
                Console.WriteLine($"PASS {sender.GetType()} -> {peer.GetType()} ({packets} packets + 1 format switch)");
            }
        }
        int edges = EdgeCases() + DpsEdges();
        var observer = new NewUI();
        void Observe(string json, bool fresh, bool? inside) {
            using var doc = JsonDocument.Parse(json);
            var seen = observer.Receive(doc.RootElement);
            if(seen.Inside != inside || observer.Fresh != fresh) throw new Exception($"Wrong visual/observer boundary {json}");
            edges++;
        }
        Observe("{}", false, null);
        Observe("""{"cl":[1,2]}""", false, null);
        Observe("""{"cl":[1,1]}""", false, null);
        Observe("""{"cl":[2,1],"cla":[2,0,0,0,0,0,0,0]}""", false, true);
        Observe("""{"cl":[2,1]}""", false, null);
        Observe("""{"cl":[3,1],"cla":[2,0,0,0,0,0,0,0]}""", true, true);
        Observe("""{"cl":[4,0],"cla":[4,0,0,0,0,0,0,0]}""", true, false);
        Console.WriteLine($"PASS {Versions.Length} versions, {pairs} ordered pairs, {totalPackets} packets + {edges} edge cases");
    }
}
