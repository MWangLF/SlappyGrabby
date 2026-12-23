using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// Holding hands: a small window like the carry one - who, the ways of holding them (both hands one of them), where they
// stand (left / right, forward / back of you), and let go. Opens as the hands join; gone once nobody's hand is held.
public sealed partial class Plugin {
    internal PanelWindow holdHandsWindow = null!;
    private nint holdWindowFor;   // (who it was opened for: a new partner opens it again)

    /// <summary>(Every frame.) Opened as a hand's joined with someone new; closed once no hand's held.</summary>
    private void HoldHandsWindowTick() {
        var partner = HandPartner();
        if(partner == 0) { holdWindowFor = 0; if(holdHandsWindow.IsOpen) holdHandsWindow.IsOpen = false; return; }
        if(partner != holdWindowFor) {
            holdWindowFor = partner;
            holdHandsWindow.OpenIfClosed(partner == holdHandsWith ? holdButtonOrigin : null);
            holdButtonOrigin = null;
        }
    }

    /// <summary>The ways of holding hands, in the order /slappy cpose goes: hand in hand ones, then both hands.</summary>
    private static string HoldName(int kind, bool facing) => kind >= 0 ? HoldKinds[kind].Name : facing ? "双手" : "手牵手";

    /// <summary>This way (an index into the side or face list) for you two: your step set so the two counts add up to it.</summary>
    private void SetHoldPose(nint partner, int index, bool facing) {
        var list = facing ? FaceKinds : SideKinds;
        PickHoldStep(partner, index);
        Log.Warning($"[hands] hold pose: {HoldName(list[index], facing)}");
    }

    /// <summary>Your hand that holds theirs - its side (-1: none of yours does).</summary>
    private int MyHandOn(nint partner) {
        for(var s = 0; s < 2; s++)
            if(hands[s] is { Releasing: false, Leash: false } h && h.Actor == partner && ZoneDef.All[h.Zone].Kind == ZoneKind.Hand) return s;
        return -1;
    }

    /// <summary>Both hands held (face to face) - or back to one. False: you don't hold their hand (they hold yours: theirs to change).</summary>
    private unsafe bool SetBothHands(nint partner, bool both) {
        var mine = MyHandOn(partner);
        if(mine < 0) { Say("[Slappy & Grabby] 是对方在牵你的手——这要由对方改。"); return false; }
        var other = 1 - mine;
        if(both) {
            if(hands[other] is { Releasing: false } busy && busy.Actor == partner) return true;
            if(hands[other] is { Releasing: false }) { Say("[Slappy & Grabby] 你的另一只手正忙着。"); return false; }
            var theirAt = (Vector3)((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)partner)->Position;
            var hold = new HandHold {
                Side = other, Actor = partner, Zone = ZoneDef.HandZone(1 - other), HasTarget = true, Size = 1,
                SurfaceWorld = theirAt + Vector3.UnitY, OutwardWorld = Vector3.UnitZ, UpWorld = Vector3.UnitY,
            };
            hands[other] = hold;
            StartGrip(hold, hold.SurfaceWorld);
            bothFaceNow.Add(LedKey(partner));   // (face to face straight away - not only once you walk: LeadWalk.cs)
            Log.Warning("[hands] hold pose: both hands");
        } else {
            // (the hand in the other side's hand let go - the one toward them kept)
            if(hands[other] is { Releasing: false } h && h.Actor == partner) h.Releasing = true;
            Log.Warning("[hands] hold pose: back to one hand");
        }
        return true;
    }

    // ---- where they stand: left / right and forward / back of you, as you hold their hand (one way for hand in hand
    // and arm round, one for face to face) - kept in your settings, sent to them. Either of you can move it: the last
    // one to has it (theirs, set as you're placed by them, turned round to you placed by you)
    private double holdNudgeAt;   // (when you last moved it: unix seconds)

    // (three of them: your left hand's one, your right hand's one, and both hands face to face - for the plain way first,
    // then three more for each further way: each way its own)
    private Vector3 HoldNudge(int slot, int kind = -1) {
        var kept = config.HoldNudges;
        var at = (slot + 3 * (kind + 1)) * 3;
        if(kept == null || kept.Length < at + 3) return Vector3.Zero;
        var v = new Vector3(kept[at], 0, kept[at + 2]);
        return float.IsFinite(v.X) && float.IsFinite(v.Z) ? HoldClamp(slot, v) : Vector3.Zero;
    }

