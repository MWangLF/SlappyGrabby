using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

// Toys (18+): your own toys buzz with what happens to you - a DPS's impacts and how deep it is, slaps. Through Buttplug.io:
// Intiface Central runs on this PC and talks to the toys over Bluetooth; ToyLink.cs talks to it, ToyMixer.cs works out
// the level. Only what you give or take reaches your toy - never anyone else's - and nothing of it is sent anywhere.
// Off unless turned on. Stopped by the plugin going off, logging out, unloading, the Stop button, the stop key and
// /slappy toys stop (those last three turn toys off too).
public sealed partial class Plugin {
    internal const string DefaultToysUrl = "ws://127.0.0.1:12345";
    private const float ToyPlapSeconds = 0.35f, ToySlapSeconds = 0.25f;
    private const double ToyDepthFresh = 0.2;   // (how deep it is: noted this long ago at most, or it's over)

    private ToyLink? toyLink;
    private readonly System.Collections.Generic.List<ToyLink> toyLinksClosing = new();   // (turned off / a new address: still stopping and saying goodbye)
    private enum ToyHit { Plap, Slap }
    // (an impact from the bone update, a slap - maybe from a hand landing: who to whom, how hard - sorted out on the UI side)
    private readonly ConcurrentQueue<(ToyHit Kind, nint From, nint On, float Size)> toyHits = new();
    // (how deep it's in - in you, yours in someone - from the bone update: this frame's deepest, and when)
    private int toyDepthFrame = -1;
    private float toyDepthTakenNow, toyDepthGivenNow;
    private volatile float toyDepthTaken, toyDepthGiven;
    private long toyDepthTicks;
    private bool toyStopWas;
    private string toyUrlEdit = string.Empty;
    private bool toyUrlEditing;

    /// <summary>(Anywhere) something that may buzz your toy - only yours count, which is worked out on the UI side.</summary>
    private void ToyHitNote(ToyHit kind, nint from, nint on, float size) {
        if(config.ToysOn && toyHits.Count < 64) toyHits.Enqueue((kind, from, on, size));
    }

    /// <summary>Whose toy it is: your own character - in GPose, your GPose copy (never the GPose target that grabs for
    /// you: what's done to them isn't done to you).</summary>
    private static Dalamud.Game.ClientState.Objects.Types.IGameObject? ToySelf() {
        var self = Objects.LocalPlayer;
        if(self == null || !Client.IsGPosing) return self;
        foreach(var obj in Objects)
            if(obj.ObjectIndex >= 200 && obj is Dalamud.Game.ClientState.Objects.Types.ICharacter && obj.Name.TextValue == self.Name.TextValue) return obj;
        return null;
    }

    /// <summary>(The bone update) how deep a shaft is in (0 to 1), noted if it's yours or in you.</summary>
    private void ToyDepthNote(nint from, nint on, float depth) {
        if(!config.ToysOn || ToySelf() is not { } me) return;
        if(toyDepthFrame != renderFrame) { toyDepthFrame = renderFrame; toyDepthTakenNow = toyDepthGivenNow = 0f; }
        if(on == me.Address) toyDepthTakenNow = MathF.Max(toyDepthTakenNow, depth);
        if(from == me.Address) toyDepthGivenNow = MathF.Max(toyDepthGivenNow, depth);
        toyDepthTaken = toyDepthTakenNow;
        toyDepthGiven = toyDepthGivenNow;
        Volatile.Write(ref toyDepthTicks, clock.ElapsedTicks);
    }

