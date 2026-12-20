using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectStruct = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace GrabbySlappy;

// Actors of your own (the DPS window's pink tab): characters beside you, on your screen only - each a clone of you, or a
// look somebody saved to an MCDF file (its mods through a Penumbra collection of its own, its outfit and body through
// Glamourer, its sizes through Customize+). Several at once. Each is one of our own client characters, as the test copy
// is - so everything that takes a copy takes them: grabbed, held by the hand, leashed, carried - walked along with you
// then, and left where you let go - and a DPS: with you (Give / Receive on one targeted), or between any of you (the
// panel's Scene: who gives, who receives, where - as GPose's list). Each can have DPS settings and holes of its own
// (picked above the presets), be put into your animation (Set Anim), have you targeted (its head follows you), and be
// moved a little from where it stands, crouched (Actor Offset - gone again once it's led anywhere).
public sealed partial class Plugin {
    // (a look from a file: read in the background, then put on - Penumbra first, then, once it's drawn, the rest)
    private sealed class ActorLook {
        public string File = string.Empty, Folder = string.Empty;
        public Task<McdfLook>? Reading;
        public McdfLook? Read;
        public Guid Collection;
        public Guid Sizes;         // (its Customize+ profile, as put on it - taken off with it)
        public bool FromYou;       // (not from a file: you, as you were when it was made - a clone of you)
        public int Stage;          // (1 being read - not drawn yet; 2 its mods on, waiting to be drawn; 3 all on)
        public int Checks;         // (looked at again after it's all on: whether it kept it)
        public bool OthersCollection;   // (given another collection by someone else - Brio, by hand: theirs, left alone)
        public double Since;
    }

    private sealed class ActorOne {
        public nint Address;
        public ushort Index = ushort.MaxValue;
        public bool Drawn, Failed, SaidUntargetable, AnimsLent;
        public bool GameTargets = true;                // (the game lets it be targeted - as it said last)
        public string GameSays = string.Empty;         // (...and what it goes by: shown while it doesn't)
        public string Name = string.Empty;    // (a name of its own - a look from a file; none: a clone of you, yours to the other plugins)
        public string Label = string.Empty;   // (what it's called in the lists)
        public string Note = string.Empty;
        public Vector3 Offset;                // (moved: cm - its left, up, forward, as it faces)
        public float Turn;                    // (turned: degrees)
        public ushort Anim;                   // (the animation it's locked into - 0: its own)
        public float Crouch;                  // (down as the crouch key has you: 0 standing - CrouchMost)
        // (Actor Hands: the mouse's grabs, slaps and kisses are this one's - its own hands, its own kiss, what the mouse
        // was doing with them last; none of it is yours, none of it is sent)
        public bool HandsOn;
        public readonly HandHold?[] Hands = new HandHold?[2];
        public Press? Press;
        public (nint Actor, int Vertex)? KissMine;
        public Vector2 KissTilt, KissPressMouse;
        public bool KissLocked, KissHeldDown;
        public int WorldGrabSide = -1;
        public float Lift;                    // (a clone of you: drawn this much above where it stands - as your heels had you when it was made, m)
        public int AnimHold;                  // (frames left out of it: started over once they're up)
        public int AnimRestarts;
        public readonly Dictionary<string, string> AnimLent = new(StringComparer.OrdinalIgnoreCase);   // (your animation mods' files lent to its collection: game path - file)
        public readonly HashSet<string> AnimAsked = new(StringComparer.OrdinalIgnoreCase);             // (what it asked for that was looked up already)
        public bool TargetsYou;
        public ActorLook? Look;
    }

    private const int ActorsMost = 6;
    // (each with a look of its own needs a name of its own: who it is to Penumbra, Glamourer and Customize+;
    // these must pass the client's own player-name check - on the Chinese client Latin names are rejected,
    // only valid Chinese-character names are accepted)
    private static readonly string[] ActorNames = { "演员甲", "演员乙", "演员丙", "演员丁", "演员戊", "演员己" };
    private const string ActorModTag = "SlappyActor";
    private readonly List<ActorOne> actors = new();                       // (the UI's)
    private volatile nint[] actorAddresses = Array.Empty<nint>();         // (...who they are, for anything on any thread)
    private volatile ActorOne[] actorsShown = Array.Empty<ActorOne>();    // (...and for the bone update: their offsets)
    private readonly FileDialogManager actorFiles = new();
    internal bool actorDrawerOpen;
    internal float actorDrawerShown;
    private string actorSaid = string.Empty;   // (the last thing to say about spawning one, when there's none to say it on)

    internal bool IsActor(nint who) {
        if(who == 0) return false;
        foreach(var a in actorAddresses) if(a == who) return true;
        return false;
    }

    /// <summary>One of our own client characters standing in for a person: an actor - or the test copy.</summary>
    internal bool LocalOne(nint who) => who != 0 && (who == testClone || IsActor(who));

    /// <summary>Actors about (or GPose): each can have DPS settings of its own - picked above the presets, kept only while
    /// it's there (save them as a preset) - and who's in whom is picked by hand (the Scene), as GPose's actors are.</summary>
    internal bool SceneMode => Client.IsGPosing || actorAddresses.Length > 0;

    private ActorOne? ActorOfMine(nint who) { foreach(var a in actors) if(a.Address == who) return a; return null; }

    /// <summary>How far down an actor of yours is - in GPose, as GPose has it (posed as: the wheel's own).</summary>
    private float ActorCrouchNow(ActorOne a) =>
        !Client.IsGPosing ? a.Crouch : (SelfActor()?.Address ?? 0) == a.Address ? crouchLevel : gposeCrouchLevels.TryGetValue(a.Address, out var posed) ? posed : 0f;

    private void ActorCrouchPut(ActorOne a, float level) {
        a.Crouch = level;
        if(!Client.IsGPosing) return;
        if((SelfActor()?.Address ?? 0) == a.Address) crouchLevel = level;
        else if(level > 0.001f) gposeCrouchLevels[a.Address] = level;
        else gposeCrouchLevels.TryRemove(a.Address, out _);
    }

    /// <summary>How far down an actor of yours is crouched (any thread) - not one of yours: none.</summary>
    private float ActorCrouchOf(nint who) { foreach(var a in actorsShown) if(a.Address == who) return a.Crouch; return 0f; }

    // (Actor Hands - for the bone update: whose, and the game's object for it)
    private volatile nint actorHandsShown;
    private volatile Dalamud.Game.ClientState.Objects.Types.IGameObject? actorHandsObject;
    private ActorOne? actorHandsLast;   // (whose they were last frame: no longer - let go of, unless the hand lock's on)

    /// <summary>The actor whose hands the mouse has now: the one picked, Actor Hands ticked - not in GPose (there, your
    /// GPose target's are).</summary>
    private ActorOne? ActorHandsNow() => !Client.IsGPosing && ActorPicked() is { HandsOn: true, Drawn: true } a ? a : null;

    /// <summary>(Every frame, UI) the mouse's grabs, slaps and kisses worked out - for you, or, Actor Hands on, for the
    /// actor picked: "you" and "your hands" are the actor and its own for just that long (on this thread), and what the
    /// mouse was doing - the grab held, the kiss - is kept apart for each. Yours stay as they are meanwhile, and are all
    /// your pairs are ever sent.</summary>
    private void UpdateInteractionAs() {
        var a = ActorHandsNow();
        Dalamud.Game.ClientState.Objects.Types.IGameObject? obj = null;
        if(a != null) foreach(var o in Objects) if(o.Address == a.Address && o is Dalamud.Game.ClientState.Objects.Types.ICharacter) { obj = o; break; }
        if(obj == null) a = null;
        if(actorHandsLast != null && actorHandsLast != a) { if(!handLock) ActorHandsDrop(actorHandsLast); actorHandsLast = null; }
        if(a == null || obj == null) {
            if(actorHandsShown != 0) { actorHandsShown = 0; actorHandsObject = null; }
            UpdateInteraction();
            return;
        }
        actorHandsObject = obj;
        actorHandsShown = a.Address;
        actorHandsLast = a;
        void Swap() {
            (press, a.Press) = (a.Press, press);
            (kissMine, a.KissMine) = (a.KissMine, kissMine);
            (kissTilt, a.KissTilt) = (a.KissTilt, kissTilt);
            (kissPressMouse, a.KissPressMouse) = (a.KissPressMouse, kissPressMouse);
            (kissLocked, a.KissLocked) = (a.KissLocked, kissLocked);
            (kissHeldDown, a.KissHeldDown) = (a.KissHeldDown, kissHeldDown);
            (worldGrabSide, a.WorldGrabSide) = (a.WorldGrabSide, worldGrabSide);
        }
        Swap();
        handsScoped = a.Hands;
        selfScoped = obj;
        try { UpdateInteraction(); }
        finally {
            handsScoped = null;
            selfScoped = null;
            Swap();
            // (its hands: kept with the other kept grabs - seen by everything that looks at whose hand is where, and posed)
            if(a.Hands[0] != null || a.Hands[1] != null) gposeHands[a.Address] = a.Hands;
        }
    }

    /// <summary>An actor's own hands and kiss let go of (Actor Hands unticked with the hand lock off, the actor gone).</summary>
    private void ActorHandsDrop(ActorOne a) {
        for(var s = 0; s < 2; s++) if(a.Hands[s] is { Releasing: false } hold) hold.Releasing = true;
        a.Press = null;
        a.KissMine = null; a.KissLocked = a.KissHeldDown = false; a.KissTilt = default;
        a.WorldGrabSide = -1;
    }

    /// <summary>What an actor of yours is called in the lists - not one of yours: none.</summary>
    private string? ActorLabelOf(nint who) { foreach(var a in actorsShown) if(a.Address == who) return a.Label.Length > 0 ? a.Label : null; return null; }

    /// <summary>The actor picked in the panel (its row clicked - clicked again: none; a new one: picked as it's made).</summary>
    private ActorOne? ActorPicked() => ActorOfMine(Client.IsGPosing ? Targets.GPoseTarget?.Address ?? 0 : actorClicked);   // (GPose: the one you pose as there)

    /// <summary>An actor's controlled now - Actor Controls out of GPose; in GPose, someone other than yourself posed as.</summary>
    internal bool ActorControlOn => Client.IsGPosing ? gposePuppet != 0 && gposePuppet != (GposeSelfCopy()?.Address ?? 0) : ActorHandsNow() != null;
    internal float actorPanelBottom;   // (the screen's Y its panel ends at - 0: put away; the GPose settings' panel goes under it)
    private nint actorClicked;   // (the row last clicked in the panel: the one picked, whether or not the game took it as your target)

    /// <summary>An actor made your target where the usual way didn't take it.</summary>
    private unsafe void ActorTargetStraight(nint actor) {
        var system = FFXIVClientStructs.FFXIV.Client.Game.Control.TargetSystem.Instance();
        if(system == null || actor == 0 || (nint)system->Target == actor) return;
        system->Target = (GameObjectStruct*)actor;
    }

