using System;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Verb = GrabbySlappy.CommandTable.Verb;

namespace GrabbySlappy;

/// <summary>What's typed after /slappy, and whom it goes to.</summary>
internal sealed class SlashCommands(SlashCommands.Windows windows, SlashCommands.Developing dev, ActorSettings actorSettings, BodyCommands bodyCommands, NamedCommands namedCommands,
    SwitchCommands switchCommands, DpsCommands dpsCommands, LeashCommands leashCommands, LeashYanks leashYanks, ClimaxHearts hearts, CumGroup cumGroup, Jets jets, InteractionStop interactionStop,
    StatusNotes statusNotes, CharacterStatus characterStatus, QuickBar quickBar, Phone phone, PhoneSnap phoneSnap, Signs signs, Undressing undressing, UndressControls undressControls,
    OwnToys ownToys, Fight fight, Tumbling tumbling, Throwing throwing, Tipsiness tipsiness, HoldHandsKey holdHandsKey, Carrying carrying, TailDrag tailDrag, KissControls kissControls,
    LineUps lineUps, Hugging hugging, GrabTits grabTits, GameHub games) {
    /// <summary>The windows they open.</summary>
    internal sealed record Windows(SettingsWindow Main, Window Options, Window Intro, Window Dangle, Window Faces, Window Signs, Window Props, Window Games, QuickBarWindow QuickBar, Window Dps,
        GposeWindow Gpose, RemoteToyWindow RemoteToy);
    /// <summary>What's looked at and tried while something's made.</summary>
    internal sealed record Developing(DevKey Key, Window Window, Window Tuning, Window PerfWindow, Window FaceCapture, Window Timeline, Window Dps, Window HandDemo, Perf Perf, PropBench Props,
        Shots Shots, PropModels PropModels, FloorDebug Floor, BodyView Body, FaceRecorder FaceRecorder, EmoteRecorder EmoteRecorder, ClimaxCapture Capture, Action<string> Step, Action<string> RecordPose);

    // every name it answers to (all open the settings)
    internal static readonly string[] CommandNames = { "/slappy", "/grabby", "/slappygrabby", "/slappyandgrabby", "/slappy&grabby" };

    private Action? unlisten;

    internal void Listen(Action<string, CommandInfo>? register = null, Action? removeOwned = null) {
        unlisten = removeOwned;
        foreach(var name in CommandNames) {
            var info = new CommandInfo((_, args) => OnCommand(args)) {
                HelpMessage = "打开 Slappy & Grabby 设置。/slappy on | off：开关插件。/slappy stop（或 letgo）：松开一切。/slappy games：小游戏。/slappy props：RP 道具。/slappy status：名牌状态。/slappy clean（或 clean me）：清理精液。/slappy climax：心形按钮。/slappy cum：立即高潮。/slappy soft | hard | penis 0-100：柱体软硬。/slappy flood [extreme] [pussy | anus]：排出。/slappy unleash：脱离牵引绳。/slappy move：拖动状态提示。",
                ShowInHelp = name == CommandNames[0],
            };
            if(register != null) register(name, info);
            else Commands.AddHandler(name, info);
        }
    }

    internal void Unlisten() {
        if(unlisten != null) { unlisten(); return; }
        foreach(var name in CommandNames) Commands.RemoveHandler(name);
    }

    private static void ToggleWin(Window w) { if(w is PanelWindow p) p.TogglePanel(); else w.Toggle(); }
    private static void ShowWin(Window w) { if(w is PanelWindow p) p.ShowPanel(); else w.IsOpen = true; }

    private void OnCommand(string args) {
        var arg = args.Trim();
        Log.Act("command", $"/slappy {new OurText(CommandWords.Known(arg))}");
        foreach(var (call, who, rest) in CommandTable.Matches(arg)) {
            if(who == CommandTable.Gate.Dev && !dev.Key.IsDev()) return;
            if(who == CommandTable.Gate.Tuning && !dev.Key.TuningAllowed()) return;
            switch(call) {
                case Verb.Tuning: ToggleWin(dev.Tuning); return;
                case Verb.Caffeine: if(tipsiness.Command(rest) is { } feels) Chat.Print($"[Slappy & Grabby] {feels}"); return;
                case Verb.Loose: dev.Props.LooseCommand(rest); return;
                case Verb.CumActors: dev.Shots.SayActors(dev.PropModels); return;
                case Verb.Perf: if(rest.Length == 0) ToggleWin(dev.PerfWindow); else dev.Perf.PerfCommand(rest); return;
                case Verb.Debug: switchCommands.Debug(); return;
                case Verb.Mark: SwitchCommands.Mark(); return;
                case Verb.Enable: switchCommands.Enabled(arg); return;
                case Verb.Heart: hearts.HeartToggle(); return;
                case Verb.Climax: hearts.ClimaxCommand(); return;
                case Verb.Aim: hearts.CumAimCommand(); return;
                case Verb.Group: cumGroup.Toggle(); return;
                case Verb.ClearGroup: cumGroup.Clear(); return;
                case Verb.Cum: bodyCommands.CumNow(); return;
                case Verb.Floor: dev.Floor.Toggle(); return;
                case Verb.Body: dev.Body.Toggle(); return;
                case Verb.TestGpose: windows.Gpose.GposeSettingsDebug(actorSettings); return;
                case Verb.Gape: bodyCommands.Gape(arg); return;
                case Verb.Belly: bodyCommands.Belly(); return;
                case Verb.PushOut: bodyCommands.PushOut(); return;
                case Verb.ClimaxTest: bodyCommands.ClimaxTest(); return;
                case Verb.Clean: bodyCommands.Clean(false); return;
                case Verb.Penis: bodyCommands.Penis(rest); return;
                case Verb.Firm: bodyCommands.Firm(arg); return;
                case Verb.CleanMe: bodyCommands.Clean(true); return;
                case Verb.Squirt: bodyCommands.Squirt(arg); return;
                case Verb.Milk: bodyCommands.Milk(arg); return;
                case Verb.FluidsStop: jets.FluidStop(); return;
                case Verb.Flood: bodyCommands.FloodNow(arg); return;
                case Verb.Dev: ToggleWin(dev.Window); return;
                case Verb.Key: switchCommands.Key(rest); return;
                case Verb.Stop: interactionStop.Command(arg); return;
                case Verb.Move: statusNotes.ToggleMove(); return;
                case Verb.Dangle: ToggleWin(windows.Dangle); return;
                case Verb.Faces: ToggleWin(windows.Faces); return;
                case Verb.Signs: ToggleWin(windows.Signs); return;
                case Verb.Status: ToggleWin(characterStatus.Window); return;
                case Verb.StatusName: characterStatus.ByName(rest); return;
                case Verb.Props: ToggleWin(windows.Props); return;
                case Verb.Games: ToggleWin(windows.Games); return;
                case Verb.Bar: quickBar.Toggle(); return;
                case Verb.BarSettings: windows.QuickBar.OpenFor(-1); return;
                case Verb.Photo: if(phone.IsOut) phoneSnap.Take(); else Say("[Slappy & Grabby] 请先输入 /slappy phone 拿出手机。"); return;
                case Verb.SignsOff: signs.LowerSign(); return;
                case Verb.FaceRecord: dev.FaceRecorder.Toggle(); return;
                case Verb.FaceCapture: ToggleWin(dev.FaceCapture); return;
                case Verb.Face: namedCommands.Face(rest); return;
                case Verb.PoseRecord: dev.RecordPose(rest); return;
                case Verb.Step: dev.Step(rest); return;
                case Verb.Sign: namedCommands.Sign(rest); return;
                case Verb.EmoteRecord: dev.EmoteRecorder.Toggle(); return;
                case Verb.Emote: namedCommands.Sign(rest); return;
                case Verb.Timeline: ToggleWin(dev.Timeline); return;
                case Verb.DpsDev: ToggleWin(dev.Dps); return;
                case Verb.Capture: dev.Capture.CaptureCommand(); return;
                case Verb.Skeletons: SkeletonFinder.Command(); return;
                case Verb.HandDemo: ToggleWin(dev.HandDemo); return;
                case Verb.Redress: undressing.RedressCommand(); return;
                case Verb.DressTarget: undressControls.RedressTargetCommand(); return;
                case Verb.Toys: if(ownToys.ToysCommand(rest)) return; continue;
                case Verb.Remote: windows.RemoteToy.RemoteToyCommand(rest); return;
                case Verb.Dps: if(dpsCommands.DpsCommandText(rest)) return; continue;
                case Verb.Fight: fight.FightCommand(rest); return;
                case Verb.Drop: tumbling.RpDropAll(); return;
                case Verb.Count: dev.Props.RpCountCommand(); return;
                case Verb.PropTest: dev.Props.RpPropTest(rest); return;
                case Verb.Throw: throwing.RpThrowNow(rest); return;
                case Verb.Gpose: ShowWin(windows.Dps); windows.Gpose.OpenGposeDrawer(); return;
                case Verb.Hold: holdHandsKey.Command(); return;
                case Verb.Yank: leashCommands.YankCommand(leashYanks); return;
                case Verb.Unleash: leashCommands.UnleashCommand(); return;
                case Verb.Leash: leashCommands.LeashCommand(rest.Length == 0 ? null : rest); return;
                case Verb.Phone: phone.Toggle(); return;
                case Verb.ChangePose: if(!games.Around.SitsOtherwise()) leashCommands.ChangePose(); return;
                case Verb.Carry: carrying.CarryCommand(); return;
                case Verb.Tail: tailDrag.Command(); return;
                case Verb.Kiss: kissControls.Start(); return;
                case Verb.Sync: lineUps.SyncAll(); return;
                case Verb.KissTarget: kissControls.Timed(); return;
                case Verb.Hug: hugging.Start(); return;
                case Verb.GrabTits: grabTits.ToggleGrabTits(); return;
                case Verb.Balloon: leashCommands.BalloonCommand(); return;
                case Verb.Carries: carrying.CarriesCommand(); return;
                case Verb.Leashes: leashCommands.LeashesCommand(); return;
                case Verb.Settings: ShowWin(windows.Options); return;
                case Verb.Intro: ShowWin(windows.Intro); return;
                case Verb.Window: windows.Main.ToggleMain(); return;
            }
        }
        Chat.Print("[Slappy & Grabby] 常用命令：/slappy 主界面；/slappy settings 打开设置；/slappy games 小游戏（赛车/台球/扑克/象棋等）；/slappy props RP 道具；/slappy bar 快捷栏；/slappy status [名称|off] 名牌状态；/slappy throw [target] / drop 投掷或丢下道具；/slappy caffeine [毫克|off] 咖啡因；/slappy face [名称] 待机表情；/slappy signs [off] / sign <名称> 手势；/slappy leash [材质] 牵引绳；/slappy leashes 牵引列表；/slappy phone 手机；/slappy photo 拍照；/slappy cpose 切换坐姿/牵引/牵手/抱姿；/slappy carry / carries 抱起；/slappy tail 牵尾拖动；/slappy kiss [target] 亲吻；/slappy hug 拥抱；/slappy balloon 气球；/slappy hold 牵手；/slappy yank 猛拉牵引绳；/slappy unleash 脱离牵引绳；/slappy move 拖动状态提示；/slappy dangle 布娃娃；/slappy gpose 集体动作；/slappy dps / top / bot / animsync DPS 互动；/slappy remote [stop] 玩具遥控；/slappy fight [leave] 打斗；/slappy redress / dress target 穿回衣物；/slappy toys on|off|stop 开关或急停设备；/slappy on|off|toggle 插件开关；/slappy stop 松开一切；/slappy intro 首次引导；/slappy debug 调试日志；/slappy mark 标记支持日志（在设置 > 诊断信息中保存）。");
    }
}
