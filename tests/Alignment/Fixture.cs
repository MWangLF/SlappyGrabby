using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Reflection;

namespace FFXIVClientStructs.FFXIV.Client.Game.Character {
    public struct Character { public float Alpha; }
}

namespace FFXIVClientStructs.FFXIV.Client.Graphics.Scene {
    public struct ObjectBase { public Vector3 Position; }
    public struct DrawObject { public ObjectBase Object; }
}

namespace FFXIVClientStructs.FFXIV.Client.Game.Object {
    public unsafe struct GameObject {
        public Graphics.Scene.DrawObject* DrawObject;
        public Vector3 Position;
        public float Rotation;
    }
}

namespace FFXIVClientStructs.Havok.Animation.Playback.Control.Default {
    public unsafe struct Link<T> where T : unmanaged { public T* ptr; }
    public struct Animation { public float Duration; }
    public struct BindingData { public Link<Animation> Animation; }
    public struct Control { public Link<BindingData> Binding; public float LocalTime; }
    public struct hkaDefaultAnimationControl {
        public enum EaseStatusEnum { EasingIn, EasedIn, EasingOut, EasedOut }
        public Control hkaAnimationControl;
        public float PlaybackSpeed;
        public EaseStatusEnum EaseStatus;
    }
}

namespace GrabbySlappy {
    using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

    internal abstract class Fact<T>(T[] all) {
        internal readonly T[] All = all;
        internal int Count => All.Length;
        public ReadOnlySpan<T>.Enumerator GetEnumerator() => ((ReadOnlySpan<T>)All).GetEnumerator();
        internal bool Same(List<T>? now) => false;
    }

    internal sealed class DpsHole;
    internal sealed class Scene {
        internal DpsLinks Dps { get; private set; } = DpsLinks.None;
        internal void Set(params (nint From, nint On, int Which)[] links) =>
            Dps = DpsLinks.Of(Dps, links.Select(l => new DpsLink(l.From, l.On, l.Which, new DpsHole())).ToList());
        internal void Clear() => Dps = DpsLinks.None;
    }
    internal sealed class Settings {
        public bool Enabled = true, DpsOn = true, AutoAlign = true;
        public float DpsSpeed = 1f;
    }
    internal sealed class SpotShifts { internal Vector3 Of(nint actor, int which) => Vector3.Zero; }
    internal sealed class Shafts { internal void HardAtOnce(nint actor) { } }
    internal readonly record struct Someone(string Name);
    internal sealed class ActorSettings {
        internal bool SceneMode;
        internal nint EditedActor;
        internal nint You => TestGlobals.SelfActor()?.Address ?? 0;
    }
    internal sealed class DpsSession {
        internal readonly List<(nint Partner, int Which, bool Bottom)> Active = new();
        internal int Count => Active.Count;
        internal bool Has(nint partner, int which, bool bottom) => Active.Contains((partner, which, bottom));
        internal void Begin(nint partner, string ident, int which, bool bottom) => Active.Add((partner, which, bottom));
        internal void MakeWay(nint partner, int which, bool bottom) { }
    }
    internal sealed class RemoteDps { public readonly List<int> Said = new(); }
    internal struct SpeedSide {
        public SpeedSide() { }
        internal float DpsSpeed = 1f;
        internal int DpsSpeedSeq = -1, DpsSpeedSeqSeen = -1;
        internal long DpsSpeedChangedAt;
    }
    internal sealed class RemotePlayer {
        public nint Owner = 2;
        public readonly RemoteDps Dps = new();
        internal SpeedSide Speed = new();
    }
    internal sealed class Pairs {
        internal readonly Dictionary<nint, RemotePlayer> ByActor = new();
        internal IEnumerable<RemotePlayer> All => ByActor.Values;
        internal RemotePlayer? For(nint actor) => ByActor.GetValueOrDefault(actor);
    }
    internal static class ByAddress {
        internal static HashSet<nint> Set() => new();
    }
    internal sealed record FakeActor(nint Address) {
        public Vector3 Position => Vector3.Zero;
    }
    internal sealed class FakeObjects : IEnumerable<FakeActor> {
        internal FakeActor? LocalPlayer => TestGlobals.SelfActor();
        public IEnumerator<FakeActor> GetEnumerator() { if(LocalPlayer is { } lp) yield return lp; }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    internal static class Targets { public static FakeActor? Target; }
    internal static class Client { public static bool IsGPosing; }
    internal static class GameGui { public static bool GameUiHidden; }
    internal static class Commands {
        internal static readonly Queue<string> Queue = new();
        internal static bool ProcessCommand(string command) { Queue.Enqueue(command); return true; }
    }
    internal static class Log {
        internal static void Debug(string text) { }
        internal static void Event(string tag, string text) { }
    }
    internal static class Presence {
        internal static bool Has(nint actor) => TestGlobals.ObjectAlive(actor);
    }

