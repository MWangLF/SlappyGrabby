using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiFileDialog;

namespace GrabbySlappy;

/// <summary>Themed frosted side ear tab + seamless concave-shoulder actor drawer on the DPS window.</summary>
internal sealed class ActorsPanel(Actors ownActors, Crouching crouching, DpsActors dpsActors, PosedDps posedDps,
    Func<nint, string> gposeActorName, HandModes handModes, ActorPresetsWindow presetsWindow) {
    private readonly FileDialogManager actorFiles = new();
    private bool actorDrawerOpen;
    private float actorDrawerShown, actorTabHeat, actorOffsetChevron, actorSceneChevron, actorDrawerContentH;
    internal float Bottom { get; private set; }   // (the screen's Y its panel ends at - 0: put away; the GPose settings' panel goes under it)
    internal const float ActorTabDown = 44f;      // (layout spacing reference)
    private bool actorOffsetOpen, actorSceneOpen;
    private nint sceneGiver, sceneReceiver;
    private int sceneSpot;
    private static readonly int[] SceneSpots = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };

    internal void Open() => actorDrawerOpen = true;
    internal void Close() { actorDrawerOpen = false; actorDrawerShown = 0f; Bottom = 0f; }

    /// <summary>Keep standalone file dialog and actor presets editor responsive even if DPS window closes.</summary>
    internal void DrawExternalWindows() {
        actorFiles.Draw();
        presetsWindow.Draw();
    }

    internal static void DrawerKeepAboveId(uint targetWindowId) =>
        UiSideTabs.BringJustAbove(ImGuiP.GetCurrentWindow(), targetWindowId);

    /// <summary>Seamless concave-Bezier-shoulder shell attached to the parent edge (zero seam line + outer soft drop shadow).</summary>
    internal static void DrawDrawerShell(ImDrawListPtr draw, float edgeX, float top, float bottom, float visibleW, int side,
        float shoulderTop, float shoulderBot, float radius, float alpha, float shadowAlpha) {
        if(visibleW <= 0.5f || bottom <= top || alpha <= 0.005f) return;
        float s = UiTheme.Scale;
        float h = bottom - top;
        float r = MathF.Min(radius, MathF.Min(visibleW * 0.5f, h * 0.5f));
        float shT = MathF.Min(shoulderTop, MathF.Max(0f, visibleW - r));
        float shB = MathF.Min(shoulderBot, MathF.Max(0f, visibleW - r));
        float rimX = edgeX - side * 0.5f;
        float seamX = edgeX - side * 1.5f;
        float outerX = edgeX + side * visibleW;
        float outerRimX = outerX - side * 0.5f;
        float topRim = top + 0.5f;
        float botRim = bottom - 0.5f;
        float rStroke = MathF.Max(0.5f, r - 0.5f);

        const int seg = 8;
        var outline = new List<Vector2>(seg * 4 + 8);
        if(shT > 0.5f) {
            for(int i = 0; i <= seg; i++) {
                float u = i / (float)seg;
                float inv = 1f - u;
                float p0x = rimX, p0y = topRim - shT;
                float p1x = rimX, p1y = topRim - shT * 0.25f;
                float p2x = edgeX + side * shT * 0.25f, p2y = topRim;
                float p3x = edgeX + side * shT, p3y = topRim;
                float x = inv * inv * inv * p0x + 3f * inv * inv * u * p1x + 3f * inv * u * u * p2x + u * u * u * p3x;
                float y = inv * inv * inv * p0y + 3f * inv * inv * u * p1y + 3f * inv * u * u * p2y + u * u * u * p3y;
                outline.Add(new Vector2(x, y));
            }
        } else {
            outline.Add(new Vector2(rimX, topRim));
        }

        float cTopX = outerRimX - side * rStroke;
        float cTopY = topRim + rStroke;
        for(int i = 0; i <= seg; i++) {
            float a = -MathF.PI * 0.5f + (MathF.PI * 0.5f) * (i / (float)seg);
            var (sin, cos) = MathF.SinCos(a);
            outline.Add(new Vector2(cTopX + side * cos * rStroke, cTopY + sin * rStroke));
        }

        float cBotX = outerRimX - side * rStroke;
        float cBotY = botRim - rStroke;
        for(int i = 0; i <= seg; i++) {
            float a = (MathF.PI * 0.5f) * (i / (float)seg);
            var (sin, cos) = MathF.SinCos(a);
            outline.Add(new Vector2(cBotX + side * cos * rStroke, cBotY + sin * rStroke));
        }

        if(shB > 0.5f) {
            for(int i = 0; i <= seg; i++) {
                float u = i / (float)seg;
                float inv = 1f - u;
                float p0x = edgeX + side * shB, p0y = botRim;
                float p1x = edgeX + side * shB * 0.25f, p1y = botRim;
                float p2x = rimX, p2y = botRim + shB * 0.25f;
                float p3x = rimX, p3y = botRim + shB;
                float x = inv * inv * inv * p0x + 3f * inv * inv * u * p1x + 3f * inv * u * u * p2x + u * u * u * p3x;
                float y = inv * inv * inv * p0y + 3f * inv * inv * u * p1y + 3f * inv * u * u * p2y + u * u * u * p3y;
                outline.Add(new Vector2(x, y));
            }
        } else {
            outline.Add(new Vector2(rimX, botRim));
        }

        // 1. Soft outer drop shadow kept strictly outside the parent window edge.
        var shadowBase = UiTheme.DropShadow;
        if(shadowBase.W > 0.005f && shadowAlpha > 0.005f) {
            var clipMin = side > 0 ? new Vector2(edgeX, top - shT - 12f * s) : new Vector2(outerX - 18f * s, top - shT - 12f * s);
            var clipMax = side > 0 ? new Vector2(outerX + 18f * s, bottom + shB + 16f * s) : new Vector2(edgeX, bottom + shB + 16f * s);
            draw.PushClipRect(clipMin, clipMax, false);
            var shMin = new Vector2(MathF.Min(edgeX, outerX), top);
            var shSize = new Vector2(visibleW, h);
            UiTheme.DrawSoftShadow(draw, shMin, shSize, r, pressed: false, hovered: false, alphaScale: shadowAlpha);
            draw.PopClipRect();
        }

        // 2. Seamless opaque WindowBg fill + concave top/bottom shoulder fillets extending into seamX.
        uint bgCol = ImGui.GetColorU32(UiTheme.WindowBg with { W = alpha });
        var uv = ImGui.GetFontTexUvWhitePixel();
        var bodyMin = new Vector2(MathF.Min(seamX, outerX), top);
        var bodyMax = new Vector2(MathF.Max(seamX, outerX), bottom);
        draw.AddRectFilled(bodyMin, bodyMax, bgCol, r, side > 0 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersLeft);

        if(shT > 0.5f) {
            draw.PrimReserve(6 * seg, 6 * seg);
            for(int i = 1; i <= seg; i++) {
                var a = outline[i - 1];
                var b = outline[i];
                var aBase = new Vector2(seamX, a.Y);
                var bBase = new Vector2(seamX, b.Y);
                draw.PrimVtx(aBase, uv, bgCol);
                draw.PrimVtx(a, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(bBase, uv, bgCol);
                draw.PrimVtx(aBase, uv, bgCol);
            }
            draw.AddRectFilled(new Vector2(MathF.Min(seamX, edgeX + side * shT), top - 0.5f),
                new Vector2(MathF.Max(seamX, edgeX + side * shT), top + 1.5f), bgCol);
        }
        if(shB > 0.5f) {
            int start = outline.Count - (seg + 1);
            draw.PrimReserve(6 * seg, 6 * seg);
            for(int i = start + 1; i < outline.Count; i++) {
                var a = outline[i - 1];
                var b = outline[i];
                var aBase = new Vector2(seamX, a.Y);
                var bBase = new Vector2(seamX, b.Y);
                draw.PrimVtx(aBase, uv, bgCol);
                draw.PrimVtx(a, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(bBase, uv, bgCol);
                draw.PrimVtx(aBase, uv, bgCol);
            }
            draw.AddRectFilled(new Vector2(MathF.Min(seamX, edgeX + side * shB), bottom - 1.5f),
                new Vector2(MathF.Max(seamX, edgeX + side * shB), bottom + 0.5f), bgCol);
        }

        // 3. Continuous outer rim stroke continuing the parent 1px WindowBorder seamlessly (no seam line).
        draw.PathClear();
        for(int i = 0; i < outline.Count; i++) draw.PathLineTo(outline[i]);
        draw.PathStroke(ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Border, UiTheme.Border.W * alpha)), ImDrawFlags.None, 1f);
    }

    internal static void DrawBadgePill(ImDrawListPtr draw, Vector2 pos, string text, Vector4 bg, Vector4 border, Vector4 ink, float s) {
        var textSz = ImGui.CalcTextSize(text);
        var padX = MathF.Round(6f * s);
        var h = MathF.Round(MathF.Max(18f * s, textSz.Y + 4f * s));
        var w = MathF.Round(textSz.X + padX * 2f);
        var min = UiTheme.Snap(pos);
        var max = min + new Vector2(w, h);
        var r = h * 0.5f;
        draw.AddRectFilled(min, max, ImGui.GetColorU32(bg), r);
        if(border.W > 0.005f) draw.AddRect(min, max, ImGui.GetColorU32(border), r, ImDrawFlags.None, 1f);
        draw.AddText(UiTheme.Snap(new Vector2(min.X + padX, min.Y + (h - textSz.Y) * 0.5f)), ImGui.GetColorU32(ink), text);
        ImGui.SetCursorScreenPos(min);
        ImGui.Dummy(new Vector2(w, h));
    }

    private static bool DrawActorFoldHeader(string id, string title, FontAwesomeIcon icon, ref bool open, ref float chevron, float s, string? badge = null, string? tip = null, Action? rightAction = null) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var availW = MathF.Floor(UiTheme.InnerAvailWidth);
        var h = MathF.Round(24f * s);
        var chevW = MathF.Round(20f * s);
        var draw = ImGui.GetWindowDrawList();

        var hitW = MathF.Max(20f, availW - (rightAction != null ? MathF.Round(24f * s) : 0f));
        ImGui.SetCursorScreenPos(at);
        var clicked = ImGui.InvisibleButton("##fold_" + id, new Vector2(hitW, h));
        var hovered = ImGui.IsItemHovered();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##foldh_" + id), hovered, ImGui.IsItemActive());
        if(clicked) open = !open;
        if(!string.IsNullOrEmpty(tip)) UiTheme.Hint(tip);

        if(hov > 0.01f) {
            draw.AddRectFilled(at - new Vector2(4f * s, 1f), at + new Vector2(availW + 4f * s, h + 1f),
                ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.TileHover, UiTheme.TileHover.W * hov * 0.7f)), UiTheme.ControlRounding);
        }

        var midY = MathF.Floor(at.Y + h * 0.5f);
        UiTheme.DrawIcon(draw, icon, new Vector2(at.X + MathF.Round(8f * s), midY), open ? UiTheme.Highlight : UiTheme.Mix(UiTheme.TextMuted, UiTheme.Highlight, hov));
        var textX = at.X + MathF.Round(22f * s);
        var titleSz = ImGui.CalcTextSize(title);
        draw.AddText(UiTheme.Snap(new Vector2(textX, midY - titleSz.Y * 0.5f)), ImGui.GetColorU32(UiTheme.Text), title);

        if(!string.IsNullOrEmpty(badge)) {
            var bSz = ImGui.CalcTextSize(badge);
            var bPadX = MathF.Round(5f * s);
            var bH = MathF.Round(16f * s);
            var bW = MathF.Round(bSz.X + bPadX * 2f);
            var bMin = UiTheme.Snap(new Vector2(textX + titleSz.X + MathF.Round(6f * s), midY - bH * 0.5f));
            draw.AddRectFilled(bMin, bMin + new Vector2(bW, bH), ImGui.GetColorU32(UiTheme.AccentSoft), bH * 0.5f);
            draw.AddText(UiTheme.Snap(new Vector2(bMin.X + bPadX, bMin.Y + (bH - bSz.Y) * 0.5f)), ImGui.GetColorU32(UiTheme.Highlight), badge);
        }

        chevron += ((open ? 1f : 0f) - chevron) * (1f - MathF.Exp(-18f * UiTheme.DeltaTime));
        UiTheme.DrawChevron(draw, new Vector2(at.X + availW - MathF.Round(8f * s), midY), 8f * s, chevron, UiTheme.Mix(UiTheme.TextMuted, UiTheme.Text, hov));

        if(rightAction != null) {
            var btnSide = MathF.Round(20f * s);
            ImGui.SetCursorScreenPos(new Vector2(at.X + availW - chevW - btnSide - MathF.Round(2f * s), MathF.Floor(midY - btnSide * 0.5f)));
            rightAction();
        }

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(availW, h));
        return open;
    }

    internal static bool DrawPickOption(string id, FontAwesomeIcon icon, string title, string subtitle, float width, float s) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var lineH = ImGui.GetTextLineHeight();
        var h = MathF.Round(lineH * 2f + 12f * s);
        var size = new Vector2(MathF.Floor(width), h);
        var clicked = ImGui.InvisibleButton("##apick_" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##apickh_" + id), hovered, down);
        var draw = ImGui.GetWindowDrawList();
        if(hov > 0.01f || down) {
            var fill = down ? UiTheme.AccentSoft : UiTheme.WithAlpha(UiTheme.TileHover, UiTheme.TileHover.W * hov);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(fill), UiTheme.ControlRounding);
        }
        var iconCenter = new Vector2(at.X + MathF.Round(18f * s), MathF.Floor(at.Y + h * 0.5f));
        draw.AddCircleFilled(iconCenter, MathF.Round(12f * s), ImGui.GetColorU32(UiTheme.Mix(UiTheme.SurfaceBg, UiTheme.AccentSoft, hov)), 20);
        UiTheme.DrawIcon(draw, icon, iconCenter, UiTheme.Mix(UiTheme.Highlight, UiTheme.Accent, hov));
        var textX = at.X + MathF.Round(38f * s);
        var textW = MathF.Max(16f, size.X - MathF.Round(44f * s));
        UiTheme.Label(draw, new Vector2(textX, at.Y + MathF.Round(6f * s) + lineH * 0.5f), textW, title, UiTheme.Text);
        UiTheme.Label(draw, new Vector2(textX, at.Y + h - MathF.Round(6f * s) - lineH * 0.5f), textW, subtitle, UiTheme.TextMuted);
        return clicked;
    }

    /// <summary>Compute unified side (left=-1, right=+1) for all DPS attached drawers so they always align cleanly.</summary>
    internal static int DrawerSide(Vector2 windowAt) {
        var s = UiTheme.Scale;
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (MathF.Round(316f * s) + MathF.Round(30f * s) + 8f * s) < view.Pos.X;
        return right ? 1 : -1;
    }

    /// <summary>(The DPS window) frosted side ear tab + themed sliding actor drawer.</summary>
    internal void Draw(Vector2 windowAt, Vector2 windowSize, uint hostWindowId, bool noInputs, float alignBottom) {
        DrawExternalWindows();
        var dt = UiTheme.DeltaTime;
        actorDrawerShown = Math.Clamp(actorDrawerShown + (actorDrawerOpen ? dt : -dt) / 0.18f, 0f, 1f);

        var posing = Client.IsGPosing;
        var dark = UiHost.Dark;
        var s = UiTheme.Scale;
        var t = actorDrawerShown * actorDrawerShown * (3f - 2f * actorDrawerShown);

        var panelW = MathF.Round(316f * s);
        var visibleW = MathF.Round(panelW * t);
        var pad = MathF.Round(12f * s);
        var tabW = MathF.Round(30f * s);
        var view = ImGui.GetMainViewport();
        var side = DrawerSide(windowAt);
        var right = side > 0;

        var topOffset = MathF.Round(24f * s);
        var baseTop = MathF.Floor(windowAt.Y + topOffset + (posing ? 0f : MathF.Round(42f * s)));
        var top = alignBottom > 1f ? MathF.Max(baseTop, MathF.Floor(alignBottom + MathF.Round(10f * s))) : baseTop;
        var headerH = MathF.Round(30f * s);
        var minH = MathF.Round(136f * s);
        var screenMaxH = MathF.Max(minH, view.Pos.Y + view.Size.Y - top - MathF.Round(16f * s));
        var parentInsetH = windowAt.Y + windowSize.Y - MathF.Round(16f * s) - top;
        var maxH = MathF.Max(minH, MathF.Min(parentInsetH >= minH ? parentInsetH : MathF.Max(windowSize.Y - topOffset, MathF.Round(420f * s)), screenMaxH));
        var desiredH = actorDrawerContentH > 1f ? MathF.Ceiling(pad + headerH + MathF.Round(8f * s) + actorDrawerContentH + pad) : MathF.Round(240f * s);
        var panelH = Math.Clamp(desiredH, minH, maxH);

        const ImGuiWindowFlags baseFlags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav |
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking;
        var drawerFlags = noInputs ? baseFlags | ImGuiWindowFlags.NoInputs : baseFlags;

        using var theme = UiTheme.PushWindow(dark);
        var panelOn = t > 0.01f;
        var shown = false;
        var edgeX = right ? windowAt.X + windowSize.X : windowAt.X;
        uint drawerWindowId = 0;

        if(panelOn) {
            var panelX = right ? edgeX : edgeX - visibleW;
            UiTheme.PinToMainViewport();
            ImGui.SetNextWindowPos(UiTheme.Snap(new Vector2(panelX, top)), ImGuiCond.Always);
            ImGui.SetNextWindowSize(new Vector2(MathF.Max(visibleW, 1f), panelH), ImGuiCond.Always);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
            shown = ImGui.Begin("##dpsactordrawer", drawerFlags);
            ImGui.PopStyleVar(3);

            if(shown) {
                drawerWindowId = ImGuiP.GetCurrentWindow().ID;
                var ctx = ImGui.GetCurrentContext();
                if(!noInputs && !ctx.HoveredWindow.IsNull && UiSideTabs.RootIdOf(ctx.HoveredWindow) == drawerWindowId &&
                   (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) || ImGui.IsMouseClicked(ImGuiMouseButton.Middle))) {
                    UiSideTabs.BringToFrontById(hostWindowId);
                }
                DrawerKeepAboveId(hostWindowId);
                var draw = ImGui.GetWindowDrawList();
                var at = ImGui.GetWindowPos();
                var rounding = MathF.Round(10f * s);
                var parentR = MathF.Round(10f * s);
                var shoulderMax = MathF.Round(10f * s);
                var shoulderTop = Math.Clamp(at.Y - (windowAt.Y + parentR), 0f, shoulderMax);
                var shoulderBot = Math.Clamp((windowAt.Y + windowSize.Y - parentR) - (at.Y + panelH), 0f, shoulderMax);

                draw.PushClipRectFullScreen();
                DrawDrawerShell(draw, edgeX, at.Y, at.Y + panelH, visibleW, side, shoulderTop, shoulderBot, rounding, 1f, t);
                draw.PopClipRect();

                var contentAlpha = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
                var slideX = right ? pad - panelW * (1f - t) : pad;
                var innerW = MathF.Floor(panelW - pad * 2f);
                ImGui.PushStyleVar(ImGuiStyleVar.Alpha, contentAlpha);
                if(noInputs) { ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f); ImGui.BeginDisabled(); }
                try {
                    // ---- Header bar ----
                    var headY = MathF.Floor(pad);
                    var headMid = MathF.Floor(at.Y + headY + headerH * 0.5f);
                    var btnSide = MathF.Round(24f * s);
                    UiTheme.DrawIcon(draw, FontAwesomeIcon.Users, new Vector2(at.X + slideX + MathF.Round(8f * s), headMid), UiTheme.Highlight);
                    var titleX = at.X + slideX + MathF.Round(22f * s);
                    const string titleText = "演员";
                    var titleSz = ImGui.CalcTextSize(titleText);
                    draw.AddText(UiTheme.Snap(new Vector2(titleX, headMid - titleSz.Y * 0.5f)), ImGui.GetColorU32(UiTheme.Text), titleText);

                    var pillX = titleX + titleSz.X + MathF.Round(7f * s);
                    var countText = $"{ownActors.All.Count}/{Actors.ActorsMost}";
                    var countBg = ownActors.All.Count > 0 ? UiTheme.AccentSoft : UiTheme.SurfaceBg;
                    var countInk = ownActors.All.Count > 0 ? UiTheme.Highlight : UiTheme.TextMuted;
                    var countH = MathF.Round(18f * s);
                    DrawBadgePill(draw, new Vector2(pillX, headMid - countH * 0.5f), countText, countBg, UiTheme.BorderSubtle, countInk, s);
                    UiTheme.Hint("在你身旁召唤额外角色（仅你自己可见）。\n你可以抓取、牵手、拴绳或抱起他们，他们也会跟着你走。");

                    if(ownActors.ControlOn) {
                        var ctrlX = ImGui.GetItemRectMax().X + MathF.Round(5f * s);
                        DrawBadgePill(draw, new Vector2(ctrlX, headMid - countH * 0.5f), "控制中", UiTheme.DangerSoft, UiTheme.WithAlpha(UiTheme.Danger, 0.55f), UiTheme.Danger, s);
                        UiTheme.Hint("当前正在控制选中的演员：鼠标抓取、拍打、亲吻与高潮心形均归该演员。");
                    }

                    ImGui.SetCursorPos(new Vector2(slideX + innerW - btnSide, headY + MathF.Floor((headerH - btnSide) * 0.5f)));
                    if(UiTheme.ToolButton("actor_collapse", right ? FontAwesomeIcon.ChevronLeft : FontAwesomeIcon.ChevronRight, "收起演员面板", btnSide))
                        actorDrawerOpen = false;

                    var ruleY = MathF.Floor(at.Y + pad + headerH + MathF.Round(2f * s));
                    draw.AddLine(new Vector2(at.X + slideX, ruleY), new Vector2(at.X + slideX + innerW, ruleY), ImGui.GetColorU32(UiTheme.Separator), 1f);

                    // ---- Scrollable content body ----
                    var bodyTop = pad + headerH + MathF.Round(8f * s);
                    var bodyH = MathF.Max(24f, panelH - bodyTop - pad);
                    ImGui.SetCursorPos(new Vector2(slideX, bodyTop));
                    if(UiTheme.BeginScrollArea("##actor_drawer_scroll", new Vector2(innerW, bodyH), out var scrollW, shadowPad: MathF.Round(6f * s))) {
                        var me = Objects.LocalPlayer?.Address ?? 0;
                        var picked = ownActors.Picked();
                        var said = picked?.Note is { Length: > 0 } note ? note : ownActors.Said;
                        var yStart = ImGui.GetCursorPosY();

                        // Spawn actor primary button + themed popup (with full Actor Presets support!)
                        ImGui.BeginDisabled(ownActors.Full);
                        if(UiTheme.SoftButton("actor_spawn", ownActors.Full ? $"已达上限（{Actors.ActorsMost}）" : "生成演员",
                            FontAwesomeIcon.UserPlus, scrollW, MathF.Round(28f * s), primary: true)) {
                            presetsWindow.ReadOfOthers();
                            UiTheme.OpenPopup("##actorpick");
                        }
                        ImGui.EndDisabled();
                        UiTheme.Hint(ownActors.Full ? $"最多只能同时生成 {Actors.ActorsMost} 个本地演员。" : "生成你的克隆体、从 MCDF 文件载入，或使用演员预设。");

                        if(UiTheme.BeginPopup("##actorpick", MathF.Round(240f * s))) {
                            var popW = UiTheme.InnerAvailWidth;
                            if(DrawPickOption("clone", FontAwesomeIcon.Clone, "你的克隆体", "复制你当前的外观、体型与装扮", popW, s)) {
                                ownActors.SpawnActorClone();
                                UiTheme.CloseCurrentPopup();
                            }
                            ImGui.Spacing();
                            if(DrawPickOption("mcdf", FontAwesomeIcon.FileImport, "从 MCDF 文件载入…", "读取角色同步文件与 Mod 外观", popW, s)) {
                                actorFiles.OpenFileDialog("选择 MCDF 文件", "MCDF{.mcdf}", (ok, path) => { if(ok && !string.IsNullOrEmpty(path)) ownActors.SpawnActorFromFile(path); });
                                UiTheme.CloseCurrentPopup();
                            }
                            presetsWindow.DrawThemedMenu(popW, s);
                            UiTheme.EndPopup();
                        }

                        ImGui.Spacing();

                        // ---- Actor list card ----
                        nint gone = 0;
                        using(UiTheme.Card("actor_list", dark, padding: 10f)) {
                            var cardW = UiTheme.InnerAvailWidth;
                            var rowH = MathF.Round(30f * s);
                            var delSide = MathF.Round(22f * s);
                            var rowGap = MathF.Round(4f * s);
                            var listDraw = ImGui.GetWindowDrawList();
                            var anyRow = false;

                            void DrawActorRow(nint address, string label, bool isSelected, bool isClone, string tip) {
                                if(anyRow) ImGui.Dummy(new Vector2(0f, rowGap));
                                anyRow = true;
                                var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var hitW = MathF.Max(20f, cardW - delSide - MathF.Round(8f * s));
                                ImGui.SetCursorScreenPos(rowAt);
                                var clicked = ImGui.InvisibleButton($"##actorrow_{address}", new Vector2(hitW, rowH));
                                var hovered = ImGui.IsItemHovered();
                                var down = ImGui.IsItemActive();
                                var hov = UiTheme.HoverLevel(ImGui.GetID($"##actorrowh_{address}"), hovered, down);
                                UiTheme.Hint(tip);

                                var fill = isSelected ? UiTheme.Mix(UiTheme.AccentSoft, UiTheme.TileHover, hov * 0.35f)
                                    : down ? UiTheme.AccentSoft : UiTheme.Mix(UiTheme.TileBg, UiTheme.TileHover, hov);
                                var border = isSelected ? UiTheme.BorderActive : UiTheme.Mix(UiTheme.BorderSubtle, UiTheme.BorderActive, hov);
                                UiTheme.DrawBevelBox(listDraw, rowAt, rowAt + new Vector2(cardW, rowH), fill, border, UiTheme.ControlRounding, pressed: down, shadow: false, hovered: hovered);

                                if(isSelected) {
                                    var barMin = rowAt + new Vector2(MathF.Round(3f * s), MathF.Round(6f * s));
                                    var barMax = new Vector2(barMin.X + MathF.Round(3f * s), rowAt.Y + rowH - MathF.Round(6f * s));
                                    listDraw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(UiTheme.Accent), MathF.Round(1.5f * s));
                                }

                                var midY = MathF.Floor(rowAt.Y + rowH * 0.5f);
                                var iconX = rowAt.X + MathF.Round(isSelected ? 17f * s : 14f * s);
                                var iconColor = isSelected ? UiTheme.Highlight : UiTheme.Mix(UiTheme.TextMuted, UiTheme.Highlight, hov);
                                UiTheme.DrawIcon(listDraw, isClone ? FontAwesomeIcon.Clone : FontAwesomeIcon.User, new Vector2(iconX, midY), iconColor);

                                var textX = iconX + MathF.Round(13f * s);
                                var textW = MathF.Max(16f, cardW - (textX - rowAt.X) - delSide - MathF.Round(10f * s));
                                UiTheme.Label(listDraw, new Vector2(textX, midY), textW, label, isSelected ? UiTheme.Highlight : UiTheme.Text);

                                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + cardW - delSide - MathF.Round(4f * s), MathF.Floor(midY - delSide * 0.5f)));
                                if(UiTheme.ToolButton($"actorgone_{address}", FontAwesomeIcon.Times, "移除该演员", delSide, danger: true))
                                    gone = address;

                                ImGui.SetCursorScreenPos(rowAt);
                                ImGui.Dummy(new Vector2(cardW, rowH));

                                if(!clicked) return;
                                if(posing) ownActors.ClickInGpose(address, isSelected);
                                else ownActors.Click(address, isSelected);
                            }

                            if(posing) {
                                foreach(var (address, name) in dpsActors.DpsPoseActors()) {
                                    if(ownActors.OfMine(address) is not { } ours) continue;
                                    var chosen = picked == ours;
                                    var tip = chosen ? "当前以该演员的身份进行抓取、亲吻、摆姿与设置。\n点击：切回你自己。" : "点击：扮演该演员进行摆姿。";
                                    DrawActorRow(address, name, chosen, ours.Look is null or { FromYou: true }, tip);
                                }
                            } else {
                                foreach(var a in ownActors.All.ToArray()) {
                                    var isPicked = picked == a;
                                    var label = a.Look is { Stage: 1, FromYou: false } ? $"{a.Label}（加载中…）" : a.Label;
                                    var tip = isPicked ? "点击：取消选中演员。"
                                        : a.GameTargets || !a.Drawn ? "点击：选中并设为游戏目标——下方显示其设置。"
                                        : $"点击：选中演员——下方显示其设置。\n游戏无法将其设为目标（{a.GameSays}）。";
                                    DrawActorRow(a.Address, label, isPicked, a.Look is null or { FromYou: true }, tip);
                                }
                            }

                            if(!anyRow) {
                                const string emptyText = "还没有本地演员，点击上方按钮生成";
                                var emptySz = ImGui.CalcTextSize(emptyText);
                                var emptyAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var emptyH = MathF.Round(emptySz.Y + 10f * s);
                                listDraw.AddText(UiTheme.Snap(new Vector2(emptyAt.X + MathF.Max(0f, (cardW - emptySz.X) * 0.5f), emptyAt.Y + (emptyH - emptySz.Y) * 0.5f)),
                                    ImGui.GetColorU32(UiTheme.TextMuted), emptyText);
                                ImGui.Dummy(new Vector2(cardW, emptyH));
                            }

                            if(said.Length > 0) {
                                ImGui.Spacing();
                                var noteAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var notePad = MathF.Round(8f * s);
                                var noteW = MathF.Max(20f, cardW - notePad * 2f);
                                var noteSz = ImGui.CalcTextSize(said, false, noteW);
                                var noteH = MathF.Ceiling(noteSz.Y + notePad * 1.5f);
                                listDraw.AddRectFilled(noteAt, noteAt + new Vector2(cardW, noteH), ImGui.GetColorU32(UiTheme.SurfaceBg), UiTheme.ControlRounding);
                                ImGui.SetCursorScreenPos(noteAt + new Vector2(notePad, notePad * 0.75f));
                                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + noteW);
                                ImGui.TextColored(UiTheme.TextMuted, said);
                                ImGui.PopTextWrapPos();
                                ImGui.SetCursorScreenPos(noteAt);
                                ImGui.Dummy(new Vector2(cardW, noteH));
                            }
                        }
                        if(gone != 0) ownActors.Remove(gone);

                        var hasPicked = picked != null && ownActors.All.Contains(picked);
                        if(hasPicked && picked != null) {
                            ImGui.Spacing();

                            // ---- Selected actor actions card ----
                            using(UiTheme.Card("actor_ctrl", dark, padding: 10f)) {
                                var cardW = UiTheme.InnerAvailWidth;
                                var btnGap = MathF.Round(6f * s);
                                var halfW = MathF.Floor((cardW - btnGap) * 0.5f);
                                var btnH = MathF.Round(26f * s);

                                var copying = picked.Anim != 0;
                                if(UiTheme.SoftButton("actor_anim", copying ? "释放动画" : "设置动画",
                                    copying ? FontAwesomeIcon.Undo : FontAwesomeIcon.Film, halfW, btnH, primary: copying)) {
                                    ownActors.SetAnimation(picked, !copying);
                                }
                                UiTheme.Hint(copying ? "恢复原本的动画。" : "让演员锁定在你当前的动画上并保持。");

                                ImGui.SameLine(0f, btnGap);
                                var looking = picked.TargetsYou;
                                if(UiTheme.SoftButton("actor_look", looking ? "取消注视" : "注视你",
                                    looking ? FontAwesomeIcon.EyeSlash : FontAwesomeIcon.Eye, cardW - halfW - btnGap, btnH, primary: looking)) {
                                    ownActors.TargetYou(picked, !looking);
                                }
                                UiTheme.Hint(looking ? "停止注视你。" : "头部与视线跟随你移动。");

                                if(picked.Look is { FromYou: true }) {
                                    ImGui.Spacing();
                                    ImGui.BeginDisabled(picked.Look.Stage != 3);
                                    if(UiTheme.SoftButton("actor_renew", "更新外观", FontAwesomeIcon.SyncAlt, cardW, btnH))
                                        ownActors.RenewLook(picked);
                                    ImGui.EndDisabled();
                                    UiTheme.Hint("将你当前的外观重新应用到该克隆体上。\n否则它会保持召唤时的外观。");
                                }

                                if(!posing) {
                                    ImGui.Spacing();
                                    var theirHands = picked.HandsOn;
                                    if(UiTheme.SwitchRow("控制演员##actor", ref theirHands, "接管抓取、拍打、亲吻与高潮心形")) {
                                        ownActors.SetControls(picked, theirHands, handModes.Locked);
                                    }
                                    UiTheme.Hint("选中期间，鼠标抓取、拍打、亲吻与高潮心形操作\n（射精、定向射精、清理、排出）将改为控制该演员而非你自己。\n你自己的手保持不变，仅本机画面可见。");
                                }
                            }

                            ImGui.Spacing();

                            // ---- Actor offset collapsible card ----
                            using(UiTheme.Card("actor_offset", dark, padding: 10f)) {
                                var ledNow = ownActors.Led(picked.Address);
                                var hasOffset = picked.Offset != Vector3.Zero || MathF.Abs(picked.Turn) > 0.01f || crouching.LevelOf(picked) > 0.001f;
                                DrawActorFoldHeader("offset", "演员偏移", FontAwesomeIcon.ArrowsAlt, ref actorOffsetOpen, ref actorOffsetChevron, s,
                                    tip: "在原地微调所选演员的位置、朝向与下蹲高度。\n牵手、拴绳或抱起时会自动重置。",
                                    rightAction: hasOffset && !ledNow ? () => {
                                        if(UiTheme.ToolButton("actor_offset_reset", FontAwesomeIcon.Undo, "重置位置、朝向与下蹲", MathF.Round(20f * s))) {
                                            ownActors.SetOffset(picked, Vector3.Zero, 0f);
                                            crouching.Set(picked.Address, 0f);
                                        }
                                    } : null);

                                UiTheme.Collapsible("actor_offset_body", actorOffsetOpen, () => {
                                    ImGui.Spacing();
                                    var cardW = UiTheme.InnerAvailWidth;
                                    var labelW = MathF.Round(56f * s);
                                    var ctrlW = MathF.Max(60f * s, cardW - labelW);
                                    ImGui.BeginDisabled(ledNow);
                                    var by = picked.Offset;
                                    var turn = picked.Turn;
                                    void OffsetRow(string label, string id, ref float value, float speed, string format) {
                                        var rowX = ImGui.GetCursorPosX();
                                        ImGui.AlignTextToFramePadding();
                                        ImGui.TextColored(UiTheme.TextSoft, label);
                                        ImGui.SameLine(rowX + labelW);
                                        ImGui.SetNextItemWidth(ctrlW);
                                        ImGui.DragFloat($"##{id}", ref value, speed, 0f, 0f, format);
                                        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) value = 0f;
                                        UiTheme.Hint("拖动微调，右键恢复为 0。");
                                    }
                                    OffsetRow("下 / 上", "actory", ref by.Y, 0.1f, "%.1f 厘米");
                                    OffsetRow("后 / 前", "actorz", ref by.Z, 0.1f, "%.1f 厘米");
                                    OffsetRow("左 / 右", "actorx", ref by.X, 0.1f, "%.1f 厘米");
                                    OffsetRow("朝向", "actorturn", ref turn, 0.2f, "%.1f°");

                                    var down = crouching.LevelOf(picked) / Crouching.Most * 100f;
                                    var crouchX = ImGui.GetCursorPosX();
                                    ImGui.AlignTextToFramePadding();
                                    ImGui.TextColored(UiTheme.TextSoft, "下蹲");
                                    ImGui.SameLine(crouchX + labelW);
                                    ImGui.SetNextItemWidth(ctrlW);
                                    var crouchMoved = ImGui.SliderFloat("##actorcrouch", ref down, 0f, 100f, "%.0f%%");
                                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { down = 0f; crouchMoved = true; }
                                    UiTheme.Hint("右键：恢复站立。");

                                    if(!ledNow) {
                                        if(crouchMoved) crouching.Set(picked.Address, Math.Clamp(down, 0f, 100f) / 100f * Crouching.Most);
                                        ownActors.SetOffset(picked, by, turn);
                                    }
                                    ImGui.EndDisabled();
                                    if(ledNow) {
                                        ImGui.Spacing();
                                        ImGui.TextColored(UiTheme.TextMuted, "当前正在同行/抱起/牵引，偏移已暂停。");
                                    }
                                });
                            }

                            // ---- DPS Scene collapsible card (non-GPose) ----
                            if(!posing) {
                                ImGui.Spacing();
                                using(UiTheme.Card("actor_scene", dark, padding: 10f)) {
                                    DrawActorFoldHeader("scene", "DPS 场景", FontAwesomeIcon.Heart, ref actorSceneOpen, ref actorSceneChevron, s,
                                        badge: posedDps.All.Count > 0 ? posedDps.All.Count.ToString() : null,
                                        tip: "为你和你的演员分配攻方、受方与部位。");

                                    UiTheme.Collapsible("actor_scene_body", actorSceneOpen, () => {
                                        ImGui.Spacing();
                                        var cardW = UiTheme.InnerAvailWidth;
                                        var labelW = MathF.Round(42f * s);
                                        var comboW = MathF.Max(60f * s, cardW - labelW);
                                        var cast = new List<(nint Address, string Name)>();
                                        if(me != 0) cast.Add((me, "你"));
                                        foreach(var a in ownActors.All) cast.Add((a.Address, a.Label));
                                        var castNames = cast.Select(c => c.Name).ToArray();
                                        string CastName(nint who) { foreach(var (address, name) in cast) if(address == who) return name; return "..."; }
                                        string ShownName(nint who) => CastName(who) is var known && known != "..." ? known : gposeActorName(who);
                                        if(CastName(sceneGiver) == "...") sceneGiver = me;
                                        if(CastName(sceneReceiver) == "...") sceneReceiver = cast.FirstOrDefault(c => c.Address != sceneGiver).Address;

                                        void PickCast(string label, string id, ref nint who) {
                                            var current = who;
                                            var idx = cast.FindIndex(c => c.Address == current);
                                            if(idx < 0 && cast.Count > 0) idx = 0;
                                            var rowX = ImGui.GetCursorPosX();
                                            ImGui.AlignTextToFramePadding();
                                            ImGui.TextColored(UiTheme.TextSoft, label);
                                            ImGui.SameLine(rowX + labelW);
                                            if(UiTheme.Combo($"##actorscene_{id}", ref idx, castNames, comboW) && idx >= 0 && idx < cast.Count)
                                                who = cast[idx].Address;
                                        }
                                        PickCast("攻方", "giver", ref sceneGiver);
                                        PickCast("受方", "receiver", ref sceneReceiver);

                                        var spotNames = SceneSpots.Select(i => DpsNames[i]).ToArray();
                                        var spotIdx = Array.IndexOf(SceneSpots, sceneSpot);
                                        if(spotIdx < 0) spotIdx = 0;
                                        var spotRowX = ImGui.GetCursorPosX();
                                        ImGui.AlignTextToFramePadding();
                                        ImGui.TextColored(UiTheme.TextSoft, "部位");
                                        ImGui.SameLine(spotRowX + labelW);
                                        if(UiTheme.Combo("##actorscene_spot", ref spotIdx, spotNames, comboW) && spotIdx >= 0 && spotIdx < SceneSpots.Length)
                                            sceneSpot = SceneSpots[spotIdx];

                                        ImGui.Spacing();
                                        var btnGap = MathF.Round(6f * s);
                                        var addW = MathF.Floor((cardW - btnGap) * 0.5f);
                                        var btnH = MathF.Round(26f * s);
                                        var ok = sceneGiver != 0 && sceneReceiver != 0 && (sceneGiver != sceneReceiver || DpsLink.Hand(sceneSpot));
                                        ImGui.BeginDisabled(!ok);
                                        if(UiTheme.SoftButton("actorscene_add", "添加", FontAwesomeIcon.Plus, addW, btnH, primary: true))
                                            posedDps.AddFromPanel(sceneGiver, sceneReceiver, sceneSpot);
                                        ImGui.EndDisabled();
                                        UiTheme.Hint("将攻方与受方所选部位配对。\n选择手部时，由受方的手与攻方互动。");

                                        ImGui.SameLine(0f, btnGap);
                                        ImGui.BeginDisabled(posedDps.All.Count == 0);
                                        if(UiTheme.SoftButton("actorscene_clear", "全部清除", FontAwesomeIcon.TrashAlt, cardW - addW - btnGap, btnH, danger: true))
                                            posedDps.Clear();
                                        ImGui.EndDisabled();

                                        ImGui.Spacing();
                                        var auto = posedDps.AutoAlign;
                                        if(UiTheme.SwitchRow("自动对齐##actorscene", ref auto, "阴部/后庭互动自动对齐攻方"))
                                            posedDps.SetAutoAlign(auto);
                                        UiTheme.Hint("添加阴部或后庭互动时自动将攻方移动并转向合适位置\n（在集体动作外若你是攻方，则改为移动受方）。\n在集体动作中可用「对齐微调」进一步调整。");

                                        if(posedDps.All.Count > 0) {
                                            ImGui.Spacing();
                                            var remove = -1;
                                            var sceneDraw = ImGui.GetWindowDrawList();
                                            var itemH = MathF.Round(24f * s);
                                            var delSide = MathF.Round(20f * s);
                                            for(var i = 0; i < posedDps.All.Count; i++) {
                                                if(i > 0) ImGui.Dummy(new Vector2(0f, MathF.Round(3f * s)));
                                                var (giver, receiver, spot) = posedDps.All[i];
                                                var itemAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                                sceneDraw.AddRectFilled(itemAt, itemAt + new Vector2(cardW, itemH), ImGui.GetColorU32(UiTheme.SurfaceBg), UiTheme.ControlRounding);
                                                var lineText = $"{ShownName(giver)} → {ShownName(receiver)} · {DpsNames[Math.Clamp(spot, 0, DpsNames.Length - 1)]}";
                                                UiTheme.Label(sceneDraw, new Vector2(itemAt.X + MathF.Round(8f * s), itemAt.Y + itemH * 0.5f),
                                                    MathF.Max(16f, cardW - delSide - MathF.Round(16f * s)), lineText, UiTheme.TextSoft);
                                                ImGui.SetCursorScreenPos(new Vector2(itemAt.X + cardW - delSide - MathF.Round(2f * s), MathF.Floor(itemAt.Y + (itemH - delSide) * 0.5f)));
                                                if(UiTheme.ToolButton($"actorscenex_{i}", FontAwesomeIcon.Times, "移除该互动", delSide, danger: true))
                                                    remove = i;
                                                ImGui.SetCursorScreenPos(itemAt);
                                                ImGui.Dummy(new Vector2(cardW, itemH));
                                            }
                                            if(remove >= 0 && remove < posedDps.All.Count) posedDps.RemoveAt(remove);
                                        }
                                    });
                                }
                            }
                        }

                        var measured = ImGui.GetCursorPosY() - yStart + MathF.Round(8f * s);
                        if(measured > 1f) actorDrawerContentH = measured;
                    }
                    UiTheme.EndScrollArea();
                } finally {
                    if(noInputs) { ImGui.EndDisabled(); ImGui.PopStyleVar(); }
                    ImGui.PopStyleVar();
                }
            }
            ImGui.End();
        }

        Bottom = shown ? top + panelH : 0f;

        // ---- Frosted side ear tab (matches UiSideTabs) ----
        var earPad = MathF.Round(4f * s);
        var halfH = MathF.Round(16f * s);
        var anchorX = edgeX + side * visibleW;
        var anchorY = MathF.Floor(top + MathF.Round(22f * s));
        var boxMin = new Vector2(right ? anchorX : anchorX - tabW, anchorY - halfH);
        var boxMax = boxMin + new Vector2(tabW, halfH * 2f);
        var winMin = UiTheme.Snap(boxMin - new Vector2(right ? 0f : earPad, earPad));
        var winMax = new Vector2(MathF.Ceiling(boxMax.X + (right ? earPad : 0f)), MathF.Ceiling(boxMax.Y + earPad));

        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(winMin, ImGuiCond.Always);
        ImGui.SetNextWindowSize(winMax - winMin, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        var tabShown = ImGui.Begin("##dpsactortab", drawerFlags);
        ImGui.PopStyleVar(4);

        if(tabShown) {
            DrawerKeepAboveId(shown ? drawerWindowId : hostWindowId);
            var tabDraw = ImGui.GetWindowDrawList();
            bool hovered = false;
            if(!noInputs) {
                var hitId = ImGui.GetID("##actordrawertab");
                var hit = new ImRect(winMin, winMax);
                hovered = ImGuiP.ItemAdd(hit, hitId) && ImGuiP.ItemHoverable(hit, hitId);
                if(hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) actorDrawerOpen = !actorDrawerOpen;
            }
            var targetHeat = hovered ? 1f : 0f;
            actorTabHeat += (targetHeat - actorTabHeat) * (1f - MathF.Exp(-15.7f * dt));

            tabDraw.PushClipRectFullScreen();
            var anchor = new Vector2(anchorX, anchorY);
            UiSideTabs.DrawEarFace(tabDraw, anchor, side, actorTabHeat, 1f);
            var badgeCenter = anchor + new Vector2(side * 15.5f * s, 0f);
            var badgeR = 11.2f * s * (1f + 0.06f * actorTabHeat);
            UiSideTabs.DrawFrostedBadge(tabDraw, badgeCenter, badgeR, actorTabHeat, 1f);
            var iconColor = UiTheme.Mix(UiTheme.Highlight, UiTheme.OnAccent, actorTabHeat);
            UiSideTabs.DrawBadgeIcon(tabDraw, FontAwesomeIcon.User, badgeCenter, 13.5f, 1f, iconColor);

            if(ownActors.ControlOn) {
                var dotPos = badgeCenter + new Vector2(side * 7.2f * s, -7.2f * s);
                var dotR = MathF.Max(2.8f, 3.2f * s);
                tabDraw.AddCircleFilled(dotPos, dotR + 1f, ImGui.GetColorU32(UiTheme.WindowBg with { W = 1f }), 12);
                tabDraw.AddCircleFilled(dotPos, dotR, ImGui.GetColorU32(UiTheme.Danger), 12);
            } else if(ownActors.All.Count > 0 && !actorDrawerOpen) {
                var num = ownActors.All.Count.ToString();
                var dotPos = badgeCenter + new Vector2(side * 7.4f * s, 7.2f * s);
                var dotR = MathF.Max(5.2f, 5.8f * s);
                tabDraw.AddCircleFilled(dotPos, dotR + 1f, ImGui.GetColorU32(UiTheme.WindowBg with { W = 1f }), 16);
                tabDraw.AddCircleFilled(dotPos, dotR, ImGui.GetColorU32(UiTheme.Accent), 16);
                var fontPx = 9.5f * s;
                var font = ImGui.GetFont();
                var numSz = ImGui.CalcTextSize(num) * (fontPx / ImGui.GetFontSize());
                tabDraw.AddText(font, fontPx, UiTheme.Snap(dotPos - numSz * 0.5f), ImGui.GetColorU32(UiTheme.OnAccent), num, 0);
            }
            tabDraw.PopClipRect();

            if(hovered) {
                var tip = actorDrawerOpen
                    ? "收起演员面板"
                    : ownActors.All.Count > 0
                        ? $"演员（{ownActors.All.Count}/{Actors.ActorsMost}）· 点击展开管理克隆体、MCDF 与预设"
                        : "演员 · 召唤自己的克隆体、MCDF 角色或演员预设";
                UiTheme.CursorHint(tip);
            }
        }
        ImGui.End();
    }
}
