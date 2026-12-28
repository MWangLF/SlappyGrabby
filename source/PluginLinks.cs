using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginLinks;

namespace GrabbySlappy;

// The other plugins Slappy works with: whether each is here and running, opened from here - or found in the installer.
internal sealed class PluginLinks {
    private const string Plappy = "Plappy";
    private const int PluginAskedEvery = 1000;

    internal enum PluginState { Missing, Off, Outdated, Running }

    // (none of them is needed for the rest to work. The sync plugins are in the overview, by what they answer)
    private static readonly (string Id, string Name, string What)[] LinkedPlugins = {
        ("Penumbra", "Penumbra", "自定义牵引绳外观、局部脱衣，以及为角色复制体加载 Mod。"),
        ("Glamourer", "Glamourer", "脱衣功能，以及将你的外观应用到角色复制体。"),
        ("CustomizePlus", "Customize+", "将你的体型缩放同步到角色复制体。"),
        ("SimpleHeels", "Simple Heels", "在 DPS 前为你与对方对齐位置。"),
        (Plappy, "Plappy", "配对玩家双人动画库（受「动画同步」权限控制）。"),
        (Honorific, "Honorific", "将你的统计数据显示为名字上方的称号。可在「基础 → Honorific」中设置。"),
    };

    private readonly Dictionary<string, (PluginState State, string Version, bool Opens)> pluginsHere = new();
    private long pluginsAskedAt = -PluginAskedEvery;

    internal static ReadOnlySpan<(string Id, string Name, string What)> Links => LinkedPlugins;
    internal bool PlappyOpens => PluginHere(Plappy).Opens;
    internal static void OpenPlappy() => OpenPlugin(Plappy);
    internal bool HonorificRuns() => PluginHere(Honorific).State == PluginState.Running;

    private static IExposedPlugin? InstalledPlugin(string id) =>
        Interface.InstalledPlugins.Where(p => p.InternalName == id).OrderByDescending(p => p.IsLoaded).FirstOrDefault();

    /// <summary>Whether it's here - asked about at most once a second.</summary>
    internal (PluginState State, string Version, bool Opens) PluginHere(string id) {
        var now = Environment.TickCount64;
        if(now - pluginsAskedAt >= PluginAskedEvery) {
            pluginsAskedAt = now;
            pluginsHere.Clear();
            foreach(var link in LinkedPlugins)
                if(InstalledPlugin(link.Id) is { } p)
                    pluginsHere[link.Id] = (p.IsLoaded ? PluginState.Running : p.IsOutdated ? PluginState.Outdated : PluginState.Off,
                        p.Version.ToString(), p.IsLoaded && (p.HasMainUi || p.HasConfigUi));
        }
        return pluginsHere.TryGetValue(id, out var here) ? here : (PluginState.Missing, string.Empty, false);
    }

    /// <summary>These, for a bug report. No others: what else somebody has is theirs.</summary>
    internal string PluginsSaid() => string.Join(", ", LinkedPlugins.Select(l =>
        PluginHere(l.Id) is var (state, version, _) && state != PluginState.Missing ? $"{l.Name} {version} ({state})" : $"{l.Name}：未安装"));

    /// <summary>Its window - its settings, if it has no other.</summary>
    internal static void OpenPlugin(string id) {
        try {
            if(InstalledPlugin(id) is not { IsLoaded: true } p) return;
            if(p.HasMainUi) p.OpenMainUi();
            else if(p.HasConfigUi) p.OpenConfigUi();
        } catch(Exception ex) { Log.Warning($"[plugins] {id} couldn't be opened: {ex}"); }
    }
}

internal sealed partial class OptionsWindow {
    private void Dependencies() {
        var s = Scale;
        var em = ImGui.GetFontSize();
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var btnH = MathF.Round(26f * s);
        var compact = width < 26f * em;
        var btnW = compact ? btnH : MathF.Round(76f * s);
        var dotR = MathF.Round(3.5f * s);
        var left = MathF.Round(16f * s);
        var gap = MathF.Round(10f * s);
        var textWidth = MathF.Max(60f * s, width - left - btnW - gap);
        var draw = ImGui.GetWindowDrawList();
        for(var i = 0; i < Links.Length; i++) {
            if(i > 0) Rule();
            var (id, name, what) = Links[i];
            var (state, version, opens) = pluginLinks.PluginHere(id);
            var (label, ink) = state switch {
                PluginState.Running => ("运行中", UiTheme.Success),
                PluginState.Outdated => ("已过期", UiTheme.Warning),
                PluginState.Off => ("未运行", UiTheme.Warning),
                _ => ("未安装", UiTheme.TextMuted),
            };
            var top = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var line = MathF.Round(ImGui.GetTextLineHeight() + 3f * s);
            var descH = ImGui.CalcTextSize(what, false, textWidth).Y;
            var rowH = MathF.Ceiling(MathF.Max(btnH, line + descH));

            draw.AddCircleFilled(top + new Vector2(dotR + MathF.Round(2f * s), MathF.Floor(ImGui.GetTextLineHeight() * 0.5f)),
                dotR, ImGui.GetColorU32(ink), 14);
            var textAt = top + new Vector2(left, 0f);
            draw.AddText(textAt, ImGui.GetColorU32(UiTheme.Text), name);
            draw.AddText(textAt + new Vector2(ImGui.CalcTextSize(name).X + MathF.Round(8f * s), 0f), ImGui.GetColorU32(ink), label);
            draw.AddText(ImGui.GetFont(), em, textAt + new Vector2(0f, line), ImGui.GetColorU32(UiTheme.TextMuted), what, textWidth);

            if(version.Length > 0 && ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(textAt, textAt + new Vector2(textWidth, line)))
                UiTheme.CursorHint("版本 " + version);

            ImGui.SetCursorScreenPos(new Vector2(top.X + width - btnW, MathF.Floor(top.Y + (rowH - btnH) * 0.5f)));
            if(state == PluginState.Running) {
                if(opens) {
                    if(UiTheme.SoftButton($"dep_open_{id}", compact ? string.Empty : "打开", FontAwesomeIcon.ExternalLinkAlt, btnW, btnH)) OpenPlugin(id);
                    UiTheme.Hint("打开 " + name);
                }
            } else if(state == PluginState.Missing) {
                if(UiTheme.SoftButton($"dep_find_{id}", compact ? string.Empty : "查找", FontAwesomeIcon.Search, btnW, btnH))
                    Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.AllPlugins, name);
                UiTheme.Hint("在插件安装器中搜索（仅显示你已添加仓库中的插件）。");
            } else {
                if(UiTheme.SoftButton($"dep_manage_{id}", compact ? string.Empty : "管理", FontAwesomeIcon.Cog, btnW, btnH))
                    Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.InstalledPlugins, name);
                UiTheme.Hint("在插件安装器中查看");
            }

            ImGui.SetCursorScreenPos(top);
            ImGui.Dummy(new Vector2(width, rowH));
        }
    }
}
