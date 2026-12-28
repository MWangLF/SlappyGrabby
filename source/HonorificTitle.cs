using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>(Settings.HonorificStats, by the stat) whether it's shown as your title, and what it says then (none: as it comes).</summary>
public sealed class HonorificStat {
    public bool On;
    public string? Text;
}

// Your stats as your title, by the Honorific plugin: each stat with a message of its own (StatTitle.cs), shown as it goes up,
// or one after another. It's Honorific's from there - and the sync plugins', which pass your title on to your pairs. Off till you turn it on.
public sealed partial class Plugin {
    private const string Honorific = "Honorific";
    private const int TitleLookEvery = 1000, TitleRiseLookEvery = 100;
    // (the counts can go up several times a second, and each new title is sent on to every pair: Honorific itself holds back all but one in 5 seconds or so)
    private const int TitleAlwaysEvery = 10000, TitleRiseEvery = 1000;
    private const int GlowOne = 1, GlowGradient = 2;

    private readonly record struct TitleStat(string Key, string Name, bool Adult, FontAwesomeIcon Icon, Vector4 Colour, string Message, Func<Settings, int> Read);
    private static readonly TitleStat[] TitleStats = {
        new("SlapsGiven", "发出拍打", false, FontAwesomeIcon.HandPaper, SettingsWindow.Coral, "拍打他人 {count} 次", c => c.StatSlapsGiven),
        new("SlapsTaken", "受到拍打", false, FontAwesomeIcon.HandPaper, SettingsWindow.Coral, "被拍打 {count} 次", c => c.StatSlapsTaken),
        new("HandsHeld", "牵手次数", false, FontAwesomeIcon.HandHoldingHeart, SettingsWindow.Coral, "牵手 {count} 次", c => c.StatHandsHeld),
        new("LeashesClipped", "拴上牵引绳", false, FontAwesomeIcon.Link, SettingsWindow.Teal, "拴住他人 {count} 次", c => c.StatLeashesClipped),
        new("TimesLeashed", "被拴次数", false, FontAwesomeIcon.Link, SettingsWindow.Teal, "被拴住 {count} 次", c => c.StatTimesLeashed),
        new("KissesGiven", "发出亲吻", false, FontAwesomeIcon.Heart, SettingsWindow.Teal, "亲吻他人 {count} 次", c => c.StatKissesGiven),
        new("KissesTaken", "收到亲吻", false, FontAwesomeIcon.Heart, SettingsWindow.Teal, "被亲吻 {count} 次", c => c.StatKissesTaken),
        new("HugsGiven", "发出拥抱", false, FontAwesomeIcon.Users, SettingsWindow.Coral, "拥抱他人 {count} 次", c => c.StatHugsGiven),
        new("HugsTaken", "收到拥抱", false, FontAwesomeIcon.Users, SettingsWindow.Coral, "被拥抱 {count} 次", c => c.StatHugsTaken),
        new("Kills", "打斗击败", false, FontAwesomeIcon.FistRaised, SettingsWindow.Teal, "击败 {count} 次", c => c.StatKills),
        new("Deaths", "打斗倒地", false, FontAwesomeIcon.FistRaised, SettingsWindow.Teal, "倒地 {count} 次", c => c.StatDeaths),
        new("ImpactsGiven", "发出撞击", true, FontAwesomeIcon.Fire, SettingsWindow.Amber, "撞击 {count} 次", c => c.StatImpactsGiven),
        new("ImpactsTaken", "受到撞击", true, FontAwesomeIcon.Fire, SettingsWindow.Amber, "被撞击 {count} 次", c => c.StatImpactsTaken),
        new("SucksGiven", "发出吮吸", true, FontAwesomeIcon.Kiss, SettingsWindow.Amber, "吮吸 {count} 次", c => c.StatSucksGiven),
        new("SucksTaken", "受到吮吸", true, FontAwesomeIcon.Kiss, SettingsWindow.Amber, "被吮吸 {count} 次", c => c.StatSucksTaken),
        new("StrokesGiven", "发出撸动", true, FontAwesomeIcon.HandRock, SettingsWindow.Amber, "撸动 {count} 次", c => c.StatStrokesGiven),
        new("StrokesTaken", "收到撸动", true, FontAwesomeIcon.HandRock, SettingsWindow.Amber, "被撸动 {count} 次", c => c.StatStrokesTaken),
        new("Undressed", "被脱衣", true, FontAwesomeIcon.Tshirt, SettingsWindow.Coral, "被脱衣 {count} 次", c => c.StatUndressed),
        new("Filled", "被内射", true, FontAwesomeIcon.Tint, SettingsWindow.White, "被内射 {count} 次", c => c.StatFilled),
        new("Came", "射出", true, FontAwesomeIcon.Tint, SettingsWindow.White, "射出 {count} 次", c => c.StatCame),
        new("Climaxes", "高潮", true, FontAwesomeIcon.Heart, SettingsWindow.Coral, "高潮 {count} 次", c => c.StatClimaxes),
    };

