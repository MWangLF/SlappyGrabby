using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal static partial class UiTheme {
    private const float RevealDuration = 0.98f;
    private readonly record struct Wave(Vector2 Origin, float Reach, bool Dark, float Age = 0f) {
        public float Radius {
            get {
                var p = Math.Clamp(Age / RevealDuration, 0f, 1f);
                return Reach * p * (0.34f + 0.66f * p * (3f - 2f * p));
            }
        }
    }

    private static readonly List<Wave> Waves = new();
    private static bool baseDark, drawingThemeFrame;
    private static Vector2? pendingOrigin;
    private static readonly List<(int Start, int End)> ThemedWindows = new();
    private static readonly List<OverlayRange> Overlays = new();
    private readonly record struct OverlayRange(RectF Bounds, int FirstVertex, int EndVertex, int FirstIndex, int EndIndex);

    // The foreground list is shared with other plugins and non-UI markers.
    // Remember only the geometry actually submitted by our menu painters.
    private readonly struct OverlayScope(ImDrawListPtr draw, RectF bounds) : IDisposable {
        private readonly int vertex = draw.VtxBuffer.Size;
        private readonly int index = draw.IdxBuffer.Size;
        public void Dispose() {
            if(drawingThemeFrame && draw.IdxBuffer.Size > index)
                Overlays.Add(new(bounds, vertex, draw.VtxBuffer.Size, index, draw.IdxBuffer.Size));
        }
    }

    private static bool IsThemed(int order) {
        foreach(var (start, end) in ThemedWindows)
            if(order >= start && order < end) return true;
        return false;
    }
    internal static bool ThemeTargetDark { get; private set; } = true;
    private static bool Revealing => Waves.Count != 0;

    internal static void BeginThemeFrame(bool dark) {
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.07f);
        AdvanceMascots(dt);
        pendingOrigin = null;
        drawingThemeFrame = true;
        if(ThemeTargetDark != dark) Waves.Clear();
        ThemeTargetDark = dark;
        if(!Revealing) baseDark = dark;
        for(int i = 0; i < Waves.Count; i++) {
            var w = Waves[i];
            Waves[i] = w with { Age = w.Age + dt };
        }
        while(Revealing && Waves[0].Age >= RevealDuration) {
            baseDark = Waves[0].Dark;
            Waves.RemoveAt(0);
        }
        ThemedWindows.Clear();
        Overlays.Clear();
        if(Revealing) LightPalette.Clear();
    }

    internal static void ToggleTheme(Settings config) {
        var mouse = ImGui.GetMousePos();
        pendingOrigin = ImGui.IsMousePosValid() && ImGui.IsItemHovered() ? mouse : (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * 0.5f;
        config.PurpleTheme = !config.PurpleTheme;
    }

    internal static bool ThemeDarkAt(Vector2 point) {
        if(!Revealing) return CurrentDark;
        for(int i = Waves.Count - 1; i >= 0; i--) {
            var w = Waves[i];
            if(RevealMesh.Covers(point - w.Origin, w.Radius)) return w.Dark;
        }
        return baseDark;
    }

    internal static void EndThemeFrame() {
        drawingThemeFrame = false;
        if(!Revealing && pendingOrigin == null) return;
        var origin = pendingOrigin.GetValueOrDefault();
        var reach = 1f;
        // BeginOrder is frame-local. Only visit windows first submitted inside
        // our theme scopes. Exclude game overlays and invisible input catchers.
        var windows = ImGui.GetCurrentContext().Windows.AsSpan();
        foreach(var win in windows) {
            if(!win.Active || win.Hidden || !IsThemed(win.BeginOrderWithinContext) || win.DrawList.VtxBuffer.Size == 0) continue;
            IncludeBounds(win.Pos, win.Pos + win.Size);
        }
        var shadow = new Vector2(12f * Scale);
        foreach(var overlay in Overlays) IncludeBounds(overlay.Bounds.Min - shadow, overlay.Bounds.Max + shadow);

        void IncludeBounds(Vector2 min, Vector2 max) {
            float Reach(Vector2 at) => Vector2.Max(Vector2.Abs(min - at), Vector2.Abs(max - at)).Length() + 3f;
            if(pendingOrigin.HasValue) reach = MathF.Max(reach, Reach(origin));
            // When dragging or resizing, keep the rim moving out until it covers
            // even the newly exposed far corner. Never pull a wave backwards.
            for(int i = 0; i < Waves.Count; i++) {
                var wave = Waves[i];
                var distance = Reach(wave.Origin);
                if(distance > wave.Reach) Waves[i] = wave with { Reach = distance };
            }
        }
        if(Revealing) {
            foreach(var win in windows) {
                if(win.Active && !win.Hidden && IsThemed(win.BeginOrderWithinContext)) RevealMesh.Apply(win.DrawList);
            }
            if(Overlays.Count != 0) RevealMesh.Apply(ImGui.GetForegroundDrawList(), foreground: true);
        }
        if(pendingOrigin.HasValue) {
            ThemeTargetDark = !ThemeTargetDark;
            Waves.Add(new(origin, reach, ThemeTargetDark));
            StartMascotTurn(ThemeTargetDark, origin, reach);
            pendingOrigin = null;
        }
    }

    // Use the violet palette as the source while a wave is travelling. This keeps
    // white card surfaces distinct from untinted pictures and white text.
    private static readonly Dictionary<uint, (uint Rgb, float AlphaScale)> LightPalette = new();
    private static uint Rgb(Vector4 v) => (uint)(v.X*255f+0.5f) | ((uint)(v.Y*255f+0.5f)<<8) | ((uint)(v.Z*255f+0.5f)<<16);
    private static Vector4 RegisterColour(Vector4 dark, Vector4 light) {
        LightPalette[Rgb(dark)] = (Rgb(light), dark.W > 0 ? light.W / dark.W : 1f);
        return dark;
    }
    private static uint LightColour(uint col) {
        if(!LightPalette.TryGetValue(col & 0xffffff, out var alt)) return col;
        var a = MathF.Min(255, (col >> 24) * alt.AlphaScale + 0.5f);
        return alt.Rgb | ((uint)a << 24);
    }
    private static Vector4 LightVersion(Vector4 col) {
        if(!LightPalette.TryGetValue(Rgb(col), out var alt)) return col;
        return Rgba((byte)alt.Rgb, (byte)(alt.Rgb >> 8), (byte)(alt.Rgb >> 16)) with { W = col.W * alt.AlphaScale };
    }
    internal static Vector4 Mix(Vector4 a, Vector4 b, float amount) {
        var value = Vector4.Lerp(a, b, amount);
        if(!Revealing || amount <= 0 || amount >= 1 || LightPalette.ContainsKey(Rgb(value))) return value;
        return RegisterColour(value, Vector4.Lerp(LightVersion(a), LightVersion(b), amount));
    }
    // Selected tabs invert the normal accent pairing. Reserve distinct RGBs
    // during the pass to avoid changing other uses of white or accent.
    internal static Vector4 SelectedBackground => Revealing ? RegisterColour(Colour(0x7F66EC), LightVersion(AccentSoft)) : CurrentDark ? Accent : AccentSoft;
    internal static Vector4 SelectedText => Revealing ? RegisterColour(Colour(0xFFFFFE), LightVersion(Accent)) : CurrentDark ? OnAccent : Accent;
}
