using System;
using System.Collections.Generic;
using System.Threading;

namespace GrabbySlappy;

[Flags]
internal enum LinkOption { None = 0, Climax = 1, Breed = 2, Arousal = 4, Exposure = 8 }
internal enum LinkKind { Local, Remote, Impact, Slap, Burst, Layer, Clean, DripEnd, Reset }
internal readonly record struct LinkSession(ulong Character, uint World, uint Territory, nint Self, uint Entity, LinkOption Options);
internal readonly record struct LinkPeer(object Instance, nint Real, uint Entity, string Ident);
internal readonly record struct LinkEvent(long Epoch, long At, LinkKind Kind, nint From, nint On, int Which = 0,
    LinkPeer? Peer = null, int Serial = 0, bool Sequence = false, ExposureTicket? Ticket = null,
    nint Display = 0, string Part = "", bool Reverse = false);
internal readonly record struct LinkProfile(bool Ready, string Name, string World, bool Paused, bool Hidden) {
    internal string? BlockReason(string name, string world) => !Ready ? "角色未就绪" :
        name.Length == 0 || world.Length == 0 || Name != name || World != world ? "角色不匹配" :
        Paused ? "已暂停" : Hidden ? "已隐藏" : null;
}

internal interface ICorruptionApi {
    LinkProfile Profile();
    bool CummyAbsent();
    ExposureSupport ExposureApi() => ExposureSupport.Unknown;
    string ReportExposure(string json) => "unavailable";
    string Climax(string plugin);
    string Breed(string name, string world, string plugin, double factor);
    string Arousal(double amount, string plugin);
}

// Input can come from the render thread. Never call the game, a subscriber or user code under this lock.
internal sealed class CorruptionEvents {
    internal const int Capacity = 32, LifetimeMs = 500;
    private const string Caller = "GrabbySlappyUI";
    private readonly object gate = new();
    private readonly Queue<LinkEvent> candidates = new(), ready = new();
    private readonly Dictionary<LinkPeer, (int Serial, bool Used)> starts = new();
    private readonly Dictionary<LinkPeer, int> slaps = new();

    private static void Remember<T>(Dictionary<LinkPeer, T> counters, LinkPeer peer, T value) {
        if(counters.Count >= 128 && !counters.ContainsKey(peer)) {
            using var keys = counters.Keys.GetEnumerator();
            if(keys.MoveNext()) counters.Remove(keys.Current);
        }
        counters[peer] = value;
    }
    private long epoch, generation, nextClimax, nextArousal;
    private LinkSession session;
    private bool breedAllowed;
    private ExposureSupport exposure;
    internal long Epoch => Volatile.Read(ref epoch);

    internal void Reset() {
        lock(gate) {
            Volatile.Write(ref epoch, 0);
            candidates.Clear(); ready.Clear(); starts.Clear(); slaps.Clear();
            breedAllowed = false;
            exposure = ExposureSupport.Unknown;
            // Preserve the rolling limit across toggle, pause and provider changes.
        }
    }

    internal void Open(LinkSession context, bool allowBreed, ExposureSupport support = ExposureSupport.Unknown) {
        lock(gate) {
            if(context != session || epoch == 0 || exposure != support) {
                Reset();
                session = context;
                if(context.Self == 0 || context.Character == 0 || context.Options == LinkOption.None) return;
                Volatile.Write(ref epoch, ++generation);
            }
            breedAllowed = allowBreed && session.Options.HasFlag(LinkOption.Breed);
            exposure = support;
        }
    }

    private bool Enabled(LinkEvent e, LinkOption option) => e.Epoch != 0 && e.Epoch == epoch &&
        (session.Options & option) != 0 && (e.From == session.Self || e.On == session.Self);
    private bool Room => ready.Count + candidates.Count < Capacity;

    internal void Observe(LinkEvent e, bool inside = false, bool replay = false) {
        lock(gate) {
            switch(e.Kind) {
                case LinkKind.Local:
                    if(!Enabled(e, LinkOption.Climax) || e.At < nextClimax || !Room) return;
                    nextClimax = e.At + LifetimeMs;
                    break;
                case LinkKind.Remote:
                    if(!Enabled(e, LinkOption.Breed | LinkOption.Exposure) || e.Peer is not { } source || e.Serial < 0) return;
                    if(!starts.TryGetValue(source, out var last)) {
                        Remember(starts, source, (e.Serial, true));
                        return;
                    }
                    if(e.Serial <= last.Serial) return;
                    starts[source] = (e.Serial, true);
                    if(replay || !Room) return;
                    if(session.Options.HasFlag(LinkOption.Exposure)) {
                        if(exposure == ExposureSupport.Unknown || exposure == ExposureSupport.Missing && (!inside || !breedAllowed)) return;
                        e = e with { Ticket = new ExposureTicket(exposure, inside && breedAllowed),
                            Kind = inside ? LinkKind.Remote : LinkKind.Burst };
                    } else if(!inside || !breedAllowed) return;
                    starts[source] = (e.Serial, false);
                    candidates.Enqueue(e);
                    return;
                case LinkKind.Layer:
                    if(!Enabled(e, LinkOption.Exposure) || exposure != ExposureSupport.V1 || !Room ||
                       e.Ticket?.Route != exposure || e.Peer == null || e.On != session.Self) return;
                    break;
                case LinkKind.Clean:
                case LinkKind.Reset:
                case LinkKind.DripEnd:
                    if(!Enabled(e, LinkOption.Exposure) || exposure != ExposureSupport.V1 || !Room ||
                       e.From != session.Self || e.On != session.Self || e.Kind == LinkKind.DripEnd && e.Which is not (0 or 1)) return;
                    e = e with { Ticket = new ExposureTicket(exposure, false) };
                    break;
                case LinkKind.Impact:
                case LinkKind.Slap:
                    if(!Enabled(e, LinkOption.Arousal) || e.Peer is not { } peer || replay || e.From == e.On) return;
                    if(e.Kind == LinkKind.Slap) {
                        if(e.Serial <= slaps.GetValueOrDefault(peer)) return;
                        Remember(slaps, peer, e.Serial);
                    }
                    if(e.At < nextArousal || !Room) return;
                    break;
                default: return;
            }
            ready.Enqueue(e);
        }
    }

