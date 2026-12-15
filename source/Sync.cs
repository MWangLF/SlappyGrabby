using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Someone you added by their sync code.</summary>
[Serializable]
/// <summary>Your choices for one auto pair (by their character - kept for next time you meet).</summary>
public sealed class AutoPairPref {
    public string Ident = string.Empty;  // their character's hash
    public string Name = string.Empty;   // (as last seen - for the list)
    public bool Paused;                  // not auto-paired with them
    public bool HandsOk;                 // whitelisted for walking hand in hand (no asking) - like a pair's
    public bool LeashOk;                 // whitelisted to put you on their leashes (no asking) - like a pair's
    public bool KissOk;                  // whitelisted to kiss you (no asking)
    public bool CarryOk;                 // whitelisted to pick you up and carry you (no asking)
    public bool TouchOk = true;          // their grabs and slaps on you are shown (off: not - their hand holding / leash asks as ever)
    public bool UndressOk;               // they can take your clothes off (the undress key) without you being asked
    public bool DpsOk;                   // DPS with you (their /slappy pussy | butthole | mouth) without you being asked
}

/// <summary>One of your characters' sync: its own secret (its own code) and its own pairs.</summary>
[Serializable]
public sealed class CharacterSync {
    public string Key = string.Empty;
    public List<SyncPair> Pairs = new();
}

/// <summary>A character's sync code as first seen - and when last.</summary>
[Serializable]
public sealed class CodePin {
    public string Uid = string.Empty;
    public DateTime Seen;
}

public sealed class SyncPair {
    public string Uid = string.Empty;
    public string Note = string.Empty;
    public bool HandsOk;                 // whitelisted for walking hand in hand (your yes - they still give theirs)
    public bool LeashOk;
    public bool KissOk;                  // whitelisted to kiss you (no asking)
    public bool CarryOk;                 // whitelisted to pick you up and carry you (no asking)
    public bool TouchOk = true;          // their grabs and slaps on you are shown (off: not)
    public bool UndressOk;               // they can take your clothes off (the undress key) without you being asked
    public bool DpsOk;                   // DPS with you (their /slappy pussy | butthole | mouth) without you being asked
    public bool Paused;                  // paused: not paired for now (the server isn't told about them) - kept in the list                 // whitelisted to put you on their leashes (yours only - not both ways)
}

/// <summary>
/// Sync: a connection to the relay server. Players who add each other's sync code are paired; the server tells each
/// one when the other is connected and where (only to pairs), and passes on what each one's hands hold (RemoteHands.cs).
/// </summary>
public sealed partial class Plugin {
    private volatile SyncEndpoint? syncEndpoint;
    private SyncEndpoint? draftEndpoint;
    private string syncServerDraft = string.Empty;
    private string SyncStatus => syncEndpoint == null ? "同步服务器地址无效" : sync?.Status ?? "等待你的角色";

    private SyncClient? sync;
    private string syncUid = string.Empty;                       // ours, from the server
    private string syncProblem = string.Empty;
    private readonly Dictionary<string, PeerInfo> syncPeers = new();
    private string lastHere = string.Empty;
    private DateTime hereAt, hereSentAt, identsAt;
    private readonly HashSet<string> badStateSaid = new();

    private sealed class PeerInfo {
        public bool Online;
        public string Ident = string.Empty, Zone = string.Empty;
    }

