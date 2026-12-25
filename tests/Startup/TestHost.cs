using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;

namespace Dalamud.Plugin {
    internal enum PluginListInvalidationKind { Loaded, Unloaded }
    internal record IActivePluginsChangedEventArgs(PluginListInvalidationKind Kind, string[] AffectedInternalNames);
}

namespace Dalamud.Game.Command {
    internal sealed class CommandInfo;
    internal sealed class CommandManager {
        internal readonly Dictionary<string, CommandInfo> Commands = new();
        internal readonly List<string> Removed = [];
        internal bool AddHandler(string name, CommandInfo info) => Commands.TryAdd(name, info);
        internal void RemoveHandler(string name) {
            Removed.Add(name);
            Commands.Remove(name);
        }
    }
}

namespace Dalamud.Bindings.ImGui {
    internal enum ImGuiCond { Always }
    internal enum ImGuiWindowFlags { AlwaysAutoResize }
    internal static class ImGui {
        internal static string? Click;
        internal static float GetFontSize() => 1;
        internal static void SetNextWindowSize(Vector2 size, ImGuiCond cond) { }
        internal static bool Begin(string title, ImGuiWindowFlags flags) => true;
        internal static void End() { }
        internal static void TextWrapped(string text) { }
        internal static void SameLine() { }
        internal static bool Button(string label) {
            if(Click != label) return false;
            Click = null;
            return true;
        }
    }
}

namespace GrabbySlappy {
    internal sealed class TestHost(string root) {
        internal FileInfo ConfigFile { get; } = new(Path.Combine(root, "GrabbySlappyUI.json"));
        internal string GetPluginConfigDirectory() => Path.Combine(ConfigFile.DirectoryName!, "GrabbySlappyUI");
        internal readonly List<(string InternalName, bool IsLoaded)> InstalledPlugins = [];
        internal readonly CommandManager Manager = new();
        internal TestHost UiBuilder => this;
        internal event Action<IActivePluginsChangedEventArgs>? ActivePluginsChanged;
        internal event Action? Draw, Update;
        internal (int Plugins, int Draw, int Update) Listeners =>
            (ActivePluginsChanged?.GetInvocationList().Length ?? 0, Draw?.GetInvocationList().Length ?? 0,
             Update?.GetInvocationList().Length ?? 0);
        internal void Notify(string name, PluginListInvalidationKind kind) => ActivePluginsChanged?.Invoke(new(kind, [name]));
        internal void Tick() => Update?.Invoke();
        internal void Render(string? click = null) {
            ImGui.Click = click;
            Draw?.Invoke();
            if(ImGui.Click != null) throw new InvalidOperationException();
        }
    }

    internal sealed class Settings {
        internal static bool CodesApart;
        public bool AutoPair { get; set; }
    }

    // Only the runtime boundary is simulated. Startup, ownership checks, notices and Dispose are linked.
    public sealed partial class Plugin : IDisposable {
        internal static TestHost Interface { get; set; } = null!;
        private static TestHost Framework => Interface;
        private static CommandManager Commands => Interface.Manager;
        private static readonly string[] CommandNames = ["/slappy", "/grabby"];
        private Settings mainConfig = null!;
        private sealed class Bridge { internal void ForgetAbsence() { } }
        private readonly Bridge? corruption = null;
        private void ResetCorruption() { }

        internal int Starts, Stops, Ticks;
        internal bool Blocked => blocked != null;
        internal bool Waiting => pendingConflict != null;
        internal bool AutoPair => mainConfig.AutoPair;
        internal SharedConfigStore Storage => store;

        private void InitializeRuntime() {
            Starts++;
            if(migrationDirty) {
                store.Save(mainConfig);
                migrationDirty = false;
            }
            RequireExclusive();
            runtimeStarted = true;
            foreach(var name in CommandNames) RegisterCommand(name, new CommandInfo());
        }
        private void StopRuntime() {
            if(!runtimeStarted) return;
            runtimeStarted = false;
            Stops++;
            RemoveOwnedCommands();
        }
        private void OnFrameworkUpdate() {
            if(RuntimeReady()) Ticks++;
        }
    }
}
