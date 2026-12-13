using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

internal static partial class UiTheme {
    // Each 80px cell contains a 72px monochrome icon. Keep this in atlas order.
    internal enum Glyph {
        Grid, Pair, Wave, Bars, Keyboard, Gear, Hand, Carry, Heart, Hug, Link, Fight,
        Phone, Feather, Stop, Expand, Check, Close, Minus, Adjust, Shield, Shirt, Walk, Speaker,
        Plug, Copy, Search, Plus, More, Help, Right, Down, Rotate, Pause, Play, Person,
        Star, Mouse, Saved, Trash, Missing,
    }

    internal static Glyph Artwork(FontAwesomeIcon icon) => icon switch {
        FontAwesomeIcon.HandHoldingHeart or FontAwesomeIcon.HandPaper => Glyph.Hand,
        FontAwesomeIcon.PeopleCarry or FontAwesomeIcon.HandsHelping => Glyph.Carry,
        FontAwesomeIcon.Heart or FontAwesomeIcon.Kiss => Glyph.Heart,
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
        var corner = Vector2.Round(center - size / 2);
        draw.AddImage(handle, corner, corner + Vector2.Round(size), source / 1024, (source + extent) / 1024, ImGui.GetColorU32(tint));
        return true;
    }

    public static bool GlyphAt(ImDrawListPtr draw, Vector2 center, Glyph glyph, Vector4 color, float pixels) {
        if(glyph == Glyph.Missing) return false;
        var origin = new Vector2((int)glyph % 12, (int)glyph / 12) * 80;
        return Sprite(draw, center, new Vector2(pixels), origin, new Vector2(72), color);
    }

    public static void Mascots(Vector2 center, bool banner) {
        var size = banner ? new Vector2(160, 78) : new Vector2(200, 90);
        var uv = banner ? new Vector2(CurrentDark ? 336 : 0, 690) : new Vector2(CurrentDark ? 412 : 0, 490);
        if(!Sprite(ImGui.GetWindowDrawList(), center, size * Scale, uv, size * 2, Vector4.One))
            Cat(center, 60 * Scale, CurrentDark, true);
    }

    // Stretch only the flat portions of the shadow. Corners keep their original blur radius.
    public static void Shadow(Vector2 pos, Vector2 size, float radius, bool pressed = false, bool hovered = false) {
        if(pressed || size.X < 1 || size.Y < 1 || !TryGetAtlas(out var handle)) return;
        var s = Scale;
        var pad = 9 * s;
        var slice = radius < 12 * s ? 0 : radius < 19 * s ? 1 : 2;
        var x = slice * 160;
        var dx = Math.Min(size.X * .5f, 26 * s);
        var dy = Math.Min(size.Y * .5f, 26 * s);
        pos.Y += (hovered ? 3 : 2) * s;
        Span<float> xs = stackalloc float[] { -pad, dx, size.X - dx, size.X + pad };
        Span<float> ys = stackalloc float[] { -pad, dy, size.Y - dy, size.Y + pad };
        Span<float> us = stackalloc float[] { 0, 18 + dx * 2 / s, 126 - dx * 2 / s, 144 };
        Span<float> vs = stackalloc float[] { 0, 18 + dy * 2 / s, 126 - dy * 2 / s, 144 };
        var tint = ImGui.GetColorU32(new Vector4(.14f, .06f, .14f, (CurrentDark ? .36f : .11f) * (hovered ? 1.35f : 1f)));
        var draw = ImGui.GetWindowDrawList();
        draw.PushTextureID(handle);
        for(int j = 0; j < 3; j++) for(int i = 0; i < 3; i++) {
            if(i == 1 && j == 1 || xs[i + 1] <= xs[i] || ys[j + 1] <= ys[j]) continue;
            draw.AddImage(handle, pos + new Vector2(xs[i], ys[j]), pos + new Vector2(xs[i + 1], ys[j + 1]),
                new Vector2(x + us[i], 866 + vs[j]) / 1024, new Vector2(x + us[i + 1], 866 + vs[j + 1]) / 1024, tint);
        }
        draw.PopTextureID();
    }
}
