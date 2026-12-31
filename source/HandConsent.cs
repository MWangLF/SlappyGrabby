using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

// Accept Once lasts until your hands part. Always Accept saves your choice only, not theirs.
// Deny releases the hand and blocks another request for a little while.
// Each side sends who it accepts ("hk") and who it just denied ("hn") with its hands.
internal sealed partial class Consents {
    private static readonly Dictionary<string, string> consentTips = new() {
        ["Hands"] = "牵手。\n开：对方可直接牵起你的手同行，无需询问。\n关：每次都会先征求你的同意。",
        ["Leash"] = "牵引绳。\n开：对方可直接把牵引绳拴在你身上，无需询问。\n关：每次都会先征求你的同意。",
        ["Carry"] = "抱起（与牵尾拖动）。\n开：对方可直接抱起你或牵你的尾巴，无需询问。\n关：每次都会先征求你的同意。",
        ["18+"] = "允许倒挂抱姿以及裆部、乳头、塞子与穿环牵引绳，无需二次确认。\n对方仍需先获得你的抱起或牵引绳权限；允许 DPS 时也会自动包含这些 18+ 选项。",
        ["Kiss"] = "亲吻。\n开：对方可直接亲吻你，无需询问。\n关：每次都会先征求你的同意。「仅此一次」持续至对方松开或切换目标。",
        ["Undress"] = "脱衣。\n开：对方抓住你时按脱衣键可直接脱掉该部位衣物，无需询问。\n关：每次都会先征求你的同意。\n仅通过 Glamourer 在本地生效；输入 /slappy redress 可全部穿回。",
        ["DPS"] = "DPS。\n开：对方可直接与你开始 DPS 互动，无需询问。\n关：每次都会先征求你的同意。",
        ["Choke"] = "掐颈（18+）。\n开：对方的手搭在你喉部时可直接用力收紧，无需询问。\n关：每次都会先征求你的同意。\n若开启了晕倒效果，气息耗尽后会晕倒。",
        ["Touch"] = "触碰。\n开：对方的抓取与拍打可以作用在你身上。\n关：对方完全无法抓取或拍打你（在任何人的屏幕上都不生效）。\n牵手、亲吻、投掷物和 18+ 液体各有独立设置。",
        ["Thrown items"] = "投掷物。\n开：对方投掷的物品可以砸中你并造成击退。\n关：对方投掷的任何物品都不会砸中你。\n球类传球仍可正常接到手里。",
        ["18+ fluids"] = "18+ 液体。\n开：对方的液体可以落在你身上。\n关：对方的任何液体都不会落在你身上（在任何人的屏幕上都不生效）。",
    };

    internal static void ConsentTip(string which) {
        if(ImGui.IsItemHovered() && consentTips.TryGetValue(which, out var text)) PluginTip.Text(text);
    }

    private readonly HashSet<string> handsOnce = new();                     // accepted once - till the hands part
    private readonly Dictionary<string, DateTime> handsDenied = new();      // denied - not asked again till then
    private readonly Dictionary<string, DateTime> handsJoinedAt = new();    // (hands last joined, for "once")
    private string handsAsking = string.Empty;                              // the pair being asked about now
    private readonly Dictionary<string, DateTime> handsUnticked = new();    // (whitelist ticks you took off - they're told, a while)

    private bool HandsWhitelisted(string uid) => ConsentFor(uid, static p => p.HandsOk, static a => a.HandsOk, config.DefHandsOk);

    /// <summary>You accept walking hand in hand with this pair (always, or this once).</summary>
    internal bool IAcceptHands(string uid) => HandsWhitelisted(uid) || handsOnce.Contains(uid);

    internal void HandsUnticked(string uid) => handsUnticked[uid] = DateTime.UtcNow;
    internal void EndHandsAsk() => handsAsking = string.Empty;
    internal bool HandsToldNo(string uid, DateTime now) => handsDenied.TryGetValue(uid, out var until) && until > now;

    internal void TrackHands(string uid, bool together, bool requested, DateTime now, ref string? asking) {
        if(together) handsJoinedAt[uid] = now;
        // (accepted once: over once the hands have been apart a couple of seconds)
        else if(handsOnce.Contains(uid) && !around.Along.Keeps(uid, TripTie.Hand, true) && handsJoinedAt.TryGetValue(uid, out var joined) && (now - joined).TotalSeconds > 2)
            handsOnce.Remove(uid);
        if(!requested || IAcceptHands(uid) || HandsToldNo(uid, now)) return;
        if(asking == null || uid == handsAsking) asking = uid;   // (the one already asked about stays)
    }

    /// <summary>Walking hand in hand with this pair is agreed: BOTH of you said yes. Whoever asks says yes by asking - taking
    /// the other's hand, or the hold hands key on them - so only the one asked gets the prompt (unless whitelisted).</summary>
    internal bool HandsAgreed(RemotePlayer remote) =>
        (IAcceptHands(remote.Uid) || around.IAskHands(remote)) && (remote.Consent.AcceptsMe || TheyAskHands(remote));