    /// <summary>How far left / right each can go: your left hand's one -0.5 to +2 m, your right hand's -2 to +0.5 m;
    /// face to face 2 m either way. (Back / forward: 2 m either way.)</summary>
    private static (float Min, float Max) HoldXRange(int slot) => slot switch { 0 => (-0.5f, 2f), 1 => (-2f, 0.5f), _ => (-2f, 2f) };
    private static Vector3 HoldClamp(int slot, Vector3 v) {
        var (min, max) = HoldXRange(slot);
        return new Vector3(Math.Clamp(v.X, min, max), 0, Math.Clamp(v.Z, -2f, 2f));
    }

    /// <summary>Which of your hands this one's in (0 left, 1 right; -1: neither).</summary>
    private int HoldSideOf(nint who) {
        var real = PairOfCopy(who) is var r and not 0 ? r : who;
        for(var s = 0; s < 2; s++) {
            var held = HoldSlotOf(s);
            if(held == 0) continue;
            if(held == who || (PairOfCopy(held) is var hr and not 0 ? hr : held) == real) return s;
        }
        return -1;
    }

    /// <summary>Where this one stands off their spot beside / in front of you: yours, or theirs if they moved it since.</summary>
    internal Vector3 HoldNudgeFor(nint who, bool facing) {
        var side = HoldSideOf(who);
        var slot = facing ? 2 : side < 0 ? 0 : side;
        var mine = HoldNudge(slot, NudgeKind(who, facing));
        var real = PairOfCopy(who) is var r and not 0 ? r : who;
        if(RemoteFor(real) is { HoldNudges: { Length: 6 } theirs } remote && remote.HoldNudgeAt > holdNudgeAt) {
            // (theirs for you: in their other hand to yours - you on their left, they're on your right)
            var theirSlot = facing ? 2 : 1 - slot;
            var v = new Vector3(theirs[theirSlot * 2], 0, theirs[theirSlot * 2 + 1]);
            // (theirs: you off them, as they face - beside you, facing your way: the other way round; face to face: the same)
            return HoldClamp(slot, facing ? v : -v);
        }
        return mine;
    }

    private int NudgeKind(nint who, bool facing) => who != 0 && SelfActor() is { } self ? HoldKindFor(self.Address, who, facing) : -1;

    private void SetHoldNudge(int slot, Vector3 v, nint who = 0, bool facing = false) {
        var size = 9 * (HoldKinds.Length + 1);
        if(config.HoldNudges == null || config.HoldNudges.Length < size) {
            var grown = new float[size];
            if(config.HoldNudges != null) Array.Copy(config.HoldNudges, grown, Math.Min(config.HoldNudges.Length, size));
            config.HoldNudges = grown;
        }
        var at = (slot + 3 * (NudgeKind(who, facing) + 1)) * 3;
        config.HoldNudges[at] = v.X; config.HoldNudges[at + 1] = 0; config.HoldNudges[at + 2] = v.Z;
        holdNudgeAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
    }

    private string HoldNudgeState() {
        if(holdNudgeAt <= 0) return string.Empty;
        // (as for the one you hold hands with now - the way you two hold them)
        var partner = HandPartner();
        int sideKind = NudgeKind(partner, false), faceKind = NudgeKind(partner, true);
        Vector3 left = HoldNudge(0, sideKind), right = HoldNudge(1, sideKind), face = HoldNudge(2, faceKind);
        // ("hnd": "hn" is who your hands just said no to, too - sent after this, it was the one read)
        return FormattableString.Invariant($",\"hnd\":[{left.X:0.###},{left.Z:0.###},{right.X:0.###},{right.Z:0.###},{face.X:0.###},{face.Z:0.###},{holdNudgeAt:0.###}]");
    }

