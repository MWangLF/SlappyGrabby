using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // Compatibility bridge mapping glyphs to crisp native FontAwesome vector icons.
    internal enum Glyph {
        Grid, Pair, Wave, Bars, Keyboard, Gear, Hand, Carry, Heart, Hug, Link, Fight,
        Phone, Feather, Stop, Expand, Check, Close, Minus, Adjust, Shield, Shirt, Walk, Speaker,
        Plug, Copy, Search, Plus, More, Help, Right, Down, Rotate, Pause, Play, Person,
        Star, Mouse, Saved, Trash, Missing,
    }

    internal static FontAwesomeIcon ToIcon(Glyph glyph) => glyph switch {
        Glyph.Grid => FontAwesomeIcon.ThLarge,
        Glyph.Pair => FontAwesomeIcon.Wifi,
        Glyph.Wave => FontAwesomeIcon.Fire,
        Glyph.Bars => FontAwesomeIcon.ChartBar,
        Glyph.Keyboard => FontAwesomeIcon.Keyboard,
        Glyph.Gear => FontAwesomeIcon.Cog,
        Glyph.Hand => FontAwesomeIcon.HandHoldingHeart,
        Glyph.Carry => FontAwesomeIcon.PeopleCarry,
        Glyph.Heart => FontAwesomeIcon.Kiss,
        Glyph.Hug => FontAwesomeIcon.Heart,
        Glyph.Link => FontAwesomeIcon.Link,
        Glyph.Fight => FontAwesomeIcon.FistRaised,
        Glyph.Phone => FontAwesomeIcon.MobileAlt,
        Glyph.Feather => FontAwesomeIcon.Feather,
        Glyph.Stop => FontAwesomeIcon.StopCircle,
        Glyph.Expand => FontAwesomeIcon.Expand,
        Glyph.Check => FontAwesomeIcon.Check,
        Glyph.Close => FontAwesomeIcon.Times,
        Glyph.Minus => FontAwesomeIcon.Minus,
        Glyph.Adjust => FontAwesomeIcon.SlidersH,
        Glyph.Shield => FontAwesomeIcon.ShieldAlt,
        Glyph.Shirt => FontAwesomeIcon.Tshirt,
        Glyph.Walk => FontAwesomeIcon.Walking,
        Glyph.Speaker => FontAwesomeIcon.VolumeUp,
        Glyph.Plug => FontAwesomeIcon.Plug,
        Glyph.Copy => FontAwesomeIcon.Copy,
        Glyph.Search => FontAwesomeIcon.Search,
        Glyph.Plus => FontAwesomeIcon.Plus,
        Glyph.More => FontAwesomeIcon.EllipsisH,
        Glyph.Help => FontAwesomeIcon.QuestionCircle,
        Glyph.Right => FontAwesomeIcon.ChevronRight,
        Glyph.Down => FontAwesomeIcon.CaretDown,
        Glyph.Rotate => FontAwesomeIcon.Redo,
        Glyph.Pause => FontAwesomeIcon.Pause,
        Glyph.Play => FontAwesomeIcon.Play,
        Glyph.Person => FontAwesomeIcon.User,
        Glyph.Star => FontAwesomeIcon.Star,
        Glyph.Mouse => FontAwesomeIcon.MousePointer,
        Glyph.Saved => FontAwesomeIcon.CheckCircle,
        Glyph.Trash => FontAwesomeIcon.Trash,
        _ => FontAwesomeIcon.Circle,
    };

    internal static Glyph Artwork(FontAwesomeIcon icon) => icon switch {
        FontAwesomeIcon.HandHoldingHeart or FontAwesomeIcon.HandPaper => Glyph.Hand,
        FontAwesomeIcon.PeopleCarry or FontAwesomeIcon.HandsHelping => Glyph.Carry,
        FontAwesomeIcon.Heart => Glyph.Hug,
        FontAwesomeIcon.Kiss => Glyph.Heart,
        FontAwesomeIcon.Link => Glyph.Link,
        FontAwesomeIcon.FistRaised => Glyph.Fight,
        FontAwesomeIcon.MobileAlt => Glyph.Phone,
        FontAwesomeIcon.Feather => Glyph.Feather,
        FontAwesomeIcon.Wifi => Glyph.Pair,
        FontAwesomeIcon.Fire or FontAwesomeIcon.Heartbeat => Glyph.Wave,
        FontAwesomeIcon.ChartBar => Glyph.Bars,
        FontAwesomeIcon.Keyboard => Glyph.Keyboard,
        FontAwesomeIcon.Cog => Glyph.Gear,
        FontAwesomeIcon.EllipsisH => Glyph.More,
        FontAwesomeIcon.StopCircle or FontAwesomeIcon.Stop => Glyph.Stop,
        FontAwesomeIcon.Expand => Glyph.Expand,
        FontAwesomeIcon.Check => Glyph.Check,
        FontAwesomeIcon.Minus => Glyph.Minus,
        FontAwesomeIcon.Times => Glyph.Close,
        FontAwesomeIcon.SlidersH => Glyph.Adjust,
        FontAwesomeIcon.ShieldAlt => Glyph.Shield,
        FontAwesomeIcon.Tshirt => Glyph.Shirt,
        FontAwesomeIcon.Walking => Glyph.Walk,
        FontAwesomeIcon.VolumeUp => Glyph.Speaker,
        FontAwesomeIcon.Plug => Glyph.Plug,
        FontAwesomeIcon.Copy => Glyph.Copy,
        FontAwesomeIcon.Search => Glyph.Search,
        FontAwesomeIcon.Plus => Glyph.Plus,
        FontAwesomeIcon.QuestionCircle => Glyph.Help,
        FontAwesomeIcon.ChevronRight or FontAwesomeIcon.CaretRight => Glyph.Right,
        FontAwesomeIcon.CaretDown => Glyph.Down,
        FontAwesomeIcon.Redo => Glyph.Rotate,
        FontAwesomeIcon.Pause => Glyph.Pause,
        FontAwesomeIcon.Play => Glyph.Play,
        FontAwesomeIcon.CheckCircle => Glyph.Saved,
        FontAwesomeIcon.Trash => Glyph.Trash,
        _ => Glyph.Missing,
    };

    private static bool Sprite(ImDrawListPtr draw, Vector2 center, Vector2 size, Vector2 source, Vector2 extent, Vector4 tint) {
        if(!TryGetAtlas(out var handle)) return false;
        var sz = new Vector2(MathF.Round(size.X), MathF.Round(size.Y));
        var corner = Snap(center - sz * 0.5f);
        draw.AddImage(handle, corner, corner + sz, source / 1024f, (source + extent) / 1024f, ImGui.GetColorU32(tint));
        return true;
    }

    /// <summary>Crisp 2x2 outlined rounded-square grid icon for the Interact tab (tighter gap than legacy atlas glyph).</summary>
    public static void DrawGridIcon(ImDrawListPtr draw, Vector2 center, Vector4 color) {
        var s = Scale;
        var sq = MathF.Round(6f * s);
        var gap = MathF.Round(2f * s);
        var total = sq * 2f + gap;
        var origin = Snap(center - new Vector2(total * 0.5f));
        var radius = MathF.Max(1.0f, 1.5f * s);
        var thickness = MathF.Max(1.25f, 1.35f * s);
        var col = ImGui.GetColorU32(color);
        var step = sq + gap;
        for(int row = 0; row < 2; row++)
        for(int colIdx = 0; colIdx < 2; colIdx++) {
            var min = origin + new Vector2(colIdx * step, row * step);
            draw.AddRect(min, min + new Vector2(sq, sq), col, radius, ImDrawFlags.None, thickness);
        }
    }

    public static bool GlyphAt(ImDrawListPtr draw, Vector2 center, Glyph glyph, Vector4 color, float pixels = 0f) {
        if(glyph == Glyph.Missing) return false;
        if(glyph == Glyph.Grid) { DrawGridIcon(draw, center, color); return true; }
        DrawIcon(draw, ToIcon(glyph), center, color);
        return true;
    }

    public static void Mascots(Vector2 center, bool banner) {
        var clock = banner ? soloClock : pairClock;
        clock.Place(center, ThemeTargetDark);
        var draw = ImGui.GetWindowDrawList();
        if(TryGetMascotAtlas(out var handle)) {
            DrawMascots(draw, handle, clock, banner);
            return;
        }

        // Keep the old sprite visible while Dalamud loads the new sheet.
        var dark = clock.DarkAmount() >= 0.5f;
        var size = banner ? new Vector2(128f, 62f) : new Vector2(150f, 68f);
        var uv = banner ? new Vector2(dark ? 336f : 0f, 690f) : new Vector2(dark ? 412f : 0f, 490f);
        var extent = banner ? new Vector2(320f, 156f) : new Vector2(400f, 180f);
        Sprite(draw, center, size * Scale, uv, extent, Vector4.One);
    }

    /// <summary>Soft diffused 9-slice Gaussian elevation shadow (with multi-layer feathered fallback).</summary>
    public static void DrawSoftShadow(ImDrawListPtr draw, Vector2 pos, Vector2 size, float radius,
        bool pressed = false, bool hovered = false, float alphaScale = 1f) {
        if(size.X < 1f || size.Y < 1f || alphaScale <= 0.01f) return;
        var s = Scale;
        var dyOff = (pressed ? 1f : hovered ? 3.5f : 2.2f) * s;
        var mult = (pressed ? 0.45f : hovered ? 1.30f : 1f) * alphaScale;
        var night = new Vector4(0.03f, 0.01f, 0.08f, 0.44f * mult);
        var day = new Vector4(0.26f, 0.11f, 0.17f, 0.16f * mult);
        var baseCol = Revealing ? RegisterColour(night, day) : CurrentDark ? night : day;

        if(TryGetAtlas(out var handle)) {
            var pad = 8f * s;
            var slice = radius < 11f * s ? 0 : 1;
            var x = slice * 160f;
            var dx = MathF.Min(size.X * 0.5f, 22f * s);
            var dy = MathF.Min(size.Y * 0.5f, 22f * s);
            pos.Y += dyOff;
            Span<float> xs = stackalloc float[] { -pad, dx, size.X - dx, size.X + pad };
            Span<float> ys = stackalloc float[] { -pad, dy, size.Y - dy, size.Y + pad };
            Span<float> us = stackalloc float[] { 0f, 18f + dx * 2f / s, 126f - dx * 2f / s, 144f };
            Span<float> vs = stackalloc float[] { 0f, 18f + dy * 2f / s, 126f - dy * 2f / s, 144f };
            var tint = ImGui.GetColorU32(WithAlpha(baseCol, baseCol.W));
            for(int j = 0; j < 3; j++) for(int i = 0; i < 3; i++) {
                if((i == 1 && j == 1) || xs[i + 1] <= xs[i] || ys[j + 1] <= ys[j]) continue;
                draw.AddImage(handle, pos + new Vector2(xs[i], ys[j]), pos + new Vector2(xs[i + 1], ys[j + 1]),
                    new Vector2(x + us[i], 866f + vs[j]) / 1024f, new Vector2(x + us[i + 1], 866f + vs[j + 1]) / 1024f, tint);
            }
            return;
        }

        // Smooth multi-pass fallback when atlas is not yet loaded
        var max = pos + size;
        var a = baseCol.W;
        draw.AddRectFilled(pos + new Vector2(-2.5f * s, dyOff + 1.5f * s), max + new Vector2(2.5f * s, dyOff + 3.5f * s),
            ImGui.GetColorU32(WithAlpha(baseCol, a * 0.22f)), radius + 2.5f * s);
        draw.AddRectFilled(pos + new Vector2(-1f * s, dyOff + 0.5f * s), max + new Vector2(1f * s, dyOff + 2f * s),
            ImGui.GetColorU32(WithAlpha(baseCol, a * 0.34f)), radius + 1f * s);
        draw.AddRectFilled(pos + new Vector2(0f, dyOff), max + new Vector2(0f, dyOff + 0.8f * s),
            ImGui.GetColorU32(WithAlpha(baseCol, a * 0.44f)), radius);
    }

    public static void Shadow(Vector2 pos, Vector2 size, float radius, bool pressed = false, bool hovered = false) =>
        DrawSoftShadow(ImGui.GetWindowDrawList(), pos, size, radius, pressed, hovered);
}
