using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal static partial class UiTheme {
    private static readonly MascotClock pairClock = new(), soloClock = new();

    internal static void StartMascotTurn(bool dark, Vector2 origin, float radius) {
        pairClock.Turn(dark, origin, radius);
        soloClock.Turn(dark, origin, radius);
    }

    internal static void AdvanceMascots(float dt) {
        pairClock.Advance(dt);
        soloClock.Advance(dt);
    }

    private static float MascotSmooth(float value) {
        var x = Math.Clamp(value, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    // The integer part names the outgoing theme. The fraction always runs forward,
    // so rapid clicks can change the destination without reversing the orbit.
    private sealed class MascotClock {
        private bool placed;
        private float phase, delay, boostLeft;
        private int goal;
        public Vector2 Center { get; private set; }
        public bool FromDark => ((int)phase & 1) != 0;
        public float Progress => phase - (int)phase;

        public void Place(Vector2 center, bool dark) {
            Center = center;
            placed = true;
            if(phase == goal) phase = goal = dark ? 1 : 0;
        }

        public void Turn(bool dark, Vector2 origin, float radius) {
            if(!placed) return;
            if(phase < goal || boostLeft > 0f) {
                delay = 0f;
                boostLeft = 0.5f;
            } else {
                // Invert the reveal's easing curve and lead the wave by 250 ms.
                var distance = Vector2.Distance(Center, origin) / MathF.Max(radius, 0.001f);
                float lo = 0f, hi = 1f;
                for(int i = 0; i < 15; i++) {
                    var mid = (lo + hi) * 0.5f;
                    if(0.34f * mid + 0.66f * MascotSmooth(mid) < distance) lo = mid;
                    else hi = mid;
                }
                delay = Math.Clamp(RevealDuration * lo - 0.25f, 0f, 0.345f);
            }
            goal = (int)phase + 1;
            if(((goal & 1) != 0) != dark) goal++;
        }

        public void Advance(float dt) {
            if(dt <= 0f) return;
            boostLeft = MathF.Max(0f, boostLeft - dt);
            if(phase == goal) return;
            var elapsed = MathF.Max(0f, dt - delay);
            delay = MathF.Max(0f, delay - dt);
            phase += elapsed * (1f + 1.06f * MascotSmooth(boostLeft / 0.2f)) / 0.66f;
            if(phase >= goal) phase = goal = goal & 1;
        }

        public float DarkAmount(float offset = 0f, float span = 0.76f) {
            var amount = MascotSmooth((Progress - offset) / span);
            return FromDark ? 1f - amount : amount;
        }
    }

    // Positions are in preview pixels relative to the banner centre. Variants use
    // the same source artwork with a blur radius tailored to their displayed size.
    private enum Charm { Star, Heart, Sun, Z, SmallStar, SmallHeart, SmallZ, LargeZ }
    private readonly record struct Ornament(float X, float Y, float Width, Charm Symbol);
    private static readonly Ornament[] pairDay = [new(0, -25, 15, Charm.Heart), new(-59, -8, 8, Charm.SmallHeart), new(57, -13, 9, Charm.SmallHeart)];
    private static readonly Ornament[] pairNight = [new(-61, -2, 10, Charm.Star), new(-48, -25, 6, Charm.SmallStar),
        new(1, -25, 10, Charm.Star), new(54, -20, 11, Charm.Star), new(63, -6, 6, Charm.SmallStar)];
    private static readonly Ornament[] soloDay = [new(-42, -12, 22, Charm.Sun)];
    private static readonly Ornament[] soloNight = [new(-41, -16, 9, Charm.Star), new(-31, -8, 5.4f, Charm.SmallStar),
        new(-45, 9, 10, Charm.Star), new(43, 10, 7, Charm.SmallStar)];
    private static readonly Vector2 mascotSheet = new(1680, 2688);

    private static void DrawMascots(ImDrawListPtr draw, ImTextureID handle, MascotClock clock, bool solo) {
        var scale = Scale;
        var center = clock.Center;
        var dark = clock.DarkAmount();
        var shadow = new Vector4((80f - 70f * dark) / 255f, (27f - 23f * dark) / 255f,
            (61f - 30f * dark) / 255f, 0.34f + 0.23f * dark);
        var bounds = (solo ? new Vector2(72, 34) : new Vector2(84, 38)) * scale;
        draw.PushClipRect(center - bounds, center + bounds, true);

        // A single set of letters behind the settings cat, each on a delayed blink.
        if(solo) for(int i = 0; i < 3; i++) {
            var a = clock.DarkAmount(0.025f + i * 0.082f, 0.61f);
            var w = i == 0 ? 4.2f : i == 1 ? 6.1f : 8.5f;
            var letter = i == 0 ? Charm.SmallZ : i == 1 ? Charm.Z : Charm.LargeZ;
            SpritePart(letter, new(13 + (14 + i * 7.5f) * a, 2 - (2 + 9 * i) * a),
                w * (0.48f + 0.52f * a), -0.08f * (1 - a), a);
        }

        // build_mascots.py packs four pairs of frames per row. Restore the original
        // 400x180 crop's offset after trimming the pair to (56,24)..(336,180).
        var frame = (int)MathF.Round(dark * 63f);
        var tile = new Vector2(frame % 4 * 420 + (solo ? 280 : 0), 192 + frame / 4 * 156);
        var extent = solo ? new Vector2(140, 128) : new Vector2(280, 156);
        var pixel = (solo ? new Vector2(0.4f) : new Vector2(150f / 400f, 68f / 180f)) * scale;
        var min = center - (solo ? new Vector2(70, 64) : new Vector2(144, 66)) * pixel;
        var max = min + extent * pixel;
        var mask = new Vector2(solo ? 312 : 0, 0);
        var offset = new Vector2(0, 2.15f * scale);
        draw.AddImage(handle, min + offset - pixel * 16, max + offset + pixel * 16,
            mask / mascotSheet, (mask + extent + new Vector2(32)) / mascotSheet,
            ImGui.GetColorU32(shadow with { W = shadow.W - 0.05f }));
        draw.AddImage(handle, min, max, tile / mascotSheet, (tile + extent) / mascotSheet, ImGui.GetColorU32(Vector4.One));
        Orbit(clock.FromDark, false);
        Orbit(!clock.FromDark, true);
        draw.PopClipRect();

        void Orbit(bool night, bool incoming) {
            var parts = solo ? night ? soloNight : soloDay : night ? pairNight : pairDay;
            var axes = solo ? new Vector2(51, 23) : new Vector2(70, 26);
            for(int i = 0; i < parts.Length; i++) {
                var part = parts[i];
                var p = clock.Progress - i * 0.023f;
                var fraction = MascotSmooth((p - 0.135f) / 0.48f);
                var a = incoming ? fraction : 1 - fraction;
                if(a < 0.002f) continue;
                var motion = incoming ? MascotSmooth((p - 0.03f) / 0.83f) : MascotSmooth(p / 0.68f);
                var theta = incoming ? -1.42f * (1 - motion) : 1.48f * motion;
                var size = 0.66f + 0.34f * a + (incoming ? 0.09f * MathF.Sin(motion * MathF.PI) : 0);
                // Rotate in unit-circle coordinates, then scale back to the banner ellipse.
                var v = new Vector2(part.X, part.Y) / axes;
                var pos = Vector2.Transform(v, Matrix3x2.CreateRotation(theta)) * axes * (0.88f + 0.12f * a);
                SpritePart(part.Symbol, pos, part.Width * size, theta * 1.7f, a);
            }
        }

        void SpritePart(Charm symbol, Vector2 pos, float width, float angle, float opacity) {
            if(opacity <= 0.001f) return;
            var (source, ratio) = symbol switch {
                Charm.Star or Charm.SmallStar => (new Vector2(25, 28), 1.12f),
                Charm.Heart or Charm.SmallHeart => (new Vector2(38, 35), 0.92f),
                Charm.Sun => (new Vector2(60, 57), 0.95f),
                _ => (new Vector2(27, 32), 1.18f),
            };
            var padded = source + new Vector2(32);
            var half = new Vector2(1, ratio) * (width * scale * 0.5f) * padded / source;
            var (sn, cs) = MathF.SinCos(angle);
            var x = new Vector2(cs, sn) * half.X;
            var y = new Vector2(-sn, cs) * half.Y;
            var at = center + pos * scale;
            var uv = new Vector2(484 + 96 * (int)symbol, 0);
            Quad(at + new Vector2(0, 1.15f * scale), uv + new Vector2(0, 96), shadow with { W = shadow.W * opacity });
            Quad(at, uv, new Vector4(1, 1, 1, opacity));

            void Quad(Vector2 point, Vector2 start, Vector4 tint) {
                var a = start / mascotSheet;
                var b = (start + padded) / mascotSheet;
                draw.AddImageQuad(handle, point - x - y, point + x - y, point + x + y, point - x + y,
                    a, new(b.X, a.Y), b, new(a.X, b.Y), ImGui.GetColorU32(tint));
            }
        }
    }
}
