using System;
using SlappyProps;

namespace GrabbySlappy;

/// <summary>What takes both hands: eaten with a fork, ladled out of a pot, turned with a spatula. With the one you hold, or one lent for it.</summary>
internal sealed class Dining(PropDoings doings, Props props, PropWaits propWaits) : IDining {
    /// <summary>Eaten: with the fork, the spoon there is in the other hand, or with one lent for it. (Or from the fork's side: whatever's there to be eaten with it)</summary>
    public void Dine(RpItem held) {
        if(SelfActor() is not { } me || props.Scene is null || held.P.Busy) return;
        if(held.P.Rig.Kind == "cutlery") {
            bool Its(Prop q) => SceneDishes.Eaten(q) && SceneDishes.EatsWith(held.P, q);
            if(doings.RpHeldAs(me.Address, Its, out var dish) || doings.RpPlacedNear(me.Address, Its) is { } there && (dish = there) != null) doings.RpDo(held, Use.Dine, dish.P.Id);
            else doings.Say("附近没有能用这个吃的东西。");
            return;
        }
        if(!SceneDishes.Eaten(held.P)) { doings.Say("已经吃完了。"); return; }
        if(doings.RpHeldAs(me.Address, q => SceneDishes.EatsWith(q, held.P), out var fork)) { doings.RpDo(fork, Use.Dine, held.P.Id); return; }
        WithLent(me.Address, held, held.P.Rig.Eats, Use.Dine, held);
    }

    /// <summary>A bowl filled out of a pot: with the ladle there is, or one lent for it.</summary>
    public void Ladle(RpItem held) {
        if(SelfActor() is not { } me || props.Scene is not { } scene || held.P.Busy) return;
        static bool Bowl(Prop q) => PropScene.Open(q.Rig) && q.Rig.Bail.Length == 0 && q.Fill < .99f;
        if(held.P.Type == "rp_ladle") {
            if(doings.RpHeldAs(me.Address, Bowl, out var bowl) || doings.RpPlacedNear(me.Address, Bowl) is { } there && (bowl = there) != null) doings.RpDo(held, Use.Ladle, bowl.P.Id);
            else doings.Say("请拿着碗，或在汤锅旁放一个碗。");
            return;
        }
        if(scene.Moves.Dishes.PotFor(held.P.Grip.At, 1) == null) { doings.Say("请在伸手可及处放一锅汤。"); return; }
        if(doings.RpHeldAs(me.Address, q => q.Type == "rp_ladle", out var ladle)) { doings.RpDo(ladle, Use.Ladle, held.P.Id); return; }
        WithLent(me.Address, held, "rp_ladle", Use.Ladle, held);
    }

    /// <summary>One lent to work at something that stands there.</summary>
    public void WithTool(nint me, RpItem on, string tool, Use use) => WithLent(me, on, tool, use, on);

    /// <summary>With something lent for it, in the hand that's free: put away again after.</summary>
    private void WithLent(nint me, RpItem held, string tool, Use use, RpItem on) {
        var side = held.P.Side is { } hand ? 1 - RpSide(hand) : doings.RpHandFor(me, held.P.Grip.At);
        if(side < 0 || !doings.FreeHand(me, side)) { doings.Say("需要空出另一只手。"); return; }
        doings.Sips.RpHandOff(me, side);
        if(doings.Equip(me, side, tool, 0) is not { } lent) return;
        lent.Lent = true;
        propWaits.Models(lent.P.Id, use, on.P.Id, clock.Elapsed.TotalSeconds);
    }
}
