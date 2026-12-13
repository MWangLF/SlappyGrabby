using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace GrabbySlappy;

// Undressing: with a hand on someone (or yourself), the undress key takes off what's worn where the hand placed last
// is - head, top, gloves, legs or shoes - by setting that slot to "nothing" in Glamourer.
//   - yourself: at once, on your own character.
//   - a pair: they're asked ("... wants to take off your top" - always / once / no); on yes THEIR game does it, to their
//     own character - so it's their Glamourer, their choice, and whoever syncs with them sees it as they do.
//   - an eligible local non-player: whole slots only. Other players still require a pair's consent.
// Keep the first outfit per changed slot. Redress leaves later manual changes alone.
public sealed partial class Plugin {
    // (Glamourer's slots: head 3, body 4, hands 5, legs 7, feet 8)
    private static readonly (int Slot, string Name)[] UndressSlots = { (3, "头部装备"), (4, "上衣"), (5, "手套"), (7, "下装"), (8, "鞋子") };
    private static string UndressName(int slot) { foreach(var s in UndressSlots) if(s.Slot == slot) return s.Name; return "衣物"; }
    private static bool UndressSlotKnown(int slot) { foreach(var s in UndressSlots) if(s.Slot == slot) return true; return false; }

    private const int UndressRedress = 99;    // (sent in the slot's place: not a piece off - everything back on)
    private bool undressKeyWas;
    private int undressCount;                 // (sent: a new one is a new ask)
    private string undressTo = string.Empty;  // whose (their character's hash)
    private int undressSlot;
    private readonly record struct WornPiece(ulong Item, byte Dye1 = 0, byte Dye2 = 0);
    private readonly record struct WearChange(WornPiece Before, WornPiece Applied);
    private readonly Dictionary<int, WearChange> dressedState = new();
    private ulong dressedFor;

    private readonly HashSet<string> undressOnce = new();
    private readonly Dictionary<string, DateTime> undressDenied = new();
    private (string Uid, int Slot)? undressAsking;

    /// <summary>Every frame: the undress key.</summary>
    private void UpdateUndressKey() {
        var down = config.UndressKey != 0 && CapturingKey == 0 && ComboDown(config.UndressKey);
        var pressed = down && !undressKeyWas;
        undressKeyWas = down;
        if(!pressed || !config.Enabled || Client.IsPvP || Conditions[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]) return;
        if(Objects.LocalPlayer is not { } self) return;
        // the hand placed last
        HandHold? last = null;
        foreach(var h in hands) if(h is { Releasing: false, Test: false } && (last == null || h.PlacedAt > last.PlacedAt)) last = h;
        if(last == null) { Say("[Slappy & Grabby] 先把一只手放到要脱衣服的位置。"); return; }
        if(!WorldSteady()) return;
        // A grip on a local actor must never turn into a request for a later occupant of that address.
        if(last.Local is { } local) {
            if(last.Actor != local.Address || !AdultHuman(self.Address) || !LocalReady(local)) {
                Say("[Slappy & Grabby] 角色已变化或不符合本地脱衣条件，已取消操作。");
                return;
            }
            if(UndressSlotOf(last, out var localSlot)) TakeOff(localSlot, NameOf(local.Address), local);
            return;
        }
        if(!ObjectAlive(last.Actor) || !UndressSlotOf(last, out var slot)) return;
        var who = PairOfCopy(last.Actor) is var real and not 0 ? real : last.Actor;
        if(who == self.Address) {
            if(partialSelf is { Done: false }) { Say("[Slappy & Grabby] 正在查找你手下的服装部件——请稍候。"); return; }
            partialSelf = StartPartial(slot, last);   // (partial undressing: the piece under the hand looked up first - PartialUndress.cs)
            if(partialSelf == null) TakeOff(slot, "you");
            return;
        }
        if(RemoteFor(who) is not { } pair || IdentOf(who) is not { Length: > 0 } ident) {
            Say("[Slappy & Grabby] 只能对自己、配对玩家或符合条件的本地人形目标脱衣。");
            return;
        }
        undressCount++;
        undressTo = ident;
        undressSlot = slot;
        Say($"[Slappy & Grabby] 已请求 {NameOf(who)} 脱下{UndressName(slot)}。");
        Log.Warning($"[undress] asked pair {pair.Uid}: {UndressName(slot)}");
    }

