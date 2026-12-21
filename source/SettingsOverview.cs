using System;
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed partial class OptionsWindow {
        private const string Repository = "https://github.com/CandyAppleUwU/SlappyGrabby";
        private double refreshOverview, copiedUntil, stateSince;
        private string? overviewState;
        private string nearbyLabel = "", directLabel = "", autoLabel = "", integrations = "", audioLabel = "", permissionLabel = "";
        private float directShare;
        private string? nearbyNames;
        private string pairSummary = "";
        private string pausedCount = "", mutedCount = "";
        private static readonly string[] Providers = { "Lightless", "PlayerSync", "Snowcloak" };
        private string connectionHint = "";
        private static readonly string VersionHint = "复制版本号 " + SettingsWindow.BuildVersion;

        private void UpdateOverview(Settings c, bool connected) {
            nearbyNames = null;
            var direct = 0;
            var auto = 0;
            if(connected) {
                foreach(var remote in plugin.remotes.Values) {
                    if(remote.Owner == 0) continue;
                    if(plugin.AutoOnly(remote.Uid)) auto++;
                    else direct++;
                }
            }
            nearbyLabel = $"附近 {direct + auto} 人";
            directLabel = $"直接  {direct}";
            autoLabel = $"自动  {auto}";
            directShare = direct + auto == 0 ? -1 : (float)direct / (direct + auto);
            var report = plugin.autoReport;
            integrations = !c.AutoPair ? "自动配对已关闭" : !connected ? "离线" :
                Client.IsGPosing || (DateTime.UtcNow-report.At).TotalSeconds > 5 ? "未检测" :
                report.Responded.Count == 0 ? "未检测到" : string.Join("  /  ",report.Responded);
            var main = plugin.mainConfig;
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
                "已连接" => "Connected",
                "连接中..." => "Connecting...",
                "登录中..." => "Signing in...",
                "离线" => "Offline",
                "Slappy 已关闭" => "Slappy is off",
                "等待你的角色" => "Waiting for your character",
                "同步服务器地址无效" => "Invalid sync server",
                _ => "Disconnected"
            };
            return $"Slappy & Grabby {SettingsWindow.BuildVersion}\nSync: {status}\nAuto-Pair: {(autoPair ? "On" : "Off")}\nDetected integrations: {detected}";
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
            var report = plugin.autoReport;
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
            var state = !c.Enabled ? "Slappy 已关闭" : !c.SyncEnabled ? "离线" : plugin.SyncStatus;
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
                if(connected) {
                    var count = plugin.onlineText;
                    if(count.EndsWith(" 人在线",StringComparison.Ordinal) && (DateTime.UtcNow-plugin.onlineAskedAt).TotalSeconds < 60) {
                        ImGui.TextDisabled(count);
                        if(ImGui.IsItemHovered()) PluginTip.Text("主窗口最近一次获取的服务器在线人数。");
                    }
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
                    if(ImGui.IsItemHovered() && directShare >= 0) NearbyTip();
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
            if(ToolButton("Discord",FontAwesomeIcon.Comments,half,PageColour(Page.Interface),true)) Dalamud.Utility.Util.OpenLink(SettingsWindow.DiscordInvite);
            if(!rail) ImGui.SameLine();
            if(ToolButton("Ko-fi",FontAwesomeIcon.Coffee,half,PageColour(Page.Notifications),true)) Dalamud.Utility.Util.OpenLink(SettingsWindow.KofiLink);
            if(ToolButton("GitHub",FontAwesomeIcon.CodeBranch,half,blue,true)) Dalamud.Utility.Util.OpenLink(Repository);
            if(!rail) ImGui.SameLine();
            if(ToolButton("反馈问题",FontAwesomeIcon.Bug,half,PageColour(Page.Grab),true)) Dalamud.Utility.Util.OpenLink(Repository+"/issues/new");
            var copied = now < copiedUntil;
            if(ToolButton(copied ? "已复制" : "诊断信息",copied ? FontAwesomeIcon.Check : FontAwesomeIcon.Copy,width,
                copied ? mint : SettingsWindow.Soft,rail,copied ? "已复制" : "复制诊断信息：版本号、同步状态、自动配对与检测到的联动插件")) {
                UpdateOverview(c,connected);
                ImGui.SetClipboardText(Diagnostics(state,c.AutoPair,integrations));
                copiedUntil = now + 1.6;
            }
            if(ToolButton(SettingsWindow.BuildVersion,FontAwesomeIcon.InfoCircle,width,SettingsWindow.Soft,rail,VersionHint))
                ImGui.SetClipboardText(SettingsWindow.BuildVersion);
        }

        private void NearbyTip() {
            if(nearbyNames != null) {
                if(nearbyNames.Length > 0) PluginTip.Text(nearbyNames);
                return;
            }
            var names = new StringBuilder();
            foreach(var remote in plugin.remotes.Values) {
                if(remote.Owner == 0) continue;
                if(names.Length > 0) names.AppendLine();
                names.Append(plugin.identCache.TryGetValue(remote.BoundActor,out var known) ? known.Name : plugin.NameOf(remote.Owner));
            }
            nearbyNames = names.ToString();
            if(nearbyNames.Length > 0) PluginTip.Text(nearbyNames);
        }
    }
}
