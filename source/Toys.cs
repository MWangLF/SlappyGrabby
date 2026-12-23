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
    // (each act's stroke, how far in, m - whoever's: from the bone update, hands from the UI side - and the UI side's own of each)
    private readonly ConcurrentDictionary<(nint From, nint On, int Which), (float In, long Ticks)> toyStrokesNoted = new();
    private readonly System.Collections.Generic.Dictionary<(nint From, nint On, int Which), ToyStroke> toyStrokes = new();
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
        if(toyPropHolders.TryGetValue(from, out var holder)) from = holder;   // (a toy from the Toys window: its holder's)
        if(toyDepthFrame != renderFrame) { toyDepthFrame = renderFrame; toyDepthTakenNow = toyDepthGivenNow = 0f; }
        if(on == me.Address) toyDepthTakenNow = MathF.Max(toyDepthTakenNow, depth);
        if(from == me.Address) toyDepthGivenNow = MathF.Max(toyDepthGivenNow, depth);
        toyDepthTaken = toyDepthTakenNow;
        toyDepthGiven = toyDepthGivenNow;
        Volatile.Write(ref toyDepthTicks, clock.ElapsedTicks);
    }

    /// <summary>(Anywhere) how far in an act's stroke is now (m) - sorted out on the UI side.</summary>
    private void ToyStrokeNote(nint from, nint on, int which, float metres) {
        if(!config.ToysOn) return;
        if(toyPropHolders.TryGetValue(from, out var holder)) from = holder;   // (a toy from the Toys window: its holder's)
        toyStrokesNoted[(from, on, which)] = (metres, clock.ElapsedTicks);
    }

    /// <summary>What's being done with you now, as strokes (0 out to 1 deep): the one a stroker goes with - in a hole, then a
    /// mouth, breasts, a hand; the first to start of two alike - and the strongest that isn't in a hole (that one's level is
    /// how deep it is).</summary>
    private (float Stroke, float Level) ToyStrokesNow(nint me) {
        var now = clock.Elapsed.TotalSeconds;
        var ticks = clock.ElapsedTicks;
        float stroke = 0f, level = 0f;
        var best = (Rank: int.MaxValue, Started: double.MaxValue);
        foreach(var (key, note) in toyStrokesNoted) {
            if((ticks - note.Ticks) / (double)Stopwatch.Frequency >= ToyDepthFresh) {
                toyStrokesNoted.TryRemove(key, out _);
                toyStrokes.Remove(key);
                continue;
            }
            var (from, on, which) = key;
            var hand = DpsHand(which);
            if(which == 2 ? !config.ToysDepthMouth : which == DpsTits ? !config.ToysDepthTits : hand && !config.ToysDepthHands) continue;
            // (a hand: only the one it's on feels it - done to them, with their shaft: either tick)
            var mine = hand ? from == me && (config.ToysDepthTaken || config.ToysDepthGiven) : on == me && config.ToysDepthTaken || from == me && config.ToysDepthGiven;
            if(!mine) continue;
            if(!toyStrokes.TryGetValue(key, out var run)) toyStrokes[key] = run = new ToyStroke(now);
            var at = run.Follow(note.In, now);
            if(!run.In) continue;   // (near, never in: not going)
            var rank = hand ? 3 : which == DpsTits ? 2 : which == 2 ? 1 : 0;
            if(rank > 0) level = MathF.Max(level, at);
            if(rank > best.Rank || rank == best.Rank && run.StartedAt >= best.Started) continue;
            best = (rank, run.StartedAt);
            stroke = at;
        }
        return (stroke, level);
    }

    /// <summary>Every frame (UI, the plugin on or off): connected while toys are on, the level handed to the link.</summary>
    private void UpdateToys() {
        toyLinksClosing.RemoveAll(old => old.Closed);
        if(!config.Enabled || !config.ToysOn) {
            CloseToyLink();
            toyHits.Clear();
            toyStrokesNoted.Clear();
            toyStrokes.Clear();
            toyStopWas = true;   // (the stop key held as toys come on: not a press)
            return;
        }
        // (the stop key: not while it's being set - nor as it's let go of after)
        var down = config.ToysStopKey != 0 && ToyStopKeyDown();
        var pressed = down && !toyStopWas && CapturingKey == 0;
        toyStopWas = down || CapturingKey != 0;
        if(pressed) { ToysPanic("the stop key"); return; }
        config.ToysDevicesOff ??= new();
        config.ToysRoutes ??= new();
        var url = config.ToysUrl.Trim();
        if(toyLink != null && toyLink.Url != url) CloseToyLink();
        // (a new one only once the old has stopped its toys and let go - two clients at once don't mix)
        if(toyLink == null && toyLinksClosing.Count == 0) toyLink = new ToyLink(url, text => Log.Debug($"[toys] {text}"), config.ToysDevicesOff, config.ToysRoutes);
        if(toyLink == null) { toyHits.Clear(); return; }
        toyLink.SetMax(config.ToysMax);
        var me = ToySelf()?.Address ?? 0;
        while(toyHits.TryDequeue(out var hit)) {
            if(me == 0) continue;
            var taken = hit.On == me;
            var given = hit.From == me;
            if(hit.Kind == ToyHit.Plap) {
                var strength = MathF.Max(taken && config.ToysPlapsTaken ? config.ToysPlapsStrength : 0f, given && config.ToysPlapsGiven ? config.ToysPlapsStrength : 0f);
                if(strength > 0f) toyLink.Pulse(ToyChannel.Impacts, strength * (0.35f + 0.65f * MathF.Min(hit.Size / 1.5f, 1f)), ToyPlapSeconds);
            } else {
                var strength = MathF.Max(taken && config.ToysSlapsTaken ? config.ToysSlapsStrength : 0f, given && config.ToysSlapsGiven ? config.ToysSlapsStrength : 0f);
                if(strength > 0f) toyLink.Pulse(ToyChannel.Slaps, strength * Math.Clamp(0.7f * hit.Size, 0.2f, 1f), ToySlapSeconds);
            }
        }
        // (how deep, and the strokes of a mouth, breasts, a hand: of the Depth row's strength for the level - a stroker: the stroke)
        var depth = 0f;
        if((clock.ElapsedTicks - Volatile.Read(ref toyDepthTicks)) / (double)Stopwatch.Frequency < ToyDepthFresh) {
            if(config.ToysDepthTaken) depth = toyDepthTaken;
            if(config.ToysDepthGiven) depth = MathF.Max(depth, toyDepthGiven);
        }
        // (a pair's toy remote on yours - RemoteToy.cs - and the wand: on you, yours on someone - ToyBox.cs)
        var remote = config.ToysRemoteTaken ? remoteToyFelt * Math.Clamp(config.ToysRemoteStrength, 0f, 1f) : 0f;
        if((clock.ElapsedTicks - Volatile.Read(ref wandToyTicks)) / (double)Stopwatch.Frequency < ToyDepthFresh)
            remote = MathF.Max(remote, MathF.Max(config.ToysWandTaken ? wandToyTaken : 0f, config.ToysWandGiven ? wandToyGiven : 0f) * Math.Clamp(config.ToysWandStrength, 0f, 1f));
        toyLink.SetRemote(remote);
        var (stroke, level) = me != 0 ? ToyStrokesNow(me) : default;
        toyLink.SetSteady(MathF.Max(depth, level) * config.ToysDepthStrength, stroke);
    }

    /// <summary>The stop key: a panic key - whatever job, HUD layout or weapon the other keys are kept to, and with the
    /// phone's aim key on the same modifier.</summary>
    private bool ToyStopKeyDown() {
        var (was, aim) = (keysOff, phoneAimClaim);
        keysOff = false;
        phoneAimClaim = 0;
        try { return ComboDown(config.ToysStopKey); }
        finally { keysOff = was; phoneAimClaim = aim; }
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

    /// <summary>Keep the stop button outside the scrolling connection and trigger controls.</summary>
    internal bool DrawToys() {
        var s = UiScale;
        var width = UiTheme.InnerAvailWidth;
        var stopW = MathF.Round(MathF.Max(126f * s, ImGui.CalcTextSize("停止所有玩具").X + 34f * s));
        var stopH = MathF.Round(MathF.Min(28f * s, MathF.Max(ImGui.GetTextLineHeight() + 6f * s,
            ImGui.GetContentRegionAvail().Y - ImGui.GetFrameHeight() - ImGui.GetStyle().ItemSpacing.Y)));
        var title = "玩具连接（18+）";
        if(width < ImGui.CalcTextSize(title).X + stopW + 8f * s) title = "玩具（18+）";
        var inline = width >= ImGui.CalcTextSize(title).X + stopW + 8f * s;
        if(inline) {
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            ImGui.GetWindowDrawList().AddText(new Vector2(at.X, MathF.Floor(at.Y + (stopH - ImGui.GetTextLineHeight()) * 0.5f)), ImGui.GetColorU32(UiTheme.Text), title);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + width - stopW);
        }
        if(UiTheme.SoftButton("toysstop", "停止所有玩具", FontAwesomeIcon.StopCircle, inline ? stopW : width, stopH, danger: true))
            ToysPanic("the Stop button");
        UiTheme.Hint("立即停止所有玩具并关闭玩具功能。\n也可使用停止快捷键（按键页）或 /slappy toys stop");

        var changed = false;
        var shadowPad = MathF.Round(8f * s);
        var bodyW = MathF.Floor(UiTheme.InnerAvailWidth);
        var bodyH = MathF.Max(20f, ImGui.GetContentRegionAvail().Y);
        if(UiTheme.BeginScrollArea("##toysBody", new Vector2(bodyW, bodyH), out _, shadowPad: shadowPad)) {
            if(!inline) ImGui.TextUnformatted("玩具连接（18+）");
            changed |= DrawToyConnection();
            ImGui.Spacing();
            changed |= DrawToyTriggers();
        }
        UiTheme.EndScrollArea();
        return changed;
    }

    private bool DrawToyConnection() {
        var changed = false;
        var scale = UiScale;
        var gap = 10 * scale;
        using(UiTheme.Card("opt_toys_conn", config.PurpleTheme, 12f)) {
            var width = UiTheme.InnerAvailWidth;
            var link = toyLink;
            var connected = link is { Connected: true };
            var status = connected ? link!.Status : config.ToysOn && config.Enabled ? link?.Status ?? "连接中..." : "已关闭";
            var color = connected ? UiTheme.Success : config.ToysOn && config.Enabled ? UiTheme.Warning : UiTheme.TextMuted;
            var header = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var title = "Intiface Central";
            var statusW = ImGui.CalcTextSize(status).X + 16f * scale;
            var switchX = width - 32f * scale;
            var draw = ImGui.GetWindowDrawList();
            var mid = MathF.Floor(header.Y + 9f * scale);
            var baseline = MathF.Floor(mid - ImGui.GetTextLineHeight() * 0.5f);
            draw.AddText(new Vector2(header.X, baseline), ImGui.GetColorU32(UiTheme.Text), title);
            var x = MathF.Floor(header.X + switchX - gap - statusW);
            draw.AddCircleFilled(new Vector2(x + 4f * scale, mid), MathF.Round(3f * scale), ImGui.GetColorU32(color), 10);
            draw.AddText(new Vector2(x + MathF.Round(14f * scale), baseline), ImGui.GetColorU32(color), status);
            ImGui.SetCursorScreenPos(header + new Vector2(switchX, 0f));
            if(UiTheme.Switch("toyson", ref config.ToysOn)) { changed = true; if(!config.ToysOn) StopToys(); }
            UiTheme.Hint("你的玩具会随发生在你身上的互动震动——DPS 的撞击与深度、拍打。\n需要在本机运行 Intiface Central 并启动其服务器（intiface.com/central）。\n数据不会离开本机：只有你施加或承受的互动会传给你的玩具，不会发送到任何外部。");
            ImGui.Spacing();

            // Commit the address only when editing ends.
            if(!toyUrlEditing) toyUrlEdit = config.ToysUrl;
            var buttonW = MathF.Round(ImGui.CalcTextSize("扫描").X + 38f * scale);
            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(7f * scale), MathF.Max(3f * scale, MathF.Round((26f * scale - ImGui.GetTextLineHeight()) * 0.5f))));
            ImGui.SetNextItemWidth(MathF.Max(140f * scale, width - 2 * (buttonW + gap)));
            ImGui.InputText("##toysurl", ref toyUrlEdit, 128);
            ImGui.PopStyleVar();
            toyUrlEditing = ImGui.IsItemActive();
            if(ImGui.IsItemDeactivatedAfterEdit()) {
                var typed = toyUrlEdit.Trim();
                config.ToysUrl = typed.Length > 0 ? typed : DefaultToysUrl;
                changed = true;
            }
            UiTheme.Hint($"Intiface Central 服务器地址——见其 Server 标签页。通常为 {DefaultToysUrl}");
            ImGui.SameLine(0, gap);
            ImGui.BeginDisabled(!connected);
            if(UiTheme.SoftButton("toysscan", "扫描", FontAwesomeIcon.Search, buttonW)) link?.Scan();
            UiTheme.Hint("重新搜索玩具——请先开启你的玩具。");
            ImGui.SameLine(0, gap);
            if(UiTheme.SoftButton("toystest", "测试", FontAwesomeIcon.Heartbeat, buttonW)) link?.Pulse(ToyChannel.Test, 1f, 0.5, 0.5);
            UiTheme.Hint("以最大强度震动半秒——伸缩器会伸缩一次。");
            ImGui.EndDisabled();
            // (the toys found: each ticked unless you've unticked it)
            if(link != null && connected) {
                ImGui.Spacing();
                var devices = link.Devices;
                if(devices.Length == 0) ImGui.TextDisabled("暂未找到玩具——请开启玩具后点击“扫描”。");
                for(var i = 0; i < devices.Length; i++) {
                    var device = devices[i];
                    var on = !config.ToysDevicesOff.Contains(device.Name);
                    var nameW = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(device.Shown).X;
                    var motors = device.Strokes ? (device.Motors == 1 ? "伸缩器" : $"{device.Motors} 个马达，含伸缩器") : $"{device.Motors} 个马达";
                    ImGui.PushID(i);
                    if(ImGui.Checkbox((nameW <= width ? device.Shown : "") + $"##toydevice{device.Name}", ref on)) {
                        if(on) config.ToysDevicesOff.Remove(device.Name); else config.ToysDevicesOff.Add(device.Name);
                        link.SetDevicesOff(config.ToysDevicesOff);
                        changed = true;
                    }
                    if(nameW > width) UiTheme.SameLineCenteredText(device.Shown);
                    if(nameW + gap + ImGui.CalcTextSize(motors).X <= width)
                        UiTheme.SameLineCenteredText(motors, UiTheme.TextMuted, spacing: gap);
                    else
                        ImGui.TextColored(UiTheme.TextMuted, motors);
                    var route = config.ToysRoutes.TryGetValue(device.Name, out var kept) && kept != null ? kept : new ToyRoute();
                    var routeChanged = false;
                    ImGui.Indent();
                    ImGui.BeginDisabled(!on);
                    if(device.Strokes && device.LevelMotors) {
                        routeChanged |= ImGui.Checkbox($"伸缩跟随深度##toystrokes{device.Name}", ref route.Strokes);
                        UiTheme.Hint("伸缩器随每次抽插移动：完全插入时到底，抽出时回顶。\n不论动画幅度大小，都会走完整个行程，需要几秒时间自适应。\n由下方「深度」行的承受 / 施加决定对象——不受该行强度或最大强度缩放。\n方向反了？请在 Intiface Central 中为该设备开启 Reverse。\n关闭：改为按强度等级驱动，与普通震动玩具相同。");
                    }
                    ImGui.BeginDisabled(device.Strokes && (route.Strokes || !device.LevelMotors) && !device.OtherMotors);
                    routeChanged |= ImGui.Checkbox($"撞击##toyroutep{device.Name}", ref route.Impacts);
                    UiTheme.Hint("该玩具随撞击震动（对应下方「撞击」行）。");
                    ImGui.SameLine();
                    routeChanged |= ImGui.Checkbox($"深度##toyrouted{device.Name}", ref route.Depth);
                    UiTheme.Hint("该玩具随插入深度震动（对应下方「深度」行）。");
                    ImGui.SameLine();
                    routeChanged |= ImGui.Checkbox($"拍打##toyroutes{device.Name}", ref route.Slaps);
                    UiTheme.Hint("该玩具随拍打震动（对应下方「拍打」行）。");
                    ImGui.SameLine();
                    routeChanged |= ImGui.Checkbox($"遥控##toyrouter{device.Name}", ref route.Remote);
                    UiTheme.Hint("该玩具响应配对玩家的玩具遥控与按摩棒（对应下方「遥控」与「按摩棒」行）。");
                    ImGui.EndDisabled();
                    ImGui.EndDisabled();
                    ImGui.Unindent();
                    if(routeChanged) {
                        config.ToysRoutes[device.Name] = route;
                        link.SetRoutes(config.ToysRoutes);
                        changed = true;
                    }
                    ImGui.PopID();
                }
            }
        }
        return changed;
    }

    private bool DrawToyTriggers() {
        var s = UiScale;
        const string title = "强度与触发";
        const string note = "每项强度按最大强度的比例计算";
        var offset = UiTheme.InnerAvailWidth - ImGui.CalcTextSize(note).X;
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(title);
        if(offset >= ImGui.CalcTextSize(title).X + 12 * s) ImGui.SameLine(ImGui.GetCursorPosX() + offset);
        ImGui.TextColored(UiTheme.TextMuted, note);
        var changed = false;
        using(UiTheme.Card("opt_toys_fx", config.PurpleTheme, 12)) {
            var width = UiTheme.InnerAvailWidth;
            var left = ImGui.GetCursorPosX();
            var labelW = ImGui.CalcTextSize("最大强度").X;
            var maxX = MathF.Max(labelW + 12 * s, width * 0.28f);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("最大强度");
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("绝不超过此上限——下方各项强度均按其比例计算。");
            ImGui.SameLine(left + maxX);
            changed |= ToyStrengthSlider("##toysmax", ref config.ToysMax, width - maxX, true);
            var rule = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(rule, rule + new Vector2(width, 0), ImGui.GetColorU32(UiTheme.Border));
            ImGui.Dummy(new Vector2(0, 1));

            var checkW = MathF.Max(ImGui.GetFrameHeight(), ImGui.CalcTextSize("承受").X);
            var takenX = MathF.Max(labelW + 16 * s + checkW / 2, width * 0.23f);
            var givenX = takenX + MathF.Max(checkW + 18 * s, width * 0.125f);
            var sliderX = givenX + MathF.Max(checkW / 2 + 18 * s, width * 0.1f);
            const bool compact = false;
            if(!compact) {
                ImGui.TextColored(UiTheme.TextMuted, "触发方式");
                ImGui.SameLine(left + takenX - ImGui.CalcTextSize("承受").X / 2);
                ImGui.TextColored(UiTheme.TextMuted, "承受");
                ImGui.SameLine(left + givenX - ImGui.CalcTextSize("施加").X / 2);
                ImGui.TextColored(UiTheme.TextMuted, "施加");
                ImGui.SameLine(left + sliderX);
                ImGui.TextColored(UiTheme.TextMuted, "相对强度");
            }
            bool Row(string name, string id, ref bool taken, ref bool given, ref float strength, string tip) {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(name);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
                if(compact) ImGui.SameLine(left + width * 0.32f);
                else ImGui.SameLine(left + takenX - ImGui.GetFrameHeight() / 2);
                var rowChanged = ImGui.Checkbox((compact ? "承受" : "") + $"##toys{id}taken", ref taken);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("发生在你身上时触发。");
                if(compact) ImGui.SameLine(left + width * 0.67f);
                else ImGui.SameLine(left + givenX - ImGui.GetFrameHeight() / 2);
                rowChanged |= ImGui.Checkbox((compact ? "施加" : "") + $"##toys{id}given", ref given);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("你对别人施加时触发。");
                if(!compact) ImGui.SameLine(left + sliderX);
                rowChanged |= ToyStrengthSlider($"##toys{id}strength", ref strength, compact ? width : width - sliderX);
                return rowChanged;
            }
            changed |= Row("撞击", "plaps", ref config.ToysPlapsTaken, ref config.ToysPlapsGiven, ref config.ToysPlapsStrength, "DPS 每次撞击震动一下——越用力越强。");
            changed |= Row("深度", "depth", ref config.ToysDepthTaken, ref config.ToysDepthGiven, ref config.ToysDepthStrength, "DPS 或玩具箱里的玩具：插入越深、持续震动越强。伸缩器随抽插移动。");
            // (what else counts as depth, besides the holes)
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(UiTheme.TextMuted, "同时包含");
            ImGui.SameLine(left + takenX - ImGui.GetFrameHeight() / 2);
            changed |= ImGui.Checkbox("口部##toysdepthmouth", ref config.ToysDepthMouth);
            UiTheme.Hint("深度也随口交的动作触发。\n承受：在你的口中。施加：你的在对方口中。");
            ImGui.SameLine(0, 14 * s);
            changed |= ImGui.Checkbox("胸部##toysdepthtits", ref config.ToysDepthTits);
            UiTheme.Hint("深度也随乳交的动作触发。\n承受：在你的胸间。施加：你的在对方胸间。");
            ImGui.SameLine(0, 14 * s);
            changed |= ImGui.Checkbox("手部##toysdepthhands", ref config.ToysDepthHands);
            UiTheme.Hint("深度也随手部撸动或指交触发——他人的或你自己的。\n开启「承受」或「施加」任意一项即可生效。");
            changed |= Row("拍打", "slaps", ref config.ToysSlapsTaken, ref config.ToysSlapsGiven, ref config.ToysSlapsStrength, "每次拍打震动一下。");
            changed |= Row("按摩棒", "wand", ref config.ToysWandTaken, ref config.ToysWandGiven, ref config.ToysWandStrength, "按摩棒（玩具窗口）：贴在你身上或你对别人使用时持续震动。");
            // (a pair's toy remote on your toys: only ever taken)
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("遥控");
            const string remoteTip = "配对玩家使用玩具遥控（/slappy remote）控制你的玩具时：你的实体玩具会同步震动。";
            UiTheme.Hint(remoteTip);
            ImGui.SameLine(left + takenX - ImGui.GetFrameHeight() / 2);
            changed |= ImGui.Checkbox("##toysremotetaken", ref config.ToysRemoteTaken);
            UiTheme.Hint(remoteTip);
            ImGui.SameLine(left + sliderX);
            changed |= ToyStrengthSlider("##toysremotestrength", ref config.ToysRemoteStrength, width - sliderX);
            ImGui.Spacing();
            if(UiTheme.SoftButton("open_remote_toy", "打开玩具遥控（/slappy remote）", FontAwesomeIcon.MobileAlt, primary: false))
                remoteToyWindow.ShowPanel();
            UiTheme.Hint("遥控配对玩家的玩具，或配置你自己的被遥控玩具。");
            ImGui.Spacing();
            ImGui.TextDisabled("仅响应与你有关的互动——不含他人。所有数据不会离开本机。");
        }
        return changed;
    }

    // Preserve native dragging, keyboard navigation and Ctrl+click text entry.
    private static bool ToyStrengthSlider(string id, ref float value, float width, bool maximum = false) {
        var s = UiScale;
        var percent = Math.Clamp(value, 0f, 1f) * 100f;
        var badgeW = MathF.Max(ImGui.CalcTextSize("100%").X + 4 * s, (maximum ? 80 : 52) * s);
        var gap = 10 * s;
        ImGui.SetNextItemWidth(MathF.Max(20 * s, width - badgeW - gap));
        var changed = ImGui.SliderFloat(id, ref percent, 0f, 100f, "%.0f%%");
        if(changed) value = Math.Clamp(percent / 100f, 0f, 1f);
        var draw = ImGui.GetWindowDrawList();
        var a = ImGui.GetItemRectMin();
        var b = ImGui.GetItemRectMax();
        var center = (a.Y + b.Y) / 2;
        var hovered = ImGui.IsItemHovered();
        if(!ImGui.IsItemActive() || !ImGui.GetIO().WantTextInput) {
            draw.AddRectFilled(a, b, ImGui.GetColorU32(UiTheme.CardBg));
            var r = (maximum ? 9 : 7) * s;
            var start = new Vector2(a.X + r, center);
            var end = new Vector2(b.X - r, center);
            var thumb = Vector2.Lerp(start, end, Math.Clamp(percent / 100f, 0f, 1f));
            var accent = ImGui.GetColorU32(UiTheme.Accent);
            var thickness = (maximum ? 5 : 4) * s;
            draw.AddLine(start, end, ImGui.GetColorU32(UiTheme.Border), thickness);
            draw.AddLine(start, thumb, accent, thickness);
            draw.AddCircleFilled(thumb, hovered || ImGui.IsItemActive() ? r + s : r, accent);
            draw.AddCircleFilled(thumb, r - 2 * s, ImGui.GetColorU32(UiTheme.CardBg));
        }
        var label = $"{Math.Clamp(percent, 0f, 100f):F0}%";
        var text = ImGui.CalcTextSize(label);
        var pos = new Vector2(b.X + gap, a.Y);
        var size = new Vector2(badgeW, b.Y - a.Y);
        if(maximum) draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(ImGuiCol.FrameBg), 8 * s);
        draw.AddText(pos + new Vector2((badgeW - text.X) * (maximum ? 0.5f : 1f), (size.Y - text.Y) / 2), ImGui.GetColorU32(UiTheme.Text), label);
        if(hovered) ImGui.SetTooltip(maximum ? "绝不超过此上限——下方各项强度均按其比例计算。" : "强度（按最大强度的百分比）。");
        return changed;
    }
}
