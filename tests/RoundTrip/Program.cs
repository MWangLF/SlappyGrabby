extern alias normal;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using GrabbySlappy;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using N = normal::GrabbySlappy;
using STJ = System.Text.Json;

// Only JSON created under this test executable's fresh private directory is deserialized.
internal sealed class Program(string root, TypeNameHandling mode, TypeNameAssemblyFormatHandling format) {
    private const ulong Owner = 9007199254740993UL;
    private const string Other = "9007199254740994";
    private static readonly string[] Extras = ["PurpleTheme", "CorruptionClimax", "CorruptionBreed", "CorruptionArousal", "CorruptionExposure"];
    private static readonly string[] Added1297 = [
        nameof(Settings.LipsOffset), nameof(Settings.LipsOffsetSet), nameof(Settings.PermaDangle), nameof(Settings.CarryTurns),
        nameof(Settings.PenisSoftOut), nameof(Settings.PenisSoftUp), nameof(Settings.PenisSwingSides), nameof(Settings.StatsOn)
    ];
    private static readonly string[] Preset1356 = [nameof(Settings.CumSplats), nameof(Settings.TitsMove),
        nameof(Settings.TitsBob), nameof(Settings.TitsDepth), nameof(Settings.TitsMirror)];
    private static readonly string[] Local1356 = [nameof(Settings.PenisBendMost), nameof(Settings.PenisCollides), nameof(Settings.HolesFit)];
    private static readonly string[] Added1356 = [.. Preset1356, .. Local1356];
    private static readonly string[] Added1519 = [nameof(Settings.IHavePussy), nameof(Settings.IHavePenis)];
    private static readonly string[] Added1606Bool = [
        nameof(Settings.OverrideGameKeybinds), nameof(Settings.CageSquirt), nameof(Settings.FaceTongue),
        nameof(Settings.FaceGiverTongue), nameof(Settings.FaceDrool), nameof(Settings.NotesLocked),
        nameof(Settings.ToysRemoteTaken), nameof(Settings.RemoteToyPhone), nameof(Settings.RemoteToyHands),
        nameof(Settings.RemoteToyShake)
    ];
    private static readonly string[] Added1606Int = [
        nameof(Settings.CageSquirtStyle), nameof(Settings.FaceStyle), nameof(Settings.FaceGiverStyle),
        nameof(Settings.TailDragKey)
    ];
    private static readonly string[] Added1606 = [.. Added1606Bool, .. Added1606Int,
        nameof(Settings.StatusNoteWays), nameof(Settings.Cages), nameof(Settings.PairAudio),
        nameof(Settings.ToysRoutes), nameof(Settings.RemoteToys)];
    private static readonly string[] Added1660Bool = [
        nameof(Settings.IdleFaceTongue), nameof(Settings.IdleFaceDrool), nameof(Settings.HideSettingsOverview),
        nameof(Settings.CharacterCollapsed), nameof(Settings.SoundChainMoving)
    ];
    private static readonly string[] Added1660Int = [
        nameof(Settings.ConsentSound), nameof(Settings.IdleFace)
    ];
    private static readonly string[] Added1660Float = [
        nameof(Settings.IdleFaceStrength), nameof(Settings.IdleFaceTongueLift), nameof(Settings.FaceTongueLift),
        nameof(Settings.PairListRows), nameof(Settings.SoundLeashVolume)
    ];
    private static readonly string[] Added1660 = [.. Added1660Bool, .. Added1660Int, .. Added1660Float,
        nameof(Settings.SignEdits), nameof(Settings.SectionOrder), nameof(Settings.SettingsPage),
        nameof(Settings.ClosedSettingsChapters), nameof(Settings.FavoriteSettings)];
    private static readonly string[] Added1716Bool = [
        nameof(Settings.PreserveEmotion), nameof(Settings.PreserveSign), nameof(Settings.IdleFaceLinked),
        nameof(Settings.IdleFaceInEmotes), nameof(Settings.IdleFaceCombine),
        nameof(Settings.PhoneStick), nameof(Settings.PhonePortrait)
    ];
    private static readonly string[] Added1716Int = [
        nameof(Settings.IdleFaceMouth)
    ];
    private static readonly string[] Added1716Float = [
        nameof(Settings.IdleMouthStrength), nameof(Settings.IdleFaceTongueSide), nameof(Settings.IdleCheekStrength),
        nameof(Settings.FaceTongueSide), nameof(Settings.PhoneStickLength),
        nameof(Settings.PhoneCamHeight), nameof(Settings.PhoneSitDown),
        nameof(Settings.PhoneFovStart), nameof(Settings.PhoneFovMost),
        nameof(Settings.PhoneCamUp), nameof(Settings.PhoneCamSide),
        nameof(Settings.PhoneSelfieLeft), nameof(Settings.PhoneSelfieRight),
        nameof(Settings.PhoneSelfieUp), nameof(Settings.PhoneSelfieDown)
    ];
    private static readonly string[] Added1716 = [.. Added1716Bool, .. Added1716Int, .. Added1716Float,
        nameof(Settings.PairEmotes), nameof(Settings.IdleFaceFavorites)];
    private static readonly string[] Added1746Bool = [
        nameof(Settings.PhoneSquare),
        nameof(Settings.ToysDepthMouth), nameof(Settings.ToysDepthTits), nameof(Settings.ToysDepthHands)
    ];
    private static readonly string[] Added1746Float = [
        nameof(Settings.PhoneShake), nameof(Settings.PhoneTextAt),
        nameof(Settings.PhoneTextTall), nameof(Settings.PhoneCrowdWithin)
    ];
    private static readonly string[] Added1746 = [.. Added1746Bool, .. Added1746Float, nameof(Settings.PhoneShape)];
    private static readonly string[] Added1824Bool = [
        nameof(Settings.ShowHandPreview), nameof(Settings.ShowPosePreview), nameof(Settings.RpSmoke),
        nameof(Settings.RpSounds), nameof(Settings.ToyMotionToggle), nameof(Settings.PhoneCrowdNpc),
        nameof(Settings.PhoneCrowdPc), nameof(Settings.AutoPrefsHaveCodes),
        nameof(Settings.ToysWandTaken), nameof(Settings.ToysWandGiven)
    ];
    private static readonly string[] Added1824Int = [
        nameof(Settings.RpHolds), nameof(Settings.ToyMotionKey), nameof(Settings.ToyPattern)
    ];
    private static readonly string[] Added1824Float = [
        nameof(Settings.RpLipAt), nameof(Settings.RpLife), nameof(Settings.ToySpeed),
        nameof(Settings.ToyDepth), nameof(Settings.ToyDepthMin), nameof(Settings.ToyVibe),
        nameof(Settings.ToyFloppy), nameof(Settings.ToysWandStrength)
    ];
    private static readonly string[] Added1824 = [.. Added1824Bool, .. Added1824Int, .. Added1824Float,
        nameof(Settings.HandPreviewColor), nameof(Settings.HandPreviewFarColor), nameof(Settings.FacePoseFolder),
        nameof(Settings.RpEdits), nameof(Settings.RpPoses), nameof(Settings.ToyColors), nameof(Settings.ToyAccents),
        nameof(Settings.ToySizes), nameof(Settings.ToyLengths), nameof(Settings.ToyWidths), nameof(Settings.ToyClears),
        nameof(Settings.ToyEdits)];
    private static readonly string[] Added1885Bool = [
        nameof(Settings.RpTipsyBody), nameof(Settings.RpTipsyWalk), nameof(Settings.RpScreen),
        nameof(Settings.RpScreenCalm), nameof(Settings.RpShare), nameof(Settings.RpBubble),
        nameof(Settings.RpLoose), nameof(Settings.RpIce), nameof(Settings.MeasuredSpots),
        nameof(Settings.GrabObjects)
    ];
    private static readonly string[] Added1885Int = [
        nameof(Settings.RpTab), nameof(Settings.CountsReset)
    ];
    private static readonly string[] Added1885Float = [
        nameof(Settings.RpHead), nameof(Settings.RpWears), nameof(Settings.RpScreenDrunk),
        nameof(Settings.RpScreenHigh), nameof(Settings.RpBubbleScale), nameof(Settings.RpBubbleOpacity)
    ];
    private static readonly string[] Added1885 = [.. Added1885Bool, .. Added1885Int, .. Added1885Float,
        nameof(Settings.AnimSync), nameof(Settings.RpSections), nameof(Settings.RpMixes),
        nameof(Settings.RpBubbleAt), nameof(Settings.QuickBar)];
    private static readonly string[] Added1933Bool = [
        nameof(Settings.RpBreaks), nameof(Settings.RpTumble), nameof(Settings.RpKick),
        nameof(Settings.RpPassOut), nameof(Settings.RpCaffeineBody), nameof(Settings.RpEarsOn), nameof(Settings.RpEarsAll),
        nameof(Settings.RpLetIn), nameof(Settings.RpTossSpent), nameof(Settings.RpRealSmokes),
        nameof(Settings.HonorificOn), nameof(Settings.HonorificUnder), nameof(Settings.HonorificColourOn),
        nameof(Settings.HonorificSupporter), nameof(Settings.HonorificAlways)
    ];
    private static readonly string[] Added1933Int = [
        nameof(Settings.RpCaffeineLooks), nameof(Settings.RpFed), nameof(Settings.HonorificSeconds),
        nameof(Settings.HonorificGlowKind), nameof(Settings.HonorificGradient), nameof(Settings.HonorificMotion)
    ];
    private static readonly string[] Added1933Float = [
        nameof(Settings.RpShards), nameof(Settings.RpSleepFor), nameof(Settings.RpScreenOut),
        nameof(Settings.RpScreenCaffeine), nameof(Settings.RpEars), nameof(Settings.RpBurnsFor),
        nameof(Settings.RpTossStays), nameof(Settings.RpLollyAt), nameof(Settings.RpPuffs)
    ];
    private static readonly string[] Added1933 = [.. Added1933Bool, .. Added1933Int, .. Added1933Float,
        nameof(Settings.RpDyes), nameof(Settings.HonorificStats), nameof(Settings.HonorificLast),
        nameof(Settings.HonorificColour), nameof(Settings.HonorificGlow), nameof(Settings.HonorificGlow2)];
    private static readonly string[] Added0213Bool = [
        nameof(Settings.ShowNsfwOptions), nameof(Settings.RpGameHidesHud), nameof(Settings.DrawInPicture),
        nameof(Settings.RpBoardFlat), nameof(Settings.RpRaceThings), nameof(Settings.RpGameHelp)
    ];
    private static readonly string[] Added0213Int = [
        nameof(Settings.DpsRestHands), nameof(Settings.RpRaceLaps), nameof(Settings.RpBoardMinutes)
    ];
    private static readonly string[] Added0213 = [.. Added0213Bool, .. Added0213Int,
        nameof(Settings.DefThrowOk), nameof(Settings.DefFluidsOk), nameof(Settings.RpCardOwed),
        nameof(Settings.ActorPresets), nameof(Settings.ActorAssignments)];
    private static readonly string[] Added0225Bool = [
        nameof(Settings.RpJackSurrender), nameof(Settings.RpJackInsure)
    ];
    private static readonly string[] Added0225Int = [
        nameof(Settings.RpCardSecs), nameof(Settings.RpCardPace), nameof(Settings.RpCardPlays)
    ];
    private static readonly string[] Added0225Float = [
        nameof(Settings.RpCardSize), nameof(Settings.RpBoardSize)
    ];
    private static readonly string[] Added0225 = [.. Added0225Bool, .. Added0225Int, .. Added0225Float,
        nameof(Settings.CameraFollowWas), nameof(Settings.RpCardDares)];
    private static readonly string[] Added0236Bool = [
        nameof(Settings.FetchPropsAhead), nameof(Settings.FetchBubble), nameof(Settings.FollowThroughDoors)
    ];
    private static readonly string[] Added0236Int = [
        nameof(Settings.RpSitPose), nameof(Settings.RpGameKeyboard), nameof(Settings.PenisSoftBend)
    ];
    private static readonly string[] Added0236Float = [
        nameof(Settings.RpCuffUp), nameof(Settings.RpCuffOut), nameof(Settings.RpCuffApart)
    ];
    private static readonly string[] Added0236 = [.. Added0236Bool, .. Added0236Int, .. Added0236Float,
        nameof(Settings.FetchBubbleAt)];
    private static bool[] Flags(Settings s) => [s.PurpleTheme, s.CorruptionClimax, s.CorruptionBreed, s.CorruptionArousal, s.CorruptionExposure];
    private static void SetFlags(Settings s, bool[] flags) {
        (s.PurpleTheme, s.CorruptionClimax, s.CorruptionBreed, s.CorruptionArousal, s.CorruptionExposure) =
            (flags[0], flags[1], flags[2], flags[3], flags[4]);
    }
    private static readonly STJ.JsonSerializerOptions SyncJson = new() { IncludeFields = true };
    private readonly JsonSerializerSettings json = new() {
        TypeNameHandling = mode, TypeNameAssemblyFormatHandling = format, Formatting = Formatting.Indented
    };
    private string Common => Path.Combine(root, "GrabbySlappy.json");
    private string Legacy => Path.Combine(root, "GrabbySlappyUI.json");
    private string Side => Path.Combine(root, "GrabbySlappy", "sync", Owner + ".json");
    private string Extra => Path.Combine(root, "GrabbySlappyUI", "ui-settings.json");
    private string phase = "sample";

