using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GrabbySlappy;

internal sealed partial class SharedConfigStore {
    private readonly Dictionary<string, byte[]?> observed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]?> pending = new(StringComparer.OrdinalIgnoreCase);
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonLoadSettings Strict = new() { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error };

    // Fault injection for the isolated file tests. Called after flush and before the last version check.
    internal Action? BeforeReplace { get; init; }

    private static string Id(ulong character) => character.ToString(CultureInfo.InvariantCulture);
    private static ulong ParseId(string name) {
        if(!ulong.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0 || Id(id) != name)
            throw Invalid();
        return id;
    }

    private static string SyncPath(string directory, ulong character) => Path.Combine(directory, "sync", Id(character) + ".json");

    private static IEnumerable<ulong> Characters(string directory) {
        string[] paths;
        try { paths = Directory.GetFiles(Path.Combine(directory, "sync"), "*.json"); }
        catch(DirectoryNotFoundException) { yield break; }
        foreach(var path in paths) {
            var name = Path.GetFileNameWithoutExtension(path);
            if(name.Length > 0 && name.All(char.IsAsciiDigit)) yield return ParseId(name);
        }
    }

    private static byte[]? Bytes(string path) {
        // File.Exists also returns false for unreadable files. Only actual absence permits creation.
        try { return File.ReadAllBytes(path); }
        catch(FileNotFoundException) { return null; }
        catch(DirectoryNotFoundException) { return null; }
    }

    private static bool Same(byte[]? a, byte[]? b) => a == null || b == null ? a == b : a.AsSpan().SequenceEqual(b);

    private void Check(string path) {
        if(!Same(observed.GetValueOrDefault(path), Bytes(path))) throw Changed();
    }

    private void CheckAll() {
        foreach(var path in observed.Keys) Check(path);
        foreach(var directory in new[] { SharedDirectory, legacyDirectory })
            foreach(var character in Characters(directory))
                if(!observed.ContainsKey(SyncPath(directory, character))) throw Changed();
    }

    private JObject? Read(string path) {
        var bytes = Bytes(path);
        if(observed.TryGetValue(path, out var prior) && !Same(prior, bytes)) throw Changed();
        observed[path] = bytes;
        if(bytes == null) return null;
        var text = Utf8.GetString(bytes);
        if(text.StartsWith('\uFEFF')) text = text[1..];
        // Json.NET alone also accepts truncated comments, single quotes and trailing commas.
        using var document = System.Text.Json.JsonDocument.Parse(text);
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(reader, Strict);
    }

    private void Stage(string path, JObject value) {
        var bytes = Utf8.GetBytes(value.ToString(Formatting.Indented));
        if(!Same(observed.GetValueOrDefault(path), bytes)) pending[path] = bytes;
    }

    private static string Temp(string path, byte[] data) {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try {
            stream.Write(data);
            stream.Flush(true);
            return tmp;
        } catch {
            stream.Dispose();
            File.Delete(tmp);
            throw;
        }
    }

    private static void Backup(string path, byte[] bytes, bool migration) {
        var backup = path + (migration ? ".pre-migration-" + Guid.NewGuid().ToString("N") : "") + ".bak";
        var tmp = Temp(path, bytes);
        try { File.Move(tmp, backup, !migration); }
        finally { File.Delete(tmp); }
    }

    // Serialize UI writers across processes. If the process dies during publication, the next UI
    // session must not combine a new server or identity with the previous batch's sidecars.
    private string BatchMarker => Path.Combine(legacyDirectory, "shared-save.pending");
    private void CheckBatch() {
        if(Bytes(BatchMarker) != null) throw new SharedConfigException("共享保存尚未完成。请关闭其他写入端，核对备份及角色文件后，移走 GrabbySlappyUI/shared-save.pending 并重新加载。");
    }

    // Each destination is exchanged atomically on its own volume. Prepare every backup before publishing
    // any file. A failed batch restores only our own writes, never a subsequent external edit.
    private void Commit(bool migration = false) {
        if(pending.Count == 0) return;
        EnsureAllowed();
        Directory.CreateDirectory(legacyDirectory);
        using(var marker = new FileStream(BatchMarker, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
            marker.WriteByte(1);
            marker.Flush(true);
        }
        var complete = false;
        var staged = new Dictionary<string, string?>();
        var published = new Stack<string>();
        try {
            EnsureAllowed();
            CheckAll();
            foreach(var (path, bytes) in pending) {
                staged[path] = bytes == null ? null : Temp(path, bytes);
                if(observed.GetValueOrDefault(path) is { } original) Backup(path, original, migration);
            }
            BeforeReplace?.Invoke();
            CheckAll();
            foreach(var (path, tmp) in staged) {
                EnsureAllowed();
                Check(path);
                // A sidecar belonging only to the deselected server has a durable pre-migration backup.
                if(tmp == null) File.Move(path, path + ".inactive-" + Guid.NewGuid().ToString("N") + ".bak");
                else if(observed.GetValueOrDefault(path) == null) File.Move(tmp, path);
                else File.Replace(tmp, path, null);
                published.Push(path);
            }
            foreach(var (path, bytes) in pending) observed[path] = bytes;
            complete = true;
        } catch {
            var rolledBack = true;
            foreach(var path in published) {
                if(!Same(Bytes(path), pending[path])) { rolledBack = false; continue; }
                if(observed.GetValueOrDefault(path) is not { } original) File.Delete(path);
                else {
                    var tmp = Temp(path, original);
                    try {
                        if(pending[path] == null) File.Move(tmp, path);
                        else File.Replace(tmp, path, null);
                    }
                    finally { File.Delete(tmp); }
                }
            }
            complete = rolledBack;
            throw;
        } finally {
            if(complete) File.Delete(BatchMarker);
            pending.Clear();
            foreach(var tmp in staged.Values) if(tmp != null) File.Delete(tmp);
        }
    }
}
