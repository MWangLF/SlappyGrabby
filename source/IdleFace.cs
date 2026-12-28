using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Base two-column scrollable list window with fixed width and measured footer height for character pickers.</summary>
internal abstract class CharacterListWindow : ZoomWindow {
    private float minHeight;
    protected float FooterHeight { get; private set; }

    protected CharacterListWindow(string name) : base(name,
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        Size = new Vector2(420, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    protected static float ListColumn() => MathF.Max(ImGui.GetFontSize() * 11.6f,
        ImGui.CalcTextSize("强忍笑意").X + ImGui.GetFontSize() * 1.8f);

    public override void PreDraw() {
        base.PreDraw();
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, Vector4.Zero);
        var em = ImGui.GetFontSize();
        var width = WindowWidth();
        var cap = ImGui.GetMainViewport().WorkSize.Y;
        ImGui.SetNextWindowSizeConstraints(new Vector2(width, MathF.Min(cap, MathF.Max(minHeight, 26 * em))), new Vector2(width, cap));
    }

    protected static float WindowWidth() {
        var style = ImGui.GetStyle();
        return MathF.Ceiling(2 * ListColumn() + style.ScrollbarSize + 2 * (style.ItemSpacing.X + style.WindowPadding.X));
    }

    protected override void OnPostDrawBeforeTheme() => ImGui.PopStyleColor();

    protected float ListHeight() {
        var em = ImGui.GetFontSize();
        return MathF.Max(3 * em, ImGui.GetContentRegionAvail().Y - (FooterHeight > 0 ? FooterHeight : 6 * em));
    }

    protected void MeasureFooter(float listTop, float footerStart) {
        FooterHeight = ImGui.GetCursorPosY() - footerStart;
        minHeight = listTop + 3 * ImGui.GetFontSize() + FooterHeight + ImGui.GetStyle().WindowPadding.Y;
    }

    protected static void Outline(bool lit) {
        if(lit || ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(),
            ImGui.GetColorU32(UiTheme.BorderSubtle), UiTheme.ControlRounding);
    }
}

/// <summary>The Face window: your idle face (main window: Character, Face). A DPS's own face takes over while one's going on; the idle expression
/// returns after the fade. Pairs near you see it on you, theirs show on them. Lalafell too - it's a face, not a DPS (drool too: a silly face).</summary>
internal sealed class IdleFaceWindow(Settings config, WornFace worn, PhoneFaces phoneFaces, HeldFaces held, FacePoseExport facePose, SignSelection signs,
    PairEmotes pairEmotes, Drool drool, FluidPick fluidPick, Phone phone, Action save) : CharacterListWindow("待机表情###GrabbySlappyIdleFace") {
    private static readonly Vector4 TonguePink = new(1f, 0.55f, 0.72f, 1f);
    private static readonly Vector4 DroolBlue = new(0.6f, 0.72f, 0.86f, 1f);   // (greyish blue)
    private string search = string.Empty;
    private string favoriteName = string.Empty;
    private bool blendOpen, tongueOpen;   // (the two sections below the list: folded to start with)

    // ---- as they are this frame
    private bool changed, combine;
    private float em, gap, column, width;
    private Vector2 sliderMin, sliderMax;   // (the last slider's own box - the chain's lines go to it)
    private List<IdleFacePreset> favorites => config.IdleFaceFavorites ??= new();

    protected override void DrawBody() {
        if(!config.Enabled) { ImGui.TextDisabled("启用 Slappy 后即可选择表情。"); return; }
        if(phone.IsOut && PhoneChoice()) return;
        changed = false;
        em = ImGui.GetFontSize();
        gap = ImGui.GetStyle().ItemSpacing.X;
        column = ListColumn();
        width = column * 2 + ImGui.GetStyle().ScrollbarSize + gap * 2;
        combine = config.IdleFaceCombine;
        var eyesPick = IdleLookFor(config.IdleFace);
        var mouthPick = combine ? IdleLookFor(config.IdleFaceMouth) : null;
        var anything = eyesPick != null || mouthPick != null;

        Top(anything);
        SaveAs();
        InEmotes();
        Notice();

        // ---- search, then the list
        ImGui.SetNextItemWidth(width);
        ImGui.InputTextWithHint("##idlefacesearch", "搜索...", ref search, 64);
        var listTop = ImGui.GetCursorPosY();
        var height = ListHeight();
        if(ImGui.BeginChild("##idlelist", new Vector2(width, height), false)) {
            FavoritesList();
            Grid("表情", 2);
            Grid("日常表情", 1);
            Grid("更多表情", 0);
        }
        ImGui.EndChild();
        var footerStart = ImGui.GetCursorPosY();
        Blend();
        Tongue();
        ImGui.Spacing();
        Buttons(anything);
        if(facePose.Open) Moment();
        MeasureFooter(listTop, footerStart);
        if(changed) {
            if(phone.IsOut) phoneFaces.Unlink();
            save();
        }
    }

    /// <summary>(The phone out) your expressions or the game's own. True: the game's, and here they are.</summary>
    private bool PhoneChoice() {
        if(ImGui.RadioButton("表情", !phoneFaces.Vanilla)) phoneFaces.ChooseVanilla(false);
        ImGui.SameLine();
        if(ImGui.RadioButton("原版表情", phoneFaces.Vanilla)) phoneFaces.ChooseVanilla(true);
        ImGui.Separator();
        if(!phoneFaces.Vanilla) return false;
        var all = held.All();
        if(ImGui.Button("清除")) held.Stop();
        ImGui.SameLine();
        ImGui.BeginDisabled(held.Mine == 0);
        if(ImGui.Button("重播")) held.Wear(held.Mine);
        ImGui.EndDisabled();
        if(ImGui.BeginChild("##phoneVanilla", ImGui.GetContentRegionAvail())) {
            for(int i = 0; i < all.Count; ++i) {
                var (id, name) = all[i];
                if(ImGui.Selectable($"{name}##vanilla{id}", id == held.Mine)) phoneFaces.WearVanilla(id);
            }
        }
        ImGui.EndChild();
        return true;
    }

    /// <summary>Keep Expression, Combine, Save.</summary>
    private void Top(bool anything) {
        var third = (width - 2 * gap) / 3;
        var buttonSize = new Vector2(third, ImGui.GetFrameHeight() * 1.14f);
        var keep = config.PreserveEmotion;
        if(Look.ActionButton("##keepexpression", keep ? FontAwesomeIcon.Check : null, "保持表情", buttonSize, keep,
            Look.Teal, Vector4.Lerp(Look.ActionBackground, Look.Teal, 0.42f))) {
            config.PreserveEmotion = !keep;
            changed = true;
        }
        Outline(keep);
        if(ImGui.IsItemHovered()) PluginTip.Text("重新开启 Slappy、重新登录或重载插件后恢复此表情（跨角色生效）。");
        ImGui.SameLine();
        if(Look.PanelChoice("组合", third, combine, FontAwesomeIcon.Clone)) {
            Picking(() => config.IdleFaceCombine = !combine);
            changed = true;
        }
        Outline(combine);
        if(ImGui.IsItemHovered()) PluginTip.Text("左键：选择眼部表情\n右键：选择嘴部表情。");
        ImGui.SameLine();
        ImGui.BeginDisabled(!anything);
        if(Look.ActionButton("##idlefacesave", FontAwesomeIcon.Save, "保存", buttonSize, false, Look.Amber, Look.ActionBackground)) {
            favoriteName = CurrentName();
            ImGui.OpenPopup("##idlefacesavename");
        }
        Outline(false);
        ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(anything ? "将当前表情保存为收藏。" : "请先选择一个表情。");
    }

    /// <summary>What it's saved as.</summary>
    private void SaveAs() {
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
                var saved = worn.Capture(name);
                if(existing >= 0) favorites[existing] = saved; else favorites.Add(saved);
                changed = true;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndDisabled();
            PluginTip.EndPopup();
        }
    }

