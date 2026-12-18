using System;
using System.Numerics;

namespace GrabbySlappy;

/// <summary>Analytic cubic-Bezier easing curves (snappy ease-out / standard ease / ease-in-out) for smooth UI motion.</summary>
public static class MotionCurve {
    public static float CubicBezier(float t, float x1, float y1, float x2, float y2) {
        if(t <= 0f) return 0f;
        if(t >= 1f) return 1f;
        var u = t;
        for(var i = 0; i < 6; i++) {
            var x = Sample(u, x1, x2) - t;
            if(MathF.Abs(x) < 1e-5f) return Sample(u, y1, y2);
            var dx = Derivative(u, x1, x2);
            if(MathF.Abs(dx) < 1e-5f) break;
            var next = u - x / dx;
            if(next < 0f || next > 1f) break;
            u = next;
        }
        var lo = 0f;
        var hi = 1f;
        u = t;
        for(var i = 0; i < 12; i++) {
            var x = Sample(u, x1, x2);
            if(MathF.Abs(x - t) < 1e-5f) break;
            if(x < t) lo = u;
            else hi = u;
            u = (lo + hi) * 0.5f;
        }
        return Sample(u, y1, y2);
    }

    public static float EaseOut(float t) => CubicBezier(t, 0.22f, 1.00f, 0.36f, 1.00f);
    public static float EaseStandard(float t) => CubicBezier(t, 0.25f, 0.90f, 0.30f, 1.00f);
    public static float EaseInOut(float t) => CubicBezier(t, 0.32f, 0.00f, 0.18f, 1.00f);

    public static float MoveTowards(float current, float target, float maxDelta) {
        var delta = target - current;
        if(MathF.Abs(delta) <= maxDelta) return target;
        return current + MathF.Sign(delta) * maxDelta;
    }

    private static float Sample(float u, float p1, float p2) {
        var inv = 1f - u;
        return 3f * inv * inv * u * p1 + 3f * inv * u * u * p2 + u * u * u;
    }

    private static float Derivative(float u, float p1, float p2) {
        var inv = 1f - u;
        return 3f * inv * inv * p1 + 6f * inv * u * (p2 - p1) + 3f * u * u * (1f - p2);
    }
}

public enum CurveMode { EaseOut, EaseStandard, EaseInOut }

/// <summary>Reusable scalar cubic-Bezier tween with zero-jump retargeting.</summary>
public struct BezierTween {
    private float start, target, elapsed, duration;
    private bool initialized;

    public float Current { get; private set; }
    public float Target => target;
    public bool Settled => !initialized || elapsed >= duration || MathF.Abs(Current - target) <= 0.0005f;

    public float Step(float newTarget, float dt, float durationSeconds, bool standard = false) =>
        Step(newTarget, dt, durationSeconds, standard ? CurveMode.EaseStandard : CurveMode.EaseOut);

    public float Step(float newTarget, float dt, float durationSeconds, CurveMode curve) {
        if(!initialized) {
            initialized = true;
            start = target = Current = newTarget;
            duration = MathF.Max(0.01f, durationSeconds);
            elapsed = duration;
            return Current;
        }
        if(MathF.Abs(newTarget - target) > 0.0005f) {
            start = Current;
            target = newTarget;
            duration = MathF.Max(0.01f, durationSeconds);
            elapsed = 0f;
        }
        if(elapsed >= duration) {
            Current = target;
            return Current;
        }
        elapsed = MathF.Min(duration, elapsed + MathF.Max(0f, dt));
        var k = elapsed / duration;
        var eased = curve switch {
            CurveMode.EaseStandard => MotionCurve.EaseStandard(k),
            CurveMode.EaseInOut => MotionCurve.EaseInOut(k),
            _ => MotionCurve.EaseOut(k),
        };
        Current = k >= 1f ? target : float.Lerp(start, target, eased);
        return Current;
    }

    public void Snap(float value) {
        initialized = true;
        start = target = Current = value;
        duration = 0.01f;
        elapsed = duration;
    }

    public void ResetFrom(float currentValue, float newTarget, float durationSeconds) {
        initialized = true;
        start = Current = currentValue;
        target = newTarget;
        duration = MathF.Max(0.01f, durationSeconds);
        elapsed = MathF.Abs(currentValue - newTarget) <= 0.0005f ? duration : 0f;
    }

    public void Clear() {
        initialized = false;
        start = target = Current = elapsed = duration = 0f;
    }
}

/// <summary>Screen-space rectangle used by UI transition state machines.</summary>
public readonly record struct RectF(Vector2 Min, Vector2 Max) {
    public Vector2 Size => Max - Min;
    public Vector2 Center => (Min + Max) * 0.5f;

    public static RectF Lerp(RectF a, RectF b, float t) =>
        new(Vector2.Lerp(a.Min, b.Min, t), Vector2.Lerp(a.Max, b.Max, t));

    public static RectF CenteredAt(Vector2 center, Vector2 size, Vector2 minClamp, Vector2 maxClamp) {
        var min = center - size * 0.5f;
        if(maxClamp.X > minClamp.X) min.X = Math.Clamp(min.X, minClamp.X, MathF.Max(minClamp.X, maxClamp.X - size.X));
        if(maxClamp.Y > minClamp.Y) min.Y = Math.Clamp(min.Y, minClamp.Y, MathF.Max(minClamp.Y, maxClamp.Y - size.Y));
        return new(min, min + size);
    }
}