    private bool Fresh(LinkEvent e, long now) => e.Epoch == epoch && epoch != 0 && now - e.At is >= 0 and <= LifetimeMs &&
        (e.Kind is not (LinkKind.Remote or LinkKind.Burst or LinkKind.Layer) ||
            (e.Ticket?.Route == ExposureSupport.V1 || breedAllowed) && e.Peer is { } peer && starts.TryGetValue(peer, out var start) && start.Serial == e.Serial);

    internal bool Take(long now, bool afterDps, out LinkEvent e) {
        lock(gate) {
            var queue = afterDps ? candidates : ready;
            while(queue.TryDequeue(out e)) if(Fresh(e, now)) return true;
            return false;
        }
    }

    internal void Confirm(LinkEvent e) {
        lock(gate) if(e.Kind == LinkKind.Remote && epoch == e.Epoch && Room) ready.Enqueue(e);
    }

    internal static bool UniqueTarget<T>(ReadOnlySpan<(nint From, nint On, int Which, T Hole)> scene, nint actor, nint self, int spot = 0) {
        var found = false;
        foreach(var (from, on, which, _) in scene) {
            if(from != actor && on != self) continue;
            if(found || from != actor || on != self || which != spot) return false;
            found = true;
        }
        return found;
    }

    // Called once for a dequeued, re-authorized event. A rejection consumes the attempt too.
    internal string? Dispatch(LinkEvent e, long now, ICorruptionApi api, string name, string world, string partner, string home,
        Func<long>? clock = null) {
        lock(gate) {
            if(!Fresh(e, now) || e.Kind is LinkKind.Slap or LinkKind.Impact && now < nextArousal) return null;
            // Consume before any provider call, including the Breed-only path without an extension ticket.
            if(e.Kind is LinkKind.Remote or LinkKind.Layer && e.Peer is { } source) {
                if(starts[source].Used) return null;
                starts[source] = (e.Serial, true);
            }
        }
        try {
            if(api.Profile().BlockReason(name, world) is { } reason) { Reset(); return reason; }
            if(e.Kind == LinkKind.Burst) return null;
            if(e.Ticket is { } ticket && (!ticket.Claim() || ticket.Route != api.ExposureApi())) return "扩展状态变化，已跳过";
            var report = e.Ticket?.Route == ExposureSupport.V1;
            if(e.Kind is LinkKind.Remote or LinkKind.Layer && (partner.Length == 0 || home.Length == 0))
                return report ? "来源不可用" : "已跳过受孕判定";
            bool canBreed;
            lock(gate) canBreed = breedAllowed && e.Kind == LinkKind.Remote && e.Which == 0 && (e.Ticket?.Breed ?? true);
            if(canBreed) canBreed = api.CummyAbsent();
            if(!report && e.Kind == LinkKind.Remote && !canBreed) return "已跳过受孕判定";
            now = clock?.Invoke() ?? now;
            lock(gate) {
                if(!Fresh(e, now)) return null;
                if(e.Kind is LinkKind.Slap or LinkKind.Impact) nextArousal = now + 5000;
            }
            if(report) {
                var json = ExposureJson.Encode(e, partner, home, canBreed, now);
                if(json == null) return "痕迹数据无效";
                // Never try Breed after a report, including rejection, timeout or provider failure.
                return api.ReportExposure(json) switch {
                    "accepted" => "已同步痕迹状态", "duplicate" => "重复事件已忽略", "ignored" => "接收端已忽略",
                    "not-allowed" => "接收端未授权", "invalid" => "接收端拒绝数据", _ => "痕迹接口不可用"
                };
            }
            var result = e.Kind switch {
                LinkKind.Local => api.Climax(Caller),
                LinkKind.Remote => api.Breed(partner, home, Caller, 1.0),
                LinkKind.Impact or LinkKind.Slap => api.Arousal(1.0, Caller),
                _ => "unavailable"
            };
            return result switch {
                "bred" => "已判定，未确认是否怀孕", "climaxed" => "已同步本人高潮", "ok" => "兴奋度 +1",
                "not-allowed" => "当前角色未授权", "paused" => "已暂停", "hidden" => "已隐藏",
                "too-low" => "兴奋度不足", "no-scene" => "当前没有场景", "limited" => "达到频率上限",
                "refractory" => "冷却中", "not-set-up" or "no-character" => "角色未就绪",
                "unavailable" or "error" or "wrong-thread" => "接口不可用", _ => "未执行"
            };
        } catch(Exception) { Reset(); return "接口不可用"; }
    }
}