    /// <summary>Every frame (UI, the plugin on or off): connected while toys are on, the level handed to the link.</summary>
    private void UpdateToys() {
        toyLinksClosing.RemoveAll(old => old.Closed);
        if(!config.Enabled || !config.ToysOn) {
            CloseToyLink();
            toyHits.Clear();
            toyStopWas = true;   // (the stop key held as toys come on: not a press)
            return;
        }
        // (the stop key: not while it's being set - nor as it's let go of after)
        var down = config.ToysStopKey != 0 && ToyStopKeyDown();
        var pressed = down && !toyStopWas && CapturingKey == 0;
        toyStopWas = down || CapturingKey != 0;
        if(pressed) { ToysPanic("the stop key"); return; }
        config.ToysDevicesOff ??= new();
        var url = config.ToysUrl.Trim();
        if(toyLink != null && toyLink.Url != url) CloseToyLink();
        // (a new one only once the old has stopped its toys and let go - two clients at once don't mix)
        if(toyLink == null && toyLinksClosing.Count == 0) toyLink = new ToyLink(url, text => Log.Debug($"[toys] {text}"), config.ToysDevicesOff);
        if(toyLink == null) { toyHits.Clear(); return; }
        toyLink.SetMax(config.ToysMax);
        var me = ToySelf()?.Address ?? 0;
        while(toyHits.TryDequeue(out var hit)) {
            if(me == 0) continue;
            var taken = hit.On == me;
            var given = hit.From == me;
            if(hit.Kind == ToyHit.Plap) {
                var strength = MathF.Max(taken && config.ToysPlapsTaken ? config.ToysPlapsStrength : 0f, given && config.ToysPlapsGiven ? config.ToysPlapsStrength : 0f);
                if(strength > 0f) toyLink.Pulse(strength * (0.35f + 0.65f * MathF.Min(hit.Size / 1.5f, 1f)), ToyPlapSeconds);
            } else {
                var strength = MathF.Max(taken && config.ToysSlapsTaken ? config.ToysSlapsStrength : 0f, given && config.ToysSlapsGiven ? config.ToysSlapsStrength : 0f);
                if(strength > 0f) toyLink.Pulse(strength * Math.Clamp(0.7f * hit.Size, 0.2f, 1f), ToySlapSeconds);
            }
        }
        var steady = 0f;
        if((clock.ElapsedTicks - Volatile.Read(ref toyDepthTicks)) / (double)Stopwatch.Frequency < ToyDepthFresh) {
            if(config.ToysDepthTaken) steady = toyDepthTaken;
            if(config.ToysDepthGiven) steady = MathF.Max(steady, toyDepthGiven);
        }
        toyLink.SetSteady(steady * config.ToysDepthStrength);
    }

    /// <summary>The stop key: a panic key - whatever job, HUD layout or weapon the other keys are kept to.</summary>
    private bool ToyStopKeyDown() {
        var was = keysOff;
        keysOff = false;
        try { return ComboDown(config.ToysStopKey); }
        finally { keysOff = was; }
    }

    /// <summary>Every toy stopped now (toys stay on: they go again with what happens next).</summary>
    private void StopToys() {
        toyHits.Clear();
        toyLink?.StopAll();
    }

    /// <summary>The link stopped and let go of - on its own thread, kept till it's done.</summary>
    private void CloseToyLink() {
        if(toyLink == null) return;
        toyLink.Close(TimeSpan.Zero);
        toyLinksClosing.Add(toyLink);
        toyLink = null;
    }

    /// <summary>(Unloading) every link stopped and disconnected - waiting a second at most, for all of them together.</summary>
    private void ShutdownToys() {
        toyHits.Clear();
        CloseToyLink();
        var budget = Stopwatch.StartNew();
        foreach(var old in toyLinksClosing) {
            var left = TimeSpan.FromSeconds(1) - budget.Elapsed;
            try { old.Close(left > TimeSpan.Zero ? left : TimeSpan.FromMilliseconds(1)); } catch(Exception) { }
        }
        toyLinksClosing.Clear();
    }

    /// <summary>The Stop button, the stop key, /slappy toys stop: every toy stopped, and toys turned off.</summary>
    internal void ToysPanic(string why) {
        StopToys();
        Log.Debug($"[toys] stopped - {why}");
        if(config.ToysOn) { config.ToysOn = false; Save(); }
        Say("[Slappy & Grabby] 玩具已停止并关闭——输入 /slappy toys on 可重新开启。");
    }

