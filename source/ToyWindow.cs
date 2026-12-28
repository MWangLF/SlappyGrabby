using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>Shared ImGui slider, label, and reset-button helpers for uniform plugin control panels.</summary>
internal static class ToyPanel {
    /// <summary>A panel's slider: its name at the left, the reset at the right (right-clicking the slider too).
    /// <paramref name="done"/>: let go of, or reset - worth saving.</summary>
    internal static bool PanelSlider(string title, ref float value, float min, float max, float initial, string format, string? about, float width, ref bool done) {
        var em = ImGui.GetFontSize();
        ImGui.PushID(title);
        PanelLabel(title);
        ImGui.SetNextItemWidth(width - PanelLabelWidth - ImGui.GetFrameHeight() - ImGui.GetStyle().ItemSpacing.X);
        var number = float.IsFinite(value) ? Math.Clamp(value, min, max) : initial;
        var changed = ImGui.SliderFloat("##level", ref number, min, max, format, ImGuiSliderFlags.AlwaysClamp);
        done |= ImGui.IsItemDeactivatedAfterEdit();
        var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
        if(ImGui.IsItemHovered()) PluginTip.Show(title, about, ("调整数值", "左键"), ("恢复默认", "右键"));
        reset |= PanelReset();
        if(reset) number = initial;
        done |= reset;
        ImGui.PopID();
        if(!changed && !reset) return false;
        value = number;
        return true;
    }

    internal static float PanelLabelWidth => 6.6f * ImGui.GetFontSize();

    internal static void PanelLabel(string title) {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(title);
        ImGui.SameLine(PanelLabelWidth + ImGui.GetStyle().WindowPadding.X);
    }

    internal static bool PanelReset() {
        ImGui.SameLine();
        return Look.ToolButton("重置", FontAwesomeIcon.Redo, ImGui.GetFrameHeight(), Look.PanelAccent, true);
    }
}

// The Toys window: a hand and what's in it, the toys, then the picked one's look and how it moves - laid out as Signs and Face
// are.
internal sealed class ToyboxWindow : ZoomWindow {
    private readonly Settings config;
    private readonly Action Save;
    private readonly Toybox box;
    private readonly ToyPosing posing;
    private readonly HandleScreen handleScreen;
    private readonly MouseOwner mouseOwner;
    private readonly HandleGhost handleGhost;
    private readonly Grabbing grabbing;
    private readonly Keys keys;
    private readonly KeyBindings bindings;
    private readonly Window remote;                 // (the toy remote's)
    private int toyPicked;                          // (the Toybox: the toy whose colours and size are shown)

    private static readonly string[] SideNames = { "左", "右" };
    // (each hand's label: with nothing in it, then with each toy)
    private static readonly string[][] HandLabels = Array.ConvertAll(SideNames, side => {
        var all = new string[ToyCount + 1];
        all[0] = side + "：空手";
        for(var k = 0; k < ToyCount; k++) all[k + 1] = $"{side}: {Toys[k].Name}";
        return all;
    });

    private int hand = 1;             // (the one a picked toy goes in)
    private bool colourDirty;

    internal ToyboxWindow(Settings config, Action Save, Toybox box, ToyPosing posing, HandleScreen handleScreen, MouseOwner mouseOwner, HandleGhost handleGhost, Grabbing grabbing, Keys keys, KeyBindings bindings, Window remote)
        : base("玩具（实验性）###GrabbySlappyToybox", ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize) {
        this.config = config;
        this.Save = Save;
        this.box = box;
        this.posing = posing;
        this.handleScreen = handleScreen;
        this.mouseOwner = mouseOwner;
        this.handleGhost = handleGhost;
        this.grabbing = grabbing;
        this.keys = keys;
        this.bindings = bindings;
        this.remote = remote;
    }

