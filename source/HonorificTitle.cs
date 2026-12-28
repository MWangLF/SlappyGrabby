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
        private static bool honorificRuns;
        private static bool ShowsGradient(Settings c) => c.HonorificGlowKind == GlowGradient;
        private static bool ShowsTwoColours(Settings c) => ShowsGradient(c) && c.HonorificGradient < 0;

        private static readonly string[] HonorificModeLabels = { "计数增加时显示", "始终依次轮播" };
        private static readonly string[] HonorificPosLabels = { "名字上方", "名字下方" };
        private static readonly string[] HonorificGlowLabels = { "无", "单色", "渐变" };

        private bool HonorificSection(Settings c) {
            honorificRuns = plugin.PluginHere(Honorific).State == PluginState.Running;
            var changed = false;
            var s = Scale;
            ImGui.Spacing();
            Title("Honorific 统计称号", honorificRuns ? null : "需要安装并启用 Honorific 插件");
            using(UiTheme.Card("opt_honorific", UiTheme.CurrentDark)) {
                var innerW = MathF.Floor(UiTheme.InnerAvailWidth);
                if(!honorificRuns) {
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + innerW);
                    ImGui.TextColored(UiTheme.Warning, "未检测到运行中的 Honorific 插件，请先在「插件」页检查并启用 Honorific。");
                    ImGui.PopTextWrapPos();
                    ImGui.Spacing();
                }
                ImGui.BeginDisabled(!honorificRuns);
                changed |= UiTheme.SwitchRow("将统计显示为称号##honorificon", ref c.HonorificOn,
                    "通过 Honorific 在你的名牌上显示勾选的统计数据。");
                ImGui.EndDisabled();
                if(c.HonorificOn) {
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + innerW);
                    ImGui.TextColored(UiTheme.Warning, "任何同步插件中与你同步的玩家都能看到，即使对方未安装 Slappy & Grabby。显示期间会临时替换你原本的 Honorific 称号。");
                    ImGui.PopTextWrapPos();
                }

                var enabled = honorificRuns && c.HonorificOn;
                ImGui.BeginDisabled(!enabled);
                Rule();
                ImGui.TextColored(UiTheme.TextMuted, "显示时机");
                var mode = c.HonorificAlways ? 1 : 0;
                if(UiTheme.Segments("honorific_mode", HonorificModeLabels, ref mode, innerW)) { c.HonorificAlways = mode != 0; changed = true; }
                Tip("选择「始终依次轮播」时，每项统计轮流显示 10 秒。");
                if(!c.HonorificAlways) {
                    ImGui.Spacing();
                    var secs = (float)Math.Clamp(c.HonorificSeconds, 1, 5);
                    if(Slider("显示时长", ref secs, 1f, 5f, " 秒")) { c.HonorificSeconds = (int)MathF.Round(secs); changed = true; }
                    Tip("从最后一次计数增加时开始计时；显示时间过短时，配对玩家可能来不及同步看到。");
                }

                Rule();
                changed |= HonorificEditor(c, innerW);

                Rule();
                ImGui.TextColored(UiTheme.TextMuted, "称号样式");
                ImGui.Spacing();
                var under = c.HonorificUnder ? 1 : 0;
                if(UiTheme.Segments("honorific_pos", HonorificPosLabels, ref under, innerW)) { c.HonorificUnder = under != 0; changed = true; }
                ImGui.Spacing();
                changed |= UiTheme.SwitchRow("自定义文字颜色##honorificcol_on", ref c.HonorificColourOn, "关闭时使用游戏默认称号颜色。");
                if(c.HonorificColourOn) {
                    ImGui.SetNextItemWidth(MathF.Min(innerW, 220f * s));
                    if(ImGui.ColorEdit3("文字颜色##honorificcol", ref c.HonorificColour, ImGuiColorEditFlags.NoInputs)) changed = true;
                }
                ImGui.Spacing();
                ImGui.TextColored(UiTheme.TextMuted, "描边发光");
                var glowKind = Math.Clamp(c.HonorificGlowKind, 0, 2);
                if(UiTheme.Segments("honorific_glow", HonorificGlowLabels, ref glowKind, innerW)) { c.HonorificGlowKind = glowKind; changed = true; }
                if(ShowsGradient(c)) {
                    ImGui.Spacing();
                    changed |= UiTheme.SwitchRow("Honorific 赞助者##honorificsup", ref c.HonorificSupporter,
                        "渐变效果仅对在 Ko-fi 赞助 Honorific 作者的用户开放（与 Honorific 自身规则一致）。");
                    ImGui.BeginDisabled(!c.HonorificSupporter);
                    ImGui.Spacing();
                    var gradIdx = Math.Clamp(c.HonorificGradient + 1, 0, StatTitle.GradientNames.Length - 1);
                    ImGui.SetNextItemWidth(innerW);
                    if(ImGui.Combo("渐变样式##honorificgrad", ref gradIdx, StatTitle.GradientNames, StatTitle.GradientNames.Length)) {
                        c.HonorificGradient = gradIdx - 1;
                        changed = true;
                    }
                    ImGui.Spacing();
                    var motionIdx = Math.Clamp(c.HonorificMotion, 0, StatTitle.Motions.Length - 1);
                    if(UiTheme.Segments("honorific_motion", StatTitle.Motions, ref motionIdx, innerW)) {
                        c.HonorificMotion = motionIdx;
                        changed = true;
                    }
                    ImGui.EndDisabled();
                }
                if(c.HonorificGlowKind == GlowOne || ShowsTwoColours(c)) {
                    ImGui.Spacing();
                    var glowDisabled = ShowsTwoColours(c) && !c.HonorificSupporter;
                    ImGui.BeginDisabled(glowDisabled);
                    ImGui.SetNextItemWidth(MathF.Min(innerW, 220f * s));
                    if(ImGui.ColorEdit3("发光颜色##honorificglow1", ref c.HonorificGlow, ImGuiColorEditFlags.NoInputs)) changed = true;
                    if(ShowsTwoColours(c)) {
                        ImGui.SameLine(0f, 16f * s);
                        if(ImGui.ColorEdit3("第二发光颜色##honorificglow2", ref c.HonorificGlow2, ImGuiColorEditFlags.NoInputs)) changed = true;
                    }
                    ImGui.EndDisabled();
                }
                ImGui.EndDisabled();
            }
            return changed;
        }

        /// <summary>The stats, each with its switch - and, on, its own message - under the title as it's now.</summary>
        private bool HonorificEditor(Settings c, float width) {
            var changed = false;
            TitlePreview(c, width);
            ImGui.Spacing();
            var adult = showAdultStats && !SelfLalafell;
            if(!SelfLalafell) {
                var tab = adult ? 1 : 0;
                if(UiTheme.Segments("honorific_adult", new[] { "SFW", "NSFW" }, ref tab, width)) {
                    showAdultStats = tab != 0;
                    adult = showAdultStats;
                }
                ImGui.Spacing();
            }
            if(adult) {
                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
                ImGui.TextColored(UiTheme.Warning, "18+ 称号会被所有同步插件中与你同步的玩家看到，即使对方未安装 Slappy & Grabby。");
                ImGui.PopTextWrapPos();
                ImGui.Spacing();
            }
            for(var i = 0; i < TitleStats.Length; i++)
                if(TitleStats[i].Adult == adult) changed |= TitleRow(c, i, width);
            ImGui.Spacing();
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(UiTheme.TextMuted, "{count} 会自动替换为统计数值。");
            ImGui.PopTextWrapPos();
            return changed;
        }

        private bool TitleRow(Settings c, int which, float width) {
            var changed = false;
            var s = Scale;
            var em = ImGui.GetFontSize();
            ref readonly var stat = ref TitleStats[which];
            var has = c.HonorificStats.GetValueOrDefault(stat.Key);
            var on = has?.On == true;
            var frame = ImGui.GetFrameHeight();
            var pad = MathF.Round(6f * s);
            var left = MathF.Round(34f * s);
            var head = frame + 2 * pad;
            var size = new Vector2(width, on ? head + frame + MathF.Round(22f * s) + pad : head);
            var top = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            ImGui.PushID(stat.Key);
            var clicked = ImGui.InvisibleButton("##on", new Vector2(width, head));
            var over = ImGui.IsItemHovered();
            var rowBg = over ? UiTheme.TileHover : UiTheme.TileBg;
            UiTheme.DrawBevelBox(draw, top, top + size, rowBg, UiTheme.BorderSubtle, UiTheme.ControlRounding);
            if(on) draw.AddRectFilled(top + new Vector2(1f, MathF.Round(4f * s)), top + new Vector2(MathF.Round(4f * s), size.Y - MathF.Round(4f * s)),
                ImGui.GetColorU32(stat.Colour), MathF.Round(1.5f * s));
            if(clicked) {
                if(has == null) c.HonorificStats[stat.Key] = has = new HonorificStat();
                has.On = !on;
                if(has.On) plugin.titleTurns.Show(which, Environment.TickCount64);
                changed = true;
            }
            var switchOn = has?.On == true;
            var trackW = MathF.Round(34f * s);
            var trackH = MathF.Round(18f * s);
            var trackMin = UiTheme.Snap(top + new Vector2(width - pad - trackW, (head - trackH) * 0.5f));
            var trackCol = switchOn ? UiTheme.Accent : UiTheme.Border;
            draw.AddRectFilled(trackMin, trackMin + new Vector2(trackW, trackH), ImGui.GetColorU32(trackCol), trackH * 0.5f);
            var knobR = trackH * 0.5f - MathF.Round(2f * s);
            var knobX = switchOn ? trackMin.X + trackW - trackH * 0.5f : trackMin.X + trackH * 0.5f;
            draw.AddCircleFilled(new Vector2(knobX, trackMin.Y + trackH * 0.5f), knobR, ImGui.GetColorU32(UiTheme.OnAccent));
            if(over) PluginTip.Action(switchOn ? "关闭此项" : "显示为称号");
            SettingsWindow.IconText(draw, top + new Vector2(MathF.Round(18f * s), head * 0.5f), stat.Icon,
                switchOn || over ? stat.Colour : Vector4.Lerp(stat.Colour, UiTheme.TextMuted, 0.5f), 0.95f);
            var lineY = MathF.Floor(top.Y + (head - ImGui.GetTextLineHeight()) * 0.5f);
            draw.AddText(new Vector2(top.X + left, lineY),
                ImGui.GetColorU32(switchOn || over ? UiTheme.Text : UiTheme.TextSoft), stat.Name);
            var number = stat.Read(plugin.mainConfig);
            var shown = number.ToString("N0");
            draw.AddText(new Vector2(trackMin.X - pad - ImGui.CalcTextSize(shown).X, lineY), ImGui.GetColorU32(UiTheme.TextMuted), shown);
            if(switchOn && has != null) {
                var typed = has.Text ?? stat.Message;
                var room = MathF.Max(80f * s, width - left - 2 * pad - frame);
                ImGui.SetCursorScreenPos(top + new Vector2(left, head));
                ImGui.SetNextItemWidth(room);
                if(ImGui.InputTextWithHint("##message", stat.Message, ref typed, 96)) {
                    has.Text = typed == stat.Message ? null : typed;
                    plugin.titleTypedAt = Environment.TickCount64;
                    plugin.titleTurns.Show(which, plugin.titleTypedAt + TitleLookEvery);
                }
                changed |= ImGui.IsItemDeactivatedAfterEdit();
                if(has.Text != null) {
                    ImGui.SetCursorScreenPos(top + new Vector2(width - pad - frame, head));
                    if(UiTheme.ToolButton("back", FontAwesomeIcon.Redo, "恢复默认文案", frame)) { has.Text = null; changed = true; }
                }
                var (text, problem) = StatTitle.Made(typed, number);
                var under = top + new Vector2(left, head + frame + MathF.Round(4f * s));
                if(problem.Length > 0) {
                    SettingsWindow.IconText(draw, under + new Vector2(0.5f * em), FontAwesomeIcon.ExclamationTriangle, UiTheme.Warning, 0.8f);
                    draw.AddText(under + new Vector2(1.4f * em, 0), ImGui.GetColorU32(UiTheme.Warning), problem);
                } else {
                    var length = $"{text.Length} / {StatTitle.Longest}";
                    draw.AddText(under, ImGui.GetColorU32(UiTheme.TextMuted), text);
                    draw.AddText(under + new Vector2(room - ImGui.CalcTextSize(length).X, 0), ImGui.GetColorU32(UiTheme.TextMuted), length);
                }
            }
            ImGui.PopID();
            ImGui.SetCursorScreenPos(top);
            ImGui.Dummy(new Vector2(width, size.Y + MathF.Round(4f * s)));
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
            var em = ImGui.GetFontSize();
            var size = new Vector2(width, MathF.Round(3.6f * em));
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var text = PreviewText(c);
            UiTheme.DrawBevelBox(draw, at, at + size, UiTheme.TileBg, UiTheme.BorderSubtle, UiTheme.ControlRounding);
            draw.PushClipRect(at, at + size, true);
            var high = at.Y + 0.55f * em;
            var low = at.Y + 1.9f * em;
            const string name = "你的名字";
            draw.AddText(new Vector2(at.X + (width - ImGui.CalcTextSize(name).X) * 0.5f, text.Length > 0 && c.HonorificUnder ? high : low),
                ImGui.GetColorU32(UiTheme.TextMuted), name);
            if(text.Length == 0) {
                const string none = "请在下方开启至少一项统计。";
                draw.AddText(new Vector2(at.X + (width - ImGui.CalcTextSize(none).X) * 0.5f, high), ImGui.GetColorU32(UiTheme.Text), none);
            } else {
                var gradient = ShowsGradient(c) && c.HonorificSupporter;
                var spot = new Vector2(at.X + MathF.Max(0.6f * em, (width - ImGui.CalcTextSize(text).X) * 0.5f), c.HonorificUnder ? low : high);
                var ink = c.HonorificColourOn ? new Vector4(c.HonorificColour, 1f) : UiTheme.Text;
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
