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
        new Fixture().ButtonRoutes();
        new Fixture().SpeedLimits();
        new Fixture().Speeds();
        new Fixture().Preview();
        Console.WriteLine("PASS: alignment commands, exit resets, playback speed ownership and preview opacity");
    }

    readonly List<(nint Target, int Hole, bool Bottom, double GoneSince, double LostSince)> myDps = new();
    const double DpsGraceSeconds = 10;
    readonly Queue<string> commands = new();
    bool Heels(string command) { commands.Enqueue(command); return true; }
    void Expect(string command) {
        Check(commands.Count == 1, $"Expected one command, got {commands.Count}");
        var actual = commands.Dequeue();
        Check(actual == command, $"Expected {command}, got {actual}");
    }
    Vector2? openedFrom;
    void DpsBegin(nint who, string id, int which, bool bottom, Vector2? button) {
        openedFrom = button;
        myDps.Add((who, which, bottom, -1, -1));
    }
    void WatchDpsStarts() { }
    readonly System.Diagnostics.Stopwatch clock = new();
    const int renderFrame = 10;
    readonly Queue<nint> softSnapHard = new();
    static void DpsStop((nint, int, bool, double, double) old, string reason) => throw new Exception("unexpected stop");
    static string NameOf(nint actor) => actor.ToString();
    int expectedMessages;
    void Say(string message) { if(expectedMessages-- <= 0) throw new Exception(message); }
    static bool NoFollowHere => false;
    static bool LoggingOn => false;
    static class Log { public static void Debug(string text) { } }
    static class Objects { public static Actor LocalPlayer => SelfActor(); }
    static class Targets { public static Actor? Target; }
    static class Client { public static bool IsGPosing; }
    static bool WorldSteady() => true;
    static bool AnimHeld(nint actor) => false;
    static Vector3 LineUpShift(nint actor, int which) => Vector3.Zero;
    static bool TimedByIpc(nint actor) => false;
    static bool TimingIsTheirs => false;
    readonly nint[] animHeld = Array.Empty<nint>();
    readonly System.Collections.Concurrent.ConcurrentQueue<(nint A, nint B)> animSyncs = new();
    readonly List<(nint Giver, nint Receiver, int Spot)> dpsPose = new();

    void ButtonRoutes() {
        Check(DpsTits == 5 && DpsNames.Length == 6 && !DpsHand(5), "spot numbering");
        Check(LineUpHole(5) is ["j_mune_l", "j_mune_r"] && LineUpHole(2) == LineUpLips, "spot bones");
        foreach(var which in new[] { 2, 3, 4, 5 }) foreach(var bottom in new[] { true, false }) {
            var origin = new Vector2(10 + which, bottom ? 100 : 200);
            Targets.Target = new(2);
            LineUpThenDps(2, "peer", which, bottom, origin);
            Check(lineUp == null && commands.Count == 0 && softSnapHard.Count == 0, $"unexpected alignment {which}");
            Check(openedFrom == origin && myDps.Count == 1 && myDps[0] == (2, which, bottom, -1, -1), "immediate button");
            Check((Targets.Target == null) == (which == 2 && bottom), "target clearing");
            myDps.Clear();
        }
        // A failed reading must also forward the original click, only after the settle delay.
        var click = new Vector2(30, 90);
        openedFrom = null;
        expectedMessages = 2;
        LineUpThenDps(2, "peer", 1, true, click);
        Expect("/heels temp reset");
        lineUpSeen = (renderFrame + 2, false, default, default, 0, 0, 0);
        UpdateLineUp();
        Check(lineUp != null && openedFrom == null && myDps.Count == 0 && commands.Count == 0, "premature open");
        lineUpSeen.Frame++;
        UpdateLineUp();
        Expect("/heels temp reset");
        Check(lineUp == null && openedFrom == click && myDps.Count == 1 && myDps[0] == (2, 1, true, -1, -1) && expectedMessages == 0,
              "delayed fallback lost its button position");
    }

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
        lineUp = new() { Partner = 2, Which = 0, Bottom = false, Started = 0, Zeroed = true, ButtonOrigin = new(123, 234),
                         Auto = new(.1f, .2f, -.3f), AutoRotation = 175, LastDelta = Vector3.Zero, LastRotationError = 0 };
        lineUpSeen = (1, true, default, default, 0, 0, 0);
        AlignNudgeApply();
        Check(commands.Count == 0, "nudge while lining up");
        UpdateLineUp();
        Expect("/heels temp set height 0.2 forward -0.3 left 0.1 rotate 175 silent");
        Check(AlignNudgeReady && alignNudgeOpen, "completed line-up");
        Check(openedFrom == new Vector2(123, 234), "delayed panel lost its button position");
        alignNudge = new(3, -5, 7);
        alignNudgeTurn = 15;
        AlignNudgeApply();
        Expect("/heels temp set height 0.15 forward -0.23 left 0.13 rotate -170 silent");
        Exit();

        myDps.Add((2, 0, false, -1, -1));
        UpdateLineUp();
        alignNudgeOpen = true;
        alignNudge = new(-2, 4, 6);
        alignNudgeTurn = -190;
        AlignNudgeApply();
        Expect("/heels temp set height 0.04 forward 0.06 left -0.02 rotate 170 silent");
        Exit();

        myDps.Add((2, 0, false, -1, -1));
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

        // Another player starts a DPS on us (myDps empty, dpsNow contains us): nudge still works and resets on exit.
        myDps.Clear();
        config.DpsOn = true;
        dpsNow.Add((2, 1, 0, 0));
        UpdateLineUp();
        Check(AlignNudgeReady, "partner-initiated DPS should allow nudge");
        alignNudge = new(4, -2, 3);
        alignNudgeTurn = 10;
        AlignNudgeApply();
        Expect("/heels temp set height -0.02 forward 0.03 left 0.04 rotate 10 silent");
        dpsNow.Clear();
        alignDpsSeenAt = double.MinValue;
        UpdateLineUp();
        Expect("/heels temp reset");
        Check(!AlignNudgeReady && !alignNudgeOpen && !alignNudgeOwn && alignLeft == null, "partner-initiated DPS exit reset");

        // Chained DPS: first aligned DPS ends while another with us stays active -> carries offset, resets once all end.
        lineUp = new() { Partner = 2, Which = 0, Bottom = false, Started = 0, Zeroed = true,
                         Auto = new(.1f, .2f, -.3f), AutoRotation = 20, LastDelta = Vector3.Zero, LastRotationError = 0 };
        lineUpSeen = (1, true, default, default, 0, 0, 0);
        UpdateLineUp();
        Expect("/heels temp set height 0.2 forward -0.3 left 0.1 rotate 20 silent");
        dpsNow.Add((3, 1, 1, 0));
        myDps.Clear();
        UpdateLineUp();
        Check(commands.Count == 0 && alignLeft != null && AlignNudgeReady, "chained DPS should carry offset");
        alignNudge = new(5, 0, 0);
        AlignNudgeApply();
        Expect("/heels temp set height 0.2 forward -0.3 left 0.15 rotate 20 silent");
        dpsNow.Clear();
        alignDpsSeenAt = double.MinValue;
        UpdateLineUp();
        Expect("/heels temp reset");
        Check(!AlignNudgeReady && !alignNudgeOpen && alignLeft == null, "chained DPS full exit reset");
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
    (bool IsOpen, bool PanelVisible) dpsConfigWindow = (true, true);
    Config mainConfig => config;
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
        dpsConfigWindow.PanelVisible = false; HoleSeeThroughApply();
        Check(dpsConfigWindow.IsOpen && b.Alpha == 1 && holeSeeThroughOn == 0, "docked panel kept preview active");
        dpsConfigWindow.PanelVisible = true; HoleSeeThroughApply();
        Check(b.Alpha == .15f, "restored panel did not resume preview");
        GameGui.GameUiHidden = true; HoleSeeThroughApply();
        Check(b.Alpha == 1 && holeSeeThroughOn == 0, "hidden UI");
        GameGui.GameUiHidden = false; HoleSeeThroughApply(); b.Alpha = .5f; HoleSeeThroughOff();
        Check(b.Alpha == .5f, "overwrote external fade");
        HoleSeeThroughApply(); previewActors.Clear(); HoleSeeThroughOff();
        Check(b.Alpha == .15f && holeSeeThroughOn == 0, "touched stale actor");
    }
    List<nint> AnimationControls(nint actor, bool includeEasedOut = false) => controls[actor];
    static object TimelineBase(nint actor, out int index, out float duration) { index = 0; duration = 3; return new(); }
    static bool SequenceOn => false;
    static nint SequenceLead() => 0;
    static List<nint> TimelineGroup(nint actor) => [];
    readonly Dictionary<nint, float> seqSpeeds = new();
    record Actor(nint Address);
    static Actor SelfActor() => new(1);
    class RemoteDps { public readonly List<int> Said = new(); }
    class RemotePlayer { public nint Owner = 2; public readonly RemoteDps Dps = new(); public int DpsSpeedSeq = -1, DpsSpeedSeqSeen; public float DpsSpeed = 1; public long DpsSpeedChangedAt = 0; }
    readonly Dictionary<nint, RemotePlayer> remotes = new();
    RemotePlayer? RemoteFor(nint actor) => remotes.GetValueOrDefault(actor);
    RemotePlayer? StyleFor(nint actor) => RemoteFor(actor);
    class Config { public bool Enabled = true, DpsOn = true, AutoAlign = true; public float DpsSpeed = 1; }
    readonly Config config = new();
    int saves;
    void Save() => saves++;

    void SpeedLimits() {
        foreach(var (input, expected) in new[] { (-1f, 0f), (0f, 0f), (2.75f, 2.75f), (4f, 4f), (5f, 4f) }) {
            var before = saves;
            DpsSpeedSet = input;
            Check(saves == before + 1 && DpsSpeedSet == expected && config.DpsSpeed == expected, $"setter {input}");
            config.DpsSpeed = input;
            Check(DpsSpeedNow([1, 2]) == expected, $"local speed {input}");
        }
        var peer = remotes[2] = new() { DpsSpeed = 3.75f, DpsSpeedSeq = 8 };
        dpsNow.Add((1, 2, 5, 0));
        UpdateDpsSpeed();
        Check(config.DpsSpeed == 1 && peer.DpsSpeedSeqSeen == 8 && DpsSpeedNow([1, 2]) == 1, "initial peer speed");
        Client.IsGPosing = true;
        Check(DpsSpeedNow([1, 2]) == 1, "GPose ignored local speed");
        Client.IsGPosing = false;
        DpsSpeedSet = 2.5f;
        UpdateDpsSpeed();
        Check(DpsSpeedNow([1, 2]) == 2.5f && dpsSpeedSeq == 1, "local override");
        peer.DpsSpeedSeq++;
        peer.DpsSpeed = 4;
        UpdateDpsSpeed(); UpdateDpsSpeed();
        Check(config.DpsSpeed == 4 && dpsSpeedSeq == 1 && peer.DpsSpeedSeqSeen == 9, "peer update echoed");
        dpsNow.Clear(); UpdateDpsSpeed();
        Check(config.DpsSpeed == 1, "group exit speed");
    }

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
            config.DpsSpeed = 4.5f;
            UpdateDpsSpeed(); UpdateDpsSpeed();
            Check(control.PlaybackSpeed == 3f && dpsSpeedOwn[pointer] == .75f, "400% cap or compounding");
            config.DpsSpeed = 0;
            UpdateDpsSpeed();
            Check(control.PlaybackSpeed == 0 && dpsSpeedOwn[pointer] == .75f, "pause lost base");
            config.DpsSpeed = 2;
            UpdateDpsSpeed();
            Check(control.PlaybackSpeed == 1.5f && dpsSpeedWhose[pointer].Actor == 2, "speed acquisition");
            if(mode == "recycled live control") {
                controls[2].Clear(); controls[1].Add(pointer); control.PlaybackSpeed = .6f;
                UpdateDpsSpeed();
                Check(control.PlaybackSpeed == 1.2f && dpsSpeedWhose[pointer].Actor == 1, "new owner inherited old base");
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
