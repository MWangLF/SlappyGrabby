using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private volatile SignChoice phoneSign = new();
    private bool phoneVanilla;

    private static bool PhoneGesture(Gesture kind) =>
        (int)kind > 0 && (int)kind < GestureNames.Length && GestureNames[(int)kind].Length != 0 && !PairedSign(kind);

    private SignChoice PhoneSignChoice() {
        var choice = phoneSign;
        var free = config.PhoneRightHand ? 1 : 2;
        return choice.Sides == free ? choice : choice with { Sides = free };
    }

    private void UnlinkPhoneFace() {
        if(phoneSign.Kind != Gesture.None && phoneSign.Face) phoneSign = phoneSign with { Face = false };
    }

    // (the face worn as the phone came out - none too: back on as it's put away)
    private (IdleFacePreset Face, IdleFacePreset? BeforeFavorite, IdleFacePreset? Favorite)? faceBeforePhone;

    private void KeepFaceForPhone() {
        faceBeforePhone = (CaptureFace(string.Empty), beforeFavorite, wornFavorite);
        favoriteOnPhone = false;
    }

    private void RestoreFaceAfterPhone() {
        if(faceBeforePhone is not { } kept) return;
        faceBeforePhone = null;
        var was = kept.Face;
        if(favoriteOnPhone) ApplyFace(was);   // (a saved face worn for the shot: its blend and tongue off with it)
        else {
            if(config.IdleFace == was.Face && config.IdleFaceMouth == was.Mouth && config.IdleFaceCombine == was.Combine) return;
            config.IdleFace = was.Face; config.IdleFaceMouth = was.Mouth;
            config.IdleFaceCombine = was.Combine; config.IdleFaceTongue = was.Tongue;
        }
        favoriteOnPhone = false;
        beforeFavorite = kept.BeforeFavorite;
        wornFavorite = kept.Favorite;
        if(IdleLookFor(config.IdleFace) == null && !(config.IdleFaceCombine && IdleLookFor(config.IdleFaceMouth) != null)) droolPick = null;
        Save();
    }

    private void PickPhoneSign(SignChoice choice, Gesture kind) {
        EndSignDrag();
        mySign = 0;
        phoneSign = choice with { Kind = kind };
        if(kind != Gesture.None && choice.Face) { StopFace(); phoneVanilla = false; }
    }

    /// <summary>The next / last hand sign there is for you (after the last: none, then round again).</summary>
    private void CyclePhoneSign(SignChoice choice, int step) {
        var actor = SelfActor()?.Address ?? 0;
        var kinds = new System.Collections.Generic.List<Gesture> { Gesture.None };
        for(int i = 1; i < GestureNames.Length; ++i)
            if(PhoneGesture((Gesture)i) && SignShown((Gesture)i) && SignAllowed(actor, (Gesture)i)) kinds.Add((Gesture)i);
        var at = kinds.IndexOf(choice.Kind);
        PickPhoneSign(choice, kinds[((at < 0 ? 0 : at) + step + kinds.Count) % kinds.Count]);
    }

    /// <summary>An expression put on (0: none) - the tongue out with one that's the tongue out, back in after it.</summary>
    private void WearIdleFace(int id) {
        LeaveFavorite();
        var tongueWas = TongueStyleOn(config);
        config.IdleFace = id;
        var tongueNow = TongueStyleOn(config);
        if(tongueNow && !tongueWas) config.IdleFaceTongue = true;
        else if(tongueWas && !tongueNow) config.IdleFaceTongue = false;
        if(IdleLookFor(config.IdleFace) == null && !(config.IdleFaceCombine && IdleLookFor(config.IdleFaceMouth) != null)) droolPick = null;
    }

    // ---- by name: /slappy face <name>, /slappy sign | emote | pose <name>

    private static string NameKey(string name) {
        var key = new System.Text.StringBuilder(name.Length);
        foreach(var c in name) if(char.IsLetterOrDigit(c)) key.Append(char.ToLowerInvariant(c));
        return key.ToString();
    }

    private void FaceByName(string name) {
        var key = NameKey(name);
        if(key is "none" or "off" or "clear" or "无") { WearIdleFace(0); Save(); Say("[Slappy & Grabby] 待机表情：无。"); return; }
        var found = 0;
        foreach(var (id, look) in IdleLooks.Value) {
            var own = NameKey(look.Style.Name);
            if(own == key) { found = id; break; }
            if(found == 0 && own.StartsWith(key, StringComparison.Ordinal) && key.Length >= 2) found = id;
        }
        if(found == 0) { Say($"[Slappy & Grabby] 未找到名为“{name}”的表情——输入 /slappy faces 查看列表。"); return; }
        WearIdleFace(found);
        if(phoneUp) { UnlinkPhoneFace(); StopFace(); phoneVanilla = false; }
        Save();
        Say($"[Slappy & Grabby] 待机表情：{IdleLooks.Value[found].Style.Name}。");
    }

    private void SignByName(string name) {
        var key = NameKey(name);
        if(key is "none" or "off" or "clear" or "stop" or "无") { if(phoneUp) PickPhoneSign(PhoneSignChoice(), Gesture.None); else LowerSign(); return; }
        var actor = SelfActor()?.Address ?? 0;
        var found = Gesture.None;
        for(var i = 1; i < GestureNames.Length; i++) {
            var kind = (Gesture)i;
            if(GestureNames[i].Length == 0 || !SignShown(kind) || !SignAllowed(actor, kind)) continue;
            var own = NameKey(GestureNames[i]);
            if(own == key) { found = kind; break; }
            if(found == Gesture.None && own.StartsWith(key, StringComparison.Ordinal) && key.Length >= 2) found = kind;
        }
        if(found == Gesture.None) { Say($"[Slappy & Grabby] 未找到名为“{name}”的手势——输入 /slappy signs 查看列表。"); return; }
        if(phoneUp) {
            // (the phone's out: its free hand's - the two-handed ones wait till it's away)
            if(!PhoneGesture(found)) { Say($"[Slappy & Grabby] 「{GestureNames[(int)found]}」需要双手——请先收起手机。"); return; }
            PickPhoneSign(PhoneSignChoice(), found);
        } else {
            duoState = null;
            characterSign = characterSign with { Kind = found, Height = 0, Width = 0, Reach = 0, Tilt = 0 };
        }
        Say($"[Slappy & Grabby] 手势：{GestureNames[(int)found]}。");
    }

    /// <summary>The next / last face, in the list's order (after the last: none, then round again).</summary>
    private void CyclePhoneFace(int step) {
        var picks = FacePicks();
        var at = picks.IndexOf(MyFacePick());
        WearPhoneFace(picks[((at < 0 ? 0 : at) + step + picks.Count) % picks.Count]);
    }

    private void DrawPhonePoses(float height, float unit) {
        var choice = PhoneSignChoice();
        if(choice.Sides != phoneSign.Sides) phoneSign = choice;
        var active = choice.Kind != Gesture.None;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var boxes = MathF.Floor((ImGui.GetContentRegionAvail().X - 4 * height - gap) / 2);   // (the two lists', each with its arrows: half the room there is)
        if(PickArrow(true, "signBack", height)) { CyclePhoneSign(choice, -1); choice = PhoneSignChoice(); }
        if(ImGui.IsItemHovered()) PluginTip.Text("上一个手势");
        ImGui.SameLine(0, 0);
        PushPickStyle();
        if(BeginPick("##phoneSign", active ? SignIcon(choice.Kind) : FontAwesomeIcon.HandPeace, active ? GestureNames[(int)choice.Kind] : "手势",
            boxes, active)) {
            var was = choice;
            var moved = active && (config.SignEdits.ContainsKey(SignEditKey(choice.Kind, 0, true)) || config.SignEdits.ContainsKey(SignEditKey(choice.Kind, 1, true)));
            if(SignOptions(ref choice, moved)) ResetSignEdit(choice.Kind, phone: true);
            if(choice != was) {
                phoneSign = choice;
                if(choice.Face && !was.Face) { StopFace(); phoneVanilla = false; }
            }
            var actor = SelfActor()?.Address ?? 0;
            if(PickSignList(choice.Kind, kind => PhoneGesture(kind) && SignShown(kind) && SignAllowed(actor, kind)) is { } picked) {
                PickPhoneSign(choice, picked);
                choice = PhoneSignChoice();
            }
            ImGui.EndCombo();
        } else if(ImGui.IsItemHovered()) PluginTip.Text("手势");
        PopPickStyle();
        ImGui.SameLine(0, 0);
        if(PickArrow(false, "signNext", height)) CyclePhoneSign(choice, 1);
        if(ImGui.IsItemHovered()) PluginTip.Text("下一个手势");
        ImGui.SameLine();
        if(PickArrow(true, "faceBack", height)) CyclePhoneFace(-1);
        if(ImGui.IsItemHovered()) PluginTip.Text("上一个表情");
        ImGui.SameLine(0, 0);
        var face = MyFacePick();
        var faceName = face.Saved?.Name ?? IdleLookFor(face.Id)?.Style.Name;
        if(droolPick is { OnPhone: true }) droolPickShown = renderFrame;   // (being picked: the list's shut meanwhile)
        PushPickStyle();
        if(BeginPick("##phoneFaces", face.Saved is { } saved ? FavoriteIcon(saved) : IdleLookFor(face.Id)?.Icon ?? FontAwesomeIcon.Smile,
            faceName ?? "表情", boxes, faceName != null)) {
            if(PhoneButton("组合与收藏...", new Vector2(PickWide, height))) { idleFaceWindow.ShowPanel(); ImGui.CloseCurrentPopup(); }
            if(PickFaceList(face, "无表情") is { } worn) WearPhoneFace(worn);
            MyFaceTuning();
            ImGui.EndCombo();
        } else {
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) idleFaceWindow.TogglePanel();
            if(ImGui.IsItemHovered()) PluginTip.Show("表情", null, ("选择表情", "左键"), ("打开表情窗口", "右键"));
        }
        PopPickStyle();
        ImGui.SameLine(0, 0);
        if(PickArrow(false, "faceNext", height)) CyclePhoneFace(1);
        if(ImGui.IsItemHovered()) PluginTip.Text("下一个表情");
    }

    private bool DrawPhoneFaceChoice() {
        if(ImGui.RadioButton("插件表情", !phoneVanilla)) {
            phoneVanilla = false;
            StopFace();
        }
        ImGui.SameLine();
        if(ImGui.RadioButton("游戏原生", phoneVanilla)) phoneVanilla = true;
        UiTheme.PanelRule();
        if(!phoneVanilla) return false;
        var faces = Faces();
        if(UiTheme.SoftButton("phone_face_clear", "清除")) StopFace();
        ImGui.SameLine();
        ImGui.BeginDisabled(myFace == 0);
        if(UiTheme.SoftButton("phone_face_replay", "重播")) myFacePlays++;
        ImGui.EndDisabled();
        if(ImGui.BeginChild("##phoneVanilla", ImGui.GetContentRegionAvail())) {
            for(int i = 0; i < faces.Count; ++i) {
                var (id, name) = faces[i];
                if(!ImGui.Selectable($"{name}##vanilla{id}", id == myFace)) continue;
                faceAt = i;
                UnlinkPhoneFace();
                myFace = id;
                myFacePlays++;
            }
        }
        ImGui.EndChild();
        return true;
    }
}
