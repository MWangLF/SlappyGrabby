using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Dalamud.Plugin {
    public interface IDalamudPlugin : IDisposable { }
    public interface IDalamudPluginInterface {
        T? Create<T>() where T : class;
        FileInfo ConfigFile { get; }
        string GetPluginConfigDirectory();
        IReadOnlyList<PluginInfo> InstalledPlugins { get; }
        UiBuilderStub UiBuilder { get; }
        event Action<IActivePluginsChangedEventArgs>? ActivePluginsChanged;
    }
    public sealed record PluginInfo(string InternalName, bool IsLoaded);
    public sealed class UiBuilderStub {
        public event Action? Draw;
        internal void RaiseDraw() => Draw?.Invoke();
        internal int DrawCount => Draw?.GetInvocationList().Length ?? 0;
    }
    public enum PluginListInvalidationKind { Loaded, Unloaded }
    public record IActivePluginsChangedEventArgs(PluginListInvalidationKind Kind, string[] AffectedInternalNames);
}

namespace Dalamud.Plugin.Services {
    public interface IFramework {
        event Action<IFramework>? Update;
    }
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
    [Flags]
    internal enum ImGuiWindowFlags { None = 0, AlwaysAutoResize = 1, NoDocking = 2 }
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
    internal sealed class Services { }

    internal static class Log {
        internal static void Error(Exception ex, string message) { }
    }

    internal static class SlashCommands {
        internal static readonly string[] CommandNames = ["/slappy", "/grabby"];
    }

    internal static class UiTheme {
        private sealed class Scope : IDisposable { public void Dispose() { } }
        internal static IDisposable PushWindow(bool dark) => new Scope();
        internal static void PinToMainViewport() { }
        internal static bool SoftButton(string id, string label, bool primary = false) => ImGui.Button(label);
    }

    internal sealed class TestHost(string root) : IDalamudPluginInterface, IFramework {
        public FileInfo ConfigFile { get; } = new(Path.Combine(root, "GrabbySlappyUI.json"));
        public string GetPluginConfigDirectory() => Path.Combine(ConfigFile.DirectoryName!, "GrabbySlappyUI");
        internal readonly List<(string InternalName, bool IsLoaded)> InstalledPlugins = [];
        IReadOnlyList<PluginInfo> IDalamudPluginInterface.InstalledPlugins =>
            InstalledPlugins.ConvertAll(p => new PluginInfo(p.InternalName, p.IsLoaded));
        internal readonly CommandManager Manager = new();
        public UiBuilderStub UiBuilder { get; } = new();
        private event Action<IActivePluginsChangedEventArgs>? activePluginsChanged;
        public event Action<IActivePluginsChangedEventArgs>? ActivePluginsChanged {
            add {
                if(value?.Target is Plugin p) Plugin.BindOwner(p);
                activePluginsChanged += value;
            }
            remove => activePluginsChanged -= value;
        }
        public event Action<IFramework>? Update;
        public T? Create<T>() where T : class => Activator.CreateInstance<T>();
        internal (int Plugins, int Draw, int Update) Listeners =>
            (activePluginsChanged?.GetInvocationList().Length ?? 0, UiBuilder.DrawCount,
             Update?.GetInvocationList().Length ?? 0);
        internal void Notify(string name, PluginListInvalidationKind kind) => activePluginsChanged?.Invoke(new(kind, [name]));
        internal void Tick() => Update?.Invoke(this);
        internal void Render(string? click = null) {
            ImGui.Click = click;
            UiBuilder.RaiseDraw();
            if(ImGui.Click != null) throw new InvalidOperationException();
        }
    }

    internal sealed class Settings {
        internal static bool CodesApart;
        public bool AutoPair { get; set; }
    }

    // Only the runtime boundary is simulated. Startup, ownership checks, notices and Dispose are linked.
    public sealed partial class Plugin {
        internal static TestHost Interface { get; set; } = null!;
        private static IFramework Framework => Interface;
        private static CommandManager Commands => Interface.Manager;

        private static Plugin? currentOwner;
        internal static void BindOwner(Plugin p) => currentOwner = p;
        private Settings mainConfig = new();
        internal int Starts, Stops, Ticks;
        internal bool Blocked => blocked != null;
        internal bool Waiting => pendingConflict != null;
        internal bool AutoPair => mainConfig.AutoPair;
        internal SharedConfigStore Storage => store;

        public Plugin() : this(Interface) { }

        private sealed class Runtime : IDisposable {
            private readonly Plugin owner;
            private readonly Func<bool> isBlocked;
            private readonly Action removeOwnedCommands;
            private bool disposed;

            internal Runtime(SharedConfigStore store, Settings loaded, Func<bool> isBlocked,
                Action<string, CommandInfo> registerCommand, Action removeOwnedCommands, Action blockStorage) {
                owner = currentOwner!;
                this.isBlocked = isBlocked;
                this.removeOwnedCommands = removeOwnedCommands;
                owner.mainConfig = loaded;
                owner.Starts++;
                foreach(var name in SlashCommands.CommandNames) registerCommand(name, new CommandInfo());
            }

            internal void OnPluginsChanged() { }
            internal void ResetCorruption() { }
            internal void OnFrameworkUpdate(IFramework _) { if(!isBlocked()) owner.Ticks++; }

            public void Dispose() {
                if(disposed) return;
                disposed = true;
                owner.Stops++;
                removeOwnedCommands();
            }
        }

        // Hook owner for Runtime construction before StartWithConfig runs.
        static Plugin() { }
    }
}