public enum SectionRenderMode { Hidden, Animating, Expanded }

/// <summary>Cubic-Bezier expand/collapse animator for collapsible settings sections.</summary>
public sealed class CollapsibleSectionAnimation {
    public const float Duration = 0.19f;

    private BezierTween tween;

    public bool IsOpen { get; private set; }
    public float Progress => tween.Current;
    public float ContentAlpha => Math.Clamp(Progress / 0.60f, 0f, 1f);
    public float MeasuredHeight { get; private set; }
    public float VisibleHeight => MeasuredHeight > 0f ? MathF.Max(1f, MeasuredHeight * tween.Current) : 1f;

    public SectionRenderMode Step(bool open, float dt) {
        if(!IsOpen && tween.Settled && tween.Current == 0f && !open) {
            tween.Snap(0f);
            return SectionRenderMode.Hidden;
        }
        IsOpen = open;
        if(tween.Settled && tween.Current == 0f && open)
            tween.ResetFrom(0f, 1f, Duration);
        var p = tween.Step(open ? 1f : 0f, dt, Duration, CurveMode.EaseInOut);
        if(!open && (tween.Settled || p <= 0.002f)) {
            tween.Snap(0f);
            return SectionRenderMode.Hidden;
        }
        if(open && (tween.Settled || p >= 0.998f)) {
            tween.Snap(1f);
            return SectionRenderMode.Expanded;
        }
        return SectionRenderMode.Animating;
    }

    public void RecordHeight(float contentHeight) {
        if(contentHeight > 0f) MeasuredHeight = MathF.Max(1f, contentHeight);
    }

    public void Snap(bool open) {
        IsOpen = open;
        tween.Snap(open ? 1f : 0f);
    }
}

// The click catcher releases hover one frame after dismissal. Keep the surface opaque
// through the handoff, including at the maximum 50 ms frame step.
internal struct MenuFade {
    private float initialContent, initialBackground, elapsed;
    private const float Handoff = 0.065f;
    // Without a returning hint the last part of the menu fades with its surface.
    public readonly float Content(float duration, bool crossfade = true) =>
        initialContent * (crossfade ? 1f - 0.8f * Ease(elapsed / Handoff) : 1f) * Surface(duration);
    public readonly float Background(float duration) => initialBackground * Surface(duration);
    private readonly float Surface(float duration) => 1f - Ease((elapsed - Handoff) / (duration - Handoff));
    private static float Ease(float t) {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
    public void Start(float content, float background) {
        initialContent = content;
        initialBackground = background;
        elapsed = 0f;
    }
    public void Step(float dt) => elapsed += dt;
}

/// <summary>Cubic-Bezier open/close animator for custom dropdown selector popups.</summary>
public sealed class ComboPopupAnimation {
    public const float OpenDuration = 0.16f;
    public const float CloseDuration = 0.14f;
    public const float HoverSlideDuration = 0.09f;

    private BezierTween tween;
    private BezierTween hoveredRowTween;
    private BezierTween chevronTween;
    private RectF? fromTooltip;
    private float fromAlpha, closeFromProgress;
    private MenuFade closing;
    private bool hasHoveredRow;

    public bool IsOpen { get; private set; }
    public bool OpeningUpward { get; private set; }
    public RectF AnchorRect { get; private set; }
    public float FullHeight { get; private set; }
    public float ScrollY { get; set; }
    public float Progress => tween.Current;
    public float ChevronProgress => chevronTween.Current;
    public float Alpha => IsOpen ? Math.Clamp(Progress / 0.55f, 0f, 1f) : Visible ? closing.Content(CloseDuration) : 0f;
    public bool Visible => IsOpen || tween.Current > 0.002f;

    public float BackgroundAlpha => IsOpen ? (fromTooltip.HasValue ? float.Lerp(fromAlpha, 1f, Alpha) : Alpha)
        : Visible ? closing.Background(CloseDuration) : 0f;

    public void Open(RectF anchorRect, float fullHeight, float displayHeight, RectF? tooltip = null, float alpha = 0f, float displayMinY = 0f) {
        fromTooltip = tooltip;
        fromAlpha = alpha;
        AnchorRect = anchorRect;
        FullHeight = MathF.Max(1f, fullHeight);
        var spaceBelow = displayMinY + displayHeight - anchorRect.Max.Y - 6f;
        var spaceAbove = anchorRect.Min.Y - displayMinY - 6f;
        OpeningUpward = displayHeight > 0f && spaceBelow < FullHeight && spaceAbove > spaceBelow;
        hasHoveredRow = false;
        if(!Visible) tween.ResetFrom(0f, 1f, OpenDuration);
        IsOpen = true;
    }

