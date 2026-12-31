using System;

namespace GrabbySlappy;

/// <summary>What's typed about your body: hard or soft, cum and what else runs, how full your belly is.</summary>
internal sealed class BodyCommands(Settings config, PenisModes penisModes, Shafts shafts, Climaxes climaxes, ClimaxHearts hearts, ClimaxCapture climaxCapture, OpenHoles openHoles,
    Bellies bellies, Flood flood, Jets jets, KeptFluid keptFluid) {
    internal void CumNow() {
        // (the heart's Cum button)
        if(SelfActor() is null) Chat.Print("[Slappy & Grabby] 当前尚未进入游戏世界。");
        else if(climaxes.ClimaxOn) Chat.Print("[Slappy & Grabby] 已处于高潮状态。");
        else hearts.CumCommand();
    }

    internal void Gape(string arg) {
        var hole = arg.Contains("anus", StringComparison.OrdinalIgnoreCase) || arg.Contains("ass", StringComparison.OrdinalIgnoreCase) || arg.Contains("butt", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if(SelfLalafell) Chat.Print("[Slappy & Grabby] 当前无法执行此操作。");
        else { openHoles.GapeTest(hole); Chat.Print($"[Slappy & Grabby] 你的{(hole == 0 ? "pussy" : "anus")}已进入使用后的张开状态——约一分钟后合拢。"); }
    }

    internal void Belly() {
        if(SelfLalafell) Chat.Print("[Slappy & Grabby] 当前无法执行此操作。");
        else if(!config.BellyFills) Chat.Print("[Slappy & Grabby] “腹部鼓起”尚未开启（DPS 窗口 → 后庭）。");
        else {
            if(config.DynamicFilling) {
                for(var i = 0; i < 5 && flood.Levels.Amount(1) < 500; i++) flood.Levels.Add(1, 2);
            } else {
                bellies.BellyFillAdd(config); bellies.BellyFillAdd(config); bellies.BellyFillAdd(config);
                climaxes.SetHoleFilled(1, true);
            }
            Chat.Print("[Slappy & Grabby] 腹部已鼓满——输入 /slappy test pushout（或点击高潮按钮上的「排出」）即可排出。");
        }
    }

    internal void PushOut() {
        var started = config.DynamicFilling && flood.Levels.Amount(1) > 0 ? flood.PushOut(1, -1) : flood.FloodStart(1);
        if(!started) Chat.Print("[Slappy & Grabby] 当前无法排出——请确认已在「配置穴」中配置后庭位置。");
        else climaxes.SetHoleFilled(1, false);
    }

    internal void ClimaxTest() {
        if(!climaxes.StartReceiver()) Chat.Print("[Slappy & Grabby] 当前无法执行此操作。");
        else {
            climaxCapture.CaptureStart(ReceiverBuild + ReceiverPeak + ReceiverAfter + 1);
            climaxes.ShootAtPeak();
        }
    }

    internal void Clean(bool self) {
        if(self) keptFluid.AskCleanSelf();
        else keptFluid.AskCleanAll();
        Chat.Print(self ? "[Slappy & Grabby] 已清理你身上的痕迹，输入 /slappy clean 可清理周围全部痕迹。" : "[Slappy & Grabby] 已全部清理完毕。");
    }

    internal void Penis(string rest) {
        var value = rest.Trim().TrimEnd('%');
        if(!penisModes.MeHasPenis) Chat.Print("[Slappy & Grabby] 当前未检测到柱体模型。");
        else if(penisModes.PenisModeOf(SelfActor()!.Address) == PenisFlaccid) Chat.Print("[Slappy & Grabby] 当前是软态模型——该命令仅适用于硬态模型。");
        else if(!float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hard) || !float.IsFinite(hard))
            Chat.Print("[Slappy & Grabby] 用法：/slappy penis 0-100（0 最软，100 最硬）。");
        else { hard = Math.Clamp(hard, 0f, 100f); shafts.PenisSetHard(hard / 100f); Chat.Print($"[Slappy & Grabby] 柱体硬度已设为 {hard:0}%。"); }
    }

    internal void Firm(string arg) {
        if(!penisModes.MeHasPenis) Chat.Print("[Slappy & Grabby] 当前未检测到柱体模型。");
        else if(penisModes.PenisModeOf(SelfActor()!.Address) == PenisFlaccid) Chat.Print("[Slappy & Grabby] 当前是软态模型——该命令仅适用于硬态模型。");
        else if(arg.Equals("soft", StringComparison.OrdinalIgnoreCase)) { shafts.PenisGoSoft(); Chat.Print("[Slappy & Grabby] 已变软——触碰或输入 /slappy hard 可再次变硬。"); }
        else { shafts.PenisGoHard(); Chat.Print("[Slappy & Grabby] 已变硬。"); }
    }

    internal void Squirt(string arg) {
        jets.LoopJet(milk: false, arg.Contains("loop", StringComparison.OrdinalIgnoreCase));
        if(!jets.StartJet(0, milk: false)) Chat.Print("[Slappy & Grabby] 当前无法喷液——请先在「配置穴」中设置阴部位置并开启精液显示。");
    }

    internal void Milk(string arg) {
        jets.LoopJet(milk: true, arg.Contains("loop", StringComparison.OrdinalIgnoreCase));
        if(!jets.StartJet(0, milk: true)) Chat.Print("[Slappy & Grabby] 当前无法泌乳——请确认已开启精液显示。");
    }

    internal void FloodNow(string arg) {
        var hole = arg.Contains("anus", StringComparison.OrdinalIgnoreCase) || arg.Contains("ass", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if(!flood.FloodStart(hole, arg.Contains("extreme", StringComparison.OrdinalIgnoreCase))) Chat.Print($"[Slappy & Grabby] 当前无法涌出——请先在「配置穴」中配置{(hole == 0 ? "阴部" : "后庭")}位置。");
    }
}
