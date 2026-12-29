using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace GrabbySlappy;

public sealed partial class Plugin : IDalamudPlugin {
    private const string DualLoad = "普通版与 UI 版只能启用一个。请关闭两版，再重新启用要使用的版本。";
    private readonly Dictionary<string, CommandInfo> ownedCommands = new();
    private SharedConfigStore store = null!;
    private Runtime? runtime;
    private volatile string? blocked;
    private SharedConfigConflictException? pendingConflict;
    private volatile SharedConfigChoice chosenSource;
    private SharedConfigChoice confirmSource;
    private bool initializing, disposed, noticeClosed;
    private long nextExclusiveCheck;

    public Plugin(IDalamudPluginInterface pluginInterface) {
        if(pluginInterface.Create<Services>() == null) throw new InvalidOperationException("Couldn't load Dalamud's services.");
        Interface.ActivePluginsChanged += PluginsChanged;
        StartWithConfig(SharedConfigChoice.None);
        Interface.UiBuilder.Draw += DrawStartupNotice;
        Framework.Update += OnStartupUpdate;
    }

    private bool Exclusive() {
        if(blocked != null) return false;
        try {
            if(!Interface.InstalledPlugins.Any(p => p.InternalName == "GrabbySlappy" && p.IsLoaded) &&
               !SlashCommands.CommandNames.Any(name => Commands.Commands.TryGetValue(name, out var actual) &&
                   (!ownedCommands.TryGetValue(name, out var ours) || !ReferenceEquals(actual, ours)))) return true;
        } catch(Exception) { }
        blocked = DualLoad;
        return false;
    }

    private void RequireExclusive() {
        if(!Exclusive()) throw new SharedConfigException(DualLoad);
    }

    private void PluginsChanged(IActivePluginsChangedEventArgs args) {
        if(args.Kind == PluginListInvalidationKind.Loaded && args.AffectedInternalNames.Contains("GrabbySlappy")) blocked = DualLoad;
        runtime?.OnPluginsChanged();
        nextExclusiveCheck = 0;
    }

    private void StartWithConfig(SharedConfigChoice choice) {
        initializing = true;
        try {
            RequireExclusive();
            Settings.CodesApart = false;
            store ??= new SharedConfigStore(Interface.ConfigFile.DirectoryName!, Exclusive);
            var loaded = store.Load<Settings>(choice);
            pendingConflict = null;
            runtime = new Runtime(store, loaded, () => blocked != null, RegisterCommand, RemoveOwnedCommands, BlockStorage);
        } catch(SharedConfigConflictException conflict) {
            pendingConflict = conflict;
        } catch(SharedConfigException ex) {
            blocked ??= ex.Message;
            StopRuntime();
        } catch(Exception ex) {
            Log.Error(ex, "[startup] UI edition initialization failed");
            blocked ??= "初始化失败。请检查存档和插件冲突后重新加载 UI 版。";
            StopRuntime();
        } finally { initializing = false; }
    }

    private void BlockStorage() {
        blocked ??= "共享存档无法安全读写，UI 版已停止。请检查文件、备份和其他客户端，再重新加载。";
        runtime?.ResetCorruption();
    }

    private void StopRuntime() {
        var active = runtime;
        runtime = null;
        if(active != null) {
            try { active.Dispose(); } catch(Exception ex) { Log.Error(ex, "[startup] runtime stop failed"); }
        }
        RemoveOwnedCommands();
    }

    private void OnStartupUpdate(IFramework framework) {
        if(disposed || initializing) return;
        var now = Environment.TickCount64;
        if(blocked == null && now >= nextExclusiveCheck) {
            nextExclusiveCheck = now + 1000;
            Exclusive();
        }
        if(blocked != null) {
            if(runtime != null) StopRuntime();
            return;
        }
        if(pendingConflict != null && chosenSource != SharedConfigChoice.None) {
            var choice = chosenSource;
            chosenSource = SharedConfigChoice.None;
            StartWithConfig(choice);
        }
        if(runtime != null && blocked == null) runtime.OnFrameworkUpdate(framework);
    }

    private void RegisterCommand(string name, CommandInfo info) {
        RequireExclusive();
        if(!Commands.AddHandler(name, info)) throw new SharedConfigException(DualLoad);
        ownedCommands.Add(name, info);
    }

    private void RemoveOwnedCommands() {
        foreach(var (name, ours) in ownedCommands)
            if(Commands.Commands.TryGetValue(name, out var actual) && ReferenceEquals(actual, ours)) Commands.RemoveHandler(name);
        ownedCommands.Clear();
    }