    public void Close() {
        if(!IsOpen) return;
        closing.Start(Alpha, BackgroundAlpha);
        IsOpen = false;
        closeFromProgress = Progress;
        hasHoveredRow = false;
        if(tween.Current > 0.002f) tween.ResetFrom(tween.Current, 0f, CloseDuration);
    }

    // The foreground now owns the closing rectangle. Keep easing the arrow back to rest.
    public void FinishClose() {
        if(!IsOpen) tween.Snap(0f);
    }

    public void UpdateAnchor(RectF anchorRect) => AnchorRect = anchorRect;
    public void UpdateFullHeight(float fullHeight) => FullHeight = MathF.Max(1f, fullHeight);

    public void Cancel() {
        IsOpen = false;
        ScrollY = 0f;
        hasHoveredRow = false;
        tween.Snap(0f);
        hoveredRowTween.Clear();
        chevronTween.Snap(0f);
    }

    public float StepHoveredRow(int hoveredIndex, float dt) {
        if(hoveredIndex < 0) {
            hasHoveredRow = false;
            return -1f;
        }
        if(!hasHoveredRow) {
            hasHoveredRow = true;
            hoveredRowTween.Snap(hoveredIndex);
            return hoveredIndex;
        }
        return hoveredRowTween.Step(hoveredIndex, dt, HoverSlideDuration, CurveMode.EaseOut);
    }

    public bool Step(float dt) {
        chevronTween.Step(IsOpen ? 1f : 0f, dt, IsOpen ? OpenDuration : CloseDuration, CurveMode.EaseOut);
        if(!IsOpen && tween.Current <= 0.002f) {
            tween.Snap(0f);
            return false;
        }
        if(!IsOpen) closing.Step(dt);
        var p = tween.Step(IsOpen ? 1f : 0f, dt, IsOpen ? OpenDuration : CloseDuration,
            IsOpen ? CurveMode.EaseOut : CurveMode.EaseInOut);
        if(!IsOpen && (tween.Settled || p <= 0.002f)) {
            tween.Snap(0f);
            return false;
        }
        if(IsOpen && tween.Settled) tween.Snap(1f);
        return true;
    }

    public RectF CurrentPopupRect(float minWidth, float displayWidth, float gap = 2f, float displayMinX = 0f) {
        var width = MathF.Max(minWidth, AnchorRect.Size.X);
        var height = MathF.Max(1f, FullHeight);
        var x = AnchorRect.Min.X;
        if(displayWidth > 0f)
            x = Math.Clamp(x, displayMinX + 4f, MathF.Max(displayMinX + 4f, displayMinX + displayWidth - width - 4f));
        var y = OpeningUpward ? AnchorRect.Min.Y - gap - height : AnchorRect.Max.Y + gap;
        var rect = new RectF(new(x, y), new(x + width, y + height));
        if(fromTooltip is { } from) {
            if(IsOpen) return RectF.Lerp(from, rect, Progress);
            // A second click can interrupt expansion. Collapse from the last visible bounds.
            rect = RectF.Lerp(from, rect, closeFromProgress);
        }
        var fraction = fromTooltip.HasValue ? Progress / MathF.Max(0.002f, closeFromProgress) : Progress;
        var shown = new Vector2(rect.Size.X, MathF.Max(1f, rect.Size.Y * fraction));
        return OpeningUpward ? new(rect.Max - shown, rect.Max) : new(rect.Min, rect.Min + shown);
    }
}

/// <summary>Cubic-Bezier geometry transition between the main panel and the mini toolbar.</summary>
public sealed class WindowModeTransition {
    public enum Target { None, Mini, Main }

    public const float Duration = 0.24f;

    private BezierTween blend;

    public Target Destination { get; private set; }
    public Target CompletedTarget { get; private set; }
    public bool Active => Destination != Target.None;
    public float Progress { get; private set; }
    public float EasedProgress => MotionCurve.EaseStandard(Progress);
    public RectF FromRect { get; private set; }
    public RectF ToRect { get; private set; }
    public RectF MainRect { get; private set; }
    public RectF MiniRect { get; private set; }
    public RectF CurrentRect => RectF.Lerp(MainRect, MiniRect, MiniBlend);
    public float MiniBlend => blend.Current;
    public float ContentAlpha => ContentAlphaFor(MiniBlend);

    public static float ContentAlphaFor(float miniBlend) =>
        MathF.Pow(Math.Clamp(1f - miniBlend, 0f, 1f), 0.75f);

    public void Start(Target destination, RectF from, RectF to) {
        if(destination == Target.None) {
            Cancel();
            return;
        }
        var currentBlend = Active ? blend.Current : destination == Target.Mini ? 0f : 1f;
        FromRect = Active ? CurrentRect : from;
        ToRect = to;
        if(destination == Target.Mini) {
            if(!Active) MainRect = from;
            MiniRect = to;
        } else {
            MainRect = to;
            if(!Active) MiniRect = from;
        }
        Destination = destination;
        CompletedTarget = Target.None;
        Progress = 0f;
        blend.ResetFrom(currentBlend, destination == Target.Mini ? 1f : 0f, Duration);
    }

