extern alias normal;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using GrabbySlappy;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using N = normal::GrabbySlappy;
using STJ = System.Text.Json;

// Only JSON created under this test executable's fresh private directory is deserialized.
internal sealed class Program(string root, TypeNameHandling mode, TypeNameAssemblyFormatHandling format) {
    private const ulong Owner = 9007199254740993UL;
    private const string Other = "9007199254740994";
    private static readonly string[] Extras = ["PurpleTheme", "CorruptionClimax", "CorruptionBreed", "CorruptionArousal", "CorruptionExposure"];
    private static bool[] Flags(Settings s) => [s.PurpleTheme, s.CorruptionClimax, s.CorruptionBreed, s.CorruptionArousal, s.CorruptionExposure];
    private static void SetFlags(Settings s, bool[] flags) {
        (s.PurpleTheme, s.CorruptionClimax, s.CorruptionBreed, s.CorruptionArousal, s.CorruptionExposure) =
            (flags[0], flags[1], flags[2], flags[3], flags[4]);
    }
    private static readonly STJ.JsonSerializerOptions SyncJson = new() { IncludeFields = true };
    private readonly JsonSerializerSettings json = new() {
        TypeNameHandling = mode, TypeNameAssemblyFormatHandling = format, Formatting = Formatting.Indented
    };
    private string Common => Path.Combine(root, "GrabbySlappy.json");
    private string Legacy => Path.Combine(root, "GrabbySlappyUI.json");
    private string Side => Path.Combine(root, "GrabbySlappy", "sync", Owner + ".json");
    private string Extra => Path.Combine(root, "GrabbySlappyUI", "ui-settings.json");
    private string phase = "sample";

    private sealed class Failure(int line) : Exception { public int Line => line; }
    private static void Check(bool ok, [CallerLineNumber] int line = 0) {
        if(!ok) throw new Failure(line);
    }

