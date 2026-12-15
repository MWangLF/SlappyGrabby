using System;
using System.Collections.Generic;
using System.Numerics;

namespace FFXIVClientStructs.FFXIV.Client.Game.Character {
    public struct Character { public float Alpha; }
}

partial class Fixture {
    static void Check(bool ok, string name) { if(!ok) throw new Exception(name); }
    static void Main() {
        new Fixture().Nudges();
        new Fixture().Speeds();
        new Fixture().Preview();
        Console.WriteLine("PASS: alignment commands, exit resets, playback speed ownership and preview opacity");
    }

    readonly List<(nint Target, int Hole, bool Bottom)> myDps = new();
    readonly Queue<string> commands = new();
    bool Heels(string command) { commands.Enqueue(command); return true; }
    void Expect(string command) {
        Check(commands.Count == 1, $"Expected one command, got {commands.Count}");
        var actual = commands.Dequeue();
        Check(actual == command, $"Expected {command}, got {actual}");
    }
    void DpsBegin(nint who, string id, int which, bool bottom) => myDps.Add((who, which, bottom));
    void WatchDpsStarts() { }
    readonly System.Diagnostics.Stopwatch clock = new();
    static readonly string[] DpsNames = ["test"];
    static string NameOf(nint actor) => actor.ToString();
    static void Say(string message) => throw new Exception(message);
    static bool NoFollowHere => false;
    static bool LoggingOn => false;
    static class Log { public static void Debug(string text) { } }
    static class Objects { public static object LocalPlayer => new(); }
    static class Client { public static bool IsGPosing => false; }
    static bool WorldSteady() => true;


    void Nudges() {
        void Exit() {
            myDps.Clear();
            UpdateLineUp();
            UpdateLineUp();
            Expect("/heels temp reset");
            Check(!AlignNudgeReady && !alignNudgeOpen && !alignNudgeOwn && alignBase == null &&
                  alignNudge == Vector3.Zero && alignNudgeTurn == 0, "stale alignment after exit");
        }
        // Settled synthetic pose. Let UpdateLineUp finish and capture its own base.
        lineUp = new() { Partner = 2, Which = 0, Bottom = false, Started = 0, Zeroed = true,
                         Auto = new(.1f, .2f, -.3f), AutoRotation = 175, LastDelta = Vector3.Zero, LastRotationError = 0 };
        lineUpSeen = (1, true, default, default, 0, 0, 0);
        AlignNudgeApply();
        Check(commands.Count == 0, "nudge while lining up");
        UpdateLineUp();
        Expect("/heels temp set height 0.2 forward -0.3 left 0.1 rotate 175 silent");
        Check(AlignNudgeReady && alignNudgeOpen, "completed line-up");
        alignNudge = new(3, -5, 7);
        alignNudgeTurn = 15;
        AlignNudgeApply();
        Expect("/heels temp set height 0.15 forward -0.23 left 0.13 rotate -170 silent");
        Exit();

        myDps.Add((2, 0, false));
        UpdateLineUp();
        alignNudgeOpen = true;
        alignNudge = new(-2, 4, 6);
        alignNudgeTurn = -190;
        AlignNudgeApply();
        Expect("/heels temp set height 0.04 forward 0.06 left -0.02 rotate 170 silent");
        Exit();

        myDps.Add((2, 0, false));
        AlignNudgeApply();
        Check(commands.Count == 0, "reset without owned offset");

        alignNudgeOpen = true;
        alignNudgeTurn = 5;
        AlignNudgeApply();
        Expect("/heels temp set height 0 forward 0 left 0 rotate 5 silent");
        config.DpsOn = false;
        UpdateLineUp();
        Expect("/heels temp reset");
        Check(!AlignNudgeReady && !alignNudgeOpen, "DPS disabled");
    }