    private static void ReceiveHoldNudge(RemotePlayer remote, System.Text.Json.JsonElement d) {
        // 0.1.1610+ sends offsets under "hnd". Older clients (1273..1606) may send both offsets
        // and a denial list under "hn", where TryGetProperty sees only the last one.
        static bool IsOffset(System.Text.Json.JsonElement value) {
            if(value.ValueKind != System.Text.Json.JsonValueKind.Array || value.GetArrayLength() != 7) return false;
            foreach(var part in value.EnumerateArray()) if(part.ValueKind != System.Text.Json.JsonValueKind.Number) return false;
            return true;
        }
        remote.HoldNudges = null;
        remote.HoldNudgeAt = 0;
        System.Text.Json.JsonElement list = default;
        var found = d.TryGetProperty("hnd", out var hnd) && IsOffset(hnd);
        if(found) list = hnd;
        else if(d.TryGetProperty("hn", out var hn)) {
            if(IsOffset(hn)) { list = hn; found = true; }
            else {
                foreach(var property in d.EnumerateObject())
                    if(property.NameEquals("hn") && IsOffset(property.Value)) { list = property.Value; found = true; }
            }
        }
        if(!found) return;
        var v = new float[6];
        for(var i = 0; i < 6; i++) v[i] = list[i].ValueKind == System.Text.Json.JsonValueKind.Number && list[i].TryGetSingle(out var f) && float.IsFinite(f) ? Math.Clamp(f, -2f, 2f) : 0f;
        remote.HoldNudges = v;
        remote.HoldNudgeAt = list[6].ValueKind == System.Text.Json.JsonValueKind.Number && list[6].TryGetDouble(out var t) && double.IsFinite(t) ? remote.PickedAt("hnd", t) : 0;
    }

    // ---- the two hands: who each holds (yours on theirs, or theirs on yours)
    private nint HoldSlotOf(int side) {
        if(hands[side] is { Releasing: false, Leash: false } h && ZoneDef.All[h.Zone].Kind == ZoneKind.Hand && SelfActor() is { } me && h.Actor != me.Address) return h.Actor;
        if(parkedHands[side] is { } parked) return parked.Actor;   // (put aside for a grab)
        if(SelfActor() is not { } self) return 0;
        foreach(var remote in remotes.Values) {
            if(remote.Owner == 0) continue;
            foreach(var t in remote.Hands)
                if(t is { Releasing: false, Leash: false } && t.Actor == self.Address && ZoneDef.All[t.Zone].Kind == ZoneKind.Hand && ZoneDef.HandSideOf(t.Zone) == side) return remote.Owner;
        }
        return 0;
    }

    /// <summary>Your target's hand taken in this hand of yours (they have to be right by you).</summary>
    private unsafe void HoldTargetWith(int side) {
        if(Objects.LocalPlayer is not { } self) return;
        var who = PickHoldHands(self);
        if(who == 0) { Say("[Slappy & Grabby] 先选中 5 米内要牵手的人。"); return; }
        if(hands[side] is { Releasing: false }) { Say("[Slappy & Grabby] 那只手正忙着。"); return; }
        var theirAt = (Vector3)((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)who)->Position;
        if(Horizontal(theirAt - self.Position).Length() > 1.5f) { Say("[Slappy & Grabby] 站到对方旁边才能牵起手。"); return; }
        var hold = new HandHold {
            Side = side, Actor = who, Zone = ZoneDef.HandZone(1 - side), HasTarget = true, Size = 1,
            SurfaceWorld = theirAt + Vector3.UnitY, OutwardWorld = Vector3.UnitZ, UpWorld = Vector3.UnitY,
        };
        hands[side] = hold;
        StartGrip(hold, hold.SurfaceWorld);
        if(RemoteFor(who) is { } asked && !HandsAgreed(asked)) Say($"[Slappy & Grabby] 已请求与 {NameOf(who)} 牵手——等待对方接受。");
        Log.Warning($"[hands] holding hands ({SideName[side]} hand) from the window");
    }

    private readonly HashSet<nint> bothFaceNow = new();   // (both hands picked: face to face now, standing or not)
    private double holdSwapUntil;   // (two swapped over: they're walked round to their new sides till then)
    private readonly System.Collections.Generic.Dictionary<nint, float> holdSwapSide = new();   // (...each one's new side: 1 your left, -1 your right)

