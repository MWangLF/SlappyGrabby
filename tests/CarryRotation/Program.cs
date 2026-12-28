using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed class Config {
        public float[] CarryNudges = [], CarryTurns = [];
        public bool PurpleTheme;
    }
    private readonly Config config = new();
    private int saves;
    private void Save() => saves++;
    private sealed class RemotePlayer {
        public readonly CarrySide Carry = new();
        public nint Owner;
        public string Uid = "peer";
    }
    private readonly Dictionary<string, RemotePlayer> remotes = new();
    private readonly Dictionary<string, DateTime> carryDenied = new();
    private sealed class Actor { public nint Address; }
    private static class Objects { public static Actor? LocalPlayer => null; }
    private static bool DragsMyTail(RemotePlayer remote, nint self, bool check) => false;
    private static bool TailDragAccepted(string uid) => false;
    private static string MyIdent() => "self";
    private static string IdentOf(nint owner) => "peer";
    private static bool CarryAccepted(string uid) => false;
    private static bool LewdOk(string uid) => true;
    private static CarryOne? CarryOf(nint owner) => null;
    private static Vector3 SafeNormal(Vector3 v, Vector3 fallback) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : fallback;

    // Record slider extents and simulate edit / reset without an ImGui context.
    private const float UiScale = 1;
    private static class Dalamud { public static class Interface { public enum FontAwesomeIcon { Redo } } }
    private enum ImGuiSliderFlags { AlwaysClamp }
    private static class UiTheme {
        public static float InnerAvailWidth;
        public static Vector4 Highlight, TextSoft;
        public static bool Reset;
        public static IDisposable? Card(string id, bool dark, float pad) => null;
        public static void Label(Vector2 pos, float width, string text, Vector4 color) { }
        public static void Hint(string text) { }
        public static bool SoftButton(string id, string label, Dalamud.Interface.FontAwesomeIcon icon, float w, float h) => Reset;
        public static bool Segments(string id, string[] labels, ref int selected, float w) => false;
    }
    private static class ImGui {
        public sealed class IO { public bool KeyShift, KeyAlt; }
        public static IO GetIO() => new();
        public static readonly Dictionary<string, (float X, float Width)> Sliders = new();
        public static string Edit = "";
        private static float x, origin, width, right;
        private static bool changed;
        public static float GetCursorPosX() => x;
        public static Vector2 GetCursorScreenPos() => new(x, 0);
        public static void SetCursorPosX(float left) => x = left;
        public static float GetFrameHeight() => 24;
        public static Vector2 CalcTextSize(string text) => new(text.Sum(c => c > 127 ? 16 : 8), 16);
        public static void Spacing() => x = 0;
        public static void BeginGroup() => origin = x;
        public static void EndGroup() => x = 0;
        public static void SameLine(float unused, float gap) => x = right + gap;
        public static void SetNextItemWidth(float w) => width = w;
        public static void SliderFloat(string id, ref float val, float min, float max, string format, ImGuiSliderFlags flags) {
            Sliders.Add(id, (x, width));
            right = x + width;
            x = origin;
            changed = id == Edit;
            if(changed) val = max;
        }
        public static bool IsItemDeactivatedAfterEdit() => changed;
    }

    private static void Check(bool ok, string message) {
        if(!ok) throw new Exception(message);
    }

    private void Controls() {
        Check(CarryData.Poses.Length == 15 && CarryMost == 4, "fixture expects four slots by fifteen poses");
        var old = config.CarryNudges = Enumerable.Range(0, 108).Select(i => i / 100f).ToArray();
        for(int slot = 0; slot < 4; slot++) for(int kind = 0; kind < 15; kind++) {
            int i = 3 * (9 * slot + kind);
            var want = kind < 9 ? new Vector3(old[i], old[i+1], old[i+2]) : default;
            Check(CarryNudges[CarryNudgeAt(slot, kind)] == want, "legacy 9-pose slot migration");
        }
        var old12 = Enumerable.Range(0, 144).Select(i => i / 100f).ToArray();
        var mig12 = new Plugin { config = { CarryNudges = old12, CarryTurns = old12 } };
        for(int slot = 0; slot < 4; slot++) for(int kind = 0; kind < 15; kind++) {
            int i = 3 * (12 * slot + kind);
            var want = kind < 12 ? new Vector3(old12[i], old12[i+1], old12[i+2]) : default;
            Check(mig12.CarryNudges[CarryNudgeAt(slot, kind)] == want && mig12.CarryTurns[CarryNudgeAt(slot, kind)] == want, "legacy 12-pose slot migration");
        }
        Check(CarryTurns.All(v => v == default) && config.CarryNudges == old && saves == 0, "lazy migration");
        var shortConfig = new Plugin();
        shortConfig.config.CarryTurns = new float[108];
        shortConfig.config.CarryTurns[27] = 90;
        Check(shortConfig.CarryTurns[15].X == 90 && shortConfig.CarryTurns[9] == default, "turns follow legacy stride migration");
        var invalid = new Plugin();
        invalid.config.CarryTurns = [1, float.NaN, 3, 4, 2, float.PositiveInfinity, 181, -250, 5, 12, 8];
        Check(invalid.CarryTurns[2] == new Vector3(180, -180, 5) && invalid.CarryTurns.Count(v => v != default) == 1, "invalid / truncated angles");
        Check(ReadCarryNudges([float.NaN, 1, 2, -4, 0, 8])[1] == new Vector3(-2, 0, 2), "position limits");

        var target = new CarryOne { Slot = 3, Kind = 14, Fit = new CarryFit { Kind = 14 }, On = true, To = "A" };
        carries.Add(target);
        carries.Add(new CarryOne { Slot = 1, Kind = 3, On = true });
        carryNudgeSlot = 3;
        CarryTurns[15] = new Vector3(99);
        CarryNudges[59] = new Vector3(0.5f);
        foreach(var w in new[] { 320, 520 }) {
            UiTheme.InnerAvailWidth = w;
            ImGui.Sliders.Clear();
            ImGui.Edit = w == 520 ? "##carryrotx" : "";
            CarryDevDraw();
            var sliders = ImGui.Sliders;
            Check(sliders.Count == 6 && sliders.Values.All(s => s.Width >= 100 && s.X + s.Width <= w), "slider width");
            Check((sliders["##carryrotx"].X > sliders["##carrydevx"].X + sliders["##carrydevx"].Width) == (w == 520), "responsive layout");
        }
        UpdateFit(target);
        Check(saves == 1 && config.CarryNudges.Length == 180 && config.CarryTurns.Length == 180 && config.CarryTurns[177] == 180, "save after edit");
        Check(target.Fit.Turn.X == 180 && target.Fit.Nudge.X == 0.5f && CarryState().Contains("\"cyr\""), "edit reaches fit and wire");
        ImGui.Sliders.Clear(); ImGui.Edit = ""; UiTheme.Reset = true;
        CarryDevDraw();
        UpdateFit(target);
        Check(saves == 2 && target.Fit.Turn == default && target.Fit.Nudge == default && !CarryState().Contains("\"cyr\""), "reset clears both and omits cyr");
        Check(config.CarryTurns[45] == 99 && config.CarryNudges[45] == old[27] && config.CarryTurns[177] == 0 && config.CarryNudges[177] == 0, "reset scope");
        Console.WriteLine("PASS migration, finite limits, responsive widths, edit, reset and persistence");
    }

    private void Wire() {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var peer = new RemotePlayer();
        var side = peer.Carry;
        void Receive(string fragment) {
            using var json = JsonDocument.Parse("{\"v\":1" + fragment + "}");
            ReceiveCarry(peer, json.RootElement);
        }
        var fit = new CarryFit { Kind = 2, Nudge = new(0.125f, -2, 1) };
        carries.Add(new CarryOne { To = "A", Kind = 2, Fit = fit });
        carries.Add(new CarryOne { To = "B", Kind = 2, Slot = 1, Fit = new CarryFit { Kind = 2 } });
        carries.Add(new CarryOne { To = "C", Kind = 0, Slot = 2, Fit = new CarryFit { Kind = 1, Turn = Vector3.One } });
        carries.Add(new CarryOne { To = "", Kind = 2, Slot = 3, Fit = fit });
        var old = CarryState();
        Check(!old.Contains("\"cyr\""), "omit zero and stale turns");
        fit.Turn = new(12.34f, -0.46f, 90);
        carries[1].Fit!.Turn = new(0, 1, 2);
        var packet = CarryState();
        Check(packet == old + ",\"cyr\":[[\"A\",12.3,-0.5,90],[\"B\",0,1,2]]", "standard invariant cyr, unchanged cys, no NPCs");
        Receive(packet);
        Check(side.Carries.Count == 3 && side.Carries[0].Fit!.Turn == new Vector3(12.3f, -0.5f, 90) && side.Carries[1].Fit!.Turn.Y == 1, "round trip");
        Receive(old);
        Check(side.Carries[0].Fit is { Turn: var t, Nudge: var n } && t == default && n == fit.Nudge, "old 28-value fit clears stale turn");
        Receive(",\"cys\":[[\"A\",0,0,[" + string.Join(',', Enumerable.Repeat(0, 25)) + "]]]");
        Check(side.Carries.Single().Fit is { } legacy && legacy.Turn == default && legacy.Nudge == default, "old 25-value fit");
        Receive(old + """
            ,"cyr":[{},null,[],["A",1,2],[0,1,2,3],["A","1",2,3],["A",1,false,3],["A",1,2,null],
            ["A",1e500,2,3],["A",3e38,3e38,0],["C",1,2,3],["unknown",1,2,3],["B",190,-190,0.5]],"cyk":["yes"],"cyn":["no"]
            """);
        Check(side.Carries[0].Fit!.Turn == default && side.Carries[1].Fit!.Turn == new Vector3(180,-180,0.5f) && side.Carries[2].Fit == null, "malformed rows, identity and fit guards");
        Check(side.Accepts.Contains("yes") && side.Denies.Contains("no"), "consent survives malformed rows");
        Receive(old + ",\"cyr\":false");
        Check(side.Carries[1].Fit!.Turn == default, "wrong cyr shape");
        Receive(",\"cyr\":[[\"A\",1,2,3]]");
        Check(side.Carries.Count == 0, "cyr alone cannot create a carry");
        Console.WriteLine("PASS standard cyr, old cys, malformed rows, consent and per-target matching");
    }

    private static void Rotation() {
        var fit = new CarryFit { Kind = 1, Nudge = new(1,0,0), Turn = new(25,-40,70) };
        var carrier = Quaternion.CreateFromYawPitchRoll(0.9f, 0.2f, -0.35f);
        var model = Quaternion.CreateFromYawPitchRoll(0.5f, 0.7f, 0.1f);
        var initial = Quaternion.CreateFromYawPitchRoll(-0.6f, 0.1f, 0.4f);
        var hips = new Vector3(1, 2, 3);
        var neck = hips + Vector3.Transform(Vector3.UnitY, initial);
        var actual = Apply((1, false, fit), carrier, model, hips, neck, initial);
        var expected = carrier * Quaternion.CreateFromYawPitchRoll(-40 * MathF.PI / 180, 25 * MathF.PI / 180, 70 * MathF.PI / 180) * Quaternion.Inverse(carrier) * initial;
        Check(Vector3.Distance(actual.Hips, hips + Vector3.Transform(fit.Nudge, carrier)) < 1e-5f, "adjusted hip pivot");
        Check(Vector3.Distance(actual.Neck - actual.Hips, Vector3.Transform(Vector3.UnitY, expected)) < 1e-5f, "neck rotates around hips");
        Check(MathF.Abs(Quaternion.Dot(actual.World, expected)) > 0.99999f && MathF.Abs(Quaternion.Dot(actual.Model, model * expected)) > 0.99999f, "carrier axes and model rotation");
        foreach(var input in new[] { (1, true, fit), (0, false, fit), (1, false, new CarryFit { Kind = 1 }) }) {
            var unchanged = Apply(input, carrier, model, hips, neck, initial);
            Check(unchanged.Hips == hips && unchanged.Neck == neck && unchanged.World == initial, "drag, stale fit or no adjustment");
        }
        Console.WriteLine("PASS carrier-relative rotation, hip pivot, neck, drag and mismatched pose");
    }

    public static void Main() {
        new Plugin().Controls();
        new Plugin().Wire();
        Rotation();
    }
}