    public bool Step(float dt) {
        if(!Active) return false;
        Progress = MotionCurve.MoveTowards(Progress, 1f, dt / Duration);
        blend.Step(Destination == Target.Mini ? 1f : 0f, dt, Duration, standard: true);
        if(Progress < 1f && !blend.Settled) return false;
        blend.Snap(Destination == Target.Mini ? 1f : 0f);
        Progress = 1f;
        CompletedTarget = Destination;
        Destination = Target.None;
        return true;
    }

    public void Cancel() {
        Destination = Target.None;
        CompletedTarget = Target.None;
        Progress = 0f;
        blend.Clear();
    }

    public static RectF DefaultMiniRect(RectF mainRect, Vector2 miniSize, Vector2 displaySize, Vector2 displayMin = default) {
        var min = new Vector2(mainRect.Min.X, mainRect.Min.Y);
        return ClampToDisplay(min, miniSize, displaySize, displayMin);
    }

    public static RectF DefaultMainRect(RectF miniRect, Vector2 mainSize, Vector2 displaySize, Vector2 displayMin = default) {
        var min = new Vector2(miniRect.Min.X, miniRect.Min.Y);
        return ClampToDisplay(min, mainSize, displaySize, displayMin);
    }

    private static RectF ClampToDisplay(Vector2 min, Vector2 size, Vector2 displaySize, Vector2 displayMin) {
        if(displaySize.X > 0f && displaySize.Y > 0f) {
            min.X = Math.Clamp(min.X, displayMin.X, MathF.Max(displayMin.X, displayMin.X + displaySize.X - size.X));
            min.Y = Math.Clamp(min.Y, displayMin.Y, MathF.Max(displayMin.Y, displayMin.Y + displaySize.Y - size.Y));
        }
        return new(min, min + size);
    }
}

public enum SecondaryOverlayKind { None, Tooltip, ContextMenu }

/// <summary>Unified cubic-Bezier animator for hover tooltips and right-click context menus.</summary>
public sealed class SecondaryOverlayAnimation {
    public const float TooltipOpenDuration = 0.14f;
    public const float TooltipCloseDuration = 0.12f;
    public const float TooltipResizeDuration = 0.14f;
    public const float TooltipGlideDuration = 0.10f;
    public const float MenuOpenDuration = 0.16f;
    public const float MenuCloseDuration = 0.14f;
    public const float MorphDuration = 0.18f;

    public readonly record struct Frame(
        bool Visible,
        SecondaryOverlayKind Kind,
        RectF Rect,
        float BgAlpha,
        float TooltipAlpha,
        float MenuAlpha,
        bool Morphing,
        bool MenuInteractive);

    private SecondaryOverlayKind kind, morphFromKind;
    private bool isOpen, morphing, hasCachedFrame;
    private BezierTween visibility, morph, tipWidth, tipHeight, tipPosX, tipPosY;
    private RectF menuTargetRect, morphFromRect, closeAnchorRect;
    private float morphFromBgAlpha, morphFromTooltipAlpha, morphFromMenuAlpha;
    private float closingTipAlpha;
    private MenuFade contextClose;
    private Frame cachedFrame;

    public SecondaryOverlayKind Kind => kind;
    public bool IsOpen => isOpen;
    public bool Visible => kind != SecondaryOverlayKind.None && (isOpen || visibility.Current > 0.002f);
    public bool IsContextMenuOpen => kind == SecondaryOverlayKind.ContextMenu && isOpen;
    public bool IsContextMenuVisible => kind == SecondaryOverlayKind.ContextMenu && Visible;
    public Frame CurrentFrame => hasCachedFrame ? cachedFrame : ComputeFrame();

    public static RectF PositionNearCursor(Vector2 cursor, Vector2 size, Vector2 displaySize, float scale = 1f, Vector2 displayMin = default) {
        var pad = 6f * scale;
        var pos = cursor + new Vector2(12f * scale, 10f * scale);
        if(displaySize.X > 0f) {
            var minX = displayMin.X + pad;
            var maxX = displayMin.X + displaySize.X - size.X - pad;
            if(pos.X + size.X > displayMin.X + displaySize.X - pad)
                pos.X = cursor.X - size.X - 10f * scale;
            pos.X = Math.Clamp(pos.X, minX, MathF.Max(minX, maxX));
        }
        if(displaySize.Y > 0f) {
            var minY = displayMin.Y + pad;
            var maxY = displayMin.Y + displaySize.Y - size.Y - pad;
            if(pos.Y + size.Y > displayMin.Y + displaySize.Y - pad)
                pos.Y = cursor.Y - size.Y - 8f * scale;
            pos.Y = Math.Clamp(pos.Y, minY, MathF.Max(minY, maxY));
        }
        return new(pos, pos + size);
    }

