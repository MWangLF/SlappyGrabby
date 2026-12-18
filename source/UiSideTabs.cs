using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class UiTheme {
    internal static Vector4 SideTabTint => Pair(0xFFEDF3, 0x383152);
    internal static Vector4 SideTabHot => Pair(0xFFD6E2, 0x514378);
    internal static Vector4 SideTabRim => Pair(0xE4CDD7, 0x5B5377);
    internal static Vector4 SideBadgeFrostTop => Pair(0xFFFFFF, 0x4A426E, 215, 195);
    internal static Vector4 SideBadgeFrostBottom => Pair(0xF3D7E2, 0x2E2849, 165, 165);
    internal static Vector4 SideBadgeHotTop => Pair(0xE36285, 0x967EF8, 245, 248);
    internal static Vector4 SideBadgeHotBottom => Pair(0xC73F65, 0x7158DF, 245, 248);
    internal static Vector4 SideBadgeRim => Pair(0xE5C6D4, 0x7A6FA6, 210, 155);
    internal static Vector4 SideBadgeRimHot => Pair(0xF48CA8, 0xC7B6FE, 245, 240);
    internal static Vector4 SideBadgeSheen => Pair(0xFFFDFD, 0xE9E2FF, 175, 64);
    internal static Vector4 SideBadgeGrainLight => Pair(0xFFF8FA, 0xDDD5FE, 110, 34);
    internal static Vector4 SideBadgeGrainDark => Pair(0xB88A9E, 0x161224, 36, 42);
}

internal sealed class UiSideTabs {
    // Coordinates are logical pixels relative to the top of the main window.
    private const float Width = 30, HalfHeight = 16, Gap = 48, Margin = 38;
    private const float First = 79, Pitch = 53;
    private readonly record struct Slot(int Page, int Side, float Y);
    private sealed class Tab(string id, string label, FontAwesomeIcon icon) {
        public readonly string Id = id, Window = "##GrabbySlappy.side." + id;
        public string Label = label;
        public FontAwesomeIcon Icon = icon;
        public Slot Place = new(-1, 1, 0);
        public bool Hidden;
        public float Heat, HoverTime;
    }

    private readonly List<Tab> tabs = new();
    private readonly Dictionary<string, Slot> remembered = new();
    private readonly List<Tab> column = new();
    private int page, lastFrame;
    private float bottom;
    private bool dirty;
    private Drag? drag;

    private Tab? Find(string id) {
        foreach(var tab in tabs) if(tab.Id == id) return tab;
        return null;
    }

    public bool Contains(string id) => Find(id) != null;

    public void Add(string id, string label, FontAwesomeIcon icon) {
        if(Find(id) is { } existing) {
            existing.Label = label;
            existing.Icon = icon;
            return;
        }
        CancelDrag();
        tabs.Add(new(id, label, icon));
        dirty = true;
    }

    public void Remove(string id) {
        if(Find(id) is not { } tab) return;
        CancelDrag();
        if(tab.Place.Page >= 0) remembered[id] = tab.Place;
        tabs.Remove(tab);
        dirty = true;
    }

    public void Clear() {
        CancelDrag();
        tabs.Clear();
        remembered.Clear();
        column.Clear();
        page = 0;
    }

    private void Collect(int p, int side, Tab skip) {
        column.Clear();
        foreach(var t in tabs)
            if(t != skip && t.Place.Page == p && t.Place.Side == side) column.Add(t);
        column.Sort(static (a, b) => a.Place.Y.CompareTo(b.Place.Y));
    }

    // Nearest free interval. Equal distances favour the upper one, as in the preview.
    private float? Free(float y) {
        float low = Margin, best = 0, distance = float.PositiveInfinity;
        for(int i = 0; i <= column.Count; i++) {
            float high = i < column.Count ? MathF.Min(bottom, column[i].Place.Y - Gap) : bottom;
            if(low <= high) {
                var candidate = Math.Clamp(y, low, high);
                var delta = MathF.Abs(y - candidate);
                if(delta < distance) { best = candidate; distance = delta; }
            }
            if(i < column.Count) low = column[i].Place.Y + Gap;
        }
        return float.IsFinite(distance) ? best : null;
    }