    /// <summary>/slappy toys on | off | stop - false: not one of those.</summary>
    private bool ToysCommand(string what) {
        if(what.Equals("stop", StringComparison.OrdinalIgnoreCase)) { ToysPanic("/slappy toys stop"); return true; }
        if(what.Equals("on", StringComparison.OrdinalIgnoreCase)) {
            if(!config.ToysOn) { config.ToysOn = true; Save(); }
            Say($"[Slappy & Grabby] 玩具已开启——正在连接 Intiface Central（{config.ToysUrl}，请确保其正在运行且服务器已启动）。");
            return true;
        }
        if(what.Equals("off", StringComparison.OrdinalIgnoreCase)) {
            StopToys();
            if(config.ToysOn) { config.ToysOn = false; Save(); }
            Say("[Slappy & Grabby] 玩具已关闭。");
            return true;
        }
        return false;
    }

    /// <summary>The settings' Toys tab.</summary>
    internal bool DrawToys() {
        var changed = false;
        var scale = UiScale;
        var dark = config.PurpleTheme;
        ImGui.Spacing();
        {
            using var _ = UiTheme.Card("opt_toys_conn", dark);
            UiTheme.SectionHeader("玩具连接（Intiface Central）", dark, FontAwesomeIcon.Plug);
            if(ImGui.Checkbox("连接我的玩具（18+）##toyson", ref config.ToysOn)) { changed = true; if(!config.ToysOn) StopToys(); }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("你的玩具会随发生在你身上的互动震动——DPS 的撞击与深度、拍打。\n需要在本机运行 Intiface Central 并启动其服务器（intiface.com/central）。\n数据不会离开本机：只有你施加或承受的互动会传给你的玩具，不会发送到任何外部。");
            // (the address: taken once it's typed, not on every letter)
            if(!toyUrlEditing) toyUrlEdit = config.ToysUrl;
            var urlW = MathF.Min(240f * scale, MathF.Max(140f * scale, UiTheme.InnerAvailWidth - 150f * scale));
            ImGui.SetNextItemWidth(urlW);
            ImGui.InputText("Intiface Central 地址##toysurl", ref toyUrlEdit, 128);
            toyUrlEditing = ImGui.IsItemActive();
            if(ImGui.IsItemDeactivatedAfterEdit()) {
                var typed = toyUrlEdit.Trim();
                config.ToysUrl = typed.Length > 0 ? typed : DefaultToysUrl;
                changed = true;
            }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip($"Intiface Central 服务器地址——见其 Server 标签页。通常为 {DefaultToysUrl}");
            var link = toyLink;
            var connected = link is { Connected: true };
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled("状态：");
            ImGui.SameLine();
            if(link != null && connected) ImGui.TextColored(UiTheme.Success, link.Status);
            else if(config.ToysOn && config.Enabled) ImGui.TextColored(UiTheme.Warning, link?.Status ?? "连接中...");
            else ImGui.TextColored(UiTheme.TextMuted, "已关闭");
            ImGui.Spacing();
            // (stop: always there, and big)
            ImGui.PushStyleColor(ImGuiCol.Button, UiTheme.Danger);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiTheme.DangerHover);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiTheme.DangerActive);
            var stopH = ImGui.GetFrameHeight() * 1.45f;
            if(ImGui.Button("停止所有玩具##toysstop", new Vector2(150f * scale, stopH))) ToysPanic("the Stop button");
            ImGui.PopStyleColor(3);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("立即停止所有玩具并关闭玩具功能。\n也可使用停止快捷键（按键页）或 /slappy toys stop");
            ImGui.SameLine();
            ImGui.BeginDisabled(!connected);
            if(ImGui.Button("扫描##toysscan", new Vector2(0, stopH))) link?.Scan();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("重新搜索玩具——请先开启你的玩具。");
            ImGui.SameLine();
            if(ImGui.Button("测试##toystest", new Vector2(0, stopH))) link?.Pulse(1f, 0.5, 0.5);
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("以最大强度震动半秒。");
            ImGui.EndDisabled();
            // (the toys found: each ticked unless you've unticked it)
            if(link != null && connected) {
                ImGui.Spacing();
                var devices = link.Devices;
                if(devices.Length == 0) ImGui.TextDisabled("暂未找到玩具——请开启玩具后点击“扫描”。");
                foreach(var device in devices) {
                    var on = !config.ToysDevicesOff.Contains(device.Name);
                    if(ImGui.Checkbox($"{device.Shown}##toydevice{device.Name}", ref on)) {
                        if(on) config.ToysDevicesOff.Remove(device.Name); else config.ToysDevicesOff.Add(device.Name);
                        link.SetDevicesOff(config.ToysDevicesOff);
                        changed = true;
                    }
                    ImGui.SameLine();
                    ImGui.TextDisabled($"（{device.Motors} 个马达）");
                }
            }
        }
        ImGui.Spacing();
        {
            using var _ = UiTheme.Card("opt_toys_fx", dark);
            UiTheme.SectionHeader("震动强度与触发", dark, FontAwesomeIcon.Bolt);
            var innerW = UiTheme.InnerAvailWidth;
            var maxW = MathF.Min(220f * scale, MathF.Max(120f * scale, innerW - 90f * scale));
            ImGui.SetNextItemWidth(maxW);
            var most = Math.Clamp(config.ToysMax, 0f, 1f) * 100f;
            if(ImGui.SliderFloat("最大强度##toysmax", ref most, 0f, 100f, "%.0f%%")) { config.ToysMax = Math.Clamp(most / 100f, 0f, 1f); changed = true; }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("绝不超过此上限——下方各项强度均按其比例计算。");
            ImGui.Spacing();
            var takenX = 64f * scale;
            var givenX = 136f * scale;
            var sliderX = 208f * scale;
            var sliderW = MathF.Max(90f * scale, innerW - sliderX);
            bool Row(string name, string id, ref bool taken, ref bool given, ref float strength, string tip) {
                var rowChanged = false;
                var rowStart = ImGui.GetCursorPosX();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(name);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
                ImGui.SameLine(rowStart + takenX);
                rowChanged |= ImGui.Checkbox($"承受##toys{id}taken", ref taken);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("发生在你身上时触发。");
                ImGui.SameLine(rowStart + givenX);
                rowChanged |= ImGui.Checkbox($"施加##toys{id}given", ref given);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("你对别人施加时触发。");
                ImGui.SameLine(rowStart + sliderX);
                ImGui.SetNextItemWidth(sliderW);
                var percent = Math.Clamp(strength, 0f, 1f) * 100f;
                if(ImGui.SliderFloat($"##toys{id}strength", ref percent, 0f, 100f, "%.0f%%")) { strength = Math.Clamp(percent / 100f, 0f, 1f); rowChanged = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("强度（按最大强度的百分比）。");
                return rowChanged;
            }
            changed |= Row("撞击", "plaps", ref config.ToysPlapsTaken, ref config.ToysPlapsGiven, ref config.ToysPlapsStrength, "DPS 每次撞击震动一下——越用力越强。");
            changed |= Row("深度", "depth", ref config.ToysDepthTaken, ref config.ToysDepthGiven, ref config.ToysDepthStrength, "DPS 插入越深、持续震动越强。\n不含口部。");
            changed |= Row("拍打", "slaps", ref config.ToysSlapsTaken, ref config.ToysSlapsGiven, ref config.ToysSlapsStrength, "每次拍打震动一下。");
            ImGui.Spacing();
            ImGui.TextDisabled("仅响应与你有关的互动——不含他人。所有数据不会离开本机。");
        }
        return changed;
    }
}
