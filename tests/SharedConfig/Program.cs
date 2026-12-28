using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using GrabbySlappy;
using Newtonsoft.Json.Linq;

// No plugin, SDK, deployed configuration or external test framework is required.
internal static class Program {
    private sealed class Model {
        public int Version { get; set; } = 35;
        public bool Enabled = true, PurpleTheme = true;
        // Deliberately permissive to verify the store forces missing authorizations off.
        public bool CorruptionClimax = true, CorruptionBreed = true, CorruptionArousal = true, CorruptionExposure = true;
        public int StatCame = 0;
        public string SyncServer = "";
        public bool DefHandsOk = false, AutoDenyHands = false;
        public bool AutoPrefsHaveCodes = false;
        public int PairEmotes = 1;
        public int AnimSync = 1;
        public ulong SyncOwner = 0;
        public string SyncKey = "";
        public List<Pair> SyncPairs = new();
        public Dictionary<string, Sync> CharacterSyncs = new();
        public Dictionary<string, Look> Looks = new();
        public List<Look> Poses = new();
        public List<Preference> AutoPairPrefs = new();
    }
    private sealed class Sync {
        public string Key = "";
        public List<Pair> Pairs = new();
    }
    private sealed class Pair {
        public string Uid = "";
        public bool HandsOk = false;
        public int? PairEmotes;
        public int? AnimSync;
    }
    private sealed class Preference {
        public string Ident = "";
        public string Uid = "";
        public bool Paused = false;
        public int? PairEmotes;
        public int? AnimSync;
    }
    private sealed class Look { public int Level = 0; }