    private void ActorsChanged() {
        // (the same name twice in the lists: numbered)
        var seen = new Dictionary<string, int>();
        foreach(var a in actors) {
            var name = a.Look is { FromYou: false } look ? (look.Read?.Description is { Length: > 0 and <= 28 } about ? about : Path.GetFileNameWithoutExtension(look.File)) : "你的克隆体";
            name = name.Replace('#', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();   // (nothing the lists would take for an id)
            if(name.Length > 28) name = name[..28];
            if(name.Length == 0) name = "演员";
            seen[name] = seen.TryGetValue(name, out var n) ? n + 1 : 1;
            a.Label = seen[name] > 1 ? $"{name} ({seen[name]})" : name;
        }
        actorAddresses = actors.Select(a => a.Address).ToArray();
        actorsShown = actors.ToArray();
        ActorAnimWatch();
    }

    /// <summary>The actor's busy with you - hand in hand, on your leash, carried, or being walked along: where it is is
    /// yours then, not its offset's.</summary>
    private bool ActorLed(nint who) {
        if(who == 0) return false;
        if(IHoldHandOf(who) || MyLeashOn(who) || led.ContainsKey(LedKey(who))) return true;
        foreach(var c in carries) if(c.On && c.Target == who) return true;
        return false;
    }

    /// <summary>A new actor: one of our own client characters, made from you - a clone of you (yours to the other plugins:
    /// your mods, your outfit, your sizes) or, for a look of its own, nobody's: named, and no longer a copy of anyone.</summary>
    private void ActorCutsceneDetach(ushort index) {
        // (slots at or above 200 are in Penumbra.GameData's cutscene range until told otherwise: clear any parent so
        //  Glamourer/Customize+ identify the actor by its own name and home world instead of resolving to your player)
        try {
            var answer = Interface.GetIpcSubscriber<int, int, int>("Penumbra.SetCutsceneParentIndex.V5").InvokeFunc(index, -1);
            if(LoggingOn) Log.Warning($"[actor] slot {index} cutscene parent cleared: {answer}");
        } catch(Exception ex) {
            if(LoggingOn) Log.Warning($"[actor] slot {index} couldn't clear its cutscene parent: {ex.Message}");
        }
    }

    private unsafe ActorOne? ActorSpawn(bool ownLook) {
        if(Objects.LocalPlayer is not { } self) { actorSaid = "当前没有角色。"; return null; }
        if(actors.Count >= ActorsMost) { actorSaid = $"最多只能生成 {ActorsMost} 个演员。"; return null; }
        var com = ClientObjectManager.Instance();
        if(com == null) { actorSaid = "游戏当前没有空间生成演员。"; return null; }
        // (not the first slots: objects 200 and 201 are GPose's own - Penumbra, Glamourer and Customize+ take whatever's
        // there for you (201) or your GPose actor, so a look put on it lands on you or doesn't take. Those slots held
        // while another's made, then let go.)
        var held = new List<ushort>();
        uint index = 0xFFFFFFFF;
        GameObjectStruct* clone = null;
        for(var tries = 0; tries < 4; tries++) {
            index = com->CreateBattleCharacter();
            if(index == 0xFFFFFFFF) break;
            cloneIndices.Add((ushort)index);   // (taken away with every other copy of ours, whatever happens)
            clone = (GameObjectStruct*)com->GetObjectByIndex((ushort)index);
            if(clone == null || clone->ObjectIndex > 201) break;
            if(LoggingOn) Log.Warning($"[actor] slot {index} is object {clone->ObjectIndex} - GPose's: another");
            held.Add((ushort)index);
            clone = null;
            index = 0xFFFFFFFF;
        }
        foreach(var spare in held) DeleteCloneIndex(spare);
        if(index == 0xFFFFFFFF) { actorSaid = "没有空闲槽位可生成演员。"; return null; }
        if(clone == null) { DeleteCloneIndex((ushort)index); actorSaid = "游戏未生成角色。"; return null; }
        ActorCutsceneDetach((ushort)index);
        var source = (CharacterStruct*)self.Address;
        var made = (CharacterStruct*)clone;
        var copy = (GameObjectStruct*)clone;
        made->CharacterSetup.CopyFromCharacter(source, CharacterSetupContainer.CopyFlags.Position);
        var actor = new ActorOne { Address = (nint)clone, Index = (ushort)index };
        if(ownLook) {
            // (copied once more, from itself: whoever keeps track of whose copy a character is - Penumbra, Glamourer,
            // Customize+ each do - has it down as nobody's now. Still a copy of you, what's put on it lands on you)
            // (...what the game goes by to let it be targeted kept across that)
            var targetable = copy->TargetableStatus;
            var kind = copy->ObjectKind;
            var subKind = copy->SubKind;
            made->CharacterSetup.CopyFromCharacter(made, CharacterSetupContainer.CopyFlags.None);
            if(copy->TargetableStatus != targetable || copy->ObjectKind != kind || copy->SubKind != subKind) {
                if(LoggingOn) Log.Warning($"[actor] copied from itself: targetable 0x{(byte)targetable:X2} > 0x{(byte)copy->TargetableStatus:X2}, kind {kind}/{subKind} > {copy->ObjectKind}/{copy->SubKind} - put back");
                copy->TargetableStatus = targetable;
                copy->ObjectKind = kind;
                copy->SubKind = subKind;
            }
            Unparent(copy->ObjectIndex);
            var name = ActorNames.FirstOrDefault(n => actors.All(a => a.Name != n)) ?? string.Empty;
            if(name.Length > 0 && NameActor(actor.Address, name)) {
                actor.Name = name;
                // (a name used before - by an actor gone, or one from before the plugin restarted: what Glamourer kept for it
                // forgotten, or that look comes back on this one)
                GlamourerForget(name);
            }
        } else LinkCopy(copy->ObjectIndex, ((GameObjectStruct*)self.Address)->ObjectIndex);   // (your mods on it too)
        ApplyLook(made, LookOf(source));
        // (in front of you, facing you - each new one a step further to a side)
        var turn = self.Rotation;
        var forward = new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn));
        var left = new Vector3(forward.Z, 0, -forward.X);
        var aside = (actors.Count % 2 == 0 ? 1f : -1f) * ((actors.Count + 1) / 2) * 0.7f;
        var at = self.Position + forward * 0.8f + left * aside;
        copy->SetPosition(at.X, at.Y, at.Z);
        copy->SetRotation(turn + MathF.PI);
        actors.Add(actor);
        ActorsChanged();
        actorSaid = string.Empty;
        // (settings of its own from the start - a copy of yours: its sounds, its shaft, all of it go by them at once - and
        // the DPS settings turned to it: what's changed there now is this actor's)
        GposeEditActor(actor.Address);
        actorClicked = actor.Address;
        if(LoggingOn) Log.Warning($"[actor] made: slot {index}, object {copy->ObjectIndex}, kind {copy->ObjectKind}/{copy->SubKind}, targetable 0x{(byte)copy->TargetableStatus:X2}, {(ownLook ? $"its own (\"{actor.Name}\")" : "a clone of you")}");
        return actor;
    }

    /// <summary>A clone of you: you as you are now, kept - a look of its own (your mods' files, what you wear, your body,
    /// your sizes, as they are this moment), so what you change on yourself after doesn't change it. (Penumbra not
    /// telling what you're drawn with: a plain copy of you instead - that one does follow your look.)</summary>
    internal void SpawnActorClone() {
        if(LookOfYou() is not { } yours) {
            if(ActorSpawn(false) is { } linked) { linked.Lift = LiftOfYou(); linked.Note = "你的克隆体——会跟随你的外观（Penumbra 未提供你当前的装扮信息）。"; }
            return;
        }
        if(ActorSpawn(true) is not { } actor) return;
        actor.Lift = LiftOfYou();
        actor.Look = new ActorLook { FromYou = true, Stage = 1, Since = clock.Elapsed.TotalSeconds, Reading = Task.FromResult(yours) };
        ActorsChanged();
    }

    /// <summary>How high you're drawn above where you stand right now (a heels plugin's offset for your shoes): a clone of
    /// you is drawn as high. Not while you're swimming or lined up for a DPS (that's moved you too).</summary>
    private unsafe float LiftOfYou() {
        if(Objects.LocalPlayer is not { } self || SelfSwim() != 0 || lineUp != null || linedUpFor != null) return 0f;
        var me = (GameObjectStruct*)self.Address;
        if(me->DrawObject == null) return 0f;
        var lift = me->DrawObject->Object.Position.Y - me->Position.Y;
        return float.IsFinite(lift) && MathF.Abs(lift) > 0.002f ? Math.Clamp(lift, -0.1f, 0.6f) : 0f;
    }

    /// <summary>A clone of you made you again, as you are now.</summary>
    private unsafe void ActorLookRenew(ActorOne actor) {
        if(actor.Look is not { FromYou: true } || Objects.LocalPlayer is not { } self) return;
        if(LookOfYou() is not { } yours) { actor.Note = "Penumbra 未提供你当前的装扮信息——保持现状。"; return; }
        // (off, what it had taken off - its collection, its sizes - and on again from the start, as a new one's is)
        ActorLookDrop(actor);
        actor.AnimsLent = false;
        var obj = (GameObjectStruct*)actor.Address;
        obj->DisableDraw();
        actor.Drawn = false;
        ApplyLook((CharacterStruct*)actor.Address, LookOf((CharacterStruct*)self.Address));
        actor.Lift = LiftOfYou();
        actor.Look = new ActorLook { FromYou = true, Stage = 1, Since = clock.Elapsed.TotalSeconds, Reading = Task.FromResult(yours) };
        actor.Note = string.Empty;
        ActorsChanged();
    }

    /// <summary>You, as you're drawn now, as a look: each file a mod of yours puts in the game's place (and your
    /// animation mods' files, as far as they've been loaded), your mods' other changes, what you wear and your body
    /// (Glamourer's own text), your sizes (your Customize+ profile). None: Penumbra didn't say.</summary>
    private unsafe McdfLook? LookOfYou() {
        if(Objects.LocalPlayer is not { } self) return null;
        var index = ((GameObjectStruct*)self.Address)->ObjectIndex;
        var look = new McdfLook { Description = "你的克隆体" };
        try {
            var all = Interface.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>("Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new[] { index });
            if(all is not { Length: > 0 } || all[0] is not { } paths) return null;
            foreach(var (actual, gamePaths) in paths) {
                var bar = actual.LastIndexOf('|');
                var file = bar >= 0 ? actual[(bar + 1)..] : actual;
                if(file.Length == 0) continue;
                foreach(var gamePath in gamePaths)
                    if(!string.Equals(file.Replace('\\', '/'), gamePath, StringComparison.OrdinalIgnoreCase)) look.Redirects[gamePath] = file;
            }
        } catch(Exception ex) { Log.Warning($"[actor] what you're drawn with couldn't be asked: {ex.Message}"); return null; }
        foreach(var (gamePath, file) in animsMine) look.Redirects.TryAdd(gamePath, file);
        try { look.Manipulations = Interface.GetIpcSubscriber<string>("Penumbra.GetPlayerMetaManipulations").InvokeFunc() ?? string.Empty; }
        catch(Exception ex) { Log.Warning($"[actor] your mods' other changes couldn't be asked: {ex.Message}"); }
        try {
            var (code, state) = Interface.GetIpcSubscriber<int, uint, (int, string?)>("Glamourer.GetStateBase64").InvokeFunc(index, 0u);
            if(code == 0 && !string.IsNullOrEmpty(state)) look.Glamourer = state;
        } catch(Exception ex) { Log.Warning($"[actor] Glamourer: {ex.Message}"); }
        try {
            var (code, id) = Interface.GetIpcSubscriber<ushort, (int, Guid?)>("CustomizePlus.Profile.GetActiveProfileIdOnCharacter").InvokeFunc(index);
            if(code == 0 && id is { } profile) {
                var (got, sizes) = Interface.GetIpcSubscriber<Guid, (int, string?)>("CustomizePlus.Profile.GetByUniqueId").InvokeFunc(profile);
                if(got == 0 && !string.IsNullOrEmpty(sizes)) look.CustomizePlus = sizes;
            }
        } catch(Exception ex) { Log.Warning($"[actor] Customize+: {ex.Message}"); }
        if(LoggingOn) Log.Warning($"[actor] you, as a look: {look.Redirects.Count} files, other changes {(look.Manipulations.Length > 0 ? "yes" : "none")}, Glamourer {(look.Glamourer.Length > 0 ? "yes" : "none")}, sizes {(look.CustomizePlus.Length > 0 ? "yes" : "none")}");
        return look;
    }

    internal void SpawnActorFromFile(string path) {
        if(string.IsNullOrWhiteSpace(path) || !File.Exists(path)) { actorSaid = "文件不存在。"; return; }
        if(ActorSpawn(true) is not { } actor) return;
        var folder = Path.Combine(Path.GetTempPath(), "GrabbySlappy", "actor_" + Guid.NewGuid().ToString("N"));
        var keep = actors.Where(a => a.Look != null).Select(a => a.Look!.Folder).Append(folder).ToArray();
        var look = new ActorLook { File = path, Folder = folder, Stage = 1, Since = clock.Elapsed.TotalSeconds };
        look.Reading = Task.Run(() => { McdfReader.SweepOld(Path.GetDirectoryName(folder)!, keep); return McdfReader.Load(path, folder); });
        actor.Look = look;
        actor.Note = "正在读取文件…";
        ActorsChanged();
    }

    /// <summary>A name of its own (and your home world) on an actor of ours: who it is to Penumbra, Glamourer and
    /// Customize+. False: it couldn't be given one - or it would be yours.</summary>
    private unsafe bool NameActor(nint actor, string name) {
        if(actor == 0 || Objects.LocalPlayer is not { } self || string.Equals(self.Name.TextValue, name, StringComparison.OrdinalIgnoreCase)) return false;
        try {
            var bytes = Encoding.UTF8.GetBytes(name);
            var into = ((GameObjectStruct*)actor)->Name;
            if(bytes.Length == 0 || bytes.Length >= into.Length) return false;
            into.Clear();
            bytes.AsSpan().CopyTo(into);
            ((CharacterStruct*)actor)->HomeWorld = ((CharacterStruct*)self.Address)->HomeWorld;
            return true;
        } catch(Exception ex) { Log.Warning($"[actor] no name for it: {ex.Message}"); return false; }
    }

    /// <summary>An actor's look from a file taken off again: its sizes and collection gone, its files deleted.</summary>
    private void ActorLookDrop(ActorOne actor) {
        if(actor.Look is not { } look) return;
        actor.Look = null;
        if(look.Sizes != Guid.Empty)
            try { Interface.GetIpcSubscriber<Guid, int>("CustomizePlus.Profile.DeleteTemporaryProfileByUniqueId").InvokeFunc(look.Sizes); } catch(Exception) { }
        if(look.Collection != Guid.Empty)
            try { PenumbraFunc<Guid, int>("Penumbra.DeleteTemporaryCollection.V5", look.Collection); } catch(Exception) { }
        var folder = look.Folder;
        var reading = look.Reading;
        Task.Run(async () => {
            try { if(reading != null) await reading; } catch(Exception) { }
            McdfReader.DeleteFolder(folder);
        });
    }

    /// <summary>What Glamourer keeps for a name of ours forgotten: an actor given that name later doesn't come up in it.</summary>
    private void GlamourerForget(string name) {
        if(name.Length == 0) return;
        try {
            var answer = Interface.GetIpcSubscriber<string, ushort, uint, int>("Glamourer.DeletePlayerState").InvokeFunc(name, ushort.MaxValue, 0u);
            if(LoggingOn) Log.Warning($"[actor] Glamourer told to forget \"{name}\": {answer}");
        } catch(Exception) {
            // (no Glamourer: nothing kept)
        }
    }

    internal void ActorRemove(nint who) {
        if(ActorOfMine(who) is not { } actor) return;
        ActorHandsDrop(actor);
        gposeHands.Remove(actor.Address);
        ActorLookDrop(actor);
        GlamourerForget(actor.Name);
        actors.Remove(actor);
        ActorsChanged();
        if(actor.Index != ushort.MaxValue) DeleteCloneIndex(actor.Index);
    }

    /// <summary>(The plugin going) every actor gone, and what their looks took with them.</summary>
    private void ActorsRemoveAll() {
        foreach(var actor in actors.ToArray()) { ActorLookDrop(actor); GlamourerForget(actor.Name); if(actor.Index != ushort.MaxValue) DeleteCloneIndex(actor.Index); }
        actors.Clear();
        ActorsChanged();
    }

    /// <summary>(Every frame, UI) each actor: gone (a zone change, the game cleared it) - forgotten; its look from a file on
    /// its way; drawn once it's ready; you targeted or not; its offset gone while it's led; kept in its locked animation.</summary>
    private unsafe void UpdateActors() {
        animSelf = (Client.IsGPosing ? GposeSelfCopy()?.Address : Objects.LocalPlayer?.Address) ?? 0;   // (your animation mods, as they're loaded: remembered - Copy Anim)
        if(actors.Count == 0) { if(animWatched.Length > 0) animWatched = Array.Empty<nint>(); return; }
        UpdateActorAnims();
        var com = ClientObjectManager.Instance();
        var changed = false;
        for(var i = actors.Count - 1; i >= 0; i--) {
            var a = actors[i];
            if(com == null || (nint)com->GetObjectByIndex(a.Index) != a.Address) { ActorLookDrop(a); actors.RemoveAt(i); changed = true; continue; }
            var waits = UpdateActorLook(a);
            if(a.Failed) { actorSaid = a.Note; ActorLookDrop(a); actors.RemoveAt(i); DeleteCloneIndex(a.Index); changed = true; continue; }
            var obj = (GameObjectStruct*)a.Address;
            var chara = (CharacterStruct*)a.Address;
            if(!a.Drawn && !waits) { obj->EnableDraw(); a.Drawn = true; }
            // (yours to target - whatever the copying left it as)
            if(a.Drawn) {
                var flagsWere = (byte)obj->TargetableStatus;
                if((obj->TargetableStatus & ObjectTargetableFlags.IsTargetable) == 0) obj->TargetableStatus |= ObjectTargetableFlags.IsTargetable;
                // (...and what the game says of it after that - shown on its row while it says no)
                a.GameTargets = obj->GetIsTargetable();
                a.GameSays = $"T{flagsWere:X2} R{(int)obj->RenderFlags:X} K{(int)obj->ObjectKind}/{obj->SubKind}";
                if(LoggingOn && !a.SaidUntargetable && (!a.GameTargets || (flagsWere & (byte)ObjectTargetableFlags.IsTargetable) == 0)) {
                    a.SaidUntargetable = true;
                    Log.Warning($"[actor] {a.Label}: {(a.GameTargets ? "made targetable" : "the game won't target it")} ({a.GameSays})");
                }
            }
            // (it has you targeted, or not: its head turns to its target by itself)
            // (GPose: you there - your actor in it)
            if((Client.IsGPosing ? GposeSelfCopy() : Objects.LocalPlayer) is { } self) {
                var wanted = a.TargetsYou ? self.GameObjectId : 0xE0000000UL;
                if((ulong)chara->TargetId != wanted) chara->TargetId = wanted;
            }
            // (hand in hand, leashed, carried: where it is is yours - its own offset gone)
            var walked = led.ContainsKey(LedKey(a.Address));
            if((a.Offset != Vector3.Zero || a.Turn != 0f || a.Crouch != 0f) && ActorLed(a.Address)) { a.Offset = Vector3.Zero; a.Turn = 0f; a.Crouch = 0f; }
            // (locked into an animation: kept in it - but walked along, its walk)
            if(a.Anim != 0 && !walked) {
                // (being started over: a frame or two out of it first - then played anew, loaded by its mods as they are now)
                if(a.AnimHold > 0) {
                    if(--a.AnimHold == 0) { chara->Timeline.BaseOverride = a.Anim; chara->Timeline.TimelineSequencer.PlayTimeline(a.Anim); }
                } else {
                    if(chara->Timeline.BaseOverride != a.Anim) chara->Timeline.BaseOverride = a.Anim;
                    if(chara->Timeline.TimelineSequencer.GetSlotTimeline(0) != a.Anim) chara->Timeline.TimelineSequencer.PlayTimeline(a.Anim);
                }
            }
        }
        if(changed) ActorsChanged();
    }

    /// <summary>The animation files of your mods that one has loaded right now, remembered with the rest - the ones loaded
    /// before anything was listening (the plugin started since, GPose's own of you).</summary>
    private unsafe void AnimsOfNow(nint who) {
        var found = 0;
        try {
            var index = ((GameObjectStruct*)who)->ObjectIndex;
            var all = Interface.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>("Penumbra.GetGameObjectResourcePaths.V5").InvokeFunc(new[] { index });
            if(all is not { Length: > 0 } || all[0] is not { } paths) return;
            foreach(var (actual, gamePaths) in paths) {
                var bar = actual.LastIndexOf('|');
                var file = bar >= 0 ? actual[(bar + 1)..] : actual;
                if(!OnDisk(file)) continue;
                foreach(var gamePath in gamePaths)
                    if(AnimFile(gamePath) && (animsMine.Count < 6000 || animsMine.ContainsKey(gamePath))) { animsMine[gamePath] = file; found++; }
            }
        } catch(Exception ex) { Log.Warning($"[actor] what's loaded now couldn't be asked: {ex.Message}"); }
        if(LoggingOn) Log.Warning($"[actor] set anim: {found} modded animation files loaded on you now, {animsMine.Count} known in all");
    }

    /// <summary>The actor locked into the animation you're in now - it stays in it whatever you do after, till it's let go.</summary>
    private unsafe void ActorCopyAnim(ActorOne actor) {
        // (GPose: the one you're in there - your own character as posed, not the one left outside)
        if((Client.IsGPosing ? GposeSelfCopy() : Objects.LocalPlayer) is not { } self) return;
        var mine = ((CharacterStruct*)self.Address)->Timeline.TimelineSequencer.GetSlotTimeline(0);
        if(mine == 0) mine = ((CharacterStruct*)self.Address)->Timeline.BaseOverride;   // (set there by a posing tool: that one)
        if(mine == 0) { actor.Note = "没有可复制的动画。"; return; }
        var chara = (CharacterStruct*)actor.Address;
        // (a look of its own: its own mods - yours for this animation lent to it first, so it's loaded as yours is)
        actor.AnimLent.Clear();
        actor.AnimAsked.Clear();
        actor.AnimRestarts = 0;
        AnimsOfNow(self.Address);
        ActorLendKnown(actor);
        ActorLendApply(actor);
        actor.Anim = mine;
        // (started over, whatever it was in: loaded again, by its mods as they are now)
        ActorAnimOver(actor);
        ActorAnimWatch();
    }

    private const string ActorAnimTag = "SlappyActorAnim";
    private const int ActorAnimPriority = 5;
    // (your animation mods as your character's loaded them since the plugin started: game path - your mod's file)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> animsMine = new(StringComparer.OrdinalIgnoreCase);
    // (what an actor locked into your animation asked the game for and got unmodded: looked up among yours)
    private readonly System.Collections.Concurrent.ConcurrentQueue<(nint Actor, string GamePath)> animsAsked = new();
    private volatile nint animSelf;                                  // (you - for the listener, on whatever thread)
    private volatile nint[] animWatched = Array.Empty<nint>();       // (the actors whose loading is listened to)
    private Dalamud.Plugin.Ipc.ICallGateSubscriber<nint, string, string, object?>? animListener;

    private static bool AnimFile(string path) {
        var dot = path.LastIndexOf('.');
        if(dot < 0 || path.Length - dot is < 4 or > 5) return false;
        var end = path.AsSpan(dot + 1);
        return end.Equals("pap", StringComparison.OrdinalIgnoreCase) || end.Equals("tmb", StringComparison.OrdinalIgnoreCase) || end.Equals("avfx", StringComparison.OrdinalIgnoreCase) ||
               end.Equals("atex", StringComparison.OrdinalIgnoreCase) || end.Equals("scd", StringComparison.OrdinalIgnoreCase);
    }

    private static bool OnDisk(string path) => path.Length > 3 && ((path[1] == ':' && (path[2] == '\\' || path[2] == '/')) || (path[0] == '\\' && path[1] == '\\'));

    /// <summary>(Penumbra's, on whatever thread loads a file - kept short) a file some character asked the game for, and
    /// what it got: yours - an animation of a mod of yours, remembered; an actor's locked into your animation - one it
    /// got unmodded, asked about.</summary>
    private void OnPathResolved(nint who, string gamePath, string resolved) {
        try {
            if(who == 0 || string.IsNullOrEmpty(gamePath)) return;
            var mine = who == animSelf;
            if(!mine && Array.IndexOf(animWatched, who) < 0) return;
            if(!AnimFile(gamePath)) return;
            var bar = resolved?.LastIndexOf('|') ?? -1;
            var file = resolved == null ? string.Empty : bar >= 0 ? resolved[(bar + 1)..] : resolved;
            var modded = OnDisk(file);
            if(mine) {
                if(!modded) animsMine.TryRemove(gamePath, out _);
                else if(animsMine.Count < 6000 || animsMine.ContainsKey(gamePath)) animsMine[gamePath] = file;
            } else if(!modded && animsAsked.Count < 512) animsAsked.Enqueue((who, gamePath));
        } catch(Exception) { }
    }

    /// <summary>(The plugin starting) what characters load listened to - Penumbra tells, if it's there (now or later).</summary>
    private void ActorAnimsListen() {
        try {
            animListener = Interface.GetIpcSubscriber<nint, string, string, object?>("Penumbra.GameObjectResourcePathResolved");
            animListener.Subscribe(OnPathResolved);
        } catch(Exception ex) { animListener = null; Log.Warning($"[actor] loading can't be listened to: {ex.Message}"); }
    }

    private void ActorAnimsUnlisten() {
        try { animListener?.Unsubscribe(OnPathResolved); } catch(Exception) { }
        animListener = null;
    }

    private void ActorAnimWatch() {
        var watched = actors.Where(a => a.Anim != 0 && a.Look is { } look && look.Collection != Guid.Empty).Select(a => a.Address).ToArray();
        if(!watched.AsSpan().SequenceEqual(animWatched)) animWatched = watched;
    }

    /// <summary>A body animation's path for another race ("c0801" - yours, or the actor's); not a body's: as it is.</summary>
    private static string AnimPathFor(string gamePath, string code) => BodyAnim(gamePath) ? "chara/human/" + code + gamePath[17..] : gamePath;

    /// <summary>A body's own file ("chara/human/c0801/..."): kept by race.</summary>
    private static bool BodyAnim(string gamePath) => gamePath.Length > 18 && gamePath[17] == '/' && gamePath.StartsWith("chara/human/c", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] HumanCodes = { "c0101", "c0201", "c0301", "c0401", "c0501", "c0601", "c0701", "c0801", "c0901", "c1001", "c1101", "c1201", "c1301", "c1401", "c1501", "c1601", "c1701", "c1801" };

    /// <summary>An actor with a look of its own has mods of its own - not your animation mods: every animation file of a
    /// mod of yours your character has loaded, lent to it - a body's for every race's path (yours is asked for by your
    /// race, the actor asks by its own). A clone of you has your mods already.</summary>
    private void ActorLendKnown(ActorOne actor) {
        if(actor.Look is not { } look || look.Collection == Guid.Empty) return;
        foreach(var (gamePath, file) in animsMine) {
            actor.AnimLent[gamePath] = file;
            if(BodyAnim(gamePath)) foreach(var code in HumanCodes) actor.AnimLent.TryAdd(AnimPathFor(gamePath, code), file);
        }
    }

    /// <summary>What's lent put on the actor's collection, over its own mods (none lent: none put).</summary>
    private void ActorLendApply(ActorOne actor) {
        if(actor.Look is not { } look || look.Collection == Guid.Empty) return;
        try {
            if(actor.AnimsLent) PenumbraFunc<string, Guid, int, int>("Penumbra.RemoveTemporaryMod.V5", ActorAnimTag, look.Collection, ActorAnimPriority);
            actor.AnimsLent = false;
            if(actor.AnimLent.Count == 0) return;
            var added = PenumbraFunc<string, Guid, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryMod.V5", ActorAnimTag, look.Collection, new Dictionary<string, string>(actor.AnimLent), string.Empty, ActorAnimPriority);
            actor.AnimsLent = added == 0;
            if(LoggingOn || added != 0) Log.Warning($"[actor] {actor.AnimLent.Count} animation paths of yours lent to {actor.Label}: {added} (0: taken)");
        } catch(Exception ex) { Log.Warning($"[actor] your animation mods couldn't be lent: {ex.Message}"); }
    }

    /// <summary>Your own collection's file for a game path - none: no mod of yours changes it.</summary>
    private static string? MineOnDisk(string gamePath) {
        foreach(var label in new[] { "Penumbra.ResolvePlayerPath", "Penumbra.ResolvePlayerPath.V5" }) {
            try {
                var file = Interface.GetIpcSubscriber<string, string>(label).InvokeFunc(gamePath);
                return file != null && OnDisk(file) ? file : null;
            } catch(Exception) {
                // (that name not there: the other)
            }
        }
        return null;
    }

    /// <summary>(Every frame, UI) what the actors locked into your animation asked for and got unmodded: yours for it - by
    /// its own path, or your race's - lent too, and the animation started over to load it. (The ones your character
    /// hadn't loaded since the plugin started - or a modded animation that asks for files of its own.)</summary>
    private unsafe void UpdateActorAnims() {
        if(animsAsked.IsEmpty) return;
        var mine = Objects.LocalPlayer is { } self ? $"c{DrawnRace(self.Address, out _):0000}" : string.Empty;
        HashSet<ActorOne>? more = null;
        while(animsAsked.TryDequeue(out var asked)) {
            if(ActorOfMine(asked.Actor) is not { Anim: not 0, Look: not null } actor) continue;
            if(actor.AnimLent.ContainsKey(asked.GamePath) || actor.AnimAsked.Count >= 512 || !actor.AnimAsked.Add(asked.GamePath)) continue;
            string? file = null;
            var asMine = mine.Length == 5 ? AnimPathFor(asked.GamePath, mine) : asked.GamePath;
            if(asMine != asked.GamePath) file = animsMine.TryGetValue(asMine, out var known) ? known : MineOnDisk(asMine);
            file ??= animsMine.TryGetValue(asked.GamePath, out var same) ? same : MineOnDisk(asked.GamePath);
            // (...or whichever race's yours was loaded by: some go by another race's)
            if(file == null && BodyAnim(asked.GamePath))
                foreach(var code in HumanCodes) if(animsMine.TryGetValue(AnimPathFor(asked.GamePath, code), out var other)) { file = other; break; }
            if(LoggingOn) Log.Warning($"[actor] {actor.Label} got {asked.GamePath} unmodded - yours: {(file == null ? "none" : "found")}");
            if(file == null) continue;
            actor.AnimLent[asked.GamePath] = file;
            (more ??= new()).Add(actor);
        }
        if(more == null) return;
        foreach(var actor in more) {
            ActorLendApply(actor);
            // (started over, to load what it has now - a few times at most: a modded animation may ask for more files)
            if(actor.AnimRestarts++ < 4) ActorAnimOver(actor);
        }
    }

    /// <summary>The actor's animation started over: out of it for a moment (standing), then - UpdateActors - played anew.</summary>
    private unsafe void ActorAnimOver(ActorOne actor) {
        var chara = (CharacterStruct*)actor.Address;
        chara->Timeline.BaseOverride = 0;
        if(chara->Timeline.TimelineSequencer.GetSlotTimeline(0) == actor.Anim) chara->Timeline.TimelineSequencer.PlayTimeline(ActorIdle);
        actor.AnimHold = 3;
    }
    private const ushort ActorIdle = 3;   // (the game's plain standing)

    private unsafe void ActorFreeAnim(ActorOne actor) {
        if(actor.AnimsLent && actor.Look is { } look && look.Collection != Guid.Empty) {
            try { PenumbraFunc<string, Guid, int, int>("Penumbra.RemoveTemporaryMod.V5", ActorAnimTag, look.Collection, ActorAnimPriority); } catch(Exception) { }
        }
        actor.AnimsLent = false;
        actor.AnimLent.Clear();
        actor.AnimAsked.Clear();
        actor.Anim = 0;
        actor.AnimHold = 0;
        ((CharacterStruct*)actor.Address)->Timeline.BaseOverride = 0;
        ActorAnimWatch();
    }

    /// <summary>(The bone update, first) each actor moved off where it stands by its offset: its whole model, round its feet.</summary>
    private unsafe void LayActors() {
        var shown = actorsShown;
        if(shown.Length == 0) return;
        foreach(var a in shown) {
            if(!a.Drawn || (a.Offset == Vector3.Zero && a.Turn == 0f && a.Lift == 0f) || !IsActor(a.Address)) continue;
            var copy = (GameObjectStruct*)a.Address;
            var draw = copy->DrawObject;
            if(draw == null) continue;
            var pose = Pose(a.Address, out var skeleton);
            if(pose == null || skeleton == null) continue;
            var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, copy->Rotation);
            var turn = Quaternion.Normalize(yaw * Quaternion.CreateFromAxisAngle(Vector3.UnitY, a.Turn * MathF.PI / 180f));
            var at = (Vector3)copy->Position + Vector3.Transform(a.Offset / 100f, yaw) + new Vector3(0f, a.Lift, 0f);
            if(!float.IsFinite(at.X + at.Y + at.Z) || !float.IsFinite(turn.W)) continue;
            draw->Object.Position = at;
            draw->Object.Rotation = turn;
            skeleton->Transform.Position = at;
            skeleton->Transform.Rotation = turn;
        }
    }

    /// <summary>(Every frame, before an actor's drawn) its look from a file on its way: read - its mods given to Penumbra
    /// for this actor alone - then, drawn, what it wears and its body through Glamourer, its sizes through Customize+.
    /// True: not to be drawn yet.</summary>
    private unsafe bool UpdateActorLook(ActorOne actor) {
        if(actor.Look is not { } look) return false;
        var now = clock.Elapsed.TotalSeconds;
        var index = ((GameObjectStruct*)actor.Address)->ObjectIndex;
        if(look.Stage == 1) {
            if(look.Reading is not { IsCompleted: true } reading) return true;
            if(reading.IsFaulted || reading.IsCanceled) {
                var why = reading.Exception?.GetBaseException().Message ?? "it couldn't be read";
                Log.Warning($"[actor] the look file couldn't be read: {why}");
                actor.Note = $"无法读取该文件：{why}";
                actor.Failed = true;
                return false;
            }
            look.Read = reading.Result;
            ActorsChanged();   // (its description: its name in the lists)
            // (no name of its own: nothing put on it - it'd land on you)
            if(actor.Name.Length == 0) {
                Log.Warning("[actor] the actor has no name of its own - the look left off");
                look.Stage = 3;
                actor.Note = "无法为该演员设置独立外观——将以你的外观显示。";
                return false;
            }
            // (its mods: a collection of its own in Penumbra, this actor's alone)
            actor.Note = string.Empty;
            try {
                var (made, collection) = PenumbraFunc<string, string, (int, Guid)>("Penumbra.CreateTemporaryCollection.V6", "GrabbySlappy", actor.Name);
                if(made == 0 && collection != Guid.Empty) {
                    look.Collection = collection;
                    var added = PenumbraFunc<string, Guid, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryMod.V5", ActorModTag, collection, look.Read.Redirects, look.Read.Manipulations, 0);
                    var assigned = PenumbraFunc<Guid, int, bool, int>("Penumbra.AssignTemporaryCollection.V5", collection, index, true);
                    if(LoggingOn || added != 0 || assigned != 0) Log.Warning($"[actor] {look.Read.Redirects.Count} files of the look given to Penumbra: mod {added}, collection {assigned} (0: taken)");
                    if(added != 0 || assigned != 0) actor.Note = $"Penumbra 未接受该外观的 Mod（{added}/{assigned}）。";
                    // (locked into your animation already - made you again: your animation mods on its new collection too)
                    actor.AnimsLent = false;
                    if(actor.Anim != 0) ActorLendApply(actor);
                } else Log.Warning($"[actor] Penumbra made no collection for the look ({made})");
            } catch(Exception ex) {
                Log.Warning($"[actor] Penumbra couldn't take the look's mods: {ex.Message}");
                actor.Note = "未安装 Penumbra——显示时不包含该文件的 Mod。";
            }
            look.Stage = 2;
            look.Since = now;
            return false;
        }
        if(look.Stage == 2) {
            // (drawn, and a moment after: what it wears, its body - then its sizes)
            if(((GameObjectStruct*)actor.Address)->DrawObject == null || now - look.Since < 0.4) return false;
            var said = new List<string>();
            if(look.Read is { Glamourer.Length: > 0 } read)
                try {
                    // (what it wears and its body both - not locked, not "once": Glamourer keeps it on through a redraw)
                    var answer = Interface.GetIpcSubscriber<object, int, uint, ulong, int>("Glamourer.ApplyState").InvokeFunc(read.Glamourer, index, 0u, 6ul);
                    if(LoggingOn || answer != 0) Log.Warning($"[actor] Glamourer answered {answer} to the look (0: taken)");
                    if(answer != 0) said.Add($"Glamourer 未接受该外观（{answer}）");
                } catch(Exception ex) { said.Add("未安装 Glamourer"); Log.Warning($"[actor] Glamourer: {ex.Message}"); }
            if(look.Read is { CustomizePlus.Length: > 0 } sized && Objects.LocalPlayer is { } self)
                try {
                    var (code, profile) = Interface.GetIpcSubscriber<ushort, string, (int, Guid?)>("CustomizePlus.Profile.SetTemporaryProfileOnCharacter").InvokeFunc((ushort)index, sized.CustomizePlus);
                    if(code == 0 && profile is { } put) {
                        // (taken for you after all, and put on you instead: off again at once - never left on you)
                        var (_, mine) = Interface.GetIpcSubscriber<ushort, (int, Guid?)>("CustomizePlus.Profile.GetActiveProfileIdOnCharacter").InvokeFunc(((GameObjectStruct*)self.Address)->ObjectIndex);
                        if(mine == put) {
                            Interface.GetIpcSubscriber<Guid, int>("CustomizePlus.Profile.DeleteTemporaryProfileByUniqueId").InvokeFunc(put);
                            said.Add("Customize+ 将外观应用到了你身上——已跳过体型设置");
                            Log.Warning("[actor] Customize+ put the look's sizes on you, not the actor - taken off again");
                        } else look.Sizes = put;
                    } else Log.Warning($"[actor] Customize+ answered {code} to the look's sizes");
                } catch(Exception ex) { Log.Warning($"[actor] Customize+: {ex.Message}"); }
            look.Stage = 3;
            look.Since = now;
            look.Checks = 0;
            if(LoggingOn) Log.Warning($"[actor] look on: object {index}, named \"{NameOf(actor.Address)}\"");
            if(said.Count > 0) actor.Note = string.Join(", ", said) + ".";
            return false;
        }
        // (all on: looked at again a second, then three, after - whether it kept it; what it lost put back)
        if(look.Stage == 3 && look.Checks < 2 && now - look.Since >= (look.Checks == 0 ? 1.0 : 3.0)) {
            look.Checks++;
            ActorLookCheck(actor, look, index);
        }
        return false;
    }

    /// <summary>The look made sure of: Penumbra still giving it its own mods (not, or no more: given again, and drawn
    /// again to load them), and what it wears and its body put on again through Glamourer - whatever Glamourer had kept
    /// for that name, or a redraw, may have put over it.</summary>
    private unsafe void ActorLookCheck(ActorOne actor, ActorLook look, ushort index) {
        if(((GameObjectStruct*)actor.Address)->DrawObject == null || look.Read is not { } read) return;
        var redrawn = false;
        // (its own collection given again only at the first look - just made, a redraw may have lost it. Later, another
        // collection on it is someone's choice (Brio, by hand - other mods, animations): left alone. Given ours back each
        // time, the two took turns drawing it again, on and on)
        if(look.Collection != Guid.Empty && !look.OthersCollection)
            try {
                var (valid, _, (id, _)) = Interface.GetIpcSubscriber<int, (bool, bool, (Guid, string))>("Penumbra.GetCollectionForObject.V5").InvokeFunc(index);
                if(valid && id != look.Collection && look.Checks > 1) {
                    look.OthersCollection = true;
                    Log.Warning($"[actor] {actor.Label} was given another collection - left on it");
                } else if(valid && id != look.Collection) {
                    var assigned = PenumbraFunc<Guid, int, bool, int>("Penumbra.AssignTemporaryCollection.V5", look.Collection, index, true);
                    Interface.GetIpcSubscriber<int, int, object?>("Penumbra.RedrawObject.V5").InvokeAction(index, 0);
                    redrawn = true;
                    Log.Warning($"[actor] {actor.Label} wasn't drawn with its own mods - given them again ({assigned}) and drawn again");
                }
            } catch(Exception ex) { if(LoggingOn) Log.Warning($"[actor] Penumbra couldn't be asked about it: {ex.Message}"); }
        if(read.Glamourer.Length > 0)
            try {
                var answer = Interface.GetIpcSubscriber<object, int, uint, ulong, int>("Glamourer.ApplyState").InvokeFunc(read.Glamourer, index, 0u, 6ul);
                if(LoggingOn || answer != 0) Log.Warning($"[actor] {actor.Label}: its look put on again ({answer}){(redrawn ? ", after drawing it again" : string.Empty)}");
            } catch(Exception) { }
        look.Since = clock.Elapsed.TotalSeconds;
    }

    // ---------------------------------------------------------------- the drawer (the DPS / GPose side tab)

    private const float ActorTabDown = 44f;   // (kept for DrawGposeDrawer layout reference)
    private bool actorOffsetOpen, actorSceneOpen;
    private float actorTabHeat, actorOffsetChevron, actorSceneChevron, actorDrawerContentH;
    private nint sceneGiver, sceneReceiver;
    private int sceneSpot;
    private static readonly int[] SceneSpots = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };

    private PanelWindow? actorDrawerHost;
    private Vector2 actorDrawerHostPos, actorDrawerHostSize;
    private uint actorDrawerHostId;
    private int actorDrawerHostFrame = -1;

    internal void QueueActorDrawer(PanelWindow host, Vector2 windowAt, Vector2 windowSize, uint hostWindowId) {
        actorDrawerHost = host;
        actorDrawerHostPos = windowAt;
        actorDrawerHostSize = windowSize;
        actorDrawerHostId = hostWindowId;
        actorDrawerHostFrame = ImGui.GetFrameCount();
    }

    private void DrawQueuedActorDrawer() {
        if(GameGui.GameUiHidden || actorDrawerHost == null || actorDrawerHostFrame != ImGui.GetFrameCount()) {
            actorPanelBottom = 0f;
            return;
        }
        var host = actorDrawerHost;
        var animating = host.Panel.HasMotionThisFrame || host.Panel.Animating;
        var first = ImGui.GetCurrentContext().WindowsActiveCount;
        DrawActorDrawer(actorDrawerHostPos, actorDrawerHostSize, actorDrawerHostId, noInputs: animating);
        if(host.Panel.HasMotionThisFrame)
            host.Panel.ApplyMotionToAttached(first, ImGui.GetCurrentContext().WindowsActiveCount);
    }

    private static void ActorDrawerKeepAboveId(uint targetWindowId) =>
        UiSideTabs.BringJustAbove(ImGuiP.GetCurrentWindow(), targetWindowId);

    // Draws a seamless drawer shell attached to the parent edge: concave Bezier shoulders join the
    // parent 1px border centreline with vertical tangents, opaque WindowBg covers the parent seam,
    // and only the outer contour is stroked so there is no divider line between parent and drawer.
    private static void DrawActorDrawerShell(ImDrawListPtr draw, float edgeX, float top, float bottom, float visibleW, int side,
        float shoulderTop, float shoulderBot, float radius, float alpha, float shadowAlpha) {
        if(visibleW <= 0.5f || bottom <= top || alpha <= 0.005f) return;
        float s = UiTheme.Scale;
        float h = bottom - top;
        float r = MathF.Min(radius, MathF.Min(visibleW * 0.5f, h * 0.5f));
        float shT = MathF.Min(shoulderTop, MathF.Max(0f, visibleW - r));
        float shB = MathF.Min(shoulderBot, MathF.Max(0f, visibleW - r));
        float rimX = edgeX - side * 0.5f;
        float seamX = edgeX - side * 1.5f;
        float outerX = edgeX + side * visibleW;
        float outerRimX = outerX - side * 0.5f;
        float topRim = top + 0.5f;
        float botRim = bottom - 0.5f;
        float rStroke = MathF.Max(0.5f, r - 0.5f);

        const int seg = 8;
        // Build outer contour from top shoulder -> top edge -> outer top corner -> outer edge -> outer bottom corner -> bottom edge -> bottom shoulder.
        var outline = new List<Vector2>(seg * 4 + 8);
        if(shT > 0.5f) {
            for(int i = 0; i <= seg; i++) {
                float u = i / (float)seg;
                float inv = 1f - u;
                // Cubic Bezier from (rimX, topRim - shT) with vertical tangent into (edgeX + side * shT, topRim) with horizontal tangent.
                float p0x = rimX, p0y = topRim - shT;
                float p1x = rimX, p1y = topRim - shT * 0.25f;
                float p2x = edgeX + side * shT * 0.25f, p2y = topRim;
                float p3x = edgeX + side * shT, p3y = topRim;
                float x = inv * inv * inv * p0x + 3f * inv * inv * u * p1x + 3f * inv * u * u * p2x + u * u * u * p3x;
                float y = inv * inv * inv * p0y + 3f * inv * inv * u * p1y + 3f * inv * u * u * p2y + u * u * u * p3y;
                outline.Add(new Vector2(x, y));
            }
        } else {
            outline.Add(new Vector2(rimX, topRim));
        }

        // Top-outer rounded corner
        float cTopX = outerRimX - side * rStroke;
        float cTopY = topRim + rStroke;
        for(int i = 0; i <= seg; i++) {
            float a = -MathF.PI * 0.5f + (MathF.PI * 0.5f) * (i / (float)seg);
            var (sin, cos) = MathF.SinCos(a);
            outline.Add(new Vector2(cTopX + side * cos * rStroke, cTopY + sin * rStroke));
        }

        // Bottom-outer rounded corner
        float cBotX = outerRimX - side * rStroke;
        float cBotY = botRim - rStroke;
        for(int i = 0; i <= seg; i++) {
            float a = (MathF.PI * 0.5f) * (i / (float)seg);
            var (sin, cos) = MathF.SinCos(a);
            outline.Add(new Vector2(cBotX + side * cos * rStroke, cBotY + sin * rStroke));
        }

        if(shB > 0.5f) {
            for(int i = 0; i <= seg; i++) {
                float u = i / (float)seg;
                float inv = 1f - u;
                float p0x = edgeX + side * shB, p0y = botRim;
                float p1x = edgeX + side * shB * 0.25f, p1y = botRim;
                float p2x = rimX, p2y = botRim + shB * 0.25f;
                float p3x = rimX, p3y = botRim + shB;
                float x = inv * inv * inv * p0x + 3f * inv * inv * u * p1x + 3f * inv * u * u * p2x + u * u * u * p3x;
                float y = inv * inv * inv * p0y + 3f * inv * inv * u * p1y + 3f * inv * u * u * p2y + u * u * u * p3y;
                outline.Add(new Vector2(x, y));
            }
        } else {
            outline.Add(new Vector2(rimX, botRim));
        }

        // 1. Soft outer drop shadow kept strictly outside the parent window edge.
        var shadowBase = UiTheme.DropShadow;
        if(shadowBase.W > 0.005f && shadowAlpha > 0.005f) {
            var clipMin = side > 0 ? new Vector2(edgeX, top - shT - 12f * s) : new Vector2(outerX - 18f * s, top - shT - 12f * s);
            var clipMax = side > 0 ? new Vector2(outerX + 18f * s, bottom + shB + 16f * s) : new Vector2(edgeX, bottom + shB + 16f * s);
            draw.PushClipRect(clipMin, clipMax, false);
            var shMin = new Vector2(MathF.Min(edgeX, outerX), top);
            var shSize = new Vector2(visibleW, h);
            UiTheme.DrawSoftShadow(draw, shMin, shSize, r, pressed: false, hovered: false, alphaScale: shadowAlpha);
            draw.PopClipRect();
        }

        // 2. Seamless opaque WindowBg fill: main body + concave top/bottom shoulder fillets extending into seamX.
        uint bgCol = ImGui.GetColorU32(UiTheme.WindowBg with { W = alpha });
        var uv = ImGui.GetFontTexUvWhitePixel();
        var bodyMin = new Vector2(MathF.Min(seamX, outerX), top);
        var bodyMax = new Vector2(MathF.Max(seamX, outerX), bottom);
        draw.AddRectFilled(bodyMin, bodyMax, bgCol, r, side > 0 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersLeft);

        if(shT > 0.5f) {
            draw.PrimReserve(6 * seg, 6 * seg);
            for(int i = 1; i <= seg; i++) {
                var a = outline[i - 1];
                var b = outline[i];
                var aBase = new Vector2(seamX, a.Y);
                var bBase = new Vector2(seamX, b.Y);
                draw.PrimVtx(aBase, uv, bgCol);
                draw.PrimVtx(a, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(bBase, uv, bgCol);
                draw.PrimVtx(aBase, uv, bgCol);
            }
            // Bridge tiny 1px strip at y=top..top+1 between seamX and shoulder end
            draw.AddRectFilled(new Vector2(MathF.Min(seamX, edgeX + side * shT), top - 0.5f),
                new Vector2(MathF.Max(seamX, edgeX + side * shT), top + 1.5f), bgCol);
        }
        if(shB > 0.5f) {
            int start = outline.Count - (seg + 1);
            draw.PrimReserve(6 * seg, 6 * seg);
            for(int i = start + 1; i < outline.Count; i++) {
                var a = outline[i - 1];
                var b = outline[i];
                var aBase = new Vector2(seamX, a.Y);
                var bBase = new Vector2(seamX, b.Y);
                draw.PrimVtx(aBase, uv, bgCol);
                draw.PrimVtx(a, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(b, uv, bgCol);
                draw.PrimVtx(bBase, uv, bgCol);
                draw.PrimVtx(aBase, uv, bgCol);
            }
            draw.AddRectFilled(new Vector2(MathF.Min(seamX, edgeX + side * shB), bottom - 1.5f),
                new Vector2(MathF.Max(seamX, edgeX + side * shB), bottom + 0.5f), bgCol);
        }

        // 3. Continuous outer rim stroke continuing the parent 1px WindowBorder seamlessly (no seam line).
        draw.PathClear();
        for(int i = 0; i < outline.Count; i++) draw.PathLineTo(outline[i]);
        draw.PathStroke(ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.Border, UiTheme.Border.W * alpha)), ImDrawFlags.None, 1f);
    }

    private static void DrawActorBadgePill(ImDrawListPtr draw, Vector2 pos, string text, Vector4 bg, Vector4 border, Vector4 ink, float s) {
        var textSz = ImGui.CalcTextSize(text);
        var padX = MathF.Round(6f * s);
        var h = MathF.Round(MathF.Max(18f * s, textSz.Y + 4f * s));
        var w = MathF.Round(textSz.X + padX * 2f);
        var min = UiTheme.Snap(pos);
        var max = min + new Vector2(w, h);
        var r = h * 0.5f;
        draw.AddRectFilled(min, max, ImGui.GetColorU32(bg), r);
        if(border.W > 0.005f) draw.AddRect(min, max, ImGui.GetColorU32(border), r, ImDrawFlags.None, 1f);
        draw.AddText(UiTheme.Snap(new Vector2(min.X + padX, min.Y + (h - textSz.Y) * 0.5f)), ImGui.GetColorU32(ink), text);
        ImGui.SetCursorScreenPos(min);
        ImGui.Dummy(new Vector2(w, h));
    }

    private static bool DrawActorFoldHeader(string id, string title, Dalamud.Interface.FontAwesomeIcon icon, ref bool open, ref float chevron, float s, string? badge = null, string? tip = null, Action? rightAction = null) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var availW = MathF.Floor(UiTheme.InnerAvailWidth);
        var h = MathF.Round(24f * s);
        var chevW = MathF.Round(20f * s);
        var draw = ImGui.GetWindowDrawList();

        var hitW = MathF.Max(20f, availW - (rightAction != null ? MathF.Round(24f * s) : 0f));
        ImGui.SetCursorScreenPos(at);
        var clicked = ImGui.InvisibleButton("##fold_" + id, new Vector2(hitW, h));
        var hovered = ImGui.IsItemHovered();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##foldh_" + id), hovered, ImGui.IsItemActive());
        if(clicked) open = !open;
        if(!string.IsNullOrEmpty(tip)) UiTheme.Hint(tip);

        if(hov > 0.01f) {
            draw.AddRectFilled(at - new Vector2(4f * s, 1f), at + new Vector2(availW + 4f * s, h + 1f),
                ImGui.GetColorU32(UiTheme.WithAlpha(UiTheme.TileHover, UiTheme.TileHover.W * hov * 0.7f)), UiTheme.ControlRounding);
        }

        var midY = MathF.Floor(at.Y + h * 0.5f);
        UiTheme.DrawIcon(draw, icon, new Vector2(at.X + MathF.Round(8f * s), midY), open ? UiTheme.Highlight : UiTheme.Mix(UiTheme.TextMuted, UiTheme.Highlight, hov));
        var textX = at.X + MathF.Round(22f * s);
        var titleSz = ImGui.CalcTextSize(title);
        draw.AddText(UiTheme.Snap(new Vector2(textX, midY - titleSz.Y * 0.5f)), ImGui.GetColorU32(UiTheme.Text), title);

        if(!string.IsNullOrEmpty(badge)) {
            var bSz = ImGui.CalcTextSize(badge);
            var bPadX = MathF.Round(5f * s);
            var bH = MathF.Round(16f * s);
            var bW = MathF.Round(bSz.X + bPadX * 2f);
            var bMin = UiTheme.Snap(new Vector2(textX + titleSz.X + MathF.Round(6f * s), midY - bH * 0.5f));
            draw.AddRectFilled(bMin, bMin + new Vector2(bW, bH), ImGui.GetColorU32(UiTheme.AccentSoft), bH * 0.5f);
            draw.AddText(UiTheme.Snap(new Vector2(bMin.X + bPadX, bMin.Y + (bH - bSz.Y) * 0.5f)), ImGui.GetColorU32(UiTheme.Highlight), badge);
        }

        chevron += ((open ? 1f : 0f) - chevron) * (1f - MathF.Exp(-18f * UiTheme.DeltaTime));
        UiTheme.DrawChevron(draw, new Vector2(at.X + availW - MathF.Round(8f * s), midY), 8f * s, chevron, UiTheme.Mix(UiTheme.TextMuted, UiTheme.Text, hov));

        if(rightAction != null) {
            var btnSide = MathF.Round(20f * s);
            ImGui.SetCursorScreenPos(new Vector2(at.X + availW - chevW - btnSide - MathF.Round(2f * s), MathF.Floor(midY - btnSide * 0.5f)));
            rightAction();
        }

        ImGui.SetCursorScreenPos(at);
        ImGui.Dummy(new Vector2(availW, h));
        return open;
    }

    private static bool DrawActorPickOption(string id, Dalamud.Interface.FontAwesomeIcon icon, string title, string subtitle, float width, float s) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var lineH = ImGui.GetTextLineHeight();
        var h = MathF.Round(lineH * 2f + 12f * s);
        var size = new Vector2(MathF.Floor(width), h);
        var clicked = ImGui.InvisibleButton("##apick_" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##apickh_" + id), hovered, down);
        var draw = ImGui.GetWindowDrawList();
        if(hov > 0.01f || down) {
            var fill = down ? UiTheme.AccentSoft : UiTheme.WithAlpha(UiTheme.TileHover, UiTheme.TileHover.W * hov);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(fill), UiTheme.ControlRounding);
        }
        var iconCenter = new Vector2(at.X + MathF.Round(18f * s), MathF.Floor(at.Y + h * 0.5f));
        draw.AddCircleFilled(iconCenter, MathF.Round(12f * s), ImGui.GetColorU32(UiTheme.Mix(UiTheme.SurfaceBg, UiTheme.AccentSoft, hov)), 20);
        UiTheme.DrawIcon(draw, icon, iconCenter, UiTheme.Mix(UiTheme.Highlight, UiTheme.Accent, hov));
        var textX = at.X + MathF.Round(38f * s);
        var textW = MathF.Max(16f, size.X - MathF.Round(44f * s));
        UiTheme.Label(draw, new Vector2(textX, at.Y + MathF.Round(6f * s) + lineH * 0.5f), textW, title, UiTheme.Text);
        UiTheme.Label(draw, new Vector2(textX, at.Y + h - MathF.Round(6f * s) - lineH * 0.5f), textW, subtitle, UiTheme.TextMuted);
        return clicked;
    }

    /// <summary>(The DPS / GPose window) frosted side ear tab + themed sliding actor drawer.</summary>
    internal unsafe void DrawActorDrawer(Vector2 windowAt, Vector2 windowSize, uint hostWindowId = 0, bool noInputs = false) {
        actorFiles.Draw();
        var dt = UiTheme.DeltaTime;
        actorDrawerShown = Math.Clamp(actorDrawerShown + (actorDrawerOpen ? dt : -dt) / 0.18f, 0f, 1f);

        var posing = Client.IsGPosing;   // (GPose: the same panel - its DPS Scene is who gives and receives there, among every actor)
        var dark = mainConfig.PurpleTheme;
        var s = UiTheme.Scale;
        var t = actorDrawerShown * actorDrawerShown * (3f - 2f * actorDrawerShown);

        var panelW = MathF.Round(316f * s);
        var visibleW = MathF.Round(panelW * t);
        var pad = MathF.Round(12f * s);
        var tabW = MathF.Round(30f * s);
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (panelW + tabW + 8f * s) < view.Pos.X;
        var side = right ? 1 : -1;

        var topOffset = MathF.Round(24f * s);
        var top = MathF.Floor(windowAt.Y + topOffset);
        var headerH = MathF.Round(30f * s);
        var minH = MathF.Round(136f * s);
        var screenMaxH = MathF.Max(minH, view.Pos.Y + view.Size.Y - top - MathF.Round(16f * s));
        var parentInsetH = windowSize.Y - topOffset * 2f;
        var maxH = MathF.Max(minH, MathF.Min(parentInsetH >= minH ? parentInsetH : MathF.Max(windowSize.Y - topOffset, MathF.Round(420f * s)), screenMaxH));
        var desiredH = actorDrawerContentH > 1f ? MathF.Ceiling(pad + headerH + MathF.Round(8f * s) + actorDrawerContentH + pad) : MathF.Round(240f * s);
        var panelH = Math.Clamp(desiredH, minH, maxH);

        const ImGuiWindowFlags baseFlags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav |
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoDocking;
        var drawerFlags = noInputs ? baseFlags | ImGuiWindowFlags.NoInputs : baseFlags;

        using var theme = UiTheme.PushWindow(dark);
        var panelOn = t > 0.01f;
        var shown = false;
        var edgeX = right ? windowAt.X + windowSize.X : windowAt.X;
        uint drawerWindowId = 0;

        if(panelOn) {
            var panelX = right ? edgeX : edgeX - visibleW;
            UiTheme.PinToMainViewport();
            ImGui.SetNextWindowPos(UiTheme.Snap(new Vector2(panelX, top)), ImGuiCond.Always);
            ImGui.SetNextWindowSize(new Vector2(MathF.Max(visibleW, 1f), panelH), ImGuiCond.Always);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
            shown = ImGui.Begin("##dpsactordrawer", drawerFlags);
            ImGui.PopStyleVar(3);

            if(shown) {
                drawerWindowId = ImGuiP.GetCurrentWindow().ID;
                var ctx = ImGui.GetCurrentContext();
                if(!noInputs && !ctx.HoveredWindow.IsNull && UiSideTabs.RootIdOf(ctx.HoveredWindow) == drawerWindowId &&
                   (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right) || ImGui.IsMouseClicked(ImGuiMouseButton.Middle))) {
                    UiSideTabs.BringToFrontById(hostWindowId);
                }
                ActorDrawerKeepAboveId(hostWindowId);
                var draw = ImGui.GetWindowDrawList();
                var at = ImGui.GetWindowPos();
                var rounding = MathF.Round(10f * s);
                var parentR = MathF.Round(10f * s);
                var shoulderMax = MathF.Round(10f * s);
                var shoulderTop = Math.Clamp(at.Y - (windowAt.Y + parentR), 0f, shoulderMax);
                var shoulderBot = Math.Clamp((windowAt.Y + windowSize.Y - parentR) - (at.Y + panelH), 0f, shoulderMax);

                draw.PushClipRectFullScreen();
                DrawActorDrawerShell(draw, edgeX, at.Y, at.Y + panelH, visibleW, side, shoulderTop, shoulderBot, rounding, 1f, t);
                draw.PopClipRect();

                var contentAlpha = Math.Clamp((t - 0.12f) / 0.88f, 0f, 1f);
                var slideX = right ? pad - panelW * (1f - t) : pad;
                var innerW = MathF.Floor(panelW - pad * 2f);
                ImGui.PushStyleVar(ImGuiStyleVar.Alpha, contentAlpha);
                if(noInputs) { ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f); ImGui.BeginDisabled(); }
                try {
                    // ---- Header bar ----
                    var headY = MathF.Floor(pad);
                    var headMid = MathF.Floor(at.Y + headY + headerH * 0.5f);
                    var btnSide = MathF.Round(24f * s);
                    UiTheme.DrawIcon(draw, Dalamud.Interface.FontAwesomeIcon.Users, new Vector2(at.X + slideX + MathF.Round(8f * s), headMid), UiTheme.Highlight);
                    var titleX = at.X + slideX + MathF.Round(22f * s);
                    var titleText = "演员";
                    var titleSz = ImGui.CalcTextSize(titleText);
                    draw.AddText(UiTheme.Snap(new Vector2(titleX, headMid - titleSz.Y * 0.5f)), ImGui.GetColorU32(UiTheme.Text), titleText);

                    var pillX = titleX + titleSz.X + MathF.Round(7f * s);
                    var countText = $"{actors.Count}/{ActorsMost}";
                    var countBg = actors.Count > 0 ? UiTheme.AccentSoft : UiTheme.SurfaceBg;
                    var countInk = actors.Count > 0 ? UiTheme.Highlight : UiTheme.TextMuted;
                    var countH = MathF.Round(18f * s);
                    DrawActorBadgePill(draw, new Vector2(pillX, headMid - countH * 0.5f), countText, countBg, UiTheme.BorderSubtle, countInk, s);
                    UiTheme.Hint("出现在你身边的角色，仅在你自己屏幕上显示。\n可以抓取、牵手、拴牵引绳或抱起——它会跟着你一起走。");

                    if(ActorControlOn) {
                        var ctrlX = ImGui.GetItemRectMax().X + MathF.Round(5f * s);
                        DrawActorBadgePill(draw, new Vector2(ctrlX, headMid - countH * 0.5f), "控制中", UiTheme.DangerSoft, UiTheme.WithAlpha(UiTheme.Danger, 0.55f), UiTheme.Danger, s);
                        UiTheme.Hint("当前正在控制选中的演员：鼠标抓取、拍打、亲吻与高潮心形均归该演员。");
                    }

                    ImGui.SetCursorPos(new Vector2(slideX + innerW - btnSide, headY + MathF.Floor((headerH - btnSide) * 0.5f)));
                    if(UiTheme.ToolButton("actor_collapse", right ? Dalamud.Interface.FontAwesomeIcon.ChevronLeft : Dalamud.Interface.FontAwesomeIcon.ChevronRight, "收起演员面板", btnSide))
                        actorDrawerOpen = false;

                    var ruleY = MathF.Floor(at.Y + pad + headerH + MathF.Round(2f * s));
                    draw.AddLine(new Vector2(at.X + slideX, ruleY), new Vector2(at.X + slideX + innerW, ruleY), ImGui.GetColorU32(UiTheme.Separator), 1f);

                    // ---- Scrollable content body ----
                    var bodyTop = pad + headerH + MathF.Round(8f * s);
                    var bodyH = MathF.Max(24f, panelH - bodyTop - pad);
                    ImGui.SetCursorPos(new Vector2(slideX, bodyTop));
                    if(UiTheme.BeginScrollArea("##actor_drawer_scroll", new Vector2(innerW, bodyH), out var scrollW, shadowPad: MathF.Round(6f * s))) {
                        var me = Objects.LocalPlayer?.Address ?? 0;
                        var picked = ActorPicked();
                        var said = picked?.Note is { Length: > 0 } note ? note : actorSaid;
                        var yStart = ImGui.GetCursorPosY();

                        // Spawn actor primary button + themed popup
                        ImGui.BeginDisabled(actors.Count >= ActorsMost);
                        if(UiTheme.SoftButton("actor_spawn", actors.Count >= ActorsMost ? $"已达上限（{ActorsMost}）" : "生成演员",
                            Dalamud.Interface.FontAwesomeIcon.UserPlus, scrollW, MathF.Round(28f * s), primary: true))
                            UiTheme.OpenPopup("##actorpick");
                        ImGui.EndDisabled();
                        UiTheme.Hint(actors.Count >= ActorsMost ? $"最多只能同时生成 {ActorsMost} 个本地演员。" : "生成你的克隆体，或从 MCDF 文件载入角色外观。");

                        if(UiTheme.BeginPopup("##actorpick", MathF.Round(228f * s))) {
                            var popW = UiTheme.InnerAvailWidth;
                            if(DrawActorPickOption("clone", Dalamud.Interface.FontAwesomeIcon.Clone, "你的克隆体", "复制你当前的外观、体型与装扮", popW, s)) {
                                SpawnActorClone();
                                UiTheme.CloseCurrentPopup();
                            }
                            ImGui.Spacing();
                            if(DrawActorPickOption("mcdf", Dalamud.Interface.FontAwesomeIcon.FileImport, "从 MCDF 文件载入…", "读取角色同步文件与 Mod 外观", popW, s)) {
                                actorFiles.OpenFileDialog("选择 MCDF 文件", "MCDF{.mcdf}", (ok, path) => { if(ok && !string.IsNullOrEmpty(path)) SpawnActorFromFile(path); });
                                UiTheme.CloseCurrentPopup();
                            }
                            UiTheme.EndPopup();
                        }

                        ImGui.Spacing();

                        // ---- Actor list card ----
                        nint gone = 0;
                        using(UiTheme.Card("actor_list", dark, padding: 10f)) {
                            var cardW = UiTheme.InnerAvailWidth;
                            var rowH = MathF.Round(30f * s);
                            var delSide = MathF.Round(22f * s);
                            var rowGap = MathF.Round(4f * s);
                            var listDraw = ImGui.GetWindowDrawList();
                            var anyRow = false;

                            void DrawActorRow(nint address, string label, bool isSelected, bool isClone, string tip) {
                                if(anyRow) ImGui.Dummy(new Vector2(0f, rowGap));
                                anyRow = true;
                                var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var hitW = MathF.Max(20f, cardW - delSide - MathF.Round(8f * s));
                                ImGui.SetCursorScreenPos(rowAt);
                                var clicked = ImGui.InvisibleButton($"##actorrow_{address}", new Vector2(hitW, rowH));
                                var hovered = ImGui.IsItemHovered();
                                var down = ImGui.IsItemActive();
                                var hov = UiTheme.HoverLevel(ImGui.GetID($"##actorrowh_{address}"), hovered, down);
                                UiTheme.Hint(tip);

                                var fill = isSelected ? UiTheme.Mix(UiTheme.AccentSoft, UiTheme.TileHover, hov * 0.35f)
                                    : down ? UiTheme.AccentSoft : UiTheme.Mix(UiTheme.TileBg, UiTheme.TileHover, hov);
                                var border = isSelected ? UiTheme.BorderActive : UiTheme.Mix(UiTheme.BorderSubtle, UiTheme.BorderActive, hov);
                                UiTheme.DrawBevelBox(listDraw, rowAt, rowAt + new Vector2(cardW, rowH), fill, border, UiTheme.ControlRounding, pressed: down, shadow: false, hovered: hovered);

                                if(isSelected) {
                                    var barMin = rowAt + new Vector2(MathF.Round(3f * s), MathF.Round(6f * s));
                                    var barMax = new Vector2(barMin.X + MathF.Round(3f * s), rowAt.Y + rowH - MathF.Round(6f * s));
                                    listDraw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(UiTheme.Accent), MathF.Round(1.5f * s));
                                }

                                var midY = MathF.Floor(rowAt.Y + rowH * 0.5f);
                                var iconX = rowAt.X + MathF.Round(isSelected ? 17f * s : 14f * s);
                                var iconColor = isSelected ? UiTheme.Highlight : UiTheme.Mix(UiTheme.TextMuted, UiTheme.Highlight, hov);
                                UiTheme.DrawIcon(listDraw, isClone ? Dalamud.Interface.FontAwesomeIcon.Clone : Dalamud.Interface.FontAwesomeIcon.User, new Vector2(iconX, midY), iconColor);

                                var textX = iconX + MathF.Round(13f * s);
                                var textW = MathF.Max(16f, cardW - (textX - rowAt.X) - delSide - MathF.Round(10f * s));
                                UiTheme.Label(listDraw, new Vector2(textX, midY), textW, label, isSelected ? UiTheme.Highlight : UiTheme.Text);

                                ImGui.SetCursorScreenPos(new Vector2(rowAt.X + cardW - delSide - MathF.Round(4f * s), MathF.Floor(midY - delSide * 0.5f)));
                                if(UiTheme.ToolButton($"actorgone_{address}", Dalamud.Interface.FontAwesomeIcon.Times, "移除该演员", delSide, danger: true))
                                    gone = address;

                                ImGui.SetCursorScreenPos(rowAt);
                                ImGui.Dummy(new Vector2(cardW, rowH));

                                if(!clicked) return;
                                if(posing) {
                                    var yourself = GposeSelfCopy();
                                    if(isSelected) { try { if(yourself != null) Targets.GPoseTarget = yourself; } catch(Exception) { } }
                                    else {
                                        try { foreach(var obj in Objects) if(obj.Address == address) { Targets.GPoseTarget = obj; break; } } catch(Exception) { }
                                        actorClicked = address;
                                    }
                                } else {
                                    if(isSelected) {
                                        actorClicked = 0;
                                        if(gposeEditing == address) GposeEditActor(0);
                                    } else {
                                        actorClicked = address;
                                        GposeEditActor(address);
                                        try { foreach(var obj in Objects) if(obj.Address == address) { Targets.Target = obj; break; } } catch(Exception) { }
                                        try { ActorTargetStraight(address); } catch(Exception) { }
                                    }
                                }
                            }

                            if(posing) {
                                var posedAs = Targets.GPoseTarget?.Address ?? 0;
                                foreach(var (address, name) in DpsPoseActors()) {
                                    var ours = ActorOfMine(address);
                                    if(ours == null) continue;
                                    var chosen = address == posedAs;
                                    var tip = chosen ? "当前摆姿势所扮演的演员：抓取、亲吻、设置和心形都归它。\n点击：切回你自己。" : "点击：以这个演员的身份摆姿势。";
                                    DrawActorRow(address, name, chosen, ours.Look is null or { FromYou: true }, tip);
                                }
                            } else {
                                foreach(var a in actors.ToArray()) {
                                    var isPicked = picked == a;
                                    var label = a.Look is { Stage: 1, FromYou: false } ? $"{a.Label}（读取中…）" : a.Label;
                                    var tip = isPicked ? "点击：取消选择。"
                                        : a.GameTargets || !a.Drawn ? "点击：选中并设为游戏目标——下方显示它的设置。"
                                        : $"点击：选中——下方显示它的设置。\n游戏无法将其设为目标（{a.GameSays}）。";
                                    DrawActorRow(a.Address, label, isPicked, a.Look is null or { FromYou: true }, tip);
                                }
                            }

                            if(!anyRow) {
                                var emptyText = "还没有本地演员，点击上方按钮生成";
                                var emptySz = ImGui.CalcTextSize(emptyText);
                                var emptyAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var emptyH = MathF.Round(emptySz.Y + 10f * s);
                                listDraw.AddText(UiTheme.Snap(new Vector2(emptyAt.X + MathF.Max(0f, (cardW - emptySz.X) * 0.5f), emptyAt.Y + (emptyH - emptySz.Y) * 0.5f)),
                                    ImGui.GetColorU32(UiTheme.TextMuted), emptyText);
                                ImGui.Dummy(new Vector2(cardW, emptyH));
                            }

                            if(said.Length > 0) {
                                ImGui.Spacing();
                                var noteAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                var notePad = MathF.Round(8f * s);
                                var noteW = MathF.Max(20f, cardW - notePad * 2f);
                                var noteSz = ImGui.CalcTextSize(said, false, noteW);
                                var noteH = MathF.Ceiling(noteSz.Y + notePad * 1.5f);
                                listDraw.AddRectFilled(noteAt, noteAt + new Vector2(cardW, noteH), ImGui.GetColorU32(UiTheme.SurfaceBg), UiTheme.ControlRounding);
                                ImGui.SetCursorScreenPos(noteAt + new Vector2(notePad, notePad * 0.75f));
                                ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + noteW);
                                ImGui.TextColored(UiTheme.TextMuted, said);
                                ImGui.PopTextWrapPos();
                                ImGui.SetCursorScreenPos(noteAt);
                                ImGui.Dummy(new Vector2(cardW, noteH));
                            }
                        }
                        if(gone != 0) ActorRemove(gone);

                        var hasPicked = picked != null && actors.Contains(picked);
                        if(hasPicked && picked != null) {
                            ImGui.Spacing();

                            // ---- Selected actor actions card ----
                            using(UiTheme.Card("actor_ctrl", dark, padding: 10f)) {
                                var cardW = UiTheme.InnerAvailWidth;
                                var btnGap = MathF.Round(6f * s);
                                var halfW = MathF.Floor((cardW - btnGap) * 0.5f);
                                var btnH = MathF.Round(26f * s);

                                var copying = picked.Anim != 0;
                                if(UiTheme.SoftButton("actor_anim", copying ? "释放动画" : "设置动画",
                                    copying ? Dalamud.Interface.FontAwesomeIcon.Undo : Dalamud.Interface.FontAwesomeIcon.Film, halfW, btnH, primary: copying)) {
                                    if(copying) ActorFreeAnim(picked); else ActorCopyAnim(picked);
                                }
                                UiTheme.Hint(copying ? "恢复它自己的动画。" : "让它锁定在你当前的动画上并保持。");

                                ImGui.SameLine(0f, btnGap);
                                var looking = picked.TargetsYou;
                                if(UiTheme.SoftButton("actor_look", looking ? "取消注视" : "注视你",
                                    looking ? Dalamud.Interface.FontAwesomeIcon.EyeSlash : Dalamud.Interface.FontAwesomeIcon.Eye, cardW - halfW - btnGap, btnH, primary: looking)) {
                                    picked.TargetsYou = !looking;
                                }
                                UiTheme.Hint(looking ? "它会停止注视你。" : "它会以你为目标：头部和视线跟着你移动。");

                                if(picked.Look is { FromYou: true }) {
                                    ImGui.Spacing();
                                    ImGui.BeginDisabled(picked.Look.Stage != 3);
                                    if(UiTheme.SoftButton("actor_renew", "更新外观", Dalamud.Interface.FontAwesomeIcon.SyncAlt, cardW, btnH))
                                        ActorLookRenew(picked);
                                    ImGui.EndDisabled();
                                    UiTheme.Hint("把当前外观重新应用到该克隆体上。\n否则它保持生成时的外观。");
                                }

                                if(!posing) {
                                    ImGui.Spacing();
                                    var theirHands = picked.HandsOn;
                                    if(UiTheme.SwitchRow("控制演员##actor", ref theirHands, "接管抓取、拍打、亲吻与高潮心形")) {
                                        picked.HandsOn = theirHands;
                                        if(!theirHands && !handLock) ActorHandsDrop(picked);
                                    }
                                    UiTheme.Hint("选中该演员时，鼠标的抓取、拍打和亲吻由这个演员执行，而非你自己——\n心形按钮也归它：高潮、定向射精、清理、排出。\n你自己的手保持原样。仅在你屏幕上生效，配对玩家不会看到。");
                                }
                            }

                            ImGui.Spacing();

                            // ---- Actor offset collapsible card ----
                            using(UiTheme.Card("actor_offset", dark, padding: 10f)) {
                                var ledNow = ActorLed(picked.Address);
                                var hasOffset = picked.Offset != Vector3.Zero || MathF.Abs(picked.Turn) > 0.01f || ActorCrouchNow(picked) > 0.001f;
                                DrawActorFoldHeader("offset", "演员偏移", Dalamud.Interface.FontAwesomeIcon.ArrowsAlt, ref actorOffsetOpen, ref actorOffsetChevron, s,
                                    tip: "在原位移动或下蹲选中的演员。\n被牵手、拴住或抱起时，偏移会恢复为零。",
                                    rightAction: hasOffset && !ledNow ? () => {
                                        if(UiTheme.ToolButton("actor_offset_reset", Dalamud.Interface.FontAwesomeIcon.Undo, "重置位置、转向与下蹲", MathF.Round(20f * s))) {
                                            picked.Offset = Vector3.Zero;
                                            picked.Turn = 0f;
                                            ActorCrouchPut(picked, 0f);
                                        }
                                    } : null);

                                UiTheme.Collapsible("actor_offset_body", actorOffsetOpen, () => {
                                    ImGui.Spacing();
                                    var cardW = UiTheme.InnerAvailWidth;
                                    var labelW = MathF.Round(56f * s);
                                    var ctrlW = MathF.Max(60f * s, cardW - labelW);
                                    ImGui.BeginDisabled(ledNow);
                                    var by = picked.Offset;
                                    var turn = picked.Turn;
                                    void OffsetRow(string label, string id, ref float value, float speed, string format) {
                                        var rowX = ImGui.GetCursorPosX();
                                        ImGui.AlignTextToFramePadding();
                                        ImGui.TextColored(UiTheme.TextSoft, label);
                                        ImGui.SameLine(rowX + labelW);
                                        ImGui.SetNextItemWidth(ctrlW);
                                        ImGui.DragFloat($"##{id}", ref value, speed, 0f, 0f, format);
                                        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) value = 0f;
                                        UiTheme.Hint("拖动微调，右键恢复为 0。");
                                    }
                                    OffsetRow("下 / 上", "actory", ref by.Y, 0.1f, "%.1f 厘米");
                                    OffsetRow("后 / 前", "actorz", ref by.Z, 0.1f, "%.1f 厘米");
                                    OffsetRow("左 / 右", "actorx", ref by.X, 0.1f, "%.1f 厘米");
                                    OffsetRow("转向", "actorturn", ref turn, 0.2f, "%.1f°");

                                    var down = ActorCrouchNow(picked) / CrouchMost * 100f;
                                    var crouchX = ImGui.GetCursorPosX();
                                    ImGui.AlignTextToFramePadding();
                                    ImGui.TextColored(UiTheme.TextSoft, "下蹲");
                                    ImGui.SameLine(crouchX + labelW);
                                    ImGui.SetNextItemWidth(ctrlW);
                                    // (only when moved here: risen on the knees - the wheel's - is past the slider's end, and stays as it is)
                                    var crouchMoved = ImGui.SliderFloat("##actorcrouch", ref down, 0f, 100f, "%.0f%%");
                                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { down = 0f; crouchMoved = true; }
                                    UiTheme.Hint("右键：恢复站立。");

                                    if(crouchMoved && !ledNow) ActorCrouchPut(picked, Math.Clamp(down, 0f, 100f) / 100f * CrouchMost);
                                    if(!ledNow) {
                                        picked.Offset = Vector3.Clamp(by, new Vector3(-300f), new Vector3(300f));
                                        picked.Turn = WrapDegrees(turn);
                                    }
                                    ImGui.EndDisabled();
                                    if(ledNow) {
                                        ImGui.Spacing();
                                        ImGui.TextColored(UiTheme.TextMuted, "当前正在同行/抱起/牵引，偏移已暂停。");
                                    }
                                });
                            }

                            // ---- DPS Scene collapsible card (non-GPose) ----
                            if(!posing) {
                                ImGui.Spacing();
                                using(UiTheme.Card("actor_scene", dark, padding: 10f)) {
                                    DrawActorFoldHeader("scene", "DPS 场景", Dalamud.Interface.FontAwesomeIcon.Heart, ref actorSceneOpen, ref actorSceneChevron, s,
                                        badge: dpsPose.Count > 0 ? dpsPose.Count.ToString() : null,
                                        tip: "在你和你的演员之间指定攻方、受方与部位。");

                                    UiTheme.Collapsible("actor_scene_body", actorSceneOpen, () => {
                                        ImGui.Spacing();
                                        var cardW = UiTheme.InnerAvailWidth;
                                        var labelW = MathF.Round(42f * s);
                                        var comboW = MathF.Max(60f * s, cardW - labelW);
                                        var cast = new List<(nint Address, string Name)>();
                                        if(me != 0) cast.Add((me, "你"));
                                        foreach(var a in actors) cast.Add((a.Address, a.Label));
                                        var castNames = cast.Select(c => c.Name).ToArray();
                                        string CastName(nint who) { foreach(var (address, name) in cast) if(address == who) return name; return "..."; }
                                        string ShownName(nint who) => CastName(who) is var known && known != "..." ? known : GposeActorName(who);
                                        if(CastName(sceneGiver) == "...") sceneGiver = me;
                                        if(CastName(sceneReceiver) == "...") sceneReceiver = cast.FirstOrDefault(c => c.Address != sceneGiver).Address;

                                        void PickCast(string label, string id, ref nint who) {
                                            var current = who;
                                            var idx = cast.FindIndex(c => c.Address == current);
                                            if(idx < 0 && cast.Count > 0) idx = 0;
                                            var rowX = ImGui.GetCursorPosX();
                                            ImGui.AlignTextToFramePadding();
                                            ImGui.TextColored(UiTheme.TextSoft, label);
                                            ImGui.SameLine(rowX + labelW);
                                            if(UiTheme.Combo($"##actorscene_{id}", ref idx, castNames, comboW) && idx >= 0 && idx < cast.Count)
                                                who = cast[idx].Address;
                                        }
                                        PickCast("攻方", "giver", ref sceneGiver);
                                        PickCast("受方", "receiver", ref sceneReceiver);

                                        var spotNames = SceneSpots.Select(i => DpsNames[i]).ToArray();
                                        var spotIdx = Array.IndexOf(SceneSpots, sceneSpot);
                                        if(spotIdx < 0) spotIdx = 0;
                                        var spotRowX = ImGui.GetCursorPosX();
                                        ImGui.AlignTextToFramePadding();
                                        ImGui.TextColored(UiTheme.TextSoft, "部位");
                                        ImGui.SameLine(spotRowX + labelW);
                                        if(UiTheme.Combo("##actorscene_spot", ref spotIdx, spotNames, comboW) && spotIdx >= 0 && spotIdx < SceneSpots.Length)
                                            sceneSpot = SceneSpots[spotIdx];

                                        ImGui.Spacing();
                                        var btnGap = MathF.Round(6f * s);
                                        var addW = MathF.Floor((cardW - btnGap) * 0.5f);
                                        var btnH = MathF.Round(26f * s);
                                        var ok = sceneGiver != 0 && sceneReceiver != 0 && (sceneGiver != sceneReceiver || DpsHand(sceneSpot));
                                        ImGui.BeginDisabled(!ok);
                                        if(UiTheme.SoftButton("actorscene_add", "添加", Dalamud.Interface.FontAwesomeIcon.Plus, addW, btnH, primary: true)) {
                                            if(!config.DpsOn) { config.DpsOn = true; Save(); }
                                            DpsPoseAdd(sceneGiver, sceneReceiver, sceneSpot);
                                        }
                                        ImGui.EndDisabled();
                                        UiTheme.Hint("攻方的插入受方的部位。\n手部：受方的手放在攻方身上。");

                                        ImGui.SameLine(0f, btnGap);
                                        ImGui.BeginDisabled(dpsPose.Count == 0);
                                        if(UiTheme.SoftButton("actorscene_clear", "全部清除", Dalamud.Interface.FontAwesomeIcon.TrashAlt, cardW - addW - btnGap, btnH, danger: true))
                                            dpsPose.Clear();
                                        ImGui.EndDisabled();

                                        ImGui.Spacing();
                                        var auto = config.AutoAlign;
                                        if(UiTheme.SwitchRow("自动对齐##actorscene", ref auto, "阴部/后庭动作自动对齐攻方")) { config.AutoAlign = auto; Save(); }
                                        UiTheme.Hint("添加阴部或后庭动作时：攻方会被移动并转向对准该部位（若受方是你且不在集体动作中，无法自动对齐）。\n在集体动作中可用对齐微调继续调整。");

                                        if(dpsPose.Count > 0) {
                                            ImGui.Spacing();
                                            var remove = -1;
                                            var sceneDraw = ImGui.GetWindowDrawList();
                                            var itemH = MathF.Round(24f * s);
                                            var delSide = MathF.Round(20f * s);
                                            for(var i = 0; i < dpsPose.Count; i++) {
                                                if(i > 0) ImGui.Dummy(new Vector2(0f, MathF.Round(3f * s)));
                                                var (giver, receiver, spot) = dpsPose[i];
                                                var itemAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                                                sceneDraw.AddRectFilled(itemAt, itemAt + new Vector2(cardW, itemH), ImGui.GetColorU32(UiTheme.SurfaceBg), UiTheme.ControlRounding);
                                                var lineText = $"{ShownName(giver)} → {ShownName(receiver)} · {DpsNames[Math.Clamp(spot, 0, DpsNames.Length - 1)]}";
                                                UiTheme.Label(sceneDraw, new Vector2(itemAt.X + MathF.Round(8f * s), itemAt.Y + itemH * 0.5f),
                                                    MathF.Max(16f, cardW - delSide - MathF.Round(16f * s)), lineText, UiTheme.TextSoft);
                                                ImGui.SetCursorScreenPos(new Vector2(itemAt.X + cardW - delSide - MathF.Round(2f * s), MathF.Floor(itemAt.Y + (itemH - delSide) * 0.5f)));
                                                if(UiTheme.ToolButton($"actorscenex_{i}", Dalamud.Interface.FontAwesomeIcon.Times, "移除该动作", delSide, danger: true))
                                                    remove = i;
                                                ImGui.SetCursorScreenPos(itemAt);
                                                ImGui.Dummy(new Vector2(cardW, itemH));
                                            }
                                            if(remove >= 0 && remove < dpsPose.Count) dpsPose.RemoveAt(remove);
                                        }
                                    });
                                }
                            }
                        }

                        var measured = ImGui.GetCursorPosY() - yStart + MathF.Round(8f * s);
                        if(measured > 1f) actorDrawerContentH = measured;
                    }
                    UiTheme.EndScrollArea();
                } finally {
                    if(noInputs) { ImGui.EndDisabled(); ImGui.PopStyleVar(); }
                    ImGui.PopStyleVar();
                }
            }
            ImGui.End();
        }

        actorPanelBottom = shown ? top + panelH : 0f;

        // ---- Frosted side ear tab (matches UiSideTabs) ----
        var earPad = MathF.Round(4f * s);
        var halfH = MathF.Round(16f * s);
        var anchorX = edgeX + side * visibleW;
        var anchorY = MathF.Floor(top + MathF.Round(44f * s));
        var boxMin = new Vector2(right ? anchorX : anchorX - tabW, anchorY - halfH);
        var boxMax = boxMin + new Vector2(tabW, halfH * 2f);
        var winMin = UiTheme.Snap(boxMin - new Vector2(right ? 0f : earPad, earPad));
        var winMax = new Vector2(MathF.Ceiling(boxMax.X + (right ? earPad : 0f)), MathF.Ceiling(boxMax.Y + earPad));

        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(winMin, ImGuiCond.Always);
        ImGui.SetNextWindowSize(winMax - winMin, ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
        var tabShown = ImGui.Begin("##dpsactortab", drawerFlags);
        ImGui.PopStyleVar(4);

        if(tabShown) {
            ActorDrawerKeepAboveId(shown ? drawerWindowId : hostWindowId);
            var tabDraw = ImGui.GetWindowDrawList();
            bool hovered = false;
            if(!noInputs) {
                var hitId = ImGui.GetID("##actordrawertab");
                var hit = new ImRect(winMin, winMax);
                hovered = ImGuiP.ItemAdd(hit, hitId) && ImGuiP.ItemHoverable(hit, hitId);
                if(hovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) actorDrawerOpen = !actorDrawerOpen;
            }
            var targetHeat = hovered ? 1f : 0f;
            actorTabHeat += (targetHeat - actorTabHeat) * (1f - MathF.Exp(-15.7f * dt));

            tabDraw.PushClipRectFullScreen();
            var anchor = new Vector2(anchorX, anchorY);
            UiSideTabs.DrawEarFace(tabDraw, anchor, side, actorTabHeat, 1f);
            var badgeCenter = anchor + new Vector2(side * 15.5f * s, 0f);
            var badgeR = 11.2f * s * (1f + 0.06f * actorTabHeat);
            UiSideTabs.DrawFrostedBadge(tabDraw, badgeCenter, badgeR, actorTabHeat, 1f);
            var iconColor = UiTheme.Mix(UiTheme.Highlight, UiTheme.OnAccent, actorTabHeat);
            UiSideTabs.DrawBadgeIcon(tabDraw, Dalamud.Interface.FontAwesomeIcon.User, badgeCenter, 13.5f, 1f, iconColor);

            // Subtle corner badge for actor count when collapsed, or control dot when ActorControlOn.
            if(ActorControlOn) {
                var dotPos = badgeCenter + new Vector2(side * 7.2f * s, -7.2f * s);
                var dotR = MathF.Max(2.8f, 3.2f * s);
                tabDraw.AddCircleFilled(dotPos, dotR + 1f, ImGui.GetColorU32(UiTheme.WindowBg with { W = 1f }), 12);
                tabDraw.AddCircleFilled(dotPos, dotR, ImGui.GetColorU32(UiTheme.Danger), 12);
            } else if(actors.Count > 0 && !actorDrawerOpen) {
                var num = actors.Count.ToString();
                var dotPos = badgeCenter + new Vector2(side * 7.4f * s, 7.2f * s);
                var dotR = MathF.Max(5.2f, 5.8f * s);
                tabDraw.AddCircleFilled(dotPos, dotR + 1f, ImGui.GetColorU32(UiTheme.WindowBg with { W = 1f }), 16);
                tabDraw.AddCircleFilled(dotPos, dotR, ImGui.GetColorU32(UiTheme.Accent), 16);
                var fontPx = 9.5f * s;
                var font = ImGui.GetFont();
                var numSz = ImGui.CalcTextSize(num) * (fontPx / ImGui.GetFontSize());
                tabDraw.AddText(font, fontPx, UiTheme.Snap(dotPos - numSz * 0.5f), ImGui.GetColorU32(UiTheme.OnAccent), num, 0);
            }
            tabDraw.PopClipRect();

            if(hovered) {
                var tip = actorDrawerOpen
                    ? "收起演员面板"
                    : actors.Count > 0
                        ? $"演员（{actors.Count}/{ActorsMost}）· 点击展开管理克隆体与 MCDF 角色"
                        : "演员 · 身边的克隆体或来自 MCDF 文件的外观";
                UiTheme.CursorHint(tip);
            }
        }
        ImGui.End();
    }

    private static string Clip(string text, float width) {
        if(ImGui.CalcTextSize(text).X <= width * 2f) return text;
        while(text.Length > 8 && ImGui.CalcTextSize(text + "...").X > width * 2f) text = text[..^4];
        return text + "...";
    }
}