    /// <summary>The two hands' people swapped over (or one moved to the other hand): each walks round to their new side.</summary>
    private void SwapHoldSlots() {
        var people = new nint[2];
        var mine = new bool[2];
        for(var s = 0; s < 2; s++) {
            people[s] = HoldSlotOf(s);
            mine[s] = hands[s] is { Releasing: false, Leash: false } h && h.Actor == people[s];
        }
        if(people[0] == 0 && people[1] == 0) return;
        if(people[0] != 0 && people[0] == people[1]) return;   // (both hands, one person: face to face)
        // a chain: the one in your hand holds someone else's too (or is held) - you swap places with them: whoever was on
        // their other side holds your hand now, and they go on past you (each one's own plugin sees to their own hands)
        var only = people[0] != 0 && people[1] == 0 ? 0 : people[1] != 0 && people[0] == 0 ? 1 : -1;
        if(only >= 0 && SelfActor() is { } me && LinkedElsewhere(people[only], me.Address) && IdentOf(people[only]) is { Length: > 0 } swapIdent) {
            holdChainTo = swapIdent;
            holdChainCount++;
            holdChainUntil = DateTime.UtcNow.AddSeconds(6);
            Log.Warning($"[hands] holding hands: swapping places with {NameOf(people[only])} (a chain)");
            if(!mine[only]) return;   // (they hold your hand: their side moves it)
        }
        else if((people[0] != 0 && !mine[0]) || (people[1] != 0 && !mine[1])) { Say("[Slappy & Grabby] 是对方在牵你的手——这要由对方改。"); return; }
        // (the hand they'd go to holds something else - a grab, a leash: that stays, nobody's moved onto it)
        for(var s = 0; s < 2; s++)
            if(people[1 - s] != 0 && people[s] == 0 && hands[s] is { Releasing: false }) { Say("[Slappy & Grabby] 那只手正忙着。"); return; }
        var old = new[] { hands[0], hands[1] };
        for(var s = 0; s < 2; s++) {
            var who = people[1 - s];
            if(who == 0) { hands[s] = null; continue; }
            var was = old[1 - s]!;
            var hold = new HandHold {
                Side = s, Actor = who, Zone = ZoneDef.HandZone(1 - s), HasTarget = true, Size = was.Size,
                SurfaceWorld = was.SurfaceWorld, OutwardWorld = was.OutwardWorld, UpWorld = was.UpWorld,
            };
            hands[s] = hold;
            StartGrip(hold, hold.SurfaceWorld);
            holdSwapSide[LedKey(who)] = s == 0 ? 1f : -1f;
            if(led.TryGetValue(LedKey(who), out var l)) l.Side = s == 0 ? 1f : -1f;
        }
        holdSwapUntil = clock.Elapsed.TotalSeconds + 4;
        Log.Warning("[hands] holding hands: swapped sides");
    }

    // ---- swapping places along a chain: sent to everyone (each one does their own hands)
    private string holdChainTo = string.Empty;
    private int holdChainCount;
    private DateTime holdChainUntil;

    private string HoldChainState() =>
        holdChainTo.Length > 0 && DateTime.UtcNow < holdChainUntil ? $",\"hsw\":\"{holdChainTo}\",\"hswn\":{holdChainCount}" : $",\"hswn\":{holdChainCount}";

    /// <summary>Someone in the chain holds hands with somebody besides you (either holding theirs or theirs holding).</summary>
    private bool LinkedElsewhere(nint who, nint me) {
        var real = PairOfCopy(who) is var r and not 0 ? r : who;
        foreach(var remote in remotes.Values) {
            if(remote.Owner == 0) continue;
            var theirs = PairOfCopy(remote.Owner) is var ro and not 0 ? ro : remote.Owner;
            foreach(var t in remote.Hands) {
                if(t is not { Releasing: false, Leash: false } || ZoneDef.All[t.Zone].Kind != ZoneKind.Hand) continue;
                var on = PairOfCopy(t.Actor) is var ra and not 0 ? ra : t.Actor;
                if(theirs == real && on != me && on != real) return true;            // (they hold someone else's)
                if(on == real && theirs != me && theirs != real) return true;         // (someone else holds theirs)
            }
        }
        return false;
    }

