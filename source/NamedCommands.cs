using System;

namespace GrabbySlappy;

/// <summary>A face or a sign by its name, or how it begins: /slappy face [name], /slappy sign | emote | pose [name].</summary>
internal sealed class NamedCommands(WornFace worn, PhoneFaces phoneFaces, SignSelection selection, Signs signs, PairEmotes pairEmotes, Phone phone, Action save) {
    internal void Face(string name) {
        var key = CommandWords.NameKey(name);
        if(key is "none" or "off" or "clear" or "无") { worn.Wear(0); save(); Say("[Slappy & Grabby] 待机表情：无。"); return; }
        var found = 0;
        foreach(var (id, look) in IdleLooks.Value) {
            var own = CommandWords.NameKey(look.Style.Name);
            if(own == key) { found = id; break; }
            if(found == 0 && own.StartsWith(key, StringComparison.Ordinal) && key.Length >= 3) found = id;
        }
        if(found == 0) { Say($"[Slappy & Grabby] 没有名为「{name}」的表情。输入 /slappy faces 查看全部表情。"); return; }
        worn.Wear(found);
        if(phone.IsOut) phoneFaces.ShowYours();
        save();
        Say($"[Slappy & Grabby] 待机表情：{IdleLooks.Value[found].Style.Name}。");
    }

    internal void Sign(string name) {
        var key = CommandWords.NameKey(name);
        if(key is "none" or "off" or "clear" or "stop") { if(phone.IsOut) phoneFaces.Pick(Gesture.None); else signs.LowerSign(); return; }
        var actor = SelfActor()?.Address ?? 0;
        var found = Gesture.None;
        for(var i = 1; i < GestureNames.Length; i++) {
            var kind = (Gesture)i;
            if(GestureNames[i].Length == 0 || !selection.SignKnown(kind) || !SignAllowed(actor, kind)) continue;
            var own = CommandWords.NameKey(GestureNames[i]);
            if(own == key) { found = kind; break; }
            if(found == Gesture.None && own.StartsWith(key, StringComparison.Ordinal) && key.Length >= 3) found = kind;
        }
        if(found == Gesture.None) { Say($"[Slappy & Grabby] 没有名为「{name}」的手势。输入 /slappy signs 查看全部手势。"); return; }
        if(phone.IsOut) {
            // (the phone's out: its free hand's - the two-handed ones wait till it's away)
            if(!PhoneGesture(found)) { Say($"[Slappy & Grabby] 「{GestureNames[(int)found]}」需要双手，请先收起手机。"); return; }
            phoneFaces.Pick(found);
        } else {
            pairEmotes.Stop();
            selection.PickSign(found);
        }
        Say($"[Slappy & Grabby] 手势：{GestureNames[(int)found]}。");
    }
}