    /// <summary>/slappy dress target: only the selected actor. A pair still decides on their own client.</summary>
    private void RedressTargetCommand() {
        if(!WorldSteady() || Objects.LocalPlayer is not { } self) return;
        if(Targets.Target is not { } target) { Say("[Slappy & Grabby] 先选中要穿回衣物的目标。"); return; }
        var who = PairOfCopy(target.Address) is var real and not 0 ? real : target.Address;
        if(who == self.Address) { RedressSelf(); return; }
        if(RemoteFor(who) is not { } pair || IdentOf(who) is not { Length: > 0 } ident) {
            if(who == target.Address && AdultHuman(self.Address) && TryLocalActor(who, out var local)) {
                if(!RedressLocal(local)) Say("[Slappy & Grabby] 这个目标没有需要穿回的衣物。");
            } else Say("[Slappy & Grabby] 只能为自己、配对玩家或符合条件的本地人形目标穿回衣物。");
            return;
        }
        undressCount++;
        undressTo = ident;
        undressSlot = UndressRedress;
        Say($"[Slappy & Grabby] 已请求 {NameOf(who)} 重新穿好。");
        Log.Warning($"[undress] asked pair {pair.Uid}: redress");
    }

    /// <summary>Which piece a hand is on: by where on their body it rests (their own bones' heights).</summary>
    private unsafe bool UndressSlotOf(HandHold hold, out int slot) {
        slot = 4;
        var kind = ZoneDef.All[hold.Zone].Kind;
        if(kind == ZoneKind.Hand) { slot = 5; return true; }
        if(kind == ZoneKind.Breasts) { slot = 4; return true; }
        if(kind is ZoneKind.Butt or ZoneKind.Thighs or ZoneKind.Penis or ZoneKind.Balls) { slot = 7; return true; }
        if(!Root(hold.Actor, out var at, out var turn, out var scale)) return false;
        var body = BodyFor(hold.Actor);
        var size = MathF.Max(scale.Y, 0.01f);
        var spot = Vector3.Transform(hold.SurfaceWorld - at, Quaternion.Inverse(turn)) / size;
        if(!float.IsFinite(spot.X) || !float.IsFinite(spot.Y) || !float.IsFinite(spot.Z)) return false;
        if(!ModelPoint(hold.Actor, body, "j_kubi", out var neck) || !ModelPoint(hold.Actor, body, "j_kosi", out var pelvis)) return false;
        // a hand / wrist: gloves
        foreach(var bone in new[] { "j_te_l", "j_te_r" })
            if(ModelPoint(hold.Actor, body, bone, out var wrist) && Vector3.Distance(wrist, spot) < 0.13f) { slot = 5; return true; }
        if(spot.Y > neck.Y + 0.03f) { slot = 3; return true; }
        var shin = ModelPoint(hold.Actor, body, "j_asi_c_l", out var calf) ? calf.Y : pelvis.Y * 0.3f;
        if(spot.Y < shin) { slot = 8; return true; }
        if(spot.Y < pelvis.Y + 0.02f) { slot = 7; return true; }
        slot = 4;
        return true;
    }

    // ---------------------------------------------------------------- Glamourer

    private readonly HashSet<int> underwearOn = new();

    // Keep our own clothes across zone changes, never across a change of character.
    private bool SelectOwnLook() {
        var id = LocalCharacterId();
        if(id == 0) return false;
        if(dressedFor != id) {
            dressedState.Clear();
            underwearOn.Clear();
            dressedFor = id;
        }
        return true;
    }

    private bool LookReady(int index, LocalActor? local) => WorldSteady() && Objects.LocalPlayer is { } self &&
        (local is { } actor ? actor.Index == index && AdultHuman(self.Address) && LocalReady(actor)
                            : self.ObjectIndex == index && dressedFor != 0 && LocalCharacterId() == dressedFor);