    /// <summary>(A pair's state:) they swap places with whoever they say. Here: if that's you, let go of everyone but them
    /// (and take theirs in the hand toward who you let go of); if you hold hands with that one, theirs is yours now.</summary>
    private void ReceiveHoldChain(RemotePlayer remote, System.Text.Json.JsonElement d) {
        var count = d.TryGetProperty("hswn", out var n) && n.ValueKind == System.Text.Json.JsonValueKind.Number && n.TryGetInt32(out var c) ? c : 0;
        var was = remote.HoldChainCount;
        remote.HoldChainCount = count;
        if(was < 0 || count <= was || !d.TryGetProperty("hsw", out var to) || to.ValueKind != System.Text.Json.JsonValueKind.String) return;
        var swapper = remote.Owner;
        if(swapper == 0 || !byIdent.TryGetValue(to.GetString() ?? string.Empty, out var swapped) || swapped == 0 || SelfActor() is not { } me) return;
        var swapperReal = PairOfCopy(swapper) is var sr and not 0 ? sr : swapper;
        Log.Warning($"[hands] {NameOf(swapper)} swaps places with {(swapped == me.Address ? "you" : NameOf(swapped))} (a chain)");
        if(swapped == me.Address) {
            // you: everyone but them let go of; their hand moved to the hand toward whoever that was
            var toward = -1;
            for(var s = 0; s < 2; s++) {
                var other = HoldSlotOf(s);
                if(other == 0 || (PairOfCopy(other) is var o and not 0 ? o : other) == swapperReal) continue;
                toward = s;
                if(hands[s] is { Releasing: false } h && h.Actor == other) h.Releasing = true;
            }
            var mineOn = MyHandOn(swapper) is var m and >= 0 ? m : MyHandOn(swapperReal);
            if(toward >= 0 && mineOn >= 0 && mineOn != toward) MoveHoldTo(mineOn, toward);
            return;
        }
        // you hold hands with the one they swap with: the swapper's hand instead, in the same hand of yours
        for(var s = 0; s < 2; s++) {
            var other = HoldSlotOf(s);
            if(other == 0 || (PairOfCopy(other) is var o and not 0 ? o : other) != (PairOfCopy(swapped) is var so and not 0 ? so : swapped)) continue;
            if(hands[s] is { Releasing: false } h && h.Actor == other) h.Releasing = true;
            var hold = new HandHold {
                Side = s, Actor = swapperReal, Zone = ZoneDef.HandZone(1 - s), HasTarget = true, Size = 1,
                SurfaceWorld = hands[s]?.SurfaceWorld ?? Vector3.Zero, OutwardWorld = Vector3.UnitZ, UpWorld = Vector3.UnitY,
            };
            unsafe { hold.SurfaceWorld = (Vector3)((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)swapperReal)->Position + Vector3.UnitY; }
            hands[s] = hold;
            StartGrip(hold, hold.SurfaceWorld);
            holdSwapSide[LedKey(swapperReal)] = s == 0 ? 1f : -1f;
            holdSwapUntil = clock.Elapsed.TotalSeconds + 4;
            return;
        }
    }

    /// <summary>Your hold moved from one hand to the other (they walk round to that side).</summary>
    private void MoveHoldTo(int from, int to) {
        if(hands[from] is not { Releasing: false } was) return;
        var hold = new HandHold {
            Side = to, Actor = was.Actor, Zone = ZoneDef.HandZone(1 - to), HasTarget = true, Size = was.Size,
            SurfaceWorld = was.SurfaceWorld, OutwardWorld = was.OutwardWorld, UpWorld = was.UpWorld,
        };
        hands[from] = null;
        hands[to] = hold;
        StartGrip(hold, hold.SurfaceWorld);
        holdSwapSide[LedKey(was.Actor)] = to == 0 ? 1f : -1f;
        holdSwapUntil = clock.Elapsed.TotalSeconds + 4;
    }

    internal bool HoldSwapping {
        get {
            if(clock.Elapsed.TotalSeconds < holdSwapUntil) return true;
            if(holdSwapSide.Count > 0) holdSwapSide.Clear();
            return false;
        }
    }

    private sealed class HoldHandsWindow : ZoomWindow {
        private int dragFrom = -1;

        public override void Update() {
            if(IsOpen && Panel.Docked && (SelfActor() is null || plugin.HandPartner() == 0)) IsOpen = false;
        }

        public HoldHandsWindow(Plugin plugin) : base(plugin, "牵手###GrabbySlappyHoldHands",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse,
            icon: Dalamud.Interface.FontAwesomeIcon.HandHoldingHeart,
            defaultSize: new Vector2(504, 286),
            minSize: new Vector2(452, 240)) {
        }

        protected override void DrawBody() {
            var s = UiScale;
            if(SelfActor() is not { } self || plugin.HandPartner() == 0) { IsOpen = false; return; }
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var hovered = -1;
            nint[] people = { plugin.HoldSlotOf(0), plugin.HoldSlotOf(1) };
            var partner = people[0] != 0 ? people[0] : people[1];
            var facing = plugin.FacingPair(self.Address, partner);
            var keep = false;
            var draw = ImGui.GetWindowDrawList();

            // Top row: Left hand slot card + centered Swap button + Right hand slot card
            var swapSide = MathF.Round(30f * s);
            var gap = MathF.Round(8f * s);
            var colW = MathF.Floor((width - swapSide - gap * 2f) * 0.5f);
            var cardH = MathF.Round(70f * s);
            var rowOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());