    private void Layout(RectF home) {
        float limit = MathF.Max(Margin, home.Size.Y / UiTheme.Scale - Margin);
        if(!dirty && MathF.Abs(bottom - limit) < 0.001f) return;
        CancelDrag();
        bottom = limit;
        dirty = false;
        foreach(var t in tabs) {
            if(t.Place.Page >= 0 && t.Place.Y <= bottom) continue;
            bool returning = t.Place.Page < 0;
            var preferred = returning ? remembered.GetValueOrDefault(t.Id, new Slot(0, 1, float.NaN)) : t.Place;
            // Try both sides before making another page. Preserve established positions.
            for(int p = preferred.Page; ; p++) {
                if(TryPlace(preferred.Side) || TryPlace(-preferred.Side)) break;
                bool TryPlace(int side) {
                    Collect(p, side, t);
                    float y = preferred.Y;
                    if(float.IsNaN(y)) {
                        y = First;
                        foreach(var other in column) if(MathF.Abs(other.Place.Y - y) < Gap) y += Pitch;
                    }
                    if(Free(y) is not { } pos) return false;
                    t.Place = new(p, side, pos);
                    return true;
                }
            }
            if(returning) page = t.Place.Page;
        }
        if(tabs.Count == 0) page = 0;
        else if(!tabs.Exists(t => t.Place.Page == page)) page = tabs[0].Place.Page;
    }

    private static float Edge(RectF home, int side) => side > 0 ? home.Max.X : home.Min.X;
    private static RectF Box(RectF home, Slot slot) {
        var s = UiTheme.Scale;
        var min = new Vector2(Edge(home, slot.Side) - (slot.Side < 0 ? Width * s : 0), home.Min.Y + (slot.Y - HalfHeight) * s);
        return new(min, min + new Vector2(Width, HalfHeight * 2) * s);
    }

    public Vector2? VisibleCenter(string id, RectF home) {
        var tab = Find(id);
        return tab != null && !tab.Hidden && tab.Place.Page == page ? Box(home, tab.Place).Center : null;
    }

    public RectF Target(string id, RectF home) {
        Layout(home);
        return Box(home, Find(id)?.Place ?? remembered.GetValueOrDefault(id, new Slot(0, 1, First)));
    }

    // The neighbours stay in their original order. The insertion index is the
    // number above the dragged tab. Crossing back restores the exact old centre.
    private sealed class Rail {
        private readonly Tab[] items;
        private readonly float[] initial;
        private readonly int start;
        private int index;

        public Rail(List<Tab> sorted, float entry) {
            items = sorted.ToArray();
            initial = Array.ConvertAll(items, static t => t.Place.Y);
            while(index < items.Length && initial[index] < entry) index++;
            start = index;
        }

        private void Move(int i, float dy) => items[i].Place = items[i].Place with { Y = initial[i] + dy };
        public void Undo() {
            while(index > start) Move(--index, 0);
            while(index < start) Move(index++, 0);
        }
        public float Step(float y, float limit) {
            while(index < items.Length && !items[index].Hidden && y > items[index].Place.Y + 0.0001f) {
                Move(index, index < start ? 0 : -Gap);
                index++;
            }
            while(index > 0 && !items[index - 1].Hidden && y < items[index - 1].Place.Y - 0.0001f) {
                index--;
                Move(index, index >= start ? 0 : Gap);
            }
            float lo = index == 0 ? Margin : items[index - 1].Place.Y + Gap;
            float hi = index == items.Length ? limit : items[index].Place.Y - Gap;
            return Math.Clamp(y, lo, MathF.Max(lo, hi));
        }
    }

    private sealed class Drag(Tab tab, Vector2 mouse, uint input, Rail origin) {
        public readonly Tab Tab = tab;
        public readonly Slot Start = tab.Place;
        public readonly Vector2 Mouse = mouse;
        public readonly uint Input = input;
        public readonly Rail Origin = origin;
        public Rail? Across;
        public bool Moved;
        public Vector2 Ghost;
        public float Age;
    }

    public void CancelDrag() {
        if(drag is not { } d) return;
        d.Across?.Undo();
        d.Origin.Undo();
        d.Tab.Place = d.Start;
        drag = null;
        var ctx = ImGui.GetCurrentContext();
        if(!ctx.IsNull && ctx.ActiveId == d.Input) ImGuiP.ClearActiveID();
    }