    private void TakeOff(int slot, string by, LocalActor? local = null) {
        if(!UndressSlotKnown(slot) || !WorldSteady() || Objects.LocalPlayer is not { } self) return;
        var index = local?.Index ?? self.ObjectIndex;
        if((local == null && !SelectOwnLook()) || !LookReady(index, local) || WornNow(index) is not { } worn) {
            Say("[Slappy & Grabby] 无法读取当前角色的 Glamourer 装备，已取消脱衣。");
            return;
        }
        // Only the wearer chooses their underwear layer. Local non-players use whole slots directly.
        var toUnderwear = false;
        if(local == null && config.UnderwearOn) {
            var rows = UndressRows.Where(r => GoesWith(config.UnderwearWith, r.Slot) == slot).ToArray();
            var naked = UndressRows.Where(r => GoesWith(config.UndressWith, r.Slot) == slot).ToArray();
            var inUnderwear = rows.All(r => Wearing(worn, r.Slot, config.UnderwearAs) ||
                underwearOn.Contains(slot) && !(config.UnderwearAs.GetValueOrDefault(r.Slot) is { Item: > 0 }));
            toUnderwear = rows.Length > 0 && !inUnderwear && !(naked.Length > 0 && naked.All(r => Wearing(worn, r.Slot, config.UndressAs)));
        }
        var wearAs = toUnderwear ? config.UnderwearAs : config.UndressAs;
        var wearWith = toUnderwear ? config.UnderwearWith : config.UndressWith;
        var linked = UndressRows.Where(r => GoesWith(wearWith, r.Slot) == slot).ToArray();
        if(linked.Length == 0) { Say($"[Slappy & Grabby] {UndressName(slot)}没有设置要一起脱掉的东西（齿轮按钮里的脱衣页）。"); return; }
        if(linked.Any(r => !worn.ContainsKey(r.Slot))) {
            Say("[Slappy & Grabby] Glamourer 未返回完整的装备或染色数据，已取消脱衣。");
            return;
        }
        var changes = local is { } actor ? localLooks.GetValueOrDefault(actor) ?? new Dictionary<int, WearChange>() : dressedState;
        var changed = false;
        var failed = false;
        foreach(var (row, _) in linked) {
            var current = worn[row];
            var want = default(WornPiece);
            if(wearAs.GetValueOrDefault(row) is { Item: > 0 } p)
                want = row == UndressFacewear ? new WornPiece(p.Item) : new WornPiece(p.Item, p.Dye1, p.Dye2);
            // A new manual outfit becomes the baseline if the user deliberately undresses this slot again.
            var before = current;
            if(changes.TryGetValue(row, out var previous)) {
                if(previous.Applied == current) before = previous.Before;
                else changes.Remove(row);
            }
            if(current == want) continue;
            if(!WearSlot(index, local, row, want)) { failed = true; continue; }
            changed = true;
            if(before == want) changes.Remove(row);
            else changes[row] = new WearChange(before, want);
        }
        if(local is { } target) {
            if(changes.Count == 0) localLooks.Remove(target);
            else localLooks[target] = changes;
        }
        if(!changed) {
            Say(failed ? "[Slappy & Grabby] Glamourer 未能更改装备，请稍后重试。" : "[Slappy & Grabby] 这些部位已是设定的穿着。");
            return;
        }
        if(failed) { Say("[Slappy & Grabby] 部分装备未能更改，已更改的部位可用 /slappy redress 穿回。"); return; }
        if(local != null) { Say($"[Slappy & Grabby] {by}的{UndressName(slot)}已脱下，选中后用 /slappy dress target 穿回。"); return; }
        Count(ref config.StatUndressed);
        if(toUnderwear) underwearOn.Add(slot); else underwearOn.Remove(slot);
        Say(toUnderwear ? $"[Slappy & Grabby] 你的{UndressName(slot)}已脱到内衣层（{by}）——/slappy redress 可全部穿回。"
            : $"[Slappy & Grabby] 你的{UndressName(slot)}已脱下（{by}）——/slappy redress 可全部穿回。");
    }

    private bool WearSlot(int index, LocalActor? local, int row, WornPiece piece) {
        if(!LookReady(index, local)) return false;
        try {
            var code = row == UndressFacewear
                ? Interface.GetIpcSubscriber<int, byte, ulong, uint, ulong, int>("Glamourer.SetBonusItem").InvokeFunc(index, 1, piece.Item, 0u, 1UL)
                : Interface.GetIpcSubscriber<int, byte, ulong, IReadOnlyList<byte>, uint, ulong, int>("Glamourer.SetItem.V3")
                    .InvokeFunc(index, (byte)row, piece.Item, new byte[] { piece.Dye1, piece.Dye2 }, 0u, 1UL);
            if(code == 0) return true;
            Log.Warning($"[undress] Glamourer slot {row}: {code}");
        } catch(Exception ex) { Log.Warning($"[undress] Glamourer slot {row}: {ex.Message}"); }
        return false;
    }

