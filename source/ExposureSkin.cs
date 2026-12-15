using System;

namespace GrabbySlappy;

public sealed partial class Plugin {
    // Only the two successful ShotHitSkin branches enter here. Render thread: copy a verified
    // part id from the hit vertex and queue the contact. Never call IPC or resolve a name here.
    private void NoteSkinContact(ExposureBurst? burst, nint from, nint target, int vertex) {
        if(burst == null || LinkEpoch == 0 || target == 0 || target != linkFrame?.Me) return;
        try {
            var part = "";
            if(skins.TryGetValue(target, out var cloud) && (uint)vertex < cloud.Vertices.Count) {
                var point = cloud.Vertices[vertex];
                var bone = cloud.Patches is { } patches && (uint)point.MainBone < patches.Length ? patches[point.MainBone].Bone : -1;
                var name = (uint)bone < cloud.BoneNames.Count ? cloud.BoneNames[bone] : point.PartBone;
                part = point.Kind switch {
                    ZoneKind.Butt => "bt",
                    ZoneKind.Breasts => "ch",
                    _ when point.Area == TouchArea.Back => "bk",
                    ZoneKind.Belly => "st",
                    _ => ExposureJson.PartOf(name, point.RestNormal.Z)
                };
            }
            ObserveExposureContact(burst, from, target, part);
        } catch(Exception) { }
    }
}