    internal static class TestGlobals {
        internal static readonly Stopwatch clock = new();
        internal static long renderFrame = 10;
        internal static readonly FakeObjects Objects = new();
        internal static bool LoggingOn => false;
        internal static bool SelfLalafell => false;
        internal static bool WorldSteady() => true;
        internal static bool AliveTwo = true;
        internal static readonly HashSet<nint> PreviewActors = new();
        internal static bool ObjectAlive(nint actor) => actor == 1 || (actor == 2 && AliveTwo) || PreviewActors.Contains(actor);
        internal static FakeActor SelfActor() => new(1);
        internal static nint DrawOf(nint actor) => 0;
        internal static bool BonesCenter(nint actor, string[] bones, out Vector3 center, out float yaw) { center = default; yaw = 0; return false; }
        internal static void RestartAnimations(nint actor) { }
        internal static readonly Dictionary<nint, List<nint>> Controls = new() { [1] = [], [2] = [] };
        internal static List<nint> AnimationControls(nint actor, bool includeEasedOut = false) => Controls[actor];
        internal static object? TimelineBase(nint actor, out int index, out float duration) { index = 0; duration = 3; return new(); }
        internal static int ExpectedMessages;
        internal static void Say(string message) { if(ExpectedMessages-- <= 0) throw new Exception("Unexpected Say: " + message); }
    }