    private sealed class Failure(int line) : Exception { public int Line => line; }
    private static void Check(bool ok, [CallerLineNumber] int line = 0) {
        if(!ok) throw new Failure(line);
    }

    private static N.Settings Sample() {
        var s = new N.Settings {
            SyncOwner = Owner, SyncKey = Convert.ToBase64String(new byte[32]), IntroSeen = true,
            GposeWindowOpens = false, GposeAutoOpen = false, DpsAutoOpen = false,
            WindowZooms = { ["sample"] = 1.25f }, KeybindJobs = [2, 17],
            LipsOffset = new(0.0125f, -0.02375f, 0.004f), LipsOffsetSet = true, PermaDangle = true,
            CarryNudges = [0.1f, -0.2f, 0.3f], CarryTurns = [-180f, 12.25f, 0f, 33.5f, -9.75f, 180f],
            PenisSoftOut = -1.25f, PenisSoftUp = 2.75f, PenisSwingSides = 47.5f, StatsOn = false,
            CumSplats = false, CumAmount = 1.75f, PenisBendMost = 37.5f, PenisCollides = false, HolesFit = false,
            IHavePussy = true, IHavePenis = false,
            OverrideGameKeybinds = true, CageSquirt = true, CageSquirtStyle = 1,
            FaceStyle = 3, FaceTongue = true, FaceGiverStyle = 2, FaceGiverTongue = true, FaceDrool = true,
            StatusNoteWays = N.Settings.NoteWays.OnScreen | N.Settings.NoteWays.Toast, NotesLocked = true,
            TailDragKey = 76, ToysRemoteTaken = false, RemoteToyPhone = false, RemoteToyHands = false, RemoteToyShake = false,
            Cages = [new() { Id = "cage0001", On = true, Name = "样本锁", Slot = 7, Item = 1234, Model = 56, Variant = 2, Pitch = 35f, Yaw = -5f }],
            PairAudio = { [Owner] = new() { AllMuted = false, DirectMuted = true, AutoMuted = false, Overrides = { ["keep"] = false } } },
            ToysRoutes = { ["SampleToy"] = new() { Slaps = false, Strokes = false } },
            ConsentSound = 9,
            SignEdits = { ["1:0"] = [0.1f, -0.2f, 0.3f, 0f, 0f, 0f, 1f, 0.25f, 0f, -0.25f] },
            IdleFace = 101, IdleFaceStrength = 1.4f, IdleFaceTongue = true, IdleFaceDrool = true,
            IdleFaceTongueLift = 12.5f, FaceTongueLift = -8.5f,
            PairEmotes = N.Settings.EmotePolicy.Allow, PreserveEmotion = true, PreserveSign = true,
            IdleFaceLinked = true, IdleMouthStrength = 1.15f, IdleFaceTongueSide = -14.5f,
            IdleCheekStrength = 0.65f, IdleFaceInEmotes = true, IdleFaceCombine = true, IdleFaceMouth = 104,
            IdleFaceFavorites = [new() { Name = "样本收藏", Face = 201, Mouth = 104, Combine = true, Linked = false,
                Strength = 1.2f, MouthStrength = 0.9f, CheekStrength = 0.6f, Tongue = true, TongueLift = 10f, TongueSide = -15f, Drool = true }],
            FaceTongueSide = 11.5f,
            PhoneStick = true, PhoneStickLength = 0.85f, PhoneCamHeight = -0.15f, PhoneSitDown = 0.12f, PhoneShake = 0.35f,
            PhonePortrait = true, PhoneSquare = true, PhoneShape = "3:4", PhoneTextAt = 0.28f, PhoneTextTall = 1.6f,
            PhoneCrowdWithin = 14f, PhoneCrowdNpc = false, PhoneCrowdPc = false,
            ShowHandPreview = false, ShowPosePreview = false,
            HandPreviewColor = new(0.15f, 0.45f, 0.75f), HandPreviewFarColor = new(0.85f, 0.35f, 0.15f),
            RpEdits = new() { ["rp_cigarette:1"] = [0.05f, -0.02f, 0.01f, 0f, 0f, 0f, 1f, 0.1f, 0f, 0f] },
            RpPoses = new() { ["rp_cigarette"] = 2 },
            RpLipAt = 0.35f, RpSmoke = false, RpHolds = 2, RpLife = 1.4f, RpSounds = false,
            AnimSync = N.Settings.EmotePolicy.Allow,
            RpHead = 1.35f, RpWears = 0.65f, RpTipsyBody = false, RpTipsyWalk = false,
            RpScreenDrunk = 0.55f, RpScreenHigh = 0.45f, RpScreen = false, RpScreenCalm = true,
            RpTab = 2, RpSections = new() { ["吧台"] = true, ["咖啡厅"] = false },
            RpMixes = [new() { Name = "样本特调", Colour = new(0.6f, 0.25f, 0.4f), Strength = 0.75f, Wakes = 0.85f }],
            RpDyes = new() { ["rp_purse"] = "112233445566778899aabbcc" },
            RpBreaks = false, RpShards = 12f, RpTumble = false, RpKick = false,
            ShowNsfwOptions = false, RpGameHidesHud = false, DrawInPicture = false,
            DpsRestHands = 2, DefThrowOk = false, DefFluidsOk = false,
            RpBoardFlat = false, RpBoardMinutes = 5, RpRaceLaps = 5, RpRaceThings = false, RpGameHelp = false,
            CameraFollowWas = new() { [Owner] = 2u },
            RpCardSize = 1.5f, RpBoardSize = 1.35f,
            RpCardSecs = 25, RpCardPace = 1, RpCardPlays = 2,
            RpCardDares = ["样本大冒险一", "样本大冒险二"],
            RpJackSurrender = true, RpJackInsure = true,
            RpCardOwed = [new() { Who = "peer", Uid = "keep", Name = "样本对手", Table = "board", Much = 1500, Mine = true, Sent = true }],
            RpCuffUp = 0.35f, RpCuffOut = -0.25f, RpCuffApart = 0.6f,
            RpSitPose = 2, RpGameKeyboard = 2,
            FetchPropsAhead = false, FetchBubble = false, FetchBubbleAt = new(512f, 320f),
            FollowThroughDoors = true, PenisSoftBend = 45,
            ActorPresets = [new() { Id = Guid.Parse("11111111-2222-3333-4444-555555555555"), Name = "样本演员", Collection = new() { Id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"), Name = "样本合集" } }],
            ActorAssignments = [new() { Name = "样本演员", World = 10, Assigned = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee") }],
            RpPassOut = false, RpSleepFor = 30f, RpScreenOut = 0.5f, RpCaffeineBody = false,
            RpScreenCaffeine = 0.6f, RpCaffeineLooks = 45, RpEarsOn = false, RpEarsAll = false, RpEars = 0.4f,
            RpFed = 1, RpLetIn = false, RpBurnsFor = 8.5f, RpTossStays = 10f, RpTossSpent = true, RpRealSmokes = true,
            RpLollyAt = -0.25f, RpPuffs = 1.5f,
            HonorificOn = true, HonorificUnder = true, HonorificColourOn = true, HonorificSupporter = true,
            HonorificStats = new() { ["SlapsGiven"] = new() { On = true, Text = "拍拍 {count}" } },
            HonorificLast = "SlapsGiven", HonorificAlways = true, HonorificSeconds = 3,
            HonorificColour = new(0.9f, 0.8f, 0.7f), HonorificGlow = new(0.2f, 0.6f, 0.9f), HonorificGlow2 = new(0.8f, 0.3f, 0.5f),
            HonorificGlowKind = 2, HonorificGradient = -1, HonorificMotion = 2,
            RpShare = false, RpBubble = false, RpLoose = false,
            RpBubbleScale = 1.25f, RpBubbleOpacity = 0.75f, RpBubbleAt = new(420f, 260f), RpIce = false,
            MeasuredSpots = false, GrabObjects = false, CountsReset = 3,
            QuickBar = new() {
                On = true, Rows = 2, Vertical = true, Locked = true, ShowInCombat = true,
                Size = 1.2f, WheelSize = false, Fade = 0.8f, X = 0.35f, Y = 0.65f,
                Slots = ["main:kiss", "prop:rp_cigarette", null, "main:phone", null, "main:hug", null, null, null, null]
            },
            FacePoseFolder = "synthetic-poses",
            ToyMotionKey = 75, ToyMotionToggle = false, ToySpeed = 62f, ToyDepth = 0.85f, ToyDepthMin = 0.22f,
            ToyColors = [new(0.8f, 0.3f, 0.5f)], ToyAccents = [new(0.2f, 0.4f, 0.9f)],
            ToyVibe = 1.35f, ToyFloppy = 0.65f, ToySizes = [1.1f], ToyLengths = [1.25f], ToyWidths = [0.95f], ToyClears = [0.3f],
            ToyPattern = 3, ToyEdits = new() { ["0:1"] = [0.02f, 0.03f, -0.01f, 0f, 0f, 0f, 1f, 0f, 0f, 0f] },
            AutoPrefsHaveCodes = true, ToysWandTaken = false, ToysWandGiven = true, ToysWandStrength = 0.65f,
            PhoneFovStart = 0.88f, PhoneFovMost = 1.25f,
            PhoneCamUp = 0.2f, PhoneCamSide = -0.1f, PhoneSelfieLeft = 180f, PhoneSelfieRight = 160f,
            PhoneSelfieUp = 80f, PhoneSelfieDown = 70f,
            ToysDepthMouth = false, ToysDepthTits = false, ToysDepthHands = false,
            SectionOrder = [N.MainSection.Toolbar, N.MainSection.Sync, N.MainSection.Dps, N.MainSection.Together, N.MainSection.Fun, N.MainSection.RightNow],
            SettingsPage = "DPS", HideSettingsOverview = false,
            ClosedSettingsChapters = ["dps"], FavoriteSettings = ["SoundLeashVolume"],
            CharacterCollapsed = true, PairListRows = 7.5f,
            SoundChainMoving = false, SoundLeashVolume = 1.35f,
            HandStrokes = [new() { ElbowStroke = 15f, ElbowFinger = -20f, ElbowPat = 30f }, new()],
            TitsMove = 1.25f, TitsBob = 2.5f, TitsDepth = -.025f, TitsMirror = true, DpsSpeed = 3f,
            UndressAs = { [3] = new() { Item = 42, Dye1 = 5 } },
            CharacterSyncs = { [Other] = new() {
                Key = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray()),
                Pairs = [new() { Uid = "other", Note = "untouched", CarryOk = true, PairEmotes = N.Settings.EmotePolicy.Deny, AnimSync = N.Settings.EmotePolicy.Allow }]
            } }
        };
        foreach(var id in new[] { "remove-ui", "remove-normal", "keep" }) {
            s.SyncPairs.Add(new() { Uid = id, Note = "样本-" + id, HandsOk = true, TouchOk = true, ThrowOk = id == "keep" ? false : null, FluidsOk = id == "keep" ? false : null, KissOk = true, LewdOk = id == "keep", PairEmotes = id == "keep" ? N.Settings.EmotePolicy.Allow : null, AnimSync = id == "keep" ? N.Settings.EmotePolicy.Deny : null });
            s.AutoPairPrefs.Add(new() { Ident = id, Uid = id, Name = id, HandsOk = true, TouchOk = true, ThrowOk = id == "keep" ? false : null, FluidsOk = id == "keep" ? false : null, CarryOk = true, LewdOk = id == "keep", Own = id == "keep" ? 5 : 0, PairEmotes = id == "keep" ? N.Settings.EmotePolicy.Deny : null, AnimSync = id == "keep" ? N.Settings.EmotePolicy.Allow : null });
            s.CodePins.Add(id, new() { Uid = id, Seen = new DateTime(2025, 6, 2, 4, 5, 6, DateTimeKind.Utc) });
        }
        int count = 0;
        foreach(var field in typeof(N.Settings).GetFields().Where(f => f.FieldType == typeof(int) && f.Name.StartsWith("Stat", StringComparison.Ordinal)))
            field.SetValue(s, ++count * 10);
        Check(count > 0 && s.StatCame > 0 && s.StatSlapsGiven > 0 && !s.StatsOn);
        return s;
    }

    // Compare every shared member, including all Stat* counters and all permission bits.
    private static void Same(object expected, object actual, [CallerLineNumber] int line = 0) {
        static JObject Shared(object obj) {
            var data = JObject.FromObject(obj);
            if(obj is Settings) foreach(var name in Extras) Check(data.Remove(name));
            return data;
        }
        Check(JToken.DeepEquals(Shared(expected), Shared(actual)), line);
    }

    private static N.CharacterSync Current(N.Settings s) => new() { Key = s.SyncKey, Pairs = s.SyncPairs };
    private N.CharacterSync NormalSide() => STJ.JsonSerializer.Deserialize<N.CharacterSync>(File.ReadAllText(Side), SyncJson)!;
    private void WriteSide(N.CharacterSync sync) {
        Directory.CreateDirectory(Path.GetDirectoryName(Side)!);
        File.WriteAllText(Side, STJ.JsonSerializer.Serialize(sync, SyncJson));
    }

    // Declaring the root as an interface makes Auto emit the real assembly-qualified Settings name.
    private void WriteNormal(N.Settings s, bool withSide) {
        File.WriteAllText(Common, JsonConvert.SerializeObject(s, typeof(N.IPluginConfiguration), json));
        if(withSide) WriteSide(Current(s));
    }

    private N.Settings ReadNormal() {
        var text = File.ReadAllText(Common);
        return json.TypeNameHandling is TypeNameHandling.None or TypeNameHandling.Arrays
            ? JsonConvert.DeserializeObject<N.Settings>(text, json)!
            : (N.Settings)JsonConvert.DeserializeObject<N.IPluginConfiguration>(text, json)!;
    }

    private void CheckExtension(Settings ui, bool[] expected, bool legacy = false, string? expectedType = null) {
        var main = JObject.Parse(File.ReadAllText(Common));
        expectedType ??= json.TypeNameAssemblyFormatHandling == TypeNameAssemblyFormatHandling.Full
            ? typeof(N.Settings).AssemblyQualifiedName : "GrabbySlappy.Settings, GrabbySlappy";
        Check(main.Properties().First().Name == "$type" && (string?)main["$type"] == expectedType);
        var side = JObject.Parse(File.ReadAllText(Side));
        Check(Extras.All(field => !main.ContainsKey(field) && !side.ContainsKey(field)));
        Check(File.Exists(Legacy) == legacy);
        var data = JObject.Parse(File.ReadAllText(Extra));
        foreach(var name in Added1297.Concat(Added1356).Concat(Added1519).Concat(Added1606).Concat(Added1660).Concat(Added1716).Concat(Added1746).Concat(Added1824).Concat(Added1885).Concat(Added1933).Concat(Added0213).Concat(Added0225).Concat([nameof(Settings.CumOn), nameof(Settings.PenisPermaSoft),
                                                               nameof(Settings.CumAmount), nameof(Settings.DpsSpeed)]))
            Check(main.ContainsKey(name) && !data.ContainsKey(name) && !side.ContainsKey(name));
        foreach(var name in Added1606Bool.Concat(Added1660Bool).Concat(Added1716Bool).Concat(Added1746Bool).Concat(Added1824Bool).Concat(Added1885Bool).Concat(Added1933Bool).Concat(Added0213Bool).Concat(Added0225Bool))
            Check(main[name]?.Type == JTokenType.Boolean && (bool)main[name]! == (bool)typeof(Settings).GetField(name)!.GetValue(ui)!);
        foreach(var name in Added1606Int.Concat(Added1660Int).Concat(Added1716Int).Concat(Added1824Int).Concat(Added1885Int).Concat(Added1933Int).Concat(Added0213Int).Concat(Added0225Int))
            Check(main[name]?.Type == JTokenType.Integer && (int)main[name]! == (int)typeof(Settings).GetField(name)!.GetValue(ui)!);
        foreach(var name in Added1660Float.Concat(Added1716Float).Concat(Added1746Float).Concat(Added1824Float).Concat(Added1885Float).Concat(Added1933Float).Concat(Added0225Float))
            Check(main[name]?.Type == JTokenType.Float && (float)main[name]! == (float)typeof(Settings).GetField(name)!.GetValue(ui)!);
        Check(main[nameof(Settings.PhoneShape)]?.Type == JTokenType.String && (string?)main[nameof(Settings.PhoneShape)] == ui.PhoneShape);
        Check(main[nameof(Settings.PairEmotes)]?.Type == JTokenType.Integer && (int)main[nameof(Settings.PairEmotes)]! == (int)ui.PairEmotes);
        Check(main[nameof(Settings.AnimSync)]?.Type == JTokenType.Integer && (int)main[nameof(Settings.AnimSync)]! == (int)ui.AnimSync);
        Check(main[nameof(Settings.RpBubbleAt)] is JObject bubbleAt &&
              (float?)bubbleAt["X"] == ui.RpBubbleAt.X && (float?)bubbleAt["Y"] == ui.RpBubbleAt.Y);
        Check(main[nameof(Settings.QuickBar)] is JObject);
        foreach(var name in Added1356.Concat(Added1519).Concat([nameof(Settings.CumAmount), nameof(Settings.DpsSpeed)])) {
            var expectedValue = typeof(Settings).GetField(name)!.GetValue(ui);
            Check(expectedValue is bool b ? main[name]?.Type == JTokenType.Boolean && (bool)main[name]! == b
                                         : main[name]?.Type == JTokenType.Float && (float)main[name]! == (float)expectedValue!);
        }
        foreach(var (name, value) in new[] {
            (nameof(Settings.CumOn), ui.CumOn), (nameof(Settings.PenisPermaSoft), ui.PenisPermaSoft),
            (nameof(Settings.LipsOffsetSet), ui.LipsOffsetSet), (nameof(Settings.PermaDangle), ui.PermaDangle),
            (nameof(Settings.StatsOn), ui.StatsOn)
        }) Check(main[name]?.Type == JTokenType.Boolean && (bool)main[name]! == value);
        Check(main[nameof(Settings.LipsOffset)] is JObject offset &&
              (float?)offset["X"] == ui.LipsOffset.X && (float?)offset["Y"] == ui.LipsOffset.Y && (float?)offset["Z"] == ui.LipsOffset.Z);
        var turns = main[nameof(Settings.CarryTurns)];
        if(turns is JObject wrapper) turns = wrapper["$values"];
        Check(turns is JArray angles && angles.Values<float>().SequenceEqual(ui.CarryTurns));
        Check((float?)main[nameof(Settings.PenisSoftOut)] == ui.PenisSoftOut &&
              (float?)main[nameof(Settings.PenisSoftUp)] == ui.PenisSoftUp &&
              (float?)main[nameof(Settings.PenisSwingSides)] == ui.PenisSwingSides);
        for(int i = 0; i < Extras.Length; i++) {
            var token = data[Extras[i]];
            Check(token?.Type == JTokenType.Boolean && (bool)token == expected[i]);
        }
    }

    private void Defaults() {
        phase = "1287 and 1297 defaults";
        var defaults = new N.Settings();
        Check(defaults is { CumOn: true, PenisPermaSoft: false, LipsOffsetSet: false, PermaDangle: false,
            CarryTurns: { Length: 0 }, PenisSoftOut: 0f, PenisSoftUp: 0f, PenisSwingSides: 35f, StatsOn: true });
        Check(defaults.LipsOffset == System.Numerics.Vector3.Zero);
        Check(defaults is { CumSplats: true, CumAmount: 2f, PenisBendMost: 60f, PenisCollides: true, HolesFit: true,
                            IHavePussy: false, IHavePenis: false,
                            OverrideGameKeybinds: false, CageSquirt: false, CageSquirtStyle: 0,
                            FaceStyle: 0, FaceTongue: false, FaceGiverStyle: 0, FaceGiverTongue: false, FaceDrool: false,
                            StatusNoteWays: N.Settings.NoteWays.OnScreen, NotesLocked: false, TailDragKey: 0,
                            ToysRemoteTaken: true, RemoteToyPhone: true, RemoteToyHands: true, RemoteToyShake: true,
                            ConsentSound: 5, IdleFace: 0, IdleFaceStrength: 0.8f, IdleFaceTongue: false, IdleFaceDrool: false,
                            IdleFaceTongueLift: 0f, FaceTongueLift: 0f, SettingsPage: "General", HideSettingsOverview: true,
                            CharacterCollapsed: false, PairListRows: 0f, SoundChainMoving: true, SoundLeashVolume: 1f,
                            Version: 51, PairEmotes: N.Settings.EmotePolicy.Ask, AnimSync: N.Settings.EmotePolicy.Ask,
                            PreserveEmotion: false, PreserveSign: false,
                            GrabObjects: true, MeasuredSpots: true,
                            RpHead: 1f, RpWears: 1f, RpTipsyBody: true, RpTipsyWalk: true,
                            RpScreenDrunk: 1f, RpScreenHigh: 1f, RpScreen: true, RpScreenCalm: false,
                            RpTab: 0, RpShare: true, RpBubble: true, RpLoose: true,
                            RpBubbleScale: 1f, RpBubbleOpacity: 1f, RpIce: true, CountsReset: 0,
                            IdleFaceLinked: false, IdleMouthStrength: 0.8f, IdleFaceTongueSide: 0f, IdleCheekStrength: 0.8f,
                            IdleFaceInEmotes: false, IdleFaceCombine: false, IdleFaceMouth: 0, FaceTongueSide: 0f,
                            PhoneStick: false, PhoneStickLength: 0.55f, PhoneCamHeight: 0f, PhoneSitDown: 0f, PhoneShake: 1f,
                            PhonePortrait: false, PhoneSquare: false, PhoneShape: "16:9", PhoneTextAt: 0.62f, PhoneTextTall: 1f,
                            PhoneCrowdWithin: 8f, PhoneCrowdNpc: true, PhoneCrowdPc: true,
                            ShowHandPreview: true, ShowPosePreview: true,
                            RpLipAt: 0f, RpSmoke: true, RpHolds: 0, RpLife: 1f, RpSounds: true,
                            ToyMotionKey: 0, ToyMotionToggle: true, ToySpeed: 45f, ToyDepth: 0.75f, ToyDepthMin: 0.15f,
                            ToyVibe: 1f, ToyFloppy: 1f, ToyPattern: 0,
                            AutoPrefsHaveCodes: false, ToysWandTaken: true, ToysWandGiven: false, ToysWandStrength: 1f,
                            PhoneFovStart: 0.92f, PhoneFovMost: 1.35f,
                            PhoneCamUp: 0f, PhoneCamSide: 0f, PhoneSelfieLeft: 190f, PhoneSelfieRight: 170f,
                            PhoneSelfieUp: 84f, PhoneSelfieDown: 82f,
                            ToysDepthMouth: true, ToysDepthTits: true, ToysDepthHands: true,
                            RpCardSize: 1f, RpBoardSize: 1f, RpCardSecs: 0, RpCardPace: 0, RpCardPlays: 0,
                            RpJackSurrender: false, RpJackInsure: false,
                            RpCuffUp: 0f, RpCuffOut: 0f, RpCuffApart: 0f, RpSitPose: 0, RpGameKeyboard: 0,
                            FetchPropsAhead: true, FetchBubble: true, FollowThroughDoors: false, PenisSoftBend: 0,
                            TitsMove: .5f, TitsBob: .25f, TitsDepth: 0f, TitsMirror: false, DpsSpeed: 1f });
        Check(defaults.FetchBubbleAt == new System.Numerics.Vector2(-1f, -1f));
        Check(defaults.HandPreviewColor == new System.Numerics.Vector3(0.28f, 0.65f, 0.88f) &&
              defaults.HandPreviewFarColor == new System.Numerics.Vector3(0.95f, 0.24f, 0.2f));
        Same(defaults, new Settings());
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Same(defaults, ui);
        store.Save(ui);
        Same(defaults, ReadNormal());
    }

    private void MissingSettings(bool? cumOn, bool? permaSoft, bool legacy = false, string[]? missing = null, int version = 1287) {
        phase = "older or partial settings input";
        var expected = Sample();
        expected.CumOn = cumOn ?? true;
        expected.PenisPermaSoft = permaSoft ?? false;
        var input = JObject.Parse(JsonConvert.SerializeObject(expected, typeof(N.IPluginConfiguration), json));
        if(cumOn == null) Check(input.Remove(nameof(Settings.CumOn)));
        if(permaSoft == null) Check(input.Remove(nameof(Settings.PenisPermaSoft)));
        var defaults = new N.Settings();
        foreach(var name in missing ?? [.. Added1297, .. Added1356]) {
            Check(input.Remove(name));
            var field = typeof(N.Settings).GetField(name)!;
            field.SetValue(expected, field.GetValue(defaults));
        }
        string? oldType = null;
        if(!legacy && json.TypeNameAssemblyFormatHandling == TypeNameAssemblyFormatHandling.Full) {
            oldType = $"GrabbySlappy.Settings, GrabbySlappy, Version=0.1.{version}.0, Culture=neutral, PublicKeyToken=null";
            input["$type"] = oldType;
        }
        if(legacy) {
            input["$type"] = "GrabbySlappy.Settings, GrabbySlappyUI";
            input["PurpleTheme"] = false;
        }
        var text = input.ToString();
        File.WriteAllText(legacy ? Legacy : Common, text);
        if(!legacy) Same(expected, ReadNormal());

        phase = "migrate missing settings and save";
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Same(expected, ui);
        bool[] flags = [!legacy, false, false, false, false];
        Check(Flags(ui).SequenceEqual(flags));
        store.Save(ui);
        CheckExtension(ui, flags, legacy, oldType);
        Same(expected, ReadNormal());
        var reopened = new SharedConfigStore(root).Load<Settings>();
        Same(expected, reopened);
        Check(Flags(reopened).SequenceEqual(flags));
        if(legacy) Check(File.ReadAllText(Legacy) == text);
    }

    private void RoundTrip(bool withSide, bool nested = false, bool[]? combination = null, bool cumOn = true, bool permaSoft = false) {
        var original = Sample();
        (original.CumOn, original.PenisPermaSoft) = (cumOn, permaSoft);
        WriteNormal(original, withSide);
        var input = JObject.Parse(File.ReadAllText(Common));
        if(nested) {
            // Use Json.NET's own object metadata on each element of the ordinary lists.
            var typed = JsonSerializer.Create(new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Objects });
            input["SyncPairs"] = JArray.FromObject(original.SyncPairs, typed);
            input["AutoPairPrefs"] = JArray.FromObject(original.AutoPairPrefs, typed);
            Check(input["SyncPairs"]![0]!["$type"] != null);
            File.WriteAllText(Common, input.ToString());
        }
        if(json.TypeNameHandling == TypeNameHandling.Auto) {
            var stamp = (string?)input["$type"];
            Check(stamp != null && stamp.StartsWith("GrabbySlappy.Settings, GrabbySlappy", StringComparison.Ordinal));
            Check(stamp!.Contains("Version=") == (json.TypeNameAssemblyFormatHandling == TypeNameAssemblyFormatHandling.Full));
        }
        if(json.TypeNameHandling is TypeNameHandling.Objects or TypeNameHandling.All)
            Check(input["CharacterSyncs"]!["$type"] != null);
        if(json.TypeNameHandling is TypeNameHandling.Arrays or TypeNameHandling.All)
            Check(input["SyncPairs"]!["$values"] is JArray);
        phase = "ordinary control";
        Same(original, ReadNormal());
        if(withSide) Same(Current(original), NormalSide());

        var store = new SharedConfigStore(root);
        var ui = FirstLoad(store);
        Same(original, ui);
        bool[] defaults = [true, false, false, false, false];
        Check(Flags(new Settings()).SequenceEqual(defaults) && Flags(ui).SequenceEqual(defaults));
        if(withSide) Same(Current(original), store.ReadSync<CharacterSync>(Owner)!);
        else Check(store.ReadSync<CharacterSync>(Owner) == null);

        phase = "UI delete and save";
        ui.SyncPairs.RemoveAt(0);
        ui.AutoPairPrefs.RemoveAt(0);
        Check(ui.CodePins.Remove("remove-ui"));
        ui.SyncPairs[1].HandsOk = ui.SyncPairs[1].TouchOk = false;
        ui.SyncPairs[1].Paused = true;
        ui.AutoPairPrefs[1].HandsOk = ui.AutoPairPrefs[1].TouchOk = false;
        ui.AutoPairPrefs[1].Paused = true;
        ui.StatCame += 3;
        ui.DefTouchOk = false;
        ui.AutoDenyHands = true;
        ui.Enabled = false;
        bool[] flags = combination ?? [false, !nested, withSide || nested, !withSide, !withSide && !nested];
        SetFlags(ui, flags);
        (ui.CumOn, ui.PenisPermaSoft) = (!cumOn, !permaSoft);
        ui.LipsOffset = new(-0.003f, 0.03125f, -0.017f);
        ui.LipsOffsetSet = ui.PermaDangle = false;
        ui.CarryTurns = [6.75f, -12.5f, 90f];
        (ui.PenisSoftOut, ui.PenisSoftUp, ui.PenisSwingSides) = (3.25f, -0.5f, 19.75f);
        ui.StatsOn = true;
        ui.CumSplats = ui.PenisCollides = ui.HolesFit = true;
        (ui.IHavePussy, ui.IHavePenis) = (false, true);
        ui.TitsMirror = false;
        (ui.TitsMove, ui.TitsBob, ui.TitsDepth) = (2f, 3f, .04f);
        (ui.PenisBendMost, ui.CumAmount, ui.DpsSpeed) = (45f, 2.25f, 4f);
        store.Save(ui);
        CheckExtension(ui, flags);
        var extension = JObject.Parse(File.ReadAllText(Extra));
        extension["FutureOption"] = new JObject { ["Enabled"] = true };
        File.WriteAllText(Extra, extension.ToString());
        var savedExtra = File.ReadAllBytes(Extra);

        phase = "ordinary reload";
        var ordinary = ReadNormal();
        Same(ui, ordinary);
        Check((ordinary.CumOn, ordinary.PenisPermaSoft) == (!cumOn, !permaSoft));
        Same(Current(ordinary), NormalSide());
        Check(ordinary.SyncPairs.Count == 2 && ordinary.SyncPairs[1] is { Uid: "keep", HandsOk: false, TouchOk: false, Paused: true });
        Check(ordinary.StatCame == original.StatCame + 3 && ordinary.CodePins.Count == 2 && !ordinary.CodePins.ContainsKey("remove-ui"));
        Check(ordinary.AutoPairPrefs.Count == 2 && ordinary.AutoPairPrefs[1] is { Ident: "keep", HandsOk: false, TouchOk: false, Paused: true });
        Same(original.CharacterSyncs[Other], ordinary.CharacterSyncs[Other]);

        phase = "ordinary delete and save";
        ordinary.SyncPairs.RemoveAt(0);
        ordinary.AutoPairPrefs.RemoveAt(0);
        Check(ordinary.CodePins.Remove("remove-normal"));
        ordinary.SyncPairs.Single().KissOk = false;
        ordinary.AutoPairPrefs.Single().CarryOk = false;
        ordinary.StatSlapsGiven += 7;
        ordinary.ChatMuted = true;
        (ordinary.CumOn, ordinary.PenisPermaSoft) = (cumOn, permaSoft);
        ordinary.LipsOffset = new(0.017f, 0f, -0.01f);
        ordinary.LipsOffsetSet = ordinary.PermaDangle = true;
        ordinary.CarryTurns = [1f, 2f, 3f, -4f, -5f, -6f, 7f, 8f, 9f];
        (ordinary.PenisSoftOut, ordinary.PenisSoftUp, ordinary.PenisSwingSides) = (-0.75f, 1.25f, 0f);
        ordinary.StatsOn = false;
        ordinary.CumSplats = ordinary.PenisCollides = ordinary.HolesFit = false;
        (ordinary.IHavePussy, ordinary.IHavePenis) = (true, false);
        ordinary.TitsMirror = true;
        (ordinary.TitsMove, ordinary.TitsBob, ordinary.TitsDepth) = (0f, .75f, -.04f);
        (ordinary.PenisBendMost, ordinary.CumAmount, ordinary.DpsSpeed) = (70f, .5f, 0f);
        WriteNormal(ordinary, true);
        Check(savedExtra.SequenceEqual(File.ReadAllBytes(Extra)));
        phase = "second UI load";
        var reopened = new SharedConfigStore(root);
        var loaded = reopened.Load<Settings>();
        Same(ordinary, loaded);
        Check((loaded.CumOn, loaded.PenisPermaSoft) == (cumOn, permaSoft));
        Same(Current(ordinary), reopened.ReadSync<CharacterSync>(Owner)!);
        Check(loaded.SyncKey == original.SyncKey && loaded.SyncPairs.Single() is { Uid: "keep", KissOk: false, TouchOk: false });
        Check(loaded.AutoPairPrefs.Single() is { Ident: "keep", CarryOk: false, TouchOk: false } && loaded.CodePins.Single().Key == "keep");
        Check(loaded.StatSlapsGiven == original.StatSlapsGiven + 7 && loaded.StatCame == original.StatCame + 3);
        Check(flags.SequenceEqual(Flags(loaded)));
        if(combination != null) {
            phase = "conflicting flags in ordinary config";
            var main = JObject.Parse(File.ReadAllText(Common));
            for(int i = 0; i < Extras.Length; i++) {
                Check(!main.ContainsKey(Extras[i]));
                main[Extras[i]] = !flags[i];
            }
            File.WriteAllText(Common, main.ToString());
            reopened = new SharedConfigStore(root);
            loaded = reopened.Load<Settings>();
            Check(flags.SequenceEqual(Flags(loaded)));
            Same(ordinary, loaded);
        }

        phase = "clear all and reopen";
        loaded.SyncPairs.Clear();
        loaded.CodePins.Clear();
        loaded.AutoPairPrefs.Clear();
        loaded.LipsOffset = default;
        loaded.LipsOffsetSet = false;
        loaded.CarryTurns = [];
        var inverted = flags.Select(v => !v).ToArray();
        SetFlags(loaded, inverted);
        reopened.Save(loaded);
        CheckExtension(loaded, inverted);
        Check(JToken.DeepEquals(extension["FutureOption"], JObject.Parse(File.ReadAllText(Extra))["FutureOption"]));
        Same(loaded, ReadNormal());
        Check(NormalSide().Pairs.Count == 0);
        var final = new SharedConfigStore(root).Load<Settings>();
        Check(JToken.DeepEquals(JObject.FromObject(loaded), JObject.FromObject(final)));
    }

    private Settings FirstLoad(SharedConfigStore store) {
        phase = "first UI load";
        var before = File.ReadAllBytes(Common);
        var side = File.Exists(Side) ? File.ReadAllBytes(Side) : null;
        try { return store.Load<Settings>(); }
        catch(SharedConfigException) {
            phase = "rejected input integrity";
            Check(before.SequenceEqual(File.ReadAllBytes(Common)) && !File.Exists(Extra));
            Check(side == null ? !File.Exists(Side) : side.SequenceEqual(File.ReadAllBytes(Side)));
            phase = "first UI load (input unchanged)";
            throw;
        }
    }

    // Isolate a single container's metadata from the rest of the Objects/Arrays profile.
    private void Container(string field, TypeNameHandling handling) {
        var original = Sample();
        WriteNormal(original, false);
        var input = JObject.Parse(File.ReadAllText(Common));
        var typed = JObject.FromObject(original, JsonSerializer.Create(new JsonSerializerSettings { TypeNameHandling = handling }));
        if(handling == TypeNameHandling.Objects) {
            ((JObject)input[field]!).AddFirst(new JProperty("$type", typed[field]!["$type"]!));
        } else {
            Check(typed[field]!["$values"] is JArray);
            input[field] = typed[field];
        }
        File.WriteAllText(Common, input.ToString());
        phase = "ordinary control";
        Same(original, ReadNormal());
        var store = new SharedConfigStore(root);
        var ui = FirstLoad(store);
        phase = "container round trip";
        Same(original, ui);
        store.Save(ui);
        var saved = JObject.Parse(File.ReadAllText(Common));
        Check(JToken.DeepEquals(input[field]!["$type"], saved[field]!["$type"]));
        if(handling == TypeNameHandling.Arrays) Check(saved[field]!["$values"] is JArray);
        Same(original, ReadNormal());
    }

    private void SidePriority() {
        var s = Sample();
        WriteNormal(s, false);
        s.SyncPairs.RemoveAt(0);
        s.SyncPairs[0].HandsOk = false;
        WriteSide(Current(s));
        phase = "side overrides stale main";
        var store = new SharedConfigStore(root);
        Same(s, store.Load<Settings>());
        var side = store.ReadSync<CharacterSync>(Owner)!;
        side.Pairs.Clear();
        store.WriteSync(Owner, side);
        Check(NormalSide().Pairs.Count == 0 && ReadNormal().SyncPairs.Count == 3);
        phase = "reopen after side delete";
        var next = new SharedConfigStore(root);
        var ui = next.Load<Settings>();
        Check(ui.SyncKey == s.SyncKey && ui.SyncPairs.Count == 0);
        next.Save(ui);
        Check(ReadNormal().SyncPairs.Count == 0 && NormalSide().Pairs.Count == 0);
    }

    private void Migration(int revision, float amount, float expectedAmount) {
        phase = "one-time defaults 8 and 9";
        var original = Sample();
        original.PenisDefaults = revision;
        original.CumDroplets = original.CumSplats = false;
        original.CumAmount = amount;
        WriteNormal(original, true);
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Same(original, ui);
        new N.SaveFixture(original).Migrate();
        new SaveFixture(ui).Migrate();
        Same(original, ui);
        Check(ui.PenisDefaults == Math.Max(9, revision) && ui.CumDroplets == (revision < 8) &&
              ui.CumSplats == (revision < 8) && ui.CumAmount == expectedAmount);
        ui.CumDroplets = ui.CumSplats = false;
        ui.CumAmount = 1f;
        store.Save(ui);
        var reopened = new SharedConfigStore(root).Load<Settings>();
        new SaveFixture(reopened).Migrate();
        var ordinary = ReadNormal();
        new N.SaveFixture(ordinary).Migrate();
        Same(ui, reopened);
        Same(ui, ordinary);
    }

    private void Presets() {
        phase = "ordinary preset and spot 5";
        var sample = Sample();
        var normalPreset = new N.SaveFixture(sample).Preset();
        sample.DpsPresets = [new() { Name = "sample", Settings = normalPreset, Pairs = [new() { Giver = "A", Receiver = "B", Spot = 5 }] }];
        WriteNormal(sample, true);
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        Same(sample, ui);
        var fixture = new SaveFixture(ui);
        var saved = JObject.Parse(normalPreset);
        Check(JToken.DeepEquals(saved, JObject.Parse(fixture.Preset())));
        Check(Preset1356.All(saved.ContainsKey) && !Local1356.Concat(Extras).Any(saved.ContainsKey));
        Check((float?)saved["DpsSpeed"] == 3f && (float?)saved["CumAmount"] == 1.75f);
        var preset = ui.DpsPresets!.Single();
        var altered = (JObject)saved.DeepClone();
        altered["HolesFit"] = altered["PenisCollides"] = altered["PurpleTheme"] = false;
        altered["PenisBendMost"] = 90;
        ui.CumSplats = ui.HolesFit = ui.PenisCollides = true;
        ui.PenisBendMost = 25;
        ui.TitsMirror = false;
        ui.TitsMove = ui.TitsBob = ui.TitsDepth = ui.DpsSpeed = ui.CumAmount = 0;
        fixture.Apply(new() { Settings = altered.ToString(), Pairs = preset.Pairs });
        Check(fixture.dpsPose.Count == 1 && fixture.dpsPose[0] == (1, 2, 5));
        Check(ui is { CumSplats: false, TitsMirror: true, TitsMove: 1.25f, TitsBob: 2.5f, TitsDepth: -.025f,
                      DpsSpeed: 3f, CumAmount: 1.75f, HolesFit: true, PenisCollides: true, PenisBendMost: 25f, PurpleTheme: true });
        phase = "old preset missing new fields";
        fixture.Apply(new() { Settings = "{\"DpsSpeed\":2,\"CumAmount\":1,\"TitsMove\":\"invalid\"}" });
        Check(ui is { DpsSpeed: 2f, CumAmount: 1f, CumSplats: true, TitsMirror: false, TitsMove: .5f, TitsBob: .25f, TitsDepth: 0f });
        phase = "UI preset back to ordinary";
        ui.DpsSpeed = 4f;
        preset.Settings = fixture.Preset();
        store.Save(ui);
        var ordinary = ReadNormal();
        Same(ui, ordinary);
        var target = new N.Settings();
        var back = new N.SaveFixture(target);
        back.Apply(ordinary.DpsPresets!.Single());
        Check(back.dpsPose.Count == 1 && back.dpsPose[0] == (1, 2, 5));
        Check(target is { CumSplats: true, TitsMirror: false, TitsMove: .5f, TitsBob: .25f, TitsDepth: 0f,
                          DpsSpeed: 4f, CumAmount: 1f, PenisBendMost: 60f });
        Check(JToken.DeepEquals(JObject.Parse(back.Preset()), JObject.Parse(preset.Settings)));
    }

    private void CharacterAndPose() {
        var sample = Sample();
        WriteNormal(sample, true);
        var store = new SharedConfigStore(root);
        var ui = store.Load<Settings>();
        var fixture = new SaveFixture(ui);
        phase = "GPose temp fields and live permissions";
        fixture.Enter();
        ui.HeartScale += 1;
        ui.DpsSpeed += 1;
        ui.CumSplats = ui.HolesFit = ui.PenisCollides = true;
        ui.PenisBendMost = 45f;
        ui.TitsMirror = false;
        (ui.TitsMove, ui.TitsBob, ui.TitsDepth, ui.CumAmount) = (2f, 3f, .04f, 2f);
        ui.PenisSoftOut += 1;
        ui.PenisSoftUp -= 1;
        ui.PenisSwingSides += 5;
        ui.StatsOn = true;
        ui.CarryTurns = [-11f, 22f, 33f];
        ui.SyncPairs[0].HandsOk = false;
        ui.CorruptionArousal = ui.CorruptionExposure = true;
        store.Save(fixture.Saving());
        var normal = ReadNormal();
        Check(normal.HeartScale == sample.HeartScale && normal.DpsSpeed == sample.DpsSpeed);
        Check((normal.PenisSoftOut, normal.PenisSoftUp, normal.PenisSwingSides) ==
              (sample.PenisSoftOut, sample.PenisSoftUp, sample.PenisSwingSides));
        Check(normal.StatsOn && normal.CarryTurns.SequenceEqual(ui.CarryTurns));
        Check(normal is { CumSplats: false, TitsMirror: true, TitsMove: 1.25f, TitsBob: 2.5f, TitsDepth: -.025f,
                          CumAmount: 1.75f, HolesFit: true, PenisCollides: true, PenisBendMost: 45f });
        Check(ui is { CumSplats: true, TitsMirror: false, TitsMove: 2f, TitsBob: 3f, TitsDepth: .04f, CumAmount: 2f });
        Check(!normal.SyncPairs[0].HandsOk && !NormalSide().Pairs[0].HandsOk);
        Check(ui.HeartScale != normal.HeartScale && ui.DpsSpeed != normal.DpsSpeed);
        phase = "actual character switch";
        var id = ulong.Parse(Other);
        fixture.Switch(id, store.ReadSync<CharacterSync>(id));
        Check(ui.SyncKey == sample.CharacterSyncs[Other].Key && ui.SyncPairs.Single().CarryOk);
        ui.SyncPairs.Single().CarryOk = false;
        store.Save(fixture.Saving());
        fixture.Switch(Owner, store.ReadSync<CharacterSync>(Owner));
        store.Save(fixture.Saving());
        var next = new SharedConfigStore(root).Load<Settings>();
        Check(next.SyncKey == sample.SyncKey && next.SyncOwner == Owner && !next.SyncPairs[0].HandsOk);
        Check(!next.CharacterSyncs[Other].Pairs.Single().CarryOk && next.CorruptionArousal && next.CorruptionExposure && !next.CorruptionBreed);
        Same(next, ReadNormal());
    }

    private static int Main() {
        int total = 0, failed = 0;
        void Run(string name, TypeNameHandling mode, Action<Program> test, TypeNameAssemblyFormatHandling format = TypeNameAssemblyFormatHandling.Simple) {
            var path = Path.Combine(AppContext.BaseDirectory, (++total).ToString());
            Directory.CreateDirectory(path);
            var scenario = new Program(path, mode, format);
            try {
                test(scenario);
                Console.WriteLine($"PASS {name}");
            } catch(Exception e) {
                // Never expose serialized values, exception text, paths or stack traces.
                failed++;
                Console.WriteLine($"FAIL {name} / {scenario.phase} / {e.GetType().Name} {(e as Failure)?.Line}");
            }
        }
        Console.WriteLine($"Newtonsoft.Json {typeof(JsonConvert).Assembly.GetName().Version}");
        Run("None", TypeNameHandling.None, p => p.RoundTrip(false));
        Run("Auto simple + side", TypeNameHandling.Auto, p => p.RoundTrip(true));
        Run("Auto full", TypeNameHandling.Auto, p => p.RoundTrip(false), TypeNameAssemblyFormatHandling.Full);
        Run("Auto + typed pairs", TypeNameHandling.Auto, p => p.RoundTrip(false, true));
        Run("Side priority", TypeNameHandling.Auto, p => p.SidePriority());
        Run("Character switch and GPose", TypeNameHandling.Auto, p => p.CharacterAndPose());
        Console.WriteLine($"Core: {total - failed}/{total} passed");
        var core = total;
        var coreFailures = failed;
        foreach(var mode in new[] { TypeNameHandling.Objects, TypeNameHandling.Arrays, TypeNameHandling.All })
            Run(mode.ToString(), mode, p => p.RoundTrip(true));
        foreach(var field in new[] { "CharacterSyncs", "CodePins", "WindowZooms", nameof(Settings.LipsOffset) })
            Run(field + " $type", TypeNameHandling.Auto, p => p.Container(field, TypeNameHandling.Objects));
        foreach(var field in new[] { "SyncPairs", "AutoPairPrefs", "KeybindJobs", nameof(Settings.CarryTurns) })
            Run(field + " $values", TypeNameHandling.Auto, p => p.Container(field, TypeNameHandling.Arrays));
        Console.WriteLine($"Container metadata: {total - core - (failed - coreFailures)}/{total - core} passed");
        for(int mask = 0; mask < (1 << Extras.Length); mask++) {
            var flags = Enumerable.Range(0, Extras.Length).Select(i => (mask & (1 << i)) != 0).ToArray();
            Run($"UI flags {mask:D2}", TypeNameHandling.Auto, p => p.RoundTrip(true, combination: flags));
        }
        Run("1287 and 1297 defaults", TypeNameHandling.Auto, p => p.Defaults());
        Run("1287 ordinary missing 1297 settings", TypeNameHandling.Auto, p => p.MissingSettings(false, true));
        Run("1287 ordinary full assembly name", TypeNameHandling.Auto, p => p.MissingSettings(false, true), TypeNameAssemblyFormatHandling.Full);
        Run("1287 legacy UI missing 1297 settings", TypeNameHandling.Auto, p => p.MissingSettings(false, true, legacy: true));
        Run("1297 ordinary missing 1356 fields", TypeNameHandling.Auto,
            p => p.MissingSettings(false, true, missing: Added1356, version: 1297), TypeNameAssemblyFormatHandling.Full);
        Run("1298 legacy UI missing 1356 fields", TypeNameHandling.Auto,
            p => p.MissingSettings(false, true, legacy: true, missing: Added1356));
        foreach(var field in Added1297.Concat(Added1356).Concat(Added1519).Concat(Added1606Bool).Concat(Added1606Int).Concat(Added1716).Concat(Added1746).Concat(Added1824).Concat(Added1885).Concat(Added1933).Concat(Added0213).Concat(Added0225).Concat(Added0236).Append(nameof(Settings.CumAmount)))
            Run($"Missing {field} only", TypeNameHandling.Auto, p => p.MissingSettings(false, true, missing: [field]));
        foreach(var (revision, amount, expected) in new[] { (7, 1f, 2f), (7, .75f, .75f), (8, 1.0005f, 2f),
                                                           (8, 1.002f, 1.002f), (9, 1f, 1f), (10, 1f, 1f) })
            Run($"Defaults {revision} amount {amount}", TypeNameHandling.Auto, p => p.Migration(revision, amount, expected));
        foreach(var mode in new[] { TypeNameHandling.Auto, TypeNameHandling.All })
            Run($"1356 preset exchange {mode}", mode, p => p.Presets());
        Run("Old ordinary without both settings", TypeNameHandling.Auto, p => p.MissingSettings(null, null));
        Run("Old UI without both settings", TypeNameHandling.Auto, p => p.MissingSettings(null, null, legacy: true));
        Run("Missing CumOn only", TypeNameHandling.Auto, p => p.MissingSettings(null, true, missing: []));
        Run("Missing PenisPermaSoft only", TypeNameHandling.Auto, p => p.MissingSettings(false, null, missing: []));
        foreach(bool cumOn in new[] { false, true })
            foreach(bool permaSoft in new[] { false, true })
                Run($"1287 CumOn={cumOn}, PenisPermaSoft={permaSoft}", TypeNameHandling.Auto,
                    p => p.RoundTrip(false, cumOn: cumOn, permaSoft: permaSoft));
        Console.WriteLine($"Total: {total - failed}/{total} passed");
        return failed == 0 ? 0 : 1;
    }
}