            for(var side = 0; side < 2; side++) {
                var who = people[side];
                var isRight = side == 1;
                var cardX = isRight ? rowOrigin.X + width - colW : rowOrigin.X;
                var cardMin = new Vector2(cardX, rowOrigin.Y);
                var cardSize = new Vector2(colW, cardH);
                var closeSide = MathF.Round(22f * s);
                var pad = MathF.Round(10f * s);
                var draggingThis = dragFrom == side;

                // Submit top-right release button hit first so it never gets occluded by the full card hit box
                var closeMin = new Vector2(cardMin.X + colW - pad - closeSide, cardMin.Y + MathF.Round(8f * s));
                UiTheme.ToolButtonState? closeBtn = null;
                if(who != 0) {
                    ImGui.SetCursorScreenPos(closeMin);
                    closeBtn = UiTheme.HitToolButton($"holdgo{side}", $"松开 {plugin.NameOf(who)}", closeSide);
                }

                ImGui.SetCursorScreenPos(cardMin);
                var hovKey = ImGui.GetID($"##holdcard_{side}");
                var clicked = ImGui.InvisibleButton($"##holdslot{side}", cardSize);
                var cardHovered = ImGui.IsItemHovered();
                var cardDown = ImGui.IsItemActive();
                var rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);
                var dragTargetHovered = dragFrom >= 0 && dragFrom != side && ImGui.IsMouseHoveringRect(cardMin, cardMin + cardSize);
                if(cardHovered || dragTargetHovered) hovered = side;

                var overClose = closeBtn is { Hovered: true } || closeBtn is { Down: true };
                if(overClose) clicked = false;

                var h = UiTheme.HoverLevel(hovKey, cardHovered && !overClose, cardDown && !overClose);
                var bg = draggingThis ? UiTheme.AccentSoft
                    : who != 0 ? Vector4.Lerp(UiTheme.CardBg, UiTheme.CardBgHover, h)
                    : Vector4.Lerp(UiTheme.TileBg, UiTheme.TileHover, h);
                var border = draggingThis ? UiTheme.BorderActive
                    : who != 0 ? Vector4.Lerp(UiTheme.WithAlpha(UiTheme.BorderActive, 0.45f), UiTheme.BorderActive, h)
                    : Vector4.Lerp(UiTheme.Border, UiTheme.BorderActive, h);
                UiTheme.DrawBevelBox(draw, cardMin, cardMin + cardSize, bg, border, UiTheme.CardRounding,
                    pressed: cardDown && !overClose, shadow: true, borderWidth: who != 0 || h > 0.2f ? 1.2f : 1f, hovered: cardHovered && !overClose);

                if(dragTargetHovered)
                    UiTheme.DrawGlowBorder(draw, cardMin, cardMin + cardSize, 0.85f, UiTheme.CardRounding);

                // Top meta row: Hand badge (L/R) + pose pill
                var badgeText = side == 0 ? "L 左手" : "R 右手";
                var badgeTextSz = ImGui.CalcTextSize(badgeText);
                var badgeSz = new Vector2(MathF.Round(badgeTextSz.X + 12f * s), MathF.Round(18f * s));
                var badgeMin = new Vector2(cardMin.X + pad, cardMin.Y + MathF.Round(9f * s));
                draw.AddRectFilled(badgeMin, badgeMin + badgeSz,
                    ImGui.GetColorU32(who != 0 ? UiTheme.AccentSoft : UiTheme.SurfaceBg), MathF.Round(5f * s));
                draw.AddText(UiTheme.Snap(badgeMin + (badgeSz - badgeTextSz) * 0.5f),
                    ImGui.GetColorU32(who != 0 ? UiTheme.Highlight : UiTheme.TextMuted), badgeText);

                var faceToFace = who != 0 && plugin.FacingPair(self.Address, who);
                var poseLabel = who != 0 ? HoldName(plugin.HoldKindFor(self.Address, who, faceToFace), faceToFace) : "空位";
                var poseX = badgeMin.X + badgeSz.X + MathF.Round(6f * s);
                var poseRight = who != 0 ? closeMin.X - MathF.Round(6f * s) : cardMin.X + colW - pad;
                UiTheme.Label(draw, new Vector2(poseX, badgeMin.Y + badgeSz.Y * 0.5f), MathF.Max(10f, poseRight - poseX),
                    poseLabel, who != 0 ? UiTheme.Highlight : UiTheme.TextMuted);