    private void DrawStartupNotice() {
        var conflict = pendingConflict;
        if(noticeClosed || initializing || (blocked == null && conflict == null)) return;
        using var theme = UiTheme.PushWindow(true);
        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowSize(new Vector2(34 * ImGui.GetFontSize(), 0), ImGuiCond.Always);
        var visible = ImGui.Begin("Slappy & Grabby UI · 共享存档###SlappyUIStorage", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoDocking);
        try {
            if(!visible) return;
            if(blocked != null) {
                ImGui.TextWrapped(blocked);
                if(UiTheme.SoftButton("storage_close", "关闭提示")) noticeClosed = true;
                return;
            }
            if(conflict == null || chosenSource != SharedConfigChoice.None) return;
            ImGui.TextWrapped("普通版和旧 UI 版的同步资料不同。选择前 UI 版暂停启动，不会生成新同步码。");
            if(conflict.CharacterCount > 0) ImGui.TextWrapped($"有 {conflict.CharacterCount} 个角色的身份、配对或权限不同。");
            if(conflict.ServerConflict || conflict.UnboundConflict) {
                ImGui.TextWrapped(conflict.ServerConflict ? "两版使用了不同的同步服务器。" : "有旧同步身份尚未绑定角色，无法确认归属。");
                ImGui.TextWrapped("将只使用所选版本的整套同步资料，另一版独有的角色也不会自动导入。未选用的普通版角色文件会移到备份。");
            } else if(conflict.GlobalConflict) ImGui.TextWrapped("配对授权或身份绑定记录不同，将采用所选版本的记录。");
            ImGui.TextWrapped("此选择适用于全部冲突项。不会合并授权。保留旧 UI 原件，覆盖前备份普通版文件。一般设置和已有统计沿用普通版。");
            if(confirmSource == SharedConfigChoice.None) {
                if(UiTheme.SoftButton("storage_orig", "采用普通版", primary: true)) confirmSource = SharedConfigChoice.Original;
                ImGui.SameLine();
                if(UiTheme.SoftButton("storage_legacy", "采用旧 UI 版")) confirmSource = SharedConfigChoice.LegacyUI;
            } else {
                if(UiTheme.SoftButton("storage_confirm", confirmSource == SharedConfigChoice.Original ? "确认采用普通版" : "确认采用旧 UI 版", primary: true)) chosenSource = confirmSource;
                ImGui.SameLine();
                if(UiTheme.SoftButton("storage_back", "返回")) confirmSource = SharedConfigChoice.None;
            }
        } finally { ImGui.End(); }
    }

    public void Dispose() {
        if(disposed) return;
        disposed = true;
        Framework.Update -= OnStartupUpdate;
        Interface.ActivePluginsChanged -= PluginsChanged;
        Interface.UiBuilder.Draw -= DrawStartupNotice;
        StopRuntime();
        Settings.CodesApart = false;
    }

    // ---- saved by name: a settings file says "GrabbySlappy.Plugin+LeashSkinLook", "GrabbySlappy.Plugin+CardOwe",
    // and "GrabbySlappy.Plugin+RpKeptMix" of what's in it. Under any other name they'd be lost.

    /// <summary>One skin's look: the metal (colour, roughness, how metal, how bright its shine, a little glow), the leather.</summary>
    public sealed class LeashSkinLook {
        public Vector3 Metal;
        public float MetalRough, Metalness = 1, Shine = 1, Glow;
        public Vector3 Leather;
        public float LeatherRough = 0.65f;
        public Vector3 LeatherGlow;
        [Newtonsoft.Json.JsonIgnore, System.Text.Json.Serialization.JsonIgnore] public float[]? LeatherRow, MetalRow, PlasticRow, LiningRow;

        public LeashSkinLook Copy() => (LeashSkinLook)MemberwiseClone();
    }

    /// <summary>What's still to be paid after a card table: saved by this name too.</summary>
    public sealed class CardOwe { public string Who = string.Empty, Uid = string.Empty, Name = string.Empty, Table = string.Empty; public long Much, GilThen; public bool Mine, Sent, Apart, Theirs; public DateTime When; }

    /// <summary>What someone's mixed and kept: a name, how it looks, how strong.</summary>
    public sealed class RpKeptMix { public string Name = string.Empty; public Vector3 Colour; public float Strength, Wakes; }
}