    private readonly TitleTurns titleTurns = new();
    private readonly int[] titleCounts = new int[TitleStats.Length];
    private readonly bool[] titleReady = new bool[TitleStats.Length];
    private string? titleSet;                 // (the one Honorific has from us; null: none)
    private string titleSetData = string.Empty;
    private (int, string, bool, bool, Vector3, int, Vector3, Vector3, int, int, bool) titleSetLook;
    private long titleSetAt, titleLookedAt, titleTypedAt;
    private bool titleFailed;
    private volatile bool honorificStarted;
    private Dalamud.Plugin.Ipc.ICallGateSubscriber<object?>? honorificStart;

    private void OnHonorificStart() => honorificStarted = true;

    private void HonorificListen() {
        try {
            honorificStart = Interface.GetIpcSubscriber<object?>(Honorific + ".Ready");
            honorificStart.Subscribe(OnHonorificStart);
        } catch(Exception ex) { honorificStart = null; Log.Warning($"[title] Honorific starting can't be listened to: {ex.Message}"); }
    }

    private void HonorificStop() {
        try { honorificStart?.Unsubscribe(OnHonorificStart); } catch(Exception) { }
        honorificStart = null;
        TakeTitleOff();
    }

    private static string TitleMessage(Settings c, in TitleStat stat) => c.HonorificStats.GetValueOrDefault(stat.Key)?.Text ?? stat.Message;

    /// <summary>(Every frame, the plugin on or off) Honorific given your title when it's another - or taken back.</summary>
    private void UpdateHonorificTitle() {
        var c = mainConfig;
        if(!c.Enabled || !c.HonorificOn) {
            titleTurns.Forget();
            TakeTitleOff();
            return;
        }
        if(honorificStarted) { honorificStarted = false; titleSetData = string.Empty; titleFailed = false; }
        // (it lets go of a title whose character isn't there - between two zones: given again after)
        if(Objects.LocalPlayer == null || Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51]) { titleSetData = string.Empty; return; }
        var now = Environment.TickCount64;
        if(now - titleLookedAt < (c.HonorificAlways ? TitleLookEvery : TitleRiseLookEvery)) return;
        titleLookedAt = now;
        if(PluginHere(Honorific).State != PluginState.Running) { titleSet = null; titleSetData = string.Empty; titleFailed = false; return; }

        var lalafell = SelfLalafell;
        for(var i = 0; i < TitleStats.Length; i++) {
            ref readonly var stat = ref TitleStats[i];
            titleCounts[i] = stat.Read(c);
            titleReady[i] = c.HonorificStats.GetValueOrDefault(stat.Key) is { On: true } && !(stat.Adult && lalafell) && StatTitle.Made(TitleMessage(c, stat), titleCounts[i]).Problem.Length == 0;
        }
        var which = c.HonorificAlways ? titleTurns.Always(titleReady, Array.FindIndex(TitleStats, s => s.Key == c.HonorificLast), now, TitleAlwaysEvery)
            : titleTurns.Risen(titleCounts, titleReady, now, Math.Clamp(c.HonorificSeconds, 1, 5) * 1000);
        if(which < 0) { TakeTitleOff(); return; }
        c.HonorificLast = TitleStats[which].Key;
        var message = TitleMessage(c, TitleStats[which]);
        var title = StatTitle.Made(message, titleCounts[which]).Text;
        if(titleFailed || now - titleTypedAt < TitleLookEvery) return;   // (still being typed: not each letter sent)

