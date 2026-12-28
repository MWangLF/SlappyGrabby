using System;

namespace GrabbySlappy;

/// <summary>What's typed to turn the plugin, its log and the dev's tools on and off.</summary>
internal sealed class SwitchCommands(Settings config, DevKey devKey, Action save) {
    internal void Debug() {
        // (anyone: logging on / off - for a bug we can't see ourselves)
        config.DebugLog = !config.DebugLog;
        LoggingOn = config.DebugLog;
        save();
        Chat.Print($"[Slappy & Grabby] 调试日志{(config.DebugLog ? "已开启（再次输入 /slappy debug 可关闭）。" : "已关闭。")} ");
    }

    internal static void Mark() {
        Chat.Print(SupportLog.Now is { } log ? $"[Slappy & Grabby] mark {log.Mark()} is in the support log." : "[Slappy & Grabby] there's no support log right now.");
    }

    internal void Enabled(string arg) {
        // (the whole plugin on or off - as the switch in its window)
        var on = arg.Equals("toggle", StringComparison.OrdinalIgnoreCase) ? !config.Enabled : arg.Equals("on", StringComparison.OrdinalIgnoreCase);
        if(config.Enabled != on) { config.Enabled = on; save(); }
        Chat.Print($"[Slappy & Grabby] {(on ? "已开启。" : "已关闭，输入 /slappy on 可重新开启。")} ");
    }

    internal void Key(string key) {
        config.DevKey = key;
        save();
        if(devKey.IsDev()) Chat.Print("[Slappy & Grabby] 开发者工具已开启（/slappy dev）。");
    }
}
