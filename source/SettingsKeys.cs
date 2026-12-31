using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static GrabbySlappy.Look;
using Extra = GrabbySlappy.KeyList.Extra;
using Verb = GrabbySlappy.CommandTable.Verb;

namespace GrabbySlappy;

/// <summary>Draws themed keybind capture buttons, 6-group key settings, and right-click popups.</summary>
internal sealed class KeyBindings(Settings config, Keys keys, KeyConditions keyConditions, KissControls kissControls, Action save) {
    private static readonly string[] AllKeyGroups = { "手部", "身体", "同行", "手机", "玩具", "DPS" };
    private static readonly string[] SafeKeyGroups = { "手部", "身体", "同行", "手机", "玩具" };
    private static readonly string[] KeyModes = { "按住", "切换" };
    private int keyGroup;

    internal Keys Keys => keys;
    internal KissControls KissControls => kissControls;
    internal void Save() => save();

    internal void CaptureFromPopup() {
        if((keys.Capturing != 0 || keys.CaptureMouseGuard > 0) && keys.UpdateKeyCapture(config)) save();
    }

    internal void HeartBindPopup(int which) {
        var (name, command) = which switch {
            20 => ("单独高潮", CommandTable.Text(Verb.Cum)),
            21 => ("定向射精", CommandTable.Text(Verb.Aim)),
            _ => ("DPS 高潮", CommandTable.Text(Verb.Climax)),
        };
        ImGui.TextColored(Soft, name);
        ImGui.Separator();
        CaptureFromPopup();
        if(ImGui.BeginTable("##heartbindtable", 4, ImGuiTableFlags.SizingFixedFit)) {
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, 1);
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            var changed = which switch {
                20 => KeyRow(KeyList.Cum, "按键", "仅触发你自己的高潮。"),
                21 => KeyRow(KeyList.CumAim, "按键", "按下后点击要瞄准的目标位置。"),
                _ => KeyRow(KeyList.Climax, "按键", "触发你的高潮——在 DPS 中会逐步蓄力并加快同场所有人的节奏，其他人各自决定是否高潮。"),
            };
            ImGui.EndTable();
            if(changed) save();
        }
        ImGui.Spacing();
        ImGui.TextColored(Muted, "命令：");
        ImGui.SameLine();
        ImGui.TextUnformatted(command);
        ImGui.SameLine();
        if(ImGui.SmallButton("复制##heartbindcopy")) ImGui.SetClipboardText(command);
    }

    internal void BindPopup(string id, string name, KeyList.Row? key, string command, string keyTip = "") {
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##bind" + id);
        if(!PluginTip.BeginPopup("##bind" + id)) return;
        ImGui.TextColored(Soft, name);
        ImGui.Separator();
        CaptureFromPopup();
        if(key != null && ImGui.BeginTable("##bindtable" + id, 4, ImGuiTableFlags.SizingFixedFit)) {
            ImGui.TableSetupColumn("what", ImGuiTableColumnFlags.WidthFixed, 70 * Scale);
            ImGui.TableSetupColumn("key", ImGuiTableColumnFlags.WidthFixed, 170 * Scale);
            ImGui.TableSetupColumn("mode", ImGuiTableColumnFlags.WidthFixed, key == KeyList.LipKiss ? 70 * Scale : 1);
            ImGui.TableSetupColumn("clear", ImGuiTableColumnFlags.WidthFixed);
            var changed = KeyRow(key, "按键", keyTip);
            if(key == KeyList.LipKiss)
                changed |= KeyRow(KeyList.Kiss, "亲吻任意位置", "按住并用鼠标左键点击角色皮肤即可亲吻该位置（点击嘴部为唇吻）。\n中键滑动位置，手部锁定可保持不松开。\n切换模式：松开鼠标后仍继续亲吻，再按一次结束。");
            ImGui.EndTable();
            if(changed) save();
        } else ImGui.TextColored(Muted, "无可绑定的快捷键。");
        if(command.Length > 0) {
            ImGui.Spacing();
            ImGui.TextColored(Muted, "命令：");
            ImGui.SameLine();
            ImGui.TextUnformatted(command);
            ImGui.SameLine();
            if(ImGui.SmallButton("复制##bindcopy" + id)) ImGui.SetClipboardText(command);
        }
        if(key == KeyList.LipKiss) {
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.TextColored(Muted, "亲吻音效");
            kissControls.KissSoundChoice("p");
            ImGui.Spacing();
            if(kissControls.KissLipsButtons("p")) ImGui.CloseCurrentPopup();
        }
        PluginTip.EndPopup();
    }

    private readonly Dictionary<int, (int Combo, string Label)> bindingLabels = new();

    internal void BindingButton(int which, int key, float width) {
        var capturing = keys.Capturing == which;
        if(!bindingLabels.TryGetValue(which, out var cached) || cached.Combo != key)
            bindingLabels[which] = cached = (key, ComboLabel(key) + $"###Key{which}");
        var shown = capturing ? (keys.CapturingSoFar != 0 ? ComboLabel(keys.CapturingSoFar) + " + ..." : "请按下快捷键...（Esc 取消）") + $"###Key{which}" : cached.Label;
        if(ImGui.Button(shown, new Vector2(width, 0)) && keys.CaptureMouseGuard <= 0)
            keys.Capture(capturing ? 0 : which);
    }

    internal bool DrawKeys() {
        var changed = false;
        var adult = AdultOptions.AdultShown(config);
        if(keys.UpdateKeyCapture(config)) save();
        var s = UiTheme.Scale;

        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("显示按键状态提示");
            using var noteCard = UiTheme.Card("keyStatusNotes", config.PurpleTheme, 12f);
            bool Way(string label, Settings.NoteWays way, string tip) {
                var on = (config.StatusNoteWays & way) != 0;
                var hit = ImGui.Checkbox($"{label}##noteway{(int)way}", ref on);
                UiTheme.Hint(tip);
                if(hit) config.StatusNoteWays = on ? config.StatusNoteWays | way : config.StatusNoteWays & ~way;
                return hit;
            }
            changed |= Way("屏幕悬浮", Settings.NoteWays.OnScreen, "在游戏画面上显示已开启的模式与按键。可直接拖动到任意位置（或输入 /slappy move）。");
            ImGui.SameLine();
            changed |= Way("弹出通知", Settings.NoteWays.Toast, "通过 Dalamud 通知显示。仅勾选此项时，通知会一直保持直到模式结束。");
            ImGui.SameLine();
            changed |= Way("服务器信息栏", Settings.NoteWays.InfoBar, "在服务器信息栏显示锁定与镜像状态——点击即可切换该模式，灰色表示关闭。");
            if((config.StatusNoteWays & Settings.NoteWays.OnScreen) != 0) {
                ImGui.SameLine();
                changed |= ImGui.Checkbox("锁定位置##noteslocked", ref config.NotesLocked);
                UiTheme.Hint("将屏幕上的状态提示固定在当前位置。关闭后可随意拖动。");
            }
        }
        ImGui.Spacing();
        changed |= keyConditions.DrawKeyConditions(s);
        ImGui.Spacing();

        var groups = adult ? AllKeyGroups : SafeKeyGroups;
        if(keyGroup >= groups.Length) keyGroup = 0;
        UiTheme.Segments("keyGroups", groups, ref keyGroup);
        ImGui.Spacing();

        using var card = UiTheme.Card("keyBindings", config.PurpleTheme, 12f);
        var width = UiTheme.InnerAvailWidth;
        var left = ImGui.GetCursorPosX();
        var labelW = keyGroup switch {
            0 => ImGui.CalcTextSize("滑动手掌（手 / 嘴）").X,
            3 => ImGui.CalcTextSize("镜头瞄准（自拍）").X,
            _ => MathF.Max(96 * s, ImGui.CalcTextSize("停止所有玩具").X),
        };
        var actionW = ImGui.CalcTextSize("重置").X + 12 * s;
        var modeW = keyGroup switch {
            0 => ImGui.GetFrameHeight() + ImGui.CalcTextSize("隐藏提示").X + 14 * s,
            1 => MathF.Max(ImGui.CalcTextSize("按住切换").X + 28 * s, MathF.Min(145 * s, width * 0.26f)),
            _ => 0f,
        };
        var gap = Math.Clamp(width * 0.03f, 8 * s, 18 * s);
        var keyW = MathF.Max(140 * s, width - labelW - actionW - 2 * gap - (modeW > 0 ? modeW + gap : 0));
        var first = true;

        void At(float x) {
            ImGui.SameLine();
            ImGui.SetCursorPosX(left + x);
        }

        bool Row(KeyList.Row binding, string label, string tip, bool hideTick = false) {
            var edited = false;
            var which = binding.Number;
            ref var key = ref binding.Field(config);
            if(!first) {
                var p = ImGui.GetCursorScreenPos();
                ImGui.GetWindowDrawList().AddLine(p, p + new Vector2(width, 0), ImGui.GetColorU32(UiTheme.Border));
                ImGui.Dummy(new Vector2(width, s));
            }
            first = false;
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            UiTheme.Hint(tip);

            var defaultKey = binding.Field(SettingsDefaults);
            var clearAction = binding.Clearable && key != 0;
            var resetAction = !clearAction && defaultKey != 0 && key != defaultKey;
            var showAction = clearAction || resetAction;
            var hasMode = binding.Toggle != null;
            var hasOption = hasMode || hideTick;
            At(labelW + gap);
            DrawKeyCaps(binding, key, keyW);
            if(hasOption) {
                At(labelW + keyW + 2 * gap);
                if(binding.Toggle is { } modeFn) {
                    ref var toggle = ref modeFn(config);
                    var mode = toggle ? 1 : 0;
                    ImGui.BeginGroup();
                    if(UiTheme.Segments($"keyMode{which}", KeyModes, ref mode, MathF.Min(modeW, width))) {
                        toggle = mode == 1;
                        edited = true;
                    }
                    ImGui.EndGroup();
                    UiTheme.Hint(binding == KeyList.Kiss
                        ? "按住：松开鼠标后亲吻结束。切换：松开鼠标后仍保持——再按一下该键结束。点击可切换模式。"
                        : "按住：键按住时生效。切换：按一次开、再按一次关。点击可切换模式。");
                } else if(binding == KeyList.HandLock) edited |= ImGui.Checkbox($"隐藏提示##hidenote{which}", ref config.HideLockNote);
                else if(binding == KeyList.UpDownMirror) edited |= ImGui.Checkbox($"隐藏提示##hidenote{which}", ref config.HideMirrorNote);
            }
            if(showAction) {
                At(width - actionW);
                if(KeyAction(which, clearAction, actionW)) {
                    if(keys.Capturing == which) keys.Capture(0);
                    key = clearAction ? 0 : defaultKey;
                    edited = true;
                }
            }
            return edited;
        }

        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(4f * s), MathF.Max(3f * s, MathF.Round((26f * s - ImGui.GetTextLineHeight()) * 0.5f))));
        switch(keyGroup) {
            case 0:
                changed |= Row(KeyList.LeftHand, "左手（抓取/拍打）", "按住抓取键时：用你的左手。");
                changed |= Row(KeyList.RightHand, "右手（抓取/拍打）", "按住抓取键时：用你的右手。");
                changed |= Row(KeyList.Slide, "滑动手掌（手 / 嘴）", "按住时：放在身体上的手——或你的嘴——会跟着鼠标在皮肤上滑动。");
                changed |= Row(KeyList.Grab, "抓取 / 拍打", "按住它并点击身体：轻点是拍打，按住是抓住并拉扯。\n按住时：中键移动手掌，按住另一只手的按键并拖动可移动手肘。\n已固定的手：按住此键拖动手肘。");
                changed |= Row(KeyList.Group, "双手抓取", "用它代替抓取键：同时抓两侧（两瓣臀部、两胸）。");
                changed |= Row(KeyList.HandLock, "手部锁定", "按一下：松开鼠标后手仍然抓着。\n再按一下：抓取松开（牵手和牵引绳保留——“全部松开”会一并结束）。", hideTick: true);
                changed |= Row(KeyList.UpDownMirror, "上下镜像", "双手抓取时一侧向上、另一侧向下。", hideTick: true);
                changed |= Row(KeyList.LetGo, "全部松开", "全部松开：你的手、牵引绳（回到手中）、与任何人的同行关系——\n并且从配对玩家的牵引绳上脱离。也可用 /slappy stop");
                break;
            case 1:
                changed |= Row(KeyList.Kiss, "亲吻", "按住它并用左键按住某人的皮肤：嘴唇会贴过去（对着嘴：就是亲嘴）。\n中键可平移；手部锁定能让嘴唇留在那里。无论亲吻模式是否开启。\n切换模式：松开鼠标后亲吻仍保持——再按一下该键结束。");
                changed |= Row(KeyList.LipKiss, "目标唇吻", "按住：直接亲吻目标的嘴唇——无需点击（没有目标时：离你最近的人）。松开：吻结束。\n切换模式：按一次开始亲吻，再按一次结束。无论亲吻模式是否开启。");
                changed |= Row(KeyList.Hug, "拥抱", "从你站的位置伸臂抱住目标。再按一次：松开。（/slappy hug）");
                changed |= Row(KeyList.Crouch, "俯身下蹲", "按住它并滚动滚轮：一档一档地蹲下去，再滚回来站起。");
                if(adult) changed |= Row(KeyList.Undress, "脱衣", "手放在某人身上时：你最后放的那只手所在部位的衣服会被脱掉\n（头、上衣、手套、下装、鞋）——通过 Glamourer 完成；脱掉后变成什么在齿轮按钮的“脱衣”页里设置。对配对玩家会先征求同意，并且由对方的游戏执行。\n对自己：立即生效。/slappy redress 可全部穿回。");
                break;
            case 2:
                changed |= Row(KeyList.HoldHands, "牵手", "你的目标（5 米内）：牵起对方的手；对着已经牵着的人：松手。\n手里拿着牵引绳：改为把绳子扣在对方身上。");
                changed |= Row(KeyList.Carry, "抱起", "目标：抱起——或放下。");
                changed |= Row(KeyList.TailDrag, "牵尾拖动", "目标：一只手抓住对方的尾巴，走动时牵着尾巴拖走对方——或松手。（/slappy tail）");
                changed |= Row(KeyList.Leash, "牵引绳", "牵引绳菜单。");
                break;
            case 3:
                changed |= Row(KeyList.PhoneAim, "镜头瞄准（自拍）", "自拍模式：按住它并转动视角——手机停在原位，仅转动镜头朝向\n（向下倾可拍全身）。松开后保持当前朝向；轻按一下恢复对准脸部。");
                break;
            case 4:
                changed |= Row(KeyList.ToysStop, "停止所有玩具", "立即停止所有玩具并关闭玩具功能（齿轮设置中的“玩具”页）。\n不受其他按键的职业、界面布局或拔刀条件限制——仅在文本框（含聊天框）打字时不触发。\n“玩具”页里的停止按钮与 /slappy toys stop 随时可用。");
                break;
            case 5:
                changed |= Row(KeyList.Climax, "DPS 高潮", "同大心形按钮：在 DPS 中让同场所有人一起高潮，否则只让自己高潮。（/slappy dps climax）");
                changed |= Row(KeyList.Cum, "单独高潮", "同心形按钮的「高潮」：仅自己高潮。（/slappy cum）");
                changed |= Row(KeyList.CumAim, "定向射精", "同心形按钮的「定向射精」：随后点击要射向的位置。（/slappy cum aim）");
                changed |= Row(KeyList.Milk, "挤奶", "手抓在胸部上时按住（自己或他人的均可）：挤压并挤出乳汁，松开停止。\n仅对被抓住的那一侧生效，且需对方在「液体」设置中开启乳汁。");
                changed |= Row(KeyList.ToyMotion, "玩具动作", "玩具箱：手中握持的玩具在最近部位自动进出。");
                break;
        }
        ImGui.PopStyleVar();
        return changed;
    }

    private static bool KeyAction(int which, bool clearable, float width) {
        ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Violet);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiTheme.AccentSoft);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiTheme.AccentSoft);
        var pressed = ImGui.Button((clearable ? "清除" : "重置") + $"##keyAction{which}", new Vector2(width, 0));
        ImGui.PopStyleColor(4);
        return pressed;
    }

    internal void DrawKeyCaps(KeyList.Row binding, int key, float width) {
        var which = binding.Number;
        var capturing = keys.Capturing == which;
        var shown = capturing ? (keys.CapturingSoFar != 0 ? ComboLabel(keys.CapturingSoFar) + " + ..." : "请按键...（Esc：取消）")
            : key == 0 ? "未绑定" : ComboLabel(key);
        var companion = binding.With switch {
            Extra.Grab => "抓取",
            Extra.Target => "目标",
            Extra.LeftHand => ComboLabel(config.LeftHandKey),
            Extra.Wheel => "滚轮",
            _ => "",
        };
        var prefix = binding.With is Extra.Grab or Extra.Target;
        var s = UiTheme.Scale;
        var gap = 6 * s;
        var space = width - ImGui.CalcTextSize("+").X - 2 * gap;
        var companionW = companion.Length == 0 ? 0 : Math.Clamp(space - ImGui.CalcTextSize(shown).X - 12 * s,
            MathF.Min(space / 2, ImGui.CalcTextSize(companion).X), space / 2);
        var keyW = companion.Length == 0 ? width : space - companionW;

        void FixedPart() {
            var pos = ImGui.GetCursorScreenPos();
            var size = new Vector2(companionW, ImGui.GetFrameHeight());
            var text = ImGui.CalcTextSize(companion);
            ImGui.Dummy(size);
            var draw = ImGui.GetWindowDrawList();
            draw.PushClipRect(pos, pos + size, true);
            draw.AddText(pos + new Vector2(MathF.Max(0, (size.X - text.X) / 2), (size.Y - text.Y) / 2), ImGui.GetColorU32(UiTheme.TextMuted), companion);
            draw.PopClipRect();
            if(text.X > size.X) UiTheme.Hint(companion);
        }
        void Plus() {
            ImGui.SameLine(0, gap);
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(UiTheme.TextMuted, "+");
            ImGui.SameLine(0, gap);
        }
        if(prefix) { FixedPart(); Plus(); }
        var btnPos = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var btnH = MathF.Round(ImGui.GetFrameHeight());
        var btnSize = new Vector2(MathF.Round(keyW), btnH);
        if(ImGui.InvisibleButton($"###Key{which}", btnSize) && keys.CaptureMouseGuard <= 0)
            keys.Capture(capturing ? 0 : which);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var draw = ImGui.GetWindowDrawList();
        var bg = capturing ? UiTheme.Accent : down ? UiTheme.AccentSoft : hovered ? UiTheme.TileHover : UiTheme.TileBg;
        var border = capturing ? Vector4.Zero : hovered ? UiTheme.BorderActive : UiTheme.BorderSubtle;
        var ink = capturing ? UiTheme.OnAccent : hovered ? UiTheme.Text : UiTheme.Highlight;
        var drawPos = down ? btnPos + new Vector2(0, 1f) : btnPos;
        UiTheme.DrawBevelBox(draw, drawPos, drawPos + btnSize, bg, border, UiTheme.ControlRounding, down, shadow: true, hovered: hovered);
        if(capturing) UiTheme.DrawGlowBorder(draw, drawPos, drawPos + btnSize, 0.85f, UiTheme.ControlRounding);
        var text = ImGui.CalcTextSize(shown);
        draw.PushClipRect(drawPos + new Vector2(3f, 0f), drawPos + btnSize - new Vector2(3f, 0f), true);
        draw.AddText(UiTheme.Snap(drawPos + (btnSize - text) * 0.5f), ImGui.GetColorU32(ink), shown);
        draw.PopClipRect();
        UiTheme.Hint(capturing ? shown + "\nEsc 取消" : shown + "\n点击重新绑定");
        if(!prefix && companion.Length > 0) { Plus(); FixedPart(); }
    }

    private bool KeyRow(KeyList.Row binding, string label, string tip) {
        var which = binding.Number;
        ref var key = ref binding.Field(config);
        var changed = false;
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        if(ImGui.IsItemHovered()) PluginTip.Text(tip);
        ImGui.TableNextColumn();
        var after = binding.With is Extra.Wheel or Extra.LeftHand;
        var keyWidth = after ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
        if(binding.With is Extra.Grab or Extra.Target) {
            var half = (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2;
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Grab ? "抓取" : "目标") + $"###with{which}", new Vector2(half, 0));
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            keyWidth = -1;
        }
        BindingButton(which, key, keyWidth);
        if(after) {
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("+");
            ImGui.SameLine();
            ImGui.BeginDisabled();
            ImGui.Button((binding.With == Extra.Wheel ? "滚轮" : ComboLabel(config.LeftHandKey)) + $"###with{which}", new Vector2(-1, 0));
            ImGui.EndDisabled();
        }
        ImGui.TableNextColumn();
        if(binding.Toggle is { } mode) {
            ref var toggle = ref mode(config);
            if(ImGui.Button((toggle ? "切换" : "按住") + $"###Mode{which}", new Vector2(-1, 0))) { toggle = !toggle; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(binding == KeyList.Kiss
                ? "按住：松开鼠标结束亲吻。切换：亲吻保持到再次按键。点击切换。"
                : "按住：按住期间生效。切换：按一次开启，再按一次关闭。点击切换。");
        }
        ImGui.TableNextColumn();
        if(binding.Clearable && key != 0) {
            if(ImGui.SmallButton($"清除##clear{which}")) { key = 0; changed = true; }
        }
        else if(binding.Field(SettingsDefaults) is var start and not 0 && key != start && ImGui.SmallButton($"重置##reset{which}")) { key = start; changed = true; }
        return changed;
    }
}

internal sealed partial class Keys {
    private int keysDrawnFrame;
    internal int CapturingSoFar { get; private set; }
    internal int CaptureCancelledFrame { get; private set; } = -1;

    internal bool UpdateKeyCapture(Settings target) {
        if(keysDrawnFrame == ImGui.GetFrameCount()) return false;
        keysDrawnFrame = ImGui.GetFrameCount();
        CaptureGuardTick();
        if(Capturing == 0) { CapturingSoFar = 0; return false; }

        var (done, cancelled, combo) = CaptureCombo();
        CapturingSoFar = combo;
        if(!done) return false;
        var which = Capturing;
        Capture(0);
        CapturingSoFar = 0;
        if(cancelled) { CaptureCancelledFrame = ImGui.GetFrameCount(); return false; }
        var binding = KeyList.For(which);
        binding.Field(target) = combo;
        return true;
    }
}