    /// <summary>A hand on somebody's hand (yours - or <paramref name="by"/>, that pair's) isn't shown yet: whoever's held hasn't said yes. Nothing heard
    /// from them, or gone before they've answered: one that's shown stays, as in a gap of their sync.</summary>
    /// <param name="told">What that pair says themself, for somebody who's no pair of yours.</param>
    internal bool HandWaits(HandHold hold, RemotePlayer? by = null, bool told = false) => HandAgreed(hold.Actor, by, told) is bool yes ? !yes : hold.Waits || hold.Weight <= 0;

    private bool? HandAgreed(nint held, RemotePlayer? by, bool told) {
        if(by != null && held == (Objects.LocalPlayer?.Address ?? 0)) return HandsAgreed(by);
        if(around.LocalOne(held)) return true;
        if(pairs.For(held) is not { } asked) return by != null ? !told : pairs.IsPlayer(held) && !around.DevKey.StrangersTest ? null : true;
        if(!asked.Consent.HeardConsent) return null;
        if(by == null) return HandsAgreed(asked);
        if(asked.Consent.HandAccepts.Contains(by.Uid)) return true;
        // (their own hand on whoever holds theirs: a yes too)
        if(pairs.IdentOf(by.Owner) is { Length: > 0 } holder)
            foreach(var w in asked.Grabs.Wanted) if(w != null && w.To == holder && ZoneDef.All[w.Zone].Kind == ZoneKind.Hand) return true;
        return false;
    }

    /// <summary>This pair is asking you: their hand on yours, or their hold hands key on you.</summary>
    private bool TheyAskHands(RemotePlayer remote) =>
        remote.Owner != 0 && (remote.Consent.AsksHands || (Objects.LocalPlayer is { } self && HoldsMyHandOnly(remote, self.Address)));

    internal bool HandsAgreedWith(nint actor) => pairs.For(actor) is { } remote && HandsAgreed(remote);

    // (far too many people about for all of it to fit into one message: only what's about those right by you - or nothing went at all, a no neither)
    // (whoever has you on their leash: always - not said, it would come off you)
    internal bool ConsentSaid(RemotePlayer remote, int without) => without < StateOut.FarYes || (Objects.LocalPlayer is { } self && remote.Leashes.LeashLines.Exists(l => l.Actor == self.Address)) || (SelfActor() is { } me && Root(me.Address, out var here, out _, out _) && Root(remote.Owner, out var there, out _, out _) && Vector3.DistanceSquared(here, there) < 64);

    internal void WriteHandUnticks(StringBuilder text, DateTime now) {
        var unticked = new StateList(text, "hx");
        var count = 0;
        foreach(var (uid, at) in handsUnticked) {
            if((now - at).TotalMinutes >= 10 || HandsWhitelisted(uid)) continue;
            unticked.Name(uid);
            if(++count == 20) break;
        }
        unticked.End();
    }

    internal void WriteHandDenials(StringBuilder text, DateTime now) {
        var denied = new StateList(text, "hn");
        foreach(var (uid, till) in handsDenied) if(till > now) denied.Name(uid);
        denied.End();
    }

    /// <summary>Their hair (or yours) set not to be grabbed: no hand lands on it.</summary>
    internal bool HairRefused(nint actor) {
        var real = pairs.PairOfCopy(actor) is var r and not 0 ? r : actor;
        if(Objects.LocalPlayer is { } self) {
            if(self.Address == real) return config.HairOff;
            // (your GPose actor: you too - as FindTargets tells it)
            if(Client.IsGPosing)
                foreach(var obj in Objects)
                    if(obj.Address == real) {
                        if(Presence.IsCopyOf(obj, self)) return config.HairOff;
                        break;
                    }
        }
        return pairs.For(real) is { Grabs.HairOff: true };
    }

    internal void DrawHandsPrompt(string? asking) {
        handsAsking = asking ?? string.Empty;
        if(handsAsking.Length == 0 || !pairs.ByCode.TryGetValue(handsAsking, out var remote) || remote.Owner == 0) return;
        var name = pairs.NameOf(remote.Owner);
        // (auto deny: said no to at once - nothing shown)
        if(config.AutoDenyHands && !config.DefHandsOk) {
            DenyConsent(ConsentKind.Hands, handsAsking);
            around.ReleaseHandsOn(remote.Owner);
            if(LoggingOn) Log.Trace("hands", $"{around.Names.Who(remote)}: denied (auto)");
            EndHandsAsk();
            return;
        }
        var message = "想和你牵手。";
        var answer = ConsentPrompt("hands", remote, name, message);
        if(answer == ConsentChoice.Pending) return;
        RecordConsent(ConsentKind.Hands, answer, handsAsking, name);
        if(answer == ConsentChoice.Deny) {
            around.ReleaseHandsOn(remote.Owner);   // (and yours on theirs, if any)
            Log.Trace("hands", $"{around.Names.Who(remote)}: denied");
        } else if(answer == ConsentChoice.Always) Log.Trace("hands", $"{around.Names.Who(remote)}: accepted always");
        else Log.Trace("hands", $"{around.Names.Who(remote)}: accepted once");
        EndHandsAsk();
    }

}
