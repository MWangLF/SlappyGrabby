using System.Runtime.CompilerServices;
using Dalamud.Game.Command;
using GrabbySlappy;
using static Dalamud.Plugin.PluginListInvalidationKind;

internal static class Program {
    private const string Original = "GrabbySlappy";
    private const string MainJson = """{"Version":35,"AutoPair":true}""";
    private const string Legacy = """{"Version":35,"AutoPair":false}""";
    private static TestHost Host => Plugin.Interface;
    private static CommandManager Manager => Host.Manager;
    private static (int Reads, int Writes) IO => (SharedConfigStore.Reads, SharedConfigStore.Writes);
    private static string MainPath => Path.Combine(Host.ConfigFile.DirectoryName!, Original + ".json");

    private sealed class Failure(int line) : Exception {
        internal int Line => line;
    }
    private static void Check(bool condition, [CallerLineNumber] int line = 0) {
        if(!condition) throw new Failure(line);
    }
    private static void Denied(Action action, [CallerLineNumber] int line = 0) {
        try { action(); }
        catch(SharedConfigException) { return; }
        throw new Failure(line);
    }
    private static void CheckStorageClosed(Plugin plugin) {
        var before = IO;
        Denied(() => plugin.Storage.ReadSync<object>(1));
        Denied(() => plugin.Storage.WriteSync(1, new { Key = "fixture", Pairs = Array.Empty<object>() }));
        Denied(() => plugin.Storage.Save(new Settings()));
        Check(IO == before);
    }
    private static void OrdinaryFirst(bool commandOnly) {
        var other = new CommandInfo();
        if(commandOnly) Manager.Commands.Add("/grabby", other);
        else Host.InstalledPlugins.Add((Original, true));
        var before = IO;
        using var plugin = new Plugin();
        Host.Tick();
        Check(plugin.Blocked && plugin.Starts == 0 && plugin.Ticks == 0);
        Host.Render("关闭提示");
        Host.InstalledPlugins.Clear();
        Host.Notify(Original, Unloaded);
        Host.Tick();
        plugin.Dispose();
        Check(IO == before && plugin.Starts == 0 && plugin.Stops == 0);
        Check(Manager.Removed.Count == 0 && Manager.Commands.Count == (commandOnly ? 1 : 0));
        if(commandOnly) Check(ReferenceEquals(Manager.Commands["/grabby"], other));
    }
    private static void Conflict(bool chooseOriginal, bool interrupted = false) {
        File.WriteAllText(Host.ConfigFile.FullName, Legacy);
        var before = IO;
        using var plugin = new Plugin();
        var detected = IO;
        Check(detected.Reads > before.Reads && detected.Writes == before.Writes && plugin.Waiting);
        Host.Tick();
        Host.Render(chooseOriginal ? "采用旧 UI 版" : "采用普通版");
        Host.Tick();
        Host.Render("返回");
        Host.Tick();
        Host.Render(chooseOriginal ? "采用普通版" : "采用旧 UI 版");
        Host.Tick();
        Check(!plugin.Blocked && plugin.Waiting && plugin.Starts == 0 && plugin.Ticks == 0);
        Check(Manager.Commands.Count == 0 && IO == detected);
        CheckStorageClosed(plugin);
        Host.Render(chooseOriginal ? "确认采用普通版" : "确认采用旧 UI 版");
        Check(IO == detected && plugin.Starts == 0);
        if(interrupted) {
            Host.Notify(Original, Loaded);
            Host.Tick();
            Check(plugin.Blocked && plugin.Starts == 0 && IO == detected);
            return;
        }
        Host.Tick();
        Host.Tick();
        Check(!plugin.Waiting && !plugin.Blocked && plugin.Starts == 1 && plugin.Ticks == 2);
        Check(plugin.AutoPair == chooseOriginal && Manager.Commands.Count == 2);
        Check(IO.Reads > detected.Reads && IO.Writes > detected.Writes);
        Check(File.ReadAllText(Host.ConfigFile.FullName) == Legacy);
    }
    private static void ReverseLoad() {
        Host.InstalledPlugins.Add((Original, false));
        using var plugin = new Plugin();
        Host.Notify("Unrelated", Loaded);
        Host.Tick();
        Check(plugin.Starts == 1 && plugin.Ticks == 1 && Manager.Commands.Count == 2);
        var replacement = new CommandInfo();
        Manager.Commands["/slappy"] = replacement;
        Host.Notify(Original, Loaded); // Event can arrive before the installed list is refreshed.
        Check(plugin.Blocked);
        CheckStorageClosed(plugin);
        Host.Tick();
        Host.Notify(Original, Unloaded);
        Host.Tick();
        Check(plugin.Stops == 1 && plugin.Ticks == 1 && plugin.Starts == 1);
        Check(Host.Listeners == (1, 1, 1));
        plugin.Dispose();
        Check(Manager.Removed.SequenceEqual(["/grabby"]));
        Check(Manager.Commands.Count == 1 && ReferenceEquals(Manager.Commands["/slappy"], replacement));
    }
    private static void MissedEvent() {
        using var plugin = new Plugin();
        Host.InstalledPlugins.Add((Original, true));
        Host.Tick(); // First update is due immediately, no sleep or clock changes required.
        Check(plugin.Blocked && plugin.Stops == 1 && plugin.Ticks == 0);
        Check(Manager.Commands.Count == 0);
    }
    private static void DisposeRunning() {
        using var plugin = new Plugin();
        Check(Host.Listeners == (1, 1, 1));
        Host.Tick();
        Check(plugin.Ticks == 1 && !plugin.Blocked);
        plugin.Dispose();
        plugin.Dispose();
        Host.Notify(Original, Loaded);
        Host.Render();
        Host.Tick();
        Check(!plugin.Blocked && plugin.Stops == 1 && plugin.Ticks == 1);
        Check(Manager.Commands.Count == 0 && Manager.Removed.Count == 2);
    }
    private static void Corrupt(bool sidecar) {
        if(sidecar) {
            var dir = Directory.CreateDirectory(Path.Combine(Host.ConfigFile.DirectoryName!, Original, "sync"));
            File.WriteAllText(Path.Combine(dir.FullName, "1.json"), "{}");
        } else File.WriteAllText(MainPath, "{");
        var before = IO;
        using var plugin = new Plugin();
        var detected = IO;
        Check(detected.Reads > before.Reads && detected.Writes == before.Writes);
        Check(plugin.Blocked && !plugin.Waiting);
        Host.Render("关闭提示");
        Host.Tick();
        CheckStorageClosed(plugin);
        plugin.Dispose();
        Check(plugin.Starts == 0 && plugin.Ticks == 0 && Manager.Commands.Count == 0 && IO == detected);
    }

