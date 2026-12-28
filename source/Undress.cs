using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

/// <summary>What a piece of clothing turns into when it's taken off (nothing, unless picked) - and its dyes.</summary>
public sealed class UndressPiece {
    public uint Item;        // (the game's item; 0: nothing)
    public byte Dye1, Dye2;  // (the game's dyes; 0: none)
}

// Undressing: with a hand on someone (or yourself), the undress key takes off what's worn where the hand placed last
// is - head, top, gloves, legs or shoes - by setting that slot to "nothing" in Glamourer.
//   - yourself: at once, on your own character.
//   - a pair: they're asked ("... wants to take off your top" - always / once / no); on yes THEIR game does it, to their
//     own character - so it's their Glamourer, their choice, and whoever syncs with them sees it as they do.
//   - anyone else (NPCs, players who aren't pairs): nothing.
// What was worn is remembered the first time, and "/slappy redress" puts it all back.
internal sealed class Undressing(Settings config, SkinNow skinNow, StatCounts statCounts, Func<bool> PutPartsBack) {
    // (Glamourer's slots: head 3, body 4, hands 5, legs 7, feet 8)
    private static readonly (int Slot, string Name)[] UndressSlots = { (3, "头部装备"), (4, "上衣"), (5, "手套"), (7, "下装"), (8, "鞋子") };
    internal static string UndressName(int slot) { foreach(var s in UndressSlots) if(s.Slot == slot) return s.Name; return "衣物"; }
    internal static bool UndressSlotKnown(int slot) { foreach(var s in UndressSlots) if(s.Slot == slot) return true; return false; }