    // Only the fields followed by UpdateDpsSpeed. All pointers stay on the test stack.
    unsafe struct Link<T> where T : unmanaged { public T* ptr; }
    struct Animation { public float Duration; }
    struct BindingData { public Link<Animation> Animation; }
    struct Control { public Link<BindingData> Binding; }
    struct hkaDefaultAnimationControl { public Control hkaAnimationControl; public float PlaybackSpeed; }
    readonly List<(nint, nint, int, int)> dpsNow = new();
    readonly Dictionary<nint, List<nint>> controls = new() { [1] = [], [2] = [] };
    bool alive = true;
    bool ObjectAlive(nint actor) => actor == 1 || (actor == 2 && alive) || previewActors.Contains(actor);
    readonly HashSet<nint> previewActors = new();
    readonly (bool IsOpen, bool Enabled) dpsConfigWindow = (true, true);
    (bool Enabled, bool DpsOn, float DpsSpeed) mainConfig => config;
    static class GameGui { public static bool GameUiHidden; }
    static bool SelfLalafell => false;
    nint HoleActor;
    unsafe void Preview() {
        FFXIVClientStructs.FFXIV.Client.Game.Character.Character a = new() { Alpha = .9f }, b = new() { Alpha = 1f };
        previewActors.Add((nint)(&a)); previewActors.Add((nint)(&b));
        HoleActor = (nint)(&a); HoleSeeThroughApply();
        Check(a.Alpha == .7f, "default opacity");
        holeSeeThrough = .15f; HoleSeeThroughApply();
        Check(a.Alpha == .15f, "slider update");
        HoleActor = (nint)(&b); HoleSeeThroughApply();
        Check(a.Alpha == .9f && b.Alpha == .15f, "target switch");
        GameGui.GameUiHidden = true; HoleSeeThroughApply();
        Check(b.Alpha == 1 && holeSeeThroughOn == 0, "hidden UI");
        GameGui.GameUiHidden = false; HoleSeeThroughApply(); b.Alpha = .5f; HoleSeeThroughOff();
        Check(b.Alpha == .5f, "overwrote external fade");
        HoleSeeThroughApply(); previewActors.Clear(); HoleSeeThroughOff();
        Check(b.Alpha == .15f && holeSeeThroughOn == 0, "touched stale actor");
    }
    List<nint> AnimationControls(nint actor) => controls[actor];
    static object TimelineBase(nint actor, out int index, out float duration) { index = 0; duration = 3; return new(); }
    static bool SequenceOn => false;
    static nint SequenceLead() => 0;
    static List<nint> TimelineGroup(nint actor) => [];
    readonly Dictionary<nint, float> seqSpeeds = new();
    record Actor(nint Address);
    static Actor SelfActor() => new(1);
    class Remote { public int DpsSpeedSeq => -1; public int DpsSpeedSeqSeen; public float DpsSpeed => 1; }
    readonly Dictionary<nint, Remote> remotes = new();
    static Remote? RemoteFor(nint actor) => null;
    static Remote? StyleFor(nint actor) => null;
    (bool Enabled, bool DpsOn, float DpsSpeed) config = (true, true, 1);
    static void Save() { }

    unsafe void Speeds() {
        Animation animation = new() { Duration = 3 };
        BindingData binding = new() { Animation = new() { ptr = &animation } };
        hkaDefaultAnimationControl control = new() { hkaAnimationControl = new() { Binding = new() { ptr = &binding } } };
        nint pointer = (nint)(&control);
        foreach(var mode in new[] { "same owner", "other owner", "gone", "recycled live control", "disabled" }) {
            alive = true;
            controls[1].Clear();
            controls[2] = [pointer];
            control.PlaybackSpeed = .75f;
            dpsNow.Add((1, 2, 0, 0));
            UpdateDpsSpeed();
            config.DpsSpeed = 2;
            UpdateDpsSpeed();
            Check(control.PlaybackSpeed == 1.5f && dpsSpeedWhose[pointer] == 2, "speed acquisition");
            if(mode == "recycled live control") {
                controls[2].Clear(); controls[1].Add(pointer); control.PlaybackSpeed = .6f;
                UpdateDpsSpeed();
                Check(control.PlaybackSpeed == 1.2f && dpsSpeedWhose[pointer] == 1, "new owner inherited old base");
            }
            if(mode == "disabled") StopDpsSpeed();
            dpsNow.Clear();
            if(mode == "other owner") { controls[2].Clear(); controls[1].Add(pointer); }
            alive = mode != "gone";
            if(mode != "disabled") UpdateDpsSpeed();
            var expected = mode switch { "same owner" or "disabled" => .75f, "recycled live control" => .6f, _ => 1.5f };
            Check(control.PlaybackSpeed == expected, mode);
            Check(dpsSpeedOwn.Count == 0 && dpsSpeedWhose.Count == 0, "stale speed records");
        }
    }
}
