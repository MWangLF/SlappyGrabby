using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginInfo;

namespace GrabbySlappy;

/// <summary>Gathers sync status, online count, auto-pair reports, nearby pairs, and support headers for the overview UI.</summary>
internal sealed class SettingsConnection(PairRoster pairRoster, AutoPairs autoPairs, Pairs pairs,
    ServerLink serverLink, OnlineCount onlineCount, Settings config, PluginLinks pluginLinks) {
    private string? nearbyNames;
    internal string SyncStatus => serverLink.SyncStatus;
    internal AutoPairs.AutoReport Report => autoPairs.Report;
    internal string SupportHeader(string summary) => HeaderOf(summary, config, pluginLinks, pairs.All.Count(r => r.Owner != 0));

    /// <summary>What an exported support log starts with.</summary>
    internal static string HeaderOf(string summary, Settings config, PluginLinks pluginLinks, int nearby) =>
        SupportSessions.Header(summary, SupportSessions.Versions(), pluginLinks.PluginsSaid(), config.SyncPairs.Count, nearby, SupportSettings.Changed(config, SettingsDefaults));

    internal string? RecentCount() {
        var count = onlineCount.Text;
        return count.EndsWith(" 人在线",StringComparison.Ordinal) && onlineCount.AskedInLastMinute ? count : null;
    }

    internal (int Direct, int Auto) Nearby(bool connected) {
        nearbyNames = null;
        var direct = 0;
        var auto = 0;
        if(connected) {
            foreach(var remote in pairs.All) {
                if(remote.Owner == 0) continue;
                if(pairRoster.AutoOnly(remote.Uid)) auto++;
                else direct++;
            }
        }
        return (direct, auto);
    }

    internal void NearbyTip() {
        if(nearbyNames != null) {
            if(nearbyNames.Length > 0) PluginTip.Text(nearbyNames);
            return;
        }
        var names = new StringBuilder();
        foreach(var remote in pairs.All) {
            if(remote.Owner == 0) continue;
            if(names.Length > 0) names.AppendLine();
            names.Append(Presence.NameAt(remote.BoundActor) ?? pairs.NameOf(remote.Owner));
        }
        nearbyNames = names.ToString();
        if(nearbyNames.Length > 0) PluginTip.Text(nearbyNames);
    }
}

internal sealed partial class OptionsWindow {
    private double refreshOverview, stateSince;
    private string? overviewState;
    private string nearbyLabel = "", directLabel = "", autoLabel = "", integrations = "", audioLabel = "", permissionLabel = "";
    private float directShare;
    private string pairSummary = "";
    private string pausedCount = "", mutedCount = "";
    private static readonly string[] Providers = { "Lightless", "PlayerSync", "Snowcloak" };
    private string connectionHint = "";
    private static readonly string VersionHint = "复制版本号 " + PluginInfo.BuildVersion;

    private void UpdateOverview(Settings c, bool connected) {
        var (direct, auto) = connection.Value.Nearby(connected);
        nearbyLabel = $"附近 {direct + auto} 人";
        directLabel = $"直接  {direct}";
        autoLabel = $"自动  {auto}";
        directShare = direct + auto == 0 ? -1 : (float)direct / (direct + auto);
        var report = connection.Value.Report;
        integrations = !c.AutoPair ? "自动配对已关闭" : !connected ? "离线" :
            Client.IsGPosing || (DateTime.UtcNow-report.At).TotalSeconds > 5 ? "未检测" :
            report.Responded.Count == 0 ? "未检测到" : string.Join("  /  ",report.Responded);
        var main = mainConfig;
        main.PairAudio.TryGetValue(main.SyncOwner,out var audio);
        audioLabel = audio?.AllMuted == true ? "配对音效已静音" : "配对音效已开启";
        var paused = 0;
        var muted = 0;
        foreach(var pair in c.SyncPairs) if(pair.Paused) paused++;
        foreach(var pref in c.AutoPairPrefs) if(pref.Paused) paused++;
        if(audio != null) foreach(var value in audio.Overrides.Values) if(value) muted++;
        pairSummary = $"{paused} 已暂停   /   {muted} 单独静音";
        pausedCount = paused.ToString();
        mutedCount = muted.ToString();
        permissionLabel = "默认权限";
        foreach(var o in Catalog) {
            if(o.Kind is (Control.Permission or Control.Touch) && IsModified(o,c)) {
                permissionLabel = "自定义权限";
                break;
            }
        }
    }

    // Clipboard data is deliberately independent of tooltips, names and the server's status text.
    private static string Diagnostics(string state, bool autoPair, string detected) {
        var status = state switch {
            "已连接" or "连接中..." or "登录中..." or "离线" or "Slappy 已关闭" or
            "等待你的角色" or "同步服务器地址无效" => state,
            _ => "未连接"
        };
        return $"Slappy & Grabby {PluginInfo.BuildVersion}\n同步：{status}\n自动配对：{(autoPair ? "开" : "关")}\n检测到的联动插件：{detected}";
    }

    private object?[]? told;                   // (the settings as they were when the support log was last told)
    private volatile string supportSaved = "";