    // Click popups draw their own rows. Only the foreground context menu has rows to crossfade here.
    public void ReturnToTooltip(RectF from, float background, RectF target, float menuAlpha = 0f, float tipAlpha = 0f) {
        morphFromKind = menuAlpha > 0f ? SecondaryOverlayKind.ContextMenu : SecondaryOverlayKind.None;
        morphFromRect = from;
        morphFromBgAlpha = background;
        morphFromMenuAlpha = menuAlpha;
        morphFromTooltipAlpha = tipAlpha;
        kind = SecondaryOverlayKind.Tooltip;
        isOpen = true;
        morphing = true;
        tipPosX.Snap(target.Min.X);
        tipPosY.Snap(target.Min.Y);
        tipWidth.Snap(MathF.Max(1f, target.Size.X));
        tipHeight.Snap(MathF.Max(1f, target.Size.Y));
        visibility.Snap(1f);
        morph.ResetFrom(0f, 1f, MorphDuration);
        CacheFrame();
    }

    public void ShowTooltip(RectF targetRect, float dt) {
        if(kind == SecondaryOverlayKind.ContextMenu && isOpen) return;
        var w = MathF.Max(1f, targetRect.Size.X);
        var h = MathF.Max(1f, targetRect.Size.Y);
        if(kind == SecondaryOverlayKind.ContextMenu && Visible) {
            var prev = CurrentFrame;
            ReturnToTooltip(prev.Rect, prev.BgAlpha, targetRect, prev.MenuAlpha, prev.TooltipAlpha);
        }
        if(kind != SecondaryOverlayKind.Tooltip || !Visible) {
            kind = SecondaryOverlayKind.Tooltip;
            morphFromKind = SecondaryOverlayKind.None;
            morphing = false;
            tipPosX.Snap(targetRect.Min.X);
            tipPosY.Snap(targetRect.Min.Y);
            tipWidth.Snap(w);
            tipHeight.Snap(h);
            visibility.ResetFrom(0f, 1f, TooltipOpenDuration);
            isOpen = true;
        } else {
            if(!isOpen) visibility.ResetFrom(visibility.Current, 1f, TooltipOpenDuration);
            isOpen = true;
            tipPosX.Step(targetRect.Min.X, dt, TooltipGlideDuration, CurveMode.EaseOut);
            tipPosY.Step(targetRect.Min.Y, dt, TooltipGlideDuration, CurveMode.EaseOut);
            tipWidth.Step(w, dt, TooltipResizeDuration, CurveMode.EaseOut);
            tipHeight.Step(h, dt, TooltipResizeDuration, CurveMode.EaseOut);
        }
        if(morphing) {
            morph.Step(1f, dt, MorphDuration, CurveMode.EaseStandard);
            if(morph.Settled || morph.Current >= 0.998f) {
                morph.Snap(1f);
                morphing = false;
            }
        } else {
            visibility.Step(1f, dt, TooltipOpenDuration, CurveMode.EaseOut);
        }
        CacheFrame();
    }

    public void HideTooltip(float dt) {
        if(kind != SecondaryOverlayKind.Tooltip) return;
        if(isOpen) {
            closingTipAlpha = CurrentFrame.TooltipAlpha;
            if(morphing) {
                var snap = CurrentFrame;
                tipPosX.Snap(snap.Rect.Min.X);
                tipPosY.Snap(snap.Rect.Min.Y);
                tipWidth.Snap(MathF.Max(1f, snap.Rect.Size.X));
                tipHeight.Snap(MathF.Max(1f, snap.Rect.Size.Y));
                morphing = false;
                visibility.ResetFrom(MathF.Max(snap.BgAlpha, 0.01f), 0f, TooltipCloseDuration);
            } else if(visibility.Current > 0.002f) {
                visibility.ResetFrom(visibility.Current, 0f, TooltipCloseDuration);
            }
            isOpen = false;
        }
        var p = visibility.Step(0f, dt, TooltipCloseDuration, CurveMode.EaseInOut);
        if(visibility.Settled || p <= 0.002f) {
            Cancel();
            return;
        }
        CacheFrame();
    }

    public void OpenContextMenu(RectF targetRect) {
        var prev = CurrentFrame;
        if(prev.Visible && prev.BgAlpha > 0.02f) {
            morphFromKind = prev.TooltipAlpha >= prev.MenuAlpha ? SecondaryOverlayKind.Tooltip : SecondaryOverlayKind.ContextMenu;
            morphFromRect = prev.Rect;
            morphFromBgAlpha = prev.BgAlpha;
            morphFromTooltipAlpha = prev.TooltipAlpha;
            morphFromMenuAlpha = prev.MenuAlpha;
            kind = SecondaryOverlayKind.ContextMenu;
            isOpen = true;
            morphing = true;
            menuTargetRect = targetRect;
            visibility.Snap(1f);
            morph.ResetFrom(0f, 1f, MorphDuration);
        } else {
            kind = SecondaryOverlayKind.ContextMenu;
            morphFromKind = SecondaryOverlayKind.None;
            isOpen = true;
            morphing = false;
            menuTargetRect = targetRect;
            visibility.ResetFrom(0f, 1f, MenuOpenDuration);
        }
        CacheFrame();
    }

