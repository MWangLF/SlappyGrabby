using System;
using System.Numerics;
using System.Text.Json;

enum Profile { Minimal, Both, Offsets, Denial }
record NativeState(bool Denied, bool Offsets, Vector3? Lips, Vector3 Turn, (float Side, float Out, float Raise)? Extra);

record Frame(int Cx, int Cl, bool Inside, bool Suppress = false, bool Neighbors = false);
// Null means no cl entry. False means one entry carrying inside=0.
record Outcome(int Cx, int Cl, bool Asked = false, bool? Inside = null);
record Step(Frame Frame, string Fragment, Outcome Expected);
interface IWire {
    string Send(Frame frame, Profile profile = Profile.Minimal);
    Outcome Receive(JsonElement d);
    NativeState ReadNative(string context);
}

static class Program {
    static readonly Func<IWire>[] Versions = [
        () => new Upstream1273(), () => new OldUI1274(),
        () => new Upstream1287(), () => new Main1287(),
        () => new UI1275(), () => new UI1288(),
        () => new Upstream1297(), () => new Main1297(), () => new NewUI(),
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

    static bool Modern(IWire wire) => wire is Upstream1297 or Main1297 or NewUI;

    // Keep both hn properties in native order. Deserializing to a dictionary loses the offsets.
    static void NativePacket(IWire sender, IWire receiver, Profile profile, Step step) {
        var context = $"{sender.GetType()} -> {receiver.GetType()} {profile} {step.Frame}";
        var extended = Modern(sender) && profile == Profile.Both;
        var expected = "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[]" +
            ",\"cys\":[[\"a\",0,0],[\"b\",1,2,[1,0.25,0,0,0,1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0.125,-0.5,1]]]" +
            (extended ? ",\"cyr\":[[\"b\",12.3,-45,200]]" : "") +
            (profile != Profile.Denial ? ",\"hn\":[0.25,-0.25,0.5,-0.5,0.75,-0.75,123.5]" : "") +
            (profile != Profile.Offsets ? ",\"hn\":[\"mine\"]" : "") + step.Fragment +
            ",\"pb\":[1,50,75,1],\"pp\":1,\"ps\":0.6,\"pd\":[1,0,1,8,0,1,22,66,1" +
            (Modern(sender) ? ",48,-1.25,2.5]" : "]") +
            (extended ? ",\"lpo\":[0.0123,-0.025,0.03]" : "") + "}}";
        var wire = sender.Send(step.Frame, profile);
        if (wire != expected) throw new Exception($"{context}: expected {expected}, got {wire}");
        using var packet = JsonDocument.Parse(wire);
        var outcome = receiver.Receive(packet.RootElement.GetProperty("d"));
        if (outcome != step.Expected) throw new Exception($"{context}: expected {step.Expected}, got {outcome}");

        var readsBoth = receiver is OldUI1274 or UI1275 or UI1288 or NewUI;
        var seesExtensions = extended && Modern(receiver);
        var want = new NativeState(profile != Profile.Offsets, profile == Profile.Offsets || (profile == Profile.Both && readsBoth),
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
        foreach (IWire receiver in new IWire[] { new Upstream1297(), new Main1297(), new NewUI() }) {
            var expected = new NativeState(true, receiver is NewUI, new(0.0123f, -0.025f, 0.03f), new(12.3f, -45, 180), (48, 0, 0));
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
                        var expected = "{\"t\":\"state\",\"d\":{\"v\":1,\"h\":[]" + step.Fragment + "}}";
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
                pairs++;
                totalPackets += packets + 1;
                Console.WriteLine($"PASS {sender.GetType()} -> {peer.GetType()} ({packets} packets + 1 format switch)");
            }
        }
        int edges = EdgeCases();
        Console.WriteLine($"PASS {Versions.Length} versions, {pairs} ordered pairs, {totalPackets} packets + {edges} edge cases");
    }
}