        var look = (which, message, c.HonorificUnder, c.HonorificColourOn, c.HonorificColour, c.HonorificGlowKind, c.HonorificGlow, c.HonorificGlow2, c.HonorificGradient, c.HonorificMotion, c.HonorificSupporter);
        if(titleSetData.Length > 0 && look == titleSetLook && now - titleSetAt < (c.HonorificAlways ? TitleAlwaysEvery : TitleRiseEvery)) return;
        // (a gradient is Honorific's thanks to those who support it: only with that box ticked, as in Honorific)
        var gradient = c.HonorificGlowKind == GlowGradient && c.HonorificSupporter;
        var data = JsonSerializer.Serialize(new {
            Title = title, IsPrefix = !c.HonorificUnder,
            Color = c.HonorificColourOn ? Colour(c.HonorificColour) : null,
            Glow = c.HonorificGlowKind == GlowOne || gradient && c.HonorificGradient < 0 ? Colour(c.HonorificGlow) : null,
            Color3 = gradient && c.HonorificGradient < 0 ? Colour(c.HonorificGlow2) : null,
            GradientColourSet = gradient ? c.HonorificGradient : (int?)null,
            GradientAnimationStyle = gradient ? c.HonorificMotion : (int?)null,
        });
        if(data == titleSetData) { titleSetLook = look; return; }
        try {
            Interface.GetIpcSubscriber<int, string, object?>(Honorific + ".SetCharacterTitle").InvokeAction(0, data);
            (titleSet, titleSetData, titleSetLook, titleSetAt) = (title, data, look, now);
        } catch(Exception ex) {
            titleFailed = true;   // (not again till it's started anew)
            Log.Warning($"[title] Honorific didn't take it: {ex.Message}");
        }