    private static string root = null!;
    private static string Common => Path.Combine(root, "GrabbySlappy.json");
    private static string Legacy => Path.Combine(root, "GrabbySlappyUI.json");
    private static string Extra => Path.Combine(root, "GrabbySlappyUI", "ui-settings.json");
    private static string Side(ulong id, bool old = false) => Path.Combine(root, old ? "GrabbySlappyUI" : "GrabbySlappy", "sync", id + ".json");
    private static void Write(string path, JObject value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value.ToString());
    }
    private static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
    private static string Secret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static JObject Peer(bool allow = false) => new() { ["Uid"] = Guid.NewGuid().ToString("N"), ["HandsOk"] = allow };
    private static JObject Data() => new() { ["Key"] = Secret(), ["Pairs"] = new JArray(Peer()) };
    private static JObject MainData(ulong owner, JObject sync) => new() {
        ["$type"] = "GrabbySlappy.Settings, GrabbySlappy", ["Version"] = 35, ["SyncOwner"] = owner,
        ["SyncKey"] = sync["Key"], ["SyncPairs"] = sync["Pairs"], ["CharacterSyncs"] = new JObject()
    };

    private static void Assert(bool condition, [CallerLineNumber] int line = 0) {
        if(!condition) throw new Failure(line);
    }
    private sealed class Failure(int line) : Exception { public int Line => line; }
    private static T Throws<T>(Action action, [CallerLineNumber] int line = 0) where T : Exception {
        try { action(); } catch(T ex) { return ex; }
        throw new Failure(line);
    }

    private static readonly string[] LinkFields = [nameof(Model.CorruptionClimax), nameof(Model.CorruptionBreed),
        nameof(Model.CorruptionArousal), nameof(Model.CorruptionExposure)];

    private static void PreviousUiSettings() {
        var main = MainData(12, Data());
        foreach(var field in LinkFields) main[field] = true;
        Write(Common, main);
        Write(Extra, new JObject { ["PurpleTheme"] = false, ["CorruptionClimax"] = false,
            ["CorruptionBreed"] = true, ["CorruptionArousal"] = false });
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        Assert(!model.PurpleTheme && !model.CorruptionClimax && model.CorruptionBreed && !model.CorruptionArousal && !model.CorruptionExposure);
        store.Save(model);
        Assert((bool?)Read(Extra)["CorruptionExposure"] == false);
        var saved = Read(Common);
        Assert(!LinkFields.Any(saved.ContainsKey));
    }

    private static void RoundTrip() {
        var main = MainData(11, Data());
        main["StatCame"] = 5;
        main["PurpleTheme"] = true;
        Write(Common, main);
        var store = new SharedConfigStore(root);
        var value = store.Load<Model>();
        Assert(value.StatCame == 5 && value.PurpleTheme);
        value.StatCame++;
        Assert(!value.CorruptionClimax && !value.CorruptionBreed && !value.CorruptionArousal && !value.CorruptionExposure);
        value.PurpleTheme = false;
        value.CorruptionClimax = value.CorruptionBreed = value.CorruptionArousal = value.CorruptionExposure = true;
        store.Save(value);
        var ordinary = Read(Common);
        Assert((string?)ordinary.Properties().First().Value == "GrabbySlappy.Settings, GrabbySlappy");
        Assert((int?)ordinary["StatCame"] == 6 && !ordinary.ContainsKey("PurpleTheme"));
        Assert((bool?)Read(Extra)["PurpleTheme"] == false && (string?)Read(Side(11))["Key"] == value.SyncKey);
        var extra = Read(Extra);
        var sync = Read(Side(11));
        foreach(var field in LinkFields)
            Assert(!ordinary.ContainsKey(field) && !sync.ContainsKey(field) && (bool?)extra[field] == true);
        ordinary["StatCame"] = 12;
        ordinary["Enabled"] = false;
        ordinary.Remove("PurpleTheme");
        Write(Common, ordinary);
        var extension = Read(Extra);
        extension["Future"] = new JObject { ["Keep"] = true };
        Write(Extra, extension);
        var again = new SharedConfigStore(root);
        var loaded = again.Load<Model>();
        Assert(!loaded.PurpleTheme && loaded.CorruptionBreed && loaded.CorruptionArousal && loaded.CorruptionClimax && loaded.CorruptionExposure);
        Assert(!loaded.Enabled && loaded.StatCame == 12 && loaded.SyncKey == value.SyncKey);
        loaded.PurpleTheme = true;
        again.Save(loaded);
        Assert((bool?)Read(Extra)["Future"]!["Keep"] == true);
        Assert(!File.Exists(Legacy));
    }

    private static void Fresh() {
        var store = new SharedConfigStore(root);
        var settings = store.Load<Model>();
        Assert(store.ReadSync<Sync>(7) == null && settings.SyncKey.Length == 0);
        Assert(!settings.CorruptionClimax && !settings.CorruptionBreed && !settings.CorruptionArousal && !settings.CorruptionExposure);
        settings.SyncOwner = ulong.MaxValue;
        settings.SyncKey = Secret();
        store.Save(settings);
        Assert(new SharedConfigStore(root).Load<Model>().SyncOwner == ulong.MaxValue);
        Assert(File.Exists(Side(ulong.MaxValue)) && File.Exists(Extra));
    }

    private static void Switch() {
        var first = Data();
        var second = Data();
        first["Pairs"]![0]!["Future"] = 17;
        second["Pairs"]![0]!["Future"] = 23;
        second["Unknown"] = 51;
        var source = MainData(11, first);
        source["CharacterSyncs"]!["22"] = second;
        Write(Common, source);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        void Select(ulong id) {
            var other = model.CharacterSyncs[id.ToString()];
            model.CharacterSyncs.Remove(id.ToString());
            model.CharacterSyncs.Add(model.SyncOwner.ToString(), new Sync { Key = model.SyncKey, Pairs = model.SyncPairs });
            model.SyncOwner = id;
            model.SyncKey = other.Key;
            model.SyncPairs = other.Pairs;
            store.Save(model);
        }
        Select(22);
        Assert((int?)Read(Common)["SyncPairs"]![0]!["Future"] == 23);
        Assert((int?)Read(Common)["CharacterSyncs"]!["11"]!["Pairs"]![0]!["Future"] == 17);
        Assert((int?)Read(Side(22))["Unknown"] == 51);
        Select(11);
        Assert((int?)Read(Common)["SyncPairs"]![0]!["Future"] == 17);
        Assert((int?)Read(Common)["CharacterSyncs"]!["22"]!["Unknown"] == 51);
        var own = store.ReadSync<Sync>(11)!;
        own.Pairs.Clear();
        store.WriteSync(11, own);
        Assert(new SharedConfigStore(root).Load<Model>().SyncPairs.Count == 0);
    }

    private static void OldOnly() {
        var active = Data();
        var kept = Data();
        var fileOnly = Data();
        var source = MainData(13, active);
        source["$type"] = "GrabbySlappy.Settings, GrabbySlappyUI";
        source["StatCame"] = 21;
        source["PurpleTheme"] = false;
        source["CharacterSyncs"]!["14"] = kept;
        Write(Legacy, source);
        Write(Side(15, true), fileOnly);
        var original = File.ReadAllBytes(Legacy);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        Assert(model.SyncOwner == 13 && model.SyncKey == (string?)active["Key"] && model.StatCame == 21 && !model.PurpleTheme);
        Assert(model.CharacterSyncs.Count == 2 && model.CharacterSyncs["14"].Key == (string?)kept["Key"]);
        Assert(store.ReadSync<Sync>(15)!.Key == (string?)fileOnly["Key"] && store.ReadSync<Sync>(13)!.Pairs.Count == 1);
        Assert((string?)Read(Common)["$type"] == "GrabbySlappy.Settings, GrabbySlappy");
        Assert(original.SequenceEqual(File.ReadAllBytes(Legacy)) && JToken.DeepEquals(fileOnly, Read(Side(15, true))));
        model.SyncPairs.Clear();
        store.Save(model);
        Assert(new SharedConfigStore(root).Load<Model>().SyncPairs.Count == 0);
    }

    private static void TwoSources(SharedConfigChoice choice, bool permissionsOnly) {
        var baseline = Data();
        var incoming = permissionsOnly ? (JObject)baseline.DeepClone() : Data();
        incoming["Pairs"]![0]!["HandsOk"] = true;
        var original = MainData(41, baseline);
        var legacy = MainData(42, Data());
        original["CharacterSyncs"]!["43"] = Data();
        legacy["CharacterSyncs"]!["41"] = incoming;
        legacy["StatCame"] = 15;
        original["Enabled"] = false;
        Write(Common, original);
        Write(Side(41), baseline);
        Write(Legacy, legacy);
        Write(Side(44, true), Data());
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.CharacterCount == 1 && !conflict.GlobalConflict);
        Assert(JToken.DeepEquals(original, Read(Common)) && !File.Exists(Extra) && !File.Exists(Side(44)));
        Throws<SharedConfigException>(() => store.Save(new Model()));
        var selected = store.Load<Model>(choice);
        var fromUi = choice == SharedConfigChoice.LegacyUI;
        Assert(selected.SyncKey == (string?)(fromUi ? incoming : baseline)["Key"] && !selected.Enabled);
        Assert(selected.SyncPairs.Single().HandsOk == fromUi && selected.StatCame == 15);
        Assert(selected.CharacterSyncs.Count == 3 && selected.CharacterSyncs["42"].Pairs.Count == 1);
        Assert(store.ReadSync<Sync>(41)!.Key == selected.SyncKey && File.Exists(Side(44)));
        Assert(JToken.DeepEquals(legacy, Read(Legacy)));
        Assert(JToken.DeepEquals(original, Read(Directory.GetFiles(root, "GrabbySlappy.json*.bak").Single())));
        if(fromUi) Assert(JToken.DeepEquals(baseline, Read(Directory.GetFiles(Path.GetDirectoryName(Side(41))!, "41.json*.bak").Single())));
        selected.SyncPairs.Clear();
        store.Save(selected);
        var next = new SharedConfigStore(root).Load<Model>();
        Assert(next.SyncKey == selected.SyncKey && next.SyncPairs.Count == 0 && next.CharacterSyncs.Count == 3);
    }

    private static void UnknownFields() {
        var sync = Data();
        sync["Other"] = 12;
        sync["Pairs"]![0]!["Future"] = 1;
        ((JArray)sync["Pairs"]!).Add(Peer());
        sync["Pairs"]![1]!["Future"] = 2;
        var original = MainData(37, sync);
        original["Opaque"] = "2025-01-05T10:33:22.655+07:00";
        original["Looks"] = new JObject { ["a"] = new JObject { ["Future"] = 9 }, ["b"] = new JObject() };
        original["Poses"] = new JArray(new JObject { ["Future"] = 10 });
        Write(Common, original);
        Write(Side(37), sync);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        model.Looks.Remove("b");
        model.Looks["a"].Level++;
        model.Poses[0].Level++;
        model.SyncPairs.RemoveAt(0);
        model.SyncPairs[0].HandsOk = true;
        store.Save(model);
        var saved = Read(Common);
        Assert(saved["Looks"]!["b"] == null && (int?)saved["Looks"]!["a"]!["Future"] == 9);
        Assert((int?)saved["Poses"]![0]!["Future"] == 10 && (int?)saved["Poses"]![0]!["Level"] == 1);
        Assert(File.ReadAllText(Common).Contains("2025-01-05T10:33:22.655+07:00"));
        Assert(saved["SyncPairs"]!.Count() == 1 && (int?)saved["SyncPairs"]![0]!["Future"] == 2);
        Assert((bool?)Read(Side(37))["Pairs"]![0]!["HandsOk"] == true && (int?)Read(Side(37))["Other"] == 12);
        model.SyncPairs.Clear();
        store.Save(model);
        Assert(!Read(Common)["SyncPairs"]!.Any() && !Read(Side(37))["Pairs"]!.Any());
    }

    private static void Corrupt(string path, string broken) {
        Write(Common, MainData(4, Data()));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, broken);
        var original = File.ReadAllBytes(Common);
        var store = new SharedConfigStore(root);
        var ex = Throws<SharedConfigException>(() => store.Load<Model>());
        Assert(ex.InnerException == null && !ex.Message.Contains(broken));
        Throws<SharedConfigException>(() => store.Save(new Model()));
        Throws<SharedConfigException>(() => store.ReadSync<Sync>(4));
        Assert(File.ReadAllText(path) == broken && original.SequenceEqual(File.ReadAllBytes(Common)));
    }

    private static void StaleChoice() {
        Write(Common, MainData(4, Data()));
        Write(Legacy, MainData(4, Data()));
        var store = new SharedConfigStore(root);
        Throws<SharedConfigConflictException>(() => store.Load<Model>());
        var replacement = MainData(4, Data());
        Write(Common, replacement);
        Throws<SharedConfigException>(() => store.Load<Model>(SharedConfigChoice.LegacyUI));
        Assert(JToken.DeepEquals(replacement, Read(Common)) && !File.Exists(Extra));
    }

    private static void Interrupted(bool concurrent) {
        var original = MainData(11, Data());
        Write(Common, original);
        var replacement = MainData(11, Data());
        var store = new SharedConfigStore(root) { BeforeReplace = () => {
            if(concurrent) Write(Common, replacement);
            else throw new IOException();
        } };
        var model = store.Load<Model>();
        model.Enabled = false;
        Throws<SharedConfigException>(() => store.Save(model));
        Assert(JToken.DeepEquals(concurrent ? replacement : original, Read(Common)));
        Assert(JToken.DeepEquals(original, Read(Common + ".bak")));
        Assert(!File.Exists(Side(11)) && !File.Exists(Extra) && Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Length == 0);
    }

    private static void ConcurrentFile() {
        var sync = Data();
        var main = MainData(56, sync);
        Write(Common, main);
        Write(Side(56), sync);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        model.StatCame++;
        Write(Side(56), Data());
        Throws<SharedConfigException>(() => store.Save(model));
        Assert(JToken.DeepEquals(main, Read(Common)));
    }

    private static void EntireSource(bool unbound, bool useOld) {
        var a = Data();
        var b = Data();
        var original = MainData(71, a);
        var legacy = MainData(unbound ? 0UL : 72UL, b);
        if(!unbound) legacy["SyncServer"] = "different.invalid";
        Write(Common, original);
        Write(Side(71), a);
        Write(Legacy, legacy);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && conflict.ServerConflict != unbound && conflict.UnboundConflict == unbound);
        var model = store.Load<Model>(useOld ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(model.SyncKey == (string?)(useOld ? b : a)["Key"] && model.CharacterSyncs.Count == 0);
        Assert((model.SyncServer.Length != 0) == (!unbound && useOld));
        Assert(File.Exists(Side(71)) != useOld && File.Exists(Side(72)) == (useOld && !unbound));
        if(useOld) Assert(Directory.GetFiles(Path.GetDirectoryName(Side(71))!, "71.json*.bak").Any(p => JToken.DeepEquals(Read(p), a)));
        Assert(new SharedConfigStore(root).Load<Model>().SyncKey == model.SyncKey);
    }

    private static void Defaults(string field, bool fromUi) {
        var first = MainData(80, Data());
        var second = MainData(81, Data());
        first["StatCame"] = 4;
        second["StatCame"] = 50;
        second[field] = true;
        Write(Common, first);
        Write(Legacy, second);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && !conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(model.StatCame == 4 && (model.DefHandsOk || model.AutoDenyHands) == fromUi);
        Assert(model.CharacterSyncs.ContainsKey("81"));
    }

    private static void TypesAndFlags() {
        const string type = "GrabbySlappy.Settings, GrabbySlappy, Version=1.2.3.4, Culture=neutral, PublicKeyToken=null";
        var source = MainData(1, Data());
        source["$type"] = type;
        var legacy = MainData(2, Data());
        legacy["$type"] = "GrabbySlappyUI.Settings, GrabbySlappyUI";
        foreach(var field in LinkFields) source[field] = legacy[field] = true;
        legacy["SyncPairs"]![0]!["$type"] = "GrabbySlappyUI.SyncPair, GrabbySlappyUI";
        legacy["PurpleTheme"] = false;
        Write(Common, source);
        Write(Legacy, legacy);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        Assert(!model.CorruptionClimax && !model.CorruptionBreed && !model.CorruptionArousal && !model.CorruptionExposure && !model.PurpleTheme);
        var result = Read(Common);
        Assert(!LinkFields.Any(result.ContainsKey));
        Assert((string?)result["CharacterSyncs"]!["2"]!["Pairs"]![0]!["$type"] == "GrabbySlappy.SyncPair, GrabbySlappy");
        store.Save(model);
        Assert((string?)Read(Common)["$type"] == type);
        Assert((string?)Read(Common)["CharacterSyncs"]!["2"]!["Pairs"]![0]!["$type"] == "GrabbySlappy.SyncPair, GrabbySlappy");
        Assert(!File.Exists(Path.Combine(root, "GrabbySlappy", "ui-settings.json")));
    }

    private static void WriteGuard() {
        var allowed = false;
        var store = new SharedConfigStore(root, () => allowed) { BeforeReplace = () => allowed = false };
        Throws<SharedConfigException>(() => store.Load<Model>());
        Assert(!Directory.EnumerateFileSystemEntries(root).Any());
        var source = MainData(40, Data());
        Write(Common, source);
        allowed = true;
        var model = store.Load<Model>();
        model.StatCame++;
        Throws<SharedConfigException>(() => store.Save(model));
        Assert(JToken.DeepEquals(Read(Common), source) && !File.Exists(Side(40)) && !File.Exists(Extra));
    }

    private static void RevokeMidBatch() {
        var source = MainData(62, Data());
        Write(Common, source);
        var store = new SharedConfigStore(root, () => !File.Exists(Side(62)));
        var model = store.Load<Model>();
        model.StatCame++;
        Throws<SharedConfigException>(() => store.Save(model));
        Assert(JToken.DeepEquals(Read(Common), source) && !File.Exists(Side(62)) && !File.Exists(Extra));
    }

    private static void NewIdentity() {
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        model.SyncOwner = 30;
        store.Save(model);
        Assert(store.ReadSync<Sync>(30) == null);
        model.SyncKey = Secret();
        store.Save(model);
        Assert(store.ReadSync<Sync>(30)!.Key == model.SyncKey);
        model.SyncKey = Secret();
        Throws<SharedConfigException>(() => store.Save(model));
    }

    private static void MetadataAndSide() {
        var side = Data();
        var main = MainData(9, side);
        var pairs = (JArray)main["SyncPairs"]!;
        pairs[0]!["Future"] = 14;
        pairs[0]!["$type"] = "GrabbySlappy.SyncPair, GrabbySlappy";
        main["SyncPairs"] = new JObject { ["$type"] = "opaque-list", ["$values"] = pairs };
        main["CharacterSyncs"]!["$type"] = "opaque-map";
        Write(Common, main);
        Write(Side(9), side);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        model.SyncPairs.Single().HandsOk = true;
        store.Save(model);
        var saved = Read(Common);
        Assert((string?)saved["CharacterSyncs"]!["$type"] == "opaque-map");
        Assert((string?)saved["SyncPairs"]!["$type"] == "opaque-list");
        var peer = saved["SyncPairs"]!["$values"]![0]!;
        Assert((int?)peer["Future"] == 14 && peer["$type"] != null && (bool?)peer["HandsOk"] == true);
        model.SyncPairs.Clear();
        store.Save(model);
        Assert(!Read(Common)["SyncPairs"]!["$values"]!.Any());
    }

    private static void SameEdition() {
        var own = Data();
        Write(Common, MainData(9, Data()));
        Write(Side(9), own);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        Assert(model.SyncKey == (string?)own["Key"]);
        store.Save(model);
        Assert((string?)Read(Common)["SyncKey"] == (string?)own["Key"]);
    }

    private static void PairEmotesAccess(bool fromUi) {
        var first = MainData(82, Data());
        var second = MainData(83, Data());
        first["StatCame"] = 6;
        second["StatCame"] = 60;
        second["PairEmotes"] = 0; // Allow vs default Ask (1)
        Write(Common, first);
        Write(Legacy, second);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && !conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(model.StatCame == 6 && model.PairEmotes == (fromUi ? 0 : 1));
        Assert(model.CharacterSyncs.ContainsKey("83"));
        model.PairEmotes = 2;
        model.SyncPairs[0].PairEmotes = 0;
        model.AutoPairPrefs.Add(new Preference { Ident = "p1", PairEmotes = 2 });
        store.Save(model);
        var reopened = new SharedConfigStore(root).Load<Model>();
        Assert(reopened.PairEmotes == 2 && reopened.SyncPairs[0].PairEmotes == 0 && reopened.AutoPairPrefs[0].PairEmotes == 2);
    }

    private static void AnimSyncAccess(bool fromUi) {
        var first = MainData(87, Data());
        var second = MainData(88, Data());
        first["StatCame"] = 9;
        second["StatCame"] = 90;
        second["AnimSync"] = 0; // Allow vs default Ask (1)
        Write(Common, first);
        Write(Legacy, second);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && !conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(model.StatCame == 9 && model.AnimSync == (fromUi ? 0 : 1));
        Assert(model.CharacterSyncs.ContainsKey("88"));
        model.AnimSync = 2;
        model.SyncPairs[0].AnimSync = 0;
        model.AutoPairPrefs.Add(new Preference { Ident = "p2", AnimSync = 2 });
        store.Save(model);
        var reopened = new SharedConfigStore(root).Load<Model>();
        Assert(reopened.AnimSync == 2 && reopened.SyncPairs[0].AnimSync == 0 && reopened.AutoPairPrefs[0].AnimSync == 2);
    }

    private static void AutoPairPrefUidPreservation() {
        var main = MainData(84, Data());
        main["AutoPrefsHaveCodes"] = false;
        main["AutoPairPrefs"] = new JArray(
            new JObject { ["Ident"] = "id-a", ["Uid"] = "", ["Paused"] = false, ["Future"] = 101 },
            new JObject { ["Ident"] = "id-b", ["Uid"] = "", ["Paused"] = true, ["Future"] = 202 }
        );
        Write(Common, main);
        var store = new SharedConfigStore(root);
        var model = store.Load<Model>();
        model.AutoPairPrefs[0].Uid = "uid-a";
        model.AutoPairPrefs[1].Paused = false;
        model.AutoPrefsHaveCodes = true;
        store.Save(model);
        var saved = Read(Common);
        var prefs = (JArray)saved["AutoPairPrefs"]!;
        Assert((string?)prefs[0]!["Ident"] == "id-a" && (string?)prefs[0]!["Uid"] == "uid-a" && (int?)prefs[0]!["Future"] == 101);
        Assert((string?)prefs[1]!["Ident"] == "id-b" && (string?)prefs[1]!["Uid"] == "" && (int?)prefs[1]!["Future"] == 202);
        Assert((bool?)saved["AutoPrefsHaveCodes"] == true);
    }

    private static void AutoPrefsHaveCodesMigration(bool fromUi) {
        var first = MainData(85, Data());
        var second = MainData(86, Data());
        first["AutoPrefsHaveCodes"] = true;
        first["AutoPairPrefs"] = new JArray(new JObject { ["Ident"] = "id-1", ["Uid"] = "uid-1", ["Paused"] = false });
        second["AutoPairPrefs"] = new JArray(new JObject { ["Ident"] = "id-2", ["Paused"] = true });
        Write(Common, first);
        Write(Legacy, second);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && !conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(model.AutoPrefsHaveCodes == !fromUi);
        Assert(model.AutoPairPrefs.Single().Ident == (fromUi ? "id-2" : "id-1"));
    }

    private static void KnownCodesMigration(bool fromUi) {
        var first = MainData(93, Data());
        var second = MainData(94, Data());
        second["CodePins"] = new JObject {
            ["ident-1"] = new JObject { ["Uid"] = "uid-old", ["Seen"] = "2026-01-01T00:00:00Z" }
        };
        Write(Common, first);
        var knownPath = Path.Combine(root, "GrabbySlappy", "sync", "known_codes.json");
        Write(knownPath, new JObject {
            ["ident-1"] = new JObject { ["Uid"] = "uid-orig", ["Seen"] = "2026-01-02T00:00:00Z" }
        });
        Write(Legacy, second);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && !conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(store.MigratedLegacyAccess == fromUi);
        Assert(File.Exists(knownPath) == !fromUi);
        if(fromUi) {
            Assert(Directory.GetFiles(Path.GetDirectoryName(knownPath)!, "known_codes.json.pre-migration-*.bak").Length == 1);
            // Writing a fresh known_codes.json afterward must not trip SharedConfigStore concurrency checks.
            Write(knownPath, new JObject { ["ident-1"] = new JObject { ["Uid"] = "uid-old", ["Seen"] = "2026-01-01T00:00:00Z" } });
            model.StatCame++;
            store.Save(model);
        }
    }

    private static void OrphanLegacySidecar(bool fromUi) {
        var a = Data();
        var b = Data();
        var original = MainData(95, a);
        Write(Common, original);
        Write(Side(95), a);
        Write(Side(96, true), b);
        var store = new SharedConfigStore(root);
        var conflict = Throws<SharedConfigConflictException>(() => store.Load<Model>());
        Assert(conflict.GlobalConflict && conflict.ServerConflict && conflict.CharacterCount == 0);
        var model = store.Load<Model>(fromUi ? SharedConfigChoice.LegacyUI : SharedConfigChoice.Original);
        Assert(File.Exists(Side(95)) == !fromUi && File.Exists(Side(96)) == fromUi);
        if(!fromUi) Assert(model.SyncKey == (string?)a["Key"]);
        else Assert(model.CharacterSyncs.ContainsKey("96") && model.CharacterSyncs["96"].Key == (string?)b["Key"]);
    }

    private static int Main() {
        var tests = new (string Name, Action Run)[] {
            ("fresh", Fresh), ("round trip", RoundTrip), ("switch", Switch), ("old only", OldOnly),
            ("server original", () => EntireSource(false, false)), ("server legacy", () => EntireSource(false, true)),
            ("unbound original", () => EntireSource(true, false)), ("unbound legacy", () => EntireSource(true, true)),
            ("defaults", () => Defaults("DefHandsOk", true)), ("deny", () => Defaults("AutoDenyHands", false)),
            ("pair emotes original", () => PairEmotesAccess(false)), ("pair emotes legacy", () => PairEmotesAccess(true)),
            ("anim sync original", () => AnimSyncAccess(false)), ("anim sync legacy", () => AnimSyncAccess(true)),
            ("auto pair pref uid preservation", AutoPairPrefUidPreservation),
            ("auto prefs codes original", () => AutoPrefsHaveCodesMigration(false)),
            ("auto prefs codes legacy", () => AutoPrefsHaveCodesMigration(true)),
            ("known codes migration original", () => KnownCodesMigration(false)),
            ("known codes migration legacy", () => KnownCodesMigration(true)),
            ("orphan legacy sidecar original", () => OrphanLegacySidecar(false)),
            ("orphan legacy sidecar legacy", () => OrphanLegacySidecar(true)),
            ("invalid auto pair pref uid", () => Corrupt(Common, "{\"Version\":49,\"AutoPairPrefs\":[{\"Ident\":\"a\",\"Uid\":123}]}")),
            ("invalid auto pair pref own", () => Corrupt(Common, "{\"Version\":51,\"AutoPairPrefs\":[{\"Ident\":\"a\",\"Own\":\"bad\"}]}")),
            ("invalid auto pair pref lewd", () => Corrupt(Common, "{\"Version\":51,\"AutoPairPrefs\":[{\"Ident\":\"a\",\"LewdOk\":\"yes\"}]}")),
            ("invalid pair lewd", () => Corrupt(Side(4, true), "{\"Key\":\"x\",\"Pairs\":[{\"Uid\":\"a\",\"LewdOk\":1}]}")),
            ("invalid pair emotes type", () => Corrupt(Common, "{\"Version\":44,\"PairEmotes\":\"Allow\"}")),
            ("invalid pair emotes range", () => Corrupt(Common, "{\"Version\":44,\"PairEmotes\":9}")),
            ("invalid per-pair emotes", () => Corrupt(Side(4, true), "{\"Key\":\"x\",\"Pairs\":[{\"Uid\":\"a\",\"PairEmotes\":3}]}")),
            ("invalid anim sync type", () => Corrupt(Common, "{\"Version\":51,\"AnimSync\":\"Allow\"}")),
            ("invalid anim sync range", () => Corrupt(Common, "{\"Version\":51,\"AnimSync\":9}")),
            ("invalid per-pair anim sync", () => Corrupt(Side(4, true), "{\"Key\":\"x\",\"Pairs\":[{\"Uid\":\"a\",\"AnimSync\":3}]}")),
            ("types", TypesAndFlags), ("guard", WriteGuard), ("revoke", RevokeMidBatch),
            ("previous UI settings", PreviousUiSettings),
            ("non-boolean exposure", () => Corrupt(Extra, "{\"CorruptionExposure\":\"true\"}")),
            ("first identity", NewIdentity), ("priority", SameEdition), ("side metadata", MetadataAndSide),
            ("unfinished batch", () => Corrupt(Path.Combine(root, "GrabbySlappyUI", "shared-save.pending"), "interrupted-batch")),
            ("empty main", () => Corrupt(Common, "{}")), ("wrong schema", () => Corrupt(Common, "{\"Unrecognized\":1}")),
            ("unsafe key", () => Corrupt(Common, "{\"SyncKey\":\"a b\"}")),
            ("original", () => TwoSources(SharedConfigChoice.Original, false)),
            ("legacy", () => TwoSources(SharedConfigChoice.LegacyUI, false)),
            ("permissions", () => TwoSources(SharedConfigChoice.Original, true)),
            ("unknown fields", UnknownFields), ("stale choice", StaleChoice), ("interrupted", () => Interrupted(false)),
            ("concurrent main", () => Interrupted(true)), ("concurrent sync", ConcurrentFile),
            ("damaged main", () => Corrupt(Common, "{")), ("damaged extension", () => Corrupt(Extra, "[]")),
            ("damaged legacy", () => Corrupt(Legacy, "null")), ("damaged sync", () => Corrupt(Side(4), "{}")),
            ("duplicate member", () => Corrupt(Common, "{\"Version\":1,\"Version\":2}")),
            ("invalid identity", () => Corrupt(Common, "{\"SyncKey\":null}")),
            ("missing identity", () => Corrupt(Common, "{\"SyncOwner\":7,\"SyncPairs\":[]}")),
            ("damaged pin", () => Corrupt(Common, "{\"Version\":35,\"CodePins\":{\"synthetic\":null}}")),
            ("invalid pair", () => Corrupt(Side(4, true), "{\"Key\":\"x\",\"Pairs\":[{}]}"))
        };
        var failures = 0;
        foreach(var test in tests) {
            root = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
            if(Directory.Exists(root)) return 2;
            Directory.CreateDirectory(root);
            try { test.Run(); }
            catch(Exception ex) {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Name} {ex.GetType().Name} {(ex as Failure)?.Line}");
            } finally { Directory.Delete(root, true); }
        }
        Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed");
        return failures == 0 ? 0 : 1;
    }
}
