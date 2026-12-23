using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace GrabbySlappy;

// The Toys window: a hand and what's in it, the toys, then the picked one's look and how it moves - laid out as Signs and Face
// are.
public sealed partial class Plugin {
    internal ToyboxWindow? toyboxWindow;

    /// <summary>A panel's slider: its name at the left, the reset at the right (right-clicking the slider too).
    /// <paramref name="done"/>: let go of, or reset - worth saving.</summary>
    private static bool PanelSlider(string title, ref float value, float min, float max, float initial, string format, string? about, float width, ref bool done) {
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

    private static float PanelLabelWidth => 6.6f * ImGui.GetFontSize();

    private static void PanelLabel(string title) {
        var start = ImGui.GetCursorPosX();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(title);
        ImGui.SameLine(start + PanelLabelWidth);
    }

    private static bool PanelReset() {
        ImGui.SameLine();
        return UiTheme.ToolButton("panel_reset", FontAwesomeIcon.Redo, "重置", ImGui.GetFrameHeight());
    }

    internal sealed class ToyboxWindow : ZoomWindow {
        private static readonly string[] SideNames = { "左", "右" };
        // (each hand's label: with nothing in it, then with each toy)
        private static readonly string[][] HandLabels = Array.ConvertAll(SideNames, side => {
            var all = new string[ToyKinds + 1];
            all[0] = side + "：空手";
            for(var k = 0; k < ToyKinds; k++) all[k + 1] = $"{side}：{Toys[k].Name}";
            return all;
        });

        private int hand = 1;             // (the one a picked toy goes in)
        private bool colourDirty;

        public ToyboxWindow(Plugin plugin) : base(plugin, "玩具（实验性）###GrabbySlappyToybox", ImGuiWindowFlags.NoCollapse,
            FontAwesomeIcon.BoxOpen, defaultSize: new Vector2(440, 620), minSize: new Vector2(360, 420)) { }

        protected override void DrawBody() {
            var p = plugin;
            var config = p.config;
            if(SelfLalafell) { ImGui.TextColored(UiTheme.TextMuted, "不适用于拉拉菲尔族。"); return; }
            if(!config.DpsOn) { ImGui.TextColored(UiTheme.TextMuted, "开启 DPS 后即可使用玩具。"); return; }
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = MathF.Max(220f * UiScale, MathF.Floor(ImGui.GetContentRegionAvail().X));
            var column = MathF.Floor((width - gap) / 2f);
            var btnH = ImGui.GetFrameHeight() * 1.18f;
            var save = false;

            // ---- the hands: which one a toy goes in, and what's in each
            var big = new Vector2(column, ImGui.GetFrameHeight() * 1.55f);
            for(var side = 0; side < 2; side++) {
                if(side == 1) ImGui.SameLine();
                var held = p.toyInHand[side];
                if(SettingsWindow.ActionTile(side == 0 ? "toyleft" : "toyright", side == 0 ? FontAwesomeIcon.HandPointLeft : FontAwesomeIcon.HandPointRight,
                    HandLabels[side][held + 1], big, hand == side, UiTheme.Highlight, UiTheme.Accent)) {
                    hand = side;
                    if(held >= 0) p.toyPicked = held;
                }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right) && held >= 0) p.HoldToy(held, side);
                if(!ImGui.IsItemHovered()) continue;
                if(held < 0) PluginTip.Show(ToyHandNames[side], "在下方选择要拿起的玩具。", ("选择这只手", "左键"));
                else PluginTip.Show(ToyHandNames[side], "拖动手部即可移动。\n可以手动推进，或启用下方自动动作。", ("选择这只手", "左键"), ("放下", "右键"));
            }

            // ---- the toys
            DrawSubSectionHeading("玩具", FontAwesomeIcon.BoxOpen, width);
            var cell = new Vector2(column, btnH);
            var shown = 0;
            for(var k = 0; k < ToyKinds; k++) {
                bool inLeft = p.toyInHand[0] == k, inRight = p.toyInHand[1] == k;
                if(ToyHidden(k) && !inLeft && !inRight) continue;
                if(shown++ % 2 == 1) ImGui.SameLine();
                ImGui.PushID(k);
                var here = p.toyInHand[hand] == k;
                if(SettingsWindow.ActionTile($"toy_{k}", null, Toys[k].Name, cell, here, UiTheme.Highlight, UiTheme.Accent)) { p.toyPicked = k; p.HoldToy(k, hand); }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { p.toyPicked = k; p.HoldToy(k, 1 - hand); }
                if(ImGui.IsItemHovered())
                    PluginTip.Show(Toys[k].Name, null, (here ? "放下" : hand == 0 ? "左手拿起" : "右手拿起", "左键"),
                        (p.toyInHand[1 - hand] == k ? "从另一只手放下" : "另一只手拿起", "右键"));
                // (its colours at the left, the hands it's in at the right - room for both kept beside the name)
                var draw = ImGui.GetWindowDrawList();
                Vector2 min = ImGui.GetItemRectMin(), max = ImGui.GetItemRectMax();
                var dot = new Vector2(min.X + .95f * em, (min.Y + max.Y) / 2);
                draw.AddCircleFilled(dot, .40f * em, ImGui.GetColorU32(new Vector4(p.ToyColor(k), 1)), 20);
                draw.AddCircleFilled(dot, .17f * em, ImGui.GetColorU32(new Vector4(p.ToyAccent(k), 1)), 16);
                draw.AddCircle(dot, .40f * em, ImGui.GetColorU32(UiTheme.Border), 20);
                if(inLeft || inRight) {
                    var label = inLeft && inRight ? "左 右" : inLeft ? "左" : "右";
                    var size = ImGui.CalcTextSize(label);
                    draw.AddText(new Vector2(max.X - .6f * em - size.X, dot.Y - size.Y / 2), ImGui.GetColorU32(UiTheme.Text), label);
                }
                ImGui.PopID();
            }

            // ---- the one picked: its colours and size - the wand's buzz
            var kind = Math.Clamp(p.toyPicked, 0, ToyKinds - 1);
            if(ToyHidden(kind) && p.toyInHand[0] != kind && p.toyInHand[1] != kind) kind = p.toyPicked = 0;
            var picked = Toys[kind];
            var wand = picked.Form == ToyForm.Wand;
            ImGui.PushID(100 + kind);
            DrawSubSectionHeading(picked.Name, FontAwesomeIcon.PaintBrush, width);
            PanelLabel("颜色");
            save |= Swatch(kind, false, "主体");
            ImGui.SameLine(0, em);
            save |= Swatch(kind, true, picked.AccentName);
            if(wand) {
                var size = p.ToyLength(kind);
                if(PanelSlider("大小", ref size, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) { p.SetToyScale(kind, size, false); p.SetToyScale(kind, size, true); }
                var vibe = config.ToyVibe;
                if(PanelSlider("震动", ref vibe, 0f, 2f, SettingsDefaults.ToyVibe, vibe <= .001f ? "关" : "%.2f", "按摩棒的震动强度。", width, ref save)) config.ToyVibe = vibe;
                // (your own body trembling with a toy on it - the wand, a pair's, the toy remote's: My toys' setting)
                var tremble = config.RemoteToyShake ? Math.Clamp(config.RemoteToyShakeStrength, 0f, 3f) * 100f : 0f;
                if(PanelSlider("身体颤抖", ref tremble, 0f, 300f, SettingsDefaults.RemoteToyShake ? SettingsDefaults.RemoteToyShakeStrength * 100f : 0f,
                    tremble < .5f ? "关" : "%.0f%%", "身上接触玩具时的身体颤抖幅度。\n与玩具遥控共用此设置。", width, ref save)) {
                    config.RemoteToyShake = tremble >= .5f;
                    if(config.RemoteToyShake) config.RemoteToyShakeStrength = Math.Clamp(tremble / 100f, 0f, 3f);
                }
            } else {
                var length = p.ToyLength(kind);
                if(PanelSlider("长度", ref length, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) p.SetToyScale(kind, length, false);
                var thick = p.ToyWidth(kind);
                if(PanelSlider("粗细", ref thick, .5f, 4f, picked.Size, "%.2fx", null, width, ref save)) p.SetToyScale(kind, thick, true);
            }
            ImGui.PopID();

            // ---- how it goes in and out: on or off, its key (pressed on and off, or held), the strokes
            DrawSubSectionHeading("动作", FontAwesomeIcon.Running, width);
            var strokes = false;
            foreach(var held in p.toyInHand) strokes |= held >= 0 && Toys[held].Form != ToyForm.Wand;
            var on = p.ToyMotionOn;
            ImGui.BeginDisabled(!strokes && !on);
            if(SettingsWindow.ActionTile("toy_motion_toggle", on ? FontAwesomeIcon.Pause : FontAwesomeIcon.Play, on ? "停止" : "开始", new Vector2(column, btnH), on, UiTheme.Highlight, UiTheme.Accent)) p.ToggleToyMotion();
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                PluginTip.Text(strokes ? "自动在范围内最近的部位抽插：自己、允许的配对玩家或 NPC。\n拖动手部调整角度与深度，旋转手部可弯曲玩具。" : p.HoldingToys ? "按摩棒没有抽插动作，直接贴在角色身上即可。" : "请先拿起一个玩具。");
            ImGui.SameLine();
            if(SettingsWindow.ActionTile("toy_key_mode", FontAwesomeIcon.Keyboard, config.ToyMotionToggle ? "按键：切换" : "按键：按住", new Vector2(column, btnH), false, UiTheme.Highlight, UiTheme.Accent)) { config.ToyMotionToggle = !config.ToyMotionToggle; save = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("按住：按住快捷键时运行。\n切换：按一次开启，再按一次停止。");
            PanelLabel("快捷键");
            p.settingsWindow.DrawKeyCaps(24, config.ToyMotionKey, width - PanelLabelWidth - ImGui.GetFrameHeight() - gap);
            ImGui.SameLine();
            ImGui.BeginDisabled(config.ToyMotionKey == 0);
            if(UiTheme.ToolButton("toy_clear_key", FontAwesomeIcon.Times, "清除快捷键", ImGui.GetFrameHeight())) {
                p.CancelCapture();
                config.ToyMotionKey = 0;
                p.NoteCombos();
                save = true;
            }
            ImGui.EndDisabled();
            if(p.CapturingKey == 24 || p.CaptureMouseGuard > 0) p.settingsWindow.UpdateKeyCapture(config);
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
                if(ImGui.IsItemHovered()) PluginTip.Show("深度", "每次抽插的抽出与深入范围。\n前后拖动手部会同时平移两端。", ("调整数值", "左键拖动"), ("恢复默认", "右键"));
                ImGui.PushID("depth");
                if(PanelReset() || reset) { (config.ToyDepthMin, config.ToyDepth) = (SettingsDefaults.ToyDepthMin, SettingsDefaults.ToyDepth); save = true; }
                ImGui.PopID();
            }

            // ---- the hand's place, and all of it put away
            ImGui.Spacing();
            var now = p.toyInHand[hand];
            ImGui.BeginDisabled(now < 0);
            if(UiTheme.SoftButton("toy_reset_pos", "重置位置", FontAwesomeIcon.Redo, column, btnH)) p.ResetToyHand(now, hand);
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(hand == 0 ? "将左手恢复到默认位置。" : "将右手恢复到默认位置。");
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(!p.HoldingToys);
            if(UiTheme.SoftButton("toy_put_away", "全部放下", FontAwesomeIcon.HandPaper, column, btnH, danger: true)) p.toyInHand[0] = p.toyInHand[1] = -1;
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("放下双手拿着的所有玩具。");
            ImGui.EndDisabled();

            if(colourDirty && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) { colourDirty = false; save = true; }
            if(save) p.Save();
        }

        /// <summary>One of a toy's two colours: clicked, the ones to pick from.</summary>
        private bool Swatch(int kind, bool accent, string name) {
            var p = plugin;
            var id = accent ? "##accent" : "##main";
            var popup = accent ? "##accentcolours" : "##maincolours";
            var size = new Vector2(ImGui.GetFrameHeight());
            var clicked = ImGui.ColorButton(id, new Vector4(accent ? p.ToyAccent(kind) : p.ToyColor(kind), 1), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoDragDrop, size);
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
            var p = plugin;
            var scale = UiScale;
            var now = accent ? p.ToyAccent(kind) : p.ToyColor(kind);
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
                    p.SetToyColor(kind, colour, accent);
                    changed = true;
                }
                ImGui.PopID();
                if(ImGui.IsItemHovered()) PluginTip.Text(name);
                // (the one it is: a white line round it, a dark one inside - seen on any colour)
                if(Vector3.Distance(colour, now) >= .01f) continue;
                var draw = ImGui.GetWindowDrawList();
                draw.AddRect(at + new Vector2(scale), at + size - new Vector2(scale), ImGui.GetColorU32(new Vector4(0, 0, 0, .7f)), 0, 0, scale);
                draw.AddRect(at - new Vector2(scale), at + size + new Vector2(scale), ImGui.GetColorU32(UiTheme.Highlight), 0, 0, 1.5f * scale);
            }
            ImGui.SameLine(0, 8 * scale);
            var custom = ImGuiComponents.ColorPickerWithPalette(accent ? 2 : 1, "自定义颜色", new Vector4(now, 1), ImGuiColorEditFlags.NoAlpha);
            var picked = new Vector3(custom.X, custom.Y, custom.Z);
            if(Vector3.Distance(picked, now) > .001f) { p.SetToyColor(kind, picked, accent); colourDirty = true; }
            ImGui.SameLine();
            if(UiTheme.ToolButton("toy_color_reset", FontAwesomeIcon.Redo, "重置颜色", ImGui.GetFrameHeight())) { p.SetToyColor(kind, fallback, accent); changed = true; }
            ImGui.PopID();
            return changed;
        }
    }
}