                // Main name / action prompt row
                var contentY = cardMin.Y + MathF.Round(46f * s);
                if(who != 0) {
                    var whoName = plugin.NameOf(who);
                    UiTheme.Label(draw, new Vector2(cardMin.X + pad, contentY), colW - pad * 2f, whoName, UiTheme.Text);
                } else {
                    UiTheme.DrawIcon(draw, Dalamud.Interface.FontAwesomeIcon.Plus, new Vector2(cardMin.X + pad + 6f * s, contentY),
                        Vector4.Lerp(UiTheme.TextMuted, UiTheme.Highlight, h));
                    UiTheme.Label(draw, new Vector2(cardMin.X + pad + 18f * s, contentY), colW - pad * 2f - 18f * s,
                        "点击牵起当前目标", Vector4.Lerp(UiTheme.TextSoft, UiTheme.Text, h));
                }

                if(!overClose) {
                    UiTheme.Hint(who != 0
                        ? $"{plugin.NameOf(who)} · {poseLabel}\n左键：切换姿势 · 右键：选择全部姿势 · 拖动：左右手互换"
                        : "空闲手位。点击：牵起当前选中的目标。");
                }

                // Draw release button on top of the card
                if(closeBtn is { } cb)
                    UiTheme.DrawToolButton(cb, Dalamud.Interface.FontAwesomeIcon.Times, danger: true);

                if(closeBtn is { Clicked: true }) {
                    if(plugin.hands[side] is { Releasing: false } hnd && hnd.Actor == who) hnd.Releasing = true;
                    else plugin.ReleaseHandsOn(who);
                    if(people[1 - side] == 0 || people[1 - side] == who) { plugin.holdHandsMode.On = false; plugin.holdHandsCommand = false; }
                } else {
                    if(who != 0 && !overClose && cardDown && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 4 * s)) dragFrom = side;
                    if(clicked && who == 0 && dragFrom < 0) plugin.HoldTargetWith(side);
                    if(who != 0 && clicked && dragFrom < 0) plugin.NextHoldPose(who);
                    if(who != 0 && !overClose && rightClicked)
                        UiTheme.OpenPopup($"##holdposes{side}_{who}");
                }

