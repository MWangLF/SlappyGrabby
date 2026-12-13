using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using ObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

public sealed partial class Plugin {
    // Glamourer can replace the draw object without changing the underlying actor's kind or ModelCharaId.
    private static unsafe Human* DrawnHuman(nint actor) {
        if(actor == 0) return null;
        var draw = ((GameObjectStruct*)actor)->DrawObject;
        if(draw == null || draw->Object.GetObjectType() != ObjectType.CharacterBase) return null;
        return ((CharacterBase*)draw)->GetModelType() == CharacterBase.ModelType.Human ? (Human*)draw : null;
    }

    private static bool AdultBody(ushort raceSex, byte race, byte bodyType) =>
        bodyType == 1 && race is >= 1 and <= 8 and not 3 && raceSex % 100 == 1 &&
        raceSex / 100 is >= 1 and <= 18 and not (11 or 12);

    private static unsafe bool AdultHuman(nint actor) {
        var human = DrawnHuman(actor);
        return human != null && AdultBody(human->RaceSexId, human->Customize.Race, human->Customize.BodyType);
    }

    private static bool LocalKind(ObjectKind kind, BattleNpcSubKind subKind) => kind switch {
        ObjectKind.BattleNpc => subKind is BattleNpcSubKind.Pet or BattleNpcSubKind.Buddy or
            BattleNpcSubKind.None or BattleNpcSubKind.Combatant or BattleNpcSubKind.NpcPartyMember,
        ObjectKind.EventNpc or ObjectKind.Mount or ObjectKind.FollowMount or ObjectKind.Companion or
            ObjectKind.Ornament or ObjectKind.CardStand => true,
        _ => false,
    };

    private static unsafe bool PetContainer(GameObjectStruct* obj) =>
        obj->ObjectKind is ObjectKind.Mount or ObjectKind.Companion or ObjectKind.Ornament or ObjectKind.CardStand or ObjectKind.FollowMount ||
        (obj->ObjectKind == ObjectKind.BattleNpc && obj->BattleNpcSubKind is BattleNpcSubKind.Pet or BattleNpcSubKind.Buddy);

    private static unsafe bool LocalKind(nint actor) {
        var obj = (GameObjectStruct*)actor;
        return obj != null && LocalKind(obj->ObjectKind, obj->BattleNpcSubKind);
    }

    // A slot, an address and even the dummy entity ID can all be reused. Never resolve a saved target by name.
    private readonly record struct LocalActor(nint Address, int Index, ulong GameId, uint Territory,
        ObjectKind Kind, byte SubKind, uint Entity, uint Base, uint Owner, uint Layout) {
        // Used in the position/rotation callbacks too, where the current native object is already known.
        public unsafe bool Matches(GameObjectStruct* obj) => obj != null && (nint)obj == Address &&
            obj->ObjectIndex == Index && obj->ObjectKind == Kind && obj->SubKind == SubKind &&
            obj->EntityId == Entity && obj->BaseId == Base && obj->OwnerId == Owner && obj->LayoutId == Layout;
    }

    private unsafe bool SameLocalActor(LocalActor local) => WorldSteady() && Client.TerritoryType == local.Territory &&
        local.Index >= 0 && local.Index < Objects.Length && Objects[local.Index] is { } obj &&
        obj is not IPlayerCharacter && local.Matches((GameObjectStruct*)obj.Address) && obj.GameObjectId == local.GameId;

    private static unsafe bool HumanPoseReady(nint actor) {
        var pose = Pose(actor, out _);
        return pose != null && pose->Skeleton->Bones.Length > 0 && pose->ModelPose.Length > 0 && pose->LocalPose.Length > 0;
    }

    private bool LocalBodyReady(LocalActor local) => SameLocalActor(local) && HumanPoseReady(local.Address);
    private bool LocalReady(LocalActor local) => LocalBodyReady(local) && AdultHuman(local.Address);

    private unsafe bool TryLocalBody(IGameObject obj, out LocalActor local) {
        local = default;
        var actor = obj.Address;
        if(!WorldSteady() || actor == 0 || obj is IPlayerCharacter || actor == testClone || !LocalKind(actor) ||
           CloneOf(actor) != null || IsStandIn(actor) || !HumanPoseReady(actor)) return false;
        var native = (GameObjectStruct*)actor;
        local = new LocalActor(actor, obj.ObjectIndex, obj.GameObjectId, Client.TerritoryType, native->ObjectKind,
            native->SubKind, native->EntityId, native->BaseId, native->OwnerId, native->LayoutId);
        return SameLocalActor(local);
    }

    // Bare addresses can outlive the actor. Resolve once at the start, then use the saved slot each frame.
    private bool TryLocalBody(nint actor, out LocalActor local) {
        if(actor != 0 && WorldSteady())
            foreach(var obj in Objects) if(obj.Address == actor) return TryLocalBody(obj, out local);
        local = default;
        return false;
    }

    private bool TryLocalActor(nint actor, out LocalActor local) => TryLocalBody(actor, out local) && AdultHuman(actor);
}
