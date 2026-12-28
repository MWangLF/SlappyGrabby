using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Plugin;

namespace GrabbySlappy;

// The other plugins Slappy works with: whether each is here and running, opened from here - or found in the installer.
public sealed partial class Plugin {
    private const string Plappy = "Plappy";
    private const int PluginAskedEvery = 1000;

    private enum PluginState { Missing, Off, Outdated, Running }

    // (none of them is needed for the rest to work. The sync plugins are in the overview, by what they answer)
    private static readonly (string Id, string Name, string What)[] LinkedPlugins = {
        ("Penumbra", "Penumbra", "牵引绳外观、局部脱衣，以及在复制体上显示你的 Mod。"),
        ("Glamourer", "Glamourer", "脱衣功能，以及在复制体上显示你的服装外观。"),
        ("CustomizePlus", "Customize+", "在复制体上保留你的体型参数。"),
        ("SimpleHeels", "Simple Heels", "在 DPS 开始前自动将你与伙伴对齐位置。"),
        (Plappy, "Plappy", "双人动画库：可按你的「动画同步」权限与配对玩家一起播放动画。"),
        (Honorific, "Honorific", "将你的统计数据显示为名字上方的称号。可在「基础 → Honorific」中设置。"),
    };

    private readonly Dictionary<string, (PluginState State, string Version, bool Opens)> pluginsHere = new();
    private long pluginsAskedAt = -PluginAskedEvery;

    private static IExposedPlugin? InstalledPlugin(string id) =>
        Interface.InstalledPlugins.Where(p => p.InternalName == id).OrderByDescending(p => p.IsLoaded).FirstOrDefault();

    /// <summary>Whether it's here - asked about at most once a second.</summary>
    private (PluginState State, string Version, bool Opens) PluginHere(string id) {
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

    /// <summary>Its window - its settings, if it has no other.</summary>
    private static void OpenPlugin(string id) {
        try {
            if(InstalledPlugin(id) is not { IsLoaded: true } p) return;
            if(p.HasMainUi) p.OpenMainUi();
            else if(p.HasConfigUi) p.OpenConfigUi();
        } catch(Exception ex) { Log.Warning($"[plugins] {id} couldn't be opened: {ex.Message}"); }
    }

    private sealed partial class OptionsWindow {
        private void Dependencies() {
            var width = ImGui.GetContentRegionAvail().X;
            var frame = ImGui.GetFrameHeight();
            var pad = 0.6f*Em;
            var button = width < 26*Em ? frame : 7*Em;
            var left = pad + 1.3f*Em;
            var textWidth = MathF.Max(4*Em,width - left - button - 2*pad);
            var draw = ImGui.GetWindowDrawList();
            foreach(var (id,name,what) in LinkedPlugins) {
                var (state,version,opens) = plugin.PluginHere(id);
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
                    if(ToolButton("查找",FontAwesomeIcon.Search,button,SettingsWindow.Soft,hint:"在插件安装器中搜索（仅显示你已添加仓库中的插件）。"))
                        Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.AllPlugins,name);
                } else if(ToolButton("管理",FontAwesomeIcon.Cog,button,ink,hint:"在插件安装器中查看"))
                    Interface.OpenPluginInstallerTo(PluginInstallerOpenKind.InstalledPlugins,name);
                ImGui.PopID();
                ImGui.SetCursorScreenPos(top);
                ImGui.Dummy(size);
            }
        }
    }
}
