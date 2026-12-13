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

        private const float MainContentFadeOutDuration = 0.065f;
        private const float MainContentFadeInDuration = 0.10f;
        private static readonly Vector2 DefaultMainSize = new(436, 358);
        private static readonly Vector2 DefaultMiniSize = new(312, 46);

        private MainTab activeTab;
        private BezierTween tabSlide;
        private BezierTween mainContentFade;
        private readonly WindowModeTransition modeTransition = new();
        private RectF? lastMainRect, lastMiniRect;
        private Vector2? pendingMiniPos;
        private bool closingToMini, focusMain, focusMini, focusTransition;
        private readonly List<Activity> activities = new();
        private readonly record struct Activity(string Id, string Title, string Detail, string End, Action Release);

        // Foreground morphing context menu state (Tooltip <-> Right-click bind/command menu)
        private readonly record struct BindMenuTarget(string Id, string Label, int KeyId, string Command);
        private BindMenuTarget? activeBindMenu;
        private int bindMenuHoveredRow = -1;
        private bool bindMenuJustOpened;

        internal Window Mini { get; private set; } = null!;
        internal Window Transition { get; private set; } = null!;

        private void ConfigureSize() {
            Mini ??= new MiniWindow(this);
            Transition ??= new TransitionWindow(this);
            Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
            DisableFadeInFadeOut = true;
            Size = DefaultMainSize;
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints {
                MinimumSize = new Vector2(372, 300),
                MaximumSize = new Vector2(4000, 4000),
            };
            mainContentFade.Snap(1f);
        }

        internal void OpenMain() {
            if(Mini.IsOpen || closingToMini || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
                SwitchToMain();
            } else if(!(modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Main)) {
                closingToMini = false;
                mainContentFade.Snap(1f);
                DisableWindowSounds = false;
                Transition.IsOpen = false;
                Mini.IsOpen = false;
                IsOpen = true;
                focusMain = true;
            }
        }

        internal void ToggleMain() {
            if(Mini.IsOpen || closingToMini || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
                SwitchToMain();
            } else if(IsOpen) {
                IsOpen = false;
            } else {
                OpenMain();
            }
        }

        internal void PollTransition() {
            var dt = UiTheme.DeltaTime;
            if(closingToMini) {
                var a = mainContentFade.Step(0f, dt, MainContentFadeOutDuration);
                if(!IsOpen || mainContentFade.Settled || a <= 0.01f) {
                    closingToMini = false;
                    mainContentFade.Snap(0f);
                    BeginMiniMorph();
                }
            } else if(IsOpen && !mainContentFade.Settled) {
                mainContentFade.Step(1f, dt, MainContentFadeInDuration);
            }

            if(modeTransition.Active && modeTransition.Step(dt)) {
                Transition.IsOpen = false;
                if(modeTransition.CompletedTarget == WindowModeTransition.Target.Mini) {
                    Mini.IsOpen = true;
                    focusMini = true;
                } else if(modeTransition.CompletedTarget == WindowModeTransition.Target.Main) {
                    IsOpen = true;
                    focusMain = true;
                    mainContentFade.ResetFrom(0f, 1f, MainContentFadeInDuration);
                }
            }

            if(!IsOpen && !Mini.IsOpen && !Transition.IsOpen) {
                if(activeBindMenu != null) activeBindMenu = null;
                if(!plugin.optionsWindow.IsOpen) UiTheme.CancelAllOverlays();
            } else if(activeBindMenu != null && !UiTheme.IsContextMenuVisible) {
                activeBindMenu = null;
            }
        }

        internal void SwitchToMini() {
            if(closingToMini || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) return;
            CloseBindMenu();
            UiTheme.CancelAllOverlays();
            closingToMini = true;
            mainContentFade.ResetFrom(mainContentFade.Current, 0f, MainContentFadeOutDuration);
        }

        private void BeginMiniMorph() {
            var s = Scale;
            var display = ImGui.GetIO().DisplaySize;
            var mainRect = lastMainRect ?? RectF.CenteredAt(display * 0.5f, DefaultMainSize * s, Vector2.Zero, display);
            var miniSize = DefaultMiniSize * s;
            var targetMini = lastMiniRect ?? WindowModeTransition.DefaultMiniRect(mainRect, miniSize, display);
            if(lastMiniRect == null) pendingMiniPos = targetMini.Min;
            DisableWindowSounds = true;
            IsOpen = false;
            Mini.IsOpen = false;
            Transition.IsOpen = true;
            focusTransition = true;
            modeTransition.Start(WindowModeTransition.Target.Mini, mainRect, targetMini);
        }

        internal void SwitchToMain() {
            if(closingToMini) {
                closingToMini = false;
                mainContentFade.ResetFrom(mainContentFade.Current, 1f, MainContentFadeInDuration);
                return;
            }
            CloseBindMenu();
            UiTheme.CancelAllOverlays();
            var s = Scale;
            var display = ImGui.GetIO().DisplaySize;
            var mainSize = lastMainRect?.Size ?? DefaultMainSize * s;
            var miniSize = DefaultMiniSize * s;
            var miniRect = lastMiniRect ?? (modeTransition.Active ? modeTransition.MiniRect
                : lastMainRect is { } knownMain ? WindowModeTransition.DefaultMiniRect(knownMain, miniSize, display)
                : RectF.CenteredAt(display * 0.5f, miniSize, Vector2.Zero, display));
            var targetMain = lastMainRect ?? WindowModeTransition.DefaultMainRect(miniRect, mainSize, display);
            DisableWindowSounds = true;
            IsOpen = false;
            Mini.IsOpen = false;
            Transition.IsOpen = true;
            focusTransition = true;
            modeTransition.Start(WindowModeTransition.Target.Main, miniRect, targetMain);
        }

        private void TickKeyCapture() {
            var frame = ImGui.GetFrameCount();
            if(keysDrawnFrame == frame) return;
            keysDrawnFrame = frame;
            plugin.CaptureGuardTick();
            if(plugin.CapturingKey != 0) CaptureKey(plugin.config);
        }

        public override void PreDraw() {
            themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true);
            if(focusMain) {
                focusMain = false;
                ImGui.SetNextWindowFocus();
            }
        }

        public override void Draw() {
            TickKeyCapture();
            var winPos = ImGui.GetWindowPos();
            var winSize = ImGui.GetWindowSize();
            lastMainRect = new RectF(winPos, winPos + winSize);

            var contentAlpha = mainContentFade.Current;
            var fading = contentAlpha < 0.999f;
            if(fading) ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * contentAlpha);
            if(closingToMini) ImGui.BeginDisabled();

            var config = plugin.config;
            var s = Scale;
            var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
            var changed = UiTheme.WindowHeader(config, string.Empty, () => IsOpen = false, SwitchToMini);
            DrawNavigation(width);
            UiTheme.PanelRule();

            var footerH = MathF.Round(34f * s);
            var bodyH = MathF.Max(1f, MathF.Floor(ImGui.GetContentRegionAvail().Y - footerH - MathF.Round(6f * s)));
            ImGui.PushStyleColor(ImGuiCol.ChildBg, UiTheme.SurfaceBg);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, UiTheme.Snap(new Vector2(8f, 8f) * s));
            if(ImGui.BeginChild($"##main_{activeTab}", new Vector2(width, bodyH), false)) {
                var innerW = MathF.Floor(ImGui.GetContentRegionAvail().X);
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
            ImGui.PopStyleVar();
            ImGui.PopStyleColor();

            changed |= DrawFooter(width, footerH);

            if(closingToMini) ImGui.EndDisabled();
            if(fading) ImGui.PopStyleVar();
            if(changed) plugin.Save();

            StepBindContextMenuHitLayer();
        }

        private void DrawNavigation(float width) {
            var s = Scale;
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var dev = plugin.IsDev();
            var btnSide = MathF.Round(26f * s);
            var btnGap = MathF.Round(4f * s);
            var toolCount = dev ? 4 : 3;
            var toolsW = toolCount * btnSide + (toolCount - 1) * btnGap;
            var tabAreaW = MathF.Max(120f * s, width - toolsW - MathF.Round(10f * s));
            var tabH = MathF.Round(28f * s);
            var tabGap = MathF.Round(4f * s);
            var tabW = MathF.Floor(MathF.Min(96f * s, (tabAreaW - tabGap * 2f) / 3f));

            var near = 0;
            foreach(var remote in plugin.remotes.Values) if(remote.Owner != 0) ++near;
            var dpsActive = false;
            for(var w = 0; w < 5; w++) dpsActive |= plugin.GivingIn(w) || plugin.ReceivingIn(w);

            var slideX = tabSlide.Step((int)activeTab, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut);
            var indMin = UiTheme.Snap(at + new Vector2(slideX * (tabW + tabGap), 0f));
            var indMax = indMin + new Vector2(tabW, tabH);
            UiTheme.DrawBevelBox(draw, indMin, indMax, UiTheme.Accent, Vector4.Zero,
                UiTheme.ControlRounding, pressed: false, shadow: true);

            Tab(MainTab.Interact, "互动", FontAwesomeIcon.ThLarge);
            Tab(MainTab.Sync, near > 0 && tabW >= 78f * s ? $"同步 {near}" : "同步", FontAwesomeIcon.Wifi);
            Tab(MainTab.Dps, tabW >= 78f * s ? "DPS 18+" : "DPS", FontAwesomeIcon.Fire);
            UiTheme.Hint("动态插入系统（18+）");

            var toolX = at.X + width - toolsW;
            var toolY = MathF.Floor(at.Y + (tabH - btnSide) * 0.5f);
            ImGui.SetCursorScreenPos(new Vector2(toolX, toolY));
            if(dev) {
                if(UiTheme.ToolButton("dev", FontAwesomeIcon.Wrench, "开发者工具", btnSide, plugin.devWindow.IsOpen)) plugin.devWindow.Toggle();
                ImGui.SameLine(0, btnGap);
            }
            if(UiTheme.ToolButton("stats", FontAwesomeIcon.ChartBar, "你的统计", btnSide, plugin.statsWindow.IsOpen)) plugin.statsWindow.Toggle();
            ImGui.SameLine(0, btnGap);
            if(UiTheme.ToolButton("keys", FontAwesomeIcon.Keyboard, "按键设置", btnSide)) plugin.optionsWindow.ShowKeys();
            ImGui.SameLine(0, btnGap);
            if(UiTheme.ToolButton("settings", FontAwesomeIcon.Cog, "详细设置与使用引导", btnSide, plugin.optionsWindow.IsOpen)) plugin.optionsWindow.Toggle();

            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, tabH + MathF.Round(4f * s)));

            void Tab(MainTab tab, string label, FontAwesomeIcon icon) {
                var pos = UiTheme.Snap(at + new Vector2((int)tab * (tabW + tabGap), 0f));
                var sz = new Vector2(tabW, tabH);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton($"##nav{tab}", sz)) activeTab = tab;
                var selected = activeTab == tab;
                var hovered = ImGui.IsItemHovered();
                if(!selected && hovered)
                    draw.AddRectFilled(pos, pos + sz, ImGui.GetColorU32(UiTheme.TileHover), UiTheme.ControlRounding);
                var color = selected ? UiTheme.OnAccent : hovered ? UiTheme.Text : UiTheme.TextMuted;
                var text = ImGui.CalcTextSize(label);
                var showIcon = text.X + 26f * s <= sz.X;
                var iconSpace = showIcon ? MathF.Round(18f * s) : 0f;
                var startX = MathF.Floor(pos.X + (sz.X - text.X - iconSpace) * 0.5f);
                var midY = MathF.Floor(pos.Y + sz.Y * 0.5f);
                if(showIcon) {
                    var iconCenter = new Vector2(startX + MathF.Round(6f * s), midY);
                    if(tab == MainTab.Interact) UiTheme.DrawGridIcon(draw, iconCenter, color);
                    else UiTheme.DrawIcon(draw, icon, iconCenter, color);
                }
                draw.AddText(new Vector2(startX + iconSpace, MathF.Floor(midY - text.Y * 0.5f)), ImGui.GetColorU32(color), label);
                if(tab == MainTab.Dps && dpsActive)
                    draw.AddCircleFilled(pos + new Vector2(sz.X - MathF.Round(6f * s), MathF.Round(6f * s)), MathF.Round(2.8f * s),
                        ImGui.GetColorU32(selected ? UiTheme.OnAccent : UiTheme.Rose), 10);
            }
        }

        private bool DrawFooter(float width, float height) {
            var s = Scale;
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var config = plugin.config;
            var changed = false;
            var mid = MathF.Floor(at.Y + height * 0.5f);
            var stopW = MathF.Round(MathF.Max(88f * s, ImGui.CalcTextSize("全部停止").X + 34f * s));
            var btnH = MathF.Round(26f * s);
            var moreSide = MathF.Round(26f * s);
            var rightBlock = stopW + moreSide + MathF.Round(6f * s);

            if(activeTab == MainTab.Sync && config.Enabled && config.SyncEnabled) {
                ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - 9f * s)));
                changed = plugin.DrawSyncAutoSwitch();
            } else {
                var status = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : plugin.SyncStatus;
                var connected = status == "已连接";
                if(connected) plugin.KeepOnlineCount();
                var hint = connected ? $"同步已连接 · {plugin.onlineText}" : status;
                var color = connected ? Good : config.Enabled && config.SyncEnabled ? Wait : Muted;
                var dotCenter = new Vector2(at.X + MathF.Round(6f * s), mid);
                draw.AddCircleFilled(dotCenter, MathF.Round(3.5f * s), ImGui.GetColorU32(color), 12);
                var textRoom = MathF.Max(10f, width - rightBlock - MathF.Round(22f * s));
                UiTheme.Label(draw, new Vector2(at.X + MathF.Round(16f * s), mid), textRoom, connected ? "同步已连接" : status, Muted);
                ImGui.SetCursorScreenPos(at);
                ImGui.Dummy(new Vector2(width - rightBlock - MathF.Round(6f * s), height));
                UiTheme.Hint(hint);
            }

            var moreX = at.X + width - rightBlock;
            ImGui.SetCursorScreenPos(new Vector2(moreX, MathF.Floor(mid - moreSide * 0.5f)));
            if(UiTheme.ToolButton("more", FontAwesomeIcon.EllipsisH, "版本与社区", moreSide)) ImGui.OpenPopup("##community");
            if(ImGui.BeginPopup("##community")) {
                ImGui.TextDisabled($"Slappy & Grabby  v{BuildVersion}");
                ImGui.Separator();
                if(ImGui.MenuItem("Discord")) Dalamud.Utility.Util.OpenLink(DiscordInvite);
                if(ImGui.MenuItem("Ko-Fi")) Dalamud.Utility.Util.OpenLink(KofiLink);
                ImGui.EndPopup();
            }

            ImGui.SetCursorScreenPos(new Vector2(at.X + width - stopW, MathF.Floor(mid - btnH * 0.5f)));
            StopButton(stopW, btnH);

            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, height));
            return changed;
        }

        private void StopButton(float width, float height) {
            if(UiTheme.SoftButton("stopAll", "全部停止", FontAwesomeIcon.StopCircle, width, height, danger: true)) StopAll();
            UiTheme.Hint("松开所有手、牵引绳、拥抱、布娃娃、手机和打斗。（/slappy stop）");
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
                activities.Add(new($"hand{side}", title, $"{hand} · {plugin.NameOf(h.Actor)}", "松手", () => plugin.EndHandFromUi(side)));
            }
            if(plugin.KissingNow(out var kissed))
                activities.Add(new("kiss", "亲吻中", plugin.NameOf(kissed), "结束", plugin.EndKissFromUi));
            if(plugin.hugOn != 0)
                activities.Add(new("hug", "拥抱中", plugin.NameOf(plugin.hugOn), "松开", plugin.HugRelease));
            foreach(var c in plugin.carries)
                activities.Add(new($"carry{c.Target:X}", "抱起中", c.Name.Length > 0 ? c.Name : plugin.NameOf(c.Target), "放下", () => plugin.CarryStopOne(c, string.Empty)));
            foreach(var l in plugin.leashLines)
                activities.Add(new($"line{l.Actor:X}", "牵引绳", plugin.NameOf(l.Actor), "解开", () => plugin.UnclipLeash(l.Actor)));
            if(plugin.leashLines.Count == 0 && plugin.leashCarry)
                activities.Add(new("leash", "牵引绳", "拿在手里", "收起", () => { plugin.HideMyLeashNow(); plugin.leashCarry = false; }));
            if(plugin.fightOn)
                activities.Add(new("fight", "打斗中", "正在进行", "退出", () => plugin.FightCommand("leave")));
            if(plugin.phoneUp)
                activities.Add(new("phone", "手机", "拿在手里", "收起", plugin.PutPhoneAway));
            if((plugin.config.DangleParts & LooseAll) != 0)
                activities.Add(new("dangle", "布娃娃", "肢体松垂中", "结束", () => { plugin.config.DangleParts = 0; plugin.Save(); }));
        }

        private void DrawActivity(float width) {
            CollectActivities();
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();

            if(activities.Count == 0) {
                var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                var h = MathF.Round(34f * s);
                UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, h), UiTheme.CardBg, UiTheme.BorderSubtle, UiTheme.CardRounding, shadow: true);
                var mid = MathF.Floor(at.Y + h * 0.5f);
                UiTheme.DrawIcon(draw, FontAwesomeIcon.InfoCircle, new Vector2(at.X + MathF.Round(15f * s), mid), UiTheme.TextMuted);
                UiTheme.Label(draw, new Vector2(at.X + MathF.Round(28f * s), mid), width - MathF.Round(38f * s),
                    "当前无进行中的互动 · 选中目标后点击下方动作", UiTheme.TextMuted);
                ImGui.Dummy(new Vector2(width, h));
                return;
            }

            foreach(var item in activities) {
                var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                var h = MathF.Round(44f * s);
                var mid = MathF.Floor(at.Y + h * 0.5f);
                var endW = MathF.Round(MathF.Max(54f * s, ImGui.CalcTextSize(item.End).X + 20f * s));
                var endH = MathF.Round(24f * s);
                var fill = Vector4.Lerp(UiTheme.CardBg, UiTheme.Accent, UiTheme.CurrentDark ? 0.16f : 0.10f);
                UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, h), fill, UiTheme.WithAlpha(UiTheme.BorderActive, 0.45f),
                    UiTheme.CardRounding, pressed: false, shadow: true);
                // Crisp left accent bar
                draw.AddRectFilled(at + new Vector2(1f, 4f), at + new Vector2(MathF.Round(4f * s), h - 4f),
                    ImGui.GetColorU32(UiTheme.Accent), MathF.Round(1.5f * s));

                var btnX = at.X + width - endW - MathF.Round(8f * s);
                ImGui.SetCursorScreenPos(new Vector2(btnX, MathF.Floor(mid - endH * 0.5f)));
                if(UiTheme.SoftButton("end_" + item.Id, item.End, width: endW, height: endH)) item.Release();
                UiTheme.Hint($"{item.End} · {item.Detail}");

                var textX = at.X + MathF.Round(12f * s);
                var textW = MathF.Max(20f, btnX - textX - MathF.Round(8f * s));
                var line = ImGui.GetTextLineHeight();
                UiTheme.Label(draw, new Vector2(textX, MathF.Floor(mid - line * 0.45f)), textW, item.Title, UiTheme.Text);
                UiTheme.Label(draw, new Vector2(textX, MathF.Floor(mid + line * 0.55f)), textW, item.Detail, UiTheme.TextMuted);

                ImGui.SetCursorScreenPos(at);
                ImGui.Dummy(new Vector2(width, h));
            }
        }

        private void DrawActions(float width, string title, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] actions, bool tall) {
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var gap = MathF.Round(6f * s);
            var rowH = MathF.Round((tall ? 58f : 32f) * s);
            var head = MathF.Round(MathF.Max(24f * s, ImGui.GetTextLineHeight() + 6f * s));
            var titleY = MathF.Floor(at.Y + (head - ImGui.GetTextLineHeight()) * 0.5f);
            draw.AddText(new Vector2(at.X + 2f, titleY), ImGui.GetColorU32(UiTheme.TextSoft), title);
            if(tall) {
                const string hint = "右键动作可绑定按键";
                var hw = ImGui.CalcTextSize(hint).X;
                if(hw + ImGui.CalcTextSize(title).X + 16f * s <= width)
                    draw.AddText(new Vector2(MathF.Floor(at.X + width - hw), titleY), ImGui.GetColorU32(UiTheme.TextMuted), hint);
            }

            var least = MathF.Round(MathF.Max(tall ? 66f * s : 88f * s, ImGui.CalcTextSize("亲吻目标").X + 14f * s));
            var across = Math.Clamp((int)((width + gap) / (least + gap)), 1, actions.Length);
            if(actions.Length == 5 && across == 4) across = 3; // Avoid awkward 4+1 orphan row
            var rows = (actions.Length + across - 1) / across;

            for(int i = 0; i < actions.Length; i++) {
                var a = actions[i];
                var n = Math.Min(across, actions.Length - i / across * across);
                var w = MathF.Floor((width - (n - 1) * gap) / n);
                var pos = UiTheme.Snap(at + new Vector2(i % across * (w + gap), head + i / across * (rowH + gap)));
                var size = new Vector2(w, rowH);
                ImGui.SetCursorScreenPos(pos);
                var clicked = ImGui.InvisibleButton("##tile_" + a.Id, size);
                var hovered = ImGui.IsItemHovered();
                var down = ImGui.IsItemActive();
                if(clicked && !UiTheme.IsContextMenuOpen) a.Do();

                var radius = tall ? UiTheme.CardRounding : UiTheme.ControlRounding;
                Vector4 bg, border, iconCol, textCol;
                if(a.Lit) {
                    bg = Vector4.Lerp(UiTheme.CardBg, UiTheme.Accent, down ? 0.30f : hovered ? 0.24f : (UiTheme.CurrentDark ? 0.20f : 0.14f));
                    border = hovered ? UiTheme.Highlight : UiTheme.BorderActive;
                    iconCol = UiTheme.Highlight;
                    textCol = UiTheme.Text;
                } else {
                    bg = down ? UiTheme.AccentSoft : hovered ? UiTheme.TileHover : tall ? UiTheme.CardBg : UiTheme.TileBg;
                    border = hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle;
                    iconCol = hovered ? UiTheme.Highlight : tall ? UiTheme.Violet : UiTheme.Iris;
                    textCol = hovered ? UiTheme.Text : UiTheme.TextSoft;
                }

                var drawPos = down ? pos + new Vector2(0, 1f) : pos;
                UiTheme.DrawBevelBox(draw, drawPos, drawPos + size, bg, border, radius, down, shadow: true, borderWidth: a.Lit ? 1.25f : 1f, hovered: hovered);

                var text = ImGui.CalcTextSize(a.Label);
                var center = drawPos + size * 0.5f;
                if(tall) {
                    UiTheme.DrawIcon(draw, a.Icon, new Vector2(center.X, drawPos.Y + MathF.Round(rowH * 0.34f)), iconCol);
                    draw.PushClipRect(drawPos + new Vector2(2f, 0f), drawPos + size - new Vector2(2f, 0f), true);
                    draw.AddText(UiTheme.Snap(new Vector2(center.X - text.X * 0.5f, drawPos.Y + MathF.Round(rowH * 0.60f))),
                        ImGui.GetColorU32(textCol), a.Label);
                    draw.PopClipRect();
                    if(a.Lit)
                        draw.AddCircleFilled(drawPos + new Vector2(size.X - MathF.Round(7f * s), MathF.Round(7f * s)),
                            MathF.Round(3f * s), ImGui.GetColorU32(UiTheme.Accent), 10);
                } else {
                    var iconSpace = text.X + 26f * s <= size.X ? MathF.Round(18f * s) : 0f;
                    var sx = MathF.Floor(drawPos.X + (size.X - text.X - iconSpace) * 0.5f);
                    if(iconSpace > 0f) UiTheme.DrawIcon(draw, a.Icon, new Vector2(sx + MathF.Round(6f * s), center.Y), iconCol);
                    draw.AddText(new Vector2(sx + iconSpace, MathF.Floor(center.Y - text.Y * 0.5f)), ImGui.GetColorU32(textCol), a.Label);
                    if(a.Lit)
                        draw.AddCircleFilled(drawPos + new Vector2(size.X - MathF.Round(7f * s), center.Y),
                            MathF.Round(3f * s), ImGui.GetColorU32(UiTheme.Accent), 10);
                }

                UiTheme.Hint(a.Tip);
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right))
                    OpenBindMenu(a.Id, a.Label, TileKey(a.Id), TileCommand(a.Id));
            }
            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, head + rows * rowH + (rows - 1) * gap + MathF.Round(4f * s)));
        }

        // ------------------------------------------------------------------ foreground morphing Bind Context Menu

        private void OpenBindMenu(string id, string label, int keyId, string command) {
            activeBindMenu = new BindMenuTarget(id, label, keyId, command);
            bindMenuJustOpened = true;
            bindMenuHoveredRow = -1;
            var size = MeasureBindMenuSize(activeBindMenu.Value);
            var rect = SecondaryOverlayAnimation.PositionNearCursor(ImGui.GetMousePos(), size, ImGui.GetIO().DisplaySize, Scale);
            UiTheme.OverlayAnim.OpenContextMenu(rect);
        }

        private void CloseBindMenu() {
            if(activeBindMenu is { KeyId: > 0 } m && plugin.CapturingKey == m.KeyId) plugin.CapturingKey = 0;
            UiTheme.OverlayAnim.CloseContextMenu();
        }

        private int GetKeyBinding(int keyId) => keyId switch {
            5 => plugin.config.HoldHandsKey,
            13 => plugin.config.CarryKey,
            15 => plugin.config.LipKissKey,
            16 => plugin.config.HugKey,
            14 => plugin.config.LeashKey,
            _ => 0,
        };

        private void SetKeyBinding(int keyId, int value) {
            var cfg = plugin.config;
            switch(keyId) {
                case 5: cfg.HoldHandsKey = value; break;
                case 13: cfg.CarryKey = value; break;
                case 15: cfg.LipKissKey = value; break;
                case 16: cfg.HugKey = value; break;
                case 14: cfg.LeashKey = value; break;
                default: return;
            }
            plugin.Save();
        }

        private Vector2 MeasureBindMenuSize(BindMenuTarget m) {
            var s = Scale;
            var rowH = MathF.Round(26f * s);
            var rows = 1; // header
            if(m.KeyId != 0) rows += GetKeyBinding(m.KeyId) != 0 ? 2 : 1;
            if(m.Command.Length > 0) rows += 1;
            var w = MathF.Round(MathF.Max(204f * s, ImGui.CalcTextSize(m.Command).X + 76f * s));
            var h = MathF.Round(rows * rowH + 14f * s);
            return new Vector2(w, h);
        }

        private void StepBindContextMenuHitLayer() {
            if(!UiTheme.IsContextMenuOpen || activeBindMenu is not { } m) return;
            var dt = UiTheme.DeltaTime;
            var size = MeasureBindMenuSize(m);
            var frame = UiTheme.OverlayAnim.CurrentFrame;
            if(frame.Visible) {
                var target = new RectF(frame.Rect.Min, frame.Rect.Min + size);
                UiTheme.OverlayAnim.UpdateContextMenuTarget(target);
            }
            UiTheme.OverlayAnim.StepContextMenu(dt);
            frame = UiTheme.OverlayAnim.CurrentFrame;
            if(!frame.Visible) return;

            var capturing = m.KeyId != 0 && plugin.CapturingKey == m.KeyId;
            if(!bindMenuJustOpened && !capturing) {
                var mouse = ImGui.GetMousePos();
                var inside = mouse.X >= frame.Rect.Min.X && mouse.X <= frame.Rect.Max.X &&
                             mouse.Y >= frame.Rect.Min.Y && mouse.Y <= frame.Rect.Max.Y;
                if(ImGui.IsKeyPressed(ImGuiKey.Escape, false) ||
                   ((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inside)) {
                    CloseBindMenu();
                    return;
                }
            }

            var s = Scale;
            var rowH = MathF.Round(26f * s);
            bindMenuHoveredRow = -1;
            var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
            ImGui.SetNextWindowPos(frame.Rect.Min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(Vector2.Max(new Vector2(8f), frame.Rect.Size), ImGuiCond.Always);
            if(bindMenuJustOpened) {
                ImGui.SetNextWindowFocus();
                bindMenuJustOpened = false;
            }
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(0f, MathF.Round(5f * s)));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
            ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
            if(ImGui.Begin("##slappy_bind_menu_hit", flags)) {
                var popW = ImGui.GetContentRegionAvail().X;
                ImGui.Dummy(new Vector2(popW, rowH)); // header slot
                var rowIdx = 0;
                if(m.KeyId != 0) {
                    if(ImGui.InvisibleButton("##bm_bind", new Vector2(popW, rowH)) && plugin.CaptureMouseGuard <= 0)
                        plugin.CapturingKey = capturing ? 0 : m.KeyId;
                    if(ImGui.IsItemHovered()) bindMenuHoveredRow = rowIdx;
                    rowIdx++;
                    if(GetKeyBinding(m.KeyId) != 0) {
                        if(ImGui.InvisibleButton("##bm_clear", new Vector2(popW, rowH))) {
                            SetKeyBinding(m.KeyId, 0);
                            CloseBindMenu();
                        }
                        if(ImGui.IsItemHovered()) bindMenuHoveredRow = rowIdx;
                        rowIdx++;
                    }
                }
                if(m.Command.Length > 0) {
                    if(ImGui.InvisibleButton("##bm_copy", new Vector2(popW, rowH))) {
                        ImGui.SetClipboardText(m.Command);
                        CloseBindMenu();
                    }
                    if(ImGui.IsItemHovered()) bindMenuHoveredRow = rowIdx;
                }
            }
            ImGui.End();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(3);
        }

        internal void DrawBindContextMenu(ImDrawListPtr fg, RectF rect, float alpha) {
            if(activeBindMenu is not { } m || alpha <= 0.005f) return;
            var s = Scale;
            var padY = MathF.Round(5f * s);
            var rowH = MathF.Round(26f * s);
            var y = MathF.Floor(rect.Min.Y + padY);
            var w = rect.Size.X;

            // Header
            UiTheme.Label(fg, new Vector2(rect.Min.X + 10f * s, y + rowH * 0.5f), w - 20f * s, m.Label, UiTheme.WithAlpha(UiTheme.Highlight, alpha));
            y += rowH;
            fg.AddLine(new Vector2(rect.Min.X + 8f * s, y - 1f), new Vector2(rect.Max.X - 8f * s, y - 1f),
                ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Separator, alpha)), 1f);

            var rowIdx = 0;
            void DrawRow(FontAwesomeIcon icon, string text, Vector4 col, bool glow = false) {
                var rMin = new Vector2(rect.Min.X + 4f * s, y + 1f);
                var rMax = new Vector2(rect.Max.X - 4f * s, y + rowH - 1f);
                if(glow) {
                    fg.AddRectFilled(rMin, rMax, ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Accent, 0.28f * alpha)), MathF.Round(4f * s));
                    UiTheme.DrawGlowBorder(fg, rMin, rMax, alpha * 0.8f, MathF.Round(4f * s));
                } else if(bindMenuHoveredRow == rowIdx && UiTheme.IsContextMenuOpen) {
                    fg.AddRectFilled(rMin, rMax, ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.TileHover, alpha)), MathF.Round(4f * s));
                }
                UiTheme.DrawIcon(fg, icon, new Vector2(rect.Min.X + 16f * s, y + rowH * 0.5f), UiTheme.WithAlpha(col, alpha));
                UiTheme.Label(fg, new Vector2(rect.Min.X + 30f * s, y + rowH * 0.5f), w - 38f * s, text, UiTheme.WithAlpha(col, alpha));
                y += rowH;
                rowIdx++;
            }

            if(m.KeyId != 0) {
                var capturing = plugin.CapturingKey == m.KeyId;
                var curKey = GetKeyBinding(m.KeyId);
                var bindText = capturing
                    ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按下按键…（Esc 取消）")
                    : curKey == 0 ? "绑定快捷键" : $"快捷键：{Plugin.ComboLabel(curKey)}";
                DrawRow(FontAwesomeIcon.Keyboard, bindText, capturing ? UiTheme.Highlight : UiTheme.Text, glow: capturing);
                if(curKey != 0) DrawRow(FontAwesomeIcon.Times, "清除快捷键", UiTheme.Danger);
            }
            if(m.Command.Length > 0)
                DrawRow(FontAwesomeIcon.Copy, $"复制 {m.Command}", UiTheme.TextSoft);
        }

        // ------------------------------------------------------------------ MiniWindow & TransitionWindow

        private sealed class MiniWindow : Window {
            private readonly SettingsWindow owner;
            private IDisposable? scope;

            public MiniWindow(SettingsWindow owner) : base("Slappy 迷你工具条###GrabbySlappyMini") {
                this.owner = owner;
                Size = DefaultMiniSize;
                SizeCondition = ImGuiCond.Always;
                Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar |
                        ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse;
                AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
                DisableFadeInFadeOut = DisableWindowSounds = true;
            }

            public override void PreDraw() {
                scope = UiTheme.PushWindow(owner.plugin.config.PurpleTheme, mini: true);
                if(owner.pendingMiniPos is { } pos) {
                    ImGui.SetNextWindowPos(pos, ImGuiCond.Always);
                    owner.pendingMiniPos = null;
                }
                if(owner.focusMini) {
                    owner.focusMini = false;
                    ImGui.SetNextWindowFocus();
                }
            }

            public override void PostDraw() { scope?.Dispose(); scope = null; }

            public override void Draw() {
                var pos = ImGui.GetWindowPos();
                owner.lastMiniRect = new RectF(pos, pos + ImGui.GetWindowSize());
                owner.DrawMiniBar();
            }
        }

        private void DrawMiniBar() {
            var s = Scale;
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var avail = ImGui.GetContentRegionAvail();
            var width = MathF.Floor(avail.X);
            var h = MathF.Floor(avail.Y);
            var mid = MathF.Floor(at.Y + h * 0.5f);
            CollectActivities();

            var active = plugin.config.Enabled && activities.Count > 0;
            var title = active ? activities[0].Title : plugin.config.Enabled ? "空闲" : "已暂停";
            if(!active && plugin.config.Enabled) {
                for(int i = 0; i < 5; ++i) if(plugin.GivingIn(i) || plugin.ReceivingIn(i)) { title = "DPS 中"; break; }
            }

            var catSide = MathF.Round(28f * s);
            var expandSide = MathF.Round(24f * s);
            var btnH = MathF.Round(26f * s);
            var stopW = MathF.Round(86f * s);
            var endW = active ? MathF.Round(48f * s) : 0f;
            var gap = MathF.Round(5f * s);

            ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - catSide * 0.5f)));
            if(UiTheme.ThemeButton(plugin.config, catSide)) plugin.Save();

            var right = at.X + width;
            var expandX = right - expandSide;
            var stopX = expandX - gap - stopW;
            var endX = active ? stopX - gap - endW : stopX;
            var dragLeft = at.X + catSide + MathF.Round(6f * s);
            var dragW = MathF.Max(16f, endX - dragLeft - gap);

            ImGui.SetCursorScreenPos(new Vector2(dragLeft, at.Y));
            UiTheme.DragHandle(new Vector2(dragW, h));
            UiTheme.Hint(active ? $"{activities[0].Title} · {activities[0].Detail}\n拖动此处移动工具条" : "拖动此处移动工具条");

            var draw = ImGui.GetWindowDrawList();
            var dotCol = active ? UiTheme.Accent : plugin.config.Enabled ? UiTheme.Success : UiTheme.TextMuted;
            draw.AddCircleFilled(new Vector2(dragLeft + MathF.Round(4f * s), mid), MathF.Round(3f * s), ImGui.GetColorU32(dotCol), 10);
            UiTheme.Label(draw, new Vector2(dragLeft + MathF.Round(12f * s), mid), MathF.Max(8f, dragW - MathF.Round(12f * s)), title, UiTheme.Text);

            if(active) {
                var first = activities[0];
                ImGui.SetCursorScreenPos(new Vector2(endX, MathF.Floor(mid - btnH * 0.5f)));
                if(UiTheme.SoftButton("mini_" + first.Id, first.End, width: endW, height: btnH)) first.Release();
                UiTheme.Hint($"{first.End} · {first.Detail}");
            }

            ImGui.SetCursorScreenPos(new Vector2(stopX, MathF.Floor(mid - btnH * 0.5f)));
            StopButton(stopW, btnH);

            ImGui.SetCursorScreenPos(new Vector2(expandX, MathF.Floor(mid - expandSide * 0.5f)));
            if(UiTheme.ToolButton("expand", FontAwesomeIcon.Expand, "展开主窗口", expandSide)) SwitchToMain();
        }

        private sealed class TransitionWindow : Window {
            private readonly SettingsWindow owner;
            private IDisposable? scope;

            public TransitionWindow(SettingsWindow owner) : base("Slappy 过渡###GrabbySlappyTransition") {
                this.owner = owner;
                Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
                AllowClickthrough = AllowPinning = AllowBackgroundBlur = RespectCloseHotkey = false;
                DisableFadeInFadeOut = DisableWindowSounds = true;
            }

            public override void PreDraw() {
                scope = UiTheme.PushWindow(owner.plugin.config.PurpleTheme, panel: true);
                ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
                ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
                var rect = owner.modeTransition.CurrentRect;
                ImGui.SetNextWindowPos(UiTheme.Snap(rect.Min), ImGuiCond.Always);
                ImGui.SetNextWindowSize(Vector2.Max(new Vector2(8f), rect.Size), ImGuiCond.Always);
                if(owner.focusTransition) {
                    owner.focusTransition = false;
                    ImGui.SetNextWindowFocus();
                }
            }

            public override void PostDraw() {
                ImGui.PopStyleVar(2);
                ImGui.PopStyleColor(2);
                scope?.Dispose();
                scope = null;
            }

            public override void Draw() {
                if(!owner.modeTransition.Active) return;
                var rect = owner.modeTransition.CurrentRect;
                var k = owner.modeTransition.MiniBlend;
                var s = Scale;
                var draw = ImGui.GetWindowDrawList();
                var bg = Vector4.Lerp(UiTheme.WindowBg, UiTheme.MiniBg, k);
                var r = MathF.Round(10f * s);
                draw.AddRectFilled(rect.Min, rect.Max, ImGui.GetColorU32(bg), r);
                draw.AddRect(rect.Min, rect.Max, ImGui.GetColorU32(UiTheme.Border), r, ImDrawFlags.None, 1f);

                // Smoothly glide cat emblem from main top-left to mini left-center
                var mainCatCenter = owner.modeTransition.MainRect.Min + new Vector2(21f * s, 24f * s);
                var miniCatCenter = owner.modeTransition.MiniRect.Min + new Vector2(22f * s, owner.modeTransition.MiniRect.Size.Y * 0.5f);
                var catCenter = Vector2.Lerp(mainCatCenter, miniCatCenter, k);
                var catSide = float.Lerp(26f * s, 28f * s, k);
                var catHalf = new Vector2(catSide * 0.5f);
                var catBg = UiTheme.CurrentDark ? UiTheme.AccentSoft : UiTheme.Accent;
                UiTheme.DrawBevelBox(draw, catCenter - catHalf, catCenter + catHalf, catBg, Vector4.Zero, MathF.Round(8f * s), shadow: false);
                UiTheme.Cat(catCenter, catSide * 0.78f, UiTheme.CurrentDark);
            }
        }
    }
}