    private void Preview(Drag d, RectF home, Vector2 mouse) {
        float s = UiTheme.Scale;
        var delta = (mouse - d.Mouse) / s;
        if(!d.Moved && delta.LengthSquared() < 16) return;
        d.Moved = true;
        float y = d.Start.Y + delta.Y;
        d.Ghost = new(mouse.X, home.Min.Y + y * s);
        bool Near(int side, float radius) => y >= 0 && y * s <= home.Size.Y &&
            MathF.Abs((mouse.X - Edge(home, side)) / s - side * Width / 2) <= radius;
        int side = d.Start.Side;
        if(Near(side, 66)) {
            d.Across?.Undo();
            d.Across = null;
            d.Tab.Place = d.Start with { Y = d.Origin.Step(y, bottom) };
            return;
        }
        d.Origin.Undo();
        d.Tab.Place = d.Start;
        if(!Near(-side, d.Across == null ? 35 : 66)) {
            d.Across?.Undo();
            d.Across = null;
            return;
        }
        if(d.Across == null) {
            Collect(page, -side, d.Tab);
            if(Free(y) is not { } pos || MathF.Abs(pos - y) > Gap) return;
            d.Across = new(column, pos);
        }
        d.Tab.Place = new(page, -side, d.Across.Step(y, bottom));
    }

    private string? UpdateDrag(RectF home, Vector2 mouse) {
        if(drag is not { } d) return null;
        var ctx = ImGui.GetCurrentContext();
        bool cancel = ctx.ActiveId != d.Input || !ImGui.IsMousePosValid() || ImGui.GetIO().AppFocusLost ||
                      ImGui.IsKeyPressed(ImGuiKey.Escape, false) || d.Tab.Hidden;
        if(!cancel) {
            Preview(d, home, mouse);
            if(ImGui.IsMouseDown(ImGuiMouseButton.Left)) return null;
            cancel = !ImGui.IsMouseReleased(ImGuiMouseButton.Left);
        }
        if(cancel) { CancelDrag(); return null; }
        ImGuiP.ClearActiveID();
        drag = null;
        return d.Moved ? null : d.Tab.Id;
    }

    private const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoDocking;

    public string? Draw(RectF home, bool dark, Func<string, bool> hidden, bool noInputs = false, float alpha = 1f, RectF? zTarget = null) {
        if(tabs.Count == 0 || alpha <= 0.005f) return null;
        Layout(home);
        int frame = ImGui.GetFrameCount();
        if(noInputs || frame != lastFrame + 1) CancelDrag();
        lastFrame = frame;
        int maxPage = 0;
        foreach(var t in tabs) {
            bool hide = hidden(t.Id);
            if(t.Hidden != hide) CancelDrag();
            t.Hidden = hide;
            maxPage = Math.Max(maxPage, t.Place.Page);
            if(hide || t.Place.Page != page || noInputs) t.Heat = t.HoverTime = 0;
        }
        var mouse = ImGui.GetMousePos();
        var restore = noInputs ? null : UpdateDrag(home, mouse);
        using var theme = UiTheme.PushWindow(dark);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        try {
            Tab? hovered = null;
            var target = zTarget ?? home;
            foreach(var t in tabs) {
                if(t.Place.Page != page || t.Hidden) continue;
                if(DrawTab(t, home, target, mouse, noInputs, alpha)) hovered = t;
            }
            if(!noInputs) {
                if(drag is { Moved: true } d) {
                    d.Age += UiTheme.DeltaTime;
                    DrawCaption(home, d.Tab, d.Ghost, d.Age, null);
                } else if(drag == null && hovered != null) {
                    float wheel = ImGui.GetIO().MouseWheel;
                    if(maxPage > 0 && wheel != 0) {
                        do page = (page + (wheel < 0 ? 1 : maxPage)) % (maxPage + 1);
                        while(!tabs.Exists(t => t.Place.Page == page && !t.Hidden));
                    } else if(hovered.HoverTime > 0.22f) {
                        string text = maxPage == 0 ? hovered.Label : $"{hovered.Label}  ·  {page + 1}/{maxPage + 1} 滚轮翻页";
                        DrawCaption(home, hovered, Box(home, hovered.Place).Center, hovered.HoverTime - 0.22f, text);
                    }
                }
            }
        } finally { ImGui.PopStyleVar(4); }
        return restore;
    }

