using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;

namespace GrabbySlappy;

internal enum SharedConfigChoice { None, Original, LegacyUI }

internal class SharedConfigException(string message) : Exception(message);

internal sealed class SharedConfigConflictException(int characterCount, bool globalConflict, bool serverConflict = false, bool unboundConflict = false)
    : SharedConfigException("普通版与旧 UI 版同步资料不同，请先选择保留的来源。") {
    internal int CharacterCount { get; } = characterCount;
    internal bool GlobalConflict { get; } = globalConflict;
    internal bool ServerConflict { get; } = serverConflict;
    internal bool UnboundConflict { get; } = unboundConflict;
}

/// <summary>One instance per loaded configuration. Only Load can reopen a failed session.</summary>
internal sealed partial class SharedConfigStore {
    private static readonly string[] UiFields = ["PurpleTheme"];
    private static readonly string[] RetiredUiFields = ["CorruptionClimax", "CorruptionBreed", "CorruptionArousal", "CorruptionExposure"];
    private readonly Func<bool>? canWrite;

    private void EnsureAllowed() {
        if(canWrite != null && !canWrite()) throw new SharedConfigException("共享配置已被占用，已停止读写。");
    }
    private static bool IsAccess(string name) => name is "AutoPairPrefs" or "CodePins" or "AutoPair" or "PairEmotes" or "AnimSync" ||
        name.StartsWith("AutoDeny", StringComparison.Ordinal) ||
        name.StartsWith("Def", StringComparison.Ordinal) && name.EndsWith("Ok", StringComparison.Ordinal);

    private static JToken AccessValue(JObject source, string name) => name switch {
        "AutoPairPrefs" => source[name] ?? new JArray(),
        "CodePins" => source[name] ?? new JObject(),
        "PairEmotes" or "AnimSync" => source[name] ?? new JValue(1),
        "DefThrowOk" or "DefFluidsOk" => source[name] is { Type: not JTokenType.Null } v ? v : (source["DefTouchOk"] ?? new JValue(true)),
        _ => source[name] ?? new JValue(name is "AutoPair" or "DefTouchOk")
    };
    private const string Receipt = "MigratedLegacyHash";
    private readonly string mainPath, legacyPath, legacyDirectory, extensionPath;
    internal string SharedDirectory { get; }
    private string KnownCodesPath => Path.Combine(SharedDirectory, "sync", "known_codes.json");
    internal bool MigratedLegacyAccess { get; private set; }
    private readonly object gate = new();
    private bool ready, awaitingChoice;
    private JObject raw = new(), projection = new(), extension = new();
    private Dictionary<ulong, JObject> files = new();

    internal SharedConfigStore(string rootDirectory, Func<bool>? canWrite = null) {
        this.canWrite = canWrite;
        if(string.IsNullOrWhiteSpace(rootDirectory) || !Path.IsPathFullyQualified(rootDirectory)) throw Invalid();
        var root = Path.GetFullPath(rootDirectory);
        SharedDirectory = Path.Combine(root, "GrabbySlappy");
        legacyDirectory = Path.Combine(root, "GrabbySlappyUI");
        mainPath = SharedDirectory + ".json";
        legacyPath = legacyDirectory + ".json";
        extensionPath = Path.Combine(legacyDirectory, "ui-settings.json");
    }

    private static SharedConfigException Invalid() => new("配置或角色同步数据无效，已停止保存。请检查文件或从备份恢复。");
    private static SharedConfigException Changed() => new("配置文件已被其他程序修改，已停止保存。请重新加载后再操作。");

    private T Guard<T>(Func<T> action, bool loading = false) {
        lock(gate) {
            try {
                if(!loading && !ready) throw new SharedConfigException("尚未安全加载配置，已禁止读写。");
                EnsureAllowed();
                return action();
            } catch(SharedConfigException) {
                ready = false;
                throw;
            } catch(Exception) {
                ready = false;
                // No parser messages, file names, inner exceptions or serialized values leave this layer.
                throw new SharedConfigException("读取或保存配置失败。请检查文件格式、访问权限与备份后重新加载。");
            }
        }
    }

