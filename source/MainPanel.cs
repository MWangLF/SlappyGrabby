using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed partial class SettingsWindow {
        private enum MainTab { Interact, Sync, Dps }
        private MainTab activeTab;
        private bool mini, restoreSize;
        private Vector2 expandedSize = new(558, 544);
        private readonly List<Activity> activities = new();
        private readonly record struct Activity(string Id, string Title, string Detail, string End, Action Release);

        private void ConfigureSize() {
            Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            if(mini) Flags |= ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings;
            Size = mini ? new Vector2(366, 68) : expandedSize;
            SizeCondition = mini || restoreSize ? ImGuiCond.Always : ImGuiCond.FirstUseEver;
            SizeConstraints = mini ? null : new WindowSizeConstraints {
                MinimumSize = new Vector2(360, 320), MaximumSize = new Vector2(4000, 4000),
            };
        }

        public override void PreOpenCheck() {
            if(!IsOpen || (!mini && !restoreSize)) return;
            ConfigureSize();
        }

        public override void OnClose() {
            if(mini) { mini = false; restoreSize = true; }
        }

        private void TickKeyCapture() {
            var frame = ImGui.GetFrameCount();
            if(keysDrawnFrame == frame) return;
            keysDrawnFrame = frame;
            plugin.CaptureGuardTick();
            if(plugin.CapturingKey != 0) CaptureKey(plugin.config);
        }

        public override void Draw() {
            TickKeyCapture();
            if(mini) { DrawMini(); return; }
            if(restoreSize) {
                restoreSize = false;
                SizeCondition = ImGuiCond.FirstUseEver;
            }
            var config = plugin.config;
            var s = Scale;
            var width = ImGui.GetContentRegionAvail().X;
            var changed = UiTheme.WindowHeader(config, string.Empty, () => IsOpen = false, () => {
                expandedSize = ImGui.GetWindowSize() / s;
                mini = true;
            });
            DrawNavigation(width);
            UiTheme.PanelRule();
            var bodyH = MathF.Max(1, ImGui.GetContentRegionAvail().Y - 60 * s);
            if(ImGui.BeginChild($"##main{activeTab}", new Vector2(0, bodyH), false)) {
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 12 * s);
                var innerW = ImGui.GetContentRegionAvail().X;
                plugin.layoutLeft = ImGui.GetCursorPosX();
                plugin.layoutWidth = innerW;
                if(!string.IsNullOrEmpty(plugin.hookProblem)) ImGui.TextColored(UiTheme.Danger, plugin.hookProblem);
                ImGui.BeginDisabled(!config.Enabled);
                switch(activeTab) {
                    case MainTab.Interact: DrawInteractTab(innerW); break;
                    case MainTab.Sync: changed |= plugin.DrawSyncSettings(); break;
                    case MainTab.Dps: changed |= DrawDpsTab(innerW); break;
                }
                ImGui.EndDisabled();
            }
            ImGui.EndChild();
            UiTheme.PanelRule();
            changed |= DrawFooter(width);
            if(changed) plugin.Save();
        }

        private void DrawNavigation(float width) {
            var s = Scale;
            var at = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            var dev = plugin.IsDev();
            var side = width < 420 * s ? 27 * s : 40 * s;
            var toolGap = width < 420 * s ? 1 * s : 9 * s;
            var actionsX = width - (dev ? 4 : 3) * side - (dev ? 3 : 2) * toolGap;
            var step = MathF.Min(107 * s, actionsX / 3);
            var size = new Vector2(step - (step < 85 * s ? 2 : 9) * s, 38 * s);
            var near = 0;
            foreach(var remote in plugin.remotes.Values) if(remote.Owner != 0) ++near;
            var dps = false;
            for(var w = 0; w < 5; w++) dps |= plugin.GivingIn(w) || plugin.ReceivingIn(w);
            Tab(MainTab.Interact, "互动", FontAwesomeIcon.HandHoldingHeart);
            Tab(MainTab.Sync, near > 0 && step >= 92 * s ? $"同步 {near}" : "同步", FontAwesomeIcon.Wifi);
            Tab(MainTab.Dps, step >= 88 * s ? "DPS 18+" : "DPS", FontAwesomeIcon.Fire);
            Tip("动态插入系统（18+）");
            ImGui.SetCursorScreenPos(at + new Vector2(actionsX, (size.Y - side) / 2));
            if(dev) {
                if(UiTheme.ToolButton("dev", FontAwesomeIcon.Wrench, "开发者工具", side)) plugin.devWindow.Toggle();
                ImGui.SameLine(0, toolGap);
            }
            if(UiTheme.ToolButton("stats", FontAwesomeIcon.ChartBar, "你的统计", side)) plugin.statsWindow.Toggle();
            ImGui.SameLine(0, toolGap);
            if(UiTheme.ToolButton("keys", FontAwesomeIcon.Keyboard, "按键设置", side)) plugin.optionsWindow.ShowKeys();
            ImGui.SameLine(0, toolGap);
            if(UiTheme.ToolButton("settings", FontAwesomeIcon.Cog, "设置与使用引导", side)) plugin.optionsWindow.Toggle();
            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, size.Y + 7 * s));

            void Tab(MainTab tab, string label, FontAwesomeIcon icon) {
                var pos = at + new Vector2((int)tab * step, 0);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton($"##nav{tab}", size)) activeTab = tab;
                var selected = activeTab == tab;
                if(selected || ImGui.IsItemHovered()) draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(selected ? UiTheme.AccentSoft : TileHover), size.Y / 2);
                var color = selected ? Coral : Muted;
                var text = ImGui.CalcTextSize(label);
                var offset = text.X + 34 * s <= size.X ? 23 * s : 0;
                var start = pos + (size - text - new Vector2(offset, 0)) / 2;
                if(offset > 0) {
                    var center = new Vector2(start.X + 8 * s, pos.Y + size.Y / 2);
                    if(tab != MainTab.Interact || !UiTheme.GlyphAt(draw, center, UiTheme.Glyph.Grid, color, 19 * s)) IconText(draw, center, icon, color, 1f);
                }
                draw.AddText(start + new Vector2(offset, 0), ImGui.GetColorU32(color), label);
                if(tab == MainTab.Dps && dps) draw.AddCircleFilled(pos + new Vector2(size.X - 7 * s, 6 * s), 3 * s, ImGui.GetColorU32(Amber));
            }
        }

        private bool DrawFooter(float width) {
            var s = Scale;
            var at = ImGui.GetCursorScreenPos();
            var draw = ImGui.GetWindowDrawList();
            var config = plugin.config;
            var changed = false;
            var mid = at.Y + 29 * s;
            if(activeTab == MainTab.Sync && config.Enabled && config.SyncEnabled) {
                ImGui.SetCursorScreenPos(new Vector2(at.X, mid - 11 * s));
                changed = plugin.DrawSyncAutoSwitch();
            } else {
                var status = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : plugin.SyncStatus;
                var connected = status == "已连接";
                if(connected) plugin.KeepOnlineCount();
                var hint = connected ? $"同步已连接 · {plugin.onlineText}" : status;
                var color = connected ? Good : config.Enabled && config.SyncEnabled ? Wait : Muted;
                draw.AddCircleFilled(new Vector2(at.X + 9 * s, mid), 4 * s, ImGui.GetColorU32(color));
                var limit = at.X + width - 174 * s;
                draw.PushClipRect(at, new Vector2(limit, at.Y + 46 * s), true);
                draw.AddText(new Vector2(at.X + 21 * s, mid - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(Muted), connected ? "同步已连接" : status);
                draw.PopClipRect();
                ImGui.Dummy(new Vector2(limit - at.X, 42 * s));
                Tip(hint);
            }
            ImGui.SetCursorScreenPos(new Vector2(at.X + width - 168 * s, mid - 16 * s));
            if(UiTheme.ToolButton("more", FontAwesomeIcon.EllipsisH, "版本与社区")) ImGui.OpenPopup("##community");
            if(ImGui.BeginPopup("##community")) {
                ImGui.TextDisabled($"Slappy & Grabby  v{BuildVersion}");
                if(ImGui.MenuItem("Discord")) Dalamud.Utility.Util.OpenLink(DiscordInvite);
                if(ImGui.MenuItem("Ko-Fi")) Dalamud.Utility.Util.OpenLink(KofiLink);
                ImGui.EndPopup();
            }
            ImGui.SetCursorScreenPos(new Vector2(at.X + width - 126 * s, mid - 20 * s));
            StopButton(126 * s, 40 * s);
            return changed;
        }

        private void StopButton(float width, float height) {
            if(UiTheme.SoftButton("stopAll", "全部停止", FontAwesomeIcon.StopCircle, width, height, danger: true)) StopAll();
            Tip("松开双手，结束同行、拥抱、亲吻、DPS 和打斗，收起手机并停止肢体松垂。\n玩具请在设置的玩具页单独停止。");
        }

        private void CollectActivities() {
            activities.Clear();
            foreach(var h in plugin.hands) {
                if(h is not { Releasing: false } || h.Zone < 0 || h.Zone >= ZoneDef.All.Length) continue;
                var zone = ZoneDef.All[h.Zone];
                var holding = !h.Leash && zone.Kind == ZoneKind.Hand;
                var side = h.Side;
                var hand = side == 0 ? "左手" : "右手";
                var title = holding ? "正在牵手" : h.Leash ? "牵引绳" : h.Finger ? "阴道" : zone.Name;
                activities.Add(new($"hand{side}", title, $"{hand}  ·  {plugin.NameOf(h.Actor)}", "松手", () => plugin.EndHandFromUi(side)));
            }
            if(plugin.KissingNow(out var kissed)) activities.Add(new("kiss", "亲吻中", plugin.NameOf(kissed), "结束", plugin.EndKissFromUi));
            if(plugin.hugOn != 0) activities.Add(new("hug", "拥抱中", plugin.NameOf(plugin.hugOn), "松开", plugin.HugRelease));
            foreach(var c in plugin.carries) activities.Add(new($"carry{c.Target:X}", "抱起中", c.Name.Length > 0 ? c.Name : plugin.NameOf(c.Target), "放下", () => plugin.CarryStopOne(c, string.Empty)));
            foreach(var l in plugin.leashLines) activities.Add(new($"line{l.Actor:X}", "牵引绳", plugin.NameOf(l.Actor), "解开", () => plugin.UnclipLeash(l.Actor)));
            if(plugin.leashLines.Count == 0 && plugin.leashCarry) activities.Add(new("leash", "牵引绳", "拿在手里", "收起", () => { plugin.HideMyLeashNow(); plugin.leashCarry = false; }));
            if(plugin.fightOn) activities.Add(new("fight", "打斗中", "正在进行", "退出", () => plugin.FightCommand("leave")));
            if(plugin.phoneUp) activities.Add(new("phone", "手机", "拿在手里", "收起", plugin.PutPhoneAway));
            if((plugin.config.DangleParts & LooseAll) != 0) activities.Add(new("dangle", "布娃娃", "肢体松垂中", "结束", () => { plugin.config.DangleParts = 0; plugin.Save(); }));
        }

        private void DrawMini() {
            var s = Scale;
            var at = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var mid = at.Y + ImGui.GetContentRegionAvail().Y / 2;
            CollectActivities();
            var active = plugin.config.Enabled && activities.Count > 0;
            var title = active ? activities[0].Title : plugin.config.Enabled ? "空闲" : "已暂停";
            if(active && title == "正在牵手") title = "牵手中";
            if(!active && plugin.config.Enabled) {
                for(int i = 0; i < 5; ++i) if(plugin.GivingIn(i) || plugin.ReceivingIn(i)) { title = "DPS 中"; break; }
            }
            ImGui.SetCursorScreenPos(new Vector2(at.X, mid - 17 * s));
            if(UiTheme.ThemeButton(plugin.config, 34 * s)) plugin.Save();
            var right = at.X + width;
            var left = at.X + 38 * s;
            var limit = right - (active ? 233 : 163) * s;
            ImGui.SetCursorScreenPos(new Vector2(left, mid - 19 * s));
            UiTheme.DragHandle(new Vector2(limit - left, 38 * s));
            Tip(active ? $"{activities[0].Title} · {activities[0].Detail}\n拖动此处移动工具条" : "拖动此处移动工具条");
            var draw = ImGui.GetWindowDrawList();
            draw.PushClipRect(new Vector2(left, at.Y), new Vector2(limit, mid + 20 * s), true);
            draw.AddText(new Vector2(left + 4 * s, mid - ImGui.GetTextLineHeight() / 2), ImGui.GetColorU32(White), title);
            draw.PopClipRect();
            if(active) {
                var first = activities[0];
                ImGui.SetCursorScreenPos(new Vector2(limit, mid - 17 * s));
                if(UiTheme.SoftButton("mini" + first.Id, first.End, width: 61 * s, height: 34 * s)) first.Release();
            }
            ImGui.SetCursorScreenPos(new Vector2(right - 163 * s, mid - 17 * s));
            StopButton(120 * s, 34 * s);
            ImGui.SetCursorScreenPos(new Vector2(right - 32 * s, mid - 16 * s));
            if(UiTheme.ToolButton("expand", FontAwesomeIcon.Expand, "展开主窗口")) { mini = false; restoreSize = true; }
        }

        private void DrawActivity(float width) {
            CollectActivities();
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var first = true;
            void Row(string title, string detail, Activity? activity) {
                var at = ImGui.GetCursorScreenPos();
                var h = (first ? 94 : 65) * s;
                var mid = at.Y + h / 2;
                draw.AddRectFilled(at, at + new Vector2(width, h), ImGui.GetColorU32(UiTheme.AccentSoft), 17 * s);
                var x = at.X + 20 * s;
                var right = at.X + width;
                var cats = first && width >= 432 * s;
                var labelEnd = right - (cats ? 194 : 12) * s;
                if(cats) UiTheme.Mascots(new Vector2(right - 110 * s, mid), false);
                if(activity is { } a) {
                    var btn = MathF.Min(x + MathF.Max(122 * s, ImGui.CalcTextSize(detail).X + 12 * s), labelEnd - 78 * s);
                    ImGui.SetCursorScreenPos(new Vector2(btn, mid - 19 * s));
                    if(UiTheme.RaisedButton(a.Id, a.End, new Vector2(78, 38) * s, UiTheme.CardBg, Coral, 19 * s)) a.Release();
                    Tip($"{a.End} · {detail}");
                    labelEnd = btn - 7 * s;
                }
                draw.PushClipRect(at, new Vector2(labelEnd, at.Y + h), true);
                var line = ImGui.GetTextLineHeight();
                draw.AddText(new Vector2(x, mid - line - 8 * s), ImGui.GetColorU32(White), title);
                draw.AddText(new Vector2(x, mid + 7 * s), ImGui.GetColorU32(Muted), detail);
                draw.PopClipRect();
                ImGui.SetCursorScreenPos(at);
                ImGui.Dummy(new Vector2(width, h));
                first = false;
            }
            if(activities.Count == 0) Row("当前没有进行中的互动", "选中目标后，点击下方动作", null);
            foreach(var item in activities) Row(item.Title, item.Detail, item);
        }

        private void DrawActions(float width, string title, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] actions, bool tall) {
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            var gap = 10 * s;
            var rowH = (tall ? 84 : 46) * s;
            var head = MathF.Max(44 * s, ImGui.GetTextLineHeight() + 12 * s);
            var y = at.Y + (head - ImGui.GetTextLineHeight()) / 2;
            draw.AddText(new Vector2(at.X + 2 * s, y), ImGui.GetColorU32(White), title);
            if(tall) {
                const string hint = "右键动作可绑定按键";
                draw.AddText(new Vector2(at.X + width - ImGui.CalcTextSize(hint).X, y), ImGui.GetColorU32(Muted), hint);
            }
            var least = MathF.Max(78 * s, ImGui.CalcTextSize("亲吻目标").X + 12 * s);
            var across = Math.Clamp((int)((width + gap) / (least + gap)), 1, actions.Length);
            var rows = (actions.Length + across - 1) / across;
            for(int i = 0; i < actions.Length; i++) {
                var a = actions[i];
                var n = Math.Min(across, actions.Length - i / across * across);
                var w = (width - (n - 1) * gap) / n;
                var pos = at + new Vector2(i % across * (w + gap), head + i / across * (rowH + gap));
                var size = new Vector2(w, rowH);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton("##tile" + a.Id, size)) a.Do();
                var hovered = ImGui.IsItemHovered();
                var bg = a.Lit ? (hovered ? UiTheme.AccentHover : UiTheme.Accent) : hovered ? TileHover : tall ? CardBg : TileBg;
                var ink = a.Lit ? UiTheme.OnAccent : White;
                UiTheme.Shadow(pos, size, 15 * s, ImGui.IsItemActive(), hovered);
                if(ImGui.IsItemActive()) pos.Y += 1.5f * s;
                draw.AddRectFilled(pos, pos + size, ImGui.GetColorU32(bg), 15 * s);
                if(!a.Lit && tall) draw.AddRect(pos, pos + size, ImGui.GetColorU32(hovered ? ActiveBorder : CardBorder), 15 * s);
                var text = ImGui.CalcTextSize(a.Label);
                var center = pos + size / 2;
                var split = tall || w < text.X + 36 * s;
                var icon = split ? center - new Vector2(0, rowH * 0.16f) : center - new Vector2(text.X / 2 + 5 * s, 0);
                var glyph = a.Id == "hug" ? UiTheme.Glyph.Hug : UiTheme.Artwork(a.Icon);
                var color = a.Lit ? ink : tall ? Coral : Teal;
                if(!UiTheme.GlyphAt(draw, icon, glyph, color, (tall ? 26 : 20) * s)) IconText(draw, icon, a.Icon, color, 1f);
                draw.AddText(center - text / 2 + (split ? new Vector2(0, rowH * 0.21f) : new Vector2(13 * s, 0)), ImGui.GetColorU32(ink), a.Label);
                if(a.Lit && tall) IconText(draw, pos + new Vector2(w - 14 * s, 14 * s), FontAwesomeIcon.Check, ink, 0.8f);
                Tip(a.Tip);
                BindPopup(a.Id, a.Label, TileKey(a.Id), TileCommand(a.Id));
            }
            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, head + rows * rowH + (rows - 1) * gap));
        }
    }
}