    private static ImGuiWindowPtr RootOf(ImGuiWindowPtr win) {
        const ImGuiWindowFlags mask = ImGuiWindowFlags.ChildWindow | ImGuiWindowFlags.Popup | ImGuiWindowFlags.Tooltip;
        while(!win.IsNull && (win.Flags & mask) == ImGuiWindowFlags.ChildWindow && !win.ParentWindow.IsNull)
            win = win.ParentWindow;
        return win;
    }

    internal static uint RootIdOf(ImGuiWindowPtr win) {
        var root = RootOf(win);
        return root.IsNull ? 0u : root.ID;
    }

    internal static void BringToFrontById(uint windowId) {
        if(windowId == 0) return;
        var windows = ImGui.GetCurrentContext().Windows.AsSpan();
        for(int i = windows.Length - 1; i >= 0; --i) {
            var w = windows[i];
            if(!w.Active || w.Hidden || w.ID != windowId) continue;
            ImGuiP.BringWindowToDisplayFront(w);
            return;
        }
    }

    internal static void BringJustAboveIndex(ImGuiWindowPtr window, int targetIdx, ReadOnlySpan<ImGuiWindowPtr> windows) {
        var targetRoot = RootOf(windows[targetIdx]);
        var myRoot = RootOf(window);
        for(int j = targetIdx + 1; j < windows.Length; ++j) {
            var candRoot = RootOf(windows[j]);
            if(candRoot.IsNull || !candRoot.Active || candRoot.Hidden || candRoot.ID == targetRoot.ID || candRoot.ID == myRoot.ID) continue;
            ImGuiP.BringWindowToDisplayBehind(window, candRoot);
            return;
        }
        ImGuiP.BringWindowToDisplayFront(window);
    }

    internal static void BringJustAbove(ImGuiWindowPtr window, uint targetId) {
        if(targetId == 0) return;
        var windows = ImGui.GetCurrentContext().Windows.AsSpan();
        for(int i = windows.Length - 1; i >= 0; --i) {
            var w = windows[i];
            if(w.ID == window.ID) return;
            if(!w.Active || w.Hidden || w.ID != targetId) continue;
            BringJustAboveIndex(window, i, windows);
            return;
        }
    }

    private bool DrawTab(Tab tab, RectF home, RectF zTarget, Vector2 mouse, bool noInputs, float alpha) {
        var box = Box(home, tab.Place);
        int side = tab.Place.Side;
        var pad = 4 * UiTheme.Scale;
        var min = box.Min - new Vector2(side < 0 ? pad : 0, pad);
        var max = box.Max + new Vector2(side > 0 ? pad : 0, pad);
        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(UiTheme.Snap(min));
        ImGui.SetNextWindowSize(new Vector2(MathF.Ceiling(max.X), MathF.Ceiling(max.Y)) - UiTheme.Snap(min));
        bool visible = ImGui.Begin(tab.Window, noInputs ? Flags | ImGuiWindowFlags.NoInputs : Flags);
        try {
            if(!visible) return false;
            var window = ImGuiP.GetCurrentWindow();
            // If the main window was raised, put only this tab just above it (past all of its child windows).
            var windows = ImGui.GetCurrentContext().Windows.AsSpan();
            for(int i = windows.Length - 1; i >= 0; --i) {
                var w = windows[i];
                if(w.ID == window.ID) break;
                if(!w.Active || w.Hidden || w.Pos != zTarget.Min || w.Size != zTarget.Size || (w.Flags & ImGuiWindowFlags.ChildWindow) != 0) continue;
                BringJustAboveIndex(window, i, windows);
                break;
            }
            bool hover = false;
            if(!noInputs) {
                var id = ImGui.GetID("##sideTab");
                var hit = new ImRect(min, max);
                // Capture the pointer without calling FocusWindow or moving the parent.
                hover = ImGuiP.ItemAdd(hit, id) && drag == null && ImGuiP.ItemHoverable(hit, id);
                if(hover && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) {
                    ImGuiP.SetActiveID(id, window);
                    Collect(page, side, tab);
                    drag = new(tab, mouse, id, new Rail(column, tab.Place.Y));
                    hover = false;
                }
            }
            var dt = UiTheme.DeltaTime;
            tab.HoverTime = hover ? tab.HoverTime + dt : 0;
            tab.Heat += ((hover ? 1 : 0) - tab.Heat) * (1 - MathF.Exp(-15.7f * dt));
            var s = UiTheme.Scale;
            var draw = ImGui.GetWindowDrawList();
            draw.PushClipRectFullScreen();
            var anchor = new Vector2(Edge(home, side), box.Center.Y);
            DrawEarFace(draw, anchor, side, tab.Heat, alpha);
            bool draggingThis = drag is { Moved: true } && drag.Tab == tab;
            var badgeCenter = anchor + new Vector2(side * 15.5f * s, 0f);
            float badgeR = 11.2f * s * (1f + 0.06f * tab.Heat);
            DrawFrostedBadge(draw, badgeCenter, badgeR, tab.Heat, (draggingThis ? 0.38f : 1f) * alpha);
            var iconColor = UiTheme.Mix(UiTheme.Highlight, UiTheme.OnAccent, tab.Heat);
            Icon(draw, tab, badgeCenter, 13.5f, (draggingThis ? 0.28f : 1f) * alpha, iconColor);
            draw.PopClipRect();
            return hover;
        } finally { ImGui.End(); }
    }