    protected override void DrawBody() {
        if(SelfLalafell) { ImGui.TextDisabled("不适用于拉拉菲尔族。"); return; }
        if(!config.DpsOn) { ImGui.TextDisabled("请先启用 DPS 再使用玩具。"); return; }
        var em = ImGui.GetFontSize();
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var column = MathF.Max(11.6f * em, ImGui.CalcTextSize("右：双头阳具").X + 3 * em);
        var width = 2 * column + gap;
        var save = false;

        // ---- the hands: which one a toy goes in, and what's in each
        var big = new Vector2(column, ImGui.GetFrameHeight() * 1.6f);
        for(var side = 0; side < 2; side++) {
            if(side == 1) ImGui.SameLine();
            var held = box.HeldIn(side);
            if(Look.ActionButton(side == 0 ? "##toyleft" : "##toyright", side == 0 ? FontAwesomeIcon.HandPointLeft : FontAwesomeIcon.HandPointRight,
                HandLabels[side][held + 1], big, hand == side, Look.PanelAccent, Look.PanelSelection)) {
                hand = side;
                if(held >= 0) toyPicked = held;
            }
            Look.PanelOutline(hand == side);
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right) && held >= 0) box.Hold(held, side);
            if(!ImGui.IsItemHovered()) continue;
            if(held < 0) PluginTip.Show(ToyHandNames[side], "从下方挑选一个玩具。", ("选择这只手", "左键"));
            else PluginTip.Show(ToyHandNames[side], "拖动手部即可移动。\n可以手动推进，或启用下方自动动作。", ("选择这只手", "左键"), ("全部放下", "右键"));
        }

        // ---- the toys
        Look.PanelHeading("玩具", FontAwesomeIcon.BoxOpen, width);
        var cell = new Vector2(column, ImGui.GetFrameHeight() * 1.14f);
        var shown = 0;
        for(var k = 0; k < ToyCount; k++) {
            bool inLeft = box.HeldIn(0) == k, inRight = box.HeldIn(1) == k;
            if(ToyHidden(k) && !inLeft && !inRight) continue;
            if(shown++ % 2 == 1) ImGui.SameLine();
            ImGui.PushID(k);
            var here = box.HeldIn(hand) == k;
            if(Look.ActionButton("##toy", null, Toys[k].Name, cell, here, Look.PanelAccent, Look.PanelSelection)) { toyPicked = k; box.Hold(k, hand); }
            Look.PanelOutline(here);
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { toyPicked = k; box.Hold(k, 1 - hand); }
            if(ImGui.IsItemHovered())
                PluginTip.Show(Toys[k].Name, null, (here ? "全部放下" : hand == 0 ? "左手拿起" : "右手拿起", "左键"),
                    (box.HeldIn(1 - hand) == k ? "从另一只手放下" : "另一只手拿起", "右键"));
            // (its colours at the left, the hands it's in at the right - room for both kept beside the name)
            var draw = ImGui.GetWindowDrawList();
            Vector2 min = ImGui.GetItemRectMin(), max = ImGui.GetItemRectMax();
            var dot = new Vector2(min.X + .95f * em, (min.Y + max.Y) / 2);
            draw.AddCircleFilled(dot, .40f * em, ImGui.GetColorU32(new Vector4(box.ToyColor(k), 1)), 20);
            draw.AddCircleFilled(dot, .17f * em, ImGui.GetColorU32(new Vector4(box.ToyAccent(k), 1)), 16);
            draw.AddCircle(dot, .40f * em, ImGui.GetColorU32(UiTheme.Border), 20);
            if(inLeft || inRight) {
                var label = inLeft && inRight ? "左 右" : inLeft ? "左" : "右";
                var size = ImGui.CalcTextSize(label);
                draw.AddText(new Vector2(max.X - .6f * em - size.X, dot.Y - size.Y / 2), ImGui.GetColorU32(here ? UiTheme.OnAccent : UiTheme.Highlight), label);
            }
            ImGui.PopID();
        }

        // ---- the toy remote: its own window (a DPS way - gone with 18+ options out of sight)
        if(AdultOptions.AdultShown(config)) {
            if(Look.PanelChoice("玩具遥控", width, remote.IsOpen, FontAwesomeIcon.MobileAlt)) remote.Toggle();
            Look.PanelOutline(remote.IsOpen);
            if(ImGui.IsItemHovered()) PluginTip.Text("用手机遥控配对玩家的玩具，或配置你自己的玩具供对方遥控。\n也可使用 /slappy remote。");
        }

        // ---- the one picked: its colours and size - the wand's buzz
        var kind = Math.Clamp(toyPicked, 0, ToyCount - 1);
        if(ToyHidden(kind) && box.HeldIn(0) != kind && box.HeldIn(1) != kind) kind = toyPicked = 0;
        var picked = Toys[kind];
        var wand = picked.Form == ToyForm.Wand;
        ImGui.PushID(100 + kind);
        Look.PanelHeading(picked.Name, FontAwesomeIcon.PaintBrush, width);
        PanelLabel("颜色");
        save |= Swatch(kind, false, "主体");
        ImGui.SameLine(0, em);
        save |= Swatch(kind, true, picked.AccentName);
        if(wand) {
            var size = box.ToyLength(kind);
            if(PanelSlider("大小", ref size, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) { box.SetToyScale(kind, size, false); box.SetToyScale(kind, size, true); }
            var vibe = config.ToyVibe;
            if(PanelSlider("震动", ref vibe, 0f, 2f, SettingsDefaults.ToyVibe, vibe <= .001f ? "关" : "%.2f", "震动强度。", width, ref save)) config.ToyVibe = vibe;
            // (your own body trembling with a toy on it - the wand, a pair's, the toy remote's: My toys' setting)
            var tremble = config.RemoteToyShake ? Math.Clamp(config.RemoteToyShakeStrength, 0f, 3f) * 100f : 0f;
            if(PanelSlider("身体颤抖", ref tremble, 0f, 300f, SettingsDefaults.RemoteToyShake ? SettingsDefaults.RemoteToyShakeStrength * 100f : 0f,
                tremble < .5f ? "关" : "%.0f%%", "使用玩具时身体的颤抖幅度。\n与远程玩具遥控共用此设置。", width, ref save)) {
                config.RemoteToyShake = tremble >= .5f;
                if(config.RemoteToyShake) config.RemoteToyShakeStrength = Math.Clamp(tremble / 100f, 0f, 3f);
            }
        } else {
            var length = box.ToyLength(kind);
            if(PanelSlider("长度", ref length, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) box.SetToyScale(kind, length, false);
            var thick = box.ToyWidth(kind);
            if(PanelSlider("粗细", ref thick, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) box.SetToyScale(kind, thick, true);
        }
        ImGui.PopID();

        // ---- how it goes in and out: on or off, its key (pressed on and off, or held), the strokes
        Look.PanelHeading("动作", FontAwesomeIcon.Running, width);
        var strokes = false;
        foreach(var held in box.Hands) strokes |= held >= 0 && Toys[held].Form != ToyForm.Wand;
        var on = box.MotionOn;
        ImGui.BeginDisabled(!strokes && !on);
        if(Look.PanelChoice(on ? "停止" : "开始", column, on, on ? FontAwesomeIcon.Pause : FontAwesomeIcon.Play)) box.ToggleToyMotion();
        Look.PanelOutline(on);
        ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            PluginTip.Text(strokes ? "自动抽插范围内最近的穴位（自己、已授权的配对玩家或 NPC）。\n拖动手部可调整角度与深度，旋转可弯曲玩具。" : box.Holds ? "按摩棒不会抽插，直接贴近目标即可。" : "请先拿起一个玩具。");
        ImGui.SameLine();
        if(Look.PanelChoice(config.ToyMotionToggle ? "按键：切换" : "按键：按住", column, false, FontAwesomeIcon.Keyboard)) { config.ToyMotionToggle = !config.ToyMotionToggle; save = true; }
        Look.PanelOutline(false);
        if(ImGui.IsItemHovered()) PluginTip.Text("按住：按住按键期间运行。\n切换：按一次开始，再按一次停止。");
        PanelLabel("快捷键");
        bindings.BindingButton(24, config.ToyMotionKey, width - PanelLabelWidth - ImGui.GetFrameHeight() - gap);
        ImGui.SameLine();
        ImGui.BeginDisabled(config.ToyMotionKey == 0);
        if(Look.ToolButton("清除快捷键", FontAwesomeIcon.Times, ImGui.GetFrameHeight(), Look.PanelAccent, true)) {
            keys.Cancel();
            config.ToyMotionKey = 0;
            keys.NoteCombos();
            save = true;
        }
        ImGui.EndDisabled();
        if((keys.Capturing == 24 || keys.CaptureMouseGuard > 0) && keys.UpdateKeyCapture(config)) Save();
        if(!wand || strokes) {
            PanelLabel("节奏模式");
            ImGui.SetNextItemWidth(width - PanelLabelWidth - ImGui.GetFrameHeight() - gap);
            var pattern = Math.Clamp(config.ToyPattern, 0, ToyPatternNames.Length - 1);
            var opened = ImGui.BeginCombo("##toypattern", ToyPatternNames[pattern]);
            if(opened) {
                for(var i = 0; i < ToyPatternNames.Length; i++) {
                    if(ImGui.Selectable(ToyPatternNames[i], i == pattern)) { config.ToyPattern = i; save = true; }
                    if(ImGui.IsItemHovered()) PluginTip.Text(ToyPatternTips[i]);
                }
                ImGui.EndCombo();
            } else if(ImGui.IsItemHovered()) PluginTip.Text(ToyPatternTips[pattern]);
            ImGui.PushID("pattern");
            if(PanelReset()) { config.ToyPattern = SettingsDefaults.ToyPattern; save = true; }
            ImGui.PopID();
            PanelSlider("速度", ref config.ToySpeed, 5f, 150f, SettingsDefaults.ToySpeed, "%.0f 次/分", null, width, ref save);
            float shallow = config.ToyDepthMin, deep = config.ToyDepth;
            PanelLabel("深度");
            ImGui.SetNextItemWidth(width - PanelLabelWidth - ImGui.GetFrameHeight() - gap - ImGui.GetStyle().ItemInnerSpacing.X);   // (it's that much wider than told)
            if(ImGui.DragFloatRange2("##toydepth", ref shallow, ref deep, .005f, 0f, 1f, "浅 %.2f", "深 %.2f", ImGuiSliderFlags.AlwaysClamp)) {
                config.ToyDepthMin = Math.Clamp(MathF.Min(shallow, deep), 0f, 1f);
                config.ToyDepth = Math.Clamp(MathF.Max(deep, .05f), .05f, 1f);
            }
            save |= ImGui.IsItemDeactivatedAfterEdit();
            var reset = ImGui.IsItemClicked(ImGuiMouseButton.Right);
            if(ImGui.IsItemHovered()) PluginTip.Show("深度", "抽插的最小与最大深度。\n拖近或推远手部会同时平移两者。", ("调整数值", "左键拖动"), ("恢复默认", "右键"));
            ImGui.PushID("depth");
            if(PanelReset() || reset) { (config.ToyDepthMin, config.ToyDepth) = (SettingsDefaults.ToyDepthMin, SettingsDefaults.ToyDepth); save = true; }
            ImGui.PopID();
        }

        // ---- the hand's place, and all of it put away
        ImGui.Spacing();
        var now = box.HeldIn(hand);
        ImGui.BeginDisabled(now < 0);
        if(Look.ToolButton("重置位置", FontAwesomeIcon.Redo, column, Look.PanelAccent, hint: hand == 0 ? "将左手重置到默认位置。" : "将右手重置到默认位置。")) box.ResetToyHand(now, hand);
        Look.PanelOutline(false);
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(!box.Holds);
        if(Look.ToolButton("全部放下", FontAwesomeIcon.HandPaper, column, Look.Coral, hint: "放下双手的玩具。")) box.PutAway();
        Look.PanelOutline(false);
        ImGui.EndDisabled();

        if(colourDirty && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) { colourDirty = false; save = true; }
        if(save) Save();
    }

    /// <summary>One of a toy's two colours: clicked, the ones to pick from.</summary>
    private bool Swatch(int kind, bool accent, string name) {
        var id = accent ? "##accent" : "##main";
        var popup = accent ? "##accentcolours" : "##maincolours";
        var size = new Vector2(ImGui.GetFrameHeight());
        var clicked = ImGui.ColorButton(id, new Vector4(accent ? box.ToyAccent(kind) : box.ToyColor(kind), 1), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoDragDrop, size);
        var over = ImGui.IsItemHovered();
        ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
        ImGui.TextUnformatted(name);
        clicked |= ImGui.IsItemClicked();
        if(over || ImGui.IsItemHovered()) PluginTip.Action("更改颜色");
        if(clicked) ImGui.OpenPopup(popup);
        if(!PluginTip.BeginPopup(popup)) return false;
        var changed = ColourRow(name, kind, accent, accent ? Toys[kind].Accent : Toys[kind].Color);
        PluginTip.EndPopup();
        return changed;
    }

    // (skin tones, pinks and a few more - and any colour at all in Dalamud's own picker)
    private static readonly (string Name, Vector3 Colour)[] Presets = {
        ("苍白", new(0.96f, 0.84f, 0.76f)), ("白皙", new(0.92f, 0.74f, 0.62f)), ("小麦", new(0.80f, 0.58f, 0.42f)),
        ("棕色", new(0.58f, 0.38f, 0.25f)), ("深棕", new(0.33f, 0.21f, 0.14f)),
        ("浅粉", new(1f, 0.76f, 0.83f)), ("粉色", new(1f, 0.46f, 0.68f)), ("玫粉", new(1f, 0.18f, 0.55f)),
        ("紫色", new(0.58f, 0.38f, 0.92f)), ("蓝色", new(0.30f, 0.55f, 0.95f)), ("黑色", new(0.07f, 0.07f, 0.08f)), ("白色", new(0.94f, 0.94f, 0.95f)),
    };

    private bool ColourRow(string label, int kind, bool accent, Vector3 fallback) {
        var scale = UiScale;
        var now = accent ? box.ToyAccent(kind) : box.ToyColor(kind);
        var changed = false;
        ImGui.PushID(accent ? "accent" : "main");
        ImGui.TextUnformatted(label);
        var size = new Vector2(ImGui.GetFrameHeight());
        for(var i = 0; i < Presets.Length; i++) {
            if(i > 0) ImGui.SameLine(0, 3 * scale);
            var (name, colour) = Presets[i];
            var at = ImGui.GetCursorScreenPos();
            ImGui.PushID(i);
            if(ImGui.ColorButton("##preset", new Vector4(colour, 1), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoPicker, size)) {
                box.SetToyColor(kind, colour, accent);
                changed = true;
            }
            ImGui.PopID();
            if(ImGui.IsItemHovered()) PluginTip.Text(name);
            // (the one it is: a white line round it, a dark one inside - seen on any colour)
            if(Vector3.Distance(colour, now) >= .01f) continue;
            var draw = ImGui.GetWindowDrawList();
            draw.AddRect(at + new Vector2(scale), at + size - new Vector2(scale), ImGui.GetColorU32(new Vector4(0, 0, 0, .7f)), 0, 0, scale);
            draw.AddRect(at - new Vector2(scale), at + size + new Vector2(scale), ImGui.GetColorU32(Look.PanelAccent), 0, 0, 1.5f * scale);
        }
        ImGui.SameLine(0, 8 * scale);
        var custom = ImGuiComponents.ColorPickerWithPalette(accent ? 2 : 1, "自定义颜色", new Vector4(now, 1), ImGuiColorEditFlags.NoAlpha);
        var picked = new Vector3(custom.X, custom.Y, custom.Z);
        if(Vector3.Distance(picked, now) > .001f) { box.SetToyColor(kind, picked, accent); colourDirty = true; }
        ImGui.SameLine();
        if(Look.ToolButton("重置", FontAwesomeIcon.Redo, ImGui.GetFrameHeight(), Look.PanelAccent, true, "重置颜色")) { box.SetToyColor(kind, fallback, accent); changed = true; }
        ImGui.PopID();
        return changed;
    }

    // ---------------------------------------------------------------- the hand's handles (yours, while the Toybox is open - gone once Motion's on)

    internal void DrawToyGizmos() {
        if(!IsOpen || GameGui.GameUiHidden || SelfActor() is not { } me ||
           !Root(me.Address, out var rootAt, out var rootTurn, out var rootScale)) {
            mouseOwner.End(MouseOwner.Kind.Toy);
            return;
        }
        var io = ImGui.GetIO();
        var scale = UiScale;
        var anyHeld = false;
        for(var side = 0; side < 2; side++) {
            var kind = box.HeldIn(side);
            if(kind < 0 || posing.HandleOf(me.Address, side) is not { } run || renderFrame - run.GizmoFrame > 3 || run.GizmoLength < 0.001f) continue;
            var frame = Quaternion.Normalize(rootTurn * run.GizmoHeading);
            var edit = box.MyToyEdit(kind, side);
            var handAt = rootAt + Vector3.Transform(run.GizmoAt * rootScale, rootTurn);
            anyHeld |= Handle(side, handAt, 22f * scale, 0xFF40D8FF);

            bool Handle(int s, Vector3 world, float radius, uint lit) {
                if(!GameGui.WorldToScreen(world, out var screen)) return false;
                var handle = new MouseOwner.Handle(MouseOwner.Kind.Toy, me.Address, s);
                var mine = mouseOwner.Owns(handle);
                // (the hand itself lit, the preview on - else a circle; either only while the mouse is near)
                var off = Vector2.Distance(io.MousePos, screen) - radius;
                var ownHand = handleGhost.HandleReady(me.Address, s, PosePart.Hand) && handleGhost.MouseOffHand(me.Address, s, io.MousePos, out off);
                var circle = !ownHand || !handleGhost.HandleSeen(me.Address, s, PosePart.Hand);
                if(!mine && off > 50 * scale) return false;
                if(ownHand) {
                    handleGhost.LightHandle(me.Address, s, PosePart.Hand, off, off <= 3 * scale, mine);
                    if(!mine && off > 3 * scale && !circle) return false;
                }
                // (what takes the mouse: under it, on the hand)
                ImGui.SetNextWindowPos((ownHand && (mine || off <= 3 * scale) ? io.MousePos : screen) - new Vector2(radius), ImGuiCond.Always);
                ImGui.SetNextWindowSize(new Vector2(radius * 2), ImGuiCond.Always);
                UiTheme.PinToMainViewport();
                ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
                var flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings |
                            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking;
                var held = false;
                var hovered = false;
                if(ImGui.Begin($"##toygizmo{s}", flags) && mouseOwner.Allows(handle)) {
                    ImGui.InvisibleButton("##handle", new Vector2(radius * 2), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
                    hovered = ImGui.IsItemHovered();
                    if(ImGui.IsItemActivated() && mouseOwner.TryTake(handle, right: !ImGui.IsMouseClicked(ImGuiMouseButton.Left))) mine = true;
                    held = ImGui.IsItemActive() && mine;
                    if(hovered || held) {
                        mouseOwner.BlockGrab();
                        if(run.DepthSpan > 0f) PluginTip.Show("握持玩具的手", "拖动可调整角度，拉近或推远可调整深度。", ("移动", "左键拖动"), ("弯曲", "右键拖动"), ("翻滚", "Shift + 右键"), ("深度", "滚轮"));
                        else PluginTip.Show("握持玩具的手", "可以手动推进，或点击「开始」启用自动动作。", ("移动", "左键拖动"), ("旋转", "右键拖动"), ("翻滚", "Shift + 右键"), ("拉近/推远", "滚轮"));
                    }
                    if(held && io.MouseDelta != Vector2.Zero) {
                        // (taken from where the hand really is, and the arm going by itself from now on)
                        var first = mouseOwner.TakeFirstMove(handle);
                        edit = edit with { Move = first ? posing.TakenMove(me.Address, s, edit.Move) : edit.Move, Elbow = Vector3.Zero };
                        if(!mouseOwner.Right) {
                            if(handleScreen.ScreenMove(world, io.MouseDelta, out var move)) MoveToyHand(run, kind, s, edit, move, rootTurn, rootScale, first);
                        } else if(handleScreen.ScreenWays(world, out var right, out var down)) {
                            var camRight = Vector3.Normalize(right);
                            var sight = Vector3.Normalize(Vector3.Cross(right, down));
                            var up = Vector3.Transform(Vector3.UnitY, frame);
                            var degrees = MathF.PI / 180 * 0.45f;
                            var turn = io.KeyShift
                                ? Quaternion.CreateFromAxisAngle(sight, io.MouseDelta.X * degrees)
                                : Quaternion.CreateFromAxisAngle(up, io.MouseDelta.X * degrees) * Quaternion.CreateFromAxisAngle(camRight, io.MouseDelta.Y * degrees);
                            var inBody = Quaternion.Inverse(frame) * turn * frame;
                            box.SetMyToyEdit(kind, s, edit with { Turn = Quaternion.Normalize(inBody * edit.Turn) });
                        }
                    } else if(hovered && io.MouseWheel != 0 && CameraPosition(out var camera) && (world - camera).LengthSquared() > 1e-6f) {
                        if(run.DepthSpan > 0f) (config.ToyDepthMin, config.ToyDepth) = ShiftDepth(config.ToyDepthMin, config.ToyDepth, io.MouseWheel * 0.04f);
                        else MoveToyHand(run, kind, s, edit with { Move = posing.TakenMove(me.Address, s, edit.Move), Elbow = Vector3.Zero }, Vector3.Normalize(world - camera) * (io.MouseWheel * 0.02f), rootTurn, rootScale, true);
                        Save();
                    }
                }
                ImGui.End();
                ImGui.PopStyleVar();
                if(!circle) return held;
                var draw = ImGui.GetForegroundDrawList();
                draw.AddCircleFilled(screen, radius, held ? (lit & 0x00FFFFFFu) | 0x70000000u : hovered ? 0x50FFFFFFu : 0x30FFFFFFu);
                draw.AddCircle(screen, radius, held || hovered ? lit : 0xE0FFFFFFu, 0, 2.5f * scale);
                return held;
            }
        }
        if(!anyHeld) mouseOwner.End(MouseOwner.Kind.Toy);
        // (the elbows: once no hand's under the mouse)
        for(var side = 0; side < 2; side++) {
            var kind = box.HeldIn(side);
            if(kind < 0 || posing.HandleOf(me.Address, side) is not { } run) continue;
            var edit = box.MyToyEdit(kind, side);
            if(grabbing.ElbowHandle("toy", me.Address, side, run.Joints, edit.Swing, false, out var swing)) box.SetMyToyEdit(kind, side, edit with { Swing = swing, Elbow = Vector3.Zero });
        }
    }

    /// <summary>A toy's hand moved (world). In motion: round the spot - and nearer it or further off, the strokes deeper or
    /// shallower, as wide as they are.</summary>
    private void MoveToyHand(ToyPosing.Handle run, int kind, int side, SignEditData edit, Vector3 move, Quaternion rootTurn, Vector3 rootScale, bool first) {
        if(run.DepthSpan > 0f) {
            // (from where the motion has the hand: the same line to the spot as where it was put, only nearer - what's dragged is
            // what moves)
            if(first) edit = edit with { Move = edit.Move + Vector3.Transform(run.GripNow - run.GripHeld, Quaternion.Inverse(run.GizmoHeading)) / MathF.Max(run.GizmoLength, 0.001f) };
            var inModel = Vector3.Transform(move, Quaternion.Inverse(rootTurn)) / rootScale;
            var nearer = Vector3.Dot(inModel, run.Approach);
            (config.ToyDepthMin, config.ToyDepth) = ShiftDepth(config.ToyDepthMin, config.ToyDepth, nearer / run.DepthSpan);
            move -= Vector3.Transform(run.Approach * nearer * rootScale, rootTurn);
        }
        box.SetMyToyEdit(kind, side, edit with { Move = edit.Move + ToyInBody(run, move, rootTurn, rootScale) });
    }

    private static Vector3 ToyInBody(ToyPosing.Handle run, Vector3 worldMove, Quaternion rootTurn, Vector3 rootScale) {
        var model = Vector3.Transform(worldMove, Quaternion.Inverse(rootTurn)) / rootScale;
        return Vector3.Transform(model, Quaternion.Inverse(run.GizmoHeading)) / MathF.Max(run.GizmoLength, 0.001f);
    }
}