        static object Colour(Vector3 v) => new { v.X, v.Y, v.Z };
    }

    /// <summary>Your own title back - unless it isn't ours that's shown: another plugin's stays.</summary>
    private void TakeTitleOff() {
        if(titleSet is not { } ours) return;
        titleSet = null;
        titleSetData = string.Empty;
        try {
            var shown = Interface.GetIpcSubscriber<int, string>(Honorific + ".GetCharacterTitle").InvokeFunc(0);
            if(string.IsNullOrEmpty(shown)) return;
            using var read = JsonDocument.Parse(shown);
            if(read.RootElement.TryGetProperty("Title", out var title) && title.GetString() == ours)
                Interface.GetIpcSubscriber<int, object?>(Honorific + ".ClearCharacterTitle").InvokeAction(0);
        } catch(Exception ex) { Log.Warning($"[title] couldn't be taken off: {ex.Message}"); }
    }

    private sealed partial class OptionsWindow {
        private static bool honorificRuns;   // (as last looked: Content)
        private static string? HonorificRequired(Settings c) => honorificRuns ? null : "需要安装 Honorific 插件，详见「关联插件」。";
        private static string? TitleRequired(Settings c) => HonorificRequired(c) ?? (c.HonorificOn ? null : "请先启用「将统计显示为称号」。");
        private static string? GradientRequired(Settings c) => TitleRequired(c) ?? (c.HonorificSupporter ? null : "请先启用「Honorific 赞助者」。");
        private static bool ShowsGradient(Settings c) => c.HonorificGlowKind == GlowGradient;
        private static bool ShowsTwoColours(Settings c) => ShowsGradient(c) && c.HonorificGradient < 0;

        /// <summary>The stats, each with its switch - and, on, its own message - under the title as it's now.</summary>
        private bool HonorificEditor(Settings c) {
            var changed = false;
            var width = ImGui.GetContentRegionAvail().X;
            var half = (width - ImGui.GetStyle().ItemSpacing.X) / 2;
            TitlePreview(c, width);
            var adult = showAdultStats && !SelfLalafell;
            if(!SelfLalafell) {
                if(ToolButton("SFW", FontAwesomeIcon.HandHoldingHeart, half, PageColour(Page.Walking), active: !adult)) showAdultStats = false;
                ImGui.SameLine();
                if(ToolButton("NSFW", FontAwesomeIcon.Fire, half, PageColour(Page.DPS), active: adult)) showAdultStats = true;
            }
            // (a title goes out by whatever sync plugin there is, to people who've never had this one)
            if(adult) {
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
                ImGui.TextColored(SettingsWindow.Amber, "18+ 称号会被所有同步插件中与你同步的玩家看到，即使对方未安装 Slappy & Grabby。");
                ImGui.PopTextWrapPos();
            }
            for(var i = 0; i < TitleStats.Length; i++)
                if(TitleStats[i].Adult == adult) changed |= TitleRow(c, i, width);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(Secondary, "{count} 会自动替换为统计数值。");
            ImGui.PopTextWrapPos();
            return changed;
        }

        private bool TitleRow(Settings c, int which, float width) {
            var changed = false;
            ref readonly var stat = ref TitleStats[which];
            var has = c.HonorificStats.GetValueOrDefault(stat.Key);
            var on = has?.On == true;
            var frame = ImGui.GetFrameHeight();
            var pad = 0.35f * Em;
            var left = 2.4f * Em;
            var head = frame + 2 * pad;
            var size = new Vector2(width, on ? head + frame + 1.5f * Em + pad : head);
            var top = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            ImGui.PushID(stat.Key);
            // (the whole line turns it on and off, as a permission's)
            var clicked = ImGui.InvisibleButton("##on", new Vector2(width, head));
            var over = ImGui.IsItemHovered();
            draw.AddRectFilled(top, top + size, ImGui.GetColorU32(Theme(over ? ImGuiCol.HeaderHovered : ImGuiCol.FrameBg) with { W = over ? 0.40f : 0.32f }), 0.35f * Em);
            if(on) draw.AddRectFilled(top, top + new Vector2(0.18f * Em, size.Y), ImGui.GetColorU32(stat.Colour), 0.35f * Em, ImDrawFlags.RoundCornersLeft);
            if(clicked) {
                if(has == null) c.HonorificStats[stat.Key] = has = new HonorificStat();
                has.On = !on;
                if(has.On) plugin.titleTurns.Show(which, Environment.TickCount64);
                changed = true;
            }
            DrawToggleTrack("##on", has?.On == true, clicked, top + new Vector2(width - pad - ToggleWidth, pad), ToggleWidth, frame);
            if(over) PluginTip.Action(on ? "关闭此项" : "显示为称号");
            SettingsWindow.IconText(draw, top + new Vector2(1.3f * Em, head / 2), stat.Icon, on || over ? stat.Colour : Vector4.Lerp(stat.Colour, Secondary, 0.5f), 1f);
            var line = (head - Em) / 2;
            draw.AddText(top + new Vector2(left, line), ImGui.GetColorU32(on || over ? TextColour : Vector4.Lerp(TextColour, Secondary, 0.45f)), stat.Name);
            var number = stat.Read(plugin.mainConfig);
            var shown = StatNumber(statNumbers.Length - TitleStats.Length + which, number);
            draw.AddText(top + new Vector2(width - 2 * pad - ToggleWidth - ImGui.CalcTextSize(shown).X, line), ImGui.GetColorU32(Secondary), shown);
            if(on && has != null) {
                var typed = has.Text ?? stat.Message;
                var room = width - left - 2 * pad - frame;
                ImGui.SetCursorScreenPos(top + new Vector2(left, head));
                ImGui.SetNextItemWidth(room);
                if(ImGui.InputTextWithHint("##message", stat.Message, ref typed, 96)) {
                    has.Text = typed == stat.Message ? null : typed;
                    plugin.titleTypedAt = Environment.TickCount64;
                    plugin.titleTurns.Show(which, plugin.titleTypedAt + TitleLookEvery);   // (from when it's sent)
                }
                // (saved once it's typed, not at each letter)
                changed |= ImGui.IsItemDeactivatedAfterEdit();
                if(has.Text != null) {
                    ImGui.SetCursorScreenPos(top + new Vector2(width - pad - frame, head));
                    if(IconButton("##back", FontAwesomeIcon.Redo, "恢复默认文案")) { has.Text = null; changed = true; }
                }
                var (text, problem) = StatTitle.Made(typed, number);
                var under = top + new Vector2(left, head + frame + 0.3f * Em);
                if(problem.Length > 0) {
                    SettingsWindow.IconText(draw, under + new Vector2(0.5f * Em), FontAwesomeIcon.ExclamationTriangle, SettingsWindow.Amber, 0.8f);
                    draw.AddText(under + new Vector2(1.4f * Em, 0), ImGui.GetColorU32(SettingsWindow.Amber), problem);
                } else {
                    var length = $"{text.Length} / {StatTitle.Longest}";
                    draw.AddText(under, ImGui.GetColorU32(Secondary), text);
                    draw.AddText(under + new Vector2(room - ImGui.CalcTextSize(length).X, 0), ImGui.GetColorU32(Secondary), length);
                }
            }
            ImGui.PopID();
            ImGui.SetCursorScreenPos(top);
            ImGui.Dummy(size);
            return changed;
        }

        /// <summary>What the last one shown says - or the first that's on.</summary>
        private string PreviewText(Settings c) {
            var text = string.Empty;
            foreach(ref readonly var stat in TitleStats.AsSpan()) {
                if(c.HonorificStats.GetValueOrDefault(stat.Key) is not { On: true } || stat.Adult && SelfLalafell) continue;
                var last = stat.Key == c.HonorificLast;
                if(!last && text.Length > 0) continue;
                var made = StatTitle.Made(TitleMessage(c, stat), stat.Read(plugin.mainConfig)).Text;
                if(made.Length > 0) text = made;
                if(last && made.Length > 0) break;
            }
            return text;
        }

        /// <summary>The title with the name, as it's on the plate: its colour, its glow - a gradient roughly as Honorific moves it.</summary>
        private void TitlePreview(Settings c, float width) {
            var size = new Vector2(width, 3.6f * Em);
            var at = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            var text = PreviewText(c);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(Theme(ImGuiCol.FrameBg) with { W = 0.32f }), 0.35f * Em);
            draw.PushClipRect(at, at + size, true);
            var high = at.Y + 0.6f * Em;
            var low = at.Y + 1.9f * Em;
            const string name = "你的名字";
            draw.AddText(new Vector2(at.X + (width - ImGui.CalcTextSize(name).X) / 2, text.Length > 0 && c.HonorificUnder ? high : low), ImGui.GetColorU32(Secondary), name);
            if(text.Length == 0) {
                const string none = "请在下方开启至少一项统计。";
                draw.AddText(new Vector2(at.X + (width - ImGui.CalcTextSize(none).X) / 2, high), ImGui.GetColorU32(TextColour), none);
            } else {
                var gradient = ShowsGradient(c) && c.HonorificSupporter;
                var spot = new Vector2(at.X + MathF.Max(0.6f * Em, (width - ImGui.CalcTextSize(text).X) / 2), c.HonorificUnder ? low : high);
                var ink = c.HonorificColourOn ? new Vector4(c.HonorificColour, 1) : TextColour;
                if(gradient) {
                    var x = spot;
                    for(var i = 0; i < text.Length; i++) {
                        var letter = text.AsSpan(i, 1);
                        var moved = (float)(ImGui.GetTime() / 4.8 % 1);
                        var along = c.HonorificMotion switch { 0 => moved, 1 => moved + i / 64f, _ => i / (float)text.Length };
                        Glow(x, letter, StatTitle.GradientAt(c.HonorificGradient, along, c.HonorificGlow, c.HonorificGlow2));
                        x.X += ImGui.CalcTextSize(letter).X;
                    }
                } else if(c.HonorificGlowKind == GlowOne) Glow(spot, text, c.HonorificGlow);
                draw.AddText(spot, ImGui.GetColorU32(ink), text);
            }
            draw.PopClipRect();
            ImGui.Dummy(size);

            void Glow(Vector2 from, ReadOnlySpan<char> letters, Vector3 colour) {
                var col = ImGui.GetColorU32(new Vector4(colour, 0.35f));
                for(var i = 0; i < 8; i++) {
                    var (sin, cos) = MathF.SinCos(i * MathF.PI / 4);
                    draw.AddText(from + new Vector2(cos, sin) * 1.5f * Scale, col, letters);
                }
            }
        }
    }
}