    // Smooth S-curve ear (Variant C): vertical strips fill the concave shoulders seamlessly
    // under the 1px parent rim with opaque WindowBg, and the stroke starts directly on the
    // parent border's ±0.5px centreline with a vertical tangent so there is no step at the join.
    private static void Face(ImDrawListPtr draw, Vector2 at, int side, float heat) => DrawEarFace(draw, at, side, heat, 1f);

    internal static void DrawEarFace(ImDrawListPtr draw, Vector2 at, int side, float heat, float alpha = 1f) {
        if(alpha <= 0.005f) return;
        const int n = 8;
        Span<Vector2> profile = stackalloc Vector2[2 * n + 2];
        float s = UiTheme.Scale;
        float rimX = -0.5f / s;
        profile[0] = new(-1.5f / s, 23.6f);
        for(int i = 0; i <= n; i++) {
            float t = i / (float)n;
            float u = 1f - t;
            // Cubic Bezier from P0=(rimX, 24) with vertical tangent P1=(rimX, 16.5)
            // into P2=(5.5, 14.5) and outer dome top P3=(15.5, 14.5).
            float x = (u * u * u + 3f * u * u * t) * rimX + 3f * u * t * t * 5.5f + t * t * t * 15.5f;
            float y = u * u * u * 24f + 3f * u * u * t * 16.5f + 3f * u * t * t * 14.5f + t * t * t * 14.5f;
            profile[i + 1] = new(x, y);
        }
        for(int i = 1; i <= n; i++) {
            var (sin, cos) = MathF.SinCos(i * MathF.PI / (2 * n));
            profile[n + 1 + i] = new(15.5f + 14.5f * sin, 14.5f * cos);
        }
        var uv = ImGui.GetFontTexUvWhitePixel();
        Vector2 Point(Vector2 p, int sign) => at + new Vector2(side * p.X, sign * p.Y) * s;

        // Soft outer drop shadow kept strictly outside the parent window border.
        var shadowBase = UiTheme.DropShadow;
        if(shadowBase.W > 0.005f) {
            for(int layer = 0; layer < 2; layer++) {
                var offset = new Vector2(side * (layer == 0 ? 2.4f : 1.2f) * s, (layer == 0 ? 3.2f : 1.8f) * s);
                uint shCol = ImGui.GetColorU32(UiTheme.WithAlpha(shadowBase, shadowBase.W * (layer == 0 ? 0.28f : 0.48f) * alpha));
                int strips = profile.Length - 2;
                draw.PrimReserve(6 * strips, 6 * strips);
                for(int i = 2; i < profile.Length; i++) {
                    var a = profile[i - 1];
                    var b = profile[i];
                    draw.PrimVtx(Point(a, -1) + offset, uv, shCol);
                    draw.PrimVtx(Point(b, -1) + offset, uv, shCol);
                    draw.PrimVtx(Point(b, 1) + offset, uv, shCol);
                    draw.PrimVtx(Point(b, 1) + offset, uv, shCol);
                    draw.PrimVtx(Point(a, 1) + offset, uv, shCol);
                    draw.PrimVtx(Point(a, -1) + offset, uv, shCol);
                }
            }
        }

        // Seamless opaque main-window fill covering the 1px parent border.
        uint bgCol = ImGui.GetColorU32(UiTheme.WindowBg with { W = alpha });
        draw.PrimReserve(6 * (profile.Length - 1), 6 * (profile.Length - 1));
        for(int i = 1; i < profile.Length; i++) {
            var a = profile[i - 1];
            var b = profile[i];
            draw.PrimVtx(Point(a, -1), uv, bgCol);
            draw.PrimVtx(Point(b, -1), uv, bgCol);
            draw.PrimVtx(Point(b, 1), uv, bgCol);
            draw.PrimVtx(Point(b, 1), uv, bgCol);
            draw.PrimVtx(Point(a, 1), uv, bgCol);
            draw.PrimVtx(Point(a, -1), uv, bgCol);
        }

        // Outer rim continues the parent 1px WindowBorder seamlessly along the ±0.5px centreline,
        // smoothly blending from Border at the shoulder roots into Accent around the outer dome on hover.
        draw.PathClear();
        for(int i = 1; i < profile.Length; i++) draw.PathLineTo(Point(profile[i], -1));
        for(int i = profile.Length - 2; i >= 1; i--) draw.PathLineTo(Point(profile[i], 1));
        if(heat <= 0.005f) {
            draw.PathStroke(ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Border, UiTheme.Border.W * alpha)), ImDrawFlags.None, 1f);
        } else {
            int vtxStart = draw.VtxBuffer.Size;
            draw.PathStroke(0xFFFFFFFFu, ImDrawFlags.None, 1f);
            var vtxSpan = draw.VtxBuffer.AsSpan();
            float invSpan = 1f / (15f * s);
            for(int i = vtxStart; i < vtxSpan.Length; i++) {
                ref var v = ref vtxSpan[i];
                uint aa = v.Col >> 24;
                float u = Math.Clamp(((v.Pos.X - at.X) * side - 0.5f * s) * invSpan, 0f, 1f);
                float w = u * u * (3f - 2f * u);
                var col = UiTheme.Mix(UiTheme.Border, UiTheme.Accent, heat * w);
                uint rgb = ImGui.GetColorU32(col) & 0x00FFFFFFu;
                uint outA = aa == 0 ? 0u : (uint)(aa * (col.W * alpha) + 0.5f);
                v.Col = rgb | (outA << 24);
            }
        }
    }

    // Layered frosted-glass circular badge: soft shadow/glow, vertical translucent frost gradient,
    // deterministic micro-grain stipple, upper crescent frost sheen, and crisp glass rim.
    internal static void DrawFrostedBadge(ImDrawListPtr draw, Vector2 center, float radius, float heat, float alpha) {
        if(alpha <= 0.005f || radius <= 1f) return;
        float s = UiTheme.Scale;

        // 1. Subtle micro-shadow & hover accent halo.
        var shadow = UiTheme.DropShadow;
        if(shadow.W > 0.005f)
            draw.AddCircleFilled(center + new Vector2(0f, 1.2f * s), radius + 0.6f * s,
                ImGui.GetColorU32(UiTheme.WithAlpha(shadow, shadow.W * (0.45f + 0.25f * heat) * alpha)), 24);
        if(heat > 0.01f)
            draw.AddCircleFilled(center, radius + 1.8f * s * heat,
                ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Accent, 0.22f * heat * alpha)), 24);

        // 2. Vertical frosted-glass gradient disc.
        const int segs = 24;
        var topCol = UiTheme.Mix(UiTheme.SideBadgeFrostTop, UiTheme.SideBadgeHotTop, heat);
        var botCol = UiTheme.Mix(UiTheme.SideBadgeFrostBottom, UiTheme.SideBadgeHotBottom, heat);
        var midCol = UiTheme.Mix(topCol, botCol, 0.45f);
        topCol = UiTheme.WithAlpha(topCol, topCol.W * alpha);
        botCol = UiTheme.WithAlpha(botCol, botCol.W * alpha);
        midCol = UiTheme.WithAlpha(midCol, midCol.W * alpha);
        uint cMid = ImGui.GetColorU32(midCol);
        var uv = ImGui.GetFontTexUvWhitePixel();
        draw.PrimReserve(segs * 3, segs * 3);
        Vector2 PrevPos(int k) {
            float a = k * (MathF.PI * 2f / segs);
            var (sin, cos) = MathF.SinCos(a);
            return center + new Vector2(cos * radius, sin * radius);
        }
        uint RimColor(int k) {
            float a = k * (MathF.PI * 2f / segs);
            float frac = 0.5f + 0.5f * MathF.Sin(a);
            var col = UiTheme.Mix(topCol, botCol, frac);
            return ImGui.GetColorU32(col);
        }
        var p0 = PrevPos(0);
        uint c0 = RimColor(0);
        for(int k = 1; k <= segs; k++) {
            var p1 = PrevPos(k % segs);
            uint c1 = RimColor(k % segs);
            draw.PrimVtx(center, uv, cMid);
            draw.PrimVtx(p0, uv, c0);
            draw.PrimVtx(p1, uv, c1);
            p0 = p1;
            c0 = c1;
        }

        // 3. Deterministic frosted micro-grain stipple (golden-angle distribution, flicker-free).
        float grainFade = alpha * (1f - 0.35f * heat);
        var gLight = UiTheme.SideBadgeGrainLight;
        var gDark = UiTheme.SideBadgeGrainDark;
        uint cGrainLight = ImGui.GetColorU32(UiTheme.WithAlpha(gLight, gLight.W * grainFade));
        uint cGrainDark = ImGui.GetColorU32(UiTheme.WithAlpha(gDark, gDark.W * grainFade));
        float dotR = MathF.Max(0.75f, 0.85f * s);
        for(int i = 0; i < 20; i++) {
            float dist = radius * 0.80f * MathF.Sqrt((i + 0.5f) / 20f);
            float ang = i * 2.3999632f;
            var (sin, cos) = MathF.SinCos(ang);
            draw.AddCircleFilled(center + new Vector2(cos * dist, sin * dist), dotR, (i & 1) == 0 ? cGrainLight : cGrainDark, 6);
        }

        // 4. Upper diffused frosted sheen & specular inner arc.
        var sheen = UiTheme.SideBadgeSheen;
        draw.AddCircleFilled(center + new Vector2(-radius * 0.20f, -radius * 0.28f), radius * 0.44f,
            ImGui.GetColorU32(UiTheme.WithAlpha(sheen, sheen.W * 0.36f * alpha)), 16);
        float arcR = MathF.Max(1f, radius - 1.25f * s);
        draw.PathClear();
        const int arcSteps = 10;
        for(int i = 0; i <= arcSteps; i++) {
            float a = -MathF.PI * 0.82f + (MathF.PI * 0.64f) * (i / (float)arcSteps);
            var (sin, cos) = MathF.SinCos(a);
            draw.PathLineTo(center + new Vector2(cos * arcR, sin * arcR));
        }
        draw.PathStroke(ImGui.GetColorU32(UiTheme.WithAlpha(sheen, MathF.Min(1f, sheen.W * (1f + 0.25f * heat)) * alpha)),
            ImDrawFlags.None, MathF.Max(1.1f, 1.45f * s));

        // 5. Crisp frosted glass border ring.
        var rim = UiTheme.Mix(UiTheme.SideBadgeRim, UiTheme.SideBadgeRimHot, heat);
        draw.AddCircle(center, radius, ImGui.GetColorU32(UiTheme.WithAlpha(rim, rim.W * alpha)), 28, MathF.Max(1f, 1.05f * s));
    }

    private static unsafe void Icon(ImDrawListPtr draw, Tab tab, Vector2 center, float size, float alpha, Vector4? color = null) =>
        DrawBadgeIcon(draw, tab.Icon, center, size, alpha, color);

    internal static unsafe void DrawBadgeIcon(ImDrawListPtr draw, FontAwesomeIcon icon, Vector2 center, float size, float alpha, Vector4? color = null) {
        var ink = UiTheme.WithAlpha(color ?? UiTheme.Highlight, alpha);
        if(icon == UiTheme.BalloonIcon) { UiTheme.DrawIcon(draw, icon, center, ink); return; }
        ImGui.PushFont(UiBuilder.IconFont);
        var text = icon.ToIconString();
        float px = size * UiTheme.Scale;
        var font = ImGui.GetFont();
        var glyph = text.Length == 1 ? font.FindGlyphNoFallback(text[0]) : null;
        if(glyph != null && glyph->X1 > glyph->X0 && glyph->Y1 > glyph->Y0 && font.FontSize > 0f) {
            float k = px / font.FontSize;
            var pos = center - new Vector2((glyph->X0 + glyph->X1) * 0.5f, (glyph->Y0 + glyph->Y1) * 0.5f) * k;
            draw.AddText(font, px, new Vector2(MathF.Round(pos.X), MathF.Round(pos.Y)), ImGui.GetColorU32(ink), text, 0);
        } else {
            Text(draw, text, center, px, ink);
        }
        ImGui.PopFont();
    }

    private static void Text(ImDrawListPtr draw, string text, Vector2 center, float size, Vector4 color) {
        var extent = ImGui.CalcTextSize(text) * (size / ImGui.GetFontSize());
        var pos = center - extent * 0.5f;
        draw.AddText(ImGui.GetFont(), size, new Vector2(MathF.Round(pos.X), MathF.Round(pos.Y)), ImGui.GetColorU32(color), text, 0);
    }

    private static void DrawCaption(RectF home, Tab tab, Vector2 center, float age, string? tip) {
        bool held = tip == null;
        float s = UiTheme.Scale, t = Math.Clamp(age / 0.14f, 0, 1);
        float alpha = held ? 0.55f + t * 0.45f : t;
        float scale = held ? s * (1 - 0.18f * (1 - t) * (1 - t)) : s;
        float font = (held ? 14 : 12) * scale;
        var label = tip ?? tab.Label;
        float width = ImGui.CalcTextSize(label).X * font / ImGui.GetFontSize();
        float badgeR = 11f * scale;
        float padL = 6f * scale, gap = 7f * scale, padR = 14f * scale;
        var size = held
            ? new Vector2(MathF.Max(90 * scale, padL + badgeR * 2f + gap + width + padR), 34 * scale)
            : new Vector2(width + 20 * s, 30 * s);
        if(!held) center += new Vector2(tab.Place.Side * (22 * s + size.X / 2), (1 - t) * 2 * s);
        var vp = ImGui.GetMainViewport();
        var min = vp.Pos;
        var max = min + vp.Size;
        if(held) {
            min = Vector2.Max(min, new(home.Min.X - 122 * s, home.Min.Y));
            max = Vector2.Min(max, new(home.Max.X + 122 * s, home.Max.Y));
        }
        var rect = RectF.CenteredAt(center, size, min, max);
        var pad = new Vector2(12 * s);
        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(UiTheme.Snap(rect.Min - pad));
        ImGui.SetNextWindowSize(size + 2 * pad);
        bool visible = ImGui.Begin("##GrabbySlappy.side.caption", Flags | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.Tooltip);
        try {
            if(!visible) return;
            var draw = ImGui.GetWindowDrawList();
            float radius = held ? size.Y * 0.5f : 8f * scale;
            UiTheme.DrawSoftShadow(draw, rect.Min, size, radius, hovered: held, alphaScale: alpha);
            var fill = held ? (UiTheme.WindowBg with { W = 1f }) : UiTheme.CardBg;
            draw.AddRectFilled(rect.Min, rect.Max, ImGui.GetColorU32(UiTheme.WithAlpha(fill, alpha)), radius);
            var border = held ? UiTheme.Mix(UiTheme.SideTabRim, UiTheme.Accent, 0.75f) : UiTheme.Border;
            draw.AddRect(rect.Min, rect.Max, ImGui.GetColorU32(UiTheme.WithAlpha(border, border.W * alpha)), radius);
            if(held) {
                var badgeCenter = new Vector2(rect.Min.X + padL + badgeR, rect.Center.Y);
                DrawFrostedBadge(draw, badgeCenter, badgeR, 0.72f, alpha);
                Icon(draw, tab, badgeCenter, 13.5f * scale / s, alpha, UiTheme.Mix(UiTheme.Highlight, UiTheme.OnAccent, 0.72f));
                float textCenterX = rect.Min.X + padL + badgeR * 2f + gap + width * 0.5f;
                Text(draw, label, new Vector2(textCenterX, rect.Center.Y), font, UiTheme.WithAlpha(UiTheme.Text, alpha));
            } else {
                Text(draw, label, rect.Center, font, UiTheme.WithAlpha(UiTheme.Highlight, alpha));
            }
        } finally { ImGui.End(); }
    }
}
