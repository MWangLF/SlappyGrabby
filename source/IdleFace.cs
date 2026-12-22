using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// Idle face (main window: Character > Face). A DPS's own face takes over
// while one's going on. The idle expression returns after the fade.
// Pairs near you see it on you; theirs show on them. Lalafell too - it's a face, not a DPS (drool too: a silly face).
public sealed partial class Plugin {
    internal Window idleFaceWindow = null!;
    private const float MinIdleStrength = .05f, MaxIdleStrength = 5f;
    private static float ClampIdleStrength(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinIdleStrength, MaxIdleStrength) : .8f;

    /// <summary>The idle face this actor wears now, if any: yours, or a pair's as they sent it.</summary>
    private static float MouthStrength(float value) => float.IsFinite(value) ? Math.Clamp(value,0f,MaxIdleStrength) : .8f;

    private (int Style, float Strength, bool Tongue, bool Drool, float Mouth, float Cheeks, int MouthStyle, SignExpression Sign)? IdleFaceFor(nint actor) {
        if(!config.Enabled || actor == 0) return null;
        (int Style, float Strength, bool Tongue, bool Drool, float Mouth, float Cheeks, int MouthStyle) face;
        if(SelfActor() is { } me && me.Address == actor) {
            if(phoneUp && myFace != 0) return null;
            if(FaceCapturing) return null;   // (the game's own face being written down: FaceCapture.cs)
            var c = mainConfig;
            face = (c.IdleFace, c.IdleFaceStrength, c.IdleFaceTongue, c.IdleFaceDrool,
                c.IdleFaceLinked ? ClampIdleStrength(c.IdleFaceStrength) : MouthStrength(c.IdleMouthStrength),
                c.IdleFaceLinked ? ClampIdleStrength(c.IdleFaceStrength) : MouthStrength(c.IdleCheekStrength),
                CombinedMouth(c));
        } else if(RemoteFor(actor) is { } remote) {
            if(remote.PhoneUp && remote.Face != 0) return null;
            face = remote.IdleFace ?? default;
        } else if(IsActor(actor)) {
            face = (0, 0, false, false, 0, 0, -1);
        } else return null;
        if(MatchingLook(actor) is var match && match > 0) return (match, 1f, false, false, 1f, 1f, -1, default);
        var sign = SignFaceFor(actor);
        if(IdleLookFor(face.Style) == null && face.MouthStyle <= 0)
            return sign.Weight > 0 ? (0, 1f, false, false, 1f, 1f, -1, sign) : null;
        return (face.Style, ClampIdleStrength(face.Strength), face.Tongue, face.Drool, face.Mouth, face.Cheeks, face.MouthStyle, sign);
    }

    /// <summary>Combined: the mouth's own expression - -1 not combined (the eyes' one all over, or both the same one),
    /// 0 combined with no mouth (left as it is), else the mouth's expression.</summary>
    private static int CombinedMouth(Settings c) {
        if(!c.IdleFaceCombine) return -1;
        var mouth = IdleLookFor(c.IdleFaceMouth) != null ? c.IdleFaceMouth : 0;
        return mouth > 0 && mouth == c.IdleFace ? -1 : mouth;
    }

    /// <summary>(Each frame, before the faces are worn) a face for everyone with an idle face who hasn't one going.</summary>
    private void IdleFaceMoods(double now) {
        if(!config.Enabled) return;
        if(SelfActor() is { } me) Want(me.Address);
        if(duoState?.Preview is { } preview && PreviewActorReady(preview.Actor)) Want(preview.Actor.Address);
        foreach(var remote in remotes.Values) Want(remote.Owner);

        void Want(nint actor) {
            if(actor == 0 || faceMoods.ContainsKey(actor) || faceMoods.Count > 32) return;
            if(!ObjectAlive(actor) || IdleFaceFor(actor) == null) return;
            faceMoods[actor] = new FaceMood { Arousal = 0.15f, NextIdle = now + 6, NextBlink = now + 1 };
        }
    }

    // ---------------------------------------------------------------- sync

    private string IdleFaceState() {
        if(phoneUp && myFace != 0) return string.Empty;
        var s = mainConfig;
        var combined = CombinedMouth(s);
        var eyes = IdleLookFor(s.IdleFace) != null ? s.IdleFace : 0;
        if(!s.Enabled || (eyes == 0 && combined <= 0)) return string.Empty;
        // Keep the original payload for linked expressions. Older clients ignore the optional values after the fifth:
        // the mouth's and the cheeks' strengths (unlinked or combined), then the mouth's own expression (combined: 0 -
        // none). Eyes 0 (only a mouth): older ones show nothing
        var mouth = s.IdleFaceLinked && combined < 0 ? "" : FormattableString.Invariant(
            $",{(s.IdleFaceLinked ? ClampIdleStrength(s.IdleFaceStrength) : MouthStrength(s.IdleMouthStrength)):0.##},{(s.IdleFaceLinked ? ClampIdleStrength(s.IdleFaceStrength) : MouthStrength(s.IdleCheekStrength)):0.##}");
        if(combined >= 0) mouth += FormattableString.Invariant($",{combined}");
        var state = FormattableString.Invariant($",\"idf\":[{eyes},{ClampIdleStrength(s.IdleFaceStrength):0.##},{(s.IdleFaceTongue ? 1 : 0)},{(s.IdleFaceDrool ? 1 : 0)},{Math.Clamp(s.IdleFaceTongueLift, -TongueLiftMost, TongueLiftMost):0.#}{mouth}]");
        // (gives way to an animation's own expression: its own key - not said, older ones': worn over it, as ever)
        if(!s.IdleFaceInEmotes && !phoneUp) state += ",\"idfe\":0";
        // (the tongue swung left / right: its own key - older ones leave it)
        if(MathF.Abs(s.IdleFaceTongueSide) >= 0.5f) state += FormattableString.Invariant($",\"idts\":{Math.Clamp(s.IdleFaceTongueSide, -TongueLiftMost, TongueLiftMost):0.#}");
        // (the drool's spots: the same ones the DPS face uses - sent here only when that doesn't send them already)
        if(s.IdleFaceDrool && !(s.DpsOn && s.FacesOn && s.FaceDrool))
            state += DroolRestState("fmlp", s.FaceLipRest) + DroolRestState("fmtp", s.FaceTongueRest);
        return state;
    }