    internal static class Fixture {
        private static void Check(bool ok, string name) { if(!ok) throw new Exception(name); }
        private static object? Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target);
        private static void SetField(object target, string name, object? value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

        private static void Expect(string command) {
            Check(Commands.Queue.Count == 1, $"Expected one command ({command}), got {Commands.Queue.Count}");
            var actual = Commands.Queue.Dequeue();
            Check(actual == command, $"Expected {command}, got {actual}");
        }

        private static (LineUps LineUps, DpsSpeeds Speeds, Scene Scene, DpsSession Dps, Settings Config, Pairs Pairs) Make() {
            Commands.Queue.Clear();
            TestGlobals.ExpectedMessages = 0;
            TestGlobals.AliveTwo = true;
            TestGlobals.Controls[1] = [];
            TestGlobals.Controls[2] = [];
            Client.IsGPosing = false;
            GameGui.GameUiHidden = false;
            var scene = new Scene();
            var pairs = new Pairs();
            var speeds = new DpsSpeeds(scene, pairs, a => pairs.For(a), _ => default);
            var dps = new DpsSession();
            var lineUps = new LineUps(scene, speeds, new SpotShifts(), dps, new Shafts(), _ => default, a => new Someone(a.ToString()));
            return (lineUps, speeds, scene, dps, new Settings(), pairs);
        }

        private static object MakeJob(LineUps lineUps, nint partner, int which, bool bottom, Vector3 auto, float rot) {
            var jobType = typeof(LineUps).GetNestedType("Job", BindingFlags.NonPublic)!;
            var job = Activator.CreateInstance(jobType)!;
            jobType.GetField("Partner")!.SetValue(job, partner);
            jobType.GetField("Which")!.SetValue(job, which);
            jobType.GetField("Bottom")!.SetValue(job, bottom);
            jobType.GetField("Started")!.SetValue(job, 0.0);
            jobType.GetField("Zeroed")!.SetValue(job, true);
            jobType.GetField("Auto")!.SetValue(job, auto);
            jobType.GetField("AutoRotation")!.SetValue(job, rot);
            jobType.GetField("LastDelta")!.SetValue(job, (Vector3?)Vector3.Zero);
            jobType.GetField("LastRotationError")!.SetValue(job, (float?)0f);
            SetField(lineUps, "running", job);
            return job;
        }

        private static void SetSeen(LineUps lineUps, long frame, bool ok) =>
            SetField(lineUps, "seenLast", (frame, ok, default(Vector3), default(Vector3), 0f, 0f, 0f));

        private static void ButtonRoutes() {
            Check(DpsLink.Tits == 5 && DpsNames.Length == 6 && !DpsLink.Hand(5), "spot numbering");
            Check(LineUpHole(5) is ["j_mune_l", "j_mune_r"] && LineUpHole(2) == LineUpLips, "spot bones");
            var (lineUps, _, _, dps, config, _) = Make();
            foreach(var which in new[] { 2, 3, 4, 5 }) foreach(var bottom in new[] { true, false }) {
                Targets.Target = new(2);
                lineUps.Begin(config, 2, "peer", which, bottom);
                Check(!lineUps.Going && Commands.Queue.Count == 0, $"unexpected alignment {which}");
                Check(dps.Active.Count == 1 && dps.Active[0] == (2, which, bottom), "immediate button");
                Check((Targets.Target == null) == (which == 2 && bottom), "target clearing");
                dps.Active.Clear();
            }
            // A failed reading must wait for the settle frames before falling back to starting the DPS.
            TestGlobals.ExpectedMessages = 2;
            lineUps.Begin(config, 2, "peer", 1, true);
            Expect("/heels temp reset");
            SetSeen(lineUps, TestGlobals.renderFrame + 2, false);
            lineUps.Update(config, null, true, true);
            Check(lineUps.Going && dps.Active.Count == 0 && Commands.Queue.Count == 0, "premature open");
            SetSeen(lineUps, TestGlobals.renderFrame + 3, false);
            lineUps.Update(config, null, true, true);
            Expect("/heels temp reset");
            Check(!lineUps.Going && dps.Active.Count == 1 && dps.Active[0] == (2, 1, true) && TestGlobals.ExpectedMessages == 0,
                  "delayed fallback");
        }

        private static void Nudges() {
            var (lineUps, _, scene, dps, config, _) = Make();
            void Exit() {
                dps.Active.Clear();
                scene.Clear();
                lineUps.Update(config, null, true, true);
                lineUps.Update(config, null, true, true);
                Expect("/heels temp reset");
                Check(!lineUps.NudgeReady && !lineUps.DrawerOpen && !(bool)Field(lineUps, "alignNudgeOwn")! &&
                      Field(lineUps, "alignBase") == null && lineUps.Nudge == Vector3.Zero && lineUps.NudgeTurn == 0,
                      "stale alignment after exit");
            }
            // Settled synthetic pose. Let Update finish and capture its own base.
            MakeJob(lineUps, 2, 0, false, new(.1f, .2f, -.3f), 175);
            SetSeen(lineUps, 1, true);
            lineUps.Put(Vector3.Zero, 0);
            Check(Commands.Queue.Count == 0, "nudge while lining up");
            lineUps.Update(config, null, true, true);
            Expect("/heels temp set height 0.2 forward -0.3 left 0.1 rotate 175 silent");
            Check(lineUps.NudgeReady && lineUps.DrawerOpen, "completed line-up");
            lineUps.Put(new(3, -5, 7), 15);
            Expect("/heels temp set height 0.15 forward -0.23 left 0.13 rotate -170 silent");
            Exit();

            dps.Active.Add((2, 0, false));
            lineUps.Update(config, null, true, true);
            lineUps.Drawer(true);
            lineUps.Put(new(-2, 4, 6), -190);
            Expect("/heels temp set height 0.04 forward 0.06 left -0.02 rotate 170 silent");
            Exit();

            dps.Active.Add((2, 0, false));
            lineUps.Put(Vector3.Zero, 0);
            Check(Commands.Queue.Count == 0, "reset without owned offset");

            lineUps.Drawer(true);
            lineUps.Put(Vector3.Zero, 5);
            Expect("/heels temp set height 0 forward 0 left 0 rotate 5 silent");
            dps.Active.Clear();
            config.DpsOn = false;
            lineUps.Update(config, null, true, true);
            Expect("/heels temp reset");
            Check(!lineUps.NudgeReady && !lineUps.DrawerOpen, "DPS disabled");

            // Another player starts a DPS on us (dps empty, scene.Dps contains us): nudge still works and resets on exit.
            dps.Active.Clear();
            config.DpsOn = true;
            scene.Set((2, 1, 0));
            lineUps.Update(config, null, true, true);
            Check(lineUps.NudgeReady, "partner-initiated DPS should allow nudge");
            lineUps.Put(new(4, -2, 3), 10);
            Expect("/heels temp set height -0.02 forward 0.03 left 0.04 rotate 10 silent");
            scene.Clear();
            SetField(lineUps, "alignDpsSeenAt", double.MinValue);
            lineUps.Update(config, null, true, true);
            Expect("/heels temp reset");
            Check(!lineUps.NudgeReady && !lineUps.DrawerOpen && !(bool)Field(lineUps, "alignNudgeOwn")! &&
                  Field(lineUps, "alignLeft") == null, "partner-initiated DPS exit reset");

            // Chained DPS: first aligned DPS ends while another with us stays active -> carries offset, resets once all end.
            MakeJob(lineUps, 2, 0, false, new(.1f, .2f, -.3f), 20);
            SetSeen(lineUps, 1, true);
            lineUps.Update(config, null, true, true);
            Expect("/heels temp set height 0.2 forward -0.3 left 0.1 rotate 20 silent");
            scene.Set((3, 1, 1));
            dps.Active.Clear();
            lineUps.Update(config, null, true, true);
            Check(Commands.Queue.Count == 0 && Field(lineUps, "alignLeft") != null && lineUps.NudgeReady, "chained DPS should carry offset");
            lineUps.Put(new(5, 0, 0), 0);
            Expect("/heels temp set height 0.2 forward -0.3 left 0.15 rotate 20 silent");
            scene.Clear();
            SetField(lineUps, "alignDpsSeenAt", double.MinValue);
            lineUps.Update(config, null, true, true);
            Expect("/heels temp reset");
            Check(!lineUps.NudgeReady && !lineUps.DrawerOpen && Field(lineUps, "alignLeft") == null, "chained DPS full exit reset");
        }

        private static void SpeedLimits() {
            var (_, speeds, scene, _, config, pairs) = Make();
            int saves = 0;
            Action<float> setSpeed = speed => { config.DpsSpeed = Math.Clamp(speed, 0f, 4f); saves++; };
            foreach(var (input, expected) in new[] { (-1f, 0f), (0f, 0f), (2.75f, 2.75f), (4f, 4f), (5f, 4f) }) {
                var before = saves;
                setSpeed(input);
                Check(saves == before + 1 && config.DpsSpeed == expected, $"setter {input}");
                config.DpsSpeed = input;
                Check(speeds.Now([1, 2], config) == expected, $"local speed {input}");
            }
            config.DpsSpeed = 1f;
            var peer = pairs.ByActor[2] = new() { Speed = new() { DpsSpeed = 3.75f, DpsSpeedSeq = 8 } };
            scene.Set((1, 2, 5));
            speeds.Update(config, null, Array.Empty<nint>(), false);
            Check(config.DpsSpeed == 1 && peer.Speed.DpsSpeedSeqSeen == 8 && speeds.Now([1, 2], config) == 1, "initial peer speed");
            Client.IsGPosing = true;
            Check(speeds.Now([1, 2], config) == 1, "GPose ignored local speed");
            Client.IsGPosing = false;
            setSpeed(2.5f);
            speeds.Update(config, null, Array.Empty<nint>(), false);
            Check(speeds.Now([1, 2], config) == 2.5f && (int)Field(speeds, "seq")! == 1, "local override");
            peer.Speed.DpsSpeedSeq++;
            peer.Speed.DpsSpeed = 4;
            speeds.Update(config, null, Array.Empty<nint>(), false);
            speeds.Update(config, null, Array.Empty<nint>(), false);
            Check(config.DpsSpeed == 4 && (int)Field(speeds, "seq")! == 1 && peer.Speed.DpsSpeedSeqSeen == 9, "peer update echoed");
            scene.Clear();
            Check(speeds.Update(config, null, Array.Empty<nint>(), false) && config.DpsSpeed == 1, "group exit speed");
        }

        private static unsafe void Speeds() {
            var (_, speeds, scene, _, config, _) = Make();
            var ownSpeeds = (ConcurrentDictionary<nint, float>)Field(speeds, "ownSpeeds")!;
            var whose = (Dictionary<nint, (nint Actor, nint Binding)>)Field(speeds, "whose")!;
            Animation animation = new() { Duration = 3 };
            BindingData binding = new() { Animation = new() { ptr = &animation } };
            hkaDefaultAnimationControl control = new() { hkaAnimationControl = new() { Binding = new() { ptr = &binding } } };
            nint pointer = (nint)(&control);
            foreach(var mode in new[] { "same owner", "other owner", "gone", "recycled live control", "disabled" }) {
                TestGlobals.AliveTwo = true;
                TestGlobals.Controls[1].Clear();
                TestGlobals.Controls[2] = [pointer];
                control.PlaybackSpeed = .75f;
                scene.Set((1, 2, 0));
                speeds.Update(config, null, Array.Empty<nint>(), false);
                config.DpsSpeed = 4.5f;
                speeds.Update(config, null, Array.Empty<nint>(), false);
                speeds.Update(config, null, Array.Empty<nint>(), false);
                Check(control.PlaybackSpeed == 3f && ownSpeeds[pointer] == .75f, "400% cap or compounding");
                config.DpsSpeed = 0;
                speeds.Update(config, null, Array.Empty<nint>(), false);
                Check(control.PlaybackSpeed == 0 && ownSpeeds[pointer] == .75f, "pause lost base");
                config.DpsSpeed = 2;
                speeds.Update(config, null, Array.Empty<nint>(), false);
                Check(control.PlaybackSpeed == 1.5f && whose[pointer].Actor == 2, "speed acquisition");
                if(mode == "recycled live control") {
                    TestGlobals.Controls[2].Clear(); TestGlobals.Controls[1].Add(pointer); control.PlaybackSpeed = .6f;
                    speeds.Update(config, null, Array.Empty<nint>(), false);
                    Check(control.PlaybackSpeed == 1.2f && whose[pointer].Actor == 1, "new owner inherited old base");
                }
                if(mode == "disabled") speeds.Restore(config);
                scene.Clear();
                if(mode == "other owner") { TestGlobals.Controls[2].Clear(); TestGlobals.Controls[1].Add(pointer); }
                TestGlobals.AliveTwo = mode != "gone";
                if(mode != "disabled") speeds.Update(config, null, Array.Empty<nint>(), false);
                var expected = mode switch { "same owner" or "disabled" => .75f, "recycled live control" => .6f, _ => 1.5f };
                Check(control.PlaybackSpeed == expected, mode);
                Check(ownSpeeds.Count == 0 && whose.Count == 0, "stale speed records");
            }
        }

        private static unsafe void Preview() {
            var actorSettings = new ActorSettings { SceneMode = true };
            var seeThrough = new HoleSeeThrough(actorSettings);
            FFXIVClientStructs.FFXIV.Client.Game.Character.Character a = new() { Alpha = .9f }, b = new() { Alpha = 1f };
            TestGlobals.PreviewActors.Clear();
            TestGlobals.PreviewActors.Add((nint)(&a));
            TestGlobals.PreviewActors.Add((nint)(&b));
            GameGui.GameUiHidden = false;
            actorSettings.EditedActor = (nint)(&a);
            seeThrough.Apply(panelVisible: true, enabled: true);
            Check(a.Alpha == .7f, "default opacity");
            seeThrough.Set(85f);
            seeThrough.Apply(panelVisible: true, enabled: true);
            Check(MathF.Abs(a.Alpha - .15f) < 1e-4f, "slider update");
            actorSettings.EditedActor = (nint)(&b);
            seeThrough.Apply(panelVisible: true, enabled: true);
            Check(a.Alpha == .9f && MathF.Abs(b.Alpha - .15f) < 1e-4f, "target switch");
            seeThrough.Apply(panelVisible: false, enabled: true);
            Check(b.Alpha == 1f && (nint)Field(seeThrough, "holeSeeThroughOn")! == 0, "docked panel kept preview active");
            seeThrough.Apply(panelVisible: true, enabled: true);
            Check(MathF.Abs(b.Alpha - .15f) < 1e-4f, "restored panel did not resume preview");
            GameGui.GameUiHidden = true;
            seeThrough.Apply(panelVisible: true, enabled: true);
            Check(b.Alpha == 1f && (nint)Field(seeThrough, "holeSeeThroughOn")! == 0, "hidden UI");
            GameGui.GameUiHidden = false;
            seeThrough.Apply(panelVisible: true, enabled: true);
            b.Alpha = .5f;
            seeThrough.Off();
            Check(b.Alpha == .5f, "overwrote external fade");
            seeThrough.Apply(panelVisible: true, enabled: true);
            TestGlobals.PreviewActors.Clear();
            seeThrough.Off();
            Check(MathF.Abs(b.Alpha - .15f) < 1e-4f && (nint)Field(seeThrough, "holeSeeThroughOn")! == 0, "touched stale actor");
        }

        private static void Main() {
            Nudges();
            ButtonRoutes();
            SpeedLimits();
            Speeds();
            Preview();
            Console.WriteLine("PASS: alignment commands, exit resets, playback speed ownership and preview opacity");
        }
    }
}
