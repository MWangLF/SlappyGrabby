using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // Dalamud owns the shared texture. Its handle is valid only in the current frame.
    private static ISharedImmediateTexture? atlas;
    private static ISharedImmediateTexture? mascotAtlas;
    private static bool TryGetMascotAtlas(out ImTextureID handle) {
        mascotAtlas ??= Plugin.Textures.GetFromManifestResource(typeof(Plugin).Assembly, "GrabbySlappy.Ui.mascots.png");
        if(mascotAtlas.TryGetWrap(out var texture, out _)) {
            handle = texture.Handle;
            return true;
        }
        handle = default;
        return false;
    }

    private static bool TryGetAtlas(out ImTextureID handle) {
        atlas ??= Plugin.Textures.GetFromManifestResource(typeof(Plugin).Assembly, "GrabbySlappy.Ui.peach_violet.png");
        if(atlas.TryGetWrap(out var texture, out _)) {
            handle = texture.Handle;
            return true;
        }
        handle = default;
        return false;
    }
}