    // (Glamourer's names for its equipment slots, as in its state)
    private static readonly (int Slot, string Name)[] GlamourerSlotNames = {
        (3, "Head"), (4, "Body"), (5, "Hands"), (7, "Legs"), (8, "Feet"), (9, "Ears"), (10, "Neck"), (11, "Wrists"), (12, "RFinger"), (14, "LFinger"),
    };

    /// <summary>Glamourer state: version byte, then gzipped JSON. Omit unreadable slots rather than assuming empty gear.</summary>
    private Dictionary<int, WornPiece>? WornNow(int index) {
        try {
            var (code, state) = Interface.GetIpcSubscriber<int, uint, (int, string?)>("Glamourer.GetStateBase64").InvokeFunc(index, 0u);
            if(code != 0 || string.IsNullOrEmpty(state)) return null;
            var bytes = Convert.FromBase64String(state);
            if(bytes.Length < 2) return null;
            using var input = new System.IO.MemoryStream(bytes, 1, bytes.Length - 1);
            using var zip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
            using var json = JsonDocument.Parse(zip);
            var worn = new Dictionary<int, WornPiece>();
            if(json.RootElement.TryGetProperty("Equipment", out var equipment))
                foreach(var (slot, name) in GlamourerSlotNames)
                    if(equipment.TryGetProperty(name, out var piece) && piece.TryGetProperty("ItemId", out var id) && id.TryGetUInt64(out var item) &&
                       piece.TryGetProperty("Stain", out var first) && first.TryGetByte(out var dye1) &&
                       piece.TryGetProperty("Stain2", out var second) && second.TryGetByte(out var dye2)) {
                        // SetItem uses zero for Glamourer's slot-specific "nothing" IDs. Keep custom item IDs at 64 bits.
                        // Glamourer uses RFinger's empty item for both rings.
                        if(item == uint.MaxValue - 128UL - (uint)(slot == 14 ? 12 : slot)) item = 0;
                        worn[slot] = new WornPiece(item, dye1, dye2);
                    }
            if(json.RootElement.TryGetProperty("Bonus", out var bonus) && bonus.TryGetProperty("Glasses", out var glasses) &&
               glasses.TryGetProperty("BonusId", out var gid) && gid.TryGetUInt64(out var glassesId))
                worn[UndressFacewear] = new WornPiece(glassesId);
            return worn;
        } catch(Exception ex) {
            if(LoggingOn) Log.Warning($"[undress] what's worn couldn't be read: {ex.Message}");
            return null;
        }
    }

    private static bool Wearing(Dictionary<int, WornPiece> worn, int slot, Dictionary<int, UndressPiece> wearAs) =>
        worn.TryGetValue(slot, out var got) && got.Item == (wearAs.GetValueOrDefault(slot)?.Item ?? 0u);

    // Restore only slots we still own, including their dyes. Failed reads and writes remain retryable.
    private void RestoreLook(int index, LocalActor? local, Dictionary<int, WearChange> changes, string name) {
        if(!LookReady(index, local) || WornNow(index) is not { } worn) {
            Say($"[Slappy & Grabby] 暂时无法读取{name}的装备，已保留穿回记录。");
            return;
        }
        var manual = 0;
        var wrote = false;
        foreach(var (row, change) in changes) {
            if(!worn.TryGetValue(row, out var current)) continue;
            if(current == change.Applied) {
                wrote |= WearSlot(index, local, row, change.Before);
                continue;
            }
            if(current != change.Before) manual++;
            changes.Remove(row);
        }
        // Confirm the whole batch with one read. A later retry also recognizes an already restored slot.
        if(wrote && LookReady(index, local) && WornNow(index) is { } after)
            foreach(var (row, change) in changes)
                if(after.TryGetValue(row, out var restored) && restored == change.Before) changes.Remove(row);
        var kept = manual > 0 ? $"（保留了 {manual} 个后来改过的部位）" : string.Empty;
        Say(changes.Count == 0 ? $"[Slappy & Grabby] {name}已重新穿好{kept}。"
            : $"[Slappy & Grabby] {name}还有 {changes.Count} 个部位未能穿回{kept}，可稍后重试。");
    }

    // Only an explicit local /slappy redress or the matching button includes other local actors.
    private void RedressCommand() {
        if(!WorldSteady()) return;
        var anyLocal = false;
        foreach(var actor in localLooks.Keys.ToArray()) anyLocal |= RedressLocal(actor);
        RedressSelf(quietIfEmpty: anyLocal);
    }

