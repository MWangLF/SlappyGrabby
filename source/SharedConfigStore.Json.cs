using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GrabbySlappy;

internal sealed partial class SharedConfigStore {
    private const string SettingsType = "GrabbySlappy.Settings, GrabbySlappy";
    private readonly JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings {
        TypeNameHandling = TypeNameHandling.None, MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
        DateParseHandling = DateParseHandling.None, ObjectCreationHandling = ObjectCreationHandling.Replace
    });

    // Treat type names as round-trip data only. Json.NET must never resolve a type from disk.
    private JObject layout = new();
    private static JObject Unwrap(JObject source) {
        var result = Copy(source);
        foreach(var obj in result.Descendants().OfType<JObject>().Reverse().ToArray()) {
            if(obj["$values"] is JArray items && obj.Properties().All(p => p.Name is "$type" or "$values"))
                obj.Replace(items.DeepClone());
        }
        return result;
    }

    private static JObject Plain(JObject source) {
        var result = Copy(source);
        foreach(var p in result.Descendants().OfType<JProperty>().Where(p => p.Name == "$type").ToArray()) p.Remove();
        return result;
    }

    private static void RestoreLayout(JToken? template, JToken value) {
        if(value is JObject obj) {
            if(obj.Remove("$type", out var type)) obj.AddFirst(new JProperty("$type", type));
            foreach(var p in obj.Properties().ToArray()) RestoreLayout((template as JObject)?[p.Name], p.Value);
        } else if(value is JArray array) {
            var before = template as JArray ?? (template as JObject)?["$values"] as JArray;
            for(var i = 0; i < array.Count; i++) RestoreLayout(before?.ElementAtOrDefault(i), array[i]);
            if(template is JObject wrapper && before != null) {
                var copy = Copy(wrapper);
                copy["$values"] = array.DeepClone();
                array.Replace(copy);
            }
        }
    }

    private void StageMain(JObject data) {
        var output = Copy(data);
        RestoreLayout(layout, output);
        Stamp(output);
        Stage(mainPath, output);
    }

    private T Decode<T>(JObject data) where T : class => Plain(data).ToObject<T>(serializer) ?? throw Invalid();
    private JObject Encode<T>(T data) where T : class => JObject.FromObject(data, serializer);
    private static JObject Copy(JObject data) => (JObject)data.DeepClone();

    private static void Stamp(JObject data) {
        var type = (string?)data["$type"];
        if(type?.Split(',').ElementAtOrDefault(1)?.Trim() != "GrabbySlappy" || !type.StartsWith("GrabbySlappy.Settings,", StringComparison.Ordinal)) type = SettingsType;
        data.Remove("$type");
        data.AddFirst(new JProperty("$type", type));
        NormalizeTypes(data);
    }

    private static void NormalizeTypes(JObject data) {
        foreach(var p in data.Descendants().OfType<JProperty>().Where(p => p.Name == "$type" && p.Value.Type == JTokenType.String).ToArray()) {
            var old = (string)p.Value!;
            if(!old.Contains("GrabbySlappyUI", StringComparison.Ordinal)) continue;
            p.Value = old.Replace("GrabbySlappyUI.", "GrabbySlappy.", StringComparison.Ordinal)
                .Replace(", GrabbySlappyUI", ", GrabbySlappy", StringComparison.Ordinal);
        }
    }

    // Prior is the typed projection of the source. A property absent from that projection is
    // unknown to this build. A known dictionary entry omitted by the caller was deliberately removed.
    private static JToken Preserve(JToken? raw, JToken? prior, JToken next) {
        if(next is JObject obj && raw is JObject source) {
            var result = Copy(obj);
            foreach(var p in source.Properties()) {
                var known = (prior as JObject)?[p.Name];
                if(obj[p.Name] is { } value) result[p.Name] = Preserve(p.Value, known, value);
                else if(known == null) result[p.Name] = p.Value.DeepClone();
            }
            return result;
        }
        if(next is JArray items && raw is JArray old) {
            var result = new JArray();
            for(var i = 0; i < items.Count; i++) {
                var item = items[i];
                var key = item is JObject o ? o["Ident"] != null ? "Ident" : o["Uid"] != null ? "Uid" : null : null;
                JToken? Find(JArray? values) => key == null ? values?.ElementAtOrDefault(i)
                    : values?.OfType<JObject>().FirstOrDefault(v => JToken.DeepEquals(v[key], item[key]));
                result.Add(Preserve(Find(old), Find(prior as JArray), item));
            }
            return result;
        }
        return next.DeepClone();
    }

    private static void ValidatePairs(JToken? token, string identifier) {
        if(token is not JArray pairs) throw Invalid();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach(var item in pairs) {
            if(item is not JObject pair || pair[identifier]?.Type != JTokenType.String ||
               string.IsNullOrWhiteSpace((string?)pair[identifier]) || !seen.Add((string)pair[identifier]!)) throw Invalid();
            foreach(var p in pair.Properties()) {
                if(p.Name is "ThrowOk" or "FluidsOk") {
                    if(p.Value.Type is not (JTokenType.Boolean or JTokenType.Null)) throw Invalid();
                } else if((p.Name.EndsWith("Ok", StringComparison.Ordinal) || p.Name == "Paused") && p.Value.Type != JTokenType.Boolean)
                    throw Invalid();
                if(p.Name == "Uid" && p.Value.Type != JTokenType.String)
                    throw Invalid();
                if(p.Name is "PairEmotes" or "AnimSync" && p.Value.Type != JTokenType.Null &&
                   (p.Value.Type != JTokenType.Integer || (long)p.Value is < 0 or > 2))
                    throw Invalid();
                if(p.Name == "Own" && p.Value.Type != JTokenType.Integer)
                    throw Invalid();
            }
        }
    }

    private static void ValidateSync(JObject sync, bool allowEmpty = false) {
        if(sync["Key"]?.Type != JTokenType.String) throw Invalid();
        ValidatePairs(sync["Pairs"], "Uid");
        var key = (string)sync["Key"]!;
        if(key.Length == 0 && (!allowEmpty || sync["Pairs"]!.HasValues) ||
           key.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '"' or '\\')) throw Invalid();
    }

    private static ulong Owner(JObject main) {
        if(main["SyncOwner"] == null) return 0;
        if(main["SyncOwner"]!.Type != JTokenType.Integer) throw Invalid();
        return (ulong)main["SyncOwner"]!;
    }

    private static JObject Current(JObject data) => new() {
        ["Key"] = data["SyncKey"] ?? "", ["Pairs"] = data["SyncPairs"] ?? new JArray()
    };

    private static Dictionary<ulong, JObject> Embedded(JObject data) {
        var result = new Dictionary<ulong, JObject>();
        var owner = Owner(data);
        var current = Current(data);
        ValidateSync(current, true);
        if((string?)current["Key"] != "") result.Add(owner, current);
        if(data["CharacterSyncs"] != null) {
            if(data["CharacterSyncs"] is not JObject others) throw Invalid();
            foreach(var p in others.Properties()) {
                if(p.Name == "$type" && p.Value.Type == JTokenType.String) continue;
                var id = ParseId(p.Name);
                if(p.Value is not JObject sync) throw Invalid();
                ValidateSync(sync, true);
                if((string?)sync["Key"] == "") continue;
                if(!result.TryAdd(id, sync) && !Equivalent(result[id], sync)) throw Invalid();
            }
        }
        return result;
    }

    private static bool Equivalent(JObject left, JObject right) =>
        JToken.DeepEquals(left["Key"], right["Key"]) && JToken.DeepEquals(left["Pairs"], right["Pairs"]);

    private static void Put(JObject main, ulong id, JObject sync) {
        if(id == Owner(main)) {
            main["SyncKey"] = sync["Key"]!.DeepClone();
            main["SyncPairs"] = sync["Pairs"]!.DeepClone();
            (main["CharacterSyncs"] as JObject)?.Remove(Id(id));
        } else {
            main["CharacterSyncs"] ??= new JObject();
            main["CharacterSyncs"]![Id(id)] = Copy(sync);
        }
    }

    private T ValidateMain<T>(JObject main) where T : class {
        if(!main.Properties().Any(p => p.Name is "Version" or "Enabled" or "SyncOwner" or "SyncKey" or "CharacterSyncs" or "IntroSeen" ||
            typeof(T).GetField(p.Name) != null || typeof(T).GetProperty(p.Name) != null)) throw Invalid();
        if(main["$type"] is { } type && (type.Type != JTokenType.String ||
           ((string)type!).Split(',').Take(2).Select(v => v.Trim()).ToArray() is not ["GrabbySlappy.Settings" or "GrabbySlappyUI.Settings", "GrabbySlappy" or "GrabbySlappyUI"]))
            throw Invalid();
        if(main["SyncServer"] is { } server && server.Type != JTokenType.String) throw Invalid();
        foreach(var p in main.Properties())
            if(IsAccess(p.Name) && p.Name is not ("AutoPairPrefs" or "CodePins")) {
                if(p.Name is "PairEmotes" or "AnimSync") {
                    if(p.Value.Type != JTokenType.Integer || (long)p.Value is < 0 or > 2) throw Invalid();
                } else if(p.Name is "DefThrowOk" or "DefFluidsOk") {
                    if(p.Value.Type is not (JTokenType.Boolean or JTokenType.Null)) throw Invalid();
                } else if(p.Value.Type != JTokenType.Boolean) throw Invalid();
            }
        if(main["AutoPairPrefs"] != null) ValidatePairs(main["AutoPairPrefs"], "Ident");
        if(main["CodePins"] is { } pins) {
            if(pins is not JObject map) throw Invalid();
            foreach(var p in map.Properties()) {
                if(p.Name == "$type" && p.Value.Type == JTokenType.String) continue;
                if(p.Value is not JObject pin || pin["Uid"]?.Type != JTokenType.String ||
                   string.IsNullOrWhiteSpace((string?)pin["Uid"]) || pin["Seen"]?.Type is not (JTokenType.String or JTokenType.Date)) throw Invalid();
            }
        }
        if(Owner(main) != 0 && (main["SyncKey"] == null || main["SyncPairs"] == null)) throw Invalid();
        if(main["Version"] is { } version && version.Type != JTokenType.Integer) throw Invalid();
        Embedded(main);
        return Decode<T>(main);
    }
}