    public void UpdateContextMenuTarget(RectF targetRect) {
        if(kind == SecondaryOverlayKind.ContextMenu && isOpen)
            menuTargetRect = targetRect;
    }

    public void CloseContextMenu() {
        if(kind != SecondaryOverlayKind.ContextMenu || !isOpen) return;
        var snap = CurrentFrame;
        closeAnchorRect = snap.Rect;
        contextClose.Start(snap.MenuAlpha, snap.BgAlpha);
        closingTipAlpha = snap.TooltipAlpha;
        isOpen = false;
        morphing = false;
        visibility.ResetFrom(1f, 0f, MenuCloseDuration);
        CacheFrame();
    }

    public void StepContextMenu(float dt) {
        if(kind != SecondaryOverlayKind.ContextMenu) return;
        if(isOpen) {
            if(morphing) {
                morph.Step(1f, dt, MorphDuration, CurveMode.EaseStandard);
                if(morph.Settled || morph.Current >= 0.998f) {
                    morph.Snap(1f);
                    morphing = false;
                }
            } else {
                visibility.Step(1f, dt, MenuOpenDuration, CurveMode.EaseOut);
            }
        } else {
            contextClose.Step(dt);
            var p = visibility.Step(0f, dt, MenuCloseDuration, CurveMode.EaseInOut);
            if(visibility.Settled || p <= 0.002f) {
                Cancel();
                return;
            }
        }
        CacheFrame();
    }

    public void CancelTooltip() {
        if(kind == SecondaryOverlayKind.Tooltip) Cancel();
    }

    public void Cancel() {
        kind = SecondaryOverlayKind.None;
        morphFromKind = SecondaryOverlayKind.None;
        isOpen = false;
        morphing = false;
        visibility.Snap(0f);
        morph.Clear();
        tipWidth.Clear();
        tipHeight.Clear();
        tipPosX.Clear();
        tipPosY.Clear();
        cachedFrame = default;
        hasCachedFrame = false;
    }

    private void CacheFrame() {
        cachedFrame = ComputeFrame();
        hasCachedFrame = true;
    }

    private Frame ComputeFrame() {
        if(kind == SecondaryOverlayKind.Tooltip) {
            var liveMin = new Vector2(tipPosX.Current, tipPosY.Current);
            if(isOpen && morphing) {
                var t = morph.Current;
                var liveSize = new Vector2(MathF.Max(1f, tipWidth.Current), MathF.Max(1f, tipHeight.Current));
                var liveTarget = new RectF(liveMin, liveMin + liveSize);
                var rect = RectF.Lerp(morphFromRect, liveTarget, t);
                var bgAlpha = float.Lerp(morphFromBgAlpha, 1f, MotionCurve.EaseOut(Math.Clamp(t / 0.40f, 0f, 1f)));
                var blend = Math.Clamp(t / 0.72f, 0f, 1f);
                var menuAlpha = morphFromMenuAlpha * (1f - blend);
                var tipAlpha = float.Lerp(morphFromTooltipAlpha, 1f, blend);
                return new(true, SecondaryOverlayKind.Tooltip, rect, bgAlpha, tipAlpha, menuAlpha, true, false);
            }
            var p = visibility.Current;
            if(!isOpen && p <= 0.002f) return default;
            var fullSize = new Vector2(MathF.Max(1f, tipWidth.Current), MathF.Max(1f, tipHeight.Current));
            var scaleX = float.Lerp(0.95f, 1f, p);
            var scaleY = float.Lerp(0.86f, 1f, p);
            var offsetY = (1f - p) * -3f;
            var min = new Vector2(liveMin.X, liveMin.Y + offsetY);
            var size = new Vector2(MathF.Max(1f, fullSize.X * scaleX), MathF.Max(1f, fullSize.Y * scaleY));
            var alpha = Math.Clamp(p / 0.65f, 0f, 1f);
            return new(true, SecondaryOverlayKind.Tooltip, new(min, min + size), alpha, isOpen ? alpha : MathF.Min(alpha, closingTipAlpha), 0f, false, false);
        }

        if(kind == SecondaryOverlayKind.ContextMenu) {
            if(isOpen && morphing) {
                var t = morph.Current;
                var rect = RectF.Lerp(morphFromRect, menuTargetRect, t);
                var bgAlpha = float.Lerp(morphFromBgAlpha, 1f, MotionCurve.EaseOut(Math.Clamp(t / 0.40f, 0f, 1f)));
                var tipAlpha = morphFromKind == SecondaryOverlayKind.Tooltip
                    ? morphFromTooltipAlpha * (1f - MotionCurve.EaseOut(Math.Clamp(t / 0.35f, 0f, 1f)))
                    : 0f;
                var menuAlpha = MotionCurve.EaseOut(Math.Clamp((t - 0.16f) / 0.84f, 0f, 1f));
                return new(true, SecondaryOverlayKind.ContextMenu, rect, bgAlpha, tipAlpha, menuAlpha, true, true);
            }
            if(isOpen) {
                var p = visibility.Current;
                var scaleX = float.Lerp(0.95f, 1f, p);
                var scaleY = float.Lerp(0.80f, 1f, p);
                var offsetY = (1f - p) * -4f;
                var min = new Vector2(menuTargetRect.Min.X, menuTargetRect.Min.Y + offsetY);
                var size = new Vector2(MathF.Max(1f, menuTargetRect.Size.X * scaleX), MathF.Max(1f, menuTargetRect.Size.Y * scaleY));
                var alpha = Math.Clamp(p / 0.60f, 0f, 1f);
                return new(true, SecondaryOverlayKind.ContextMenu, new(min, min + size), alpha, 0f, alpha, false, true);
            }
            var closeP = visibility.Current;
            if(closeP <= 0.002f) return default;
            var cScaleX = float.Lerp(0.95f, 1f, closeP);
            var cScaleY = float.Lerp(0.84f, 1f, closeP);
            var cMin = closeAnchorRect.Min;
            var cSize = new Vector2(MathF.Max(1f, closeAnchorRect.Size.X * cScaleX), MathF.Max(1f, closeAnchorRect.Size.Y * cScaleY));
            var cAlpha = contextClose.Background(MenuCloseDuration);
            return new(true, SecondaryOverlayKind.ContextMenu, new(cMin, cMin + cSize), cAlpha,
                closingTipAlpha * closeP, contextClose.Content(MenuCloseDuration, crossfade: false), false, false);
        }

        return default;
    }
}

/// <summary>Cubic-Bezier animator for custom edge scrollbars that smoothly slide in and squeeze adjacent UI.</summary>
public sealed class ScrollAreaAnimation {
    public const float ShowDuration = 0.18f;
    public const float HideDuration = 0.16f;
    public const float HoverDuration = 0.12f;