    /// <summary>Over an animation's own expression too, or giving way to it while it plays.</summary>
    private void InEmotes() {
        // (the phone out: always over it)
        var inEmotes = config.IdleFaceInEmotes || phone.IsOut;
        ImGui.BeginDisabled(phone.IsOut);
        if(Look.PanelChoice("在情感动作中保持", width, inEmotes, FontAwesomeIcon.Running)) {
            config.IdleFaceInEmotes = !config.IdleFaceInEmotes;
            changed = true;
        }
        Look.PanelOutline(inEmotes);
        ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(phone.IsOut ? "拿出手机时会始终保持。" : "开启：情感动作与动画期间也保持待机表情。\n关闭：允许自带表情的动画正常播放，结束后恢复你的待机表情。\n在 DPS 中：开启时会覆盖互动反应表情；关闭时仅在反应表情关闭时生效。");
    }

    /// <summary>What else has a say in your face now.</summary>
    private void Notice() {
        var sign = signs.Mine;
        if(pairEmotes.CurrentDuo is { Stage: DuoStage.Joined or DuoStage.Playing } duo)
            Look.ExpressionNotice(width, "双人动作：" + DuoNames[(int)duo.Kind], duo.Face
                ? "此动作可能会改变你的表情。\n在「手势」中停止即可恢复待机表情。"
                : "此动作未开启联动表情。\n重置待机表情不会中断该动作。");
        else if(sign.Kind != Gesture.None)
            Look.ExpressionNotice(width, "手势生效中：" + GestureNames[(int)sign.Kind],
                sign.Face && (SuggestiveSign(sign.Kind) || sign.Kind == Gesture.CheekHook || GestureLook(sign.Kind) > 0)
                ? "此手势可能会覆盖你的表情。\n放下手或关闭「联动表情」即可恢复。"
                : "此手势不会影响你的表情。\n重置待机表情不会放下该手势。");
    }

