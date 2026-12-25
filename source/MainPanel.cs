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

        private const float MainContentFadeInDuration = 0.09f;
        private static readonly Vector2 DefaultMainSize = new(496, 424);
        private static readonly Vector2 MinMainSize = new(448, 412);
        private static readonly Vector2 DefaultMiniSize = new(316, 46);

        private MainTab activeTab;
        private MainTab lastDrawnTab;
        private BezierTween tabSlide;
        private BezierTween tabContentFade;
        private BezierTween mainContentFade;
        private BezierTween bindMenuHoverSlide;
        private bool bindMenuHasHover;
        private readonly WindowModeTransition modeTransition = new();
        private RectF? lastMainRect, lastMiniRect;
        private float lastMainScrollY, lastMainInnerW;
        private int lastMainFrame = -1;
        internal RectF? DockBounds => modeTransition.Active ? modeTransition.MainRect : lastMainRect;
        internal RectF? VisibleHome => PanelVisible && lastMainFrame == ImGui.GetFrameCount() ? lastMainRect : null;
        internal RectF? DrawnMainRect => lastMainFrame == ImGui.GetFrameCount() ? lastMainRect : null;
        internal bool IsModeTransitionActive => modeTransition.Active;
        internal RectF ModeTransitionCurrentRect => modeTransition.CurrentRect;
        internal RectF ModeTransitionMainRect => modeTransition.MainRect;
        internal float ModeTransitionContentAlpha => modeTransition.ContentAlpha;
        private Vector2? pendingMiniPos, pendingMainPos, pendingMainSize;
        private bool focusMain, focusMini, focusTransition;
        private bool mainAnyOpenLast;
        private readonly List<Activity> activities = new();
        private readonly record struct Activity(string Id, string Title, string Detail, string? End, Action? Release);
        private readonly record struct SharedTransitionLayout(
            RectF Cat,
            Vector2 DotCenter,
            Vector2 TitlePos,
            float TitleWidth,
            RectF? EndBtn,
            RectF StopBtn,
            RectF ModeBtn);

        // Foreground morphing context menu state (Tooltip <-> Right-click bind/command menu)
        private readonly record struct BindMenuTarget(string Id, string Label, int KeyId, string Command);
        private BindMenuTarget? activeBindMenu;
        private int bindMenuHoveredRow = -1;
        private bool bindMenuJustOpened;

        protected override bool ManageFrontOrder => true;
        internal Window Mini { get; private set; } = null!;
        internal Window Transition { get; private set; } = null!;

        private void ConfigureSize() {
            Mini ??= new MiniWindow(this);
            Transition ??= new TransitionWindow(this);
            Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking;
            AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
            ForceMainWindow = true;
            DisableFadeInFadeOut = true;
            Size = DefaultMainSize;
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints {
                MinimumSize = MinMainSize,
                MaximumSize = new Vector2(1400, 1100),
            };
            mainContentFade.Snap(1f);
        }

        internal void OpenMain(Vector2? button = null) {
            if(Mini.IsOpen || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
                SwitchToMain();
            } else if(!(modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Main)) {
                mainContentFade.Snap(1f);
                DisableWindowSounds = false;
                Transition.IsOpen = false;
                Mini.IsOpen = false;
                if(IsOpen) Panel.Show(null, button);
                else OpenIfClosed(button);
                focusMain = true;
            }
        }

        internal void ToggleMain(Vector2? button = null) {
            if(Mini.IsOpen || (modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini)) {
                SwitchToMain();
            } else if(PanelVisible || Panel.Opening) {
                Panel.Close();
            } else {
                OpenMain(button);
            }
        }

        internal void PollTransition() {
            var dt = UiTheme.DeltaTime;
            if(IsOpen && !mainContentFade.Settled)
                mainContentFade.Step(1f, dt, MainContentFadeInDuration);

            if(modeTransition.Active && modeTransition.Step(dt)) {
                Transition.IsOpen = false;
                if(modeTransition.CompletedTarget == WindowModeTransition.Target.Mini) {
                    pendingMiniPos = modeTransition.MiniRect.Min;
                    Mini.IsOpen = true;
                    focusMini = true;
                } else if(modeTransition.CompletedTarget == WindowModeTransition.Target.Main) {
                    pendingMainPos = modeTransition.MainRect.Min;
                    pendingMainSize = modeTransition.MainRect.Size;
                    IsOpen = true;
                    focusMain = true;
                    mainContentFade.Snap(1f);
                }
            }

            var anyOpen = IsOpen || Mini.IsOpen || Transition.IsOpen;
            if(!anyOpen && !plugin.optionsWindow.IsOpen) {
                if(activeBindMenu != null) activeBindMenu = null;
                // (only as the main panel closes: cancelling every frame while it's shut took the popups of every other window
                // down with it - the GPose window's, the DPS window's, the spots' - so they opened and shut at once)
                if(mainAnyOpenLast) UiTheme.CancelAllOverlays();
            } else if(activeBindMenu != null && !UiTheme.IsContextMenuVisible && UiTheme.OverlayAnim.CurrentFrame.MenuAlpha <= 0.005f) {
                activeBindMenu = null;
            }
            mainAnyOpenLast = anyOpen;
        }

        internal void SwitchToMini() {
            if(modeTransition.Active && modeTransition.Destination == WindowModeTransition.Target.Mini) return;
            CloseBindMenu();
            UiTheme.CancelAllOverlays();
            BeginMiniMorph();
        }

        private void BeginMiniMorph() {
            var s = Scale;
            var vp = UiTheme.MainViewportRect();
            var mainRect = lastMainRect ?? RectF.CenteredAt(vp.Center, DefaultMainSize * s, vp.Min, vp.Max);
            var miniSize = DefaultMiniSize * s;
            var targetMini = lastMiniRect is { } prevMini
                ? new RectF(prevMini.Min, prevMini.Min + miniSize)
                : WindowModeTransition.DefaultMiniRect(mainRect, miniSize, vp.Size, vp.Min);
            pendingMiniPos = targetMini.Min;
            DisableWindowSounds = true;
            IsOpen = false;
            Mini.IsOpen = false;
            Transition.IsOpen = true;
            focusTransition = true;
            modeTransition.Start(WindowModeTransition.Target.Mini, mainRect, targetMini);
        }

        internal void SwitchToMain() {
            CloseBindMenu();
            UiTheme.CancelAllOverlays();
            var s = Scale;
            var vp = UiTheme.MainViewportRect();
            var mainSize = lastMainRect?.Size ?? DefaultMainSize * s;
            var miniSize = DefaultMiniSize * s;
            var miniRect = lastMiniRect ?? (modeTransition.Active ? modeTransition.MiniRect
                : lastMainRect is { } knownMain ? WindowModeTransition.DefaultMiniRect(knownMain, miniSize, vp.Size, vp.Min)
                : RectF.CenteredAt(vp.Center, miniSize, vp.Min, vp.Max));
            var targetMain = lastMainRect is { } prevMain
                ? RectF.CenteredAt(prevMain.Center, mainSize, vp.Min, vp.Max)
                : WindowModeTransition.DefaultMainRect(miniRect, mainSize, vp.Size, vp.Min);
            pendingMainPos = targetMain.Min;
            pendingMainSize = targetMain.Size;
            DisableWindowSounds = true;
            IsOpen = false;
            Mini.IsOpen = false;
            Transition.IsOpen = true;
            focusTransition = true;
            modeTransition.Start(WindowModeTransition.Target.Main, miniRect, targetMain);
        }

        internal void UpdateKeyCapture(Settings _) => TickKeyCapture();

        private void TickKeyCapture() {
            var frame = ImGui.GetFrameCount();
            if(keysDrawnFrame == frame) return;
            keysDrawnFrame = frame;
            plugin.CaptureGuardTick();
            if(plugin.CapturingKey != 0) CaptureKey(plugin.config);
            else capturingSoFar = 0;
        }

        public override void PreDraw() {
            base.PreDraw();
            if(pendingMainPos is { } pos) {
                ImGui.SetNextWindowPos(UiTheme.Snap(pos), ImGuiCond.Always);
                pendingMainPos = null;
            }
            if(pendingMainSize is { } sz) {
                ImGui.SetNextWindowSize(Vector2.Max(MinMainSize * Scale, sz), ImGuiCond.Always);
                pendingMainSize = null;
            }
            if(focusMain) {
                focusMain = false;
                ImGui.SetNextWindowFocus();
            }
        }

        protected override void DrawPanel() {
            if(UiTheme.IsContextMenuOpen) TickKeyCapture();
            else if(plugin.CaptureMouseGuard > 0) plugin.CaptureGuardTick();
            var winPos = ImGui.GetWindowPos();
            var winSize = ImGui.GetWindowSize();
            lastMainRect = new RectF(winPos, winPos + winSize);
            lastMainFrame = ImGui.GetFrameCount();

            var contentAlpha = mainContentFade.Current;
            var fading = contentAlpha < 0.999f;

            var config = plugin.config;
            var s = Scale;
            var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
            var changed = UiTheme.WindowHeader(config, string.Empty, Panel.Close, SwitchToMini);

            if(fading) ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * contentAlpha);
            DrawNavigation(width);
            UiTheme.PanelRule();

            var footerH = MathF.Round(34f * s);
            var ruleGap = MathF.Round(2f * s);
            var bodyH = MathF.Max(1f, MathF.Floor(ImGui.GetContentRegionAvail().Y - footerH - ruleGap - MathF.Round(6f * s)));
            var shadowPad = MathF.Round(8f * s);
            var bodyStart = UiTheme.Snap(ImGui.GetCursorScreenPos());
            if(activeTab != lastDrawnTab) {
                lastDrawnTab = activeTab;
                tabContentFade.ResetFrom(0f, 1f, 0.11f);
            }
            var tabAlpha = tabContentFade.Step(1f, UiTheme.DeltaTime, 0.11f, CurveMode.EaseOut);
            if(UiTheme.BeginScrollArea($"##main_{activeTab}", new Vector2(width, bodyH), out var innerW, shadowPad: shadowPad)) {
                lastMainScrollY = ImGui.GetScrollY();
                lastMainInnerW = innerW;
                var pushedTabAlpha = tabAlpha < 0.995f;
                if(pushedTabAlpha) {
                    ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * tabAlpha);
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round((1f - tabAlpha) * 4f * s));
                }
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
                if(pushedTabAlpha) ImGui.PopStyleVar();
            }
            UiTheme.EndScrollArea();
            if(fading) ImGui.PopStyleVar();

            ImGui.SetCursorScreenPos(new Vector2(bodyStart.X, bodyStart.Y + bodyH + ruleGap));
            UiTheme.PanelRule();
            changed |= DrawFooter(width, footerH);

            if(changed) plugin.Save();

            StepBindContextMenuHitLayer();
        }

        private bool DpsActive() {
            if(plugin.GrabbingTits) return true;
            foreach(var which in DpsTileOrder)
                if(plugin.GivingIn(which) || plugin.ReceivingIn(which)) return true;
            return false;
        }

        private void DrawNavigation(float width) {
            var s = Scale;
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var draw = ImGui.GetWindowDrawList();
            var dev = plugin.IsDev();
            var btnSide = MathF.Round(26f * s);
            var btnGap = MathF.Round(4f * s);
            var toolCount = dev ? 5 : 4;
            var toolsW = toolCount * btnSide + (toolCount - 1) * btnGap;
            var tabAreaW = MathF.Max(120f * s, width - toolsW - MathF.Round(10f * s));
            var tabH = MathF.Round(28f * s);
            var tabGap = MathF.Round(4f * s);
            var tabW = MathF.Floor(MathF.Min(96f * s, (tabAreaW - tabGap * 2f) / 3f));

            var near = 0;
            foreach(var remote in plugin.remotes.Values) if(remote.Owner != 0) ++near;
            var dpsActive = DpsActive();

            var slideX = tabSlide.Step((int)activeTab, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut);
            var indMin = UiTheme.Snap(at + new Vector2(slideX * (tabW + tabGap), 0f));
            var indMax = indMin + new Vector2(tabW, tabH);
            var activeTabBg = UiTheme.SelectedBackground;
            var activeTabInk = UiTheme.SelectedText;
            UiTheme.DrawBevelBox(draw, indMin, indMax, activeTabBg, Vector4.Zero,
                UiTheme.ControlRounding, pressed: false, shadow: true);

            Tab(MainTab.Interact, "互动", FontAwesomeIcon.ThLarge);
            Tab(MainTab.Sync, near > 0 ? $"同步 {near}" : "同步", FontAwesomeIcon.Wifi);
            Tab(MainTab.Dps, "DPS 18+", FontAwesomeIcon.Fire);
            UiTheme.Hint("动态插入系统（18+）");

            var toolX = at.X + width - toolsW;
            var toolY = MathF.Floor(at.Y + (tabH - btnSide) * 0.5f);
            ImGui.SetCursorScreenPos(new Vector2(toolX, toolY));
            if(dev) {
                if(UiTheme.ToolButton("dev", FontAwesomeIcon.Wrench, "开发者工具", btnSide, plugin.devWindow.PanelVisible)) plugin.devWindow.TogglePanel(UiPanelState.ButtonCenter);
                ImGui.SameLine(0, btnGap);
            }
            if(UiTheme.ToolButton("quickbar", FontAwesomeIcon.GripHorizontal,
                plugin.mainConfig.QuickBar.On ? "左键：隐藏快捷栏\n右键：快捷栏设置" : "左键：显示快捷栏\n右键：快捷栏设置",
                btnSide, plugin.mainConfig.QuickBar.On))
                plugin.QuickBarToggle();
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) plugin.quickBarWindow.OpenFor(-1);
            ImGui.SameLine(0, btnGap);
            if(UiTheme.ToolButton("stats", FontAwesomeIcon.ChartBar, "你的统计", btnSide, plugin.statsWindow.PanelActive)) plugin.statsWindow.TogglePanel(UiPanelState.ButtonCenter);
            ImGui.SameLine(0, btnGap);
            if(UiTheme.ToolButton("keys", FontAwesomeIcon.Keyboard, "按键设置", btnSide)) plugin.optionsWindow.ShowKeys(UiPanelState.ButtonCenter);
            ImGui.SameLine(0, btnGap);
            if(UiTheme.ToolButton("settings", FontAwesomeIcon.Cog, "详细设置与使用引导", btnSide, plugin.optionsWindow.PanelActive)) plugin.optionsWindow.TogglePanel(UiPanelState.ButtonCenter);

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
                var color = selected ? activeTabInk : hovered ? UiTheme.Text : UiTheme.TextMuted;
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
                var autoH = MathF.Max(MathF.Round(18f * s), ImGui.GetTextLineHeight());
                ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - autoH * 0.5f)));
                changed = plugin.DrawSyncAutoSwitch();
            } else {
                var status = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : plugin.SyncStatus;
                var connected = status == "已连接";
                if(connected) plugin.KeepOnlineCount();
                var hint = connected ? $"同步已连接 · {plugin.onlineText}" : status;
                var color = connected ? Good : config.Enabled && config.SyncEnabled ? Wait : Muted;
                var dotCenter = new Vector2(at.X + MathF.Round(4f * s), mid);
                draw.AddCircleFilled(dotCenter, MathF.Round(3.5f * s), ImGui.GetColorU32(color), 12);
                var textRoom = MathF.Max(10f, width - rightBlock - MathF.Round(20f * s));
                UiTheme.Label(draw, new Vector2(at.X + MathF.Round(14f * s), mid), textRoom, connected ? "同步已连接" : status, Muted);
                ImGui.SetCursorScreenPos(at);
                ImGui.Dummy(new Vector2(width - rightBlock - MathF.Round(6f * s), height));
                UiTheme.Hint(hint);
            }

            var moreX = at.X + width - rightBlock;
            var moreY = MathF.Floor(mid - moreSide * 0.5f);
            ImGui.SetCursorScreenPos(new Vector2(moreX, moreY));
            if(UiTheme.ToolButton("more", FontAwesomeIcon.EllipsisH, "版本与社区", moreSide))
                UiTheme.OpenPopup("##community", new Vector2(moreX, moreY + moreSide + MathF.Round(4f * s)));
            if(UiTheme.BeginPopup("##community", 172f * s)) {
                ImGui.TextColored(UiTheme.TextMuted, $"Slappy & Grabby  v{BuildVersion}");
                ImGui.Separator();
                if(UiTheme.SoftButton("comm_discord", "Discord 社区", width: 152f * s)) {
                    Dalamud.Utility.Util.OpenLink(DiscordInvite);
                    UiTheme.CloseCurrentPopup();
                }
                if(UiTheme.SoftButton("comm_kofi", "Ko-Fi 支持", width: 152f * s)) {
                    Dalamud.Utility.Util.OpenLink(KofiLink);
                    UiTheme.CloseCurrentPopup();
                }
                UiTheme.EndPopup();
            }

            ImGui.SetCursorScreenPos(new Vector2(at.X + width - stopW, MathF.Floor(mid - btnH * 0.5f)));
            StopButton(stopW, btnH);

            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, height));
            return changed;
        }

        private void StopButton(float width, float height) {
            if(UiTheme.SoftButton("stopAll", "全部停止", FontAwesomeIcon.StopCircle, width, height, danger: true)) StopAll();
            UiTheme.Hint("松开所有手、牵引绳和拥抱，收起手机与道具并退出打斗。\n未开启「保持布娃娃」时也会解除布娃娃效果。");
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
            if(plugin.kissTimedOn != 0 && plugin.kissTimedEnd == DateTime.MaxValue)
                activities.Add(new("kiss", "亲吻", $"等待 {plugin.NameOf(plugin.kissTimedOn)} 回应", "取消", plugin.EndKissFromUi));
            else if(plugin.KissingNow(out var kissed))
                activities.Add(new("kiss", "亲吻中", plugin.NameOf(kissed), "结束", plugin.EndKissFromUi));
            if(plugin.hugOn != 0)
                activities.Add(new("hug", "拥抱中", plugin.NameOf(plugin.hugOn), "松开", plugin.HugRelease));
            foreach(var c in plugin.carries)
                activities.Add(new($"carry{c.Target:X}", c.On ? "抱起中" : "抱起", (c.On ? "" : "等待 ") + (c.Name.Length > 0 ? c.Name : plugin.NameOf(c.Target)), c.On ? "放下" : "取消", () => plugin.CarryStopOne(c, string.Empty)));
            if(plugin.tailDrag is { } td)
                activities.Add(new("taildrag", "牵尾拖动", td.Name.Length > 0 ? td.Name : plugin.NameOf(td.Real), "松手", () => plugin.TailDragStop("你松开了对方的尾巴。")));
            var remoteIdx = 0;
            foreach(var (remoteLabel, remoteStop) in plugin.RemoteToyRows())
                activities.Add(new($"remotetoy{remoteIdx++}", "玩具遥控", remoteLabel, "停止", remoteStop));
            foreach(var l in plugin.leashLines)
                activities.Add(new($"line{l.Actor:X}", "牵引绳", plugin.NameOf(l.Actor), "解开", () => plugin.UnclipLeash(l.Actor)));
            if(plugin.leashLines.Count == 0 && plugin.leashCarry)
                activities.Add(new("leash", "牵引绳", "拿在手里", "收起", () => { plugin.HideMyLeashNow(); plugin.leashCarry = false; }));
            if(plugin.fightOn)
                activities.Add(new("fight", "打斗中", "正在进行", "退出", () => plugin.FightCommand("leave")));
            if(plugin.phoneUp)
                activities.Add(new("phone", "手机", "拿在手里", "收起", plugin.PutPhoneAway));
            if(plugin.RpMineNamed() is { Length: > 0 } props)
                activities.Add(new("props", "道具", props, "收起", () => plugin.PutPropsAway(false)));
            if(plugin.HoldingToys)
                activities.Add(new("toys", "玩具", plugin.toyInHand[0] >= 0 && plugin.toyInHand[1] >= 0 ? "双手握持" : "握在手里", "收起", () => plugin.toyInHand[0] = plugin.toyInHand[1] = -1));
            if((plugin.config.DangleParts & LooseAll) != 0)
                activities.Add(new("dangle", "布娃娃", "肢体松垂中", "结束", () => { plugin.config.DangleParts = 0; plugin.Save(); }));
            if(plugin.duoState is { Stage: not DuoStage.Declined } duo)
                activities.Add(new("duo", "双人动作", (duo.Preview != null ? "预览 · " : duo.Stage == DuoStage.Invite ? "等待中 · " : "") + DuoNames[(int)duo.Kind], "停止", () => plugin.duoState = null));
            if(plugin.characterSign.Kind != Gesture.None)
                activities.Add(new("signs", "手势", GestureNames[(int)plugin.characterSign.Kind], "放下", plugin.LowerSign));
            var eyesLook = IdleLookFor(plugin.mainConfig.IdleFace);
            var mouthLook = plugin.mainConfig.IdleFaceCombine ? IdleLookFor(plugin.mainConfig.IdleFaceMouth) : null;
            if(eyesLook != null || mouthLook != null) {
                var faceName = eyesLook != null && mouthLook != null && eyesLook != mouthLook
                    ? $"{eyesLook.Style.Name} + {mouthLook.Style.Name}"
                    : (eyesLook ?? mouthLook)!.Style.Name;
                activities.Add(new("face", "待机表情", faceName, "清除", () => {
                    plugin.WearIdleFace(0);
                    plugin.mainConfig.IdleFaceMouth = 0;
                    plugin.Save();
                }));
            }
            foreach(var (from, token, text) in plugin.AnimAsks())
                activities.Add(new($"animask_{from.Uid}_{token}", "动画邀请", text, "拒绝", () => plugin.AnimDeny(from, token)));
            var animRows = plugin.AnimRows();
            for(var i = 0; i < animRows.Count; i++) {
                var row = animRows[i];
                var canStop = i == 0 && plugin.AnimOn;
                activities.Add(new($"animrow_{i}", row.What.Length > 0 ? row.What : "动画", row.Rest, canStop ? "结束" : null, canStop ? plugin.AnimStop : null));
            }
        }

        private void DrawActivity(float width) {
            CollectActivities();
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var first = true;

            void BannerRow(string title, string detail, Activity? activity) {
                var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                var h = MathF.Round((first ? 76f : 44f) * s);
                var mid = MathF.Floor(at.Y + h * 0.5f);
                var bg = UiTheme.AccentSoft;
                var border = activity.HasValue ? UiTheme.WithAlpha(UiTheme.BorderActive, 0.35f) : UiTheme.BorderSubtle;
                UiTheme.DrawBevelBox(draw, at, at + new Vector2(width, h), bg, border, UiTheme.CardRounding, pressed: false, shadow: true);

                var x = at.X + MathF.Round(14f * s);
                var right = at.X + width;
                var labelEnd = right - MathF.Round((first ? 168f : 12f) * s);
                if(first)
                    UiTheme.Mascots(new Vector2(right - MathF.Round(84f * s), mid), false);

                if(activity is { End: { } endText, Release: { } release } item) {
                    var endW = MathF.Round(MathF.Max(62f * s, ImGui.CalcTextSize(endText).X + 24f * s));
                    var endH = MathF.Round((first ? 28f : 24f) * s);
                    var btnX = first
                        ? MathF.Floor(MathF.Min(x + MathF.Max(104f * s, ImGui.CalcTextSize(detail).X + 18f * s), labelEnd - endW - MathF.Round(6f * s)))
                        : MathF.Floor(right - endW - MathF.Round(10f * s));
                    ImGui.SetCursorScreenPos(new Vector2(btnX, MathF.Floor(mid - endH * 0.5f)));
                    if(UiTheme.RaisedButton("end_" + item.Id, endText, new Vector2(endW, endH), UiTheme.CardBg, UiTheme.CurrentDark ? UiTheme.Highlight : UiTheme.Accent, UiTheme.ControlRounding))
                        release();
                    UiTheme.Hint($"{endText} · {item.Detail}");
                    labelEnd = btnX - MathF.Round(8f * s);
                }

                var textW = MathF.Max(20f, labelEnd - x);
                var line = ImGui.GetTextLineHeight();
                UiTheme.Label(draw, new Vector2(x, MathF.Floor(mid - line * (first ? 0.58f : 0.45f))), textW, title, UiTheme.Text);
                UiTheme.Label(draw, new Vector2(x, MathF.Floor(mid + line * (first ? 0.58f : 0.55f))), textW, detail, UiTheme.TextMuted);

                ImGui.SetCursorScreenPos(at);
                ImGui.Dummy(new Vector2(width, h + MathF.Round(2f * s)));
                first = false;
            }

            if(activities.Count == 0) BannerRow("当前没有进行中的互动", plugin.AnimIdle() is { } idle ? $"Plappy：{idle}" : "选中目标后，点击下方动作", null);
            foreach(var item in activities) BannerRow(item.Title, item.Detail, item);
        }

        private void DrawActions(float width, string title, (string Id, FontAwesomeIcon Icon, string Label, bool Lit, Action Do, string Tip)[] actions, bool tall) {
            var s = Scale;
            var draw = ImGui.GetWindowDrawList();
            var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var gap = MathF.Round(8f * s);
            var rowH = MathF.Round((tall ? 68f : 36f) * s);
            var head = MathF.Round(MathF.Max(24f * s, ImGui.GetTextLineHeight() + 6f * s));
            var titleY = MathF.Floor(at.Y + (head - ImGui.GetTextLineHeight()) * 0.5f);
            draw.AddText(new Vector2(at.X, titleY), ImGui.GetColorU32(UiTheme.Text), title);
            if(tall) {
                const string hint = "右键动作可绑定按键";
                var hw = ImGui.CalcTextSize(hint).X;
                draw.AddText(new Vector2(MathF.Floor(at.X + width - hw), titleY), ImGui.GetColorU32(UiTheme.TextMuted), hint);
            }

            // Fixed single-row layout matching original design: never reflows into multiple rows.
            var count = actions.Length;
            var w = MathF.Floor((width - (count - 1) * gap) / count);

            for(int i = 0; i < count; i++) {
                var a = actions[i];
                var itemW = i == count - 1 ? MathF.Max(w, width - i * (w + gap)) : w;
                var pos = UiTheme.Snap(at + new Vector2(i * (w + gap), head));
                var size = new Vector2(itemW, rowH);
                ImGui.SetCursorScreenPos(pos);
                var hovKey = ImGui.GetID("##tile_h_" + a.Id);
                var clicked = ImGui.InvisibleButton("##tile_" + a.Id, size);
                var hovered = ImGui.IsItemHovered();
                var down = ImGui.IsItemActive();
                plugin.QuickDragSource("main:" + a.Id);
                var h = UiTheme.HoverLevel(hovKey, hovered, down);
                if(clicked && !UiTheme.IsContextMenuOpen && plugin.quickDrag == null) a.Do();

                var radius = tall ? UiTheme.CardRounding : UiTheme.ControlRounding;
                Vector4 bg, border, iconCol, textCol;
                if(a.Lit) {
                    bg = down ? UiTheme.AccentActive : UiTheme.Mix(UiTheme.Accent, UiTheme.AccentHover, h);
                    border = Vector4.Zero;
                    iconCol = UiTheme.OnAccent;
                    textCol = UiTheme.OnAccent;
                } else {
                    bg = down ? UiTheme.AccentSoft : UiTheme.Mix(tall ? UiTheme.CardBg : UiTheme.TileBg, UiTheme.TileHover, h);
                    border = UiTheme.Mix(UiTheme.BorderSubtle, UiTheme.BorderActive, h);
                    iconCol = UiTheme.Mix(tall ? UiTheme.Violet : UiTheme.TextSoft, UiTheme.Accent, h);
                    textCol = UiTheme.Mix(tall ? UiTheme.Text : UiTheme.TextSoft, UiTheme.Text, h);
                }

                var drawPos = down ? pos + new Vector2(0, 1f) : pos;
                UiTheme.DrawBevelBox(draw, drawPos, drawPos + size, bg, border, radius, down, shadow: true, borderWidth: 1f, hovered: hovered);

                var text = ImGui.CalcTextSize(a.Label);
                var center = drawPos + size * 0.5f;
                if(tall) {
                    UiTheme.DrawIcon(draw, a.Icon, new Vector2(center.X, drawPos.Y + MathF.Round(rowH * 0.35f)), iconCol);
                    draw.PushClipRect(drawPos + new Vector2(2f, 0f), drawPos + size - new Vector2(2f, 0f), true);
                    draw.AddText(UiTheme.Snap(new Vector2(center.X - text.X * 0.5f, drawPos.Y + MathF.Round(rowH * 0.62f))),
                        ImGui.GetColorU32(textCol), a.Label);
                    draw.PopClipRect();
                    if(a.Lit)
                        UiTheme.DrawIcon(draw, FontAwesomeIcon.Check, drawPos + new Vector2(size.X - MathF.Round(11f * s), MathF.Round(11f * s)), UiTheme.OnAccent);
                } else {
                    var iconSpace = MathF.Round(18f * s);
                    var sx = MathF.Floor(drawPos.X + (size.X - text.X - iconSpace) * 0.5f);
                    UiTheme.DrawIcon(draw, a.Icon, new Vector2(sx + MathF.Round(6f * s), center.Y), iconCol);
                    draw.AddText(new Vector2(sx + iconSpace, MathF.Floor(center.Y - text.Y * 0.5f)), ImGui.GetColorU32(textCol), a.Label);
                }

                UiTheme.Hint(a.Tip);
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right))
                    OpenBindMenu(a.Id, a.Label, TileKey(a.Id), TileCommand(a.Id));
            }
            ImGui.SetCursorScreenPos(at);
            ImGui.Dummy(new Vector2(width, head + rowH + MathF.Round(4f * s)));
        }

        // ------------------------------------------------------------------ foreground morphing Bind Context Menu

        private void OpenBindMenu(string id, string label, int keyId, string command) {
            if(UiTheme.IsContextMenuOpen && activeBindMenu?.Id == id) {
                CloseBindMenu();
                return;
            }
            if(activeBindMenu is { } previous && CapturingBinding(previous)) { plugin.CancelCapture(); capturingSoFar = 0; }
            activeBindMenu = new BindMenuTarget(id, label, keyId, command);
            bindMenuJustOpened = true;
            bindMenuHoveredRow = -1;
            var size = MeasureBindMenuSize(activeBindMenu.Value);
            var vp = UiTheme.MainViewportRect();
            bindMenuOrigin = SecondaryOverlayAnimation.PositionNearCursor(ImGui.GetMousePos(), size, vp.Size, Scale, vp.Min).Min;
            UiTheme.OverlayAnim.OpenContextMenu(new RectF(bindMenuOrigin, bindMenuOrigin + size));
        }

        private void CloseBindMenu() {
            if(activeBindMenu is { } m && CapturingBinding(m)) { plugin.CancelCapture(); capturingSoFar = 0; }
            UiTheme.OverlayAnim.CloseContextMenu();
        }

        private int GetKeyBinding(int keyId) => keyId switch {
            5 => plugin.config.HoldHandsKey,
            8 => plugin.config.KissKey,
            13 => plugin.config.CarryKey,
            23 => plugin.config.TailDragKey,
            15 => plugin.config.LipKissKey,
            16 => plugin.config.HugKey,
            14 => plugin.config.LeashKey,
            _ => 0,
        };

        private void SetKeyBinding(int keyId, int value) {
            var cfg = plugin.config;
            switch(keyId) {
                case 5: cfg.HoldHandsKey = value; break;
                case 8: cfg.KissKey = value; break;
                case 13: cfg.CarryKey = value; break;
                case 23: cfg.TailDragKey = value; break;
                case 15: cfg.LipKissKey = value; break;
                case 16: cfg.HugKey = value; break;
                case 14: cfg.LeashKey = value; break;
                default: return;
            }
            plugin.Save();
        }

        private enum BindAction { Bind, Clear, Mode, Sound, Lips, ResetLips, Copy }
        private readonly record struct BindRow(BindAction Action, int Value, FontAwesomeIcon Icon, string Text, Vector4 Colour, bool Glow = false);
        private readonly List<BindRow> bindRows = new(12);
        private Vector2 bindMenuOrigin;

        private bool CapturingBinding(BindMenuTarget m) => plugin.CapturingKey != 0 &&
            (plugin.CapturingKey == m.KeyId || m.Id == "kiss" && plugin.CapturingKey == 8);

        // One row list for sizing, input and the animated foreground, including optional reset actions.
        private Vector2 MeasureBindMenuSize(BindMenuTarget m) {
            var s = Scale;
            bindRows.Clear();
            void Key(int key, string label) {
                var current = GetKeyBinding(key);
                var capture = plugin.CapturingKey == key;
                var text = capture ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按下按键…（Esc 取消）")
                    : current == 0 ? $"绑定{label}" : $"{label}：{Plugin.ComboLabel(current)}";
                bindRows.Add(new(BindAction.Bind, key, FontAwesomeIcon.Keyboard, text, capture ? UiTheme.Highlight : UiTheme.Text, capture));
                if(current != 0) bindRows.Add(new(BindAction.Clear, key, FontAwesomeIcon.Times, $"清除{label}", UiTheme.Danger));
            }
            if(m.Id == "kiss") {
                Key(15, "目标唇吻");
                Key(8, "亲吻任意位置");
                var cfg = plugin.config;
                bindRows.Add(new(BindAction.Mode, 8, FontAwesomeIcon.HandPaper, cfg.KissToggle ? "任意位置模式：切换" : "任意位置模式：按住", UiTheme.Text));
                bindRows.Add(new(BindAction.Mode, 15, FontAwesomeIcon.Kiss, cfg.LipKissToggle ? "目标唇吻模式：切换" : "目标唇吻模式：按住", UiTheme.Text));
                for(var i = 0; i < KissPackLabels.Length; i++) {
                    var selected = cfg.KissSounds == i;
                    bindRows.Add(new(BindAction.Sound, i, selected ? FontAwesomeIcon.Check : FontAwesomeIcon.VolumeUp,
                        "亲吻音效 · " + KissPackLabels[i], selected ? UiTheme.Highlight : UiTheme.Text));
                }
                bindRows.Add(new(BindAction.Lips, 0, FontAwesomeIcon.Kiss, plugin.lipsPicking ? "取消嘴唇定位" : "设置嘴唇位置", UiTheme.Highlight));
                if(cfg.LipsOffsetSet) bindRows.Add(new(BindAction.ResetLips, 0, FontAwesomeIcon.Redo, "重置嘴唇位置", UiTheme.Text));
            } else if(m.KeyId != 0) Key(m.KeyId, "快捷键");
            if(m.Command.Length > 0) bindRows.Add(new(BindAction.Copy, 0, FontAwesomeIcon.Copy, $"复制 {m.Command}", UiTheme.TextSoft));
            var w = MathF.Max(204f * s, ImGui.CalcTextSize(m.Command).X + 76f * s);
            if(m.Id == "kiss") {
                w = MathF.Max(w, 264f * s);
                foreach(var row in bindRows) w = MathF.Max(w, ImGui.CalcTextSize(row.Text).X + 44f * s);
            }
            return new Vector2(MathF.Round(w), MathF.Round((1 + bindRows.Count) * MathF.Round(26f * s) + 14f * s));
        }

        private void ActivateBindRow(BindMenuTarget m, BindRow row) {
            switch(row.Action) {
                case BindAction.Bind:
                    if(plugin.CaptureMouseGuard <= 0) {
                        var same = plugin.CapturingKey == row.Value;
                        plugin.CancelCapture();
                        capturingSoFar = 0;
                        if(!same) plugin.CapturingKey = row.Value;
                    }
                    return;
                case BindAction.Clear: SetKeyBinding(row.Value, 0); break;
                case BindAction.Mode:
                    if(row.Value == 15) plugin.config.LipKissToggle = !plugin.config.LipKissToggle;
                    else plugin.config.KissToggle = !plugin.config.KissToggle;
                    plugin.Save(); return;
                case BindAction.Sound: plugin.PickKissSound(row.Value); return;
                case BindAction.Lips: plugin.ToggleLipsPick(); break;
                case BindAction.ResetLips: plugin.ResetLips(); break;
                case BindAction.Copy: ImGui.SetClipboardText(m.Command); break;
            }
            CloseBindMenu();
        }

        private void StepBindContextMenuHitLayer() {
            if(!UiTheme.IsContextMenuOpen || activeBindMenu is not { } m) return;
            var dt = UiTheme.DeltaTime;
            var size = MeasureBindMenuSize(m);
            var pad = new Vector2(6f * Scale);
            var vp = UiTheme.MainViewportRect();
            var origin = Vector2.Clamp(bindMenuOrigin, vp.Min + pad, Vector2.Max(vp.Min + pad, vp.Max - size - pad));
            UiTheme.OverlayAnim.UpdateContextMenuTarget(new RectF(origin, origin + size));
            UiTheme.OverlayAnim.StepContextMenu(dt);
            var frame = UiTheme.OverlayAnim.CurrentFrame;
            if(!frame.Visible) return;

            var capturing = CapturingBinding(m);
            if(!bindMenuJustOpened && !capturing) {
                var mouse = ImGui.GetMousePos();
                var inside = mouse.X >= frame.Rect.Min.X && mouse.X <= frame.Rect.Max.X &&
                             mouse.Y >= frame.Rect.Min.Y && mouse.Y <= frame.Rect.Max.Y;
                var escClose = ImGui.IsKeyPressed(ImGuiKey.Escape, false) && captureCancelledFrame != ImGui.GetFrameCount();
                if(escClose ||
                   ((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inside)) {
                    CloseBindMenu();
                    return;
                }
            }

            // Transparent fullscreen click-catcher behind the open context menu so outside clicks only dismiss it.
            if(vp.Size.X > 0f && vp.Size.Y > 0f) {
                var backdropFlags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground |
                                    ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
                                    ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                                    ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav;
                if(bindMenuJustOpened) ImGui.SetNextWindowFocus();
                else backdropFlags |= ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus;
                UiTheme.PinToMainViewport();
                ImGui.SetNextWindowPos(vp.Min, ImGuiCond.Always);
                ImGui.SetNextWindowSize(vp.Size, ImGuiCond.Always);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
                ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
                ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
                ImGui.Begin("##slappy_bind_menu_backdrop", backdropFlags);
                ImGui.End();
                ImGui.PopStyleColor(2);
                ImGui.PopStyleVar(2);
            }

            var s = Scale;
            var rowH = MathF.Round(26f * s);
            bindMenuHoveredRow = -1;
            var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoSavedSettings |
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
            UiTheme.PinToMainViewport();
            ImGui.SetNextWindowPos(frame.Rect.Min, ImGuiCond.Always);
            ImGui.SetNextWindowSize(Vector2.Max(new Vector2(8f), frame.Rect.Size), ImGuiCond.Always);
            if(bindMenuJustOpened) {
                ImGui.SetNextWindowFocus();
                bindMenuJustOpened = false;
            }
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(0f, MathF.Round(5f * s)));
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
            ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
            if(ImGui.Begin("##slappy_bind_menu_hit", flags)) {
                var popW = ImGui.GetContentRegionAvail().X;
                ImGui.Dummy(new Vector2(popW, rowH)); // header slot
                for(var i = 0; i < bindRows.Count; i++) {
                    var row = bindRows[i];
                    ImGui.PushID(i);
                    var click = ImGui.InvisibleButton("##bindAction", new Vector2(MathF.Max(1, popW), rowH));
                    if(ImGui.IsItemHovered()) bindMenuHoveredRow = i;
                    ImGui.PopID();
                    if(click && plugin.CaptureMouseGuard <= 0) ActivateBindRow(m, row);
                }
            }
            ImGui.End();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(4);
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

            var rowsStartY = y;
            if(bindMenuHoveredRow >= 0 && UiTheme.IsContextMenuOpen) {
                if(!bindMenuHasHover) { bindMenuHasHover = true; bindMenuHoverSlide.Snap(bindMenuHoveredRow); }
                var slideRow = bindMenuHoverSlide.Step(bindMenuHoveredRow, UiTheme.DeltaTime, 0.09f, CurveMode.EaseOut);
                var hy = MathF.Floor(rowsStartY + slideRow * rowH);
                fg.AddRectFilled(new Vector2(rect.Min.X + 4f * s, hy + 1f), new Vector2(rect.Max.X - 4f * s, hy + rowH - 1f),
                    ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.TileHover, alpha)), MathF.Round(4f * s));
            } else {
                bindMenuHasHover = false;
            }

            foreach(var row in bindRows) {
                var (_, _, icon, text, col, glow) = row;
                var rMin = new Vector2(rect.Min.X + 4f * s, y + 1f);
                var rMax = new Vector2(rect.Max.X - 4f * s, y + rowH - 1f);
                if(glow) {
                    fg.AddRectFilled(rMin, rMax, ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Accent, 0.28f * alpha)), MathF.Round(4f * s));
                    UiTheme.DrawGlowBorder(fg, rMin, rMax, alpha * 0.8f, MathF.Round(4f * s));
                }
                UiTheme.DrawIcon(fg, icon, new Vector2(rect.Min.X + 16f * s, y + rowH * 0.5f), UiTheme.WithAlpha(col, alpha));
                UiTheme.Label(fg, new Vector2(rect.Min.X + 30f * s, y + rowH * 0.5f), w - 38f * s, text, UiTheme.WithAlpha(col, alpha));
                y += rowH;
            }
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
                        ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;
                AllowClickthrough = AllowPinning = AllowBackgroundBlur = false;
                ForceMainWindow = true;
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
            var canEnd = active && activities[0] is { End: not null, Release: not null };
            var title = active ? activities[0].Title : plugin.config.Enabled ? "空闲" : "已暂停";
            if(!active && plugin.config.Enabled && DpsActive()) title = "DPS 中";

            var catSide = MathF.Round(28f * s);
            var expandSide = MathF.Round(24f * s);
            var btnH = MathF.Round(26f * s);
            var stopW = MathF.Round(86f * s);
            var endW = canEnd ? MathF.Round(48f * s) : 0f;
            var gap = MathF.Round(5f * s);

            ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - catSide * 0.5f)));
            if(UiTheme.ThemeButton(plugin.config, catSide)) plugin.Save();

            var right = at.X + width;
            var expandX = right - expandSide;
            var stopX = expandX - gap - stopW;
            var endX = canEnd ? stopX - gap - endW : stopX;
            var dragLeft = at.X + catSide + MathF.Round(6f * s);
            var dragW = MathF.Max(16f, endX - dragLeft - gap);

            ImGui.SetCursorScreenPos(new Vector2(dragLeft, at.Y));
            if(UiTheme.DragHandle(new Vector2(dragW, h), doubleClick: true)) SwitchToMain();
            UiTheme.Hint(active ? $"{activities[0].Title} · {activities[0].Detail}\n拖动此处移动工具条" : "拖动此处移动工具条");

            var draw = ImGui.GetWindowDrawList();
            var dotCol = active ? UiTheme.Accent : plugin.config.Enabled ? UiTheme.Success : UiTheme.TextMuted;
            draw.AddCircleFilled(new Vector2(dragLeft + MathF.Round(4f * s), mid), MathF.Round(3f * s), ImGui.GetColorU32(dotCol), 10);
            UiTheme.Label(draw, new Vector2(dragLeft + MathF.Round(12f * s), mid), MathF.Max(8f, dragW - MathF.Round(12f * s)), title, UiTheme.Text);

            if(active && activities[0] is { End: { } firstEnd, Release: { } firstRelease } first) {
                ImGui.SetCursorScreenPos(new Vector2(endX, MathF.Floor(mid - btnH * 0.5f)));
                if(UiTheme.SoftButton("mini_" + first.Id, firstEnd, width: endW, height: btnH)) firstRelease();
                UiTheme.Hint($"{firstEnd} · {first.Detail}");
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
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoBackground |
                        ImGuiWindowFlags.NoInputs;
                AllowClickthrough = AllowPinning = AllowBackgroundBlur = RespectCloseHotkey = false;
                ForceMainWindow = true;
                DisableFadeInFadeOut = DisableWindowSounds = true;
            }

            public override void PreDraw() {
                scope = UiTheme.PushWindow(owner.plugin.config.PurpleTheme, panel: true);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
                ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
                var rect = owner.modeTransition.CurrentRect;
                var pad = MathF.Round(10f * Scale);
                var min = UiTheme.Snap(rect.Min) - new Vector2(pad);
                var size = Vector2.Max(new Vector2(8f), rect.Size) + new Vector2(pad * 2f);
                ImGui.SetNextWindowPos(min, ImGuiCond.Always);
                ImGui.SetNextWindowSize(size, ImGuiCond.Always);
                if(owner.focusTransition) {
                    owner.focusTransition = false;
                    ImGui.SetNextWindowFocus();
                }
            }

            public override void PostDraw() {
                ImGui.PopStyleVar(2);
                scope?.Dispose();
                scope = null;
            }

            public override void Draw() => owner.DrawTransitionBody(ImGui.GetWindowDrawList());
        }

        private SharedTransitionLayout ComputeMainSharedLayout(RectF mainRect, bool active, Activity? first) {
            var s = Scale;
            var padX = MathF.Floor(14f * s);
            var padY = MathF.Floor(10f * s);
            var contentL = mainRect.Min.X + padX;
            var contentR = mainRect.Max.X - padX;
            var contentW = MathF.Max(20f, contentR - contentL);

            var headerH = MathF.Round(34f * s);
            var headerMidY = MathF.Floor(mainRect.Min.Y + padY + headerH * 0.5f);
            var catSide = MathF.Round(26f * s);
            var catMin = new Vector2(contentL, MathF.Floor(headerMidY - catSide * 0.5f));

            var btnSide = MathF.Round(24f * s);
            var btnGap = MathF.Round(4f * s);
            var minX = contentR - btnSide - btnGap - btnSide;
            var modeMin = new Vector2(minX, MathF.Floor(headerMidY - btnSide * 0.5f));

            var footerH = MathF.Round(34f * s);
            var footerTop = mainRect.Max.Y - padY - footerH;
            var footerMidY = MathF.Floor(footerTop + footerH * 0.5f);
            var stopW = MathF.Round(MathF.Max(88f * s, ImGui.CalcTextSize("全部停止").X + 34f * s));
            var btnH = MathF.Round(26f * s);
            var stopMin = new Vector2(contentR - stopW, MathF.Floor(footerMidY - btnH * 0.5f));

            var dotCenter = new Vector2(contentL + MathF.Round(4f * s), footerMidY);
            var titlePos = new Vector2(contentL + MathF.Round(14f * s), footerMidY);
            var titleW = MathF.Max(10f, contentW - stopW - MathF.Round(52f * s));
            RectF? endBtn = null;

            if(active && first is { } item && activeTab == MainTab.Interact) {
                var spacingY = MathF.Floor(5f * s);
                var navH = MathF.Round(28f * s) + MathF.Round(4f * s);
                var bannerTop = mainRect.Min.Y + padY + headerH + spacingY + navH + spacingY + 1f + spacingY + MathF.Round(8f * s);
                var bannerH = MathF.Round(76f * s);
                var bannerMidY = MathF.Floor(bannerTop + bannerH * 0.5f);
                var x = contentL + MathF.Round(14f * s);
                var labelEnd = contentR - MathF.Round(168f * s);
                if(item is { End: { } endText, Release: not null }) {
                    var endW = MathF.Round(MathF.Max(62f * s, ImGui.CalcTextSize(endText).X + 24f * s));
                    var endH = MathF.Round(28f * s);
                    var btnX = MathF.Floor(MathF.Min(x + MathF.Max(104f * s, ImGui.CalcTextSize(item.Detail).X + 18f * s), labelEnd - endW - MathF.Round(6f * s)));
                    endBtn = new RectF(new Vector2(btnX, MathF.Floor(bannerMidY - endH * 0.5f)),
                        new Vector2(btnX + endW, MathF.Floor(bannerMidY - endH * 0.5f) + endH));
                    labelEnd = btnX - MathF.Round(8f * s);
                }
                var line = ImGui.GetTextLineHeight();
                titlePos = new Vector2(x, MathF.Floor(bannerMidY - line * 0.58f));
                titleW = MathF.Max(20f, labelEnd - x);
            }

            return new SharedTransitionLayout(
                new RectF(catMin, catMin + new Vector2(catSide)),
                dotCenter,
                titlePos,
                titleW,
                endBtn,
                new RectF(stopMin, stopMin + new Vector2(stopW, btnH)),
                new RectF(modeMin, modeMin + new Vector2(btnSide)));
        }

        private static SharedTransitionLayout ComputeMiniSharedLayout(RectF miniRect, bool active) {
            var s = Scale;
            var padX = MathF.Floor(10f * s);
            var padY = MathF.Floor(6f * s);
            var contentL = miniRect.Min.X + padX;
            var contentR = miniRect.Max.X - padX;
            var midY = MathF.Floor(miniRect.Min.Y + padY + (miniRect.Size.Y - padY * 2f) * 0.5f);

            var catSide = MathF.Round(28f * s);
            var expandSide = MathF.Round(24f * s);
            var btnH = MathF.Round(26f * s);
            var stopW = MathF.Round(86f * s);
            var endW = active ? MathF.Round(48f * s) : 0f;
            var gap = MathF.Round(5f * s);

            var catMin = new Vector2(contentL, MathF.Floor(midY - catSide * 0.5f));
            var expandX = contentR - expandSide;
            var modeMin = new Vector2(expandX, MathF.Floor(midY - expandSide * 0.5f));
            var stopX = expandX - gap - stopW;
            var stopMin = new Vector2(stopX, MathF.Floor(midY - btnH * 0.5f));
            var endX = active ? stopX - gap - endW : stopX;
            var dragLeft = contentL + catSide + MathF.Round(6f * s);
            var dragW = MathF.Max(16f, endX - dragLeft - gap);

            RectF? endBtn = active
                ? new RectF(new Vector2(endX, MathF.Floor(midY - btnH * 0.5f)), new Vector2(endX + endW, MathF.Floor(midY - btnH * 0.5f) + btnH))
                : null;

            return new SharedTransitionLayout(
                new RectF(catMin, catMin + new Vector2(catSide)),
                new Vector2(dragLeft + MathF.Round(4f * s), midY),
                new Vector2(dragLeft + MathF.Round(12f * s), midY),
                MathF.Max(8f, dragW - MathF.Round(12f * s)),
                endBtn,
                new RectF(stopMin, stopMin + new Vector2(stopW, btnH)),
                new RectF(modeMin, modeMin + new Vector2(expandSide)));
        }

        private void DrawTransitionBody(ImDrawListPtr draw) {
            if(!modeTransition.Active) return;
            var rect = modeTransition.CurrentRect;
            if(rect.Size.X <= 4f || rect.Size.Y <= 4f) return;

            var s = Scale;
            var k = modeTransition.MiniBlend;
            var rMin = UiTheme.Snap(rect.Min);
            var rMax = UiTheme.Snap(rect.Max);
            var r = MathF.Round(10f * s);
            var bg = UiTheme.Mix(UiTheme.WindowBg, UiTheme.MiniBg, k);

            UiTheme.DrawSoftShadow(draw, rMin, rMax - rMin, r);
            draw.AddRectFilled(rMin, rMax, ImGui.GetColorU32(bg), r);
            draw.PushClipRect(rMin, rMax, true);

            CollectActivities();
            var config = plugin.config;
            var active = config.Enabled && activities.Count > 0;
            Activity? first = active ? activities[0] : null;
            var canEnd = active && first is { End: not null, Release: not null };
            var miniTitle = active ? activities[0].Title : config.Enabled ? "空闲" : "已暂停";
            if(!active && config.Enabled && DpsActive()) miniTitle = "DPS 中";
            var mainStatus = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : plugin.SyncStatus;
            var connected = mainStatus == "已连接";
            var mainStatusText = connected ? "同步已连接" : mainStatus;
            var mainDotCol = connected ? Good : config.Enabled && config.SyncEnabled ? Wait : Muted;
            var miniDotCol = active ? UiTheme.Accent : config.Enabled ? UiTheme.Success : UiTheme.TextMuted;

            var mainLayout = ComputeMainSharedLayout(modeTransition.MainRect, active, first);
            var miniLayout = ComputeMiniSharedLayout(modeTransition.MiniRect, canEnd);

            // Main-only chrome fades smoothly without snapping out
            var bodyAlpha = modeTransition.ContentAlpha;
            var padX = MathF.Floor(14f * s);
            var padY = MathF.Floor(10f * s);
            var headerH = MathF.Round(34f * s);
            var spacingY = MathF.Floor(5f * s);
            var footerH = MathF.Round(34f * s);
            var ruleGap = MathF.Round(2f * s);
            if(bodyAlpha > 0.01f) {
                var headerMidY = MathF.Floor(rMin.Y + padY + MathF.Round(17f * s));
                var titleX = mainLayout.Cat.Max.X + MathF.Round(8f * s) + (rMin.X - modeTransition.MainRect.Min.X);
                UiTheme.Label(draw, new Vector2(titleX, headerMidY), MathF.Max(20f, rMax.X - titleX - 110f * s),
                    "Slappy & Grabby", UiTheme.WithAlpha(UiTheme.Text, bodyAlpha));

                var closeCenter = new Vector2(rMax.X - padX - MathF.Round(12f * s), headerMidY);
                UiTheme.DrawIcon(draw, FontAwesomeIcon.Times, closeCenter, UiTheme.WithAlpha(UiTheme.TextMuted, bodyAlpha));

                var botRuleY = MathF.Floor(rMax.Y - padY - footerH - MathF.Round(6f * s));
                var sepCol = ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Separator, UiTheme.Separator.W * bodyAlpha));
                if(botRuleY > rMin.Y + padY + headerH)
                    draw.AddLine(new Vector2(rMin.X + padX, botRuleY), new Vector2(rMax.X - padX, botRuleY), sepCol, 1f);
            }
            draw.PopClipRect();

            // Main-only body (navigation + active tab) fades and clips inside the morphing frame at full layout width.
            const ImGuiWindowFlags childFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                                                ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground;
            if(bodyAlpha > 0.01f) {
                var shadowPad = MathF.Round(8f * s);
                var bodyOrigin = new Vector2(rMin.X + padX, rMin.Y + padY + headerH + spacingY);
                var clipInsetX = MathF.Max(2f, padX - shadowPad);
                var clipMin = new Vector2(rMin.X + clipInsetX, bodyOrigin.Y);
                var clipMax = new Vector2(rMax.X - clipInsetX, rMax.Y - padY - footerH - ruleGap - MathF.Round(6f * s));
                if(clipMax.X - clipMin.X > 4f && clipMax.Y - clipMin.Y > 4f) {
                    var mainW = MathF.Floor(MathF.Max(20f, modeTransition.MainRect.Size.X - padX * 2f));
                    var mainBodyH = MathF.Max(20f, modeTransition.MainRect.Size.Y - padY * 2f - headerH - spacingY - footerH - ruleGap - MathF.Round(6f * s));
                    var tabW = lastMainInnerW > 0f ? lastMainInnerW : MathF.Max(20f, mainW - shadowPad * 2f);
                    var firstChild = ImGui.GetCurrentContext().WindowsActiveCount;
                    ImGui.SetCursorScreenPos(bodyOrigin);
                    if(ImGui.BeginChild("##slappy_transition_body", new Vector2(mainW, mainBodyH), false, childFlags)) {
                        ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f);
                        ImGui.BeginDisabled(true);
                        DrawNavigation(mainW);
                        UiTheme.PanelRule();
                        var tabAvailH = MathF.Max(1f, ImGui.GetContentRegionAvail().Y);
                        var tabOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());
                        ImGui.SetCursorScreenPos(new Vector2(tabOrigin.X - shadowPad, tabOrigin.Y));
                        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(shadowPad, shadowPad));
                        if(ImGui.BeginChild("##slappy_transition_tab", new Vector2(tabW + shadowPad * 2f, tabAvailH), false, childFlags | ImGuiWindowFlags.AlwaysUseWindowPadding)) {
                            ImGui.SetCursorPosY(ImGui.GetCursorPosY() - lastMainScrollY);
                            plugin.layoutLeft = ImGui.GetCursorPosX();
                            plugin.layoutWidth = tabW;
                            if(!string.IsNullOrEmpty(plugin.hookProblem)) ImGui.TextColored(UiTheme.Danger, plugin.hookProblem);
                            switch(activeTab) {
                                case MainTab.Interact: DrawInteractTab(tabW); break;
                                case MainTab.Sync: plugin.DrawSyncSettings(); break;
                                case MainTab.Dps: DrawDpsTab(tabW); break;
                            }
                        }
                        ImGui.EndChild();
                        ImGui.PopStyleVar();
                        ImGui.EndDisabled();
                        ImGui.PopStyleVar();
                    }
                    ImGui.EndChild();
                    UiWindowMotion.ApplyFadeAndClip(firstChild, ImGui.GetCurrentContext().WindowsActiveCount, new RectF(clipMin, clipMax), bodyAlpha);
                }
            }

            // Shared morphing elements render above the fading main body inside the same window stack.
            ImGui.SetCursorScreenPos(rMin - new Vector2(1f));
            if(ImGui.BeginChild("##slappy_transition_chrome", rMax - rMin + new Vector2(2f), false, childFlags)) {
                var chrome = ImGui.GetWindowDrawList();
                chrome.PushClipRect(rMin, rMax, true);

                // 1. Shared Cat theme button gliding continuously
                var catRect = RectF.Lerp(mainLayout.Cat, miniLayout.Cat, k);
                var catBg = UiTheme.CurrentDark ? UiTheme.AccentSoft : UiTheme.Accent;
                UiTheme.DrawBevelBox(chrome, catRect.Min, catRect.Max, catBg, Vector4.Zero, MathF.Round(8f * s), shadow: true);
                UiTheme.Cat(catRect.Center, catRect.Size.X * 0.78f, UiTheme.CurrentDark);

                // 2. Shared status dot gliding continuously
                var dotCenter = Vector2.Lerp(mainLayout.DotCenter, miniLayout.DotCenter, k);
                var dotCol = UiTheme.Mix(mainDotCol, miniDotCol, k);
                var dotR = MathF.Round(float.Lerp(3.5f * s, 3f * s, k));
                chrome.AddCircleFilled(UiTheme.Snap(dotCenter), dotR, ImGui.GetColorU32(dotCol), 12);

                // 3. Shared status / activity title gliding continuously
                var titlePos = Vector2.Lerp(mainLayout.TitlePos, miniLayout.TitlePos, k);
                var titleW = float.Lerp(mainLayout.TitleWidth, miniLayout.TitleWidth, k);
                if(active && first is { } activeItem && activeTab == MainTab.Interact) {
                    UiTheme.Label(chrome, titlePos, titleW, activeItem.Title, UiTheme.Text);
                } else {
                    var mainTextAlpha = Math.Clamp(1f - k * 1.8f, 0f, 1f);
                    var miniTextAlpha = Math.Clamp((k - 0.30f) / 0.45f, 0f, 1f);
                    if(mainTextAlpha > 0.01f)
                        UiTheme.Label(chrome, titlePos, titleW, mainStatusText, UiTheme.WithAlpha(UiTheme.TextMuted, mainTextAlpha));
                    if(miniTextAlpha > 0.01f)
                        UiTheme.Label(chrome, titlePos, titleW, miniTitle, UiTheme.WithAlpha(UiTheme.Text, miniTextAlpha));
                }

                // 4. Shared active-action release button (when active) gliding directly from banner to mini bar
                if(canEnd && first is { End: { } actEnd, Release: not null } && miniLayout.EndBtn is { } miniEnd) {
                    var fromEnd = mainLayout.EndBtn ?? miniEnd;
                    var endAlpha = mainLayout.EndBtn.HasValue ? 1f : MotionCurve.EaseOut(Math.Clamp((k - 0.45f) / 0.55f, 0f, 1f));
                    if(endAlpha > 0.01f) {
                        var endRect = RectF.Lerp(fromEnd, miniEnd, k);
                        var endBg = UiTheme.Mix(UiTheme.CardBg, UiTheme.TileBg, k);
                        var endInk = UiTheme.Mix(UiTheme.CurrentDark ? UiTheme.Highlight : UiTheme.Accent, UiTheme.TextSoft, k);
                        var endBorder = UiTheme.WithAlpha(UiTheme.BorderSubtle, UiTheme.BorderSubtle.W * k * endAlpha);
                        UiTheme.DrawBevelBox(chrome, endRect.Min, endRect.Max, UiTheme.WithAlpha(endBg, endBg.W * endAlpha), endBorder,
                            UiTheme.ControlRounding, shadow: endAlpha > 0.5f);
                        var endTextSz = ImGui.CalcTextSize(actEnd);
                        chrome.AddText(UiTheme.Snap(endRect.Center - endTextSz * 0.5f), ImGui.GetColorU32(UiTheme.WithAlpha(endInk, endAlpha)), actEnd);
                    }
                }

                // 5. Shared "全部停止" danger button gliding continuously
                var stopRect = RectF.Lerp(mainLayout.StopBtn, miniLayout.StopBtn, k);
                UiTheme.DrawBevelBox(chrome, stopRect.Min, stopRect.Max, UiTheme.DangerSoft,
                    UiTheme.WithAlpha(UiTheme.Danger, 0.28f), UiTheme.ControlRounding, shadow: true);
                const string stopLabel = "全部停止";
                var stopTextSz = ImGui.CalcTextSize(stopLabel);
                var stopIconSpace = MathF.Round(18f * s);
                if(stopIconSpace + stopTextSz.X + 6f * s > stopRect.Size.X) stopIconSpace = 0f;
                var stopLeft = MathF.Floor(stopRect.Min.X + (stopRect.Size.X - stopIconSpace - stopTextSz.X) * 0.5f);
                var stopMidY = MathF.Floor(stopRect.Center.Y);
                if(stopIconSpace > 0f)
                    UiTheme.DrawIcon(chrome, FontAwesomeIcon.StopCircle, new Vector2(stopLeft + MathF.Round(6f * s), stopMidY), UiTheme.Danger);
                chrome.AddText(new Vector2(stopLeft + stopIconSpace, MathF.Floor(stopMidY - stopTextSz.Y * 0.5f)),
                    ImGui.GetColorU32(UiTheme.Danger), stopLabel);

                // 6. Shared window mode toggle button ("-" <-> expand) gliding & cross-fading icon
                var modeRect = RectF.Lerp(mainLayout.ModeBtn, miniLayout.ModeBtn, k);
                var minusAlpha = Math.Clamp(1f - k * 1.5f, 0f, 1f);
                var expandAlpha = Math.Clamp((k - 0.33f) / 0.67f, 0f, 1f);
                if(minusAlpha > 0.01f)
                    UiTheme.DrawIcon(chrome, FontAwesomeIcon.Minus, modeRect.Center, UiTheme.WithAlpha(UiTheme.TextMuted, minusAlpha));
                if(expandAlpha > 0.01f)
                    UiTheme.DrawIcon(chrome, FontAwesomeIcon.Expand, modeRect.Center, UiTheme.WithAlpha(UiTheme.TextMuted, expandAlpha));

                chrome.PopClipRect();
                chrome.AddRect(rMin, rMax, ImGui.GetColorU32(UiTheme.Border), r, ImDrawFlags.None, 1f);
            }
            ImGui.EndChild();
        }
    }
}