    private Dictionary<ulong, JObject> ReadFiles<T>(string directory, JObject? main) where T : class {
        var result = new Dictionary<ulong, JObject>();
        var embedded = main == null ? null : Embedded(main);
        var known = main == null ? null : Embedded(Encode(ValidateMain<T>(main)));
        foreach(var id in Characters(directory)) {
            var sync = Read(SyncPath(directory, id)) ?? throw Changed();
            ValidateSync(sync);
            // The sidecar owns membership and permissions. Retain only unknown main fields on
            // matching identities and surviving UIDs, even if the original writer omitted them.
            if(embedded != null && embedded.TryGetValue(id, out var source) && JToken.DeepEquals(source["Key"], sync["Key"]))
                sync = (JObject)Preserve(source, known!.GetValueOrDefault(id), sync);
            result.Add(id, sync);
        }
        return result;
    }

    // Bind the receipt to the old source only. The ordinary build is free to rewrite the main
    // configuration, remove pairs and switch characters without reviving a completed import.
    private string LegacyHash(IEnumerable<ulong> ids) {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(SHA256.HashData(observed[legacyPath] ?? []));
        foreach(var id in ids.Order()) {
            hash.AppendData(BitConverter.GetBytes(id));
            hash.AppendData(SHA256.HashData(observed[SyncPath(legacyDirectory, id)]!));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void ReadUi(JObject main, JObject? legacy, JObject extra) {
        foreach(var field in UiFields) {
            var value = extra[field];
            if(field == "PurpleTheme") value ??= legacy?[field] ?? main[field];
            else if(value == null) {
                main[field] = false;
                continue;
            }
            if(value == null) continue;
            if(value.Type != JTokenType.Boolean) throw Invalid();
            extra[field] = value.DeepClone();
            main[field] = value.DeepClone();
        }
    }

    private JObject? ReadKnownCodesSnapshot() {
        foreach(var path in new[] { KnownCodesPath, KnownCodesPath + ".bak" }) {
            var bytes = Bytes(path);
            if(bytes == null) continue;
            try {
                var text = Utf8.GetString(bytes);
                if(text.StartsWith('\uFEFF')) text = text[1..];
                using var document = System.Text.Json.JsonDocument.Parse(text);
                using var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(text)) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
                return JObject.Load(reader, Strict);
            } catch(Exception) { }
        }
        return null;
    }

    private static JToken MergedCodePins(JObject source, JObject? external) {
        var merged = new JObject();
        if(external != null) foreach(var p in external.Properties()) merged[p.Name] = p.Value.DeepClone();
        if(source["CodePins"] is JObject embedded)
            foreach(var p in embedded.Properties())
                if(merged[p.Name] == null) merged[p.Name] = p.Value.DeepClone();
        return merged;
    }

    private void RetireKnownCodes() {
        foreach(var path in new[] { KnownCodesPath, KnownCodesPath + ".bak" }) {
            var bytes = Bytes(path);
            if(bytes == null) continue;
            Backup(path, bytes, migration: true);
            File.Delete(path);
        }
    }

    internal T Load<T>(SharedConfigChoice choice = SharedConfigChoice.None) where T : class, new() => Guard(() => {
        ready = false;
        MigratedLegacyAccess = false;
        CheckBatch();
        if(choice != SharedConfigChoice.None) {
            if(!awaitingChoice || !Enum.IsDefined(choice)) throw Changed();
            CheckAll();
        }
        awaitingChoice = false;
        if(choice == SharedConfigChoice.None) observed.Clear();
        pending.Clear();
        var original = Read(mainPath);
        var legacy = Read(legacyPath);
        layout = original ?? legacy ?? new JObject();
        if(original != null) original = Unwrap(original);
        if(legacy != null) legacy = Unwrap(legacy);
        extension = Read(extensionPath) ?? new JObject();
        var before = Copy(extension);
        if(extension[Receipt] is { } receipt && (receipt.Type != JTokenType.String || ((string)receipt!).Length != 64)) throw Invalid();
        if(legacy != null) {
            if(legacy["$type"] is { Type: JTokenType.String } tag && ((string)tag!).Contains("GrabbySlappyUI", StringComparison.Ordinal)) {
                ValidateMain<T>(legacy);
                legacy["$type"] = SettingsType;
            }
            NormalizeTypes(legacy);
        }
        files = ReadFiles<T>(SharedDirectory, original);
        var oldFiles = ReadFiles<T>(legacyDirectory, legacy);
        var fingerprint = LegacyHash(oldFiles.Keys);
        var import = (legacy != null || oldFiles.Count > 0) && (string?)extension[Receipt] != fingerprint;
        if(original == null && extension[Receipt] != null) throw Invalid();
        raw = original != null ? Copy(original) : legacy != null ? Copy(legacy) : Encode(new T());
        var replaceKnownCodes = false;
        if(import) {
            replaceKnownCodes = Migrate(original, legacy, oldFiles, choice);
            extension[Receipt] = fingerprint;
        }
        // Same precedence as the original Sync.cs. A sidecar is owned by the character's session.
        foreach(var (id, sync) in files) Put(raw, id, sync);
        var view = Copy(raw);
        ReadUi(view, import ? legacy : null, extension);
        var loaded = ValidateMain<T>(view);
        projection = Encode(loaded);
        foreach(var field in UiFields) raw.Remove(field);
        foreach(var field in RetiredUiFields) raw.Remove(field);
        if(import) StageMain(raw);
        if(!JToken.DeepEquals(extension, before)) Stage(extensionPath, extension);
        Commit(import);
        if(replaceKnownCodes) {
            MigratedLegacyAccess = true;
            RetireKnownCodes();
        }
        ready = true;
        return loaded;
    }, true);

    private bool Migrate(JObject? original, JObject? legacy, Dictionary<ulong, JObject> oldFiles, SharedConfigChoice choice) {
        var common = Embedded(original ?? new JObject());
        var old = Embedded(legacy ?? new JObject());
        foreach(var (id, sync) in files) common[id] = sync;
        foreach(var (id, sync) in oldFiles) old[id] = sync;
        var conflicts = old.Keys.Where(id => common.TryGetValue(id, out var other) && !Equivalent(old[id], other)).ToHashSet();
        var originalCodes = original != null && legacy != null ? ReadKnownCodesSnapshot() : null;
        var fields = raw.Properties().Concat(legacy?.Properties() ?? []).Select(p => p.Name).Where(IsAccess)
            .Concat(originalCodes is { Count: > 0 } ? ["CodePins"] : []).Distinct().ToArray();
        JToken OriginalAccess(string f) => f == "CodePins" && originalCodes != null ? MergedCodePins(original!, originalCodes) : AccessValue(original!, f);
        var access = original != null && legacy != null && fields.Any(f => !JToken.DeepEquals(OriginalAccess(f), AccessValue(legacy, f)));
        var orphanLegacy = legacy == null && oldFiles.Count > 0;
        var server = (original != null || files.Count != 0) && (orphanLegacy ||
            !string.Equals((string?)original?["SyncServer"] ?? "", (string?)legacy?["SyncServer"] ?? "", StringComparison.Ordinal));
        // A pre-character identity has no reliable association with a numbered character.
        var unassigned = common.ContainsKey(0) && (old.Keys.Any(id => id != 0) || legacy != null && Owner(legacy) != 0) ||
            old.ContainsKey(0) && (common.Keys.Any(id => id != 0) || original != null && Owner(original) != 0);
        if(choice == SharedConfigChoice.None && (conflicts.Count > 0 || access || unassigned || server)) {
            awaitingChoice = true;
            throw new SharedConfigConflictException(conflicts.Count, access || unassigned || server, server, unassigned);
        }
        if(original != null && legacy != null) {
            foreach(var property in legacy.Properties())
                if((property.Name.StartsWith("Stat", StringComparison.Ordinal) || property.Name == "IntroSeen") && raw[property.Name] == null)
                    raw[property.Name] = property.Value.DeepClone();
        }
        var replaceKnownCodes = false;
        if(server || unassigned) {
            // An endpoint change or a possible collision with an unbound account requires one whole source.
            var fromUi = choice == SharedConfigChoice.LegacyUI;
            var selected = fromUi ? legacy : original;
            foreach(var field in fields.Concat(["SyncServer", "SyncOwner", "SyncKey", "SyncPairs", "CharacterSyncs", "SyncEnabled", "AutoPrefsHaveCodes"])) {
                raw.Remove(field);
                if(selected?[field] is { } value) raw[field] = value.DeepClone();
            }
            if(!fromUi) return false;
            replaceKnownCodes = true;
            foreach(var id in files.Keys.Where(id => !old.ContainsKey(id)).ToArray()) {
                pending[SyncPath(SharedDirectory, id)] = null;
                files.Remove(id);
            }
            common.Clear();
        } else if(access && choice == SharedConfigChoice.LegacyUI) {
            replaceKnownCodes = true;
            foreach(var field in fields.Append("AutoPrefsHaveCodes")) {
                raw.Remove(field);
                if(legacy![field] != null) raw[field] = legacy[field]!.DeepClone();
            }
        }
        foreach(var (id, sync) in old) {
            if(common.ContainsKey(id) && (!conflicts.Contains(id) || choice != SharedConfigChoice.LegacyUI)) continue;
            Put(raw, id, sync);
            if(id == 0) continue;
            files[id] = Copy(sync);
            Stage(SyncPath(SharedDirectory, id), sync);
        }
        return replaceKnownCodes;
    }

    internal string MainPath => mainPath;

    internal JObject Snapshot<T>(T settings) where T : class => Encode(settings);

    internal void Save<T>(T settings) where T : class => SaveSnapshot<T>(Encode(settings));

    internal void SaveSnapshot<T>(JObject next) where T : class => Guard(() => {
        var merged = (JObject)Preserve(raw, projection, next);
        var previous = Embedded(raw);
        var known = Embedded(projection);
        var current = Embedded(next);
        // Pair metadata follows the character across SyncOwner / CharacterSyncs moves.
        foreach(var (id, sync) in current) {
            var source = previous.GetValueOrDefault(id) ?? files.GetValueOrDefault(id);
            if(source == null && Owner(raw) == 0 && id == Owner(next)) source = previous.GetValueOrDefault(0UL);
            if(source != null && !JToken.DeepEquals(source["Key"], sync["Key"])) throw Changed();
            var full = (JObject)Preserve(source, known.GetValueOrDefault(id), sync);
            if(files.TryGetValue(id, out var sidecar)) {
                foreach(var p in sidecar.Properties())
                    if(full[p.Name] == null) full[p.Name] = p.Value.DeepClone();
            }
            Put(merged, id, full);
            if(id != 0 && id == Owner(next)) StageSync(id, full);
        }
        var updated = Copy(extension);
        foreach(var field in UiFields) {
            if(next[field] != null) updated[field] = next[field]!.DeepClone();
            merged.Remove(field);
        }
        foreach(var field in RetiredUiFields) merged.Remove(field);
        ValidateMain<T>(merged);
        StageMain(merged);
        if(!JToken.DeepEquals(updated, extension)) Stage(extensionPath, updated);
        Commit();
        raw = merged;
        projection = next;
        extension = updated;
        return true;
    });

    internal T? ReadSync<T>(ulong character) where T : class => Guard(() => {
        if(character == 0) throw Invalid();
        CheckBatch();
        var path = SyncPath(SharedDirectory, character);
        Check(path);
        return files.TryGetValue(character, out var sync) ? Decode<T>(sync) : null;
    });

    private void StageSync(ulong character, JObject sync) {
        if(character == 0) throw Invalid();
        ValidateSync(sync);
        if(files.TryGetValue(character, out var old)) {
            if(!JToken.DeepEquals(old["Key"], sync["Key"])) throw Changed();
            if(JToken.DeepEquals(old, sync)) return;
        }
        files[character] = Copy(sync);
        Stage(SyncPath(SharedDirectory, character), sync);
    }

    internal void WriteSync<T>(ulong character, T sync) where T : class => Guard(() => {
        var old = files.GetValueOrDefault(character);
        var prior = old == null ? null : Encode(Decode<T>(old));
        var next = (JObject)Preserve(old, prior, Encode(sync));
        StageSync(character, next);
        Commit();
        return true;
    });
}
