using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace GrabbySlappy;

internal sealed partial class CorruptionLink(Settings mainConfig, Func<bool> isBlocked, Pairs pairs, PairRoster pairRoster,
    Scene scene, DpsSession dps, DpsSpeeds dpsSpeeds, TestToy testToy, TestCopy copyForTests, Sequence sequence,
    TimelineRecorder timeline, Companions companions, Consents consents, ServerLink serverLink, RemoteStates remoteStates) {
    private readonly CorruptionEvents linkEvents = new();
    private CorruptionBridge? corruption;
    private volatile string linkStatus = "联动已关闭", linkResult = "暂无";
    private LinkOption lastOptions;
    private LinkSession lastSession;
    private long nextProfileCheck;
    internal long Epoch => linkEvents.Epoch;
    internal bool IsReplaying => serverLink.Replaying;
    internal string Status => linkStatus;
    internal string LastResult => linkResult;
    private LinkOption LinkOptions => (mainConfig.CorruptionClimax ? LinkOption.Climax : 0) |
        (mainConfig.CorruptionBreed ? LinkOption.Breed : 0) | (mainConfig.CorruptionArousal ? LinkOption.Arousal : 0) |
        (mainConfig.CorruptionExposure ? LinkOption.Exposure : 0);
    private sealed record LinkFrame(long Epoch, nint Me, Dictionary<nint, LinkPeer> Players);
    private volatile LinkFrame? linkFrame;

    // Only a same-character transition may generate a new reset. No pre-transition event survives.
    private volatile bool exposureZoneChanged;
    private LinkSession exposureSession;
    private readonly Dictionary<RemotePlayer, LinkEvent> validatedStarts = new();

    // Only the live heart and a live request from our own chain opt in. The timeline test uses the same animation.
    private nint observedSequenceSelf;
    private long observedSequenceEpoch;

    internal bool LiveSequenceAt(nint me) => observedSequenceSelf != 0 && observedSequenceSelf == me && observedSequenceEpoch == Epoch;

    internal void NoteLiveSequence(long epoch, RemotePlayer? requester = null) {
        try {
            if(epoch == 0 || epoch != Epoch || sequence.WatchedLead != 0 || Client.IsGPosing || Objects.LocalPlayer is not { } self) return;
            if(requester != null && (requester.Owner != requester.BoundActor || pairs.For(requester.Owner) != requester)) return;
            if(!ValidClimaxParticipants(self.Address, isSequence: true)) return;
            observedSequenceEpoch = epoch;
            observedSequenceSelf = self.Address;
        } catch(Exception) { }
    }

    internal void ForgetAbsence() => corruption?.ForgetAbsence();

    internal void TerritoryChanged(uint _) {
        exposureZoneChanged = true;
        Reset();
    }

    internal void Reset() {
        linkEvents.Reset();
        linkFrame = null;
        observedSequenceSelf = 0;
        observedSequenceEpoch = 0;
        nextProfileCheck = 0;
    }

    private volatile bool forgetExposureSession;
    private void InvalidateCorruptionSession() {
        forgetExposureSession = true;
        Reset();
    }

    internal void Unavailable() {
        InvalidateCorruptionSession();
        linkStatus = "未安装或接口不可用";
        nextProfileCheck = Environment.TickCount64 + 2000;
    }

    internal bool LinkAllowed() => !isBlocked() && mainConfig.Enabled && WorldSteady() && !Client.IsGPosing &&
        !Client.IsPvP && !Conditions[ConditionFlag.InCombat] && (!InDuty || mainConfig.InDuty || InCutscene) &&
        !testToy.On && copyForTests.Address == 0 && Objects.LocalPlayer is { ObjectKind: ObjectKind.Pc, ObjectIndex: < 200 } self &&
        (!sequence.SequenceOn || (sequence.WatchedLead == 0 && LiveSequenceAt(self.Address))) && DrawIsHuman(self.Address) && !SelfLalafell;

    private bool LiveInteractionPartner(nint actor) => actor != 0 && actor != copyForTests.Address && actor != testToy.Actor &&
        pairs.For(actor) is { } r && r.Owner == actor && r.BoundActor == actor && !remoteStates.IsReplay(r);

    internal bool ValidClimaxParticipants(nint me, bool isSequence) {
        if(me == 0 || Objects.LocalPlayer?.Address != me || !mainConfig.Enabled || Client.IsGPosing || testToy.On) return false;
        var group = dpsSpeeds.Group();
        if(isSequence && (!group.Contains(me) || !group.Contains(timeline.TimelineSubject))) return false;
        foreach(var actor in group) if(actor != me && !LiveInteractionPartner(actor)) return false;
        foreach(var (from, on, _, finger) in scene.Strokes)
            if(finger && from == me && on != me && !LiveInteractionPartner(on)) return false;
        return true;
    }

    // This is the only entry that obtains subscribers, reads a profile or dispatches an IPC request.
    internal void Update() {
        if(forgetExposureSession) {
            forgetExposureSession = false;
            exposureSession = default;
            exposureZoneChanged = false;
        }
        var options = LinkOptions;
        if(options == LinkOption.None || !mainConfig.Enabled) {
            if(Epoch != 0) Reset();
            exposureSession = default;
            linkStatus = "联动已关闭";
            return;
        }
        if(!Framework.IsInFrameworkUpdateThread || !LinkAllowed() || Objects.LocalPlayer is not { } me) {
            if(Epoch != 0) Reset();
            linkStatus = "当前场景已停用";
            return;
        }
        var session = new LinkSession(PlayerState.ContentId, me.CurrentWorld.RowId, Client.TerritoryType, me.Address, me.EntityId, options);
        if(session != lastSession) {
            Reset();
            lastSession = session;
            lastOptions = options;
            linkResult = "暂无";
        }
        if(session.Character == 0 || session.World == 0 || session.Territory == 0) { Reset(); return; }
        var now = Environment.TickCount64;
        if(now >= nextProfileCheck) {
            corruption ??= new CorruptionBridge(Interface, InvalidateCorruptionSession);
            var reason = corruption.Profile().BlockReason(me.Name.TextValue, me.HomeWorld.Value.Name.ExtractText());
            if(reason != null) {
                InvalidateCorruptionSession();
                linkStatus = reason;
            } else {
                var absent = mainConfig.CorruptionBreed && corruption.CummyAbsent();
                var support = mainConfig.CorruptionExposure ? corruption.ExposureApi() : ExposureSupport.Unknown;
                linkEvents.Open(session, absent, support);
                var samePlayer = exposureSession.Character == session.Character;
                if(support == ExposureSupport.V1 && samePlayer && (exposureZoneChanged || session.Territory != exposureSession.Territory ||
                    session.World != exposureSession.World)) ObserveExposureState(LinkKind.Reset);
                exposureZoneChanged = false;
                exposureSession = support == ExposureSupport.V1 ? session : default;
                linkStatus = mainConfig.CorruptionExposure && support != ExposureSupport.V1 ?
                    (support == ExposureSupport.Missing ? "基础接口已就绪 · 无痕迹扩展" : "痕迹扩展状态不明") :
                    mainConfig.CorruptionBreed && !absent ? "已就绪 · 受孕判定暂停" :
                    support == ExposureSupport.V1 ? "痕迹接口 v1 已就绪" : "已就绪 · 授权以请求结果为准";
            }
            nextProfileCheck = now + 1000;
        }
        if(Epoch == 0 || corruption == null) return;
        while(linkEvents.Take(Environment.TickCount64, false, out var e)) {
            if(!LinkAllowed() || !ValidateLink(e, me, out var partner, out var home)) continue;
            var result = linkEvents.Dispatch(e, Environment.TickCount64, corruption, me.Name.TextValue,
                me.HomeWorld.Value.Name.ExtractText(), partner, home, static () => Environment.TickCount64);
            if(result != null) linkResult = result;
            if(Epoch == 0) { linkStatus = result ?? "等待检查"; nextProfileCheck = now + 1000; break; }
        }
    }

    private static IPlayerCharacter? LinkPlayer(nint address) {
        foreach(var obj in Objects)
            if(obj.Address == address && obj.ObjectIndex < 200 && obj.ObjectKind == ObjectKind.Pc && obj is IPlayerCharacter pc) return pc;
        return null;
    }

    // Called while receiving cl. Owner, Dps and Touch may still describe the previous state packet.
    internal void ObserveRemoteClimax(RemotePlayer remote, int started, bool inside, JsonElement packet, bool fresh) {
        var epoch = Epoch;
        if(epoch == 0 || !(mainConfig.CorruptionBreed || mainConfig.CorruptionExposure) || !pairRoster.Peers.TryGetValue(remote.Uid, out var peer) ||
           Objects.LocalPlayer is not { } self || remote.BoundActor == 0) return;
        var real = remote.BoundActor;
        if(linkFrame is not { } frame || frame.Epoch != epoch || !frame.Players.TryGetValue(real, out var binding) ||
           binding.Instance != remote || binding.Ident != peer.Ident) {
            if(LinkPlayer(real) is not { } pc) return;
            binding = new(remote, real, pc.EntityId, peer.Ident);
        }
        var candidate = new LinkEvent(epoch, Environment.TickCount64, LinkKind.Remote, real, self.Address, 0, binding, started);
        var live = fresh && !serverLink.Replaying && LinkAllowed() && pairRoster.OwnerOf(remote.Uid, out var owner) && owner == real &&
            (inside || (mainConfig.CorruptionExposure && consents.Touch.PairFluidsAllowed(remote.Uid))) && CaptureDps(packet, remote, binding, ref candidate);
        linkEvents.Observe(candidate, inside, replay: !live);
    }

    // Several state packets can arrive before UpdateDps. A later packet must not supply
    // a different partner, role or spot for an earlier cl. Never retain the JSON document.
    private bool CaptureDps(JsonElement packet, RemotePlayer remote, LinkPeer peer, ref LinkEvent candidate) {
        var mine = Presence.MyIdent();
        if(!mainConfig.DpsOn || NoFollowHere || mine.Length == 0) return false;
        (int Spot, bool Reverse)? match = null;
        bool Match(int spot, bool reverse) {
            if(match != null && match != (spot, reverse)) return false;
            match = (spot, reverse);
            return true;
        }
        bool ReadLink(JsonElement row) {
            int role = 0;
            return row.ValueKind == JsonValueKind.Array && row.GetArrayLength() is 2 or 3 &&
                row[0].ValueKind == JsonValueKind.String && row[0].GetString() == mine &&
                row[1].ValueKind == JsonValueKind.Number && row[1].TryGetInt32(out var spot) && spot is >= 0 and <= DpsLink.Tits &&
                (row.GetArrayLength() == 2 || (row[2].ValueKind == JsonValueKind.Number && row[2].TryGetInt32(out role) && role is 0 or 1)) &&
                Match(spot, role == 1);
        }
        if(packet.TryGetProperty("dpm", out var rows) &&
           (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() != 1 || !ReadLink(rows[0]))) return false;
        if(packet.TryGetProperty("dp", out var first) && !ReadLink(first)) return false;
        var allowed = match.HasValue && consents.DpsAccepted(remote.Uid);
        if(packet.TryGetProperty("dpn", out var denies) && (denies.ValueKind != JsonValueKind.Array ||
           denies.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String || x.GetString() == mine))) return false;
        if(packet.TryGetProperty("dpk", out var accepts) && accepts.ValueKind == JsonValueKind.Array &&
           accepts.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == mine)) {
            if(!dps.MatchMineForCapture(peer.Ident, peer.Real, remote.Owner, Match, out var matchedMine)) return false;
            if(matchedMine) allowed = true;
        }
        if(!allowed || match is not { } role) return false;
        candidate = candidate with { Which = role.Spot, Reverse = role.Reverse };
        return true;
    }

    private bool LinkBinding(RemotePlayer r, out string ident) {
        ident = string.Empty;
        if(r.BoundActor == 0 || !pairRoster.Peers.TryGetValue(r.Uid, out var peer) || remoteStates.IsReplay(r)) return false;
        ident = peer.Ident;
        return true;
    }

    // UI phase after UpdateDps. Publish immutable bindings for the render callbacks; no IPC here.
    internal void ValidatePendingClimaxes() {
        validatedStarts.Clear();
        var epoch = Epoch;
        if(epoch == 0) return;
        if(!LinkAllowed() || Objects.LocalPlayer is not { } me) { Reset(); return; }
        var previous = linkFrame;
        var rebuild = previous == null || previous.Epoch != epoch || previous.Me != me.Address;
        if(!rebuild) {
            var count = 0;
            foreach(var r in pairs.All) {
                if(!LinkBinding(r, out var ident)) continue;
                count++;
                if(!previous!.Players.TryGetValue(r.BoundActor, out var known) || known.Instance != r || known.Ident != ident) {
                    rebuild = true;
                    break;
                }
            }
            rebuild |= previous!.Players.Count != count;
        }
        if(rebuild) {
            var players = new Dictionary<nint, LinkPeer>();
            foreach(var r in pairs.All) {
                if(!LinkBinding(r, out var ident) || LinkPlayer(r.BoundActor) is not { } pc) continue;
                var peer = new LinkPeer(r, r.BoundActor, pc.EntityId, ident);
                players[r.BoundActor] = peer;
                // A welcome or reload can clear our queue in the same frame as the first (zero) packet.
                // Remember the already observed state only, never emit a catch-up event.
                if((mainConfig.CorruptionBreed || mainConfig.CorruptionExposure) && r.Climax.ClimaxStarts >= 0)
                    linkEvents.Observe(new(epoch, Environment.TickCount64, LinkKind.Remote, peer.Real, me.Address, 0, peer, r.Climax.ClimaxStarts), replay: true);
            }
            linkFrame = new(epoch, me.Address, players);
        }
        while(linkEvents.Take(Environment.TickCount64, true, out var e)) {
            var captured = (e.Which, e.Reverse);
            if(e.Peer?.Instance is not RemotePlayer r || !BindExposure(ref e, r.Owner, me.Address) ||
               captured != (e.Which, e.Reverse) || !ValidateLink(e, me, out _, out _)) continue;
            if(e.Ticket?.Route == ExposureSupport.V1) validatedStarts[r] = e;
            if(e.Kind == LinkKind.Remote) linkEvents.Confirm(e);
        }
    }

    // A cl has no target on the wire. Bind only one unambiguous direct interaction. For an
    // outside shot, either their hand interaction or their receiver role can produce a burst.
    private bool BindExposure(ref LinkEvent e, nint actor, nint self) {
        if(actor == 0 || actor == self) return false;
        if(e.Kind == LinkKind.Remote) {
            var spot = UniqueTarget(actor, self, 0) ? 0 :
                e.Ticket?.Route == ExposureSupport.V1 && UniqueTarget(actor, self, 1) ? 1 : -1;
            if(spot < 0 || e.Reverse) return false;
            e = e with { Which = spot, Display = actor };
            return true;
        }
        var found = false;
        foreach(var (from, on, which, _) in scene.Dps) {
            if(from != actor && on != actor && from != self && on != self) continue;
            var reverse = from == self && on == actor;
            if(found || !(reverse || (from == actor && on == self && (DpsLink.Hand(which) || which == DpsLink.Tits)))) return false;
            e = e with { Which = which, Display = actor, Reverse = reverse };
            found = true;
        }
        return found;
    }

    private bool UniqueTarget(nint actor, nint self, int spot) {
        var found = false;
        foreach(var (from, on, which, _) in scene.Dps) {
            if(from != actor && on != actor && from != self && on != self) continue;
            if(found || from != actor || on != self || which != spot) return false;
            found = true;
        }
        return found;
    }

    internal LinkEvent? TakeExposureStart(RemotePlayer r, int serial, long epoch, bool inside) {
        if(epoch == 0 || epoch != Epoch || !validatedStarts.TryGetValue(r, out var start) || start.Epoch != epoch ||
           start.Serial != serial || start.Display != r.Owner || inside != (start.Kind == LinkKind.Remote) ||
           Environment.TickCount64 - start.At > CorruptionEvents.LifetimeMs) return null;
        validatedStarts.Remove(r);
        return start;
    }

    internal void ObserveExposureState(LinkKind kind, int which = 0) {
        try {
            if(!mainConfig.CorruptionExposure || Epoch == 0 || !LinkAllowed() || Objects.LocalPlayer is not { } self) return;
            linkEvents.Observe(new(Epoch, Environment.TickCount64, kind, self.Address, self.Address, which));
        } catch(Exception) { }
    }

    private void ObserveExposureContact(ExposureBurst? burst, nint from, nint target, string part) {
        if(burst?.Contact(from, target, Epoch, Environment.TickCount64, part) is { } hit) linkEvents.Observe(hit);
    }

    internal void ObserveLocalClimax(nint me, bool active, bool receiver, bool inside, bool isSequence) {
        if(!mainConfig.CorruptionClimax || !(active || receiver) || linkFrame is not { } frame || frame.Me != me) return;
        LinkPeer? partner = null;
        foreach(var (from, on, which, _) in scene.Dps) {
            if((from != me && on != me) || (from == me && on == me && DpsLink.Hand(which))) continue;
            if(!frame.Players.TryGetValue(from == me ? on : from, out var player)) return;
            partner = player;
        }
        if((isSequence || inside) && partner == null) return;
        linkEvents.Observe(new(frame.Epoch, Environment.TickCount64, LinkKind.Local, me, me, Peer: partner, Sequence: isSequence));
    }

    internal void ObserveCorruptionImpact(nint from, nint on, int which) {
        if(!mainConfig.CorruptionArousal || Epoch == 0 || which is not (0 or 1) || from == on || from == 0 || on == 0 ||
           from == copyForTests.Address || on == copyForTests.Address || on == testToy.Actor || Client.IsGPosing ||
           Objects.LocalPlayer is not { } self || (from != self.Address && on != self.Address) ||
           (sequence.SequenceOn && !LiveSequenceAt(self.Address)) ||
           linkFrame is not { } frame || !frame.Players.TryGetValue(frame.Me == from ? on : from, out var peer)) return;
        linkEvents.Observe(new(frame.Epoch, Environment.TickCount64, LinkKind.Impact, from, on, which, peer));
    }

    internal void ObserveCorruptionSlap(RemotePlayer remote, nint slapper, nint target, int slapId, int zone) {
        if(!mainConfig.CorruptionArousal || linkFrame is not { } frame || frame.Me != target ||
           !frame.Players.TryGetValue(slapper, out var peer) || peer.Instance != remote) return;
        linkEvents.Observe(new(frame.Epoch, Environment.TickCount64, LinkKind.Slap, slapper, target, zone, peer, slapId));
    }

    private bool AuthorizedPeer(LinkPeer peer, IPlayerCharacter me, out IPlayerCharacter player) {
        player = null!;
        if(peer.Instance is not RemotePlayer r || !pairs.ByCode.TryGetValue(r.Uid, out var current) || current != r ||
           !pairRoster.OwnerOf(r.Uid, out var real) || real != peer.Real || real != r.BoundActor || real == me.Address ||
           !pairRoster.Peers.TryGetValue(r.Uid, out var info) || info.Zone != $"{me.CurrentWorld.RowId}:{Client.TerritoryType}" ||
           info.Ident != peer.Ident || info.Ident == Presence.MyIdent() || pairs.All.Any(other => other != r && other.BoundActor == real) ||
           remoteStates.IsReplay(r) || LinkPlayer(real) is not { } pc ||
           pc.EntityId != peer.Entity || pc.CurrentWorld.RowId != me.CurrentWorld.RowId || pc.HomeWorld.RowId == 0 ||
           CharacterIdent(pc.Name.TextValue, pc.HomeWorld.RowId) != peer.Ident || !DrawIsHuman(real) || DrawnLalafell(real)) return false;
        var copy = companions.PairCopyOf(real);
        if(copy == 0 ? r.Owner != real : r.Owner != copy || companions.PairOfCopy(copy) != real || !ObjectAlive(copy) ||
           !DrawIsHuman(copy) || DrawnLalafell(copy)) return false;
        player = pc;
        return true;
    }

    private bool ConsentedDps(LinkPeer peer, bool receiving, int which) {
        if(!mainConfig.DpsOn || NoFollowHere || peer.Instance is not RemotePlayer r) return false;
        var mine = Presence.MyIdent();
        return (dps.MatchesConsented(peer.Real, r.Owner, peer.Ident, which, receiving) &&
                r.Dps.Accepts.Contains(mine) && !r.Dps.Denies.Contains(mine)) ||
               (r.Dps.Links.Any(l => l.To == mine && l.Hole == which && l.Bottom != receiving) && consents.DpsAccepted(r.Uid));
    }

    private bool ValidateLink(LinkEvent e, IPlayerCharacter me, out string name, out string world) {
        name = world = string.Empty;
        if(e.Epoch != Epoch || serverLink.Replaying || me.Address != lastSession.Self || PlayerState.ContentId != lastSession.Character ||
           me.CurrentWorld.RowId != lastSession.World || Client.TerritoryType != lastSession.Territory || lastOptions != LinkOptions) return false;
        if(e.Kind is LinkKind.Clean or LinkKind.DripEnd or LinkKind.Reset)
            return mainConfig.CorruptionExposure && e.From == me.Address && e.On == me.Address;
        if(e.Kind == LinkKind.Local) {
            if(!mainConfig.CorruptionClimax || e.From != me.Address || !ValidClimaxParticipants(me.Address, e.Sequence)) return false;
            var found = false;
            foreach(var (from, on, which, _) in scene.Dps) {
                if((from != me.Address && on != me.Address) || (from == me.Address && on == me.Address && DpsLink.Hand(which))) continue;
                if(linkFrame == null || !linkFrame.Players.TryGetValue(from == me.Address ? on : from, out var p) ||
                   !AuthorizedPeer(p, me, out _) || !ConsentedDps(p, on == me.Address, which)) return false;
                found |= p == e.Peer;
            }
            return e.Peer == null || found;
        }
        if(e.Peer is not { } peer || peer.Instance is not RemotePlayer r || !AuthorizedPeer(peer, me, out var pc)) return false;
        switch(e.Kind) {
            case LinkKind.Remote:
            case LinkKind.Burst:
            case LinkKind.Layer:
                if(r.Climax.ClimaxStarts != e.Serial || e.From != peer.Real || e.On != me.Address || e.Display != r.Owner ||
                   !ConsentedDps(peer, !e.Reverse, e.Which)) return false;
                if(e.Kind == LinkKind.Remote) {
                    if(!(mainConfig.CorruptionBreed || mainConfig.CorruptionExposure) ||
                       !UniqueTarget(r.Owner, me.Address, e.Which)) return false;
                } else {
                    var current = e;
                    if(!mainConfig.CorruptionExposure || !consents.Touch.PairFluidsAllowed(r.Uid) || !BindExposure(ref current, r.Owner, me.Address) ||
                       current.Which != e.Which || current.Reverse != e.Reverse) return false;
                }
                name = pc.Name.TextValue;
                world = pc.HomeWorld.Value.Name.ExtractText();
                return name.Length > 0 && world.Length > 0;
            case LinkKind.Impact:
                return mainConfig.CorruptionArousal && r.Owner == peer.Real &&
                    SceneHasDps(e.From, e.On, e.Which) && ConsentedDps(peer, e.On == me.Address, e.Which);
            case LinkKind.Slap:
                return mainConfig.CorruptionArousal && e.From == r.Owner && e.On == me.Address && consents.Touch.PairTouchAllowed(r.Uid) &&
                    (uint)e.Which < ZoneDef.All.Length && mainConfig.ZoneOn(ZoneDef.All[e.Which].Kind);
            default: return false;
        }
    }

    private bool SceneHasDps(nint from, nint on, int which) {
        foreach(var (f, o, w, _) in scene.Dps)
            if(f == from && o == on && w == which) return true;
        return false;
    }
}