    private void RedressSelf(bool quietIfEmpty = false) {
        if(!WorldSteady() || Objects.LocalPlayer is not { } self) return;
        partialSelf = null;
        var partsBack = PutPartsBack();
        if(!SelectOwnLook()) { Say("[Slappy & Grabby] 暂时无法确认当前角色，请稍后重试。"); return; }
        if(dressedState.Count > 0) RestoreLook(self.ObjectIndex, null, dressedState, "你");
        else if(partsBack) Say("[Slappy & Grabby] 已重新穿好。");
        else if(!quietIfEmpty) Say("[Slappy & Grabby] 什么都没脱掉——不需要穿回。");
        if(dressedState.Count == 0) underwearOn.Clear();
    }

    // Keyed by the full identity captured at grip time. A redraw can temporarily hide the same actor.
    private readonly Dictionary<LocalActor, Dictionary<int, WearChange>> localLooks = new();

    private void UpdateLocalLooks() {
        foreach(var actor in localLooks.Keys)
            if(!SameLocalActor(actor)) localLooks.Remove(actor);
    }

    private bool RedressLocal(LocalActor actor) {
        if(!localLooks.TryGetValue(actor, out var changes)) return false;
        if(!SameLocalActor(actor)) { localLooks.Remove(actor); return false; }
        RestoreLook(actor.Index, actor, changes, NameOf(actor.Address));
        if(changes.Count == 0) localLooks.Remove(actor);
        return true;
    }

    private void ClearLocalLooks(bool restore) {
        if(!restore || !WorldSteady()) {
            localLooks.Clear();
            partialSelf = null;   // a pending lookup must not finish on a different character
            return;
        }
        // On disable keep failures for an explicit retry. On logout/zoning never touch a former slot.
        foreach(var actor in localLooks.Keys.ToArray()) RedressLocal(actor);
    }

    // ---------------------------------------------------------------- sync

    private string UndressState() =>
        undressCount > 0 && undressTo.Length > 0 ? $",\"ud\":[{undressCount},\"{undressTo}\",{undressSlot}]" : string.Empty;

    /// <summary>(A pair's state:) their ask to undress - a new one, for you, with their hand on you: you're asked.</summary>
    private void ReceiveUndress(RemotePlayer remote, JsonElement d) {
        var count = 0;
        var to = string.Empty;
        var slot = 0;
        if(d.TryGetProperty("ud", out var ud) && ud.ValueKind == JsonValueKind.Array && ud.GetArrayLength() == 3 &&
           ud[0].ValueKind == JsonValueKind.Number && ud[0].TryGetInt32(out var c) && ud[1].ValueKind == JsonValueKind.String &&
           ud[2].ValueKind == JsonValueKind.Number && ud[2].TryGetInt32(out var s)) {
            count = c; to = ud[1].GetString() ?? string.Empty; slot = s;
        }
        var isNew = remote.UndressCount >= 0 && count > remote.UndressCount;
        remote.UndressCount = count;   // (the first heard: only remembered - what was asked before you met isn't asked now)
        if(!isNew || !(UndressSlotKnown(slot) || slot == UndressRedress) || to.Length == 0 || to != MyIdent()) return;
        if(slot == UndressRedress && partialSwitches.Count == 0 && (dressedState.Count == 0 || dressedFor != LocalCharacterId())) return;
        if(!config.Enabled || SelfLalafell || Client.IsPvP) return;
        if((DateTime.UtcNow - remote.UndressAskedAt).TotalSeconds < 1) return;   // (not a stream of them)
        remote.UndressAskedAt = DateTime.UtcNow;
        remote.UndressWanted = slot;
    }

