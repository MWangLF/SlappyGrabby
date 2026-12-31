using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>Shared frosted side-drawer shell, badge pill, and picker row helpers used by DPS attached drawers and spawn popups.</summary>
internal static class UiDrawerShell {
    internal static void DrawerKeepAboveId(uint targetWindowId) =>
        UiSideTabs.BringJustAbove(ImGuiP.GetCurrentWindow(), targetWindowId);

    /// <summary>Compute unified side (left=-1, right=+1) for all DPS attached drawers so they always align cleanly.</summary>
    internal static int DrawerSide(Vector2 windowAt) {
        var s = UiTheme.Scale;
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (MathF.Round(340f * s) + MathF.Round(30f * s) + 8f * s) < view.Pos.X;
        return right ? 1 : -1;
    }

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
}