    /// <summary>Every frame (UI thread): connect / disconnect as the setting says, handle what the server sent.</summary>
    private void UpdateSync() {
        if(!config.SyncEnabled) {
            if(sync != null) StopSync();
            return;
        }
        // (the code is the character's: none logged in - not connected; another one - their own code and pairs)
        var character = LocalCharacterId();
        if(character == 0) { if(sync != null) StopSync(); return; }
        if(SwitchSyncCharacter(character) && sync != null) StopSync();
        if(character != syncFileFor) {
            // (its own file first: written only by the game this character's logged in on - with the game open twice,
            // the other one saving the shared settings can't take this one's code away)
            var before = config.SyncKey;
            if(ReadSyncFile(character) is { Key.Length: > 0 } own) { config.SyncKey = own.Key; config.SyncPairs = own.Pairs ?? new List<SyncPair>(); }
            syncFileFor = character;
            syncFileWritten = string.Empty;
            WriteSyncFile();
            if(sync != null && config.SyncKey != before) StopSync();
        }
        if(sync == null) {
            var endpoint = syncEndpoint;
            if(endpoint == null) return;
            if(string.IsNullOrEmpty(config.SyncKey)) { config.SyncKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)); Save(); }
            sync = new SyncClient();
            sync.Start(endpoint, config.SyncKey);
        }
        var pending = Math.Min(200, sync.Inbox.Count);
        if(pending > 0 || remotes.Count > 0 || (DateTime.UtcNow - identsAt).TotalSeconds > 0.25) {
            identsAt = DateTime.UtcNow;
            RefreshIdents();
        }
        while(pending-- > 0 && sync.Inbox.TryDequeue(out var message)) HandleSync(message);
        UpdateAutoPairs();
        RetryAutoHeld();
        UpdateRemotes();
        SendHands();
        // where we are: now and then, and whenever it changes
        // (and again every 30 s unchanged: the server takes zone / character changes only so often - one it didn't take
        // goes in then. Not while loading: you're still who / where you were)
        if(syncUid.Length > 0 && Objects.LocalPlayer != null && (DateTime.UtcNow - hereAt).TotalSeconds > 1) {
            hereAt = DateTime.UtcNow;
            var here = HereMessage();
            if(here != lastHere || (DateTime.UtcNow - hereSentAt).TotalSeconds > 30) {
                var moved = here != lastHere;
                if(moved) Log.Warning($"[sync] you are here: {here}");
                lastHere = here;
                hereSentAt = DateTime.UtcNow;
                sync.Send(here);
                // (somewhere new: the server forgets what you'd sent for the old place - sent again, after this, so the
                // pairs here have it without waiting for something of yours to change)
                // (and with the 30 s repeat too: a zone change the server didn't take then takes now - and needs it again)
                lastSentState = string.Empty;
            }
        }
    }

    /// <summary>The character logged in (its content id - the same across renames / world visits); 0: none.</summary>
    private static unsafe ulong LocalCharacterId() {
        if(Objects.LocalPlayer == null) return 0;
        var state = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState.Instance();
        return state != null && state->IsLoaded ? state->ContentId : 0;
    }

    private ulong syncFileFor;
    private string syncFileWritten = string.Empty;
    private string SyncFileOf(ulong character) => System.IO.Path.Combine(Interface.GetPluginConfigDirectory(), "sync", character.ToString() + ".json");
    private static readonly JsonSerializerOptions SyncFileJson = new() { IncludeFields = true };

    private CharacterSync? ReadSyncFile(ulong character) {
        try {
            var path = SyncFileOf(character);
            if(!System.IO.File.Exists(path)) return null;
            return JsonSerializer.Deserialize<CharacterSync>(System.IO.File.ReadAllText(path), SyncFileJson);
        } catch(Exception ex) { Log.Warning($"[sync] couldn't read this character's sync file: {ex.Message}"); return null; }
    }

    /// <summary>(With every save) this character's code and pairs in its own file - only when they changed.</summary>
    private void WriteSyncFile() {
        if(syncFileFor == 0 || syncFileFor != config.SyncOwner || config.SyncKey.Length == 0) return;
        try {
            var text = JsonSerializer.Serialize(new CharacterSync { Key = config.SyncKey, Pairs = config.SyncPairs }, SyncFileJson);
            if(text == syncFileWritten) return;
            var path = SyncFileOf(syncFileFor);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            System.IO.File.WriteAllText(temp, text);
            System.IO.File.Move(temp, path, true);
            syncFileWritten = text;
        } catch(Exception ex) { Log.Warning($"[sync] couldn't write this character's sync file: {ex.Message}"); }
    }

    /// <summary>The sync code and pairs of this character in config.SyncKey / SyncPairs (the last one's put away) -
    /// true if they changed. The first character you log in with keeps the code from before codes were per character.</summary>
    private bool SwitchSyncCharacter(ulong character) {
        if(config.SyncOwner == character) return false;
        if(config.SyncOwner == 0) {
            config.SyncOwner = character;
            Save();
            Log.Warning("[sync] this character keeps the sync code from before (codes are per character now)");
            return false;
        }
        config.CharacterSyncs[config.SyncOwner.ToString()] = new CharacterSync { Key = config.SyncKey, Pairs = config.SyncPairs };
        var mine = config.CharacterSyncs.TryGetValue(character.ToString(), out var kept) ? kept : new CharacterSync();
        config.CharacterSyncs.Remove(character.ToString());
        config.SyncKey = mine.Key;
        config.SyncPairs = mine.Pairs ?? new List<SyncPair>();
        config.SyncOwner = character;
        Save();
        Log.Warning($"[sync] another character - its own sync code ({config.SyncPairs.Count} pairs)");
        return true;
    }

    /// <summary>A pair says they're this character: taken if it's the code first seen on them (or one you added after
    /// removing that one) - else not (someone else claiming to be them), said once.</summary>
    private string PinnedIdent(string uid, string ident) {
        if(ident.Length == 0 || uid.Length == 0) return ident;
        // (nobody else is your own character: a pair saying so isn't taken - their hands would be drawn as yours)
        if(ident == MyIdent()) {
            if(pinSaid.Add(uid + ident)) Log.Warning($"[sync] {uid} says they're your own character - not taken");
            return string.Empty;
        }
        var now = DateTime.UtcNow;
        if(config.CodePins.TryGetValue(ident, out var pin) && pin.Uid != uid && (now - pin.Seen).TotalDays < PinDays) {
            // (a friend's new code: you added the new one and the old one isn't in your list any more)
            var added = config.SyncPairs.Any(p => p.Uid == uid) && !config.SyncPairs.Any(p => p.Uid == pin.Uid);
            // (the old code gone quiet on them - reset the plugin, reinstalled, another PC: the new one's theirs now. Only
            // two codes on the one character at once - one of them pretending - is turned away)
            var oldStill = pinActive.TryGetValue(ident, out var active) && active.Uid == pin.Uid && (now - active.At).TotalSeconds < PinQuietSeconds;
            if(!added && !oldStill) {
                Log.Warning($"[sync] {uid} takes over a character first seen with another code ({pin.Uid}), quiet for a while - taken");
                added = true;
            }
            if(!added) {
                if(pinSaid.Add(uid + ident)) {
                    Log.Warning($"[sync] {uid} says they're a character first seen with another code ({pin.Uid}) - not taken");
                    Say("[Slappy & Grabby] 有人声称是某个角色但同步码不符——已忽略。");
                }
                return string.Empty;
            }
        }
        if(pinActive.Count > 3000) pinActive.Clear();
        pinActive[ident] = (uid, now);
        if(pin == null || pin.Uid != uid || (now - pin.Seen).TotalDays > 1) {
            config.CodePins[ident] = new CodePin { Uid = uid, Seen = now };
            if(config.CodePins.Count > 3000)
                foreach(var old in config.CodePins.OrderBy(p => p.Value.Seen).Take(500).Select(p => p.Key).ToList()) config.CodePins.Remove(old);
            Save();
        }
        return ident;
    }

    private const double PinDays = 90;   // (a character not seen this long: their code may be claimed afresh)
    private readonly HashSet<string> pinSaid = new();
    private const double PinQuietSeconds = 120;   // (the code a character's pinned to, last heard this long ago: another may take it over)
    private readonly Dictionary<string, (string Uid, DateTime At)> pinActive = new();   // (who last spoke as each character, and when - this session)

    private void StopSync() {
        sync?.Dispose();
        sync = null;
        ResetSyncSession();
    }

    private void ResetSyncSession() {
        syncUid = string.Empty;
        lastHere = lastSentState = string.Empty;
        syncPeers.Clear();
        DropAllRemotes();
        SayAutoOff();
    }
    
    private static bool ValidSyncUid(string uid) {
        if(uid.Length != 10) return false;
        foreach(var c in uid)
            if(c is 'I' or 'O' || c is not (>= 'A' and <= 'Z' or >= '2' and <= '9')) return false;
        return true;
    }

    private enum PairAccess { None, Direct, Auto }

    private PairAccess SenderAccess(string uid) {
        if(!config.Enabled || !config.SyncEnabled || syncUid.Length == 0 || uid == syncUid || !ValidSyncUid(uid)) return PairAccess.None;
        var direct = false;
        foreach(var pair in config.SyncPairs) {
            if(pair.Uid != uid) continue;
            if(pair.Paused) return PairAccess.None;
            direct = true;
        }
        if(direct) return PairAccess.Direct;
        return config.AutoPair && autoPairUids.Contains(uid) ? PairAccess.Auto : PairAccess.None;
    }
    
    private bool TryGetAuthorizedOwner(string uid, out nint owner) {
        owner = 0;
        var access = SenderAccess(uid);
        if(access == PairAccess.None || !syncPeers.TryGetValue(uid, out var peer) || !peer.Online ||
           peer.Ident.Length == 0 || !byIdent.TryGetValue(peer.Ident, out var actor) || actor == 0) return false;
        if(access == PairAccess.Auto && !IsLocalAutoPair(peer.Ident, actor)) return false;
        owner = actor;
        return true;
    }

    private void ForgetPeer(string uid) {
        syncPeers.Remove(uid);
        DropRemote(uid);
    }

    private void HandleSync(string text) {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(text); } catch(JsonException) { return; }
        using(doc) {
            var root = doc.RootElement;
            if(root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.String) return;
            switch(t.GetString()) {
                case "_closed":
                    Log.Warning("[sync] disconnected");
                    ResetSyncSession();
                    break;
                case "welcome":
                    ResetSyncSession();
                    var localUid = Str(root, "uid");
                    if(!ValidSyncUid(localUid)) break;
                    syncUid = localUid;
                    Log.Warning($"[sync] connected as {syncUid}");
                    syncProblem = string.Empty;
                    if(sync != null) sync.Status = "已连接";
                    SendPairs();
                    break;
                case "pairs":
                    if(root.TryGetProperty("pairs", out var pairs) && pairs.ValueKind == JsonValueKind.Array)
                        foreach(var pair in pairs.EnumerateArray()) {
                            if(pair.ValueKind != JsonValueKind.Object) continue;
                            var uid = Str(pair, "uid");
                            if(SenderAccess(uid) != PairAccess.Direct) continue;
                            var online = pair.TryGetProperty("online", out var on) && on.ValueKind == JsonValueKind.True;
                            if(online) Peer(uid).Online = true;
                            else ForgetPeer(uid);
                            Log.Warning($"[sync] pair {uid}: {(online ? "online" : "offline")}");
                        }
                    break;
                case "here": {
                    var uid = Str(root, "from");
                    var access = SenderAccess(uid);
                    if(access == PairAccess.None) break;
                    var ident = Str(root, "ident");
                    var zone = Str(root, "zone");
                    if(ident.Length != 24 || !ident.All(char.IsAsciiHexDigitUpper) ||
                       (access == PairAccess.Auto && (!byIdent.TryGetValue(ident, out var actor) || !IsLocalAutoPair(ident, actor))) ||
                       PinnedIdent(uid, ident).Length == 0) {
                        ForgetPeer(uid);
                        if(ident.Length == 24 && ident.All(char.IsAsciiHexDigitUpper)) AutoHold(uid, text, false);
                        break;
                    }
                    var peer = Peer(uid);
                    // (an auto pair just come in: where you are sent again, so theirs has you too - had yours come too early)
                    if(!peer.Online && access == PairAccess.Auto) hereAt = hereSentAt = DateTime.MinValue;
                    if(ident != peer.Ident || zone != peer.Zone) {
                        DropRemote(uid);
                        Log.Warning($"[sync] pair {uid} is here: zone {zone}, character {(byIdent.ContainsKey(ident) ? "around you" : "not around you")}");
                    }
                    peer.Online = true;
                    peer.Ident = ident;
                    peer.Zone = zone;
                    break;
                }
                case "gone": {
                    var uid = Str(root, "from");
                    if(syncPeers.ContainsKey(uid)) Log.Warning($"[sync] pair {uid} went offline");
                    autoPairUids.Remove(uid);
                    ForgetPeer(uid);
                    break;
                }
                case "state": {
                    var uid = Str(root, "from");
                    if(!TryGetAuthorizedOwner(uid, out var owner)) { DropRemote(uid); AutoHold(uid, text, true); break; }
                    try { ReceiveState(uid, owner, root); }
                    catch(Exception ex) when(ex is InvalidOperationException or FormatException or ArgumentException or OverflowException or KeyNotFoundException) {
                        if(badStateSaid.Add(uid)) Log.Warning($"[sync] pair {uid} sent something unreadable - skipped ({ex.Message})");
                    }
                    break;
                }
                case "autopairs":
                    ReceiveAutoPairs(root);
                    break;
                case "error":
                    syncProblem = Str(root, "msg");
                    Log.Warning($"[sync] server says: {syncProblem}");
                    break;
            }
        }
    }

    internal float layoutLeft, layoutWidth;

    /// <summary>How wide a pairs table can be from where it starts: to the card's inner right edge (the window's rows end at
    /// layoutLeft + layoutWidth; the card keeps its padding inside that) - and never past what the window has left.</summary>
    private float PairsTableWidth(float natural) {
        var avail = ImGui.GetContentRegionAvail().X;
        if(layoutWidth <= 0) return MathF.Min(natural, avail);
        var toEdge = layoutLeft + layoutWidth - ImGui.GetCursorPosX() - 12f * SettingsWindow.Scale;
        return MathF.Max(MathF.Min(toEdge, avail), 50f);
    }

    private float IconButtonWidth(FontAwesomeIcon icon) {
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(icon.ToIconString()).X;
        ImGui.PopFont();
        return width + ImGui.GetStyle().FramePadding.X * 2;
    }

    /// <summary>A small button with an icon (FontAwesome) on it - tinted, if a colour's given.</summary>
    private static bool IconButton(string id, Dalamud.Interface.FontAwesomeIcon icon, Vector4? tint = null) {
        ImGui.PushFont(Dalamud.Interface.UiBuilder.IconFont);
        if(tint is { } colour) ImGui.PushStyleColor(ImGuiCol.Text, colour);
        var clicked = ImGui.Button($"{icon.ToIconString()}##{id}");
        if(tint != null) ImGui.PopStyleColor();
        ImGui.PopFont();
        return clicked;
    }

    private PeerInfo Peer(string uid) {
        if(!syncPeers.TryGetValue(uid, out var peer)) syncPeers[uid] = peer = new PeerInfo();
        return peer;
    }

    // (text from the server / pairs: at most this long - an ident, a code, a key; nothing longer is ever sent)
    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: <= 200 } text ? text : string.Empty;

    private void SendPairs() {
        if(sync == null || syncUid.Length == 0) return;
        var uids = string.Join(",", config.SyncPairs.Where(p => !p.Paused).Select(p => "\"" + p.Uid + "\""));
        sync.Send("{\"t\":\"pairs\",\"uids\":[" + uids + "]}");
    }

    /// <summary>Who we are (a hash of the character, so pairs can find us among the players around them) and where.</summary>
    private string HereMessage() {
        var me = Objects.LocalPlayer;
        var ident = me == null ? string.Empty : CharacterIdent(me.Name.TextValue, me.HomeWorld.RowId);
        var zone = me == null ? string.Empty : $"{me.CurrentWorld.RowId}:{Client.TerritoryType}";
        return "{\"t\":\"here\",\"ident\":\"" + ident + "\",\"zone\":\"" + zone + "\"}";
    }

    internal static string CharacterIdent(string name, uint homeWorld) {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"slappygrabby-char:{name}@{homeWorld}"));
        return Convert.ToHexString(hash, 0, 12);
    }

    private static string FormatUid(string uid) => uid.Length == 10 ? uid[..5] + "-" + uid[5..] : uid;

    private static string CleanUid(string text) {
        var clean = new string(text.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
        return ValidSyncUid(clean) ? clean : string.Empty;
    }

    // ------------------------------------------------------------------ the settings section

    private string addPairText = string.Empty;
    private string addPairProblem = string.Empty;

    /// <summary>(Dev window:) how walking with pairs works - toggles, sliders, the server.</summary>
    private bool DrawSyncDevSettings() {
        var changed = false;
        if(ImGui.Checkbox("跟随牵我手的配对玩家", ref config.FollowWhenLed)) changed = true;
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("牵着你的配对玩家走开时，由游戏自带的 /follow 跟着对方。");
        if(ImGui.Checkbox("与牵我手的配对玩家一起走（代替 /follow）", ref config.WalkWithPair)) changed = true;
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("配对玩家牵着你走时：你的角色会通过游戏自带的移动输入走在对方身边。");
        if(ImGui.Checkbox("牵手时缓步走", ref config.WalkWhenHolding)) changed = true;
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("牵着别人时：自动开启走路模式（松手后恢复原状）。");
        var width = 200 * UiScale;
        var trail = config.LeadTrail * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("落后距离", ref trail, 0f, 100f, "%.0f%%")) { config.LeadTrail = trail / 100f; changed = true; }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("你牵着的人走起来之后，离你肩膀多远跟在后面。");
        var start = config.LeadStart * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("起步追赶量", ref start, 0f, 100f, "%.0f%%")) { config.LeadStart = start / 100f; changed = true; }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("你起步时对方初始的落后量和拖拽感。");
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("追赶时间", ref config.LeadSettle, 0.2f, 8f, "%.1f 秒")) changed = true;
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("从起步追赶量过渡到正常落后 / 拖拽需要多久。");
        var drag = config.LeadDrag * 100f;
        ImGui.SetNextItemWidth(width);
        if(ImGui.SliderFloat("拖拽感", ref drag, 0f, 100f, "%.0f%%")) { config.LeadDrag = drag / 100f; changed = true; }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("对方跟随你的步伐有多迟钝。");
        if(ImGui.Checkbox("与我同行的配对玩家：使用对方真实角色（被牵引定位，并非复制体）", ref config.RealPairs)) changed = true;
        ImGui.BeginDisabled(config.RealPairs);
        if(ImGui.Checkbox("把我牵着的配对玩家显示为复制体（更平滑）", ref config.PairCopies)) changed = true;
        ImGui.EndDisabled();
        if(ImGui.Checkbox("行走时保持朝向（横移 / 后退）", ref config.MatchFacing)) changed = true;
        ImGui.Spacing();
        ImGui.TextDisabled("服务器");
        ImGui.SetNextItemWidth(-1);
        if(ImGui.InputTextWithHint("##syncserver", SyncEndpoint.DefaultServer, ref syncServerDraft, SyncEndpoint.MaxLength))
            draftEndpoint = SyncEndpoint.Parse(syncServerDraft);
        ImGui.TextWrapped("留空即使用默认服务器。请仅使用你信任的中继服务器，它会收到你的同步密钥。");
        if(draftEndpoint == null) ImGui.TextWrapped(SyncEndpoint.InvalidServer);
        else if(ImGui.Button("应用并重新连接")) {
            StopSync();
            config.SyncServer = syncServerDraft;
            syncEndpoint = draftEndpoint;
            syncProblem = string.Empty;
            onlineAskedAt = DateTime.MinValue;
            onlineText = "...";
            changed = true;
        }
        return changed;
    }

    private string pairSearch = string.Empty, pairNoteDraft = string.Empty;
    private string expandedPair = string.Empty;
    private bool addingPair, directOpen = true, nearbyOpen, configuredOpen;
    private DateTime codeCopiedUntil;

    // The settings window keeps this switch next to Stop All, outside the scrolling list.
    private bool DrawSyncAutoSwitch() {
        ImGui.TextColored(UiTheme.TextMuted, "自动配对");
        ImGui.SameLine(0, MathF.Round(8f * UiScale));
        var changed = UiTheme.Switch("syncAuto", ref config.AutoPair);
        if(changed) SayAutoOff();
        UiTheme.Hint("双方都开启后，附近通过 Lightless、Snowcloak 或 PlayerSync 同步的玩家会自动配对。\n不会加入直接配对列表。离开附近或关闭此开关后，自动配对结束。");
        return changed;
    }

    private static bool SyncIcon(string id, FontAwesomeIcon icon, string tip, Vector4 color) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var size = new Vector2(MathF.Round(24f * UiScale));
        var clicked = ImGui.InvisibleButton("##" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        if(hovered || down)
            UiTheme.DrawBevelBox(draw, at, at + size, down ? UiTheme.AccentSoft : UiTheme.TileHover, Vector4.Zero, UiTheme.ControlRounding, down, shadow: false, hovered: hovered);
        UiTheme.DrawIcon(draw, icon, at + size * 0.5f, hovered ? UiTheme.Text : color);
        UiTheme.Hint(tip);
        return clicked;
    }

    private bool DrawSyncSettings() {
        var s = UiScale;
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var left = ImGui.GetCursorPosX();
        var status = config.SyncEnabled ? SyncStatus : "未连接";
        var statusLabel = ImGui.CalcTextSize(status).X + 44f * s <= width ? status : "同步";
        var statusWidth = ImGui.CalcTextSize(statusLabel).X + 44f * s;
        var code = syncUid.Length > 0 ? FormatUid(syncUid) : "连接后显示";
        var codeWidth = ImGui.CalcTextSize(code).X + (syncUid.Length > 0 ? 30f * s : 0f);
        var labelWidth = ImGui.CalcTextSize("我的同步码").X + 10f * s;

        using(UiTheme.Card("sync_status_card", config.PurpleTheme, 12f)) {
            width = MathF.Floor(UiTheme.InnerAvailWidth);
            left = ImGui.GetCursorPosX();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(UiTheme.TextMuted, "我的同步码");
            UiTheme.Hint("每个角色都有自己的同步码和配对列表。");
            if(labelWidth + codeWidth <= width) ImGui.SameLine(0, MathF.Round(8f * s));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(syncUid.Length > 0 ? UiTheme.Text : UiTheme.TextMuted, code);
            if(syncUid.Length > 0) {
                ImGui.SameLine(0, MathF.Round(4f * s));
                var copied = DateTime.UtcNow < codeCopiedUntil;
                if(SyncIcon("copy", copied ? FontAwesomeIcon.Check : FontAwesomeIcon.Copy, copied ? "已复制" : "复制同步码", copied ? UiTheme.Success : UiTheme.Highlight)) {
                    ImGui.SetClipboardText(code);
                    codeCopiedUntil = DateTime.UtcNow.AddSeconds(1.5);
                }
            }
            if(labelWidth + codeWidth + statusWidth + 8f * s <= width) ImGui.SameLine();
            ImGui.SetCursorPosX(left + MathF.Max(0f, width - statusWidth));
            ImGui.TextColored(!config.SyncEnabled ? UiTheme.TextMuted : status == "已连接" ? UiTheme.Success : UiTheme.Warning, statusLabel);
            ImGui.SameLine(0, MathF.Round(8f * s));
            var swChanged = UiTheme.Switch("syncEnabled", ref config.SyncEnabled);
            if(swChanged && !config.SyncEnabled) StopSync();
            UiTheme.Hint("连接同步后，你和配对玩家可以看到彼此的互动。关闭后只有自己能看到。\n" + status);
            if(walkProblem.Length > 0) ImGui.TextColored(UiTheme.Danger, walkProblem);
            if(!config.SyncEnabled) return swChanged;
            if(statusLabel != status) ImGui.TextWrapped(status);
            if(syncProblem.Length > 0) {
                ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Danger);
                ImGui.PushTextWrapPos(0);
                ImGui.TextUnformatted(syncProblem);
                ImGui.PopTextWrapPos();
                ImGui.PopStyleColor();
            }
            // Capture swChanged outside card
            syncToggleChanged = swChanged;
        }
        var changed = syncToggleChanged;
        syncToggleChanged = false;
        width = MathF.Floor(UiTheme.InnerAvailWidth);

        ImGui.Spacing();
        var buttonWidth = MathF.Round(MathF.Max(96f * s, ImGui.CalcTextSize("添加配对").X + 34f * s));
        var fieldWidth = MathF.Max(120f * s, width - buttonWidth - MathF.Round(8f * s));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(24f * s), MathF.Round(5f * s)));
        var start = UiTheme.Snap(ImGui.GetCursorScreenPos());
        ImGui.SetNextItemWidth(fieldWidth);
        ImGui.InputTextWithHint("##pairsearch", "搜索名字、备注或同步码", ref pairSearch, 60);
        var height = ImGui.GetFrameHeight();
        ImGui.PopStyleVar();
        UiTheme.DrawIcon(ImGui.GetWindowDrawList(), FontAwesomeIcon.Search, start + new Vector2(MathF.Round(12f * s), height * 0.5f), UiTheme.TextMuted);
        ImGui.SameLine(0, MathF.Round(8f * s));
        if(UiTheme.SoftButton("toggleAdd", addingPair ? "收起" : "添加配对", addingPair ? FontAwesomeIcon.Minus : FontAwesomeIcon.Plus,
            buttonWidth, height, primary: !addingPair)) {
            addingPair = !addingPair;
            addPairProblem = string.Empty;
        }
        UiTheme.Collapsible("sync_add_pair", addingPair, () => { changed |= DrawAddPair(); });
        ImGui.Spacing();
        changed |= DrawSyncRoster();
        return changed;
    }

    private bool syncToggleChanged;

    private bool DrawAddPair() {
        var changed = false;
        using var card = UiTheme.Card("addPair", UiTheme.CurrentDark);
        ImGui.TextColored(UiTheme.TextMuted, "双方互相添加同步码后即可配对。");
        var width = UiTheme.InnerAvailWidth;
        var buttonWidth = MathF.Round(ImGui.CalcTextSize("确认添加").X + 24f * UiScale);
        ImGui.SetNextItemWidth(MathF.Max(120f * UiScale, width - buttonWidth - ImGui.GetStyle().ItemSpacing.X));
        var enter = ImGui.InputTextWithHint("##addpair", "XXXXX-XXXXX", ref addPairText, 16, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if(UiTheme.SoftButton("submit", "确认添加", width: buttonWidth) || enter) {
            var uid = CleanUid(addPairText);
            if(uid.Length == 0) addPairProblem = "这不是同步码（10 位字母 / 数字）。";
            else if(uid == syncUid) addPairProblem = "这是你自己的同步码。";
            else if(config.SyncPairs.Any(p => p.Uid == uid)) addPairProblem = "已经添加过了。";
            else if(config.SyncPairs.Count >= 200) addPairProblem = "配对数量已达上限（200）。";
            else {
                if(autoPairUids.Remove(uid)) ForgetPeer(uid);
                config.SyncPairs.Add(new SyncPair { Uid = uid, HandsOk = config.DefHandsOk, LeashOk = config.DefLeashOk, CarryOk = config.DefCarryOk, KissOk = config.DefKissOk, UndressOk = config.DefUndressOk, DpsOk = config.DefDpsOk, TouchOk = config.DefTouchOk });   // (starting from your defaults: the cog's Consent tab)
                addPairText = addPairProblem = pairSearch = string.Empty;
                addingPair = false;
                directOpen = true;
                changed = true;
                SendPairs();
            }
        }
        if(addPairProblem.Length > 0) ImGui.TextColored(UiTheme.Danger, addPairProblem);
        return changed;
    }

    private static bool SyncGroup(string title, string count, ref bool open, bool searching) {
        if(searching) {
            ImGui.TextUnformatted($"{title}   {count}");
            return true;
        }
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiTheme.AccentSoft);
        if(ImGui.Button($"{title}   {count}###{title}")) open = !open;
        ImGui.PopStyleColor(2);
        ImGui.SameLine(0, 0);
        if(SyncIcon(title, open ? FontAwesomeIcon.CaretDown : FontAwesomeIcon.CaretRight, open ? "收起" : "展开", UiTheme.TextMuted)) open = !open;
        return open;
    }

    private bool DrawSyncRoster() {
        var find = pairSearch.Trim();
        var searching = find.Length > 0;
        bool Match(string text) => text.Contains(find, StringComparison.OrdinalIgnoreCase);
        var direct = searching ? config.SyncPairs.FindAll(p => Match(p.Note) || Match(p.Uid) || Match(FormatUid(p.Uid))) : config.SyncPairs;
        var changed = false;
        if((!searching || direct.Count > 0) && SyncGroup("直接配对", direct.Count.ToString(), ref directOpen, searching)) {
            if(direct.Count == 0) ImGui.TextDisabled("还没有配对。点击“添加配对”输入好友的同步码。");
            SyncPair? remove = null;
            foreach(var pair in direct) {
                using var card = UiTheme.Card(pair.Uid, UiTheme.CurrentDark, 12);
                var name = string.IsNullOrWhiteSpace(pair.Note) ? FormatUid(pair.Uid) : pair.Note.Trim();
                var online = syncPeers.TryGetValue(pair.Uid, out var peer) && peer.Online;
                if(DrawPairHeader(pair.Uid, name, pair.Paused ? 1 : online ? 0 : 2, true)) {
                    pair.Paused = !pair.Paused;
                    if(pair.Paused) {
                        autoPairUids.Remove(pair.Uid);
                        DropRemote(pair.Uid);
                        if(peer != null) peer.Online = false;
                    } else ForgetPeer(pair.Uid);
                    SendPairs();
                    changed = true;
                }
                changed |= DrawPairMenu(pair, ref remove);
                UiTheme.Collapsible("pair_perm_" + pair.Uid, expandedPair == pair.Uid, () => {
                    var held = pair.HandsOk;
                    changed |= DrawPairPermissions(name, ref pair.HandsOk, ref pair.CarryOk, ref pair.KissOk, ref pair.LeashOk,
                        ref pair.TouchOk, ref pair.UndressOk, ref pair.DpsOk);
                    if(held && !pair.HandsOk) handsUnticked[pair.Uid] = DateTime.UtcNow;
                });
            }
            if(remove != null) {
                if(expandedPair == remove.Uid) expandedPair = string.Empty;
                config.SyncPairs.Remove(remove);
                autoPairUids.Remove(remove.Uid);
                ForgetPeer(remove.Uid);
                SendPairs();
                changed = true;
            }
        }
        if(!config.AutoPair) {
            if(searching && direct.Count == 0) ImGui.TextDisabled("没有匹配的配对。");
            return changed;
        }
        var rows = AutoRows();
        if(searching) {
            rows.RemoveAll(r => !Match(r.Name));
            if(direct.Count == 0 && rows.Count == 0) ImGui.TextDisabled("没有匹配的配对。");
        }
        ImGui.Spacing();
        if(!searching) ImGui.TextDisabled(autoFound.Count > 0 ? string.Join(" / ", autoFound.Distinct()) : "未找到同步插件");
        // Snapshot both groups before accepting input. An open editor stays in place while permissions change.
        var edited = expandedPair;
        var wasConfigured = expandedConfigured;
        foreach(var configured in new[] { false, true }) {
            var group = rows.FindAll(r => (edited == r.Ident ? wasConfigured : r.Set) == configured);
            if(group.Count == 0 && (searching || configured)) continue;
            var online = group.Count(r => r.Status == 0);
            ref var open = ref (configured ? ref configuredOpen : ref nearbyOpen);
            if(!SyncGroup(configured ? "已配置的自动配对" : "自动配对", $"{online}/{group.Count}", ref open, searching)) continue;
            if(group.Count == 0) ImGui.TextDisabled("附近没有开启自动配对的同步玩家。");
            foreach(var row in group) {
                using var card = UiTheme.Card(row.Ident, UiTheme.CurrentDark, 12);
                var paused = row.Status == 1;
                if(DrawPairHeader(row.Ident, row.Name, row.Status, row.Set, row.Address, configured)) {
                    AutoPrefMake(row.Ident, row.Name).Paused = !paused;
                    if(!paused) {
                        foreach(var uid in autoPairUids)
                            if(AutoOnly(uid) && syncPeers.TryGetValue(uid, out var peer) && peer.Ident == row.Ident) ForgetPeer(uid);
                    }
                    autoAskedAt = default;
                    changed = true;
                }
                if(row.Set) {
                    ImGui.SameLine(0, 4 * UiScale);
                    if(SyncIcon("forget", FontAwesomeIcon.Redo, "清除个人设置并取消暂停", UiTheme.TextMuted)) UiTheme.OpenPopup("forgetAuto");
                    if(ConfirmPairAction("forgetAuto", row.Name, "清除个人设置并取消暂停？", "清除")) {
                        config.AutoPairPrefs.RemoveAll(p => p.Ident == row.Ident);
                        if(expandedPair == row.Ident) expandedPair = string.Empty;
                        autoAskedAt = default;
                        changed = true;
                    }
                }
                UiTheme.Collapsible("auto_perm_" + row.Ident, expandedPair == row.Ident, () => {
                    // Drawing (including the closing animation) must not pin a copy of the defaults.
                    var pref = AutoPrefFor(row.Ident);
                    var hands = pref?.HandsOk ?? config.DefHandsOk;
                    var carry = pref?.CarryOk ?? config.DefCarryOk;
                    var kiss = pref?.KissOk ?? config.DefKissOk;
                    var leash = pref?.LeashOk ?? config.DefLeashOk;
                    var touch = pref?.TouchOk ?? config.DefTouchOk;
                    var undress = pref?.UndressOk ?? config.DefUndressOk;
                    var dps = pref?.DpsOk ?? config.DefDpsOk;
                    if(!DrawPairPermissions(row.Name, ref hands, ref carry, ref kiss, ref leash, ref touch, ref undress, ref dps)
                       || expandedPair != row.Ident) return;
                    pref = AutoPrefMake(row.Ident, row.Name);
                    pref.HandsOk = hands; pref.CarryOk = carry; pref.KissOk = kiss; pref.LeashOk = leash;
                    pref.TouchOk = touch; pref.UndressOk = undress; pref.DpsOk = dps;
                    changed = true;
                });
            }
        }
        return changed;
    }

    private bool expandedConfigured;

    // Returns only pause/resume. The caller owns the last action and the actual pairing state.
    private bool DrawPairHeader(string key, string name, int status, bool hasMore, nint address = 0, bool configured = false) {
        var s = UiScale;
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var left = ImGui.GetCursorPosX();
        var pos = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var actionWidth = MathF.Round(ImGui.CalcTextSize("授权").X + 34f * s);
        var iconSide = MathF.Round(24f * s);
        var buttons = actionWidth + (hasMore ? iconSide * 2 + 8f * s : iconSide + 4f * s);
        var label = status == 1 ? "已暂停" : status == 2 ? "离线" : "在线";
        var color = status == 1 ? UiTheme.Warning : status == 2 ? UiTheme.TextMuted : UiTheme.Success;
        var labelSize = ImGui.CalcTextSize(label);
        var nameSize = ImGui.CalcTextSize(name);
        var inline = width >= buttons + labelSize.X + 120f * s;
        var height = MathF.Round(26f * s);
        var identityWidth = inline ? width - buttons - MathF.Round(6f * s) : width;
        var nameWidth = MathF.Max(1f, identityWidth - labelSize.X - MathF.Round(52f * s));
        var avatarR = MathF.Round(12f * s);
        var center = pos + new Vector2(avatarR, height * 0.5f);
        var draw = ImGui.GetWindowDrawList();
        if(address != 0) {
            if(ImGui.InvisibleButton("##target", new Vector2(identityWidth, height)))
                foreach(var obj in Objects) if(obj.Address == address) { Targets.Target = obj; break; }
        } else ImGui.Dummy(new Vector2(identityWidth, height));
        UiTheme.Hint(address != 0 ? $"{name}\n点击选中对方" : key.Length == 10 ? $"{name}\n{FormatUid(key)}" : name);
        if(ImGui.IsItemVisible()) {
            draw.AddCircleFilled(center, avatarR, ImGui.GetColorU32(UiTheme.AccentSoft), 18);
            draw.AddCircle(center, avatarR, ImGui.GetColorU32(UiTheme.Border), 18, 1f);
            var first = name.Length == 0 ? "?" : System.Globalization.StringInfo.GetNextTextElement(name);
            draw.AddText(UiTheme.Snap(center - ImGui.CalcTextSize(first) * 0.5f), ImGui.GetColorU32(UiTheme.Highlight), first);
            var textAt = UiTheme.Snap(pos + new Vector2(avatarR * 2f + 8f * s, (height - nameSize.Y) * 0.5f));
            draw.PushClipRect(textAt, textAt + new Vector2(nameWidth, nameSize.Y + 2f), true);
            draw.AddText(textAt, ImGui.GetColorU32(UiTheme.Text), name);
            draw.PopClipRect();
            var dot = new Vector2(textAt.X + MathF.Min(nameWidth, nameSize.X) + MathF.Round(10f * s), center.Y);
            draw.AddCircleFilled(dot, MathF.Round(2.8f * s), ImGui.GetColorU32(color), 10);
            draw.AddText(UiTheme.Snap(dot + new Vector2(7f * s, -labelSize.Y * 0.5f)), ImGui.GetColorU32(color), label);
        }
        if(inline) ImGui.SameLine();
        ImGui.SetCursorPosX(left + MathF.Max(0f, width - buttons));
        var isExpanded = expandedPair == key;
        if(UiTheme.SoftButton("permissions", "授权", FontAwesomeIcon.ShieldAlt, actionWidth, height, primary: isExpanded)) {
            expandedPair = isExpanded ? string.Empty : key;
            expandedConfigured = configured;
        }
        UiTheme.Hint(isExpanded ? "收起个人授权" : "编辑个人授权");
        ImGui.SameLine(0, MathF.Round(4f * s));
        return SyncIcon("pause", status == 1 ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause,
            status == 1 ? "恢复配对" : "暂停配对，保留个人设置", UiTheme.TextMuted);
    }

    private bool DrawPairMenu(SyncPair pair, ref SyncPair? remove) {
        var changed = false;
        ImGui.SameLine(0, 4 * UiScale);
        if(SyncIcon("more", FontAwesomeIcon.EllipsisH, "同步码、备注和删除", UiTheme.TextMuted)) {
            pairNoteDraft = pair.Note;
            UiTheme.OpenPopup("pairMenu");
        }
        var deleting = false;
        if(UiTheme.BeginPopup("pairMenu", 230f * UiScale)) {
            ImGui.TextUnformatted(FormatUid(pair.Uid));
            ImGui.SameLine();
            if(SyncIcon("copyPeer", FontAwesomeIcon.Copy, "复制对方的同步码", UiTheme.Accent)) ImGui.SetClipboardText(FormatUid(pair.Uid));
            ImGui.SetNextItemWidth(210 * UiScale);
            var enter = ImGui.InputTextWithHint("##note", "名字 / 备注", ref pairNoteDraft, 40, ImGuiInputTextFlags.EnterReturnsTrue);
            if(UiTheme.SoftButton("saveNote", "保存备注", width: 210 * UiScale) || enter) {
                pair.Note = pairNoteDraft;
                changed = true;
                UiTheme.CloseCurrentPopup();
            }
            ImGui.Separator();
            if(UiTheme.SoftButton("remove", "删除配对", FontAwesomeIcon.Trash, 210 * UiScale, danger: true)) {
                deleting = true;
                UiTheme.CloseCurrentPopup();
            }
            UiTheme.EndPopup();
        }
        if(deleting) UiTheme.OpenPopup("removePair");
        var who = string.IsNullOrWhiteSpace(pair.Note) ? FormatUid(pair.Uid) : $"{pair.Note}   {FormatUid(pair.Uid)}";
        if(ConfirmPairAction("removePair", who, "删除配对后，需要重新互相添加同步码。", "删除")) remove = pair;
        return changed;
    }

    private static bool ConfirmPairAction(string id, string name, string message, string action) {
        if(!UiTheme.BeginPopup(id, 248f * UiScale)) return false;
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + 240 * UiScale);
        ImGui.TextUnformatted(name);
        ImGui.TextUnformatted(message);
        ImGui.PopTextWrapPos();
        ImGui.Spacing();
        if(UiTheme.SoftButton("cancel", "取消", width: 108 * UiScale)) UiTheme.CloseCurrentPopup();
        ImGui.SameLine();
        var confirmed = UiTheme.SoftButton("confirm", action, width: 108 * UiScale, danger: true);
        if(confirmed) UiTheme.CloseCurrentPopup();
        UiTheme.EndPopup();
        return confirmed;
    }

    private bool DrawPairPermissions(string name, ref bool hands, ref bool carry, ref bool kiss, ref bool leash,
        ref bool touch, ref bool undress, ref bool dps) {
        var s = UiScale;
        var width = UiTheme.InnerAvailWidth;
        var left = ImGui.GetCursorPosX();
        var pos = ImGui.GetCursorScreenPos() + new Vector2(0, 5 * s);
        ImGui.GetWindowDrawList().AddLine(pos, pos + new Vector2(width, 0), ImGui.GetColorU32(UiTheme.Border));
        ImGui.Dummy(new Vector2(0, 8 * s));
        var resetWidth = ImGui.CalcTextSize("恢复默认").X + 18 * s;
        var title = $"允许{name}直接进行的互动";
        if(ImGui.CalcTextSize(title).X + resetWidth + 8 * s > width) title = "允许的互动";
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(UiTheme.TextMuted, title);
        if(ImGui.CalcTextSize(title).X + resetWidth + 8 * s <= width) ImGui.SameLine();
        ImGui.SetCursorPosX(left + MathF.Max(0, width - resetWidth));
        if(UiTheme.SoftButton("defaults", "恢复默认", width: resetWidth, height: 28 * s)) UiTheme.OpenPopup("resetPermissions");
        var changed = ConfirmPairAction("resetPermissions", name, "将此人的七项授权恢复为你的默认设置？", "恢复");
        if(changed) {
            hands = config.DefHandsOk; carry = config.DefCarryOk; kiss = config.DefKissOk; leash = config.DefLeashOk;
            touch = config.DefTouchOk; undress = config.DefUndressOk; dps = config.DefDpsOk;
        }
        var cellWidth = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize("牵引绳").X + 10 * s;
        var columns = Math.Clamp((int)(width / cellWidth), 1, 4);
        var index = 0;
        void Permission(string label, string tip, ref bool value) {
            var column = index++ % columns;
            if(column != 0) {
                ImGui.SameLine();
                ImGui.SetCursorPosX(left + column * width / columns);
            }
            if(ImGui.Checkbox(label, ref value)) changed = true;
            ConsentTip(tip);
        }
        Permission("牵手", "Hands", ref hands);
        Permission("抱起", "Carry", ref carry);
        Permission("亲吻", "Kiss", ref kiss);
        Permission("牵引绳", "Leash", ref leash);
        Permission("触碰", "Touch", ref touch);
        Permission("脱衣", "Undress", ref undress);
        Permission("DPS", "DPS", ref dps);
        return changed;
    }

    // ------------------------------------------------------------------ the connection (its own thread)

    internal sealed class SyncClient : IDisposable {
        public volatile string Status = "连接中...";
        public readonly ConcurrentQueue<string> Inbox = new();
        private readonly ConcurrentQueue<string> outbox = new();
        private readonly SemaphoreSlim wake = new(0);
        private readonly CancellationTokenSource cancel = new();

        public void Start(SyncEndpoint endpoint, string key) => Task.Run(() => Loop(endpoint, key, cancel.Token));

        public void Send(string json) {
            if(outbox.Count > 256) return;
            outbox.Enqueue(json);
            wake.Release();
        }

        public void Dispose() {
            cancel.Cancel();
            Status = "关闭";
        }

        private async Task Loop(SyncEndpoint endpoint, string key, CancellationToken token) {
            using var transport = new System.Net.Http.HttpMessageInvoker(SyncEndpoint.CreateHandler());
            var wait = 2.0;
            while(!token.IsCancellationRequested) {
                using(var socket = new ClientWebSocket())
                using(var connection = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                    socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                    try {
                        Status = "连接中...";
                        using(var timeout = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                            timeout.CancelAfter(TimeSpan.FromSeconds(15));
                            await socket.ConnectAsync(endpoint.Socket, transport, timeout.Token);
                        }
                        var connectedAt = DateTime.UtcNow;
                        while(outbox.TryDequeue(out _)) { }          // anything queued while away is stale
                        Status = "登录中...";
                        await SendText(socket, "{\"t\":\"hello\",\"v\":1,\"key\":\"" + key + "\"}", token);
                        var receiving = Receive(socket, connection.Token);
                        var sending = SendQueued(socket, connection.Token);
                        // (dropped without a goodbye - Wi-Fi, sleep, Cloudflare: the error read and noted quietly, not left
                        // for the finalizer to shout about; we're back in a few seconds either way)
                        _ = receiving.ContinueWith(job => Log.Debug($"Sync connection dropped: {job.Exception?.GetBaseException().Message}"), TaskContinuationOptions.OnlyOnFaulted);
                        _ = sending.ContinueWith(job => Log.Debug($"Sync send stopped: {job.Exception?.GetBaseException().Message}"), TaskContinuationOptions.OnlyOnFaulted);
                        await Task.WhenAny(receiving, sending);
                        connection.Cancel();
                        // (it held a while: back quickly; closed on us straight away - refused, say: slower each time)
                        if((DateTime.UtcNow - connectedAt).TotalSeconds > 30) wait = 2;
                        try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
                    } catch(OperationCanceledException) when(token.IsCancellationRequested) {
                        break;
                    } catch(Exception ex) {
                        Log.Debug($"Sync connection: {ex.Message}");
                    }
                }
                Inbox.Enqueue("{\"t\":\"_closed\"}");
                if(token.IsCancellationRequested) break;
                var seconds = wait + Random.Shared.NextDouble() * wait;     // spread out, so everyone doesn't come back at once
                Status = $"未连接——{seconds:0} 秒后重试";
                try { await Task.Delay(TimeSpan.FromSeconds(seconds), token); } catch(OperationCanceledException) { break; }
                wait = Math.Min(wait * 2, 60);
            }
        }

        private async Task Receive(ClientWebSocket socket, CancellationToken token) {
            var buffer = new byte[16 * 1024];
            while(socket.State == WebSocketState.Open && !token.IsCancellationRequested) {
                var length = 0;
                WebSocketReceiveResult result;
                do {
                    if(length >= buffer.Length) return;
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), token);
                    if(result.MessageType == WebSocketMessageType.Close) return;
                    length += result.Count;
                } while(!result.EndOfMessage);
                if(result.MessageType == WebSocketMessageType.Text && Inbox.Count < 1000)
                    Inbox.Enqueue(Encoding.UTF8.GetString(buffer, 0, length));
            }
        }

        private async Task SendQueued(ClientWebSocket socket, CancellationToken token) {
            while(socket.State == WebSocketState.Open && !token.IsCancellationRequested) {
                await wake.WaitAsync(token);
                while(outbox.TryDequeue(out var message)) await SendText(socket, message, token);
            }
        }

        private static Task SendText(ClientWebSocket socket, string text, CancellationToken token) =>
            socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, token);
    }
}