    private static void ReceiveIdleFace(RemotePlayer remote, JsonElement d) {
        remote.IdleFace = null;
        remote.IdleTongueLift = 0;
        remote.IdleFaceInEmotes = !(d.TryGetProperty("idfe", out var through) && through.NumInt32(out var over) && over == 0);
        remote.IdleTongueSide = d.TryGetProperty("idts", out var ts) && ts.ValueKind == JsonValueKind.Number && ts.TryGetSingle(out var swung) && float.IsFinite(swung)
            ? Math.Clamp(swung, -TongueLiftMost, TongueLiftMost) : 0f;
        if(!d.TryGetProperty("idf", out var a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() < 2) return;
        if(!a[0].NumInt32(out var id) || !a[1].NumSingle(out var strength) || !float.IsFinite(strength)) return;
        // (combined: the mouth's own expression - 0 none; -1 not combined)
        var mouthStyle = a.GetArrayLength() > 7 && a[7].NumInt32(out var other) ? (IdleLookFor(other) != null ? other : 0) : -1;
        if(mouthStyle > 0 && mouthStyle == id) mouthStyle = -1;
        if(IdleLookFor(id) == null && mouthStyle <= 0) return;
        var tongue = a.GetArrayLength() > 2 && a[2].NumInt32(out var t) && t == 1;
        var drool = a.GetArrayLength() > 3 && a[3].NumInt32(out var dr) && dr == 1;
        var mouth = a.GetArrayLength() > 5 && a[5].NumSingle(out var blend) && float.IsFinite(blend)
            ? MouthStrength(blend) : ClampIdleStrength(strength);
        // (the cheeks: their own - else with the upper face, as before they had one)
        var cheeks = a.GetArrayLength() > 6 && a[6].NumSingle(out var puff) && float.IsFinite(puff)
            ? MouthStrength(puff) : ClampIdleStrength(strength);
        remote.IdleFace = (id, ClampIdleStrength(strength), tongue, drool, mouth, cheeks, mouthStyle);
        if(a.GetArrayLength() > 4 && a[4].NumSingle(out var tipped) && float.IsFinite(tipped)) remote.IdleTongueLift = Math.Clamp(tipped, -TongueLiftMost, TongueLiftMost);
        // (the drool's spots, when only the idle face sent them)
        if(drool && remote.FaceLipRest == default && remote.FaceTongueRest == default) {
            remote.FaceLipRest = ReadDroolRest(d, "fmlp");
            remote.FaceTongueRest = ReadDroolRest(d, "fmtp");
        }
    }

    // ---------------------------------------------------------------- the window

    private static readonly Vector4 TonguePink = new(1f, 0.55f, 0.72f, 1f);
    private static readonly Vector4 DroolBlue = new(0.6f, 0.72f, 0.86f, 1f);   // (greyish blue)

    /// <summary>An expression whose own animation is the tongue out (picking it puts the tongue out).</summary>
    private static bool TongueStyleOn(Settings c) => c.IdleFace == 220 || (c.IdleFaceCombine && c.IdleFaceMouth == 220);

    private abstract class CharacterListWindow : ZoomWindow {
        private float footerHeight, minHeight;

        protected CharacterListWindow(Plugin plugin, string name) : base(plugin, name,
            ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            Size = new Vector2(420, 680);
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        protected static float ListColumn() => MathF.Max(ImGui.GetFontSize() * 11.6f,
            ImGui.CalcTextSize("强忍笑意").X + ImGui.GetFontSize() * 1.8f);

        public override void PreDraw() {
            ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
            var style = ImGui.GetStyle();
            var em = ImGui.GetFontSize();
            var width = MathF.Ceiling(2 * ListColumn() + style.ScrollbarSize + 2 * (style.ItemSpacing.X + style.WindowPadding.X));
            var cap = ImGui.GetMainViewport().WorkSize.Y;
            ImGui.SetNextWindowSizeConstraints(new Vector2(width, MathF.Min(cap, MathF.Max(minHeight, 26 * em))), new Vector2(width, cap));
        }

        public override void PostDraw() => ImGui.PopStyleColor();

        protected float ListHeight() {
            var em = ImGui.GetFontSize();
            return MathF.Max(3 * em, ImGui.GetContentRegionAvail().Y - (footerHeight > 0 ? footerHeight : 6 * em));
        }

        protected void MeasureFooter(float listTop, float footerStart) {
            footerHeight = ImGui.GetCursorPosY() - footerStart;
            minHeight = listTop + 3 * ImGui.GetFontSize() + footerHeight + ImGui.GetStyle().WindowPadding.Y;
        }

        protected static void Outline(bool lit) {
            if(lit || ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
            ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(),
                ImGui.GetColorU32(new Vector4(1, 1, 1, .2f)), 5 * UiScale);
        }
    }

    private sealed class IdleFaceWindow : CharacterListWindow {
        private string search = string.Empty;
        private string favoriteName = string.Empty;
        private bool blendOpen, tongueOpen;   // (the two sections below the list: folded to start with)
        private IdleFacePreset? beforeFavorite;   // (a favorite worn: the settings as they were before it - back on leaving it)

        public IdleFaceWindow(Plugin plugin) : base(plugin, "待机表情###GrabbySlappyIdleFace") { }

        protected override void DrawBody() {
            var config = plugin.mainConfig;
            if(!config.Enabled) { ImGui.TextDisabled("启用 Slappy 后即可选择表情。"); return; }
            if(plugin.phoneUp && plugin.DrawPhoneFaceChoice()) return;
            var favorites = config.IdleFaceFavorites ??= new List<IdleFacePreset>();
            var changed = false;
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var column = ListColumn();
            var width = column * 2 + ImGui.GetStyle().ScrollbarSize + gap * 2;
            var combine = config.IdleFaceCombine;
            var eyesPick = IdleLookFor(config.IdleFace);
            var mouthPick = combine ? IdleLookFor(config.IdleFaceMouth) : null;
            var anything = eyesPick != null || mouthPick != null;

            // ---- top: Keep Expression | Combine | Save
            var third = (width - 2 * gap) / 3;
            var buttonSize = new Vector2(third, ImGui.GetFrameHeight() * 1.14f);
            var keep = config.PreserveEmotion;
            if(SettingsWindow.ActionButton("##keepexpression", keep ? FontAwesomeIcon.Check : null, "保持表情", buttonSize, keep,
                SettingsWindow.Teal, Vector4.Lerp(SettingsWindow.ActionBackground, SettingsWindow.Teal, 0.42f))) {
                config.PreserveEmotion = !keep;
                changed = true;
            }
            Outline(keep);
            if(ImGui.IsItemHovered()) PluginTip.Text("重新开启 Slappy、重新登录或重载插件后恢复此表情（跨角色生效）。");
            ImGui.SameLine();
            if(PanelChoice("组合", third, combine, FontAwesomeIcon.Clone)) {
                Picking(() => config.IdleFaceCombine = !combine);
                changed = true;
            }
            Outline(combine);
            if(ImGui.IsItemHovered()) PluginTip.Text("左键：选择眼部表情\n右键：选择嘴部表情。");
            ImGui.SameLine();
            ImGui.BeginDisabled(!anything);
            if(SettingsWindow.ActionButton("##idlefacesave", FontAwesomeIcon.Save, "收藏", buttonSize, false, SettingsWindow.Amber, SettingsWindow.ActionBackground)) {
                favoriteName = CurrentName();
                ImGui.OpenPopup("##idlefacesavename");
            }
            Outline(false);
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(anything ? "将当前表情保存为收藏。" : "请先选择一个表情。");
            if(PluginTip.BeginPopup("##idlefacesavename")) {
                ImGui.TextUnformatted("另存为：");
                ImGui.SetNextItemWidth(14 * em);
                if(ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
                var enter = ImGui.InputText("##idlefacesavenameinput", ref favoriteName, 48, ImGuiInputTextFlags.EnterReturnsTrue);
                var name = favoriteName.Trim();
                var existing = favorites.FindIndex(f => f.Name == name);
                if(existing >= 0) ImGui.TextDisabled("将覆盖同名的已收藏表情。");
                ImGui.BeginDisabled(name.Length == 0);
                if((ImGui.Button(existing >= 0 ? "替换" : "保存") || enter) && name.Length > 0) {
                    var saved = Capture(name);
                    if(existing >= 0) favorites[existing] = saved; else favorites.Add(saved);
                    changed = true;
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndDisabled();
                PluginTip.EndPopup();
            }

            // (over an animation's own expression too - or giving way to it while it plays)
            // (the phone out: always over it)
            var inEmotes = config.IdleFaceInEmotes || plugin.phoneUp;
            ImGui.BeginDisabled(plugin.phoneUp);
            if(PanelChoice("在情感动作中保持", width, inEmotes, FontAwesomeIcon.Running)) {
                config.IdleFaceInEmotes = !config.IdleFaceInEmotes;
                changed = true;
            }
            PanelOutline(inEmotes);
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(plugin.phoneUp ? "拿出手机时会始终保持。" : "开启：播放情感动作与动画时保持此表情。\n关闭：当动画自带表情时优先显示动画表情，结束后自动恢复。");
            var sign = plugin.characterSign;
            if(plugin.duoState is { Stage: DuoStage.Joined or DuoStage.Playing } duo)
                ExpressionNotice(width, "双人动作：" + DuoNames[(int)duo.Kind], duo.Face
                    ? "此动作可能会改变你的表情。\n在「手势」中停止即可恢复待机表情。"
                    : "此动作未开启联动表情。\n重置待机表情不会中断该动作。");
            else if(sign.Kind != Gesture.None)
                ExpressionNotice(width, "手势生效中：" + GestureNames[(int)sign.Kind],
                    sign.Face && (SuggestiveSign(sign.Kind) || sign.Kind == Gesture.CheekHook || GestureLook(sign.Kind) > 0)
                    ? "此手势可能会覆盖你的表情。\n放下手或关闭「联动表情」即可恢复。"
                    : "此手势不会影响你的表情。\n重置待机表情不会放下该手势。");

            // ---- search, then the list
            ImGui.SetNextItemWidth(width);
            ImGui.InputTextWithHint("##idlefacesearch", "搜索...", ref search, 64);
            var query = search.Trim();
            bool Matches(string name) => query.Length == 0 || name.Contains(query, StringComparison.OrdinalIgnoreCase);
            var listTop = ImGui.GetCursorPosY();
            var height = ListHeight();
            if(ImGui.BeginChild("##idlelist", new Vector2(width, height), false)) {
                Favorites();
                Grid("表情", 2);
                Grid("日常表情", 1);
                Grid("更多表情", 0);
            }
            ImGui.EndChild();
            var footerStart = ImGui.GetCursorPosY();

            void Favorites() {
                var shown = new List<int>();
                for(var i = 0; i < favorites.Count; i++) if(Matches(favorites[i].Name)) shown.Add(i);
                if(shown.Count == 0) return;
                PanelHeading("收藏", FontAwesomeIcon.Star, ImGui.GetContentRegionAvail().X);
                if(!ImGui.BeginTable("##idlefavorites", 2, ImGuiTableFlags.SizingFixedFit)) return;
                ImGui.TableSetupColumn("a", ImGuiTableColumnFlags.WidthFixed, column);
                ImGui.TableSetupColumn("b", ImGuiTableColumnFlags.WidthFixed, column);
                var remove = -1;
                foreach(var i in shown) {
                    var fav = favorites[i];
                    ImGui.TableNextColumn();
                    ImGui.PushID("fav" + i);
                    // (its icon: the first expression it was saved with)
                    var first = IdleLookFor(fav.Face) ?? (fav.Combine ? IdleLookFor(fav.Mouth) : null);
                    if(PanelChoice(fav.Name, column, IsWorn(fav), first?.Icon ?? FontAwesomeIcon.Star)) {
                        beforeFavorite ??= Capture(string.Empty);   // (from one favorite to another: still as before the first)
                        Apply(fav);
                        changed = true;
                    }
                    if(ImGui.IsItemHovered()) PluginTip.Show(fav.Name, Describe(fav), ("应用", "左键"), ("删除", "右键"));
                    if(PluginTip.BeginPopup("##favmenu", contextItem: true)) {
                        if(ImGui.Selectable("删除 " + fav.Name)) remove = i;
                        PluginTip.EndPopup();
                    }
                    ImGui.PopID();
                }
                ImGui.EndTable();
                if(remove >= 0) { favorites.RemoveAt(remove); changed = true; }
                ImGui.Spacing();
            }

            void Grid(string label, int group) {
                var looks = IdleLooks.Value.Where(e => group == (e.Key >= 200 ? 2 : e.Key >= 100 || e.Key == 4 ? 1 : 0) && Matches(e.Value.Style.Name)).ToList();
                var none = group == 2 && Matches("无");
                if(looks.Count == 0 && !none) return;
                PanelHeading(label, group == 1 ? FontAwesomeIcon.Sun : FontAwesomeIcon.TheaterMasks, ImGui.GetContentRegionAvail().X);
                if(!ImGui.BeginTable(label + "##idlefaces", 2, ImGuiTableFlags.SizingFixedFit)) return;
                ImGui.TableSetupColumn("a", ImGuiTableColumnFlags.WidthFixed, column);
                ImGui.TableSetupColumn("b", ImGuiTableColumnFlags.WidthFixed, column);
                if(none) {
                    // (None: first of all - only the favorites above it)
                    ImGui.TableNextColumn();
                    changed |= Choice(0, FontAwesomeIcon.Meh, "无");
                }
                foreach(var (id, look) in looks) {
                    ImGui.TableNextColumn();
                    changed |= Choice(id, look.Icon, look.Style.Name);
                    if(ImGui.IsItemHovered()) {
                        var lips = look.Lips switch {
                            IdleLipPose.Teeth => "闭颌露齿。",
                            IdleLipPose.Parted => "此表情会微张嘴唇。",
                            _ => "除非开启「吐舌」，否则嘴唇闭合。"
                        };
                        var about = id == 219 ? "每次微笑时短暂探出舌尖。" : group == 1 ? lips + "\n基于女性猫魅族表情制作。" : lips;
                        if(combine) PluginTip.Show(look.Style.Name, about, ("眼部", "左键"), ("嘴部", "右键"));
                        else PluginTip.Show(look.Style.Name, about, ("选择表情", "左键"));
                    }
                }
                ImGui.EndTable();
                ImGui.Spacing();
            }

            // ---- below the list: blend, tongue and drool (folded away to start with)
            Vector2 sliderMin = default, sliderMax = default;   // (the last slider's own box - the chain's lines go to it)
            if(Fold("##idleblend", "表情混合", FontAwesomeIcon.SlidersH, ref blendOpen)) {
                // (chained: one bar for the whole face. Unchained: the three, the chain left of them - lines from the upper
                // face and the cheeks into it, by the mouth)
                var chainWidth = 1.7f * em;
                var linked = config.IdleFaceLinked;
                var draw = ImGui.GetWindowDrawList();
                var thick = 1.5f * UiScale;
                float Mid((Vector2 Min, Vector2 Max) row) => (row.Min.Y + row.Max.Y) / 2;
                (Vector2 Min, Vector2 Max) chainRow;
                if(linked) {
                    var was = config.IdleFaceStrength;
                    Slider("整体",ref config.IdleFaceStrength,MinIdleStrength,MaxIdleStrength,SettingsDefaults.IdleFaceStrength,true,chainWidth);
                    chainRow = (sliderMin, sliderMax);
                    // (the mouth and cheeks kept with it: unchained, they start where the face is)
                    if(config.IdleFaceStrength != was) config.IdleMouthStrength = config.IdleCheekStrength = config.IdleFaceStrength;
                } else {
                    Slider("上半张脸",ref config.IdleFaceStrength,MinIdleStrength,MaxIdleStrength,SettingsDefaults.IdleFaceStrength,true,chainWidth);
                    var upperRow = (sliderMin, sliderMax);
                    Slider("嘴部",ref config.IdleMouthStrength,0,MaxIdleStrength,SettingsDefaults.IdleMouthStrength,true,chainWidth);
                    chainRow = (sliderMin, sliderMax);
                    Slider("脸颊",ref config.IdleCheekStrength,0,MaxIdleStrength,SettingsDefaults.IdleCheekStrength,true,chainWidth);
                    var cheeksRow = (sliderMin, sliderMax);
                    var lineColour = ImGui.GetColorU32(ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled] with { W = .6f });
                    var x = chainRow.Min.X - chainWidth / 2;
                    var end = chainRow.Min.X - 3 * UiScale;
                    var gapY = ImGui.GetFrameHeight() * .42f;
                    var (y1, y2, y3) = (Mid(upperRow), Mid(chainRow), Mid(cheeksRow));
                    draw.AddLine(new Vector2(end, y1), new Vector2(x, y1), lineColour, thick);
                    draw.AddLine(new Vector2(x, y1), new Vector2(x, y2 - gapY), lineColour, thick);
                    draw.AddLine(new Vector2(end, y3), new Vector2(x, y3), lineColour, thick);
                    draw.AddLine(new Vector2(x, y3), new Vector2(x, y2 + gapY), lineColour, thick);
                }
                var after = ImGui.GetCursorScreenPos();
                // (the chain itself: just the icon - linked or broken)
                var centre = new Vector2(chainRow.Min.X - chainWidth / 2, Mid(chainRow));
                var chainHalf = ImGui.GetFrameHeight() * .45f;
                ImGui.SetCursorScreenPos(centre - new Vector2(chainHalf));
                if(ImGui.InvisibleButton("##idlechain", new Vector2(2 * chainHalf))) {
                    config.IdleFaceLinked = !linked;
                    if(config.IdleFaceLinked) config.IdleMouthStrength = config.IdleCheekStrength = ClampIdleStrength(config.IdleFaceStrength);
                    changed = true;
                }
                var over = ImGui.IsItemHovered();
                SettingsWindow.IconText(draw, centre, linked ? FontAwesomeIcon.Link : FontAwesomeIcon.Unlink,
                    over ? SettingsWindow.White : linked ? PanelAccent : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled], .95f);
                if(over) PluginTip.Text(linked ? "取消联动：分别调整上半张脸、嘴部和脸颊的强度。" : "联动：统一调整整张脸的强度。");
                ImGui.SetCursorScreenPos(after);
                ImGui.Dummy(Vector2.Zero);
            }
            // (on its heading: the tongue and drool as two small buttons - seen and switched folded too)
            var headToggles = 2 * (em * 1.24f) + gap;
            if(Fold("##idletongue", "吐舌与口水", FontAwesomeIcon.Tint, ref tongueOpen, headToggles + gap, room => {
                var y = room.Y + em * .8f;
                var r = em * .62f;
                if(RoundToggle("##headtongue", new Vector2(room.X + r, y), config.IdleFaceTongue, TonguePink,
                    config.IdleFaceTongue ? "吐舌：开" : "吐舌：关", (d, c, col) => TongueGlyph(d, c, .72f, col))) {
                    config.IdleFaceTongue = !config.IdleFaceTongue;
                    changed = true;
                }
                if(RoundToggle("##headdrool", new Vector2(room.X + 3 * r + gap, y), config.IdleFaceDrool, DroolBlue,
                    config.IdleFaceDrool ? "口水：开" : "口水：关", (d, c, col) => SettingsWindow.IconText(d, c, FontAwesomeIcon.Tint, col, .7f))) {
                    config.IdleFaceDrool = !config.IdleFaceDrool;
                    if(!config.IdleFaceDrool) plugin.droolPick = null;
                    changed = true;
                }
            })) {
                // (two big buttons: the tongue out, the drool - the drool's spot picked from its right end)
                var big = new Vector2((width - gap) / 2, ImGui.GetFrameHeight() * 1.6f);
                var tongueOn = config.IdleFaceTongue;
                if(SettingsWindow.ActionButton("##idlefacetongue", null, null, big, tongueOn, TonguePink, Vector4.Lerp(SettingsWindow.ActionBackground, TonguePink, 0.42f))) {
                    config.IdleFaceTongue = !tongueOn;
                    changed = true;
                }
                TongueLabel(tongueOn);
                Outline(tongueOn);
                if(ImGui.IsItemHovered()) PluginTip.Text("即使闭唇表情也会张开嘴伸出舌头。");
                ImGui.SameLine();
                var droolOn = config.IdleFaceDrool;
                var who = plugin.FluidPickWho();
                var pickTongue = config.IdleFaceTongue;   // (the tongue out: its tip - else the lip)
                var picking = plugin.droolPick is { } dp && dp.Actor == who;
                var pickSize = new Vector2(big.Y, big.Y);
                var droolFill = Vector4.Lerp(SettingsWindow.ActionBackground, DroolBlue, 0.42f);
                if(SettingsWindow.ActionButton("##idlefacedrool", FontAwesomeIcon.Tint, "口水", droolOn ? big - new Vector2(pickSize.X, 0) : big, droolOn, DroolBlue, droolFill)) {
                    config.IdleFaceDrool = !droolOn;
                    if(!config.IdleFaceDrool) plugin.droolPick = null;
                    changed = true;
                }
                if(ImGui.IsItemHovered()) PluginTip.Text("从嘴唇或伸出的舌尖滴落。");
                if(droolOn) {
                    plugin.droolPickShown = plugin.renderFrame;
                    ImGui.SameLine(0, 0);
                    ImGui.BeginDisabled(who == 0);
                    if(SettingsWindow.ActionButton("##idledroolpick", picking ? FontAwesomeIcon.Times : FontAwesomeIcon.Crosshairs, null, pickSize, picking, DroolBlue, droolFill))
                        plugin.droolPick = picking ? null : new DroolPick { Actor = who, Tongue = pickTongue, Idle = true };
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
                        // (the spot back to as it comes)
                        if(pickTongue) config.FaceTongueRest = SettingsDefaults.FaceTongueRest; else config.FaceLipRest = SettingsDefaults.FaceLipRest;
                        plugin.droolPick = null;
                        changed = true;
                    }
                    ImGui.EndDisabled();
                    if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        PluginTip.Show(pickTongue ? "舌尖滴落" : "嘴唇滴落", picking ? "点击你的脸部以设置滴落点。" : "口水滴落的位置——吐舌时为舌尖，否则为嘴唇。",
                            (picking ? "取消" : "选取位置", "左键"), ("重置位置", "右键"));
                    // (one button, the two parts: a line between them)
                    var pickMin = ImGui.GetItemRectMin();
                    ImGui.GetWindowDrawList().AddLine(pickMin + new Vector2(0, 4 * UiScale), pickMin + new Vector2(0, pickSize.Y - 4 * UiScale), ImGui.GetColorU32(new Vector4(1, 1, 1, .18f)), UiScale);
                } else Outline(false);
                Slider("舌头上下",ref config.IdleFaceTongueLift,-TongueLiftMost,TongueLiftMost,0,false);
                Slider("舌头左右",ref config.IdleFaceTongueSide,-TongueLiftMost,TongueLiftMost,0,false);
            }
            ImGui.Spacing();
            var half = (width-gap)/2;
            if(OptionsWindow.ToolButton("重置调整",FontAwesomeIcon.Redo,half,PanelAccent,
                hint:"恢复混合强度、吐舌与口水设置，保留已选表情与共享附着点。")) Reset(false);
            PanelOutline(false);
            ImGui.SameLine();
            if(OptionsWindow.ToolButton("恢复默认",FontAwesomeIcon.Undo,half,SettingsWindow.Coral,
                hint:"清除待机表情并恢复默认设置，保留收藏与共享的 DPS 附着点。")) Reset(true);
            PanelOutline(false);
            MeasureFooter(listTop, footerStart);
            if(changed) {
                if(plugin.phoneUp) plugin.UnlinkPhoneFace();
                plugin.Save();
            }

            // (the tongue button's label: a tongue drawn - the icons have it only on a face - and its name)
            void TongueLabel(bool lit) {
                var min = ImGui.GetItemRectMin();
                var size = ImGui.GetItemRectSize();
                var hovered = ImGui.IsItemHovered();
                var draw = ImGui.GetWindowDrawList();
                var label = ImGui.CalcTextSize("吐舌");
                var w = em * .62f;
                var centre = min + size / 2;
                var at = centre - new Vector2((label.X + w + 6 * UiScale) / 2, 0);
                TongueGlyph(draw, at + new Vector2(w / 2, 0), 1f, lit || hovered ? SettingsWindow.White : TonguePink);
                draw.AddText(new Vector2(at.X + w + 6 * UiScale, centre.Y - label.Y / 2), ImGui.GetColorU32(lit || hovered ? SettingsWindow.White : SettingsWindow.Soft), "吐舌");
            }


            // (a section heading as the others - icon, name, line - that folds what's under it away)
            // (reserve: room left of the arrow for small buttons of its own - drawn by extras, given that room's top-left)
            bool Fold(string id, string text, FontAwesomeIcon icon, ref bool open, float reserve = 0, Action<Vector2>? extras = null) {
                var at = ImGui.GetCursorScreenPos();
                var size = new Vector2(width, em * 1.6f);
                var arrow = 1.6f * em;
                var draw = ImGui.GetWindowDrawList();
                // (the heading and the arrow fold it; the room between them is the extras')
                if(ImGui.InvisibleButton(id, size - new Vector2(reserve + arrow, 0))) open = !open;
                var hovered = ImGui.IsItemHovered();
                ImGui.SetCursorScreenPos(at + new Vector2(width - arrow, 0));
                if(ImGui.InvisibleButton(id + "arrow", new Vector2(arrow, size.Y))) open = !open;
                hovered |= ImGui.IsItemHovered();
                if(hovered) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(new Vector4(1, 1, 1, .05f)), 4 * UiScale);
                SettingsWindow.IconText(draw, at + new Vector2(em * .55f, em * .8f), icon, PanelAccent, .94f);
                draw.AddText(at + new Vector2(1.5f * em, .3f * em), ImGui.GetColorU32(ImGuiCol.Text), text);
                var start = ImGui.CalcTextSize(text).X + 2.2f * em;
                var end = width - arrow - reserve;
                if(start < end) draw.AddLine(at + new Vector2(start, .8f * em), at + new Vector2(end, .8f * em), ImGui.GetColorU32(ImGuiCol.Separator));
                SettingsWindow.IconText(draw, at + new Vector2(width - .7f * em, .8f * em), open ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
                    hovered ? PanelAccent : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled], .7f);
                if(extras != null) extras(at + new Vector2(width - arrow - reserve, 0));
                ImGui.SetCursorScreenPos(at + new Vector2(0, size.Y + ImGui.GetStyle().ItemSpacing.Y));
                ImGui.Dummy(Vector2.Zero);
                return open;
            }

            // (a small round on / off button: an icon, no text - its tooltip says what it is)
            bool RoundToggle(string id, Vector2 centre, bool on, Vector4 colour, string tip, Action<ImDrawListPtr, Vector2, Vector4> glyph) {
                var r = em * .62f;
                ImGui.SetCursorScreenPos(centre - new Vector2(r));
                var clicked = ImGui.InvisibleButton(id, new Vector2(2 * r));
                var over = ImGui.IsItemHovered();
                var draw = ImGui.GetWindowDrawList();
                var fill = on ? Vector4.Lerp(SettingsWindow.ActionBackground, colour, 0.42f) : over ? SettingsWindow.ActionHover(false) : SettingsWindow.ActionBackground;
                draw.AddCircleFilled(centre, r, ImGui.GetColorU32(fill), 20);
                draw.AddCircle(centre, r, ImGui.GetColorU32(on ? colour : new Vector4(1, 1, 1, over ? .35f : .2f)), 20, UiScale);
                glyph(draw, centre, on || over ? SettingsWindow.White : colour);
                if(over) PluginTip.Text(tip);
                return clicked;
            }

            // (a tongue, drawn: the icons only have it on a face)
            void TongueGlyph(ImDrawListPtr draw, Vector2 centre, float scale, Vector4 colour) {
                var w = em * .62f * scale;
                var h = em * .78f * scale;
                draw.AddRectFilled(centre - new Vector2(w / 2, h / 2), centre + new Vector2(w / 2, h / 2), ImGui.GetColorU32(colour), w / 2, ImDrawFlags.RoundCornersBottom);
                draw.AddLine(centre + new Vector2(0, -h / 2), centre + new Vector2(0, h * .1f), ImGui.GetColorU32(new Vector4(0, 0, 0, .45f)), 1.3f * UiScale * scale);
            }

            string CurrentName() {
                var eyes = IdleLookFor(config.IdleFace);
                if(!config.IdleFaceCombine) return eyes?.Style.Name ?? "无表情";
                var mouth = IdleLookFor(config.IdleFaceMouth);
                if(eyes != null && mouth != null) return eyes == mouth ? eyes.Style.Name : eyes.Style.Name + " + " + mouth.Style.Name;
                return eyes != null ? eyes.Style.Name + "（眼部）" : mouth != null ? mouth.Style.Name + "（嘴部）" : "无表情";
            }

            IdleFacePreset Capture(string name) => new() {
                Name = name, Face = config.IdleFace, Mouth = config.IdleFaceMouth, Combine = config.IdleFaceCombine, Linked = config.IdleFaceLinked,
                Strength = config.IdleFaceStrength, MouthStrength = config.IdleMouthStrength, CheekStrength = config.IdleCheekStrength,
                Tongue = config.IdleFaceTongue, TongueLift = config.IdleFaceTongueLift, TongueSide = config.IdleFaceTongueSide, Drool = config.IdleFaceDrool,
            };

            void Apply(IdleFacePreset fav) {
                config.IdleFace = IdleLookFor(fav.Face) != null ? fav.Face : 0;
                config.IdleFaceMouth = IdleLookFor(fav.Mouth) != null ? fav.Mouth : 0;
                config.IdleFaceCombine = fav.Combine;
                config.IdleFaceLinked = fav.Linked;
                config.IdleFaceStrength = ClampIdleStrength(fav.Strength);
                config.IdleMouthStrength = MouthStrength(fav.MouthStrength);
                config.IdleCheekStrength = MouthStrength(fav.CheekStrength);
                config.IdleFaceTongue = fav.Tongue;
                config.IdleFaceTongueLift = float.IsFinite(fav.TongueLift) ? Math.Clamp(fav.TongueLift, -TongueLiftMost, TongueLiftMost) : 0;
                config.IdleFaceTongueSide = float.IsFinite(fav.TongueSide) ? Math.Clamp(fav.TongueSide, -TongueLiftMost, TongueLiftMost) : 0;
                config.IdleFaceDrool = fav.Drool;
                if(!fav.Drool) plugin.droolPick = null;
            }

            bool IsWorn(IdleFacePreset fav) =>
                fav.Face == config.IdleFace && fav.Combine == config.IdleFaceCombine && (!fav.Combine || fav.Mouth == config.IdleFaceMouth) &&
                fav.Linked == config.IdleFaceLinked && MathF.Abs(fav.Strength - config.IdleFaceStrength) < .005f &&
                (fav.Linked || (MathF.Abs(fav.MouthStrength - config.IdleMouthStrength) < .005f && MathF.Abs(fav.CheekStrength - config.IdleCheekStrength) < .005f)) &&
                fav.Tongue == config.IdleFaceTongue && MathF.Abs(fav.TongueLift - config.IdleFaceTongueLift) < .05f &&
                MathF.Abs(fav.TongueSide - config.IdleFaceTongueSide) < .05f && fav.Drool == config.IdleFaceDrool;

            static string Describe(IdleFacePreset fav) {
                var eyes = IdleLookFor(fav.Face)?.Style.Name;
                var mouth = fav.Combine ? IdleLookFor(fav.Mouth)?.Style.Name : null;
                var what = !fav.Combine ? eyes ?? "无表情"
                    : eyes != null && mouth != null ? (eyes == mouth ? eyes : $"眼部：{eyes}\n嘴部：{mouth}")
                    : eyes != null ? $"眼部：{eyes}" : mouth != null ? $"嘴部：{mouth}" : "无表情";
                var extras = new List<string>();
                if(fav.Tongue) extras.Add("吐舌");
                if(fav.Drool) extras.Add("口水");
                return extras.Count > 0 ? what + "\n附加：" + string.Join("、", extras) : what;
            }

            // (a favorite worn, an expression picked: the blend, tongue and drool back as they were before the favorite -
            // and its expressions let go of, so the pick starts afresh. True: it was left)
            bool LeaveFavorite() {
                if(beforeFavorite is not { } was) return false;
                beforeFavorite = null;
                config.IdleFaceLinked = was.Linked;
                config.IdleFaceStrength = ClampIdleStrength(was.Strength);
                config.IdleMouthStrength = MouthStrength(was.MouthStrength);
                config.IdleCheekStrength = MouthStrength(was.CheekStrength);
                config.IdleFaceTongue = was.Tongue;
                config.IdleFaceTongueLift = was.TongueLift;
                config.IdleFaceTongueSide = was.TongueSide;
                config.IdleFaceDrool = was.Drool;
                if(!was.Drool) plugin.droolPick = null;
                config.IdleFace = config.IdleFaceMouth = 0;
                return true;
            }

            void Reset(bool clear) {
                beforeFavorite = null;
                if(clear) {
                    config.IdleFace = SettingsDefaults.IdleFace;
                    config.IdleFaceMouth = SettingsDefaults.IdleFaceMouth;
                    config.IdleFaceCombine = SettingsDefaults.IdleFaceCombine;
                    config.PreserveEmotion = false;
                }
                config.IdleFaceStrength = SettingsDefaults.IdleFaceStrength;
                config.IdleMouthStrength = SettingsDefaults.IdleMouthStrength;
                config.IdleCheekStrength = SettingsDefaults.IdleCheekStrength;
                config.IdleFaceLinked = SettingsDefaults.IdleFaceLinked;
                config.IdleFaceTongueLift = SettingsDefaults.IdleFaceTongueLift;
                config.IdleFaceTongueSide = SettingsDefaults.IdleFaceTongueSide;
                config.IdleFaceTongue = SettingsDefaults.IdleFaceTongue;
                config.IdleFaceDrool = SettingsDefaults.IdleFaceDrool;
                plugin.droolPick = null;
                changed = true;
            }

            void Slider(string title, ref float value, float min, float max, float initial, bool percent, float indent = 0) {
                ImGui.PushID(title);
                var factor = percent ? 100f : 1f;
                var number = (float.IsFinite(value) ? Math.Clamp(value,min,max) : initial)*factor;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(title);
                ImGui.SameLine(6.6f*em+ImGui.GetStyle().WindowPadding.X+indent);
                ImGui.SetNextItemWidth(width-6.6f*em-indent-ImGui.GetFrameHeight()-gap);
                if(ImGui.SliderFloat("##level",ref number,min*factor,max*factor,percent ? "%.0f%%" : "%+.0f°")) {
                    value = Math.Clamp(number/factor,min,max);
                }
                sliderMin = ImGui.GetItemRectMin();
                sliderMax = ImGui.GetItemRectMax();
                changed |= ImGui.IsItemDeactivatedAfterEdit();
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
                    value = initial;
                    changed = true;
                }
                if(ImGui.IsItemHovered()) PluginTip.Show(title, percent ? "超过 100% 会夸大表情幅度，可能会导致穿模。" : title == "舌头左右" ? "左右摆动伸出的舌头。" : "上下倾斜伸出的舌头。",
                    ("调整数值", "左键"), ("恢复默认", "右键"));
                ImGui.SameLine();
                if(OptionsWindow.ToolButton("重置",FontAwesomeIcon.Redo,ImGui.GetFrameHeight(),PanelAccent,true)) {
                    value = initial;
                    changed = true;
                }
                ImGui.PopID();
            }