    private static void Run(Action test) {
        var root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N")));
        try {
            Plugin.Interface = new TestHost(root.FullName);
            File.WriteAllText(MainPath, MainJson);
            test();
            Check(Host.Listeners == (0, 0, 0));
        } finally { root.Delete(recursive: true); }
    }
    private static int Main() {
        (string Name, Action Test)[] cases = [
            ("ordinary loaded first", () => OrdinaryFirst(false)),
            ("command already owned", () => OrdinaryFirst(true)),
            ("conflict / ordinary", () => Conflict(true)),
            ("conflict / legacy UI", () => Conflict(false)),
            ("ordinary loads before confirmed choice is applied", () => Conflict(false, true)),
            ("reverse load / replaced command", ReverseLoad),
            ("missed load event", MissedEvent),
            ("listener cleanup / double dispose", DisposeRunning),
            ("corrupt main", () => Corrupt(false)),
            ("corrupt character file", () => Corrupt(true))
        ];
        var failures = 0;
        foreach(var (name, test) in cases) {
            try {
                Run(test);
                Console.WriteLine($"PASS {name}");
            } catch(Exception error) {
                failures++;
                // No exception messages, paths, UI text or configuration values in the report.
                var reason = error is Failure failure ? $"assertion at line {failure.Line}" : error.GetType().Name;
                Console.Error.WriteLine($"FAIL {name} ({reason})");
            }
        }
        Console.WriteLine($"{cases.Length - failures}/{cases.Length} passed");
        return failures == 0 ? 0 : 1;
    }
}