    private BezierTween presence;
    private BezierTween hover;

    public float Presence => presence.Current;
    public float Hover => hover.Current;
    public bool Needed { get; private set; }
    public bool Dragging { get; set; }
    public float DragStartMouseY { get; set; }
    public float DragStartScrollY { get; set; }
    public bool Visible => Needed || presence.Current > 0.002f;

    public void Step(bool needed, bool hoveredOrDragging, float dt) {
        Needed = needed;
        presence.Step(needed ? 1f : 0f, dt, needed ? ShowDuration : HideDuration,
            needed ? CurveMode.EaseOut : CurveMode.EaseInOut);
        if(!needed && (presence.Settled || presence.Current <= 0.002f)) presence.Snap(0f);
        hover.Step(hoveredOrDragging ? 1f : 0f, dt, HoverDuration, CurveMode.EaseOut);
    }

    public float ReservedWidth(float maxTrackSpace) =>
        presence.Current <= 0.002f ? 0f : MathF.Round(maxTrackSpace * presence.Current);

    public void Snap(bool needed) {
        Needed = needed;
        presence.Snap(needed ? 1f : 0f);
        hover.Snap(0f);
        Dragging = false;
    }
}

/// <summary>Cubic-Bezier animator for click-opened popups with optional seamless morphing from an active hover tooltip.</summary>
public sealed class AnimatedPopupAnimation {
    public const float OpenDuration = 0.16f;
    public const float CloseDuration = 0.13f;
    public const float MorphDuration = 0.18f;

    private BezierTween visibility;
    private BezierTween morph;
    private BezierTween sizeW, sizeH;
    private Vector2 anchorPos;
    private RectF targetRect, morphFromRect, closeRect;
    private float morphFromAlpha;
    private MenuFade closing;
    private bool morphing, hasMeasured;

    public bool IsOpen { get; private set; }
    public bool HasMeasured => hasMeasured;
    public bool Morphing => IsOpen && morphing;
    public bool Visible => IsOpen || visibility.Current > 0.002f;
    public RectF TargetRect => targetRect;

    public void Open(Vector2 anchor, Vector2? initialSize = null, RectF? morphFromTooltip = null, float morphFromBgAlpha = 0f) {
        anchorPos = anchor;
        hasMeasured = initialSize.HasValue;
        var init = initialSize ?? new Vector2(180f, 90f);
        targetRect = new RectF(anchor, anchor + init);
        sizeW.Snap(init.X);
        sizeH.Snap(init.Y);
        IsOpen = true;
        if(morphFromTooltip is { } from && morphFromBgAlpha > 0.02f) {
            morphing = true;
            morphFromRect = from;
            morphFromAlpha = morphFromBgAlpha;
            visibility.Snap(1f);
            morph.ResetFrom(0f, 1f, MorphDuration);
        } else {
            morphing = false;
            morph.Clear();
            visibility.ResetFrom(0f, 1f, OpenDuration);
        }
    }

