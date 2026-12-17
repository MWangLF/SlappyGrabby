using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal sealed class UiWindowMotion {
    public enum Kind { Close, Dock, Open }
    public Kind Mode { get; }
    private readonly record struct Pose(Vector2 Offset, Vector2 Scale, float Opacity);
    private static readonly Pose Full = new(Vector2.Zero, Vector2.One, 1f);
    private readonly Pose? start;
    private Pose current = Full;
    private float elapsed;
    private Vector2? anchor;

    public UiWindowMotion(Kind kind, UiWindowMotion? interrupted = null) {
        Mode = kind;
        start = interrupted?.current;
    }

    // Call once after End(), with this frame's WindowsActiveCount before Begin and after End.
    public bool Apply(int first, int end, RectF window, Vector2? point, float dt) {
        bool opening = Mode == Kind.Open;
        float duration = opening ? 0.260f : 0.190f;
        if(float.IsFinite(dt) && dt > 0) elapsed += dt;
        bool finished = elapsed >= duration - 1e-6f;
        float t = finished ? 1f : elapsed / duration;
        float amount = opening
            ? MotionCurve.CubicBezier(t, 0.18f, 0.76f, 0.22f, 1f)
            : MotionCurve.CubicBezier(t, 0.42f, 0f, 1f, 1f);

        // The tab disappears as its window opens. Keep only a screen point, never a draw list.
        if(Mode != Kind.Close && point.HasValue) anchor = point;
        var origin = window.Center;
        var compact = anchor.HasValue
            ? (opening ? new Vector2(0.22f, 0.12f) : new Vector2(0.18f, 0.11f))
            : new Vector2(opening ? 0.80f : 0.94f);
        var small = new Pose((anchor ?? origin) - origin, compact, opening ? 0.25f : 0f);
        var from = start ?? (opening ? small : Full);
        var to = opening ? Full : small;
        current = new(Vector2.Lerp(from.Offset, to.Offset, amount), Vector2.Lerp(from.Scale, to.Scale, amount),
            float.Lerp(from.Opacity, to.Opacity, amount));
        if(first < 0 || first >= end || current == Full) return finished;
        var center = origin + current.Offset;
        var scale = current.Scale;
        float opacity = current.Opacity;
        TransformRange(first, end, origin, center, scale, opacity, checkOwnership: true);
        return finished;
    }

    public void ApplyToIndependent(int first, int end, RectF window) {
        if(first < 0 || first >= end || current == Full) return;
        var origin = window.Center;
        TransformRange(first, end, origin, origin + current.Offset, current.Scale, current.Opacity, checkOwnership: false);
    }

    private static void TransformRange(int first, int end, Vector2 origin, Vector2 center, Vector2 scale, float opacity, bool checkOwnership) {
        Vector2 Map(Vector2 p) => center + (p - origin) * scale;
        foreach(var win in ImGui.GetCurrentContext().Windows.AsSpan()) {
            if(!win.Active || win.Hidden || win.BeginOrderWithinContext < first || win.BeginOrderWithinContext >= end) continue;
            if(checkOwnership && !BelongsToWindow(win, first)) continue;
            var draw = win.DrawList;
            foreach(ref var v in draw.VtxBuffer.AsSpan()) {
                v.Pos = Map(v.Pos);
                uint alpha = (uint)((v.Col >> 24) * opacity + 0.5f);
                v.Col = (v.Col & 0x00ffffffu) | (alpha << 24);
            }
            foreach(ref var cmd in draw.CmdBuffer.AsSpan()) {
                if(cmd.ElemCount == 0) continue;
                var clip = cmd.ClipRect;
                var min = Map(new(clip.X, clip.Y));
                var max = Map(new(clip.Z, clip.W));
                cmd.ClipRect = new(min.X, min.Y, max.X, max.Y);
            }
        }
    }

    public static void ApplyFadeAndClip(int first, int end, RectF clip, float opacity) {
        if(first < 0 || first >= end) return;
        opacity = Math.Clamp(opacity, 0f, 1f);
        foreach(var win in ImGui.GetCurrentContext().Windows.AsSpan()) {
            if(!win.Active || win.Hidden || win.BeginOrderWithinContext < first || win.BeginOrderWithinContext >= end) continue;
            if(!BelongsToWindow(win, first)) continue;
            var draw = win.DrawList;
            if(opacity < 0.999f) {
                foreach(ref var v in draw.VtxBuffer.AsSpan()) {
                    uint alpha = (uint)((v.Col >> 24) * opacity + 0.5f);
                    v.Col = (v.Col & 0x00ffffffu) | (alpha << 24);
                }
            }
            foreach(ref var cmd in draw.CmdBuffer.AsSpan()) {
                if(cmd.ElemCount == 0) continue;
                var c = cmd.ClipRect;
                float x0 = MathF.Max(c.X, clip.Min.X);
                float y0 = MathF.Max(c.Y, clip.Min.Y);
                float x1 = MathF.Min(c.Z, clip.Max.X);
                float y1 = MathF.Min(c.W, clip.Max.Y);
                if(x1 < x0) x1 = x0;
                if(y1 < y0) y1 = y0;
                cmd.ClipRect = new(x0, y0, x1, y1);
            }
        }
    }

    // Independent windows, popups and tooltips can be submitted inside the same range.
    private static bool BelongsToWindow(ImGuiWindowPtr win, int first) {
        while(win.BeginOrderWithinContext > first) {
            const ImGuiWindowFlags mask = ImGuiWindowFlags.ChildWindow | ImGuiWindowFlags.Popup | ImGuiWindowFlags.Tooltip;
            if((win.Flags & mask) != ImGuiWindowFlags.ChildWindow) return false;
            win = win.ParentWindow;
            if(win.IsNull || !win.Active || win.Hidden) return false;
        }
        return win.BeginOrderWithinContext == first;
    }
}
