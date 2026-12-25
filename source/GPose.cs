using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;

namespace GrabbySlappy;

// GPose: your GPose target is the one who grabs and kisses (their hands, their lips) - switch target and the last one's
// grabs stay where they are, so a scene can be built up one actor at a time. Export: an actor's pose as it's drawn now
// (our grab / kiss in it) saved as a .pose file a posing tool (Brio, Anamnesis) can load and carry on from.
// /slappy gpose - the window (it opens on going into GPose).
public sealed partial class Plugin {
    internal PanelWindow gposeWindow = null!;
    private static nint gposePuppet;                                // (who your hands are, in GPose: 0 - your GPose copy)
    private static bool GposePuppetOn => gposePuppet != 0 && Client.IsGPosing;   // (GPose: someone targeted is "you" there)
    private readonly Dictionary<nint, HandHold?[]> gposeHands = new();   // (the others' grabs, kept while you work on someone else)
    private bool wasGposing;


    /// <summary>(Every frame, UI.) In and out of GPose; whose hands yours are.</summary>
    private void GposeTick() {
        var gposing = Client.IsGPosing;
        GposeStanceTick();   // (everyone's legs as they were, onto their actors there - GposeStance.cs)
        if(gposing != wasGposing) {
            wasGposing = gposing;
            // (going in: the window, and the hand lock on - grabs stay where they're put)
            if(gposing) {
                gposeOpenedDps = !dpsWindow.IsOpen;
                gposeHeartWas = heartForced;
                if(config.GposeAutoOpen) gposeWindow.OpenIfClosed();
                gposeDrawerOpen = true;
                actorDrawerOpen = true;
                gposeLockWas = handLock;
                TailDragStop("GPose - you let go of their tail.");   // (not taken in: its hand lets go - TailDrag.cs)
                handLock = true; GposeSaveHands(); GposeSceneEnter();
            } else {
                if(gposeOpenedDps) dpsWindow.IsOpen = false;
                gposeOpenedDps = false;
                heartForced = gposeHeartWas;
                sceneCarries.Clear();
                sceneHoldPicks.Clear();
                gposeWindow.IsOpen = false; GposeClear(); handLock = gposeLockWas; GposeGiveHandsBack(); GposeSceneLeave();
            }
        }
        if(!gposing) return;
        GposeSceneTick();   // (a DPS going as you went in: onto the actors here - GposeScene.cs)
        FollowGposeTarget();   // (whose settings are edited: the actor targeted - whichever window's open)
        GposeSelfMirror();
        // (the hands you held going in: onto the GPose actors - they turn up a moment after going in, so tried for a while)
        if(gposeTakeFor > 0) {
            gposeTakeFor -= Math.Clamp(ImGui.GetIO().DeltaTime, 0, 0.1f);
            if(GposeTakeHands() || gposeTakeFor <= 0) gposeTakeFor = 0;
        }
        // (your GPose target, if it's someone - else your own GPose copy. Never a stand-in of ours, picked in another plugin's
        // list: as "you" it got liquids of its own and yours were let go of, over and over - the next one made in its slot
        // was the target again)
        nint want = 0;
        if(Targets.GPoseTarget is ICharacter target && target.ObjectIndex >= 200 && !IsStandIn(target.Address) && !ObjectGoing(target.Address)) want = target.Address;
        if(want == gposePuppet) return;
        var was = SelfActor()?.Address ?? 0;
        if(was != 0 && (hands[0] != null || hands[1] != null)) gposeHands[was] = new[] { hands[0], hands[1] };
        else if(was != 0) gposeHands.Remove(was);
        gposePuppet = want;
        var now = SelfActor()?.Address ?? 0;
        if(now != 0 && gposeHands.Remove(now, out var theirs)) { hands[0] = theirs[0]; hands[1] = theirs[1]; }
        else hands[0] = hands[1] = null;
        press = null;
        if(now != was) { kissMine = null; kissLocked = false; kissTilt = default; }   // (the same one still - your own actor, named as the target: its kiss stays)
        Log.Warning($"[gpose] your hands are {(now == 0 ? "nobody's" : NameOf(now))} now");
    }

    // ---- holding hands going in: the hands you hold (and the ones holding yours) taken over onto the GPose actors, and
    // put back as they were coming out
    private readonly HandHold?[] preGposeHands = new HandHold?[2];

    /// <summary>The GPose actor standing in for this character (the same name, the GPose ones) - 0: none.</summary>
    internal nint GposeCopyOf(nint actor) {
        if(actor == 0) return 0;
        string? name = null;
        foreach(var obj in Objects) if(obj.Address == actor) { if(obj.ObjectIndex >= 200) return actor; name = obj.Name.TextValue; break; }
        if(string.IsNullOrEmpty(name)) return 0;
        foreach(var obj in Objects) if(obj.ObjectIndex >= 200 && obj is ICharacter && obj.Name.TextValue == name) return obj.Address;
        return 0;
    }

    /// <summary>The character a GPose actor stands in for (itself if it's not one).</summary>
    internal nint GposeOriginalOf(nint actor) {
        string? name = null;
        foreach(var obj in Objects) if(obj.Address == actor) { if(obj.ObjectIndex < 200) return actor; name = obj.Name.TextValue; break; }
        if(string.IsNullOrEmpty(name)) return actor;
        foreach(var obj in Objects) if(obj.ObjectIndex < 200 && obj is ICharacter && obj.Name.TextValue == name) return obj.Address;
        return actor;
    }

    private float gposeTakeFor;   // (s left to try taking the hands over)

    private (nint Actor, int Vertex)? preGposeKiss;   // (the kiss you were in going in - and how the head was tilted)
    private Vector2 preGposeKissTilt;
    private bool preGposeKissLocked, gposeKissTaken;
    private readonly bool[] gposeHandTaken = new bool[2];
    private readonly HashSet<(nint Owner, int Side)> gposeOthersTaken = new();
    private readonly List<(HandHold Hold, nint Was)> gposeRetargeted = new();   // (an actor's hand on you: on your actor there - and back)

    private void GposeSaveHands() {
        for(var s = 0; s < 2; s++) { preGposeHands[s] = hands[s]; hands[s] = null; gposeHandTaken[s] = false; }
        preGposeKiss = kissMine; preGposeKissTilt = kissTilt; preGposeKissLocked = kissLocked; gposeKissTaken = false;
        gposeOthersTaken.Clear();
        gposeRetargeted.Clear();
        // (every grab, hand held and kiss going - yours, your pairs', your actors': taken in, tried for a while)
        gposeTakeFor = 4f;
    }

    /// <summary>What's going as you go in - your grabs and the hands you hold, the kiss you're in, your pairs' hands, your
    /// actors' hands on you - put onto the actors there, each as it was. True: done (everyone found there).</summary>
    private bool GposeTakeHands() {
        if(Objects.LocalPlayer is not { } self) return true;
        // (your own actor there turns up a moment after going in)
        if(GposeSelfCopy() is not { } me || SelfActor() is not { ObjectIndex: >= 200 } posedAs) return false;
        var missing = false;
        nint There(nint who) {
            if(who == 0) return 0;
            if(who == self.Address) return me.Address;
            if(IsActor(who)) return ObjectAlive(who) ? who : 0;
            var copy = GposeCopyOf(PairOfCopy(who) is var r and not 0 ? r : who);
            if(copy == 0) missing = true;
            return copy;
        }
        // (whose hands are "the hands" there: the one you pose as - anyone else's are kept beside)
        HandHold?[] SetOf(nint owner) {
            if(owner == posedAs.Address) return hands;
            if(!gposeHands.TryGetValue(owner, out var set)) gposeHands[owner] = set = new HandHold?[2];
            return set;
        }
        HandHold? Taken(HandHold h, nint onto) {
            var copy = h.Copy();
            copy.Actor = onto;
            copy.Releasing = false;
            copy.TailDrag = false;   // (a drag by the tail isn't taken into GPose: a plain hold there)
            copy.PairHolds = false;  // (nothing says they still have it there: let go of by reach, as ever)
            return copy;
        }
        // yours
        var mine = SetOf(me.Address);
        for(var s = 0; s < 2; s++) {
            if(gposeHandTaken[s] || preGposeHands[s] is not { Releasing: false, Leash: false, Slap: false } h) continue;
            var onto = There(h.Actor);
            if(onto == 0) continue;
            gposeHandTaken[s] = true;
            if(mine[s] == null) mine[s] = Taken(h, onto);
            gposeCrouch = true;   // (as it was going: the legs down to it there too - Crouch to reach)
        }
        // your pairs'
        foreach(var remote in remotes.Values) {
            if(remote.Owner == 0) continue;
            for(var s = 0; s < 2; s++) {
                if(remote.Hands[s] is not { Releasing: false, Leash: false, Slap: false } h || gposeOthersTaken.Contains((remote.Owner, s))) continue;
                var owner = There(remote.Owner);
                var onto = There(h.Actor);
                if(owner == 0 || onto == 0) continue;
                gposeOthersTaken.Add((remote.Owner, s));
                var set = SetOf(owner);
                if(set[s] == null) set[s] = Taken(h, onto);
            }
        }
        // your actors' hands on you: on your actor there
        foreach(var a in actorsShown)
            for(var s = 0; s < 2; s++)
                if(a.Hands[s] is { Releasing: false } h && h.Actor == self.Address) { gposeRetargeted.Add((h, h.Actor)); h.Actor = me.Address; }
        // the kiss
        if(!gposeKissTaken && preGposeKiss is { } kiss) {
            var onto = There(kiss.Actor);
            if(onto != 0 && posedAs.Address != me.Address) missing = true;   // (posed as someone else just now: once it's you again)
            else if(onto != 0) {
                gposeKissTaken = true;
                kissMine = (onto, kiss.Vertex); kissTilt = preGposeKissTilt; kissLocked = true;
                gposeCrouch = true;
            }
        }
        if(!missing && LoggingOn) Log.Warning("[gpose] grabs, hands held and kisses going: taken into GPose");
        return !missing;
    }

    private bool gposeDrawerOpen, gposeOpenedDps, gposeHeartWas, gposeLockWas;
    private float gposeDrawerShown;

    /// <summary>(The DPS window, GPose) a third tab at its side - a cogwheel, under the actors': GPose's own settings (the
    /// hand lock, crouching to reach, letting go, exporting a pose) - for the actor you pose as. Out by itself going in.</summary>
    internal void DrawGposeDrawer(Vector2 windowAt, Vector2 windowSize) {
        if(!Client.IsGPosing) { gposeDrawerShown = 0f; return; }
        var scale = ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var tab = 16f * scale;
        var tabHeight = 40f * scale;
        var wide = 390f * scale;
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (tab + wide) < view.Pos.X;
        var tabTop = windowAt.Y + ImGui.GetFontSize() + style.FramePadding.Y * 2 + 4f * scale + (ActorTabDown + 44f) * scale;
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav;
        if(gposeDrawerOpen) {
            // (under whichever of the other two panels is out)
            var alignBottom = 0f;
            var top = MathF.Max(tabTop, MathF.Max(alignBottom, actorPanelBottom) + 4f * scale);
            ImGui.SetNextWindowPos(new Vector2(right ? windowAt.X + windowSize.X + tab : windowAt.X - tab - wide, top), ImGuiCond.Always);
            ImGui.SetNextWindowSize(new Vector2(wide, 0f), ImGuiCond.Always);
            if(ImGui.Begin("##dpsgposedrawer", flags)) {
                ImGui.TextColored(new Vector4(1f, 0.6f, 0.85f, 1f), "集体动作");
                // (as the DPS window itself: rounded, the tiles' colours)
                SettingsWindow.DpsComboStyle(true);
                try { if(gposeWindow is GposeWindow settings) settings.GrabKiss(); } finally { SettingsWindow.DpsComboStyle(false); }
            }
            ImGui.End();
        }
        // the tab: a cogwheel
        ImGui.SetNextWindowPos(new Vector2(right ? windowAt.X + windowSize.X : windowAt.X - tab, tabTop), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(tab, tabHeight), ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0, 0, 0, 0));
        var shown = ImGui.Begin("##dpsgposetab", flags | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
        if(shown) {
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetWindowPos();
            var size = new Vector2(tab, tabHeight);
            ImGui.SetCursorScreenPos(at);
            if(ImGui.InvisibleButton("##gposedrawertab", size)) gposeDrawerOpen = !gposeDrawerOpen;
            var hovered = ImGui.IsItemHovered();
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(hovered ? ImGuiCol.ButtonHovered : ImGuiCol.Button), style.WindowRounding, right ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersLeft);
            SettingsWindow.IconText(draw, at + size / 2, Dalamud.Interface.FontAwesomeIcon.Cog, style.Colors[(int)ImGuiCol.Text], 0.75f);
            if(hovered) ImGui.SetTooltip(gposeDrawerOpen ? "收起集体动作设置" : "集体动作设置：手部锁定、弯腰跪下够到、松手、导出姿势");
        }
        ImGui.End();
    }