            // (a pick changed: the tongue out with an expression that's the tongue out, back in when there's none any more)
            void Picking(Action pick) {
                var was = TongueStyleOn(config);
                pick();
                var now = TongueStyleOn(config);
                if(now && !was) config.IdleFaceTongue = true;
                else if(was && !now) config.IdleFaceTongue = false;
                if(IdleLookFor(config.IdleFace) == null && !(config.IdleFaceCombine && IdleLookFor(config.IdleFaceMouth) != null)) plugin.droolPick = null;
            }

            // (left click: the expression - or, combined, the eyes'; right click, combined: the mouth's. Clicked again: unselected)
            bool Choice(int id, FontAwesomeIcon icon, string name) {
                var eyesOn = id == 0 ? config.IdleFace == 0 && (!combine || config.IdleFaceMouth == 0) : config.IdleFace == id;
                var mouthOn = combine && id != 0 && config.IdleFaceMouth == id;
                ImGui.PushID(id);
                var clicked = mouthOn && !eyesOn
                    ? SettingsWindow.ActionButton(name, icon, name, new Vector2(column, ImGui.GetFrameHeight() * 1.14f), true,
                        SettingsWindow.Coral, Vector4.Lerp(SettingsWindow.ActionBackground, SettingsWindow.Coral, 0.42f))
                    : PanelChoice(name,column,eyesOn,icon);
                var rightClicked = combine && ImGui.IsItemClicked(ImGuiMouseButton.Right);
                ImGui.PopID();
                if(rightClicked) {
                    var left = LeaveFavorite();
                    Picking(() => config.IdleFaceMouth = (mouthOn && !left) || id == 0 ? 0 : id);
                    return true;
                }
                if(!clicked) return false;
                LeaveFavorite();
                Picking(() => config.IdleFace = id == 0 || config.IdleFace == id ? 0 : id);
                return true;
            }
        }
    }
}

/// <summary>A saved idle face (Face window: Save) - the expression or two, the blend, the tongue and drool.</summary>
public sealed class IdleFacePreset {
    public string Name = string.Empty;
    public int Face, Mouth;
    public bool Combine, Linked;
    public float Strength = .8f, MouthStrength = .8f, CheekStrength = .8f, TongueLift, TongueSide;
    public bool Tongue, Drool;
}