                // Animated pose selection popup
                if(who != 0 && UiTheme.BeginPopup($"##holdposes{side}_{who}", 148f * s)) {
                    PosesMenu(self.Address, who, people);
                    UiTheme.EndPopup();
                }
            }

            // Centered swap button between the two hand cards
            ImGui.SetCursorScreenPos(new Vector2(rowOrigin.X + colW + gap, MathF.Floor(rowOrigin.Y + (cardH - swapSide) * 0.5f)));
            if(UiTheme.SoftButton("holdswap", string.Empty, Dalamud.Interface.FontAwesomeIcon.ArrowsAltH, swapSide, swapSide))
                plugin.SwapHoldSlots();
            UiTheme.Hint("互换左右手位置");

            ImGui.SetCursorScreenPos(new Vector2(rowOrigin.X, rowOrigin.Y + cardH + MathF.Round(8f * s)));

            // Position nudge card
            using(UiTheme.Card("hold_nudge_card", plugin.config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var bothSame = facing && people[0] != 0 && people[0] == people[1];
                var twoDistinct = !bothSame && people[0] != 0 && people[1] != 0;

                void DrawNudgeBlock(string heading, int slot, int idTag, nint who, float blockW) {
                    var startX = ImGui.GetCursorPosX();
                    var labelW = MathF.Ceiling(ImGui.CalcTextSize("前 / 后").X + 8f * s);
                    var resetSide = MathF.Round(24f * s);
                    var itemGap = MathF.Round(6f * s);
                    var sliderW = MathF.Max(70f * s, MathF.Floor(blockW - labelW - resetSide - itemGap * 2f));
                    var nudge = plugin.HoldNudgeFor(who, bothSame);

                    ImGui.TextColored(UiTheme.Highlight, heading);
                    ImGui.Spacing();

                    // Left / Right slider row
                    ImGui.SetCursorPosX(startX);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "左 / 右");
                    ImGui.SameLine(startX + labelW);
                    var x = nudge.X;
                    var (xMin, xMax) = HoldXRange(slot);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderFloat($"##holdx{idTag}", ref x, xMin, xMax, "%.2f m")) { nudge.X = Math.Clamp(x, xMin, xMax); plugin.SetHoldNudge(slot, nudge, who, bothSame); }
                    keep |= ImGui.IsItemDeactivatedAfterEdit();
                    ImGui.SameLine(0f, itemGap);
                    if(UiTheme.ToolButton($"holdresetx{idTag}", Dalamud.Interface.FontAwesomeIcon.Redo, "重置左右偏移", resetSide)) { nudge.X = 0; plugin.SetHoldNudge(slot, nudge, who, bothSame); keep = true; }

                    // Forward / Back slider row
                    ImGui.SetCursorPosX(startX);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "前 / 后");
                    ImGui.SameLine(startX + labelW);
                    var z = nudge.Z;
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderFloat($"##holdz{idTag}", ref z, -2f, 2f, "%.2f m")) { nudge.Z = z; plugin.SetHoldNudge(slot, nudge, who, bothSame); }
                    keep |= ImGui.IsItemDeactivatedAfterEdit();
                    ImGui.SameLine(0f, itemGap);
                    if(UiTheme.ToolButton($"holdresetz{idTag}", Dalamud.Interface.FontAwesomeIcon.Redo, "重置前后偏移", resetSide)) { nudge.Z = 0; plugin.SetHoldNudge(slot, nudge, who, bothSame); keep = true; }
                }

                if(bothSame) {
                    DrawNudgeBlock($"站位微调 · {plugin.NameOf(people[0])}（双手）", 2, 2, people[0], inner);
                } else if(twoDistinct) {
                    var halfW = MathF.Floor((inner - MathF.Round(12f * s)) * 0.5f);
                    var topY = ImGui.GetCursorPosY();
                    var leftX = ImGui.GetCursorPosX();
                    DrawNudgeBlock($"左手 · {plugin.NameOf(people[0])}", 0, 0, people[0], halfW);
                    var afterLeftY = ImGui.GetCursorPosY();
                    ImGui.SetCursorPos(new Vector2(leftX + inner - halfW, topY));
                    DrawNudgeBlock($"右手 · {plugin.NameOf(people[1])}", 1, 1, people[1], halfW);
                    ImGui.SetCursorPosY(MathF.Max(afterLeftY, ImGui.GetCursorPosY()));
                } else {
                    var activeSide = people[0] != 0 ? 0 : 1;
                    var sideName = activeSide == 0 ? "左手" : "右手";
                    DrawNudgeBlock($"站位微调 · {sideName} ({plugin.NameOf(people[activeSide])})", activeSide, activeSide, people[activeSide], inner);
                }
            }

            ImGui.Spacing();
            ImGui.TextColored(UiTheme.TextMuted, "提示：左键卡片切换姿势，右键选择全部姿势，拖拽卡片可左右互换。");

            if(keep) plugin.Save();
            if(dragFrom >= 0 && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                if(hovered >= 0 && hovered != dragFrom) plugin.SwapHoldSlots();
                dragFrom = -1;
            }
        }

        private void PosesMenu(nint me, nint who, nint[] people) {
            var s = UiScale;
            var facing = plugin.FacingPair(me, who);
            var current = plugin.HoldKindFor(me, who, facing);
            void Group(bool both) {
                var kinds = both ? FaceKinds : SideKinds;
                ImGui.TextColored(UiTheme.Highlight, both ? "面对面 · 双手" : "单手姿势");
                ImGui.Separator();
                for(var i = 0; i < kinds.Length; i++) {
                    var selected = facing == both && kinds[i] == current;
                    if(!ImGui.Selectable($"{HoldName(kinds[i], both)}##holdkind{both}_{i}", selected, ImGuiSelectableFlags.None, new Vector2(130f * s, 0f))) continue;
                    // Send the position in this group, not the global pose id.
                    if(!selected && (facing == both || plugin.SetBothHands(who, both))) plugin.SetHoldPose(who, i, both);
                    UiTheme.CloseCurrentPopup();
                }
            }
            Group(false);
            if(people[0] == 0 || people[1] == 0 || people[0] == people[1]) {
                ImGui.Spacing();
                Group(true);
            }
        }
    }
}