    private bool Matches(string name) => search.Trim() is var query && (query.Length == 0 || name.Contains(query, StringComparison.OrdinalIgnoreCase));

    private void FavoritesList() {
        var shown = new List<int>();
        for(var i = 0; i < favorites.Count; i++) if(Matches(favorites[i].Name)) shown.Add(i);
        if(shown.Count == 0) return;
        Look.PanelHeading("收藏", FontAwesomeIcon.Star, ImGui.GetContentRegionAvail().X);
        if(!ImGui.BeginTable("##idlefavorites", 2, ImGuiTableFlags.SizingFixedFit)) return;
        ImGui.TableSetupColumn("a", ImGuiTableColumnFlags.WidthFixed, column);
        ImGui.TableSetupColumn("b", ImGuiTableColumnFlags.WidthFixed, column);
        var remove = -1;
        foreach(var i in shown) {
            var fav = favorites[i];
            ImGui.TableNextColumn();
            ImGui.PushID("fav" + i);
            if(Look.PanelChoice(fav.Name, column, worn.Is(fav), FavoriteIcon(fav))) {
                worn.Wear(fav);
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

    private void Grid(string label, int group) {
        var looks = IdleLooks.Value.Where(e => group == (e.Key >= 200 ? 2 : e.Key >= 100 || e.Key == 4 ? 1 : 0) && Matches(e.Value.Style.Name)).ToList();
        var none = group == 2 && Matches("无");
        if(looks.Count == 0 && !none) return;
        Look.PanelHeading(label, group == 1 ? FontAwesomeIcon.Sun : FontAwesomeIcon.TheaterMasks, ImGui.GetContentRegionAvail().X);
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

    // (left click: the expression - or, combined, the eyes'; right click, combined: the mouth's. Clicked again: unselected)
    private bool Choice(int id, FontAwesomeIcon icon, string name) {
        var eyesOn = id == 0 ? config.IdleFace == 0 && (!combine || config.IdleFaceMouth == 0) : config.IdleFace == id;
        var mouthOn = combine && id != 0 && config.IdleFaceMouth == id;
        ImGui.PushID(id);
        var clicked = mouthOn && !eyesOn
            ? Look.ActionButton(name, icon, name, new Vector2(column, ImGui.GetFrameHeight() * 1.14f), true,
                Look.Coral, Vector4.Lerp(Look.ActionBackground, Look.Coral, 0.42f))
            : Look.PanelChoice(name,column,eyesOn,icon);
        var rightClicked = combine && ImGui.IsItemClicked(ImGuiMouseButton.Right);
        ImGui.PopID();
        if(rightClicked) {
            var left = worn.Leave();
            Picking(() => config.IdleFaceMouth = (mouthOn && !left) || id == 0 ? 0 : id);
            return true;
        }
        if(!clicked) return false;
        worn.Leave();
        Picking(() => config.IdleFace = id == 0 || config.IdleFace == id ? 0 : id);
        return true;
    }

    // (a pick changed: the tongue out with an expression that's the tongue out, back in when there's none any more)
    private void Picking(Action pick) {
        var was = TongueStyleOn(config);
        pick();
        var now = TongueStyleOn(config);
        if(now && !was) config.IdleFaceTongue = true;
        else if(was && !now) config.IdleFaceTongue = false;
        if(IdleLookFor(config.IdleFace) == null && !(config.IdleFaceCombine && IdleLookFor(config.IdleFaceMouth) != null)) drool.StopPicking();
    }

    /// <summary>How strongly it's worn: one bar for the whole face, or each part its own.</summary>
    private void Blend() {
        if(!Fold("##idleblend", "表情混合", FontAwesomeIcon.SlidersH, ref blendOpen)) return;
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
        Look.IconText(draw, centre, linked ? FontAwesomeIcon.Link : FontAwesomeIcon.Unlink,
            over ? UiTheme.Text : linked ? UiTheme.Highlight : UiTheme.TextMuted, .95f);
        if(over) PluginTip.Text(linked ? "取消联动：分别调整上半脸、嘴部与脸颊。" : "联动：使用统一滑块调整整张脸的强度。");
        ImGui.SetCursorScreenPos(after);
        ImGui.Dummy(Vector2.Zero);
    }

    /// <summary>The tongue and the drool.</summary>
    private void Tongue() {
        // (on its heading: the tongue and drool as two small buttons - seen and switched folded too)
        var headToggles = 2 * (em * 1.24f) + gap;
        if(!Fold("##idletongue", "吐舌与口水", FontAwesomeIcon.Tint, ref tongueOpen, headToggles + gap, room => {
            var y = room.Y + em * .8f;
            var r = em * .62f;
            if(RoundToggle("##headtongue", new Vector2(room.X + r, y), config.IdleFaceTongue, TonguePink,
                config.IdleFaceTongue ? "吐舌：开" : "吐舌：关", (d, c, col) => TongueGlyph(d, c, .72f, col))) {
                config.IdleFaceTongue = !config.IdleFaceTongue;
                changed = true;
            }
            if(RoundToggle("##headdrool", new Vector2(room.X + 3 * r + gap, y), config.IdleFaceDrool, DroolBlue,
                config.IdleFaceDrool ? "口水：开" : "口水：关", (d, c, col) => Look.IconText(d, c, FontAwesomeIcon.Tint, col, .7f))) {
                config.IdleFaceDrool = !config.IdleFaceDrool;
                if(!config.IdleFaceDrool) drool.StopPicking();
                changed = true;
            }
        })) return;
        // (two big buttons: the tongue out, the drool)
        var big = new Vector2((width - gap) / 2, ImGui.GetFrameHeight() * 1.6f);
        var tongueOn = config.IdleFaceTongue;
        if(Look.ActionButton("##idlefacetongue", null, null, big, tongueOn, TonguePink, Vector4.Lerp(Look.ActionBackground, TonguePink, 0.42f))) {
            config.IdleFaceTongue = !tongueOn;
            changed = true;
        }
        TongueLabel(tongueOn);
        Outline(tongueOn);
        if(ImGui.IsItemHovered()) PluginTip.Text("即使闭唇表情也会张开嘴伸出舌头。");
        ImGui.SameLine();
        Drool(big);
        Slider("舌头上下",ref config.IdleFaceTongueLift,-TongueLiftMost,TongueLiftMost,0,false);
        Slider("舌头左右",ref config.IdleFaceTongueSide,-TongueLiftMost,TongueLiftMost,0,false);
    }

    /// <summary>The drool, its spot picked from the button's right end.</summary>
    private void Drool(Vector2 big) {
        var droolOn = config.IdleFaceDrool;
        var yours = fluidPick.FluidYours(config);
        var who = fluidPick.FluidPickWho(yours);
        var pickTongue = config.IdleFaceTongue;   // (the tongue out: its tip - else the lip)
        var picking = drool.PickingOn(who);
        var pickSize = new Vector2(big.Y, big.Y);
        var droolFill = Vector4.Lerp(Look.ActionBackground, DroolBlue, 0.42f);
        if(Look.ActionButton("##idlefacedrool", FontAwesomeIcon.Tint, "口水", droolOn ? big - new Vector2(pickSize.X, 0) : big, droolOn, DroolBlue, droolFill)) {
            config.IdleFaceDrool = !droolOn;
            if(!config.IdleFaceDrool) drool.StopPicking();
            changed = true;
        }
        if(ImGui.IsItemHovered()) PluginTip.Text("从嘴唇或伸出的舌尖滴落。");
        if(droolOn) {
            drool.Shown();
            ImGui.SameLine(0, 0);
            ImGui.BeginDisabled(who == 0);
            if(Look.ActionButton("##idledroolpick", picking ? FontAwesomeIcon.Times : FontAwesomeIcon.Crosshairs, null, pickSize, picking, DroolBlue, droolFill))
                drool.PickIdleDrool(who, pickTongue, yours);
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
                // (the spot back to as it comes)
                if(pickTongue) config.FaceTongueRest = SettingsDefaults.FaceTongueRest; else config.FaceLipRest = SettingsDefaults.FaceLipRest;
                drool.StopPicking();
                changed = true;
            }
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                PluginTip.Show(pickTongue ? "舌尖滴落" : "嘴唇滴落", picking ? "点击脸部以设置滴落起点。" : "设置滴落起点（吐舌时为舌尖，否则为嘴唇）。",
                    (picking ? "取消" : "选取位置", "左键"), ("重置位置", "右键"));
            // (one button, the two parts: a line between them)
            var pickMin = ImGui.GetItemRectMin();
            ImGui.GetWindowDrawList().AddLine(pickMin + new Vector2(0, 4 * UiScale), pickMin + new Vector2(0, pickSize.Y - 4 * UiScale), ImGui.GetColorU32(UiTheme.Separator), UiScale);
        } else Outline(false);
    }

    /// <summary>Reset, Restore, Export Pose.</summary>
    private void Buttons(bool anything) {
        var footer = (width-2*gap)/3;
        if(Look.ToolButton("重置",FontAwesomeIcon.Redo,footer,Look.PanelAccent,
            hint:"恢复混合强度、吐舌与口水设置，保留已选表情与共享附着点。")) Reset(false);
        Look.PanelOutline(false);
        ImGui.SameLine();
        if(Look.ToolButton("恢复默认",FontAwesomeIcon.Undo,footer,Look.Coral,
            hint:"清除待机表情并恢复默认设置，保留收藏与共享的 DPS 附着点。")) Reset(true);
        Look.PanelOutline(false);
        ImGui.SameLine();
        facePose.Watch();
        if(!anything) facePose.Show(false);
        ImGui.BeginDisabled(!anything || facePose.Busy);
        if(Look.ToolButton("导出姿势",FontAwesomeIcon.FileExport,footer,Look.Teal,
            hint:"将此表情保存为 .pose 文件，可在 Brio 或 Anamnesis 中作为表情载入。",active:facePose.Open)) facePose.Show(!facePose.Open);
        Look.PanelOutline(facePose.Open);
        ImGui.EndDisabled();
    }

    /// <summary>Export Pose: the moment of it, held on the face as the slider goes over it.</summary>
    private void Moment() {
        var frames = facePose.Frames;
        ImGui.Spacing();
        var step = ImGui.GetFrameHeight();
        var at = Math.Clamp(facePose.Frame,0,Math.Max(0,frames-1));
        ImGui.BeginDisabled(frames == 0);
        if(Look.ToolButton("上一帧##posestep",FontAwesomeIcon.ChevronLeft,step,Look.PanelAccent,true,"上一帧")) at = Math.Max(0,at-1);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(width-2*(step+gap));
        var number = at+1;
        if(ImGui.SliderInt("##poseframe",ref number,1,Math.Max(1,frames),frames == 0 ? "请让脸部进入画面" : $"第 %d / {frames} 帧",ImGuiSliderFlags.AlwaysClamp)) at = number-1;
        ImGui.SameLine();
        if(Look.ToolButton("下一帧##posestep",FontAwesomeIcon.ChevronRight,step,Look.PanelAccent,true,"下一帧")) at = Math.Min(Math.Max(0,frames-1),at+1);
        facePose.Hold(at);
        var pair = (width-gap)/2;
        if(Look.ToolButton("保存 .pose",FontAwesomeIcon.Save,pair,Look.Teal)) facePose.Export(CurrentName());
        Look.PanelOutline(false);
        ImGui.EndDisabled();
        ImGui.SameLine();
        if(Look.ToolButton("取消",FontAwesomeIcon.Times,pair,Look.Coral)) facePose.Show(false);
        Look.PanelOutline(false);
    }

    private void Reset(bool clear) {
        worn.Forget();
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
        drool.StopPicking();
        changed = true;
    }

    private void Slider(string title, ref float value, float min, float max, float initial, bool percent, float indent = 0) {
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
        if(Look.ToolButton("重置",FontAwesomeIcon.Redo,ImGui.GetFrameHeight(),Look.PanelAccent,true)) {
            value = initial;
            changed = true;
        }
        ImGui.PopID();
    }

    // (a section heading as the others - icon, name, line - that folds what's under it away)
    // (reserve: room left of the arrow for small buttons of its own - drawn by extras, given that room's top-left)
    private bool Fold(string id, string text, FontAwesomeIcon icon, ref bool open, float reserve = 0, Action<Vector2>? extras = null) => Look.PanelFold(id, text, icon, ref open, width, reserve, extras);

    // (a small round on / off button: an icon, no text - its tooltip says what it is)
    private bool RoundToggle(string id, Vector2 centre, bool on, Vector4 colour, string tip, Action<ImDrawListPtr, Vector2, Vector4> glyph) {
        var r = em * .62f;
        ImGui.SetCursorScreenPos(centre - new Vector2(r));
        var clicked = ImGui.InvisibleButton(id, new Vector2(2 * r));
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var fill = on ? UiTheme.Mix(UiTheme.TileBg, colour, 0.42f) : over ? Look.ActionHover(false) : Look.ActionBackground;
        draw.AddCircleFilled(centre, r, ImGui.GetColorU32(fill), 20);
        draw.AddCircle(centre, r, ImGui.GetColorU32(on ? colour : over ? UiTheme.BorderActive : UiTheme.Border), 20, UiScale);
        glyph(draw, centre, on ? UiTheme.OnAccent : over ? UiTheme.Text : colour);
        if(over) PluginTip.Text(tip);
        return clicked;
    }

    // (the tongue button's label: a tongue drawn - the icons have it only on a face - and its name)
    private void TongueLabel(bool lit) {
        var min = ImGui.GetItemRectMin();
        var size = ImGui.GetItemRectSize();
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var label = ImGui.CalcTextSize("吐舌");
        var w = em * .62f;
        var centre = min + size / 2;
        var at = centre - new Vector2((label.X + w + 6 * UiScale) / 2, 0);
        TongueGlyph(draw, at + new Vector2(w / 2, 0), 1f, lit ? UiTheme.OnAccent : hovered ? UiTheme.Text : TonguePink);
        draw.AddText(new Vector2(at.X + w + 6 * UiScale, centre.Y - label.Y / 2), ImGui.GetColorU32(lit ? UiTheme.OnAccent : hovered ? UiTheme.Text : UiTheme.TextSoft), "吐舌");
    }

    // (a tongue, drawn: the icons only have it on a face)
    private void TongueGlyph(ImDrawListPtr draw, Vector2 centre, float scale, Vector4 colour) {
        var w = em * .62f * scale;
        var h = em * .78f * scale;
        draw.AddRectFilled(centre - new Vector2(w / 2, h / 2), centre + new Vector2(w / 2, h / 2), ImGui.GetColorU32(colour), w / 2, ImDrawFlags.RoundCornersBottom);
        draw.AddLine(centre + new Vector2(0, -h / 2), centre + new Vector2(0, h * .1f), ImGui.GetColorU32(new Vector4(0, 0, 0, .45f)), 1.3f * UiScale * scale);
    }

    private string CurrentName() {
        var eyes = IdleLookFor(config.IdleFace);
        if(!config.IdleFaceCombine) return eyes?.Style.Name ?? "无表情";
        var mouth = IdleLookFor(config.IdleFaceMouth);
        if(eyes != null && mouth != null) return eyes == mouth ? eyes.Style.Name : eyes.Style.Name + " + " + mouth.Style.Name;
        return eyes != null ? eyes.Style.Name + "（眼部）" : mouth != null ? mouth.Style.Name + "（嘴部）" : "无表情";
    }

    private static string Describe(IdleFacePreset fav) {
        var eyes = IdleLookFor(fav.Face)?.Style.Name;
        var mouth = fav.Combine ? IdleLookFor(fav.Mouth)?.Style.Name : null;
        var what = !fav.Combine ? eyes ?? "无表情"
            : eyes != null && mouth != null ? (eyes == mouth ? eyes : $"眼部：{eyes}\n嘴部：{mouth}")
            : eyes != null ? $"眼部：{eyes}" : mouth != null ? $"嘴部：{mouth}" : "无表情";
        var extras = new List<string>();
        if(fav.Tongue) extras.Add("吐舌");
        if(fav.Drool) extras.Add("口水");
        return extras.Count > 0 ? what + "\n附加：" + string.Join("、", extras) + "。" : what;
    }
}

/// <summary>A saved idle face (Face window: Save) - the expression or two, the blend, the tongue and drool.</summary>
public sealed class IdleFacePreset {
    public string Name = string.Empty;
    public int Face, Mouth;
    public bool Combine, Linked;
    public float Strength = .8f, MouthStrength = .8f, CheekStrength = .8f, TongueLift, TongueSide;
    public bool Tongue, Drool;
    public IdleFacePreset Copy() => (IdleFacePreset)MemberwiseClone();
}