    private void GposeGiveHandsBack() {
        for(var s = 0; s < 2; s++) {
            hands[s] = preGposeHands[s] is { } h && ObjectAlive(h.Actor) ? h : null;
            preGposeHands[s] = null;
            // (a drag by the tail's hand - nothing keeps it now, no mouse holds it: let go, not left stuck on the tail)
            if(hands[s] is { TailDrag: true } dragged) {
                dragged.TailDrag = false;
                if(!dragged.Releasing) { LetPartGo(dragged); dragged.Releasing = true; }
            }
        }
        foreach(var (hold, was) in gposeRetargeted) if(ObjectAlive(was)) hold.Actor = was;
        gposeRetargeted.Clear();
        // (the kiss you were in: back in it)
        if(preGposeKiss is { } kiss && ObjectAlive(kiss.Actor)) { kissMine = kiss; kissTilt = preGposeKissTilt; kissLocked = preGposeKissLocked; }
        preGposeKiss = null;
    }

    private void GposeClear() {
        gposePuppet = 0;
        gposeHands.Clear();
        exportAsked.Clear();
        hands[0] = hands[1] = null;
        press = null;
    }

    /// <summary>The other actors' kept grabs, posed.</summary>
    private void ApplyGposeHands(List<nint> followed) {
        if(gposeHands.Count == 0) return;
        List<nint>? done = null;
        foreach(var (who, set) in gposeHands) {
            if(!ObjectAlive(who) || (set[0] == null && set[1] == null)) { (done ??= new()).Add(who); continue; }
            // (the actor whose hands the mouse has - Actor Hands: posed as yours are, as its own)
            if(who == actorHandsShown && actorHandsObject is { } asActor && asActor.Address == who) {
                if(HandsAfterKissFor(who, set)) { handsAfterKiss.Add((who, set, true)); continue; }
                handsScoped = set; selfScoped = asActor;
                try { ApplyHandSet(who, set, true, followed, true); } finally { handsScoped = null; selfScoped = null; }
                continue;
            }
            // (anyone else's kept there - an actor's of yours, let go of the mouse: the body still leans and turns to the reach)
            ApplyHandSet(who, set, false, followed, true);
        }
        if(done != null) foreach(var who in done) gposeHands.Remove(who);
    }

