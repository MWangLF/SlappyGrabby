using System;
using System.Numerics;

namespace GrabbySlappy;

public sealed partial class Plugin {
    // Only the two successful ShotHit branches enter here. Render thread: copy a verified
    // part id from the hit vertex and queue the contact. Never call IPC or resolve a name here.
    private void NoteSkinContact(ExposureBurst? burst, nint from, nint target, int vertex, Vector3? ownRestNormal = null) {
        if(burst == null || LinkEpoch == 0 || target == 0 || target != linkFrame?.Me) return;
        try {
            var part = "";
            if(skins.TryGetValue(target, out var cloud) && (uint)vertex < cloud.Vertices.Count) {
                var point = cloud.Vertices[vertex];
                var bone = cloud.Patches is { } patches && (uint)point.MainBone < patches.Length ? patches[point.MainBone].Bone : -1;
                if((uint)bone >= cloud.BoneNames.Count && point.Bones is { Length: > 0 } && point.Weights is { Length: > 0 }) {
                    var main = 0;
                    for(var k = 1; k < point.Weights.Length && k < point.Bones.Length; k++)
                        if(point.Weights[k] > point.Weights[main]) main = k;
                    bone = point.Bones[main];
                }
                var name = (uint)bone < cloud.BoneNames.Count ? cloud.BoneNames[bone] : point.PartBone;
                var facingZ = ownRestNormal is { } ownN && float.IsFinite(ownN.Z) ? ownN.Z : point.RestNormal.Z;
                part = point.Kind switch {
                    ZoneKind.Butt => "bt",
                    ZoneKind.Breasts => "ch",
                    _ when point.Area == TouchArea.Back && (ownRestNormal == null || facingZ < -0.3f) => "bk",
                    ZoneKind.Belly => "st",
                    _ => ExposureJson.PartOf(name, facingZ)
                };
            }
            ObserveExposureContact(burst, from, target, part);
        } catch(Exception) { }
    }
}
