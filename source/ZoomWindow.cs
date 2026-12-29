using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

// Scale helpers kept top-level to match global using static GrabbySlappy.WindowScale.
internal static class WindowScale {
    private static float uiZoom = 1f;
    /// <summary>The UI's scale for what's being drawn now: Dalamud's native GlobalScale times any active window zoom.</summary>
    internal static float UiScale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale * uiZoom;

    /// <summary>Returns the previous zoom to restore after drawing.</summary>
    internal static float SetZoom(float zoom) {
        var was = uiZoom;
        uiZoom = zoom;
        return was;
    }

    internal readonly struct WindowZoom(float zoom) : IDisposable {
        private readonly float was = SetZoom(zoom);
        public void Dispose() => SetZoom(was);
    }
}

internal static unsafe class ZoomDrag {
    private const float Catch = 0.03f;
    private static Vector2 chrome, natural;
    private static float least, most;
    private static readonly ImGuiSizeCallback Keep = Fit;

    public static void Constrain(Vector2 chromeSize, Vector2 naturalSize, float leastZoom, float mostZoom) {
        if(naturalSize.X < 1f || naturalSize.Y < 1f) { ImGui.SetNextWindowSizeConstraints(new Vector2(40, 30), new Vector2(6000, 6000)); return; }
        chrome = chromeSize;
        natural = naturalSize;
        least = leastZoom;
        most = mostZoom;
        ImGui.SetNextWindowSizeConstraints(new Vector2(1, 1), new Vector2(20000, 20000), Keep, null);
    }

    public static float Snap(float zoom) => MathF.Abs(zoom - 1f) < Catch ? 1f : zoom;

    /// <summary>Ctrl + the mouse wheel over the window: a notch a tenth bigger or smaller, landing on whole tenths.</summary>
    public static bool Wheel(ref float zoom, float leastZoom, float mostZoom, bool? hovered = null) {
        var io = ImGui.GetIO();
        if(!io.KeyCtrl || io.MouseWheel == 0 || !(hovered ?? ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows))) return false;
        var tenths = io.MouseWheel > 0 ? MathF.Floor(zoom * 10f + 0.01f) + 1f : MathF.Ceiling(zoom * 10f - 0.01f) - 1f;
        var next = Math.Clamp(tenths / 10f, leastZoom, mostZoom);
        if(MathF.Abs(next - zoom) < 0.001f) return false;
        zoom = next;
        return true;
    }

    private static void Fit(ImGuiSizeCallbackData* data) {
        try {
            var want = data->DesiredSize;
            var now = data->CurrentSize;
            if(want == now) return;
            var room = want - chrome;
            var zoom = want.Y == now.Y ? room.X / natural.X
                : want.X == now.X ? room.Y / natural.Y
                : Vector2.Dot(room, natural) / natural.LengthSquared();
            var fit = chrome + natural * Snap(Math.Clamp(zoom, least, most));
            data->DesiredSize = want.Y == now.Y ? new Vector2(fit.X, now.Y) : want.X == now.X ? new Vector2(now.X, fit.Y) : fit;
        } catch(Exception) { }
    }
}

/// <summary>Free-resizable themed sub-window with custom header, side-tab docking, and crisp native typography.</summary>
internal abstract class ZoomWindow : PanelWindow {
    private readonly Zoom zoom;
    private readonly string displayTitle;
    private readonly FontAwesomeIcon? headerIcon;
    private readonly bool hasExplicitSize;

    protected ZoomWindow(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None,
        FontAwesomeIcon? icon = null, Vector2? defaultSize = null, Vector2? minSize = null)
        : base(name, Zoom.Flags(flags) | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        var sep = name.IndexOf("###", StringComparison.Ordinal);
        displayTitle = sep >= 0 ? name[..sep] : name;
        headerIcon = icon;
        zoom = new Zoom(name);
        if(defaultSize is { } ds) {
            Size = ds;
            SizeCondition = ImGuiCond.FirstUseEver;
            hasExplicitSize = true;
        }
        SizeConstraints = new WindowSizeConstraints {
            MinimumSize = minSize ?? new Vector2(280, 160),
            MaximumSize = new Vector2(4000, 4000),
        };
    }

    /// <summary>What's in the window.</summary>
    protected abstract void DrawBody();

    /// <summary>Whether the window wraps its whole body in one scroll area (false: the body manages its own scrolling).</summary>
    protected virtual bool ScrollBody => true;

    protected sealed override void DrawPanel() {
        var style = ImGui.GetStyle();
        var s = WindowScale.UiScale;
        var sep = WindowName.IndexOf("###", StringComparison.Ordinal);
        var title = sep >= 0 ? WindowName[..sep] : displayTitle;
        PanelHeader(title, headerIcon);
        UiTheme.PanelRule();
        var headerUsed = ImGui.GetCursorPosY();
        var avail = ImGui.GetContentRegionAvail();
        Vector2? measured = null;
        using var controls = new PanelStyle();
        if(ScrollBody) {
            if(UiTheme.BeginScrollArea("##zoom_body", new Vector2(avail.X, MathF.Max(20f, avail.Y)), out _, shadowPad: MathF.Round(8f * s)))
                measured = zoom.Run(DrawBody);
            UiTheme.EndScrollArea();
        } else {
            measured = zoom.Run(DrawBody);
        }
        if(!hasExplicitSize && measured is { } used) {
            var vp = ImGui.GetMainViewport().Size;
            var w = Math.Clamp(MathF.Ceiling(used.X + style.WindowPadding.X * 2f + 16f * s), 280f * s, vp.X * 0.75f);
            var h = Math.Clamp(MathF.Ceiling(headerUsed + used.Y + style.WindowPadding.Y + 16f * s), 160f * s, vp.Y * 0.75f);
            ImGui.SetWindowSize(new Vector2(w, h), ImGuiCond.FirstUseEver);
        }
    }
}

/// <summary>Free-resizable window wrapper: fits content once on first draw, then lets the user resize freely without blurring fonts.</summary>
internal sealed class Zoom {
    private bool sized;

    public Zoom(string name) { }

    /// <summary>Make the window freely resizable with standard scrolling when content exceeds bounds.</summary>
    public static ImGuiWindowFlags Flags(ImGuiWindowFlags flags) =>
        flags & ~(ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

    public Vector2? Run(Action body) {
        var availW = ImGui.GetContentRegionAvail().X;
        ImGui.PushItemWidth(MathF.Min(ImGui.GetFontSize() * 15f, MathF.Max(120f * WindowScale.UiScale, availW * 0.55f)));
        ImGui.BeginGroup();
        try { body(); }
        finally {
            ImGui.EndGroup();
            ImGui.PopItemWidth();
        }
        if(!sized) {
            sized = true;
            var used = ImGui.GetItemRectSize();
            if(used.X > 1f && used.Y > 1f) return used;
        }
        return null;
    }
}
