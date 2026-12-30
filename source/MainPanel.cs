using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;
using static GrabbySlappy.PluginInfo;

namespace GrabbySlappy;

/// <summary>Renders the ui-purple B-layout main panel, mini toolbar, morph transition, and foreground bind menu.</summary>
internal sealed partial class MainPanel(Settings config, KeyBindings bindings, MainTiles rows, RightNow rightNow, InteractionStop interactionStop,
    GhostPicture ghosts, IntroWindow introWindow, DevWindow devWindow, StatsWindow statsWindow, OptionsWindow optionsWindow,
    QuickBarWindow quickBarWindow, QuickBar quickBar,
    DpsButtons dpsButtons, ClimaxHearts hearts, DpsCommands dpsCommands, PluginLinks pluginLinks, AnimationSync animationSync,
    PairListView pairListView, SyncToolbar syncToolbar, Dictionary<string, RemotePlayer>.ValueCollection remotes,
    OnlineCount onlineCount, ServerLink serverLink, Action save, MainPanel.UiExtras extras) {

    internal sealed record UiExtras(DpsSession Dps, LineUps LineUps, Scene Scene, GrabTits GrabTits,
        ToyboxWindow ToyboxWindow, DpsWindow DpsWindow, DpsPosePage DpsPosePage, CumGroup CumGroup,
        Names Names, PairRoster PairRoster, PairList PairList, AutoPairs AutoPairs, Consents Consents,
        Func<string?> Resting, Func<string> HookProblem);

    private enum MainTab { Interact, Sync, Dps }

    internal readonly record struct Activity(string Id, string Title, string Detail, string? End, Action? Release);

    private readonly record struct SharedTransitionLayout(
        RectF Cat,
        Vector2 DotCenter,
        Vector2 TitlePos,
        float TitleWidth,
        RectF? EndBtn,
        RectF StopBtn,
        RectF ModeBtn);

    private readonly record struct BindMenuTarget(string Id, string Label, KeyList.Row? Key, string Command);
    private enum BindAction { Bind, Clear, Mode, Sound, Lips, ResetLips, Copy }
    private readonly record struct BindRow(BindAction Action, int Value, FontAwesomeIcon Icon, string Text, Vector4 Colour, bool Glow = false);

    private MainTab activeTab;
    private MainTab lastDrawnTab;
    private BezierTween tabSlide;
    private BezierTween tabContentFade;
    private BezierTween bindMenuHoverSlide;
    private bool bindMenuHasHover;
    private float lastMainScrollY, lastMainInnerW;
    private float layoutLeft;
    private float nowRight;
    private readonly List<Activity> activities = new();

    private BindMenuTarget? activeBindMenu;
    private int bindMenuHoveredRow = -1;
    private bool bindMenuJustOpened;
    private readonly List<BindRow> bindRows = new(12);
    private Vector2 bindMenuOrigin;

    internal bool OptionsOpen => optionsWindow.IsOpen;
    internal void ClearBindMenu() => activeBindMenu = null;

    internal void SyncBindMenuClosed() {
        if(activeBindMenu != null && !UiTheme.IsContextMenuVisible && UiTheme.OverlayAnim.CurrentFrame.MenuAlpha <= 0.005f)
            activeBindMenu = null;
    }

    internal void Open() {
        if(!config.IntroSeen) introWindow.OpenIfClosed();
    }

    private bool DpsActive() => dpsButtons.AnyOn;

    internal void Draw(string? resting, string hookProblem, Action close, Action switchToMini, float contentAlpha) {
        if(UiTheme.IsContextMenuOpen) bindings.CaptureFromPopup();
        else if(bindings.Keys.CaptureMouseGuard > 0) bindings.Keys.CaptureGuardTick();

        var adult = AdultOptions.AdultShown(config);
        if(!adult && activeTab == MainTab.Dps) activeTab = MainTab.Interact;

        rows.Refresh();
        var s = UiTheme.Scale;
        var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
        var changed = UiTheme.WindowHeader(config, string.Empty, close, switchToMini);

        var fading = contentAlpha < 0.999f;
        if(fading) ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * contentAlpha);
        DrawNavigation(width, adult);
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
            layoutLeft = ImGui.GetCursorPosX();
            if(!string.IsNullOrEmpty(resting)) ImGui.TextColored(UiTheme.Warning, resting);
            if(!string.IsNullOrEmpty(hookProblem)) ImGui.TextColored(UiTheme.Danger, hookProblem);
            if(CrashNote.Now is { Closed.Length: > 0 } crash && !ghosts.OffAfterCrash) {
                ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Warning);
                ImGui.TextWrapped(crash.Closed);
                ImGui.PopStyleColor();
                if(ImGui.IsItemHovered()) PluginTip.Text("点击关闭");
                if(ImGui.IsItemClicked()) crash.Closed = string.Empty;
                ImGui.Spacing();
            }
            ghosts.PictureOffNotice(PluginTip.Text);
            ImGui.BeginDisabled(!config.Enabled);
            switch(activeTab) {
                case MainTab.Interact: DrawInteractTab(innerW); break;
                case MainTab.Sync: changed |= syncToolbar.DrawSyncSettings(); break;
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

        if(changed) save();
        StepBindContextMenuHitLayer();
    }

    private void DrawNavigation(float width, bool adult) {
        var s = UiTheme.Scale;
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var draw = ImGui.GetWindowDrawList();
        var dev = devWindow.IsDev();
        var btnSide = MathF.Round(26f * s);
        var btnGap = MathF.Round(4f * s);
        var toolCount = dev ? 5 : 4;
        var toolsW = toolCount * btnSide + (toolCount - 1) * btnGap;
        var tabCount = adult ? 3 : 2;
        var tabAreaW = MathF.Max(120f * s, width - toolsW - MathF.Round(10f * s));
        var tabH = MathF.Round(28f * s);
        var tabGap = MathF.Round(4f * s);
        var tabW = MathF.Floor(MathF.Min(96f * s, (tabAreaW - tabGap * (tabCount - 1)) / tabCount));

        var near = 0;
        foreach(var remote in remotes) if(remote.Owner != 0) ++near;
        var dpsActive = adult && DpsActive();

        var slideX = tabSlide.Step((int)activeTab, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut);
        var indMin = UiTheme.Snap(at + new Vector2(slideX * (tabW + tabGap), 0f));
        var indMax = indMin + new Vector2(tabW, tabH);
        var activeTabBg = UiTheme.SelectedBackground;
        var activeTabInk = UiTheme.SelectedText;
        UiTheme.DrawBevelBox(draw, indMin, indMax, activeTabBg, Vector4.Zero,
            UiTheme.ControlRounding, pressed: false, shadow: true);

        Tab(MainTab.Interact, "互动", FontAwesomeIcon.ThLarge);
        Tab(MainTab.Sync, near > 0 ? $"同步 {near}" : "同步", FontAwesomeIcon.Wifi);
        if(adult) {
            Tab(MainTab.Dps, "DPS 18+", FontAwesomeIcon.Fire);
            UiTheme.Hint("动态插入系统（18+）");
        }

        var toolX = at.X + width - toolsW;
        var toolY = MathF.Floor(at.Y + (tabH - btnSide) * 0.5f);
        ImGui.SetCursorScreenPos(new Vector2(toolX, toolY));
        if(dev) {
            if(UiTheme.ToolButton("dev", FontAwesomeIcon.Wrench, "开发者工具", btnSide, devWindow.PanelVisible)) devWindow.TogglePanel(UiPanelState.ButtonCenter);
            ImGui.SameLine(0, btnGap);
        }
        if(UiTheme.ToolButton("quickbar", FontAwesomeIcon.GripHorizontal,
            config.QuickBar.On ? "左键：隐藏快捷栏\n右键：快捷栏设置" : "左键：显示快捷栏\n右键：快捷栏设置",
            btnSide, config.QuickBar.On))
            quickBar.Toggle();
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) quickBarWindow.OpenFor(-1);
        ImGui.SameLine(0, btnGap);
        if(UiTheme.ToolButton("stats", FontAwesomeIcon.ChartBar, "你的统计", btnSide, statsWindow.PanelActive)) statsWindow.TogglePanel(UiPanelState.ButtonCenter);
        ImGui.SameLine(0, btnGap);
        if(UiTheme.ToolButton("keys", FontAwesomeIcon.Keyboard, "按键设置", btnSide)) optionsWindow.ShowKeys(UiPanelState.ButtonCenter);
        ImGui.SameLine(0, btnGap);
        if(UiTheme.ToolButton("settings", FontAwesomeIcon.Cog, "详细设置与使用引导", btnSide, optionsWindow.PanelActive)) optionsWindow.TogglePanel(UiPanelState.ButtonCenter);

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

    private void DrawInteractTab(float width) {
        DrawActivity(width);
        DrawActions(width, "同行", rows.Together, true);
        DrawActions(width, "娱乐", rows.Fun, false);
        DrawActions(width, "角色", rows.Character, false);
    }

    private void DrawActivity(float width) {
        rightNow.Collect(activities, save);
        var s = UiTheme.Scale;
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

        if(activities.Count == 0) BannerRow("当前没有进行中的互动", animationSync.AnimIdle() is { } idle ? $"Plappy：{idle}" : "选中目标后，点击下方动作", null);
        foreach(var item in activities) BannerRow(item.Title, item.Detail, item);
    }

    private void DrawActions(float width, string title, IReadOnlyList<MainTiles.Tile> actions, bool tall) {
        var s = UiTheme.Scale;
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

        var count = actions.Count;
        if(count == 0) return;
        var w = MathF.Floor((width - (count - 1) * gap) / count);

        for(var i = 0; i < count; i++) {
            var a = actions[i];
            var itemW = i == count - 1 ? MathF.Max(w, width - i * (w + gap)) : w;
            var pos = UiTheme.Snap(at + new Vector2(i * (w + gap), head));
            var size = new Vector2(itemW, rowH);
            ImGui.SetCursorScreenPos(pos);
            var hovKey = ImGui.GetID("##tile_h_" + a.Id);
            var clicked = ImGui.InvisibleButton("##tile_" + a.Id, size);
            var hovered = ImGui.IsItemHovered();
            var down = ImGui.IsItemActive();
            quickBar.DragFrom("main:" + a.Id);
            var h = UiTheme.HoverLevel(hovKey, hovered, down);
            if(clicked && !UiTheme.IsContextMenuOpen && !quickBar.Dragging) a.Do();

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
                OpenBindMenu(a.Id, a.Label, a.Key, a.Command);
        }
        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, head + rowH + MathF.Round(4f * s)));
    }

    // ------------------------------------------------------------------ DPS tab

    private static readonly string[] RoleLabels = { "攻（我进入对方）", "受（对方进入我）" };
    private static readonly string[] RoleShort = { "攻", "受" };

    private bool DrawDpsTab(float width) {
        var changed = false;
        var s = UiTheme.Scale;

        using(UiTheme.Card("tab_dps_main", config.PurpleTheme, 12f)) {
            var inner = MathF.Floor(UiTheme.InnerAvailWidth);
            var gap = MathF.Round(5f * s);
            var rowTop = UiTheme.Snap(ImGui.GetCursorScreenPos());

            var btnH = MathF.Round(26f * s);
            var hasPlappy = pluginLinks.PlappyOpens;
            var toyBoxLit = extras.ToyboxWindow.PanelActive;
            var plappyLit = animationSync.AnimOn || animationSync.AnimAsks().Count > 0;
            var toyBtnW = MathF.Round(ImGui.CalcTextSize("玩具").X + 20f * s);
            var openBtnW = MathF.Round(ImGui.CalcTextSize("完整 DPS").X + 22f * s);
            var syncBtnW = MathF.Round(ImGui.CalcTextSize("同步动画").X + 18f * s);
            var plappyBtnW = hasPlappy ? btnH : 0f;
            var rightBtnsW = toyBtnW + openBtnW + syncBtnW + (hasPlappy ? plappyBtnW + gap : 0f) + gap * 2f;
            var switchW = MathF.Floor(inner - rightBtnsW - gap);
            var wrap = switchW < 2f * ImGui.CalcTextSize("攻").X + 24f * s;
            if(wrap) switchW = inner;
            ImGui.BeginDisabled(Client.IsGPosing);
            var roleIdx = config.CompactBottom ? 1 : 0;
            var labels = switchW >= ImGui.CalcTextSize(RoleLabels[0]).X * 2f + 24f * s ? RoleLabels : RoleShort;
            if(UiTheme.Segments("dpsRoleMain", labels, ref roleIdx, switchW)) { config.CompactBottom = roleIdx == 1; changed = true; }
            ImGui.EndDisabled();
            var bottom = config.CompactBottom;
            var afterSwitch = ImGui.GetCursorScreenPos();
            if(wrap) rowTop.Y = afterSwitch.Y;

            var cursorX = rowTop.X + inner - rightBtnsW;
            if(hasPlappy) {
                ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
                if(UiTheme.ToolButton("tab_dps_plappy", FontAwesomeIcon.Film, "Plappy 动作库：挑选双人动画并与配对玩家一起播放。（/plappy）", btnH, plappyLit)) PluginLinks.OpenPlappy();
                cursorX += plappyBtnW + gap;
            }
            ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
            if(UiTheme.SoftButton("tab_dps_toybox", "玩具", width: toyBtnW, height: btnH, primary: toyBoxLit)) extras.ToyboxWindow.TogglePanel(UiPanelState.ButtonCenter);
            UiTheme.Hint("可拿在左手或右手的互动玩具。");
            cursorX += toyBtnW + gap;
            ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
            if(UiTheme.SoftButton("open_dps_win", "完整 DPS", width: openBtnW, height: btnH, primary: true)) extras.DpsWindow.TogglePanel(UiPanelState.ButtonCenter);
            UiTheme.Hint("打开完整 DPS 窗口，展开「设置」可找到「部位设置」。");
            cursorX += openBtnW + gap;
            ImGui.SetCursorScreenPos(new Vector2(cursorX, rowTop.Y));
            if(UiTheme.SoftButton("dpssyncanims", "同步动画", width: syncBtnW, height: btnH)) extras.LineUps.SyncAll();
            UiTheme.Hint("让附近所有参与 DPS 的角色同时从头播放动画，仅影响你的画面。");
            ImGui.SetCursorScreenPos(new Vector2(rowTop.X, MathF.Max(afterSwitch.Y, rowTop.Y + btnH + gap)));

            if(Client.IsGPosing) {
                if(!SelfLalafell) extras.DpsPosePage.DpsPose();
            } else {
                DrawDpsSpots(inner, MathF.Round(32f * s), bottom);
                ImGui.Spacing();
                changed |= DpsSpeedAndHeart(inner);
                ImGui.Spacing();
                DrawCumGroup(inner);
                ImGui.Spacing();
                DrawAlignmentSection(inner);
            }
        }

        if(SelfActor() is { } me) {
            var activeList = new List<DpsLink>();
            foreach(var link in extras.Scene.Dps)
                if(link.From == me.Address || link.On == me.Address) activeList.Add(link);
            if(activeList.Count > 0 || extras.GrabTits.GrabbingTits) {
                ImGui.Spacing();
                using(UiTheme.Card("tab_dps_live", config.PurpleTheme, 12f)) {
                    ImGui.TextColored(DpsPink, "进行中的 DPS");
                    ImGui.Spacing();
                    nowRight = ImGui.GetCursorPosX() + UiTheme.InnerAvailWidth;
                    foreach(var link in activeList) {
                        var (from, on, which) = (link.From, link.On, link.Which);
                        var fingers = link.Finger;
                        var giving = fingers ? on == me.Address : from == me.Address;
                        var other = giving ? (fingers ? from : on) : (fingers ? on : from);
                        var who = from == on ? "你对自己" : giving ? $"你 → {extras.Names.Who(other)}" : $"{extras.Names.Who(other)} → 你";
                        var spot = DpsButtons.SpotAt(Math.Clamp(which, 0, 5)).Name;
                        if(fingers) spot += "（指交）";
                        float? deep = DpsLink.Hand(which) ? null : dpsCommands.DpsInsideNow(from, on, which);
                        if(NowRow(FontAwesomeIcon.Fire, spot, who, deep, $"dpsrow_{from:X}_{on:X}_{which}")) dpsCommands.DpsEnd(from, on, which);
                    }
                    if(extras.GrabTits.GrabbingTits && NowRow(FontAwesomeIcon.Fire, "抓胸", extras.GrabTits.GrabTitsWho, null, "dpsrow_grabtits"))
                        extras.GrabTits.ToggleGrabTits();
                }
            }
        }
        return changed;
    }

    private void DrawDpsSpots(float width, float height, bool bottom) {
        var s = UiTheme.Scale;
        var spots = DpsButtons.Spots;
        var gap = MathF.Round(5f * s);
        var cellW = MathF.Floor((width - gap * (spots.Length - 1)) / spots.Length);
        var start = UiTheme.Snap(ImGui.GetCursorScreenPos());
        for(var i = 0; i < spots.Length; i++) {
            var spot = spots[i];
            var w = i == spots.Length - 1 ? MathF.Max(cellW, width - i * (cellW + gap)) : cellW;
            var pos = UiTheme.Snap(start + new Vector2(i * (cellW + gap), 0));
            ImGui.SetCursorScreenPos(pos);
            var lit = dpsButtons.Lit(spot.Which, bottom);
            var label = w >= ImGui.CalcTextSize(spot.Short).X + 10 * s ? spot.Short : spot.Letter;
            if(UiTheme.SoftButton($"dpsspot_{spot.Which}", label, width: w, height: height, primary: lit) && !UiTheme.IsContextMenuOpen)
                dpsButtons.DpsSpotClicked(spot.Which, bottom);
            var cmd = DpsButtons.DpsCommandText(spot.Which, bottom);
            UiTheme.Hint($"{(bottom ? "受方" : "攻方")} · {spot.Name}（{cmd}）\n右键可复制命令");
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) OpenBindMenu($"dps_{spot.Which}_{(bottom ? 1 : 0)}", spot.Name, null, cmd);
        }
        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(new Vector2(width, height));
        dpsButtons.DpsPartPicker();
    }

    private bool DpsSpeedAndHeart(float width) {
        var s = UiTheme.Scale;
        var gap = MathF.Round(6f * s);
        var heartSide = MathF.Round(ImGui.GetFrameHeight() + 2f * s);
        var sliderW = MathF.Max(80f * s, width - heartSide - gap);
        var changed = dpsButtons.DpsSpeedSlider(sliderW, "你与伴侣的动作播放速度");
        ImGui.SameLine(0, gap);
        var lit = hearts.HeartForced;
        if(UiTheme.ToolButton("main_heart", FontAwesomeIcon.Heart,
            lit ? "隐藏高潮心形控制条（/slappy climax）" : "显示高潮心形控制条：射精、清理等（/slappy climax）",
            heartSide, lit))
            hearts.HeartToggle();
        return changed;
    }

    private void DrawCumGroup(float width) {
        if(SelfLalafell || Client.IsGPosing) return;
        const string toggle = "切换目标分组", clear = "清空分组";
        var s = UiTheme.Scale;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var toggleW = MathF.Min(width, ImGui.CalcTextSize(toggle).X + 20 * s);
        var clearW = MathF.Min(width, ImGui.CalcTextSize(clear).X + 20 * s);
        if(UiTheme.SoftButton("cumgroup", toggle, width: toggleW) && !UiTheme.IsContextMenuOpen) extras.CumGroup.Toggle();
        UiTheme.Hint("将配对目标加入或移出射精分组。组内无需开始 DPS 即可互相射精。\n/slappy group（右键可复制命令）");
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) OpenBindMenu("cumgroup", toggle, null, "/slappy group");
        if(extras.CumGroup.Added == 0) return;
        var together = width >= toggleW + gap + clearW;
        if(together) ImGui.SameLine();
        if(UiTheme.SoftButton("cumgroupclear", clear, width: clearW) && !UiTheme.IsContextMenuOpen) extras.CumGroup.Clear();
        UiTheme.Hint("移除你添加的所有成员。\n/slappy group clear（右键可复制命令）");
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) OpenBindMenu("cumgroupclear", clear, null, "/slappy group clear");
        var count = $"已添加 {extras.CumGroup.Added} 人";
        if(width >= (together ? toggleW + gap : 0) + clearW + gap + ImGui.CalcTextSize(count).X)
            UiTheme.SameLineCenteredText(count, Muted);
        else
            ImGui.TextColored(Muted, count);
    }

    private bool NowRow(FontAwesomeIcon icon, string what, string rest, float? deep, string? endId = null) {
        var s = UiTheme.Scale;
        var draw = ImGui.GetWindowDrawList();
        var at = ImGui.GetCursorScreenPos();
        var line = ImGui.GetTextLineHeight();
        IconText(draw, at + new Vector2(8 * s, line / 2), icon, Coral, 0.9f);
        ImGui.SetCursorScreenPos(at + new Vector2(24 * s, 0));
        ImGui.TextColored(Muted, what);
        var col = MathF.Max(110f * s, 24f * s + ImGui.CalcTextSize(what).X + 10f * s);
        ImGui.SameLine(layoutLeft + col);
        ImGui.PushTextWrapPos(nowRight - (endId != null ? 24 * s : 0f));
        ImGui.PushStyleColor(ImGuiCol.Text, Soft);
        ImGui.TextUnformatted(rest);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        var ended = false;
        if(endId != null) {
            var close = MathF.Round(20f * s);
            var closeAt = UiTheme.Snap(new Vector2(ImGui.GetWindowPos().X + nowRight - close, at.Y + (line - close) * 0.5f));
            var after = ImGui.GetCursorScreenPos();
            ImGui.SetCursorScreenPos(closeAt);
            ended = ImGui.InvisibleButton("##nowend_" + endId, new Vector2(close, close));
            var hov = ImGui.IsItemHovered();
            if(hov) draw.AddCircleFilled(closeAt + new Vector2(close * 0.5f, close * 0.5f), close * 0.5f, ImGui.GetColorU32(TileHover), 20);
            IconText(draw, closeAt + new Vector2(close * 0.5f, close * 0.5f), FontAwesomeIcon.Times, hov ? UiTheme.Text : Muted, 0.8f);
            UiTheme.Hint("结束这一项");
            ImGui.SetCursorScreenPos(after);
        }
        if(deep is { } inside) {
            var windowX = ImGui.GetWindowPos().X;
            var barLeft = windowX + layoutLeft + col;
            var barY = ImGui.GetCursorScreenPos().Y + 2 * s;
            var barWidth = MathF.Max(40 * s, windowX + nowRight - barLeft - 80 * s);
            var share = Math.Clamp(inside / 0.25f, 0f, 1f);
            draw.AddRectFilled(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * s), ImGui.GetColorU32(TileBg), 3 * s);
            var barStart = UiTheme.CurrentDark ? UiTheme.Accent : Coral;
            if(share > 0) draw.AddRectFilledMultiColor(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth * share, barY + 5 * s),
                ImGui.GetColorU32(barStart), ImGui.GetColorU32(Amber), ImGui.GetColorU32(Amber), ImGui.GetColorU32(barStart));
            draw.AddRect(new Vector2(barLeft, barY), new Vector2(barLeft + barWidth, barY + 5 * s), ImGui.GetColorU32(UiTheme.Border), 3 * s, ImDrawFlags.None, 1f);
            draw.AddText(new Vector2(barLeft + barWidth + 8 * s, barY - line / 2 + 3 * s), ImGui.GetColorU32(Muted), "深 " + (inside * 100f).ToString("0.0") + " 厘米");
            ImGui.Dummy(new Vector2(1, 9 * s));
        }
        return ended;
    }

    // ------------------------------------------------------------------ Footer

    private bool DrawFooter(float width, float height) {
        var s = UiTheme.Scale;
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var draw = ImGui.GetWindowDrawList();
        var mid = MathF.Floor(at.Y + height * 0.5f);
        var stopW = MathF.Round(MathF.Max(88f * s, ImGui.CalcTextSize("全部停止").X + 34f * s));
        var btnH = MathF.Round(26f * s);
        var moreSide = MathF.Round(26f * s);
        var rightBlock = stopW + moreSide + MathF.Round(6f * s);

        var changed = false;
        if(activeTab == MainTab.Sync && config.Enabled && config.SyncEnabled) {
            var autoH = MathF.Max(MathF.Round(18f * s), ImGui.GetTextLineHeight());
            ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - autoH * 0.5f)));
            changed = syncToolbar.DrawSyncAutoSwitch();
        } else {
            var status = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : serverLink.SyncStatus;
            var connected = status == "已连接";
            if(connected) onlineCount.KeepOnlineCount();
            var hint = connected ? $"同步已连接 · {onlineCount.Text}" : status;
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
        StopButtonUi(stopW, btnH);

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(width, height));
        return changed;
    }

    private void StopButtonUi(float width, float height) {
        if(UiTheme.SoftButton("stopAll", "全部停止", FontAwesomeIcon.StopCircle, width, height, danger: true)) {
            interactionStop.StopAll("settings button");
            Say("[Slappy & Grabby] 已全部停止。");
        }
        UiTheme.Hint("松开所有手、牵引绳和拥抱，结束他人的亲吻，收起手机与道具并退出打斗。\n未开启「保持布娃娃」时也会解除布娃娃效果。");
    }

    // ------------------------------------------------------------------ Foreground morphing Bind Context Menu

    private void OpenBindMenu(string id, string label, KeyList.Row? key, string command) {
        if(UiTheme.IsContextMenuOpen && activeBindMenu?.Id == id) {
            CloseBindMenu();
            return;
        }
        if(activeBindMenu is { } previous && CapturingBinding(previous)) bindings.Keys.Capture(0);
        activeBindMenu = new BindMenuTarget(id, label, key, command);
        bindMenuJustOpened = true;
        bindMenuHoveredRow = -1;
        var size = MeasureBindMenuSize(activeBindMenu.Value);
        var vp = UiTheme.MainViewportRect();
        bindMenuOrigin = SecondaryOverlayAnimation.PositionNearCursor(ImGui.GetMousePos(), size, vp.Size, UiTheme.Scale, vp.Min).Min;
        UiTheme.OverlayAnim.OpenContextMenu(new RectF(bindMenuOrigin, bindMenuOrigin + size));
    }

    internal void CloseBindMenu() {
        if(activeBindMenu is { } m && CapturingBinding(m)) bindings.Keys.Capture(0);
        UiTheme.OverlayAnim.CloseContextMenu();
    }

    private bool CapturingBinding(BindMenuTarget m) => bindings.Keys.Capturing != 0 &&
        (m.Key != null && bindings.Keys.Capturing == m.Key.Number || m.Id == "kiss" && bindings.Keys.Capturing == KeyList.Kiss.Number);

    private Vector2 MeasureBindMenuSize(BindMenuTarget m) {
        var s = UiTheme.Scale;
        bindRows.Clear();
        void Key(KeyList.Row row, string label) {
            var current = row.Field(config);
            var capture = bindings.Keys.Capturing == row.Number;
            var text = capture ? (bindings.Keys.CapturingSoFar != 0 ? ComboLabel(bindings.Keys.CapturingSoFar) + " + ..." : "请按下按键…（Esc 取消）")
                : current == 0 ? $"绑定{label}" : $"{label}：{ComboLabel(current)}";
            bindRows.Add(new(BindAction.Bind, row.Number, FontAwesomeIcon.Keyboard, text, capture ? UiTheme.Highlight : UiTheme.Text, capture));
            if(current != 0) bindRows.Add(new(BindAction.Clear, row.Number, FontAwesomeIcon.Times, $"清除{label}", UiTheme.Danger));
        }
        if(m.Id == "kiss") {
            Key(KeyList.LipKiss, "目标唇吻");
            Key(KeyList.Kiss, "亲吻任意位置");
            bindRows.Add(new(BindAction.Mode, KeyList.Kiss.Number, FontAwesomeIcon.HandPaper, config.KissToggle ? "任意位置模式：切换" : "任意位置模式：按住", UiTheme.Text));
            bindRows.Add(new(BindAction.Mode, KeyList.LipKiss.Number, FontAwesomeIcon.Kiss, config.LipKissToggle ? "目标唇吻模式：切换" : "目标唇吻模式：按住", UiTheme.Text));
            var packs = Kissing.Packs;
            for(var i = 0; i <= packs.Length; i++) {
                var selected = config.KissSounds == i;
                var packName = i == 0 ? "无声音" : packs[i - 1].Name;
                bindRows.Add(new(BindAction.Sound, i, selected ? FontAwesomeIcon.Check : FontAwesomeIcon.VolumeUp,
                    "亲吻音效 · " + packName, selected ? UiTheme.Highlight : UiTheme.Text));
            }
            bindRows.Add(new(BindAction.Lips, 0, FontAwesomeIcon.Kiss, bindings.KissControls.LipsPicking ? "取消嘴唇定位" : "设置嘴唇位置", UiTheme.Highlight));
            if(config.LipsOffsetSet) bindRows.Add(new(BindAction.ResetLips, 0, FontAwesomeIcon.Redo, "重置嘴唇位置", UiTheme.Text));
        } else if(m.Key != null) Key(m.Key, "快捷键");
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
                if(bindings.Keys.CaptureMouseGuard <= 0) {
                    var same = bindings.Keys.Capturing == row.Value;
                    bindings.Keys.Capture(same ? 0 : row.Value);
                }
                return;
            case BindAction.Clear:
                KeyList.For(row.Value).Field(config) = 0;
                save();
                break;
            case BindAction.Mode:
                if(row.Value == KeyList.LipKiss.Number) config.LipKissToggle = !config.LipKissToggle;
                else config.KissToggle = !config.KissToggle;
                save();
                return;
            case BindAction.Sound:
                bindings.KissControls.PickKissSound(row.Value);
                return;
            case BindAction.Lips:
                bindings.KissControls.ToggleLipsPick();
                break;
            case BindAction.ResetLips:
                bindings.KissControls.ResetLips();
                break;
            case BindAction.Copy:
                ImGui.SetClipboardText(m.Command);
                break;
        }
        CloseBindMenu();
    }

    private void StepBindContextMenuHitLayer() {
        if(!UiTheme.IsContextMenuOpen || activeBindMenu is not { } m) return;
        var dt = UiTheme.DeltaTime;
        var size = MeasureBindMenuSize(m);
        var s = UiTheme.Scale;
        var pad = new Vector2(6f * s);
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
            var escClose = ImGui.IsKeyPressed(ImGuiKey.Escape, false) && bindings.Keys.CaptureCancelledFrame != ImGui.GetFrameCount();
            if(escClose || ((ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && !inside)) {
                CloseBindMenu();
                return;
            }
        }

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
            ImGui.Dummy(new Vector2(popW, rowH));
            for(var i = 0; i < bindRows.Count; i++) {
                var row = bindRows[i];
                ImGui.PushID(i);
                var click = ImGui.InvisibleButton("##bindAction", new Vector2(MathF.Max(1, popW), rowH));
                if(ImGui.IsItemHovered()) bindMenuHoveredRow = i;
                ImGui.PopID();
                if(click && bindings.Keys.CaptureMouseGuard <= 0) ActivateBindRow(m, row);
            }
        }
        ImGui.End();
        ImGui.PopStyleColor(2);
        ImGui.PopStyleVar(4);
    }

    internal void DrawBindContextMenu(ImDrawListPtr fg, RectF rect, float alpha) {
        if(activeBindMenu is not { } m || alpha <= 0.005f) return;
        var s = UiTheme.Scale;
        var padY = MathF.Round(5f * s);
        var rowH = MathF.Round(26f * s);
        var y = MathF.Floor(rect.Min.Y + padY);
        var w = rect.Size.X;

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

    // ------------------------------------------------------------------ Mini Bar & Transition

    internal void DrawMiniBar(Action switchToMain) {
        var s = UiTheme.Scale;
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var avail = ImGui.GetContentRegionAvail();
        var width = MathF.Floor(avail.X);
        var h = MathF.Floor(avail.Y);
        var mid = MathF.Floor(at.Y + h * 0.5f);
        rightNow.Collect(activities, save);

        var active = config.Enabled && activities.Count > 0;
        var canEnd = active && activities[0] is { End: not null, Release: not null };
        var title = active ? activities[0].Title : config.Enabled ? "空闲" : "已暂停";
        if(!active && config.Enabled && DpsActive()) title = "DPS 中";

        var catSide = MathF.Round(28f * s);
        var expandSide = MathF.Round(24f * s);
        var btnH = MathF.Round(26f * s);
        var stopW = MathF.Round(86f * s);
        var endW = canEnd ? MathF.Round(48f * s) : 0f;
        var gap = MathF.Round(5f * s);

        ImGui.SetCursorScreenPos(new Vector2(at.X, MathF.Floor(mid - catSide * 0.5f)));
        if(UiTheme.ThemeButton(config, catSide)) save();

        var right = at.X + width;
        var expandX = right - expandSide;
        var stopX = expandX - gap - stopW;
        var endX = canEnd ? stopX - gap - endW : stopX;
        var dragLeft = at.X + catSide + MathF.Round(6f * s);
        var dragW = MathF.Max(16f, endX - dragLeft - gap);

        ImGui.SetCursorScreenPos(new Vector2(dragLeft, at.Y));
        if(UiTheme.DragHandle(new Vector2(dragW, h), doubleClick: true)) switchToMain();
        UiTheme.Hint(active ? $"{activities[0].Title} · {activities[0].Detail}\n拖动此处移动工具条" : "拖动此处移动工具条");

        var draw = ImGui.GetWindowDrawList();
        var dotCol = active ? UiTheme.Accent : config.Enabled ? UiTheme.Success : UiTheme.TextMuted;
        draw.AddCircleFilled(new Vector2(dragLeft + MathF.Round(4f * s), mid), MathF.Round(3f * s), ImGui.GetColorU32(dotCol), 10);
        UiTheme.Label(draw, new Vector2(dragLeft + MathF.Round(12f * s), mid), MathF.Max(8f, dragW - MathF.Round(12f * s)), title, UiTheme.Text);

        if(active && activities[0] is { End: { } firstEnd, Release: { } firstRelease } first) {
            ImGui.SetCursorScreenPos(new Vector2(endX, MathF.Floor(mid - btnH * 0.5f)));
            if(UiTheme.SoftButton("mini_" + first.Id, firstEnd, width: endW, height: btnH)) firstRelease();
            UiTheme.Hint($"{firstEnd} · {first.Detail}");
        }

        ImGui.SetCursorScreenPos(new Vector2(stopX, MathF.Floor(mid - btnH * 0.5f)));
        StopButtonUi(stopW, btnH);

        ImGui.SetCursorScreenPos(new Vector2(expandX, MathF.Floor(mid - expandSide * 0.5f)));
        if(UiTheme.ToolButton("expand", FontAwesomeIcon.Expand, "展开主窗口", expandSide)) switchToMain();
    }

    private SharedTransitionLayout ComputeMainSharedLayout(RectF mainRect, bool active, Activity? first) {
        var s = UiTheme.Scale;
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
        var s = UiTheme.Scale;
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

    internal void DrawTransitionBody(ImDrawListPtr draw, WindowModeTransition modeTransition, string hookProblem) {
        if(!modeTransition.Active) return;
        var rect = modeTransition.CurrentRect;
        if(rect.Size.X <= 4f || rect.Size.Y <= 4f) return;

        var s = UiTheme.Scale;
        var k = modeTransition.MiniBlend;
        var rMin = UiTheme.Snap(rect.Min);
        var rMax = UiTheme.Snap(rect.Max);
        var r = MathF.Round(10f * s);
        var bg = UiTheme.Mix(UiTheme.WindowBg, UiTheme.MiniBg, k);

        UiTheme.DrawSoftShadow(draw, rMin, rMax - rMin, r);
        draw.AddRectFilled(rMin, rMax, ImGui.GetColorU32(bg), r);
        draw.PushClipRect(rMin, rMax, true);

        rightNow.Collect(activities, save);
        var active = config.Enabled && activities.Count > 0;
        Activity? first = active ? activities[0] : null;
        var canEnd = active && first is { End: not null, Release: not null };
        var miniTitle = active ? activities[0].Title : config.Enabled ? "空闲" : "已暂停";
        if(!active && config.Enabled && DpsActive()) miniTitle = "DPS 中";
        var mainStatus = !config.Enabled ? "已暂停" : !config.SyncEnabled ? "同步已关闭" : serverLink.SyncStatus;
        var connected = mainStatus == "已连接";
        var mainStatusText = connected ? "同步已连接" : mainStatus;
        var mainDotCol = connected ? Good : config.Enabled && config.SyncEnabled ? Wait : Muted;
        var miniDotCol = active ? UiTheme.Accent : config.Enabled ? UiTheme.Success : UiTheme.TextMuted;

        var mainLayout = ComputeMainSharedLayout(modeTransition.MainRect, active, first);
        var miniLayout = ComputeMiniSharedLayout(modeTransition.MiniRect, canEnd);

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
                    DrawNavigation(mainW, AdultOptions.AdultShown(config));
                    UiTheme.PanelRule();
                    var tabAvailH = MathF.Max(1f, ImGui.GetContentRegionAvail().Y);
                    var tabOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    ImGui.SetCursorScreenPos(new Vector2(tabOrigin.X - shadowPad, tabOrigin.Y));
                    ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(shadowPad, shadowPad));
                    if(ImGui.BeginChild("##slappy_transition_tab", new Vector2(tabW + shadowPad * 2f, tabAvailH), false, childFlags | ImGuiWindowFlags.AlwaysUseWindowPadding)) {
                        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - lastMainScrollY);
                        layoutLeft = ImGui.GetCursorPosX();
                        if(!string.IsNullOrEmpty(hookProblem)) ImGui.TextColored(UiTheme.Danger, hookProblem);
                        switch(activeTab) {
                            case MainTab.Interact: DrawInteractTab(tabW); break;
                            case MainTab.Sync: syncToolbar.DrawSyncSettings(); break;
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

        ImGui.SetCursorScreenPos(rMin - new Vector2(1f));
        if(ImGui.BeginChild("##slappy_transition_chrome", rMax - rMin + new Vector2(2f), false, childFlags)) {
            var chrome = ImGui.GetWindowDrawList();
            chrome.PushClipRect(rMin, rMax, true);

            var catRect = RectF.Lerp(mainLayout.Cat, miniLayout.Cat, k);
            var catBg = UiTheme.CurrentDark ? UiTheme.AccentSoft : UiTheme.Accent;
            UiTheme.DrawBevelBox(chrome, catRect.Min, catRect.Max, catBg, Vector4.Zero, MathF.Round(8f * s), shadow: true);
            UiTheme.Cat(catRect.Center, catRect.Size.X * 0.78f, UiTheme.CurrentDark);

            var dotCenter = Vector2.Lerp(mainLayout.DotCenter, miniLayout.DotCenter, k);
            var dotCol = UiTheme.Mix(mainDotCol, miniDotCol, k);
            var dotR = MathF.Round(float.Lerp(3.5f * s, 3f * s, k));
            chrome.AddCircleFilled(UiTheme.Snap(dotCenter), dotR, ImGui.GetColorU32(dotCol), 12);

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