    public void UpdateMeasuredSize(Vector2 fullSize, Vector2 displaySize, float scale = 1f, float dt = 0f, Vector2 displayMin = default) {
        var w = MathF.Max(24f, MathF.Ceiling(fullSize.X));
        var h = MathF.Max(20f, MathF.Ceiling(fullSize.Y));
        if(!hasMeasured) {
            hasMeasured = true;
            sizeW.Snap(w);
            sizeH.Snap(h);
        } else if(dt > 0f) {
            sizeW.Step(w, dt, 0.12f, CurveMode.EaseOut);
            sizeH.Step(h, dt, 0.12f, CurveMode.EaseOut);
        } else {
            sizeW.Snap(w);
            sizeH.Snap(h);
        }
        var cur = new Vector2(MathF.Max(24f, sizeW.Current), MathF.Max(20f, sizeH.Current));
        var pad = 6f * scale;
        var pos = anchorPos;
        if(displaySize.X > 0f) {
            var minX = displayMin.X + pad;
            var maxX = displayMin.X + displaySize.X - cur.X - pad;
            if(pos.X + cur.X > displayMin.X + displaySize.X - pad) pos.X = maxX;
            pos.X = Math.Clamp(pos.X, minX, MathF.Max(minX, maxX));
        }
        if(displaySize.Y > 0f) {
            var minY = displayMin.Y + pad;
            var maxY = displayMin.Y + displaySize.Y - cur.Y - pad;
            if(pos.Y + cur.Y > displayMin.Y + displaySize.Y - pad) pos.Y = maxY;
            pos.Y = Math.Clamp(pos.Y, minY, MathF.Max(minY, maxY));
        }
        targetRect = new RectF(pos, pos + cur);
    }

    public void Close() {
        if(!IsOpen) return;
        closeRect = CurrentRect;
        closing.Start(ContentAlpha, BgAlpha);
        IsOpen = false;
        morphing = false;
        visibility.ResetFrom(1f, 0f, CloseDuration);
    }

    public void Cancel() {
        IsOpen = false;
        morphing = false;
        hasMeasured = false;
        visibility.Snap(0f);
        morph.Clear();
        sizeW.Clear();
        sizeH.Clear();
    }

    public bool Step(float dt) {
        if(!IsOpen && visibility.Current <= 0.002f) {
            visibility.Snap(0f);
            return false;
        }
        if(IsOpen) {
            if(morphing) {
                morph.Step(1f, dt, MorphDuration, CurveMode.EaseStandard);
                if(morph.Settled || morph.Current >= 0.998f) {
                    morph.Snap(1f);
                    morphing = false;
                }
            } else {
                visibility.Step(1f, dt, OpenDuration, CurveMode.EaseOut);
            }
            return true;
        }
        closing.Step(dt);
        var p = visibility.Step(0f, dt, CloseDuration, CurveMode.EaseInOut);
        if(visibility.Settled || p <= 0.002f) {
            Cancel();
            return false;
        }
        return true;
    }

    public RectF CurrentRect {
        get {
            if(IsOpen && morphing)
                return hasMeasured ? RectF.Lerp(morphFromRect, targetRect, morph.Current) : morphFromRect;
            if(IsOpen) {
                var p = visibility.Current;
                var sx = float.Lerp(0.94f, 1f, p);
                var sy = float.Lerp(0.84f, 1f, p);
                var dy = (1f - p) * -4f;
                var min = new Vector2(targetRect.Min.X, targetRect.Min.Y + dy);
                var sz = new Vector2(MathF.Max(4f, targetRect.Size.X * sx), MathF.Max(4f, targetRect.Size.Y * sy));
                return new(min, min + sz);
            }
            var cp = visibility.Current;
            var csx = float.Lerp(0.95f, 1f, cp);
            var csy = float.Lerp(0.86f, 1f, cp);
            var csz = new Vector2(MathF.Max(4f, closeRect.Size.X * csx), MathF.Max(4f, closeRect.Size.Y * csy));
            return new(closeRect.Min, closeRect.Min + csz);
        }
    }

    public float BgAlpha {
        get {
            if(!IsOpen) return Visible ? closing.Background(CloseDuration) : 0f;
            if(!hasMeasured) return morphing ? morphFromAlpha : 0.01f;
            if(morphing)
                return float.Lerp(morphFromAlpha, 1f, MotionCurve.EaseOut(Math.Clamp(morph.Current / 0.42f, 0f, 1f)));
            return Math.Clamp(visibility.Current / 0.60f, 0f, 1f);
        }
    }

    public float ContentAlpha {
        get {
            if(!IsOpen) return Visible ? closing.Content(CloseDuration) : 0f;
            if(!hasMeasured) return 0.01f;
            if(morphing)
                return MotionCurve.EaseOut(Math.Clamp((morph.Current - 0.15f) / 0.85f, 0f, 1f));
            return Math.Clamp(visibility.Current / 0.65f, 0f, 1f);
        }
    }
}