    private void RefreshGposeHands() {
        foreach(var set in gposeHands.Values) foreach(var hold in set) RefreshHold(hold);
    }

    // ---- export: the pose as it's drawn at the end of a frame (everything we did in it), every skeleton's bones by
    // name in model space - as Brio's .pose files have them
    private readonly HashSet<nint> exportAsked = new();
    private string exportSaid = string.Empty;

    private string PosesFolder => System.IO.Path.Combine(Interface.GetPluginConfigDirectory(), "Poses");

    /// <summary>(Render, last.) Exports asked for: written out now.</summary>
    private unsafe void GposeExportFrame() {
        if(exportAsked.Count == 0) return;
        var asked = exportAsked.ToList();
        exportAsked.Clear();
        foreach(var who in asked) {
            try {
                var json = PoseJson(who);
                if(json == null) { exportSaid = "读不到对方的骨骼。"; continue; }
                System.IO.Directory.CreateDirectory(PosesFolder);
                // (two in the same second - both asked at once: _2, _3, not one written over the other)
                var stamp = $"pose_{DateTime.Now:yyyyMMdd_HHmmss}";
                var file = System.IO.Path.Combine(PosesFolder, $"{stamp}.pose");
                for(var n = 2; System.IO.File.Exists(file); n++) file = System.IO.Path.Combine(PosesFolder, $"{stamp}_{n}.pose");
                System.IO.File.WriteAllText(file, json);
                exportSaid = "已保存 " + System.IO.Path.GetFileName(file);
                Log.Information($"[gpose] pose saved: {file}");
            } catch(Exception ex) {
                exportSaid = "保存失败（" + ex.GetType().Name + "）。";
                Log.Warning($"[gpose] pose export failed: {ex}");
            }
        }
    }