    /// <summary>Every frame: a pair's ask waiting - answered by their tick / "once", or the prompt.</summary>
    private void UpdateUndressConsent() {
        UpdatePartialUndress();
        if(Objects.LocalPlayer is not { } self) { undressAsking = null; return; }
        var now = DateTime.UtcNow;
        foreach(var remote in remotes.Values) {
            if(remote.UndressWanted == 0) continue;
            // (over: they went, their hand's off you, or it's been a while)
            var handOnMe = remote.UndressWanted == UndressRedress;   // (dressing again: no hand needed)
            foreach(var h in remote.Hands) if(h is { Releasing: false } && h.Actor == self.Address) handOnMe = true;
            handOnMe |= PartialAgreed(remote);   // (partial undressing: agreed to, its piece still being looked up)
            if(remote.Owner == 0 || !handOnMe || (now - remote.UndressAskedAt).TotalSeconds > 30) {
                if(undressAsking is { } was && was.Uid == remote.Uid) undressAsking = null;
                remote.UndressWanted = 0;
                continue;
            }
            if(undressDenied.TryGetValue(remote.Uid, out var until) && until > now) { remote.UndressWanted = 0; continue; }
            if(PartialWaiting(remote, self.Address)) {   // (partial undressing: which piece their hand is on, looked up first - their earlier ask's prompt gone meanwhile)
                if(undressAsking is { } shown && shown.Uid == remote.Uid) undressAsking = null;
                continue;
            }
            if(UndressWhitelisted(remote.Uid) || undressOnce.Remove(remote.Uid)) {
                var slot = remote.UndressWanted;
                remote.UndressWanted = 0;
                if(undressAsking is { } done && done.Uid == remote.Uid) undressAsking = null;
                if(slot == UndressRedress) RedressSelf();
                else if(!TakePartOff(remote, NameOf(remote.Owner))) TakeOff(slot, NameOf(remote.Owner));
                continue;
            }
            undressAsking ??= (remote.Uid, remote.UndressWanted);
        }
        if(undressAsking is { } asking && (!remotes.TryGetValue(asking.Uid, out var asker) || asker.UndressWanted == 0)) undressAsking = null;
        // (one question at a time: hands, the leash, then this)
        if(undressAsking != null && handsAsking.Length == 0 && leashAsking.Length == 0) DrawUndressPrompt();
    }

    private bool UndressWhitelisted(string uid) {
        foreach(var p in config.SyncPairs) if(p.Uid == uid) return p.UndressOk;
        return AutoPrefForUid(uid)?.UndressOk ?? config.DefUndressOk;
    }

    private void DrawUndressPrompt() {
        if(undressAsking is not { } asking || !remotes.TryGetValue(asking.Uid, out var remote) || remote.Owner == 0) return;
        var name = NameOf(remote.Owner);
        if(config.AutoDenyUndress && !config.DefUndressOk) {
            undressDenied[asking.Uid] = DateTime.UtcNow.AddSeconds(15);
            remote.UndressWanted = 0;
            if(LoggingOn) Log.Warning($"[undress] {name}: denied (auto)");
            undressAsking = null;
            return;
        }
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + viewport.Size / 2, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove |
                    ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse;
        using var _ = UiTheme.PushWindow(config.PurpleTheme, floating: true);
        if(!ImGui.Begin("##undressprompt", flags)) { ImGui.End(); return; }
        ImGui.TextColored(UiTheme.Violet, name);
        ImGui.SameLine(0, 4);
        ImGui.TextUnformatted(asking.Slot == UndressRedress ? "想帮你把衣服穿回去（恢复脱掉之前的穿着）。"
            : PartialFor(remote) is { } part ? $"想脱下你的{UndressName(part.Slot)}的局部部件（通过你的 Mod 选项——/slappy redress 可穿回）。"
            : $"想脱下你的{UndressName(asking.Slot)}（通过 Glamourer——/slappy redress 可穿回）。");
        ImGui.Spacing();
        var width = 120 * UiScale;
        var row = width * 3 + ImGui.GetStyle().ItemSpacing.X * 2;
        var free = ImGui.GetContentRegionAvail().X - row;
        if(free > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + free / 2);
        if(ImGui.Button("始终接受", new Vector2(width, 0))) {
            if(config.SyncPairs.FirstOrDefault(p => p.Uid == asking.Uid) is { } pair) pair.UndressOk = true;
            else if(AutoPrefMakeForUid(asking.Uid, name) is { } auto) auto.UndressOk = true;
            else undressOnce.Add(asking.Uid);
            Save();
            Log.Warning($"[undress] {name}: accepted always");
            undressAsking = null;
        }
        ImGui.SameLine();
        if(ImGui.Button("接受一次", new Vector2(width, 0))) {
            undressOnce.Add(asking.Uid);
            Log.Warning($"[undress] {name}: accepted once");
            undressAsking = null;
        }
        ImGui.SameLine();
        if(ImGui.Button("拒绝", new Vector2(width, 0))) {
            undressDenied[asking.Uid] = DateTime.UtcNow.AddSeconds(15);
            remote.UndressWanted = 0;
            Log.Warning($"[undress] {name}: denied");
            undressAsking = null;
        }
        ImGui.End();
    }
}
