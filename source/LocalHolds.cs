using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private void StopLocalHolds() => TidyLocalHolds(true);

    // Run before sync, input and movement. An old hand must not attach itself to a new occupant of the slot.
    private void TidyLocalHolds(bool stop) {
        if(press?.Local is { } pressed && (stop || !LocalReady(pressed))) EndGrab();
        if(localCall is { } call) {
            if(holdHandsWith != call.Address) localCall = null;
            else if(stop || !LocalBodyReady(call) || SelfRiding()) DropLocalHold(call.Address);
        }
        for(var i = 0; i < hands.Length; i++) {
            Check(hands[i]);
            Check(parkedHands[i]);
            Check(preGposeHands[i]);
        }
        void Check(HandHold? hand) {
            if(hand?.Local is { } local && (stop || !LocalBodyReady(local) ||
               (ZoneDef.All[hand.Zone].Kind != ZoneKind.Hand && !AdultHuman(local.Address)))) DropLocalHold(local.Address);
        }
        for(var i = carries.Count - 1; i >= 0; i--)
            if(carries[i].Local is { } local && (stop || !LocalBodyReady(local) || SelfRiding() || NoFollowHere))
                DropLocalHold(local.Address);
        List<nint>? gone = null;
        foreach(var (actor, state) in led)
            if(state.Body is { } local && (stop || !LocalBodyReady(local))) (gone ??= new()).Add(actor);
        if(gone != null) foreach(var actor in gone) DropLocalHold(actor);
        if(stop && (System.Array.Exists(carryNow, static item => item.Local != null) || carryEase.Count != 0)) {
            carryNow = System.Array.FindAll(carryNow, static item => item.Local == null);
            foreach(var key in new List<(nint, nint)>(carryEase.Keys))
                if(carryEase[key].Local != null) carryEase.Remove(key);
        }
    }

    private unsafe void DropLocalHold(nint actor) {
        if(localCall?.Address == actor) {
            localCall = null;
            if(holdHandsWith == actor) {
                holdHandsWith = 0;
                holdHandsCommand = holdHandsJoined = holdHandsDown = holdHandsMode.On = false;
            }
        }
        for(var i = 0; i < hands.Length; i++) {
            if(hands[i]?.Local?.Address == actor) hands[i] = null;
            if(parkedHands[i]?.Local?.Address == actor) parkedHands[i] = null;
            if(preGposeHands[i]?.Local?.Address == actor) preGposeHands[i] = null;
        }
        if(press?.Target.Actor == actor) EndGrab();
        partners.Remove(actor);
        bothFaceNow.Remove(actor);
        holdSwapSide.Remove(actor);
        carries.RemoveAll(one => one.Local?.Address == actor);
        if(!led.TryGetValue(actor, out var state) || state.Body is not { } body) return;
        led.Remove(actor);
        try {
            // The model can disappear while the original actor is still present. Release only our changes.
            if(!SameLocalActor(body)) return;
            var character = (Character*)actor;
            if(state.Hidden) character->GameObject.EnableDraw();
            character->GameObject.SetDrawOffset(0, 0, 0);
            if(state.Anim != 0 && character->Timeline.BaseOverride == state.Anim) character->Timeline.BaseOverride = 0;
            character->Timeline.TimelineSequencer.SetSlotSpeed((uint)state.SpeedSlot, 1f);
            UnlockAnim(character, state);
        } finally { LetGoReal(actor); }
    }
}