/// <summary>A look read from an MCDF file: what it wears and its body (Glamourer's own text), its sizes (a Customize+
/// profile), its mods' manipulations (Penumbra's own text) - and each game path it changes, with the file to show for it.</summary>
internal sealed class McdfLook {
    public string Description = string.Empty, Glamourer = string.Empty, CustomizePlus = string.Empty, Manipulations = string.Empty;
    public readonly Dictionary<string, string> Redirects = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Reading MCDF files - the files character sync plugins save a character's look into. The file: one stream,
/// packed in chunks (each: a few small numbers - packed or not, how long unpacked, how long packed - then its bytes, LZ4
/// blocks); unpacked: "MCDF", a version byte, how long the description is, the description (JSON: the look, and its files
/// by game path and length), then every file's bytes one after another, in the description's order.</summary>
internal static class McdfReader {
    private const long MostBytes = 4L << 30;
    private const int MostFiles = 20000, MostDescription = 64 << 20, MostChunk = 64 << 20;

    public static McdfLook Load(string path, string folder) {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        var stream = new Chunks(file);
        var start = new byte[9];
        if(!stream.Fill(start, 9) || start[0] != 'M' || start[1] != 'C' || start[2] != 'D' || start[3] != 'F') throw new InvalidDataException("不是有效的 MCDF 文件");
        if(start[4] != 1) throw new InvalidDataException($"不支持的新版 MCDF 文件（{start[4]}）");
        var length = BitConverter.ToInt32(start, 5);
        if(length < 2 || length > MostDescription) throw new InvalidDataException("文件数据损坏");
        var json = new byte[length];
        if(!stream.Fill(json, length)) throw new InvalidDataException("文件内容不完整");
        var look = new McdfLook();
        var files = new List<(List<string> Paths, long Length)>();
        using(var document = JsonDocument.Parse(json)) {
            var root = document.RootElement;
            if(root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("文件数据损坏");
            look.Description = Text(root, "Description");
            look.Glamourer = Text(root, "GlamourerData");
            look.Manipulations = Text(root, "ManipulationData");
            // (the sizes: the profile's own text, kept as base64 in the file)
            var sizes = Text(root, "CustomizePlusData");
            if(sizes.Length > 0)
                try { look.CustomizePlus = Encoding.UTF8.GetString(Convert.FromBase64String(sizes)); } catch(FormatException) { look.CustomizePlus = sizes.TrimStart().StartsWith('{') ? sizes : string.Empty; }
            long total = 0;
            if(root.TryGetProperty("Files", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach(var one in list.EnumerateArray()) {
                    if(one.ValueKind != JsonValueKind.Object || !one.TryGetProperty("Length", out var size) || !size.TryGetInt64(out var bytes) || bytes < 0) throw new InvalidDataException("文件数据损坏");
                    // (checked before adding: a huge length would wrap the total round to below the cap)
                    if(bytes > MostBytes - total) throw new InvalidDataException("文件过大");
                    total += bytes;
                    files.Add((Paths(one), bytes));
                    if(files.Count > MostFiles) throw new InvalidDataException("文件过大");
                }
            if(root.TryGetProperty("FileSwaps", out var swaps) && swaps.ValueKind == JsonValueKind.Array)
                foreach(var one in swaps.EnumerateArray()) {
                    if(one.ValueKind != JsonValueKind.Object) continue;
                    var to = Text(one, "FileSwapPath");
                    if(!GamePath(to)) continue;
                    foreach(var from in Paths(one)) look.Redirects[from] = to;
                }
        }
        Directory.CreateDirectory(folder);
        var buffer = new byte[1 << 16];
        for(var i = 0; i < files.Count; i++) {
            var (paths, left) = files[i];
            // (kept under a number of its own - never a name from the file - but with what kind of file it is: a model's
            // read off the disk by its ending, here and by others)
            var target = paths.Count > 0 ? Path.Combine(folder, $"{i}{Ending(paths[0])}") : null;
            using(var output = target != null ? new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16) : null)
                while(left > 0) {
                    var read = stream.Read(buffer, (int)Math.Min(buffer.Length, left));
                    if(read <= 0) throw new InvalidDataException("文件内容不完整");
                    output?.Write(buffer, 0, read);
                    left -= read;
                }
            if(target != null) foreach(var gamePath in paths) look.Redirects[gamePath] = target;
        }
        return look;
    }

    /// <summary>What kind of file a game path is (".mdl", ".tex"...) - nothing sensible: ".tmp".</summary>
    private static string Ending(string gamePath) {
        var ending = Path.GetExtension(gamePath).ToLowerInvariant();
        if(ending.Length is < 3 or > 6) return ".tmp";
        for(var i = 1; i < ending.Length; i++) if(!char.IsAsciiLetterOrDigit(ending[i])) return ".tmp";
        return ending;
    }

    private static string Text(JsonElement at, string name) => at.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static List<string> Paths(JsonElement at) {
        var paths = new List<string>();
        if(at.TryGetProperty("GamePaths", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach(var one in list.EnumerateArray())
                if(one.ValueKind == JsonValueKind.String && one.GetString() is { } path && GamePath(path)) paths.Add(path);
        return paths;
    }

    /// <summary>A path inside the game's own files: folders by "/", nothing leading out of them, no drive.</summary>
    private static bool GamePath(string path) =>
        path.Length is > 2 and <= 260 && path.Contains('/') && !path.StartsWith('/') && !path.Contains("..", StringComparison.Ordinal) && !path.Contains(':') && !path.Contains('\\');

    /// <summary>A look's folder deleted - only one of ours: "actor_..." in the plugin's own folder in the temp folder.</summary>
    public static void DeleteFolder(string folder) {
        try {
            if(string.IsNullOrEmpty(folder) || !Path.GetFileName(folder).StartsWith("actor_", StringComparison.Ordinal) || Path.GetFileName(Path.GetDirectoryName(folder)) != "GrabbySlappy") return;
            if(Directory.Exists(folder)) Directory.Delete(folder, true);
        } catch(Exception) { }
    }

    /// <summary>What earlier sessions left behind: every look's folder but the ones in use, more than a minute old.</summary>
    public static void SweepOld(string parent, string[] keep) {
        try {
            if(!Directory.Exists(parent)) return;
            foreach(var folder in Directory.GetDirectories(parent, "actor_*"))
                if(Array.FindIndex(keep, k => string.Equals(k, folder, StringComparison.OrdinalIgnoreCase)) < 0 && (DateTime.UtcNow - Directory.GetCreationTimeUtc(folder)).TotalMinutes > 1) DeleteFolder(folder);
        } catch(Exception) { }
    }

    /// <summary>The packed stream, read back chunk by chunk.</summary>
    private sealed class Chunks {
        private readonly Stream raw;
        private byte[] chunk = Array.Empty<byte>(), packed = Array.Empty<byte>();
        private int length, offset;

        public Chunks(Stream raw) { this.raw = raw; }

        public bool Fill(byte[] into, int count) {
            var done = 0;
            while(done < count) {
                var read = Read(into, count - done, done);
                if(read <= 0) return false;
                done += read;
            }
            return true;
        }

        public int Read(byte[] into, int count, int at = 0) {
            if(offset >= length && !Next()) return 0;
            var take = Math.Min(count, length - offset);
            Buffer.BlockCopy(chunk, offset, into, at, take);
            offset += take;
            return take;
        }

        private bool Next() {
            if(!Number(out var flags)) return false;   // (the end)
            if((flags >> 2) != 0) throw new InvalidDataException("不是有效的 MCDF 文件");
            if(!Number(out var original) || original == 0 || original > MostChunk) throw new InvalidDataException("文件数据损坏");
            var isPacked = (flags & 1) != 0;
            ulong packedLength = original;
            if(isPacked && (!Number(out packedLength) || packedLength == 0 || packedLength > original)) throw new InvalidDataException("文件数据损坏");
            if(chunk.Length < (int)original) chunk = new byte[(int)original];
            if(!isPacked) Exactly(chunk, (int)original);
            else {
                if(packed.Length < (int)packedLength) packed = new byte[(int)packedLength];
                Exactly(packed, (int)packedLength);
                Unpack(packed, (int)packedLength, chunk, (int)original);
            }
            length = (int)original;
            offset = 0;
            return true;
        }

        private void Exactly(byte[] into, int count) {
            var done = 0;
            while(done < count) {
                var read = raw.Read(into, done, count - done);
                if(read <= 0) throw new InvalidDataException("文件内容不完整");
                done += read;
            }
        }

        // (a number: seven bits a byte, lowest first, the top bit saying more follow)
        private bool Number(out ulong value) {
            value = 0;
            for(var shift = 0; shift < 64; shift += 7) {
                var b = raw.ReadByte();
                if(b < 0) { if(shift == 0) return false; throw new InvalidDataException("文件内容不完整"); }
                value |= (ulong)(b & 0x7F) << shift;
                if((b & 0x80) == 0) return true;
            }
            throw new InvalidDataException("文件数据损坏");
        }

        /// <summary>One LZ4 block: runs of bytes as they are, and copies of what came before (how far back, how long).</summary>
        private static void Unpack(byte[] from, int fromLength, byte[] to, int toLength) {
            int s = 0, d = 0;
            try {
                while(s < fromLength) {
                    int token = from[s++];
                    var plain = token >> 4;
                    if(plain == 15) { int more; do { more = from[s++]; plain += more; } while(more == 255); }
                    if(plain > 0) {
                        if(s + plain > fromLength || d + plain > toLength) throw new InvalidDataException("文件数据损坏");
                        Buffer.BlockCopy(from, s, to, d, plain);
                        s += plain; d += plain;
                    }
                    if(s >= fromLength) break;   // (the last run: nothing copied after it)
                    var back = from[s] | (from[s + 1] << 8);
                    s += 2;
                    var copy = token & 15;
                    if(copy == 15) { int more; do { more = from[s++]; copy += more; } while(more == 255); }
                    copy += 4;
                    if(back == 0 || back > d || d + copy > toLength) throw new InvalidDataException("文件数据损坏");
                    var m = d - back;
                    for(var i = 0; i < copy; i++) to[d++] = to[m++];
                }
            } catch(IndexOutOfRangeException) { throw new InvalidDataException("文件数据损坏"); }
            if(d != toLength) throw new InvalidDataException("文件数据损坏");
        }
    }
}