    // (Glamourer's slots: ears 9, neck 10, wrists 11, right ring 12, left ring 14)
    private static readonly (int Slot, string Name)[] UndressExtras = { (9, "耳环"), (10, "项链"), (11, "手镯"), (12, "右戒"), (14, "左戒"), (UndressFacewear, "面部饰品") };
    internal const int UndressFacewear = 100;   // (not one of Glamourer's equipment slots: its "bonus item" - glasses and the like; no dyes)
    // (every row, named and ordered as Glamourer's own equipment list)
    private static readonly (int Slot, string Name)[] UndressRows = {
        (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部"), (9, "耳环"), (10, "项链"), (11, "手镯"), (12, "右戒"), (14, "左戒"), (UndressFacewear, "面部饰品"),
    };
    private static readonly (int Slot, string Name)[] UndressPieceNames = { (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部") };

    internal static ReadOnlySpan<(int Slot, string Name)> Rows => UndressRows;
    internal static ReadOnlySpan<(int Slot, string Name)> Pieces => UndressPieceNames;

    internal static int GoesWith(Dictionary<int, int> with, int slot) =>
        with.TryGetValue(slot, out var picked) ? picked : UndressSlotKnown(slot) ? slot : 0;

    internal const string UndressSmallclothes = "内衣（NPC）";
    internal static uint UndressSmallclothesId(int slot) => uint.MaxValue - 256u - (uint)slot;   // (as Glamourer numbers it)

    /// <summary>(Kept only when it isn't the slot's default.)</summary>
    internal static void SetGoesWith(Dictionary<int, int> with, int slot, int with_) {
        if(with_ == (UndressSlotKnown(slot) ? slot : 0)) with.Remove(slot);
        else with[slot] = with_;
    }

    internal static UndressPiece PieceFor(Dictionary<int, UndressPiece> wearAs, int slot) {
        if(!wearAs.TryGetValue(slot, out var piece) || piece == null) wearAs[slot] = piece = new UndressPiece();
        return piece;
    }

    internal static string PieceName(int slot) {
        foreach(var (s, name) in UndressPieceNames) if(s == slot) return name;
        return "保持穿着";
    }

    /// <summary>Which piece a hand is on: by where on their body it rests (their own bones' heights).</summary>
    internal unsafe bool UndressSlotOf(HandHold hold, out int slot) {
        slot = 4;
        var kind = ZoneDef.All[hold.Zone].Kind;
        if(kind == ZoneKind.Hand) { slot = 5; return true; }
        if(kind == ZoneKind.Breasts) { slot = 4; return true; }
        if(kind is ZoneKind.Butt or ZoneKind.Thighs or ZoneKind.Penis or ZoneKind.Balls) { slot = 7; return true; }
        // (a resting hand slides: by where it is now, not by where it was first put)
        if(kind == ZoneKind.Skin && GrabMesh.SlidOnto(hold) is var part and not ZoneKind.Skin) { slot = part == ZoneKind.Breasts ? 4 : 7; return true; }
        if(!ObjectAlive(hold.Actor) || !Root(hold.Actor, out var at, out var turn, out var scale)) return false;
        var body = BodyFor(hold.Actor);
        var size = MathF.Max(scale.Y, 0.01f);
        var spot = Vector3.Transform(hold.Part.SurfaceWorld - at, Quaternion.Inverse(turn)) / size;
        if(kind == ZoneKind.Skin && hold.Spot.ClickedCloud is { } cloud && (uint)hold.Spot.ClickedVertex < (uint)cloud.Vertices.Count && Pose(hold.Actor, out _) is var pose && pose != null &&
           skinNow.SkinPointNow(body, pose, cloud, cloud.Vertices[hold.Spot.ClickedVertex], out var there, out _)) spot = there;
        if(!float.IsFinite(spot.X) || !float.IsFinite(spot.Y) || !float.IsFinite(spot.Z)) return false;
        if(!ModelPoint(hold.Actor, body, "j_kubi", out var neck) || !ModelPoint(hold.Actor, body, "j_kosi", out var pelvis)) return false;
        // a hand / wrist: gloves (not the one that touches)
        foreach(var bone in new[] { "j_te_l", "j_te_r" })
            if(!(hold.Spot.OwnBody && bone.EndsWith(SideName[hold.Side], StringComparison.Ordinal)) && ModelPoint(hold.Actor, body, bone, out var wrist) && Vector3.Distance(wrist, spot) < 0.13f) { slot = 5; return true; }
        if(spot.Y > neck.Y + 0.03f) { slot = 3; return true; }
        var shin = ModelPoint(hold.Actor, body, "j_asi_c_l", out var calf) ? calf.Y : pelvis.Y * 0.3f;
        if(spot.Y < shin) { slot = 8; return true; }
        if(spot.Y < pelvis.Y + 0.02f) { slot = 7; return true; }
        slot = 4;
        return true;
    }

    // ---------------------------------------------------------------- Glamourer (your own character only)

    private string? dressedState;             // what you wore before the first piece came off (Glamourer's own text of it)
    private ulong dressedFor;                 // (...and on which character)
    private readonly HashSet<int> underwearOn = new();   // (areas last taken off to the underwear layer - when what's worn can't be read)
    internal bool HasOutfit => dressedState != null;

    /// <summary>On another character than the one undressed: what that one wore isn't this one's to put on.</summary>
    internal void ForgetOthersClothes() {
        var now = LocalCharacterId();
        if(dressedFor == now) return;
        dressedFor = now;
        dressedState = null;
        underwearOn.Clear();
    }

    /// <summary>That piece off your own character (what you wore remembered first, for /slappy redress). The underwear
    /// layer on: to it first - and only once what's worn there is that layer's, on to the naked layer.</summary>
    internal void TakeOff(int slot, string by) {
        if(!UndressSlotKnown(slot) || Objects.LocalPlayer is not { } self) return;
        Log.Act("undress", $"{new OurText(UndressName(slot))} off");
        ForgetOthersClothes();
        try {
            var index = (int)self.ObjectIndex;
            var before = dressedState == null ? GlamourerState(index) : null;
            dressedState ??= before;
            // which layer: the underwear one, unless it's off, has nothing for this area, or is already worn (or the naked one is)
            var wearAs = config.UndressAs;
            var wearWith = config.UndressWith;
            var toUnderwear = false;
            if(config.UnderwearOn) {
                var rows = new List<int>();
                foreach(var (row, _) in UndressRows) if(GoesWith(config.UnderwearWith, row) == slot) rows.Add(row);
                if(rows.Count > 0) {
                    bool inUnderwear, inNaked = false;
                    if(WornIn(before ?? GlamourerState(index)) is { } worn) {
                        inUnderwear = rows.TrueForAll(r => Wearing(worn, r, config.UnderwearAs)) ||
                            // (just put on by us: its picked pieces are what's worn - a "nothing" Glamourer numbers its own way isn't held against it)
                            underwearOn.Contains(slot) && rows.TrueForAll(r => !(config.UnderwearAs.TryGetValue(r, out var p) && p is { Item: > 0 }) || Wearing(worn, r, config.UnderwearAs));
                        var nakedRows = new List<int>();
                        foreach(var (row, _) in UndressRows) if(GoesWith(config.UndressWith, row) == slot) nakedRows.Add(row);
                        inNaked = nakedRows.Count > 0 && nakedRows.TrueForAll(r => Wearing(worn, r, config.UndressAs));
                    } else inUnderwear = underwearOn.Contains(slot);
                    if(!inUnderwear && !inNaked) { toUnderwear = true; wearAs = config.UnderwearAs; wearWith = config.UnderwearWith; }
                }
            }
            // every slot set to come off with this area (as it comes: the piece itself): to what it's set to become -
            // nothing (item 0, no dye) unless picked. ("once": a manual change, as if you'd picked it in Glamourer yourself)
            var setItem = Interface.GetIpcSubscriber<int, byte, ulong, IReadOnlyList<byte>, uint, ulong, int>("Glamourer.SetItem.V3");
            var result = 0;
            var any = false;
            foreach(var (row, _) in UndressRows) {
                if(GoesWith(wearWith, row) != slot) continue;
                any = true;
                wearAs.TryGetValue(row, out var worn);
                int code;
                if(row == UndressFacewear)   // (Glamourer's "bonus item": glasses and the like - slot 1)
                    code = Interface.GetIpcSubscriber<int, byte, ulong, uint, ulong, int>("Glamourer.SetBonusItem").InvokeFunc(index, 1, worn?.Item ?? 0UL, 0u, 1UL);
                else if(worn is { Item: > 0 })
                    code = setItem.InvokeFunc(index, (byte)row, worn.Item, new List<byte> { worn.Dye1, worn.Dye2 }, 0u, 1UL);
                else code = setItem.InvokeFunc(index, (byte)row, 0UL, new List<byte> { worn?.Dye1 ?? 0, worn?.Dye2 ?? 0 }, 0u, 1UL);   // (nothing - with its dyes, if picked)
                if(code != 0 && (result == 0 || row == slot)) result = code;
            }
            if(!any) { Say($"[Slappy & Grabby] 你的{UndressName(slot)}没有设置要一起脱掉的东西（齿轮按钮里的脱衣页）。"); return; }
            if(result == 0) {
                statCounts.Count(ref config.StatUndressed);
                if(toUnderwear) underwearOn.Add(slot); else underwearOn.Remove(slot);
                Say(toUnderwear ? $"[Slappy & Grabby] 你的{UndressName(slot)}已脱到内衣层（{by}）——/slappy redress 可全部穿回。"
                    : $"[Slappy & Grabby] 你的{UndressName(slot)}已脱下（{by}）——/slappy redress 可全部穿回。");
            }
            else Say($"[Slappy & Grabby] Glamourer 没能脱下你的{UndressName(slot)}（代码 {result}）。");
            Log.Information($"[undress] {new OurText(UndressName(slot))} off{(toUnderwear ? " (underwear)" : string.Empty)} ({by}): Glamourer {result}");
        } catch(Exception ex) {
            Say("[Slappy & Grabby] 脱衣需要 Glamourer——但它不存在（或版本太旧）。");
            Log.Warning($"[undress] Glamourer: {ex}");
        }
    }

    // (Glamourer's names for its equipment slots, as in its state)
    private static readonly (int Slot, string Name)[] GlamourerSlotNames = {
        (3, "Head"), (4, "Body"), (5, "Hands"), (7, "Legs"), (8, "Feet"), (9, "Ears"), (10, "Neck"), (11, "Wrists"), (12, "RFinger"), (14, "LFinger"),
    };

    /// <summary>Glamourer's own text of what that character looks like now - null: it has none.</summary>
    private static string? GlamourerState(int index) {
        var (code, state) = Interface.GetIpcSubscriber<int, uint, (int, string?)>("Glamourer.GetStateBase64").InvokeFunc(index, 0u);
        return code == 0 && !string.IsNullOrEmpty(state) ? state : null;
    }

    /// <summary>What your character wears now, per slot (Glamourer's item ids; facewear: its glasses id) - null: it couldn't be read.</summary>
    internal Dictionary<int, ulong>? WornNow(int index) {
        try { return WornIn(GlamourerState(index)); }
        catch(Exception ex) {
            Log.Warning($"[undress] what's worn couldn't be read: {ex}");
            return null;
        }
    }

    /// <summary>The same out of that text: a version byte, then gzipped JSON.</summary>
    private Dictionary<int, ulong>? WornIn(string? state) {
        if(state == null) return null;
        try {
            var bytes = Convert.FromBase64String(state);
            if(bytes.Length < 2) return null;
            using var input = new System.IO.MemoryStream(bytes, 1, bytes.Length - 1);
            using var zip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
            using var json = JsonDocument.Parse(zip);
            var worn = new Dictionary<int, ulong>();
            if(json.RootElement.TryGetProperty("Equipment", out var equipment))
                foreach(var (slot, name) in GlamourerSlotNames)
                    if(equipment.TryGetProperty(name, out var piece) && piece.TryGetProperty("ItemId", out var id) && id.TryGetUInt64(out var item))
                        worn[slot] = item;
            if(json.RootElement.TryGetProperty("Bonus", out var bonus) && bonus.TryGetProperty("Glasses", out var glasses) &&
               glasses.TryGetProperty("BonusId", out var gid) && gid.TryGetUInt64(out var glassesId))
                worn[UndressFacewear] = glassesId;
            return worn;
        } catch(Exception ex) {
            Log.Warning($"[undress] what's worn couldn't be read: {ex}");
            return null;
        }
    }

    /// <summary>Whether that slot wears what the layer sets it to (nothing: Glamourer's "nothing" for the slot).</summary>
    internal static bool Wearing(Dictionary<int, ulong> worn, int slot, Dictionary<int, UndressPiece> wearAs) {
        var want = wearAs.TryGetValue(slot, out var piece) && piece != null ? piece.Item : 0u;
        if(!worn.TryGetValue(slot, out var got)) return slot == UndressFacewear && want == 0;
        if(slot == UndressFacewear) return got == want;
        if(want == 0) return got == 0 || got > uint.MaxValue - 200UL && got <= uint.MaxValue - 100UL;   // (Glamourer's "nothing" ids: just under the top)
        return got == want;
    }

    /// <summary>/slappy redress: what you wore before the first piece came off, back on.</summary>
    internal void RedressCommand() {
        if(Objects.LocalPlayer is not { } self) return;
        ForgetOthersClothes();
        var partsBack = PutPartsBack();   // (partial undressing: our mod options back)
        if(dressedState == null) { Say(partsBack ? "[Slappy & Grabby] 已重新穿好。" : "[Slappy & Grabby] 什么都没脱掉——不需要穿回。"); return; }
        try {
            // (flags: once + equipment only - your looks aren't touched)
            var result = Interface.GetIpcSubscriber<object, int, uint, ulong, int>("Glamourer.ApplyState").InvokeFunc(dressedState, (int)self.ObjectIndex, 0u, 0x01UL | 0x02UL);
            if(result == 0) { dressedState = null; underwearOn.Clear(); Say("[Slappy & Grabby] 已重新穿好。"); }
            else Say($"[Slappy & Grabby] Glamourer 没能穿回（代码 {result}）——请用自带的还原功能。");
        } catch(Exception ex) {
            Say("[Slappy & Grabby] 穿回衣物需要 Glamourer——但它不存在。");
            Log.Warning($"[undress] Glamourer: {ex}");
        }
    }
}

internal sealed partial class Holds {
    internal HandHold? LastPlaced() {
        HandHold? last = null;
        foreach(var h in ActingNow.Hands) if(h is { Releasing: false, Test: false } && (last == null || h.PlacedAt > last.PlacedAt)) last = h;
        return last;
    }
}

/// <summary>Handles the undress key, redress command, and synced undress requests and refusals between pairs.</summary>
internal sealed class UndressControls(Settings config, Keys keys, Holds holds, Undressing undressing, Consents consents,
    Consents.Participants people, Dictionary<string, RemotePlayer> remotes, PartialUndressing parts) {
    private const int UndressRedress = 99;    // (sent in the slot's place: not a piece off - everything back on)
    private int undressCount;                 // (sent: a new one is a new ask)
    private string undressTo = string.Empty;  // whose (their character's hash)
    private int undressSlot;

    /// <summary>Every frame: the undress key.</summary>
    internal void UpdateUndressKey() {
        if(!keys.Pressed(KeyList.Undress) || !config.Enabled || InPvPMatch || Conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]) return;
        if(Objects.LocalPlayer is not { } self) return;
        var last = holds.LastPlaced();
        if(last == null) { Say("[Slappy & Grabby] 先把一只手放到要脱衣服的位置。"); return; }
        var who = people.Pairs.PairOfCopy(last.Actor) is var real and not 0 ? real : last.Actor;
        if(!undressing.UndressSlotOf(last, out var slot)) return;
        if(who == self.Address) {
            if(parts.Looking) { Say("[Slappy & Grabby] 正在查找你手下的服装部件——请稍候。"); return; }
            if(!parts.Start(slot, last)) undressing.TakeOff(slot, "you");   // (look up the piece under the hand first - PartialUndress.cs)
            return;
        }
        if(people.Pairs.For(who) is not { } pair || people.Pairs.IdentOf(who) is not { Length: > 0 } ident) {
            Say("[Slappy & Grabby] 只能对你自己和你的配对玩家脱衣。");
            return;
        }
        if(LalaGuard(who)) return;
        undressCount++;
        undressTo = ident;
        undressSlot = slot;
        undressAskedAt = DateTime.UtcNow;
        Say($"[Slappy & Grabby] 已请求 {people.Pairs.NameOf(who)} 脱下{UndressName(slot)}。");
        Log.Information($"[undress] asked {APair(pair.Uid)}: {new OurText(UndressName(slot))}");
    }

    /// <summary>/slappy dress target (and the settings' button): your target - a pair - is asked to get dressed again
    /// (what they wore before the first piece came off); it's their game that does it. Yourself: at once.</summary>
    internal void RedressTargetCommand() {
        if(Objects.LocalPlayer is not { } self) return;
        if(Targets.Target is not { } target) { Say("[Slappy & Grabby] 先选中要穿回衣物的配对玩家。"); return; }
        var who = people.Pairs.PairOfCopy(target.Address) is var real and not 0 ? real : target.Address;
        if(who == self.Address) { undressing.RedressCommand(); return; }
        if(people.Pairs.For(who) is not { } pair || people.Pairs.IdentOf(who) is not { Length: > 0 } ident) {
            Say("[Slappy & Grabby] 只能让你自己和你的配对玩家重新穿好。");
            return;
        }
        undressCount++;
        undressTo = ident;
        undressSlot = UndressRedress;
        undressAskedAt = DateTime.UtcNow;
        Say($"[Slappy & Grabby] 已请求 {people.Pairs.NameOf(who)} 重新穿回服装。");
        Log.Information($"[undress] asked {APair(pair.Uid)}: redress");
    }

    // ---------------------------------------------------------------- sync

    // ("udn": whom you've just said no to - they're told, as with everything else)
    internal string UndressState() {
        var denied = consents.UndressRefusals();
        return (undressCount > 0 && undressTo.Length > 0 ? $",\"ud\":[{undressCount},\"{undressTo}\",{undressSlot}]" : string.Empty) + denied;
    }

    private DateTime undressAskedAt;

    /// <summary>(A pair's state:) their ask to undress - a new one, for you, with their hand on you: you're asked.</summary>
    internal void ReceiveUndress(RemotePlayer remote, JsonElement d) {
        var said = false;
        if(d.TryGetProperty("udn", out var no) && no.ValueKind == JsonValueKind.Array) {
            var me = Presence.MyIdent();
            foreach(var one in no.EnumerateArray()) said |= me.Length > 0 && one.ValueKind == JsonValueKind.String && one.GetString() == me;
        }
        if(said && !remote.Undress.UndressSaidNo && remote.Owner != 0 && undressTo == people.Pairs.IdentOf(remote.Owner) && (DateTime.UtcNow - undressAskedAt).TotalSeconds < 45)
            Say($"[Slappy & Grabby] {people.Pairs.NameOf(remote.Owner)} 拒绝了{(undressSlot == UndressRedress ? "重新穿衣。" : $"脱下{UndressName(undressSlot)}。")} ");
        remote.Undress.UndressSaidNo = said;
        var count = 0;
        var to = string.Empty;
        var slot = 0;
        if(d.TryGetProperty("ud", out var ud) && ud.ValueKind == JsonValueKind.Array && ud.GetArrayLength() == 3 &&
           ud[0].ValueKind == JsonValueKind.Number && ud[0].TryGetInt32(out var c) && ud[1].ValueKind == JsonValueKind.String &&
           ud[2].ValueKind == JsonValueKind.Number && ud[2].TryGetInt32(out var s)) {
            count = c; to = ud[1].GetString() ?? string.Empty; slot = s;
        }
        var isNew = remote.Undress.UndressCount >= 0 && count > remote.Undress.UndressCount;
        remote.Undress.UndressCount = count;   // (the first heard: only remembered - what was asked before you met isn't asked now)
        if(!isNew || !(UndressSlotKnown(slot) || slot == UndressRedress) || to.Length == 0 || to != Presence.MyIdent()) return;
        undressing.ForgetOthersClothes();
        if(slot == UndressRedress && !undressing.HasOutfit && !parts.AnyOff) return;   // (nothing was taken off)
        if(!config.Enabled || SelfLalafell || InPvPMatch) return;
        if((DateTime.UtcNow - remote.Undress.UndressAskedAt).TotalSeconds < 1) return;   // (not a stream of them)
        remote.Undress.UndressAskedAt = DateTime.UtcNow;
        remote.Undress.UndressWanted = slot;
    }

    /// <summary>Every frame: a pair's ask waiting - answered by their tick / "once", or the prompt.</summary>
    internal void UpdateUndressConsent() {
        if(Objects.LocalPlayer is not { } self) { consents.StopUndressAsk(); return; }
        var now = DateTime.UtcNow;
        foreach(var remote in remotes.Values) {
            if(remote.Undress.UndressWanted == 0) continue;
            // (over: they went, their hand's off you, or it's been a while)
            var handOnMe = remote.Undress.UndressWanted == UndressRedress;   // (dressing again: no hand needed)
            foreach(var h in remote.Hands) if(h is { Releasing: false } && h.Actor == self.Address) handOnMe = true;
            handOnMe |= parts.Agreed(remote);   // (partial undressing: agreed to, its piece still being looked up)
            if(remote.Owner == 0 || !handOnMe || (now - remote.Undress.UndressAskedAt).TotalSeconds > 30) {
                consents.ForgetUndress(remote.Uid);
                remote.Undress.UndressWanted = 0;
                continue;
            }
            if(consents.UndressToldNo(remote.Uid, now)) { remote.Undress.UndressWanted = 0; continue; }
            if(parts.Waiting(remote, self.Address)) {   // (partial undressing: which piece their hand is on, looked up first - their earlier ask's prompt gone meanwhile)
                consents.StopUndressAsk(remote.Uid);
                continue;
            }
            if(consents.UndressAgreed(remote.Uid, consume: true)) {
                var slot = remote.Undress.UndressWanted;
                remote.Undress.UndressWanted = 0;
                consents.StopUndressAsk(remote.Uid);
                if(slot == UndressRedress) undressing.RedressCommand();
                else if(!parts.TakeOff(remote, people.Pairs.NameOf(remote.Owner))) undressing.TakeOff(slot, people.Pairs.NameOf(remote.Owner));
                continue;
            }
            consents.AskUndress(remote.Uid, remote.Undress.UndressWanted);
        }
        if(consents.UndressRequest() is { } asking) DrawUndressPrompt(asking);
    }

    private void DrawUndressPrompt((string Uid, int Slot) asking) {
        if(!remotes.TryGetValue(asking.Uid, out var remote) || remote.Owner == 0) return;
        var name = people.Pairs.NameOf(remote.Owner);
        if(PassedOut.Me || consents.DeclinesUndress) {
            consents.DenyConsent(ConsentKind.Undress, asking.Uid);
            remote.Undress.UndressWanted = 0;
            if(LoggingOn) Log.Information($"[undress] {people.Names.Who(remote)}: denied (auto)");
            consents.StopUndressAsk(asking.Uid);
            return;
        }
        var message = asking.Slot == UndressRedress ? "想帮你把衣服穿回去。"
            : parts.Found(remote) is { } part ? $"想脱下你{UndressName(part.Slot)}的局部部件（通过你的 Mod 选项）。"
            : $"想脱下你的{UndressName(asking.Slot)}（通过 Glamourer）。";
        var answer = consents.ConsentPrompt("undress", remote, name, message);
        if(answer == ConsentChoice.Pending) return;
        consents.RecordConsent(ConsentKind.Undress, answer, asking.Uid, name);
        if(answer == ConsentChoice.Deny) {
            remote.Undress.UndressWanted = 0;
            Log.Information($"[undress] {people.Names.Who(remote)}: denied");
        } else if(answer == ConsentChoice.Always) Log.Information($"[undress] {people.Names.Who(remote)}: accepted always");
        else Log.Information($"[undress] {people.Names.Who(remote)}: accepted once");
        consents.StopUndressAsk(asking.Uid);
    }
}
