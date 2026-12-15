using System;
using System.Text.Json;

record Frame(int Cx, int Cl, bool Inside, bool Suppress = false, bool Neighbors = false);
// Null means no cl entry. False means one entry carrying inside=0.
record Outcome(int Cx, int Cl, bool Asked = false, bool? Inside = null);
record Step(Frame Frame, string Fragment, Outcome Expected);
interface IWire {
    string Send(Frame frame);
    Outcome Receive(JsonElement d);
}

static class Program {
    static readonly Func<IWire>[] Versions = [
        () => new Upstream1273(), () => new OldUI1274(),
        () => new Upstream1287(), () => new Main1287(),
        () => new UI1275(), () => new NewUI(),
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
                pairs++;
                totalPackets += packets;
                Console.WriteLine($"PASS {sender.GetType()} -> {makeReceiver().GetType()} ({packets} packets)");
            }
        }
        Console.WriteLine($"PASS {Versions.Length} versions, {pairs} ordered pairs, {totalPackets} packets");
    }
}
