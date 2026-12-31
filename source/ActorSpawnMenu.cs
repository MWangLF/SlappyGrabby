using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiFileDialog;

namespace GrabbySlappy;

/// <summary>What a new actor can be made from, as a menu - and the window that picks its MCDF file.</summary>
internal sealed class ActorSpawnMenu(Actors ownActors, ActorPresetsWindow presetsWindow) {
    private readonly FileDialogManager actorFiles = new();

    /// <summary>(Each frame of the window it's in) the file picker and the presets' window, while they're open.</summary>
    internal void DrawDialogs() {
        actorFiles.Draw();
        presetsWindow.Draw();
    }

    /// <summary>(As its popup is opened) what other plugins have is read.</summary>
    internal void Opening() => presetsWindow.ReadOfOthers();

    /// <summary>The choices, inside an open popup.</summary>
    internal void Draw() {
        if(ImGui.Selectable("你的克隆体")) ownActors.SpawnActorClone();
        if(ImGui.Selectable("从 MCDF 文件加载……"))
            actorFiles.OpenFileDialog("选择 MCDF 文件", "MCDF{.mcdf}", (ok, path) => { if(ok && !string.IsNullOrEmpty(path)) ownActors.SpawnActorFromFile(path); });
        presetsWindow.DrawMenu();
    }

    /// <summary>Dual-theme styled spawn popup preserving clone, MCDF import, and all local/Plappy/Instant Edit actor presets.</summary>
    internal void DrawThemed(float width, float s) {
        if(UiDrawerShell.DrawPickOption("clone", FontAwesomeIcon.Clone, "你的克隆体", "复制你当前的外观、体型与装扮", width, s)) {
            ownActors.SpawnActorClone();
            UiTheme.CloseCurrentPopup();
        }
        ImGui.Spacing();
        if(UiDrawerShell.DrawPickOption("mcdf", FontAwesomeIcon.FileImport, "从 MCDF 文件载入…", "读取角色同步文件与 Mod 外观", width, s)) {
            actorFiles.OpenFileDialog("选择 MCDF 文件", "MCDF{.mcdf}", (ok, path) => { if(ok && !string.IsNullOrEmpty(path)) ownActors.SpawnActorFromFile(path); });
            UiTheme.CloseCurrentPopup();
        }
        presetsWindow.DrawThemedMenu(width, s);
    }
}
