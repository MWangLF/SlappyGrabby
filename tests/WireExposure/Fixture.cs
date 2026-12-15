using System;
using System.Collections.Generic;
using System.Text.Json;

// run.py inserts each revision's declarations and SendHands payload expression.
sealed class Fixture : IWire {
    private sealed class RemotePlayer {
// COUNTERS
    }
    private readonly RemotePlayer peer = new();
    private int climaxSyncCount, climaxStartCount;
    private bool climaxStartInside, SelfLalafell;
    private int floodSentCount, holeDripCount;
    private int floodSentHole = 1, holeDripHole = 2;
    private bool floodSentExtreme = false, holeDripStringy = true;

    // No plugin, game objects, replay engine, IPC or downstream effects.
    private bool autoReplaying => false;
    private long LinkEpoch => 7;
    private readonly HashSet<RemotePlayer> actionOrigins = new();
    private void NoteActionOrigins(RemotePlayer remote, bool sequence) { }
    private void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside) { }
    private void ReceiveFloodSync(RemotePlayer remote, JsonElement d) { }
    private void ReceiveHoleDrip(RemotePlayer remote, JsonElement d) { }

// MEMBERS

    public string Send(Frame frame) {
        (climaxSyncCount, climaxStartCount, climaxStartInside) = (frame.Cx, frame.Cl, frame.Inside);
        SelfLalafell = frame.Suppress;
        (floodSentCount, holeDripCount) = frame.Neighbors ? (4, 5) : (0, 0);
        // Minimal synthetic state body in place of unrelated HandsState builders.
        var state = "{\"v\":1,\"h\":[]" + ClimaxSyncState() + "}";
        return /* ENVELOPE */;
    }

    public Outcome Receive(JsonElement d) {
        ReceiveClimaxSync(peer, d);
        var asked = climaxAsked.TryDequeue(out var asker);
        var started = remoteClimaxes.TryDequeue(out var item);
        if ((asked && asker != peer) || (started && item.Remote != peer))
            throw new Exception("Queued a different remote");
        if (!climaxAsked.IsEmpty || !remoteClimaxes.IsEmpty)
            throw new Exception("More than one queue entry per counter in one packet");
        return new(peer.ClimaxCount, peer.ClimaxStarts, asked, started ? item.Inside : null);
    }
}