    private static string F3(Vector3 v) => FormattableString.Invariant($"{v.X}, {v.Y}, {v.Z}");
    private static string Q4(Quaternion q) => FormattableString.Invariant($"{q.X}, {q.Y}, {q.Z}, {q.W}");
    private static string BoneJson(Vector3 at, Quaternion turn, Vector3 scale) =>
        $"{{\"Position\":\"{F3(at)}\",\"Rotation\":\"{Q4(turn)}\",\"Scale\":\"{F3(scale)}\"}}";

    /// <summary>A Brio .pose file of this actor as drawn now (null: no skeleton).</summary>
    private static unsafe string? PoseJson(nint actor) {
        var draw = ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)actor)->GameObject.DrawObject;
        if(draw == null || draw->Object.GetObjectType() != FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase) return null;
        var skeleton = ((FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase*)draw)->Skeleton;
        if(skeleton == null || skeleton->PartialSkeletons == null) return null;
        var bones = new System.Text.StringBuilder();
        var seen = new HashSet<string>();
        for(var p = 0; p < skeleton->PartialSkeletonCount; p++) {
            var pose = skeleton->PartialSkeletons[p].GetHavokPose(0);
            if(pose == null || pose->Skeleton == null) continue;
            var names = pose->Skeleton->Bones;
            var count = Math.Min(names.Length, pose->ModelPose.Length);
            // (each further skeleton's first bone is the one it hangs on - the body's own: left to it)
            for(var i = p == 0 ? 0 : 1; i < count; i++) {
                var name = names[i].Name.String;
                if(string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                var t = pose->ModelPose[i];
                if(bones.Length > 0) bones.Append(',');
                bones.Append('"').Append(name).Append("\":").Append(BoneJson(
                    new Vector3(t.Translation.X, t.Translation.Y, t.Translation.Z),
                    new Quaternion(t.Rotation.X, t.Rotation.Y, t.Rotation.Z, t.Rotation.W),
                    new Vector3(t.Scale.X, t.Scale.Y, t.Scale.Z)));
            }
        }
        if(bones.Length == 0) return null;
        Root(actor, out var at, out var turn, out var scale);
        var none = BoneJson(Vector3.Zero, Quaternion.Identity, Vector3.Zero);
        var model = BoneJson(at, turn, scale);
        return "{\"FileExtension\":\".pose\",\"FileVersion\":3,\"TypeName\":\"Brio Pose\",\"ModelId\":0," +
            $"\"ModelDifference\":{none},\"ModelAbsoluteValues\":{model}," +
            $"\"Bones\":{{{bones}}},\"MainHand\":{{}},\"OffHand\":{{}},\"Prop\":{{}},\"Ornament\":{{}}," +
            $"\"Position\":\"{F3(at)}\",\"Rotation\":\"{Q4(turn)}\",\"Scale\":\"{F3(scale)}\"}}";
    }

    private sealed class GposeWindow : ZoomWindow {

        public GposeWindow(Plugin plugin) : base(plugin, "Slappy & Grabby - GPose###GrabbySlappyGpose",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse,
            icon: Dalamud.Interface.FontAwesomeIcon.Camera, defaultSize: new Vector2(440, 680), minSize: new Vector2(320, 280)) {
        }

        private static readonly string[] GposeTabLabels = { "抓取与亲吻", "DPS" };

        private int gposeTab;
        private int lastDrawnGposeTab = -1;
        private BezierTween gposeTabSlide;
        private BezierTween gposePageFade;
        private bool gposeTabSnapped;

        // (the scrollbar belongs to the tab page under the role combo and tabs - not to the window's fixed header)
        protected override bool ScrollBody => false;
        protected override bool ManageFrontOrder => true;

        private void PageScroll(string id, Action body) {
            var s = UiScale;
            if(gposeTab != lastDrawnGposeTab) {
                lastDrawnGposeTab = gposeTab;
                gposePageFade.ResetFrom(0f, 1f, 0.11f);
            }
            var pageAlpha = gposePageFade.Step(1f, UiTheme.DeltaTime, 0.11f, CurveMode.EaseOut);
            var avail = ImGui.GetContentRegionAvail();
            if(UiTheme.BeginScrollArea(id, new Vector2(avail.X, MathF.Max(20f, avail.Y)), out _, shadowPad: MathF.Round(8f * s))) {
                var pushedFade = pageAlpha < 0.995f;
                if(pushedFade) {
                    ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * pageAlpha);
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Round((1f - pageAlpha) * 4f * s));
                }
                body();
                if(pushedFade) ImGui.PopStyleVar();
            }
            UiTheme.EndScrollArea();
        }

        // (two tabs like the settings pages' own: the active pill slides between them, only the inactive one previews
        // on hover, and its rounded bottom eases into the rule underneath)
        private void GposeTabs() {
            var s = UiScale;
            var origin = UiTheme.Snap(ImGui.GetCursorScreenPos());
            var width = MathF.Floor(ImGui.GetContentRegionAvail().X);
            var draw = ImGui.GetWindowDrawList();
            var h = MathF.Round(32f * s);
            var gap = MathF.Round(4f * s);
            var padX = MathF.Round(16f * s);
            var radius = MathF.Round(8f * s);
            var tabX = new float[2];
            var tabW = new float[2];
            var cursor = 0f;
            for(var i = 0; i < 2; i++) {
                tabX[i] = cursor;
                tabW[i] = MathF.Ceiling(ImGui.CalcTextSize(GposeTabLabels[i]).X + padX * 2f);
                cursor += tabW[i] + gap;
            }
            if(!gposeTabSnapped) { gposeTabSnapped = true; gposeTabSlide.Snap(gposeTab); }
            var slide = Math.Clamp(gposeTabSlide.Step(gposeTab, UiTheme.DeltaTime, 0.16f, CurveMode.EaseOut), 0f, 1f);
            var indMin = UiTheme.Snap(new Vector2(origin.X + MathF.Round(tabX[0] + (tabX[1] - tabX[0]) * slide), origin.Y));
            var indMax = indMin + new Vector2(MathF.Round(tabW[0] + (tabW[1] - tabW[0]) * slide), h);
            var activeBg = UiTheme.CurrentDark ? UiTheme.Accent : UiTheme.AccentSoft;
            var activeInk = UiTheme.CurrentDark ? UiTheme.OnAccent : UiTheme.Accent;
            var lineY = origin.Y + h;
            draw.AddLine(new Vector2(origin.X, lineY), new Vector2(origin.X + width, lineY), ImGui.GetColorU32(UiTheme.Accent), 1f);
            UiTheme.DrawBevelBox(draw, indMin, indMax, activeBg, Vector4.Zero, radius, pressed: false, shadow: false);
            for(var i = 0; i < 2; i++) {
                var pos = UiTheme.Snap(origin + new Vector2(tabX[i], 0f));
                var tile = new Vector2(tabW[i], h);
                ImGui.SetCursorScreenPos(pos);
                if(ImGui.InvisibleButton($"##gposeTab{i}", tile)) gposeTab = i;
                var active = gposeTab == i;
                var hovered = ImGui.IsItemHovered();
                if(!active && hovered)
                    draw.AddRectFilled(pos, pos + tile, ImGui.GetColorU32(UiTheme.TileHover), radius);
                var colour = active ? activeInk : UiTheme.Text;
                var label = GposeTabLabels[i];
                var labelSz = ImGui.CalcTextSize(label);
                draw.AddText(UiTheme.Snap(new Vector2(MathF.Floor(pos.X + (tile.X - labelSz.X) * 0.5f), MathF.Floor(pos.Y + (h - labelSz.Y) * 0.5f))),
                    ImGui.GetColorU32(colour), label);
            }
            ImGui.SetCursorScreenPos(origin);
            ImGui.Dummy(new Vector2(width, h + MathF.Round(4f * s)));
        }

        protected override void DrawBody() {
            if(!Client.IsGPosing) { ImGui.TextDisabled("仅在集体动作中可用。"); return; }
            // Keep the DPS list's duplicate-name suffixes without rescanning Objects for every actor.
            var names = new Dictionary<nint, string>();
            foreach(var (address, name) in plugin.DpsPoseActors()) names[address] = name;
            var current = Targets.GPoseTarget is ICharacter t && t.ObjectIndex >= 200 ? t : null;
            var gposeActors = new List<IGameObject>();
            var gposeNames = new List<string>();
            var curIdx = -1;
            foreach(var obj in Objects) {
                if(obj.ObjectIndex < 200 || obj is not ICharacter || plugin.IsStandIn(obj.Address)) continue;
                if(current != null && current.Address == obj.Address) curIdx = gposeActors.Count;
                gposeActors.Add(obj);
                if(!names.TryGetValue(obj.Address, out var label)) {
                    label = obj.Name.TextValue;
                    if(label.Length == 0) label = $"Actor {obj.ObjectIndex}";
                    names[obj.Address] = label;
                }
                gposeNames.Add(label);
            }
            var actorWidth = MathF.Min(240 * UiScale, UiTheme.InnerAvailWidth - ImGui.CalcTextSize("角色").X - ImGui.GetStyle().ItemInnerSpacing.X);
            if(UiTheme.Combo("角色##gposeactor", ref curIdx, gposeNames.ToArray(), actorWidth) && curIdx >= 0 && curIdx < gposeActors.Count) {
                try { Targets.GPoseTarget = gposeActors[curIdx]; } catch(Exception) { }
            }
            if(plugin.gposeShowDps) {
                plugin.gposeShowDps = false;
                gposeTab = 1;
            }
            GposeTabs();
            if(gposeTab == 0) {
                PageScroll("##gpose_grab_scroll", GrabKiss);
            } else {
                PageScroll("##gpose_dps_scroll", () => {
                    plugin.FollowGposeTarget();
                    plugin.DrawHolePresetsRow(UiScale);
                    var editing = plugin.gposeEditing;
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + UiTheme.InnerAvailWidth);
                    ImGui.TextDisabled(editing == 0 ? "你的设置（仅限集体动作——退出时恢复）" : $"{names.GetValueOrDefault(editing, "-")} 的独立设置（仅限集体动作）");
                    ImGui.PopTextWrapPos();
                    if(plugin.DrawDpsSettingsFor(plugin.optionsWindow.Dps)) plugin.Save();
                });
            }
                if(Client.IsGPosing) plugin.QueueActorDrawer(this, ImGui.GetWindowPos(), ImGui.GetWindowSize(), ImGuiP.GetCurrentWindow().ID);
        }

        internal void GrabKiss() {
            var me = SelfActor();
            var locked = plugin.handLock;
            if(ImGui.Checkbox("手部锁定##gposelock", ref locked)) {
                if(locked) plugin.handLock = true; else plugin.UnlockGrabs();
            }
            if(plugin.config.HandLockKey != 0) UiTheme.SameLineCenteredText($"({ComboLabel(plugin.config.HandLockKey)})", UiTheme.TextMuted);
            // (GPose only: the legs take them down to a grab or a kiss - off, anyone down gets back up)
            ImGui.Checkbox("弯腰跪下够到##gposecrouch", ref plugin.gposeCrouch);
            // (off: this window stays shut going into GPose - /slappy dps still brings it up)
            if(ImGui.Checkbox("集体动作时自动打开##gposeautoopen", ref plugin.config.GposeAutoOpen)) plugin.Save();
            // letting go: each hand, the kiss, or all of it
            var hands = plugin.hands;
            if(ImGui.Button("松开：左手##gposeletl") && hands[0] != null) hands[0]!.Releasing = true;
            ImGui.SameLine();
            if(ImGui.Button("右手##gposeletr") && hands[1] != null) hands[1]!.Releasing = true;
            ImGui.SameLine();
            if(ImGui.Button("亲吻##gposeletk")) { plugin.kissMine = null; plugin.kissLocked = false; }
            ImGui.SameLine();
            if(ImGui.Button("全部##gposeleta")) {
                foreach(var h in hands) if(h != null) h.Releasing = true;
                plugin.kissMine = null; plugin.kissLocked = false;
            }
            ImGui.Separator();
            ImGui.TextUnformatted(me != null ? "以 " + plugin.NameOf(me.Address) + " 的身份抓取和亲吻" : "在集体动作中选中一个人。");
            if(me != null) {
                if(ImGui.Button("导出姿势##gposeexportme")) plugin.exportAsked.Add(me.Address);
            }
            // everyone else with grabs kept
            var others = plugin.gposeHands.Keys.Where(a => me == null || a != me.Address).ToList();
            if(others.Count > 0) {
                ImGui.Separator();
                foreach(var who in others) {
                    if(!plugin.ObjectAlive(who)) continue;
                    var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var smallH = ImGui.GetTextLineHeight();
                    var name = plugin.NameOf(who);
                    UiTheme.CenteredTextAt(rowAt, smallH, name);
                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X + ImGui.CalcTextSize(name).X + ImGui.GetStyle().ItemSpacing.X, rowAt.Y));
                    if(ImGui.SmallButton($"导出姿势##gposeexport{who}")) plugin.exportAsked.Add(who);
                    ImGui.SameLine();
                    if(ImGui.SmallButton($"松开##gposeletgo{who}") && plugin.gposeHands.TryGetValue(who, out var set))
                        foreach(var h in set) if(h != null) h.Releasing = true;
                }
            }
            ImGui.Separator();
            if(plugin.exportSaid.Length > 0) ImGui.TextDisabled(plugin.exportSaid);
            if(ImGui.SmallButton("打开姿势文件夹##gposefolder")) {
                try {
                    System.IO.Directory.CreateDirectory(plugin.PosesFolder);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = plugin.PosesFolder, UseShellExecute = true });
                } catch(Exception) { }
            }
        }
    }
}