    private static N.Settings Sample() {
        var s = new N.Settings {
            SyncOwner = Owner, SyncKey = Convert.ToBase64String(new byte[32]), IntroSeen = true,
            GposeWindowOpens = false, GposeAutoOpen = false, DpsAutoOpen = false,
            WindowZooms = { ["sample"] = 1.25f }, KeybindJobs = [2, 17],
            UndressAs = { [3] = new() { Item = 42, Dye1 = 5 } },
            CharacterSyncs = { [Other] = new() {
                Key = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray()),
                Pairs = [new() { Uid = "other", Note = "untouched", CarryOk = true }]
            } }
        };
        foreach(var id in new[] { "remove-ui", "remove-normal", "keep" }) {
            s.SyncPairs.Add(new() { Uid = id, Note = "样本-" + id, HandsOk = true, TouchOk = true, KissOk = true });
            s.AutoPairPrefs.Add(new() { Ident = id, Name = id, HandsOk = true, TouchOk = true, CarryOk = true });
            s.CodePins.Add(id, new() { Uid = id, Seen = new DateTime(2025, 6, 2, 4, 5, 6, DateTimeKind.Utc) });
        }
        int count = 0;
        foreach(var field in typeof(N.Settings).GetFields().Where(f => f.Name.StartsWith("Stat", StringComparison.Ordinal)))
            field.SetValue(s, ++count * 10);
        Check(count > 0 && s.StatCame > 0 && s.StatSlapsGiven > 0);
        return s;
    }

    // Compare every shared member, including all Stat* counters and all permission bits.
    private static void Same(object expected, object actual, [CallerLineNumber] int line = 0) {
        static JObject Shared(object obj) {
            var data = JObject.FromObject(obj);
            if(obj is Settings) foreach(var name in Extras) Check(data.Remove(name));
            return data;
        }
        Check(JToken.DeepEquals(Shared(expected), Shared(actual)), line);
    }

    private static N.CharacterSync Current(N.Settings s) => new() { Key = s.SyncKey, Pairs = s.SyncPairs };
    private N.CharacterSync NormalSide() => STJ.JsonSerializer.Deserialize<N.CharacterSync>(File.ReadAllText(Side), SyncJson)!;
    private void WriteSide(N.CharacterSync sync) {
        Directory.CreateDirectory(Path.GetDirectoryName(Side)!);
        File.WriteAllText(Side, STJ.JsonSerializer.Serialize(sync, SyncJson));
    }

    // Declaring the root as an interface makes Auto emit the real assembly-qualified Settings name.
    private void WriteNormal(N.Settings s, bool withSide) {
        File.WriteAllText(Common, JsonConvert.SerializeObject(s, typeof(N.IPluginConfiguration), json));
        if(withSide) WriteSide(Current(s));
    }

    private N.Settings ReadNormal() {
        var text = File.ReadAllText(Common);
        return json.TypeNameHandling is TypeNameHandling.None or TypeNameHandling.Arrays
            ? JsonConvert.DeserializeObject<N.Settings>(text, json)!
            : (N.Settings)JsonConvert.DeserializeObject<N.IPluginConfiguration>(text, json)!;
    }

    private void CheckExtension(Settings ui, bool[] expected, bool legacy = false) {
        var main = JObject.Parse(File.ReadAllText(Common));
        var expectedType = json.TypeNameAssemblyFormatHandling == TypeNameAssemblyFormatHandling.Full
            ? typeof(N.Settings).AssemblyQualifiedName : "GrabbySlappy.Settings, GrabbySlappy";
        Check(main.Properties().First().Name == "$type" && (string?)main["$type"] == expectedType);
        var side = JObject.Parse(File.ReadAllText(Side));
        Check(Extras.All(field => !main.ContainsKey(field) && !side.ContainsKey(field)));
        Check(File.Exists(Legacy) == legacy);
        var data = JObject.Parse(File.ReadAllText(Extra));
        foreach(var (name, value) in new[] { (nameof(Settings.CumOn), ui.CumOn), (nameof(Settings.PenisPermaSoft), ui.PenisPermaSoft) }) {
            Check(main[name]?.Type == JTokenType.Boolean && (bool)main[name]! == value);
            Check(!data.ContainsKey(name) && !side.ContainsKey(name));
        }
        for(int i = 0; i < Extras.Length; i++) {
            var token = data[Extras[i]];
            Check(token?.Type == JTokenType.Boolean && (bool)token == expected[i]);
        }
    }

    private void Defaults() {
        phase = "1287 defaults";
        Check(new N.Settings() is { CumOn: true, PenisPermaSoft: false });
        Check(new Settings() is { CumOn: true, PenisPermaSoft: false });
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Check(ui is { CumOn: true, PenisPermaSoft: false });
        store.Save(ui);
        Check(ReadNormal() is { CumOn: true, PenisPermaSoft: false });
    }

    private void MissingSettings(bool? cumOn, bool? permaSoft, bool legacy = false) {
        phase = "pre-1287 input";
        var expected = Sample();
        expected.CumOn = cumOn ?? true;
        expected.PenisPermaSoft = permaSoft ?? false;
        var input = JObject.Parse(JsonConvert.SerializeObject(expected, typeof(N.IPluginConfiguration), json));
        if(cumOn == null) Check(input.Remove(nameof(Settings.CumOn)));
        if(permaSoft == null) Check(input.Remove(nameof(Settings.PenisPermaSoft)));
        if(legacy) {
            input["$type"] = "GrabbySlappy.Settings, GrabbySlappyUI";
            input["PurpleTheme"] = false;
        }
        var text = input.ToString();
        File.WriteAllText(legacy ? Legacy : Common, text);
        if(!legacy) Same(expected, ReadNormal());

        phase = "migrate missing settings and save";
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Same(expected, ui);
        bool[] flags = [!legacy, false, false, false, false];
        Check(Flags(ui).SequenceEqual(flags));
        store.Save(ui);
        CheckExtension(ui, flags, legacy);
        Same(expected, ReadNormal());
        var reopened = new SharedConfigStore(root).Load<Settings>();
        Same(expected, reopened);
        Check(Flags(reopened).SequenceEqual(flags));
        if(legacy) Check(File.ReadAllText(Legacy) == text);
    }

    private void RoundTrip(bool withSide, bool nested = false, bool[]? combination = null, bool cumOn = true, bool permaSoft = false) {
        var original = Sample();
        (original.CumOn, original.PenisPermaSoft) = (cumOn, permaSoft);
        WriteNormal(original, withSide);
        var input = JObject.Parse(File.ReadAllText(Common));
        if(nested) {
            // Use Json.NET's own object metadata on each element of the ordinary lists.
            var typed = JsonSerializer.Create(new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Objects });
            input["SyncPairs"] = JArray.FromObject(original.SyncPairs, typed);
            input["AutoPairPrefs"] = JArray.FromObject(original.AutoPairPrefs, typed);
            Check(input["SyncPairs"]![0]!["$type"] != null);
            File.WriteAllText(Common, input.ToString());
        }
        if(json.TypeNameHandling == TypeNameHandling.Auto) {
            var stamp = (string?)input["$type"];
            Check(stamp != null && stamp.StartsWith("GrabbySlappy.Settings, GrabbySlappy", StringComparison.Ordinal));
            Check(stamp!.Contains("Version=") == (json.TypeNameAssemblyFormatHandling == TypeNameAssemblyFormatHandling.Full));
        }
        if(json.TypeNameHandling is TypeNameHandling.Objects or TypeNameHandling.All)
            Check(input["CharacterSyncs"]!["$type"] != null);
        if(json.TypeNameHandling is TypeNameHandling.Arrays or TypeNameHandling.All)
            Check(input["SyncPairs"]!["$values"] is JArray);
        phase = "ordinary control";
        Same(original, ReadNormal());
        if(withSide) Same(Current(original), NormalSide());

        var store = new SharedConfigStore(root);
        var ui = FirstLoad(store);
        Same(original, ui);
        bool[] defaults = [true, false, false, false, false];
        Check(Flags(new Settings()).SequenceEqual(defaults) && Flags(ui).SequenceEqual(defaults));
        if(withSide) Same(Current(original), store.ReadSync<CharacterSync>(Owner)!);
        else Check(store.ReadSync<CharacterSync>(Owner) == null);

        phase = "UI delete and save";
        ui.SyncPairs.RemoveAt(0);
        ui.AutoPairPrefs.RemoveAt(0);
        Check(ui.CodePins.Remove("remove-ui"));
        ui.SyncPairs[1].HandsOk = ui.SyncPairs[1].TouchOk = false;
        ui.SyncPairs[1].Paused = true;
        ui.AutoPairPrefs[1].HandsOk = ui.AutoPairPrefs[1].TouchOk = false;
        ui.AutoPairPrefs[1].Paused = true;
        ui.StatCame += 3;
        ui.DefTouchOk = false;
        ui.AutoDenyHands = true;
        ui.Enabled = false;
        bool[] flags = combination ?? [false, !nested, withSide || nested, !withSide, !withSide && !nested];
        SetFlags(ui, flags);
        (ui.CumOn, ui.PenisPermaSoft) = (!cumOn, !permaSoft);
        store.Save(ui);
        CheckExtension(ui, flags);
        var extension = JObject.Parse(File.ReadAllText(Extra));
        extension["FutureOption"] = new JObject { ["Enabled"] = true };
        File.WriteAllText(Extra, extension.ToString());
        var savedExtra = File.ReadAllBytes(Extra);

        phase = "ordinary reload";
        var ordinary = ReadNormal();
        Same(ui, ordinary);
        Check((ordinary.CumOn, ordinary.PenisPermaSoft) == (!cumOn, !permaSoft));
        Same(Current(ordinary), NormalSide());
        Check(ordinary.SyncPairs.Count == 2 && ordinary.SyncPairs[1] is { Uid: "keep", HandsOk: false, TouchOk: false, Paused: true });
        Check(ordinary.StatCame == original.StatCame + 3 && ordinary.CodePins.Count == 2 && !ordinary.CodePins.ContainsKey("remove-ui"));
        Check(ordinary.AutoPairPrefs.Count == 2 && ordinary.AutoPairPrefs[1] is { Ident: "keep", HandsOk: false, TouchOk: false, Paused: true });
        Same(original.CharacterSyncs[Other], ordinary.CharacterSyncs[Other]);

        phase = "ordinary delete and save";
        ordinary.SyncPairs.RemoveAt(0);
        ordinary.AutoPairPrefs.RemoveAt(0);
        Check(ordinary.CodePins.Remove("remove-normal"));
        ordinary.SyncPairs.Single().KissOk = false;
        ordinary.AutoPairPrefs.Single().CarryOk = false;
        ordinary.StatSlapsGiven += 7;
        ordinary.ChatMuted = true;
        (ordinary.CumOn, ordinary.PenisPermaSoft) = (cumOn, permaSoft);
        WriteNormal(ordinary, true);
        Check(savedExtra.SequenceEqual(File.ReadAllBytes(Extra)));
        phase = "second UI load";
        var reopened = new SharedConfigStore(root);
        var loaded = reopened.Load<Settings>();
        Same(ordinary, loaded);
        Check((loaded.CumOn, loaded.PenisPermaSoft) == (cumOn, permaSoft));
        Same(Current(ordinary), reopened.ReadSync<CharacterSync>(Owner)!);
        Check(loaded.SyncKey == original.SyncKey && loaded.SyncPairs.Single() is { Uid: "keep", KissOk: false, TouchOk: false });
        Check(loaded.AutoPairPrefs.Single() is { Ident: "keep", CarryOk: false, TouchOk: false } && loaded.CodePins.Single().Key == "keep");
        Check(loaded.StatSlapsGiven == original.StatSlapsGiven + 7 && loaded.StatCame == original.StatCame + 3);
        Check(flags.SequenceEqual(Flags(loaded)));
        if(combination != null) {
            phase = "conflicting flags in ordinary config";
            var main = JObject.Parse(File.ReadAllText(Common));
            for(int i = 0; i < Extras.Length; i++) {
                Check(!main.ContainsKey(Extras[i]));
                main[Extras[i]] = !flags[i];
            }
            File.WriteAllText(Common, main.ToString());
            reopened = new SharedConfigStore(root);
            loaded = reopened.Load<Settings>();
            Check(flags.SequenceEqual(Flags(loaded)));
            Same(ordinary, loaded);
        }

        phase = "clear all and reopen";
        loaded.SyncPairs.Clear();
        loaded.CodePins.Clear();
        loaded.AutoPairPrefs.Clear();
        var inverted = flags.Select(v => !v).ToArray();
        SetFlags(loaded, inverted);
        reopened.Save(loaded);
        CheckExtension(loaded, inverted);
        Check(JToken.DeepEquals(extension["FutureOption"], JObject.Parse(File.ReadAllText(Extra))["FutureOption"]));
        Same(loaded, ReadNormal());
        Check(NormalSide().Pairs.Count == 0);
        var final = new SharedConfigStore(root).Load<Settings>();
        Check(JToken.DeepEquals(JObject.FromObject(loaded), JObject.FromObject(final)));
    }

    private Settings FirstLoad(SharedConfigStore store) {
        phase = "first UI load";
        var before = File.ReadAllBytes(Common);
        var side = File.Exists(Side) ? File.ReadAllBytes(Side) : null;
        try { return store.Load<Settings>(); }
        catch(SharedConfigException) {
            phase = "rejected input integrity";
            Check(before.SequenceEqual(File.ReadAllBytes(Common)) && !File.Exists(Extra));
            Check(side == null ? !File.Exists(Side) : side.SequenceEqual(File.ReadAllBytes(Side)));
            phase = "first UI load (input unchanged)";
            throw;
        }
    }

    // Isolate a single container's metadata from the rest of the Objects/Arrays profile.
    private void Container(string field, TypeNameHandling handling) {
        var original = Sample();
        WriteNormal(original, false);
        var input = JObject.Parse(File.ReadAllText(Common));
        var typed = JObject.FromObject(original, JsonSerializer.Create(new JsonSerializerSettings { TypeNameHandling = handling }));
        if(handling == TypeNameHandling.Objects) {
            ((JObject)input[field]!).AddFirst(new JProperty("$type", typed[field]!["$type"]!));
        } else {
            Check(typed[field]!["$values"] is JArray);
            input[field] = typed[field];
        }
        File.WriteAllText(Common, input.ToString());
        phase = "ordinary control";
        Same(original, ReadNormal());
        var store = new SharedConfigStore(root);
        var ui = FirstLoad(store);
        phase = "container round trip";
        Same(original, ui);
        store.Save(ui);
        Same(original, ReadNormal());
    }

    private void SidePriority() {
        var s = Sample();
        WriteNormal(s, false);
        s.SyncPairs.RemoveAt(0);
        s.SyncPairs[0].HandsOk = false;
        WriteSide(Current(s));
        phase = "side overrides stale main";
        var store = new SharedConfigStore(root);
        Same(s, store.Load<Settings>());
        var side = store.ReadSync<CharacterSync>(Owner)!;
        side.Pairs.Clear();
        store.WriteSync(Owner, side);
        Check(NormalSide().Pairs.Count == 0 && ReadNormal().SyncPairs.Count == 3);
        phase = "reopen after side delete";
        var next = new SharedConfigStore(root);
        var ui = next.Load<Settings>();
        Check(ui.SyncKey == s.SyncKey && ui.SyncPairs.Count == 0);
        next.Save(ui);
        Check(ReadNormal().SyncPairs.Count == 0 && NormalSide().Pairs.Count == 0);
    }

    private void CharacterAndPose() {
        var sample = Sample();
        WriteNormal(sample, true);
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        var fixture = new SaveFixture(ui);
        phase = "GPose temp fields and live permissions";
        fixture.Enter();
        ui.HeartScale += 1;
        ui.DpsSpeed += 1;
        ui.SyncPairs[0].HandsOk = false;
        ui.CorruptionArousal = ui.CorruptionExposure = true;
        store.Save(fixture.Saving());
        var normal = ReadNormal();
        Check(normal.HeartScale == sample.HeartScale && normal.DpsSpeed == sample.DpsSpeed);
        Check(!normal.SyncPairs[0].HandsOk && !NormalSide().Pairs[0].HandsOk);
        Check(ui.HeartScale != normal.HeartScale && ui.DpsSpeed != normal.DpsSpeed);
        phase = "actual character switch";
        var id = ulong.Parse(Other);
        fixture.Switch(id, store.ReadSync<CharacterSync>(id));
        Check(ui.SyncKey == sample.CharacterSyncs[Other].Key && ui.SyncPairs.Single().CarryOk);
        ui.SyncPairs.Single().CarryOk = false;
        store.Save(fixture.Saving());
        fixture.Switch(Owner, store.ReadSync<CharacterSync>(Owner));
        store.Save(fixture.Saving());
        var next = new SharedConfigStore(root).Load<Settings>();
        Check(next.SyncKey == sample.SyncKey && next.SyncOwner == Owner && !next.SyncPairs[0].HandsOk);
        Check(!next.CharacterSyncs[Other].Pairs.Single().CarryOk && next.CorruptionArousal && next.CorruptionExposure && !next.CorruptionBreed);
        Same(next, ReadNormal());
    }

    private static int Main() {
        int total = 0, failed = 0;
        void Run(string name, TypeNameHandling mode, Action<Program> test, TypeNameAssemblyFormatHandling format = TypeNameAssemblyFormatHandling.Simple) {
            var path = Path.Combine(AppContext.BaseDirectory, (++total).ToString());
            Directory.CreateDirectory(path);
            var scenario = new Program(path, mode, format);
            try {
                test(scenario);
                Console.WriteLine($"PASS {name}");
            } catch(Exception e) {
                // Never expose serialized values, exception text, paths or stack traces.
                failed++;
                Console.WriteLine($"FAIL {name} / {scenario.phase} / {e.GetType().Name} {(e as Failure)?.Line}");
            }
        }
        Console.WriteLine($"Newtonsoft.Json {typeof(JsonConvert).Assembly.GetName().Version}");
        Run("None", TypeNameHandling.None, p => p.RoundTrip(false));
        Run("Auto simple + side", TypeNameHandling.Auto, p => p.RoundTrip(true));
        Run("Auto full", TypeNameHandling.Auto, p => p.RoundTrip(false), TypeNameAssemblyFormatHandling.Full);
        Run("Auto + typed pairs", TypeNameHandling.Auto, p => p.RoundTrip(false, true));
        Run("Side priority", TypeNameHandling.Auto, p => p.SidePriority());
        Run("Character switch and GPose", TypeNameHandling.Auto, p => p.CharacterAndPose());
        Console.WriteLine($"Core: {total - failed}/{total} passed");
        var core = total;
        var coreFailures = failed;
        foreach(var mode in new[] { TypeNameHandling.Objects, TypeNameHandling.Arrays, TypeNameHandling.All })
            Run(mode.ToString(), mode, p => p.RoundTrip(true));
        foreach(var field in new[] { "CharacterSyncs", "CodePins", "WindowZooms" })
            Run(field + " $type", TypeNameHandling.Auto, p => p.Container(field, TypeNameHandling.Objects));
        foreach(var field in new[] { "SyncPairs", "AutoPairPrefs", "KeybindJobs" })
            Run(field + " $values", TypeNameHandling.Auto, p => p.Container(field, TypeNameHandling.Arrays));
        Console.WriteLine($"Container metadata: {total - core - (failed - coreFailures)}/{total - core} passed");
        for(int mask = 0; mask < (1 << Extras.Length); mask++) {
            var flags = Enumerable.Range(0, Extras.Length).Select(i => (mask & (1 << i)) != 0).ToArray();
            Run($"UI flags {mask:D2}", TypeNameHandling.Auto, p => p.RoundTrip(true, combination: flags));
        }
        Run("1287 defaults", TypeNameHandling.Auto, p => p.Defaults());
        Run("Old ordinary without both settings", TypeNameHandling.Auto, p => p.MissingSettings(null, null));
        Run("Old UI without both settings", TypeNameHandling.Auto, p => p.MissingSettings(null, null, legacy: true));
        Run("Missing CumOn only", TypeNameHandling.Auto, p => p.MissingSettings(null, true));
        Run("Missing PenisPermaSoft only", TypeNameHandling.Auto, p => p.MissingSettings(false, null));
        foreach(bool cumOn in new[] { false, true })
            foreach(bool permaSoft in new[] { false, true })
                Run($"1287 CumOn={cumOn}, PenisPermaSoft={permaSoft}", TypeNameHandling.Auto,
                    p => p.RoundTrip(false, cumOn: cumOn, permaSoft: permaSoft));
        Console.WriteLine($"Total: {total - failed}/{total} passed");
        return failed == 0 ? 0 : 1;
    }
}
