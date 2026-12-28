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
        var width = ImGui.GetContentRegionAvail().X;
        var frame = ImGui.GetFrameHeight();
        var pad = 0.6f*Em;
        var button = width < 26*Em ? frame : 7*Em;
        var left = pad + 1.3f*Em;
        var textWidth = MathF.Max(4*Em,width - left - button - 2*pad);
        var draw = ImGui.GetWindowDrawList();
        foreach(var (id,name,what) in Links) {
            var (state,version,opens) = pluginLinks.PluginHere(id);
            var (label,ink) = state switch {
                PluginState.Running => ("运行中",PageColour(Page.Consent)),
                PluginState.Outdated => ("已过期",PageColour(Page.Notifications)),
                PluginState.Off => ("未运行",PageColour(Page.Notifications)),
                _ => ("未安装",Secondary)
            };
            var top = ImGui.GetCursorScreenPos();
            var line = Em + 3*Scale;
            var size = new Vector2(width,2*pad + MathF.Max(frame,line + ImGui.CalcTextSize(what,false,textWidth).Y));
            draw.AddRectFilled(top,top+size,ImGui.GetColorU32(Theme(ImGuiCol.FrameBg) with { W = 0.32f }),0.35f*Em);
            draw.AddCircleFilled(top + new Vector2(pad+0.3f*Em,pad+Em/2),0.23f*Em,ImGui.GetColorU32(ink),16);
            var text = top + new Vector2(left,pad);
            draw.AddText(text,ImGui.GetColorU32(TextColour),name);
            draw.AddText(text + new Vector2(ImGui.CalcTextSize(name).X+0.8f*Em,0),ImGui.GetColorU32(ink),label);
            draw.AddText(ImGui.GetFont(),Em,text + new Vector2(0,line),ImGui.GetColorU32(Secondary),what,textWidth);
            if(version.Length > 0 && ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(text,text + new Vector2(textWidth,Em)))
                PluginTip.Text("版本 " + version);
            ImGui.SetCursorScreenPos(top + new Vector2(width-pad-button,(size.Y-frame)/2));
            ImGui.PushID(id);
            if(state == PluginState.Running) {
                if(opens && ToolButton("打开",FontAwesomeIcon.ExternalLinkAlt,button,ink,hint:"打开 " + name)) OpenPlugin(id);
            } else if(state == PluginState.Missing) {
                if(ToolButton("查找",FontAwesomeIcon.Search,button,Look.Soft,hint:"在插件安装器中搜索（仅显示你已添加仓库中的插件）。"))
                    Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.AllPlugins,name);
            } else if(ToolButton("管理",FontAwesomeIcon.Cog,button,ink,hint:"在插件安装器中查看"))
                Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.InstalledPlugins,name);
            ImGui.PopID();
            ImGui.SetCursorScreenPos(top);
            ImGui.Dummy(size);
        }
    }
}