    /// <summary>What's been changed in here: into the support log.</summary>
    private void TellChanges() {
        var now = SupportSettings.Of(mainConfig);
        if(told != null) foreach(var line in SupportSettings.Changed(now,told,"was")) Log.Act("setting",$"{new OurText(line)}");
        told = now;
    }

    private string Summary(Settings c) {
        var state = !c.Enabled ? "Slappy 已关闭" : !c.SyncEnabled ? "离线" : connection.Value.SyncStatus;
        UpdateOverview(c,state == "已连接");
        return Diagnostics(state,c.AutoPair,integrations);
    }

    private void Support(Settings c) {
        ImGui.TextWrapped("反馈问题时请附上此文件。它记录了你和他人使用 Slappy 的操作、错误信息以及修改过的设置，不包含任何角色名、同步码或密钥（人物会脱敏记为“pair 1”或“NPC 2”）。");
        ImGui.Spacing();
        var width = MathF.Min(18*Em,ImGui.GetContentRegionAvail().X);
        if(ToolButton("保存支持日志",FontAwesomeIcon.Save,width,PageColour(Page.Diagnostics),hint:"保存为单个文件并在文件夹中选中显示")) {
            supportSaved = "正在保存...";
            if(SupportLog.Now is not { } log) supportSaved = "当前没有可保存的支持日志。";
            else log.Save(connection.Value.SupportHeader(Summary(c)),(path,ex) => {
                supportSaved = path == null ? $"保存失败：{ex?.Message}" : $"已保存为 {System.IO.Path.GetFileName(path)}。";
                if(ex != null) Log.Error(ex, "[log] the support log couldn't be saved");
                if(path != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe",$"/select,\"{path}\""));
            });
        }
        if(ToolButton("复制摘要",FontAwesomeIcon.Copy,width,PageColour(Page.Diagnostics),hint:"复制版本号、同步状态、自动配对及检测到的同步插件")) {
            ImGui.SetClipboardText(Summary(c));
            supportSaved = "已复制。";
        }
        if(supportSaved.Length > 0) ImGui.TextWrapped(supportSaved);
    }

    private static void SummaryLine(string label, string value, Vector4 colour, string hint) {
        var left = ImGui.GetCursorPosX();
        var width = ImGui.GetContentRegionAvail().X;
        var x = width - ImGui.CalcTextSize(value).X;
        ImGui.BeginGroup();
        ImGui.TextUnformatted(label);
        if(x >= ImGui.CalcTextSize(label).X + 0.4f*Em) {
            ImGui.SameLine();
            ImGui.SetCursorPosX(left+x);
        }
        ImGui.TextColored(colour,value);
        ImGui.EndGroup();
        if(ImGui.IsItemHovered()) PluginTip.Text(hint);
    }

    private void ProviderStatus(Settings c, bool connected) {
        var report = connection.Value.Report;
        if(!c.AutoPair || !connected || Client.IsGPosing || (DateTime.UtcNow-report.At).TotalSeconds > 5) {
            ImGui.TextWrapped(!c.AutoPair ? "自动配对已关闭" : !connected ? "离线" :
                Client.IsGPosing ? "集体动作中暂停" : "等待检测");
            return;
        }
        foreach(var name in Providers) {
            var active = report.Active.Contains(name);
            var ready = report.Responded.Contains(name);
            SummaryLine(name,active ? "活跃" : ready ? "就绪" : "—",
                active ? PageColour(Page.Consent) : ready ? PageColour(Page.General) : Secondary,
                active ? "上次同步检测返回了角色列表。" : ready ? "已响应，当前没有可同步的角色。" :
                "无响应。该插件可能未安装、正在启动或不兼容。");
        }
    }

    private void Overview(Settings c) {
        var now = ImGui.GetTime();
        var state = !c.Enabled ? "Slappy 已关闭" : !c.SyncEnabled ? "离线" : connection.Value.SyncStatus;
        if(state == "关闭") state = "离线";
        var connected = state == "已连接";
        if(overviewState != state) {
            stateSince = overviewState == null ? now - 1 : now;
            overviewState = state;
            refreshOverview = 0;
        }
        if(now >= refreshOverview) {
            UpdateOverview(c,connected);
            connectionHint = $"{state}\n{nearbyLabel}\n{integrations}\n{pairSummary}";
            refreshOverview = now + 1;
        }

        var width = ImGui.GetContentRegionAvail().X;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var rail = width < 7 * Em;
        var half = rail ? width : (width-gap)/2;
        var blue = PageColour(Page.General);
        var mint = PageColour(Page.Walking);
        var ink = connected ? PageColour(Page.Consent) : state is "离线" or "Slappy 已关闭" ? Secondary : PageColour(Page.Notifications);
        if(rail) {
            if(ToolButton("连接状态",FontAwesomeIcon.Wifi,width,ink,true,connectionHint)) Navigate(Page.Stats);
        } else {
            ImGui.Dummy(new Vector2(0,0.3f*Em));
            var draw = ImGui.GetWindowDrawList();
            var origin = ImGui.GetCursorScreenPos();
            var dot = origin + new Vector2(0.65f*Em,0.55f*Em);
            var pulse = (float)((now-stateSince)/0.38);
            if(pulse < 1) draw.AddCircle(dot,(0.28f+0.35f*pulse)*Em,ImGui.GetColorU32(ink with { W = 1-pulse }),16);
            draw.AddCircleFilled(dot,0.23f*Em,ImGui.GetColorU32(ink),16);
            ImGui.Indent(1.5f*Em);
            ImGui.PushTextWrapPos(0);
            ImGui.TextColored(ink,state);
            if(connected && connection.Value.RecentCount() is { } count) {
                ImGui.TextDisabled(count);
                if(ImGui.IsItemHovered()) PluginTip.Text("主窗口最近一次获取的服务器在线人数。");
            }
            ImGui.Unindent(1.5f*Em);
            ImGui.PopTextWrapPos();
            if(connected) {
                ImGui.Dummy(new Vector2(0,0.55f*Em));
                ImGui.BeginGroup();
                ImGui.TextUnformatted(nearbyLabel);
                ImGui.Spacing();
                var at = ImGui.GetCursorScreenPos();
                var size = new Vector2(width,0.29f*Em);
                draw.AddRectFilled(at,at+size,ImGui.GetColorU32(directShare < 0 ? Theme(ImGuiCol.FrameBg) : mint),size.Y/2);
                if(directShare > 0) draw.AddRectFilled(at,at+new Vector2(width*directShare,size.Y),ImGui.GetColorU32(blue),size.Y/2);
                ImGui.Dummy(size);
                ImGui.Spacing();
                ImGui.TextColored(blue,directLabel);
                var autoWidth = ImGui.CalcTextSize(autoLabel).X;
                if(ImGui.CalcTextSize(directLabel).X + gap + autoWidth <= width) {
                    ImGui.SameLine();
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX()+ImGui.GetContentRegionAvail().X-autoWidth);
                }
                ImGui.TextColored(mint,autoLabel);
                ImGui.EndGroup();
                if(ImGui.IsItemHovered() && directShare >= 0) connection.Value.NearbyTip();
            }
            ImGui.Spacing();
            SummaryLine("已暂停",pausedCount,Secondary,"已暂停的直接配对与已配置的自动配对。");
            SummaryLine("已静音",mutedCount,Secondary,"仅计入单独静音，不含分组静音。");
            ImGui.Dummy(new Vector2(0,0.65f*Em));
            GroupHeading("自动配对",Page.General);
            ImGui.Spacing();
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(gap,0.5f*Em));
            ProviderStatus(c,connected);
            ImGui.PopStyleVar();
            ImGui.Dummy(new Vector2(0,0.65f*Em));
        }
        ImGui.Separator();
        ImGui.Spacing();
        var active = search.Length == 0 && !modified;
        var page = Current;
        if(ToolButton("音效",FontAwesomeIcon.VolumeUp,width,mint,rail,audioLabel,active && page == Page.Sound)) Navigate(Page.Sound);
        if(ToolButton("授权",FontAwesomeIcon.UserShield,width,PageColour(Page.Consent),rail,permissionLabel,active && page == Page.Consent)) Navigate(Page.Consent);
        if(ToolButton("统计",FontAwesomeIcon.ChartBar,width,blue,rail,null,active && page == Page.Stats)) Navigate(Page.Stats);
        var footer = (rail ? 6 : 4)*ImGui.GetFrameHeightWithSpacing()+Em;
        if(ImGui.GetContentRegionAvail().Y > footer) ImGui.SetCursorPosY(ImGui.GetCursorPosY()+ImGui.GetContentRegionAvail().Y-footer);
        ImGui.Separator();
        if(ToolButton("Discord",FontAwesomeIcon.Comments,half,PageColour(Page.Interface),true)) Dalamud.Utility.Util.OpenLink(PluginInfo.DiscordInvite);
        if(!rail) ImGui.SameLine();
        if(ToolButton("Ko-fi",FontAwesomeIcon.Coffee,half,PageColour(Page.Notifications),true)) Dalamud.Utility.Util.OpenLink(PluginInfo.KofiLink);
        if(ToolButton("GitHub",FontAwesomeIcon.CodeBranch,half,blue,true)) Dalamud.Utility.Util.OpenLink(Repository);
        if(!rail) ImGui.SameLine();
        if(ToolButton("反馈问题",FontAwesomeIcon.Bug,half,PageColour(Page.Grab),true)) Dalamud.Utility.Util.OpenLink(Repository+"/issues/new");
        if(ToolButton("诊断信息",FontAwesomeIcon.FileAlt,width,PageColour(Page.Diagnostics),rail,"用于反馈问题的支持日志与环境摘要",active && page == Page.Diagnostics)) Navigate(Page.Diagnostics);
        if(ToolButton(PluginInfo.BuildVersion,FontAwesomeIcon.InfoCircle,width,Look.Soft,rail,VersionHint))
            ImGui.SetClipboardText(PluginInfo.BuildVersion);
    }
}
