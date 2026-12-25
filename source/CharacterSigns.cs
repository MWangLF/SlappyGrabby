using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal PanelWindow signsWindow = null!;
    // ID 13 is retired. Never interpret a sign from an older client as a new one.
    private enum Gesture {
        None, Wave, Peace, ThumbsUp, Horns, NumberOne, HighFive, Rock, FistPump, MiddleFinger, Heart, Diamond, Prayer,
        InAndOut = 14, MouthStroke, LipTease, LipV,
        Salute, FingerGuns, Point, Okay, CrossedFingers, ThumbsDown,
        FingerHeart, CallMe, Shush, Thinking, Facepalm, ChefKiss, Beckon, BlowKiss, PinkyPromise,
        CrossedArms, CatPaws, BunnyEars, Watching, Frame, Shrug, Tiny, Money, Gasp, CheekHook,
        // Internal finger keyframes, never received as a user selection.
        Hook, Rub, Catch, PinkyHook, ThumbPress, Slap, ThumbGuard, ThumbPinned
    }
    private static readonly string[] GestureNames = ["无", "挥手", "比耶", "竖大拇指", "摇滚角", "其实呢", "击掌", "摇滚手势", "挥拳欢呼",
        "竖中指", "比心", "菱形手势", "合十祈祷", "", "进出", "口前撸动", "轻点下唇", "唇前 V 字",
        "敬礼", "手指枪", "指向", "OK", "手指交叉", "倒竖拇指",
        "比小心心", "打电话", "嘘", "思考", "捂脸", "绝妙一吻", "勾手", "飞吻", "拉钩",
        "抱臂", "猫爪", "兔耳", "盯着你", "取景框", "耸肩", "一点点", "数钱", "捂嘴惊呼", "扯脸颊"];
    private static bool PairedSign(Gesture kind) => kind is Gesture.Heart or Gesture.Diamond or Gesture.Prayer or Gesture.InAndOut
        or Gesture.CrossedArms or Gesture.CatPaws or Gesture.BunnyEars or Gesture.Frame or Gesture.Shrug;
    // (not ready yet: the dev's only - red in the lists)
    private static bool DevOnlySign(Gesture kind) => kind is Gesture.BlowKiss or Gesture.ChefKiss or Gesture.FingerHeart or Gesture.CrossedArms
        or Gesture.Money or Gesture.HighFive or Gesture.CallMe or Gesture.Thinking;
    private static bool DevOnlyDuo(DuoKind kind) => kind is DuoKind.HighFive or DuoKind.Double or DuoKind.Secret or DuoKind.Mirror
        or DuoKind.Clap or DuoKind.Thumb or DuoKind.Kiss or DuoKind.Forehead;
    internal static readonly Vector4 DevOnlyRed = new(.62f, .14f, .16f, 1);
    private static Dalamud.Interface.FontAwesomeIcon SignIcon(Gesture kind) => kind switch {
        Gesture.Wave => Dalamud.Interface.FontAwesomeIcon.HandPaper, Gesture.Peace => Dalamud.Interface.FontAwesomeIcon.HandPeace,
        Gesture.ThumbsUp => Dalamud.Interface.FontAwesomeIcon.ThumbsUp, Gesture.Horns => Dalamud.Interface.FontAwesomeIcon.Guitar,
        Gesture.NumberOne => Dalamud.Interface.FontAwesomeIcon.HandPointUp, Gesture.HighFive => Dalamud.Interface.FontAwesomeIcon.Hands,
        Gesture.Rock => Dalamud.Interface.FontAwesomeIcon.HandRock, Gesture.FistPump => Dalamud.Interface.FontAwesomeIcon.FistRaised,
        Gesture.MiddleFinger => Dalamud.Interface.FontAwesomeIcon.HandMiddleFinger, Gesture.Heart => Dalamud.Interface.FontAwesomeIcon.Heart,
        Gesture.Diamond => Dalamud.Interface.FontAwesomeIcon.Gem, Gesture.Prayer => Dalamud.Interface.FontAwesomeIcon.PrayingHands,
        Gesture.InAndOut => Dalamud.Interface.FontAwesomeIcon.HandPointRight, Gesture.MouthStroke => Dalamud.Interface.FontAwesomeIcon.HandHolding,
        Gesture.LipTease => Dalamud.Interface.FontAwesomeIcon.Kiss, Gesture.LipV => Dalamud.Interface.FontAwesomeIcon.HandScissors,
        Gesture.Salute => Dalamud.Interface.FontAwesomeIcon.Medal, Gesture.FingerGuns => Dalamud.Interface.FontAwesomeIcon.Crosshairs,
        Gesture.Point => Dalamud.Interface.FontAwesomeIcon.HandPointer, Gesture.Okay => Dalamud.Interface.FontAwesomeIcon.CheckCircle,
        Gesture.CrossedFingers => Dalamud.Interface.FontAwesomeIcon.HandSpock, Gesture.ThumbsDown => Dalamud.Interface.FontAwesomeIcon.ThumbsDown,
        Gesture.FingerHeart => Dalamud.Interface.FontAwesomeIcon.Heart, Gesture.CallMe => Dalamud.Interface.FontAwesomeIcon.Phone,
        Gesture.Shush => Dalamud.Interface.FontAwesomeIcon.VolumeMute, Gesture.Thinking => Dalamud.Interface.FontAwesomeIcon.Lightbulb,
        Gesture.Facepalm => Dalamud.Interface.FontAwesomeIcon.Tired, Gesture.ChefKiss => Dalamud.Interface.FontAwesomeIcon.Utensils,
        Gesture.Beckon => Dalamud.Interface.FontAwesomeIcon.HandPointLeft, Gesture.BlowKiss => Dalamud.Interface.FontAwesomeIcon.KissWinkHeart,
        Gesture.PinkyPromise => Dalamud.Interface.FontAwesomeIcon.Handshake, Gesture.CrossedArms => Dalamud.Interface.FontAwesomeIcon.Times,
        Gesture.CatPaws => Dalamud.Interface.FontAwesomeIcon.Paw, Gesture.BunnyEars => Dalamud.Interface.FontAwesomeIcon.Carrot,
        Gesture.Watching => Dalamud.Interface.FontAwesomeIcon.Eye, Gesture.Frame => Dalamud.Interface.FontAwesomeIcon.Crop,
        Gesture.Shrug => Dalamud.Interface.FontAwesomeIcon.QuestionCircle, Gesture.Tiny => Dalamud.Interface.FontAwesomeIcon.CompressArrowsAlt,
        Gesture.Money => Dalamud.Interface.FontAwesomeIcon.MoneyBillWave, Gesture.Gasp => Dalamud.Interface.FontAwesomeIcon.Surprise,
        Gesture.CheekHook => Dalamud.Interface.FontAwesomeIcon.GrinTongue, _ => Dalamud.Interface.FontAwesomeIcon.HandPaper
    };
    private bool SignShown(Gesture kind) => !DevOnlySign(kind) || IsDev();
    private static bool SuggestiveSign(Gesture kind) => kind is >= Gesture.InAndOut and <= Gesture.LipV;
    private static bool SignAllowed(nint actor, Gesture kind) {
        if(!SuggestiveSign(kind)) return true;
        if(actor == 0 || LalaGuard(actor)) return false;
        var rig = DrawnRace(actor, out _);
        return rig is >= 101 and <= 1801 && rig % 100 == 1;
    }

    // Session pose, independent of the selfie hand. One immutable selection is
    // shared by the UI, sync and bone update. Sides: 1 left, 2 right, 3 both.
    private sealed record SignChoice(Gesture Kind = Gesture.None, int Sides = 2, bool Animate = true,
        float Height = 0, float Width = 0, float Reach = 0, float Tilt = 0, bool Face = true, bool Tongue = true) {
        public DuoPose? Duo { get; init; }
        public float? MirrorTime { get; init; }
        public int ActiveSides => Duo?.Sides ?? (PairedSign(Kind) ? 3 : Sides);
    }
    private volatile SignChoice characterSign = new();

    private static string CharacterSignState(SignChoice s) => s.Kind == Gesture.None ? string.Empty :
        FormattableString.Invariant($",\"hsg\":[{(int)s.Kind},{s.ActiveSides},{(s.Animate ? 1 : 0)},{s.Height:0.#},{s.Width:0.#},{s.Reach:0.#},{s.Tilt:0.#}]") +
        (s.Face ? (SuggestiveSign(s.Kind) && s.Tongue ? ",\"hsgf\":3" : ",\"hsgf\":1") : "");

    private static SignChoice? ReadCharacterSign(JsonElement d) {
        if(!d.TryGetProperty("hsg", out var a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() != 7 ||
           !a[0].NumInt32(out var id) || id < 1 || id >= GestureNames.Length || GestureNames[id].Length == 0 ||
           !a[1].NumInt32(out var sides) || sides is < 1 or > 3 ||
           !a[2].NumInt32(out var motion) || motion is < 0 or > 1) return null;
        float Offset(int i, float limit) => a[i].NumSingle(out var v) && float.IsFinite(v) ? Math.Clamp(v, -limit, limit) : 0;
        // Old packets carry only the hand pose. Never add a face on their behalf.
        var face = d.TryGetProperty("hsgf", out var flags) &&
            flags.NumInt32(out var value) && value is 1 or 3 ? value : 0;
        return new((Gesture)id, sides, motion == 1, Offset(3, 45), Offset(4, 30), Offset(5, 35), Offset(6, 55), face != 0, face == 3);
    }

    // Finger directions in the palm frame measured on the supplied Miqo'te
    // hand. Each angle is absolute, so the two-joint game hand and optional
    // third finger joints share the same knuckle and middle segment pose.
    private static float[] GestureShape(Gesture kind, int side) {
        var shape = new float[14 * 6];
        void Joint(int j, Vector3 dir, Vector3 across) {
            dir = Vector3.Normalize(dir);
            across = Vector3.Normalize(across - dir * Vector3.Dot(across, dir));
            var i = j * 6;
            shape[i] = dir.X; shape[i+1] = dir.Y; shape[i+2] = dir.Z;
            shape[i+3] = across.X; shape[i+4] = across.Y; shape[i+5] = across.Z;
        }
        void Finger(int start, float spread, float knuckle, float middle, float tip) {
            var a = spread * MathF.PI / 180;
            var ray = new Vector3(MathF.Cos(a), 0, MathF.Sin(a));
            var across = new Vector3(ray.Z, 0, -ray.X);
            Vector3 Curl(float degrees) {
                var b = degrees * MathF.PI / 180;
                return MathF.Cos(b) * ray + MathF.Sin(b) * Vector3.UnitY;
            }
            Joint(start, Curl(knuckle), across);
            Joint(start + 1, Curl(middle), across);
            Joint(start + 2, Curl(tip), across);
        }
        // The stock mesh only weights A and B. Close the fist with those
        // joints alone, converging the knuckles slightly across the palm.
        void Fold(int start, float curl, float inward, float fold) {
            Vector3 Way(float degrees, float spread = 0) {
                var rad = degrees * MathF.PI / 180;
                return new(MathF.Cos(rad), MathF.Sin(rad), MathF.Sin(spread * MathF.PI / 180));
            }
            Joint(start, Way(curl, inward), -Vector3.UnitZ);
            Joint(start + 1, Way(fold), -Vector3.UnitZ);
            Joint(start + 2, Way(fold + 26), -Vector3.UnitZ);
        }
        Fold(2, 81, 7, 191);
        Fold(5, 85, 2.5f, 192);
        Fold(8, 89, -4, 194);
        Fold(11, 92, -9, 198);
        var thumb = new Vector3(.69f, .69f, .24f);
        var end = new Vector3(.31f, .09f, .95f);
        void Open(float spread, float curl) {
            Finger(2, 4 - 15 * spread, curl, curl + 3, curl + 5);
            Finger(5, 1 - 3 * spread, curl + 1, curl + 4, curl + 6);
            Finger(8, -2 + 10 * spread, curl + 3, curl + 8, curl + 10);
            Finger(11, -5 + 23 * spread, curl + 5, curl + 10, curl + 14);
            thumb = new(.89f,.15f,-.21f-.58f*spread);
            end = new(.95f,.06f,-.1f-.4f*spread);
        }
        switch(kind) {
            case Gesture.Salute: Open(0, -3); break;
            case Gesture.FingerGuns:
            case Gesture.Frame:
                Finger(2, 0, 0, 1, 2);
                if(kind == Gesture.FingerGuns) Finger(5, -2, 1, 3, 5);
                thumb = new(.18f,.12f,-.98f); end = new(.06f,.01f,-1); break;
            case Gesture.Point:
            case Gesture.Shush:
                Finger(2, 0, 0, 1, 3);
                if(kind == Gesture.Shush) {
                    Finger(5, 3, 59, 146, 164);
                    Finger(8, 3, 68, 153, 170);
                    Finger(11, 6, 74, 160, 178);
                    thumb = new(.79f,.58f,.16f); end = new(.28f,.22f,.93f);
                }
                break;
            case Gesture.Okay:
                // Present the ring edge-on to the palm, fanning the other three fingers away.
                Finger(2, 0, 40, 123, 142);
                Finger(5, 5, -6, 0, 4); Finger(8, 16, -4, 3, 7); Finger(11, 30, 0, 8, 12);
                Joint(0, new(.74f,.65f,.04f), new(.05f,0,-1));
                Joint(1, new(.99f,.14f,.08f), new(.05f,0,-1));
                return shape;
            case Gesture.CrossedFingers:
                Finger(2, 14, 11, 6, 3); Finger(5, -15, -12, 0, 5); break;
            case Gesture.ThumbsDown:
                thumb = new(.19f,.19f,-.97f); end = new(.08f,.03f,-1); break;
            case Gesture.FingerHeart:
                Finger(2, -29, 66, 59, 65);
                thumb = new(.97f,.25f,.04f); end = new(.86f,.02f,.57f); break;
            case Gesture.CallMe:
                Finger(11, 50, 7, 12, 16); thumb = new(.26f,.09f,-1); end = new(.21f,0,-1); break;
            case Gesture.CheekHook:
                Finger(2, 0, 18, 78, 105);
                Finger(5, 5, 56, 144, 164); Finger(8, 6, 63, 154, 172); Finger(11, 8, 70, 161, 181);
                thumb = new(.8f,.49f,-.3f); end = new(.89f,.43f,.12f); break;
            case Gesture.Thinking:
                Finger(2, -7, 7, 21, 33); thumb = new(.48f,.33f,-.87f); end = new(.53f,.12f,-.84f); break;
            case Gesture.Facepalm: Open(.38f, 7); break;
            case Gesture.Gasp: Open(.08f, 8); break;
            case Gesture.Shrug: Open(.47f, 9); break;
            case Gesture.CrossedArms: Open(.18f, 14); break;
            case Gesture.BlowKiss: Open(.09f, 3); break;
            case Gesture.Catch: Open(.26f, 35); thumb = new(.6f,.68f,-.29f); break;
            case Gesture.ChefKiss:
                Finger(2, 2, 39, 93, 110); Finger(5, -7, 42, 99, 116);
                Finger(8, -18, 46, 99, 120); Finger(11, -29, 48, 105, 121);
                thumb = new(.77f,.61f,.19f); end = new(.93f,.27f,.26f); break;
            case Gesture.Beckon: Finger(2, 0, 12, 38, 50); break;
            case Gesture.Hook: Finger(2, 0, 62, 155, 181); break;
            case Gesture.PinkyPromise: Finger(11, 12, 4, 8, 12); break;
            case Gesture.PinkyHook: Finger(11, 17, 15, 103, 134); break;
            case Gesture.ThumbGuard:
            case Gesture.ThumbPress:
            case Gesture.ThumbPinned:
                // Grip the other hand with the curled fingers. Keep the nail roll
                // consistent across all three keys, including the horizontal pin.
                for(int j = 2; j < 14; j += 3) Finger(j, 0, 58, 153, 182);
                var (baseDir, tipDir) = kind switch {
                    Gesture.ThumbGuard => (new Vector3(.69f,.18f,-.73f), new Vector3(.49f,.12f,-.86f)),
                    Gesture.ThumbPress => (new Vector3(.69f,.46f,-.56f), new Vector3(.37f,.85f,.37f)),
                    _ => (new Vector3(.89f,.45f,-.09f), new Vector3(.96f,.25f,.12f))
                };
                Joint(0,baseDir,new(-.57f,.18f,-.82f));
                Joint(1,tipDir,new(-.57f,.18f,-.82f));
                return shape;
            case Gesture.Slap:
                // Open the gaps between fingers while keeping the same contact
                // plane as Prayer. The thumb stays behind the striking surface.
                Finger(2,-8,-3,-14,-14); Finger(5,-1,-6,-16,-16);
                Finger(8,6,-9,-14,-14); Finger(11,13,-10,-15,-15);
                Joint(0,new(.81f,-.12f,-.57f),new(-.35f,-.28f,-.92f));
                Joint(1,new(.91f,-.07f,-.39f),new(-.35f,-.28f,-.92f));
                return shape;
            case Gesture.CatPaws: Open(.12f, 38);
                for(int j=2;j<=11;j+=3) Finger(j, 2-j*.5f, 38+j, 126+j, 153+j);
                thumb = new(.75f,.61f,.22f); end = new(.77f,.1f,.64f); break;
            case Gesture.BunnyEars:
                Finger(2,-13,0,4,7); Finger(5,10,1,6,9); break;
            case Gesture.Watching:
                Finger(2,-9,0,0,1); Finger(5,9,0,0,1); break;
            case Gesture.Tiny:
                Finger(2,-3,31,104,121);
                thumb = new(.78f,.62f,.02f); end = new(.98f,.15f,.03f); break;
            case Gesture.Money:
            case Gesture.Rub:
                Finger(2, 1, 32, 63, 85); Finger(5,-3,39,74,96);
                thumb = kind == Gesture.Rub ? new(.72f,.68f,.18f) : new(.86f,.48f,.06f);
                end = kind == Gesture.Rub ? new(.47f,-.05f,.88f) : new(.92f,.04f,.39f); break;
            case Gesture.Wave:
            case Gesture.HighFive:
                var spread = kind == Gesture.Wave ? .65f : 1f;
                Finger(2, -13 * spread, 3, 6, 9);
                Finger(5, -2 * spread, 1, 4, 6);
                Finger(8, 9 * spread, 4, 8, 12);
                Finger(11, 24 * spread, 8, 14, 19);
                thumb = new(.69f, .21f, -.7f);
                end = new(.79f, .06f, -.61f);
                break;
            case Gesture.Peace:
                Finger(2, -16, 1, 4, 6);
                Finger(5, 14, 0, 3, 7);
                thumb = new(.67f, .65f, .39f);
                break;
            case Gesture.Horns:
                Finger(2, -11, 1, 5, 9);
                Finger(11, 22, 4, 7, 11);
                break;
            case Gesture.NumberOne:
                Finger(2, -5, 0, 2, 5);
                break;
            case Gesture.Rock:
                Finger(11, 32, 4, 8, 13);
                thumb = new(.29f, .14f, -.95f);
                end = new(.24f, .03f, -.97f);
                break;
            case Gesture.ThumbsUp:
                thumb = new(.30f, .24f, -.93f);
                end = new(.12f, .03f, -.99f);
                break;
            case Gesture.MiddleFinger:
                // Leave the two knuckles beside the middle finger raised
                // while folding the fingertips back against the palm.
                Finger(2, -2, 72, 194, 217);
                Finger(5, -1, -4, 1, 6);
                Finger(8, 2, 74, 198, 219);
                Finger(11, 4, 87, 201, 220);
                thumb = new(.72f, .69f, .08f);
                end = new(.39f, .06f, .92f);
                break;
            case Gesture.Heart:
                Finger(2, 0, 43, 114, 132);
                Finger(5, 0, 45, 119, 134);
                Finger(8, 0, 48, 119, 136);
                Finger(11, 0, 49, 116, 137);
                Joint(0, new(.06f, .96f, .08f), -Vector3.UnitZ);
                Joint(1, new(.02f, .98f, .12f), -Vector3.UnitZ);
                return shape;
            case Gesture.Diamond:
                Finger(2, -3, 1, 3, 7);
                Finger(5, 5, 4, 9, 12);
                Finger(8, 13, 7, 12, 16);
                Finger(11, 22, 10, 15, 20);
                thumb = new(.14f, .12f, -.985f);
                end = new(.12f, .04f, -1);
                break;
            case Gesture.Prayer:
                // The palms slope from the thumb pad to the little finger.
                // Counter the wrist tilt so the finger pads lie flat together.
                Finger(2, 6, -3.25f, -16.25f, -16.25f);
                Finger(5, 2, -6.5f, -16, -16);
                Finger(8, -3.5f, -8.5f, -12.25f, -12.25f);
                Finger(11, -9.5f, -6, -13, -13);
                Joint(0, new(.96f, -.119f, -.22f), new(-.35f, -.28f, -.92f));
                Joint(1, new(.99f, -.134f, -.08f), new(-.35f, -.28f, -.92f));
                return shape;
            case Gesture.InAndOut when side == 0:
                // Bring the index pad to the thumb without closing the loop.
                Finger(2, 0, 40, 123, 142);
                Finger(5, 5, 4, 11, 16);
                Finger(8, 15, 9, 16, 24);
                Finger(11, 25, 16, 22, 30);
                Joint(0, new(.74f, .65f, .04f), new(.05f, 0, -1));
                Joint(1, new(.99f, .14f, .08f), new(.05f, 0, -1));
                return shape;
            case Gesture.InAndOut:
                Finger(2, 0, 0, 0, 0);
                break;
            case Gesture.MouthStroke:
                Finger(2, 0, 57, 149, 176);
                Finger(5, 0, 60, 152, 180);
                Finger(8, 0, 61, 154, 181);
                Finger(11, 0, 65, 161, 185);
                thumb = new(.71f, .69f, .08f);
                end = new(.6f, .02f, .8f);
                break;
            case Gesture.LipTease:
                Finger(2, -3, 4, 14, 19);
                Finger(5, 3, 39, 93, 113);
                Finger(8, 7, 52, 111, 130);
                Finger(11, 11, 61, 122, 141);
                thumb = new(.89f, .45f, -.09f);
                end = new(.85f, .43f, .31f);
                break;
            case Gesture.LipV:
                Finger(2, -18, 2, 5, 8);
                Finger(5, 18, 1, 4, 7);
                thumb = new(.71f, .58f, .39f);
                break;
        }
        // Rolling a thumb into opposition turns its nail toward the camera.
        var thumbAcross = thumb.Z < 0 ? new Vector3(-.84f, -.47f, -.42f) : new Vector3(.27f, .28f, -.92f);
        Joint(0, thumb, thumbAcross);
        Joint(1, end, thumbAcross);
        return shape;
    }

    // Targets are wrist offsets from the animated shoulder as fractions of
    // arm reach. +X goes out from the body on either side. +Z goes forward.
    private readonly record struct SignTarget(Vector3 Offset, float Tilt, float Turn, float Pitch, float Travel = 0);
    private static SignTarget GestureTarget(SignChoice s, float time) {
        // Short gestures separated by a quiet hold. The hand drifts only
        // a few millimetres between them. The chest supplies the larger motion.
        float Phrase(float cycle, float duration, float turns) {
            var t = time % cycle / duration;
            if(!s.Animate || t >= 1) return 0;
            var envelope = MathF.Sin(t * MathF.PI);
            return envelope * envelope * MathF.Sin(t * MathF.Tau * turns);
        }
        var wave = Phrase(5.8f, 2.45f, 2.15f);
        var sway = s.Animate ? .65f * MathF.Sin(time * 1.18f) + .35f * MathF.Sin(time * 1.93f) : 0f;
        var pump = Phrase(6.7f, 1.85f, 1.28f);
        if(s.Kind >= Gesture.Salute) return SocialTarget(s, time, sway);
        if(SuggestiveSign(s.Kind)) {
            var rate = s.Kind switch { Gesture.InAndOut => .73f, Gesture.MouthStroke => .94f, Gesture.LipTease => .32f, _ => .21f };
            var travel = s.Animate ? MathF.Sin(time * MathF.Tau * rate + .38f * sway) : 0f;
            return new(new(s.Width * .01f, s.Height * .01f, s.Reach * .01f), s.Tilt, 0, 0, travel);
        }
        if(PairedSign(s.Kind)) {
            // Half-width in palm lengths, relative to the same chest centre
            // on both sides. A tilt rotates the whole sign around the X axis.
            SignTarget pair = s.Kind switch {
                Gesture.Heart => new(new(1.325f, -.11f, .65f), -30, -90, 0),
                Gesture.Diamond => new(new(1.395f, -.15f, .68f), -33.5f, 0, 0),
                Gesture.Prayer => new(new(.497f, -.18f, .54f), -16.5f, -99.5f, 0),
                _ => default
            };
            var half = pair.Offset.X + s.Width / 100f;
            var y = pair.Offset.Y + s.Height * .01f + .006f * sway;
            var z = Math.Clamp(pair.Offset.Z + s.Reach * .01f, .44f, .86f);
            // Stay inside the reach of both arms even with the sign raised.
            z = MathF.Min(z, MathF.Sqrt(.84f * .84f - y * y));
            return new(new(half, y, z), pair.Tilt, pair.Turn, Math.Clamp(s.Tilt, -35f, 35f));
        }
        SignTarget t = s.Kind switch {
            Gesture.Wave => new(new(.29f + .025f * wave, .27f, .32f), -9 + 12 * wave, -9, 3),
            Gesture.Peace => new(new(.115f, .18f, .38f), -10 + 1.4f * sway, -12, 4),
            Gesture.ThumbsUp => new(new(.11f, .045f, .72f), 1, -88, 78),
            Gesture.Horns => new(new(.24f, .39f, .34f), -12 + 1.8f * sway, -6, 5),
            Gesture.NumberOne => new(new(.26f, .24f, .38f), -7 + 1.5f * sway, -25, 4),
            Gesture.HighFive => new(new(.35f, .51f, .52f + .008f * sway), 4, -10, 5),
            Gesture.Rock => new(new(.22f, .105f, .43f), -20 + 6 * Phrase(5.1f, 2.1f, 1.8f), -20, 7),
            Gesture.FistPump => new(new(.28f, .50f + .11f * pump, .29f), -12, -43, 4),
            Gesture.MiddleFinger => new(new(.045f, .08f, .55f), -7 + .85f * sway, 173, 13 + 1.5f * sway),
            _ => default
        };
        var v = t.Offset + new Vector3(s.Width, s.Height, s.Reach) * .01f;
        v.X = MathF.Max(-.06f, v.X);
        v.Y += .006f * sway;
        v.Z = MathF.Max(.19f, v.Z);
        if(v.LengthSquared() > .96f * .96f) v = Vector3.Normalize(v) * .96f;
        return new(v, t.Tilt + s.Tilt, t.Turn, t.Pitch);
    }

    // Measure the contact point in the same palm frame as GestureShape.
    // Solve back to the wrist so changing the angle doesn't break contact.
    private static (Vector3 Wrist, Vector3 Fingers, Vector3 Palm, Vector3 Contact) CloseSignGoal(
        SignArm arm, float reach, float hand, Vector3 chest, Quaternion body, Vector3 lips, Quaternion head, bool lowerLip = false) {
        var place = arm.Place;
        var side = arm.Side == 0 ? 1f : -1f;
        var travel = arm.Travel;
        var kind = arm.Choice.Kind;
        Vector3 target, fingers, palm, contact;
        if(kind == Gesture.InAndOut) {
            // Both hands solve against one opening. The left thumb meets
            // the index, the right index travels along the opening's axis.
            var yaw = body * Degrees(Vector3.UnitY, -42 - .55f * place.Tilt);
            var axis = Vector3.Transform(Vector3.UnitX, yaw);
            var normal = Vector3.Transform(Vector3.UnitZ, yaw);
            var height = .14f + place.Up * .64f;
            var forward = .69f + place.Dist * .46f;
            target = chest + Vector3.Transform(new Vector3(.045f, height, forward) * reach, body);
            if(arm.Side == 0) {
                var ring = yaw * Degrees(Vector3.UnitX, 19);
                fingers = Vector3.Transform(Vector3.UnitY, ring);
                palm = Vector3.Transform(Vector3.UnitZ, ring);
                contact = new(1.01f, .385f, -.239f);
            } else {
                fingers = axis;
                palm = -normal;
                contact = new(1.83f - .37f * travel + place.Side, .04f, -.232f);
            }
        } else {
            // Follow the head and the same calibrated lip point as kissing.
            var tilt = Degrees(Vector3.UnitZ, -side * place.Tilt);
            var apart = arm.Choice.ActiveSides == 3 ? .94f : 0f;
            var offset = new Vector3(side * (apart + place.Side * 2), place.Up * 2, place.Dist * 2);
            if(kind == Gesture.MouthStroke) {
                var grip = head * tilt * Degrees(Vector3.UnitX, 22);
                fingers = Vector3.Transform(Vector3.UnitY, grip);
                palm = Vector3.Transform(-side * Vector3.UnitX, grip);
                contact = new(.89f, .32f, .10f);
                var along = Vector3.Transform(Vector3.UnitZ, grip);
                target = lips + (Vector3.Transform(offset, head) + along * (1.55f + .61f * travel)) * hand;
            } else {
                var v = kind == Gesture.LipV;
                var frame = head * tilt * Degrees(Vector3.UnitZ, side * (v ? 9 : 18)) * Degrees(Vector3.UnitX, v ? -13 : -23);
                fingers = Vector3.Transform(Vector3.UnitY, frame);
                palm = Vector3.Transform(-Vector3.UnitZ, frame);
                contact = v ? new(1.56f, .067f, -.12f) : new(1.98f, .18f, -.28f);
                offset += v ? new Vector3(0, .08f * travel, .35f)
                            : new Vector3(side * .065f, lowerLip ? 0f : -.082f, .119f + .004f * travel);
                target = lips + Vector3.Transform(offset * hand, head);
            }
        }
        var little = -side * Vector3.Cross(palm, fingers);
        var wrist = target - (contact.X * fingers + contact.Y * palm + contact.Z * little) * hand;
        return (wrist, fingers, palm, target);
    }

    // Keep the elbow below the raised fist and let the forearm carry the
    // inward tilt. Other signs keep their usual space beside the torso.
    private static Vector3 SignElbowPole(Gesture kind, float outward) {
        switch(kind) {
            case Gesture.Salute: return new(1.65f * outward, -.12f, -.28f);
            case Gesture.CallMe: return new(.94f * outward, -1, -.32f);
            case Gesture.Shush:
            case Gesture.CheekHook: return new(.19f * outward, -1, .32f);
            case Gesture.Thinking: return new(.49f * outward, -1, .48f);
            case Gesture.BunnyEars: return new(.25f * outward, -1, -.08f);
            case Gesture.Shrug: return new(.33f * outward, -1, .45f);
            case Gesture.Frame: return new(1.2f * outward, -.7f, .06f);
            case Gesture.Watching:
            case Gesture.BlowKiss:
            case Gesture.ChefKiss: return new(.39f * outward, -1, .56f);
        }
        var width = kind == Gesture.MiddleFinger ? .24f : PairedSign(kind) ? 1f : .6f;
        return new(outward * width, -1, .14f);
    }

    // Rotate the collarbone in the chest frame. Keep the requested wrist
    // position fixed while solving from the new shoulder socket.
    private static Quaternion SignShoulder(float height, float forward, float outward, bool paired) {
        var lift = 31f * SmoothStep(Math.Clamp((height + .20f) / 1.08f, 0f, 1f));
        var reach = (paired ? 6f : 0f) + 10f * SmoothStep(Math.Clamp((forward - .25f) / .64f, 0f, 1f));
        return Degrees(Vector3.UnitY, -outward * reach) * Degrees(Vector3.UnitZ, outward * lift);
    }

    private sealed class SignArm(int side, SignChoice choice) {
        public ActorOne? PreviewActor;
        public readonly int Side = side;
        public readonly HandHold Wrist = new() { Side = side };
        public readonly float[] Shape = GestureShape(choice.Kind, side);
        private readonly float[] startShape = GestureShape(choice.Kind, side);
        private readonly float[]? accentShape = AccentShape(choice.Kind, side);
        public SignChoice Choice = choice;
        public readonly SignPlace Place = new();
        public float Pitch, Weight, Time, Travel;
        public readonly ArmRise Rise = new();              // (on its own: how it goes up and down - ArmLife.cs)
        public readonly HandLife Life = new();
        public float FaceWeight, TongueWeight;
        public bool Posed;
        // (a pair's edit as it's drawn: eased toward what they last sent - SignEdit.cs)
        public SignEditData? EditShown;
        public RpEditSeen? EditSeen;
        // (a pair's sliders, and what they point at: said a few times a second too)
        private readonly SeenPoint aim = new(), sliders = new(), tilts = new();
        public Vector3 AimSeen(Vector3 at, float dt) => aim.Step(at, dt);
        public SignChoice Smoothed(SignChoice said, float dt) {
            var a = sliders.Step(new Vector3(said.Height, said.Width, said.Reach), dt);
            var b = tilts.Step(new Vector3(said.Tilt, 0, 0), dt);
            return a.X == said.Height && a.Y == said.Width && a.Z == said.Reach && b.X == said.Tilt ? said : said with { Height = a.X, Width = a.Y, Reach = a.Z, Tilt = b.X };
        }
        public long EditFrame = -1;
        // (where the wrist was put last, in the model's space, with the body's way round and the arm's length - for the
        // edit handle: SignEdit.cs)
        public Vector3 GizmoAt;
        public ArmJoints Joints;   // (as posed: for the elbow's handle)
        public PairHand Pair;   // (a two-handed sign's: before its edit - PairMove.cs)
        public readonly PlacedHand Placed = new();   // (moved by its handle: the arm that goes with it - HandPlaceArm.cs)
        public Quaternion GizmoHeading = Quaternion.Identity;
        public float GizmoLength;
        public int GizmoFrame = -100;

        public void Step(float dt, bool lowering, bool other = false) {
            var first = Weight == 0;
            // (one with a pair: both of them by the same clock)
            if(Choice.Duo != null) { Weight = Math.Clamp(Weight + dt * (lowering ? -3.4f : 2.35f), 0, 1); Rise.At = Weight; }
            else {
                // (down for another sign: quicker)
                Rise.Step(dt, !lowering, lowering ? other ? .30f : .50f : .54f);
                Weight = Rise.At;
            }
            Posed = false;
            var face = Choice.Face && !lowering;
            FaceWeight = Math.Min(Weight, Math.Clamp(FaceWeight + dt * (face ? 3f : -3.4f), 0, 1));
            TongueWeight = Math.Min(FaceWeight, Math.Clamp(TongueWeight + dt * (face && SuggestiveSign(Choice.Kind) && Choice.Tongue ? 3f : -4f), 0, 1));
            Time = Choice.MirrorTime ?? Time + dt;
            var target = GestureTarget(Choice, Time);
            var k = first ? 1f : 1 - MathF.Exp(-dt * 20);
            Place.Side += (target.Offset.X - Place.Side) * k;
            Place.Up += (target.Offset.Y - Place.Up) * k;
            Place.Dist += (target.Offset.Z - Place.Dist) * k;
            Place.Turn = target.Turn;
            Place.Tilt += (target.Tilt - Place.Tilt) * k;
            Pitch += (target.Pitch - Pitch) * k;
            Travel += (target.Travel - Travel) * k;
            if(Choice.Duo is { } duo) {
                var goal = duo.Goal(Side);
                for(int i = 0; i < Shape.Length; i++) {
                    var targetValue = goal.Shape[i];
                    if(goal.Accent != null) targetValue += (goal.Accent[i] - targetValue) * goal.Mix;
                    Shape[i] += (targetValue - Shape[i]) * k;
                }
            } else if(accentShape != null) {
                var mix = Travel;
                for(int i = 0; i < Shape.Length; i++)
                    Shape[i] = startShape[i] + (accentShape[i] - startShape[i]) * mix;
            } else if(Choice.Kind == Gesture.HighFive) startShape.CopyTo(Shape,0);
        }
    }

    private readonly Dictionary<(nint Who, int Side), SignArm> signArms = new();
    private readonly List<(nint Who, int Side)> signArmKeys = new();

    private void ApplyCharacterSigns(List<nint> recorded, float dt) {
        var self = SelfActor()?.Address ?? 0;
        var local = duoState;
        var selected = phoneUp ? PhoneSignChoice() : characterSign;
        bool HoldingPhone(nint who, RemotePlayer? remote) => who == self ? phoneUp : remote?.PhoneUp == true;
        bool Busy(nint who, int side, RemotePlayer? remote) =>
            (who == self ? FightActive || hands[side] != null :
                remote?.Fight.In == true || remote?.Hands[side] != null)
            || (who != self && remote == null && gposeHands.TryGetValue(who, out var held) && held[side] != null)
            || (HoldingPhone(who, remote) ? side == PhoneSideOf(who) : phoneWeight.ContainsKey(who)) || signWeight.ContainsKey(who)
            || leashFistPosed.ContainsKey((who, side)) || carryWeight.ContainsKey(who)
            || carryPosed.Contains(who) || carryCarriers.Contains(who) || BalloonDangles(who);
        void Want(nint who, SignChoice? choice, RemotePlayer? remote, ActorOne? actor = null) {
            if(who == 0 || choice == null || choice.Kind == Gesture.None || !ObjectAlive(who) || !SignAllowed(who, choice.Kind)) return;
            if(PairedSign(choice.Kind)) {
                // Wait for both arms to finish their previous gesture. Start
                // the new pose on the same frame so the two halves stay aligned.
                if(signArms.ContainsKey((who, 0)) != signArms.ContainsKey((who, 1))) return;
                for(var side = 0; side < 2; side++)
                    if(Busy(who, side, remote) || (signArms.TryGetValue((who, side), out var old) && old.Choice.Kind != choice.Kind))
                        return;
            }
            for(var side = 0; side < 2; side++)
                if((choice.ActiveSides & (1 << side)) != 0 && !signArms.ContainsKey((who, side)) && !Busy(who, side, remote))
                    signArms[(who, side)] = new SignArm(side, choice) { PreviewActor = actor };
        }
        BuildDuos(self, local, recorded, Busy);
        SignChoice? Request(nint who, RemotePlayer? other) {
            var sign = who == self ? selected : CrowdSign(who) ?? other?.RaisedSign;
            if(HoldingPhone(who, other))
                return sign != null && PhoneGesture(sign.Kind) && sign.ActiveSides == (1 << SignSideOf(who)) ? sign : null;
            return duoSigns.TryGetValue(who, out var active) ? active : sign;
        }
        if(config.Enabled) {
            Want(self, Request(self,null), null);
            if(local?.Preview is { Actor: var actor } && duoSigns.TryGetValue(actor.Address, out var pose))
                Want(actor.Address, pose, null, actor);
            foreach(var r in remotes.Values) Want(r.Owner, Request(r.Owner,r), r);
            foreach(var one in crowdNow) if(one.Sign.Kind != Gesture.None) { var pair = RemoteFor(one.Who); Want(one.Who, Request(one.Who, pair), pair); }
        }
        if(signArms.Count == 0) return;
        signArmKeys.Clear();
        signArmKeys.AddRange(signArms.Keys);
        foreach(var key in signArmKeys) {
            var (who, side) = key;
            var mine = who == self;
            var remote = mine ? null : RemoteFor(who);
            if(!ObjectAlive(who)) { signArms.Remove(key); continue; }
            var arm = signArms[key];
            // An actor slot can be reused while its previous gesture is fading out.
            if(arm.PreviewActor is { } owner && !PreviewActorReady(owner)) { signArms.Remove(key); continue; }
            var request = Request(who, remote);
            // Another controller owns this hand. Don't ease over its writes.
            if(Busy(who, side, remote) || !SignAllowed(who, arm.Choice.Kind)) { signArms.Remove(key); continue; }
            var lowering = !config.Enabled || request == null || request.Kind != arm.Choice.Kind || (request.ActiveSides & (1 << side)) == 0 ||
                (PairedSign(arm.Choice.Kind) && (Busy(who, 1 - side, remote) || !signArms.ContainsKey((who, 1 - side))));
            if(!lowering) arm.Choice = mine || request!.Duo != null ? request! : arm.Smoothed(request!, dt);
            arm.Step(dt, lowering, request != null);
            var done = lowering && arm.Weight <= 0;
            // (a pair's, further than the hands are posed at all or off the screen: its arm not posed - it goes on rising /
            // lowering unseen, and is where it should be when they're back in sight. Never yours, nor anyone right by you)
            if(!mine && !done && FarFromCamera(who, HandsOffBeyond)) continue;
            PoseSign(who, 0, arm.Place, arm.Shape, arm.Choice.Duo != null ? SmoothStep(arm.Weight) : arm.Rise.Share, done, arm);
            if(mine && !lowering && arm.Posed && arm.Choice.Duo != null && local is { Stage: DuoStage.Joined, Posed: false })
                local.Posed = true;
            if(done) signArms.Remove(key);
            else if(!recorded.Contains(who)) recorded.Add(who);
        }
    }

    private sealed class SignsWindow : CharacterListWindow {
        private bool pairs;
        private string gestureSearch = string.Empty, pairSearch = string.Empty;
        public SignsWindow(Plugin plugin) : base(plugin, "手势###GrabbySlappySigns", FontAwesomeIcon.HandPaper) { }

        protected override void DrawBody() {
            var s = plugin.characterSign;
            var kind = s.Kind;
            var sides = s.Sides;
            var animate = s.Animate;
            var face = s.Face;
            var tongue = s.Tongue;
            var height = s.Height;
            var width = s.Width;
            var reach = s.Reach;
            var tilt = s.Tilt;
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var wide = ContentWidth();
            var half = (wide - gap) / 2f;
            var btnH = ImGui.GetFrameHeight() * 1.18f;
            var paired = PairedSign(kind);
            // (two big ones: each hand on / off - both lit: both hands; never neither. A two-handed sign: both, as it is)
            var big = new Vector2(half, ImGui.GetFrameHeight() * 1.55f);
            bool leftOn = paired || (sides & 1) != 0, rightOn = paired || (sides & 2) != 0;
            ImGui.BeginDisabled(paired);
            if(ChoiceTile("signleft", FontAwesomeIcon.HandPointLeft, "左手", big, leftOn)) sides = leftOn ? (rightOn ? 2 : 1) : sides | 1;
            ImGui.SameLine();
            if(ChoiceTile("signright", FontAwesomeIcon.HandPointRight, "右手", big, rightOn)) sides = rightOn ? (leftOn ? 1 : 2) : sides | 2;
            ImGui.EndDisabled();
            // (three thinner ones under them)
            var thin = new Vector2((wide - gap * 2f) / 3f, btnH);
            if(ChoiceTile("signanimate", FontAwesomeIcon.Play, "动画", thin, animate)) animate = !animate;
            ImGui.SameLine();
            var keep = plugin.mainConfig.PreserveSign;
            if(ChoiceTile("signkeep", keep ? FontAwesomeIcon.Check : null, "保持手势", thin, keep, UiTheme.Success, UiTheme.Success, coloured: true)) {
                plugin.mainConfig.PreserveSign = !keep;
                plugin.Save();
            }
            if(ImGui.IsItemHovered()) PluginTip.Text("重新开启 Slappy 时恢复此手势，且在「全部停止」时保持生效。登出或卸载插件时始终会放下手。");
            ImGui.SameLine();
            if(ChoiceTile("signface", null, "联动表情", thin, face)) face = !face;
            if(ImGui.IsItemHovered()) PluginTip.Text("在放下手前使用该手势配套的表情。双人动作会在你加入时按此选项决定。");
            var config = plugin.mainConfig;
            var eyes = IdleLookFor(config.IdleFace);
            var mouth = config.IdleFaceCombine ? IdleLookFor(config.IdleFaceMouth) : null;
            if(eyes != null || mouth != null)
                DrawNoticeBanner(wide, eyes != null && mouth != null && eyes != mouth ? "组合表情生效中" : "表情生效中：" + (eyes ?? mouth)!.Style.Name,
                    "放下手会保留你的待机表情。\n请在「表情」窗口选择「无」以清除。");
            plugin.DuoStatus(wide, thin);
            var tab = new Vector2(half, btnH);
            if(ChoiceTile("gestures", FontAwesomeIcon.HandPaper, "单人手势", tab, !pairs)) pairs = false;
            ImGui.SameLine();
            if(ChoiceTile("pairemotes", FontAwesomeIcon.UserFriends, "双人动作", tab, pairs)) pairs = true;
            if(pairs && plugin.duoNote.Length > 0)
                DrawNoticeBanner(wide, "双人动作", plugin.duoNote);
            ImGui.SetNextItemWidth(wide);
            var filtered = pairs ? ImGui.InputTextWithHint("##pairsearch", "搜索...", ref pairSearch, 64)
                                 : ImGui.InputTextWithHint("##gesturesearch", "搜索...", ref gestureSearch, 64);
            var query = (pairs ? pairSearch : gestureSearch).Trim();
            bool Matches(int i) => plugin.SignShown((Gesture)i) && GestureNames[i].Contains(query, StringComparison.OrdinalIgnoreCase);

            var listH = ListHeight(7.5f * em);
            if(UiTheme.BeginScrollArea(pairs ? "##pairlist" : "##signlist", new Vector2(wide, listH), out var listInnerW, shadowPad: MathF.Round(4f * UiScale))) {
                if(filtered) ImGui.SetScrollY(0);
                var itemSize = new Vector2(MathF.Max(80f * UiScale, MathF.Floor((listInnerW - gap) / 2f)), btnH);
                if(pairs) plugin.DrawDuoMenu(itemSize, query);
                else {
                    var any = false;
                    void Group(string title, FontAwesomeIcon icon, Gesture first, Gesture last) {
                        var column = 0;
                        for(var i = (int)first; i <= (int)last; i++) {
                            if(!Matches(i)) continue;
                            if(column == 0) {
                                if(any) ImGui.Spacing();
                                any = true;
                                if(first == Gesture.InAndOut) {
                                    var reserve = 6.5f * em;
                                    DrawSubSectionHeading(title, icon, MathF.Max(40f * UiScale, listInnerW - reserve - gap));
                                    ImGui.SameLine();
                                    ImGui.BeginDisabled(!face);
                                    if(ChoiceTile("signtongue", null, "吐舌", new Vector2(reserve, btnH), tongue, UiTheme.Rose, UiTheme.Rose, coloured: true)) tongue = !tongue;
                                    ImGui.EndDisabled();
                                    if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                                        PluginTip.Text("开启「联动表情」时同时包含吐舌动作。");
                                } else DrawSubSectionHeading(title, icon, listInnerW);
                            }
                            if(column++ % 2 == 1) ImGui.SameLine();
                            var sign = (Gesture)i;
                            var picked = kind == sign;
                            var devOnly = DevOnlySign(sign);
                            var clicked = devOnly
                                ? ChoiceTile("gesture" + i, SignIcon(sign), GestureNames[i], itemSize, picked, UiTheme.Danger, UiTheme.DangerSoft, coloured: true)
                                : ChoiceTile("gesture" + i, SignIcon(sign), GestureNames[i], itemSize, picked);
                            if(clicked && plugin.quickDrag == null) kind = picked ? Gesture.None : sign;
                            plugin.QuickDragSource("sign:" + sign);
                            if(ImGui.IsItemHovered()) PluginTip.Show(GestureNames[i], sign switch {
                                Gesture.InAndOut => "双手动作：右手食指在左手圈中进出滑动。",
                                Gesture.MouthStroke => "轻握的手在嘴唇前前后移动。",
                                Gesture.LipTease => "指尖轻抵下唇。",
                                Gesture.LipV => "双指框住嘴唇。",
                                _ => null
                            }, (picked ? "放下手" : "选择手势", "左键"));
                        }
                    }

                    Group("单手", FontAwesomeIcon.HandPointer, Gesture.Wave, Gesture.MiddleFinger);
                    Group("双手", FontAwesomeIcon.Hands, Gesture.Heart, Gesture.Prayer);
                    if(SelfActor() is { } me && SignAllowed(me.Address, Gesture.InAndOut))
                        Group("挑逗", FontAwesomeIcon.Smile, Gesture.InAndOut, Gesture.LipV);
                    Group("日常", FontAwesomeIcon.Sun, Gesture.Salute, Gesture.ThumbsDown);
                    Group("表现力", FontAwesomeIcon.TheaterMasks, Gesture.FingerHeart, Gesture.PinkyPromise);
                    Group("姿态", FontAwesomeIcon.User, Gesture.CrossedArms, Gesture.CheekHook);
                    if(!any) ImGui.TextColored(UiTheme.TextMuted, "没有匹配的手势。");
                }
            }
            UiTheme.EndScrollArea();
            var footerStart = ImGui.GetCursorPosY();
            if(kind == Gesture.Point) plugin.DrawPointMode();
            else plugin.pickPoint = false;
            if(paired != PairedSign(kind) || SuggestiveSign(s.Kind) != SuggestiveSign(kind))
                height = width = reach = tilt = 0;
            DrawSubSectionHeading(kind == Gesture.None ? "位置" : plugin.HasSignEdit(kind) ? "位置 · 已自定义" : "位置 · 默认", FontAwesomeIcon.ArrowsAlt, wide);
            ImGui.TextColored(UiTheme.TextMuted, kind == Gesture.None ? "选择手势即可调整姿势。" : "将鼠标移到抬起的手或手肘上即可拖动。");
            if(kind != Gesture.None && ImGui.IsItemHovered())
                PluginTip.Show("调整姿势", "按每个手势与左右手分别保存。", ("移动", "左键拖动"), ("旋转", "右键拖动"), ("翻滚", "Shift + 右键"), ("深度", "滚轮"),
                    (PairedSign(kind) ? "双手联动" : "镜像另一只手", "Ctrl"), ("摆动手肘", "左键拖动手肘"));
            ImGui.BeginDisabled(kind == Gesture.None);
            if(UiTheme.SoftButton("sign_reset_pos", "重置位置", FontAwesomeIcon.Redo, half, btnH)) {
                height = width = reach = tilt = 0;
                plugin.ResetSignEdit(kind);
            }
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                PluginTip.Text("恢复此手势的默认手部位置。");
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(kind == Gesture.None && plugin.duoState == null);
            if(UiTheme.SoftButton("sign_lower", "放下手", FontAwesomeIcon.HandPaper, half, btnH, danger: true)) {
                plugin.duoState = null;
                if(PairedSign(kind) || SuggestiveSign(kind)) height = width = reach = tilt = 0;
                kind = Gesture.None;
            }
            ImGui.EndDisabled();
            MeasureFooter(footerStart);
            if(kind != s.Kind || sides != s.Sides || animate != s.Animate || face != s.Face || tongue != s.Tongue ||
                height != s.Height || width != s.Width || reach != s.Reach || tilt != s.Tilt)
                plugin.characterSign = new(kind, sides, animate, height, width, reach, tilt, face, tongue);
        }
    }
}
