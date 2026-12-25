using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

public sealed partial class Plugin {
    internal sealed partial class SettingsWindow {
        private static readonly string[] KeyGroups = { "手部", "身体", "同行", "手机", "玩具", "DPS" };
        private static readonly string[] KeyModes = { "按住", "切换" };
        private int keyGroup;

        // Settings and the introduction share these cards. BindPopup still owns a four-column table.
        internal bool DrawKeys(Settings config) {
            TickKeyCapture();
            var changed = false;
            // (where the hand lock and mirror hands status shows: on screen, toast, server info bar)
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
            changed |= plugin.DrawKeyConditions(Scale);
            ImGui.Spacing();
            UiTheme.Segments("keyGroups", KeyGroups, ref keyGroup);
            ImGui.Spacing();

            var s = Scale;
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
            var compact = false;
            var first = true;
            var none = false;

            void At(float x) {
                ImGui.SameLine();
                ImGui.SetCursorPosX(left + x);
            }

            bool Row(int which, string label, ref int key, bool clearable, bool hasMode, ref bool toggle, string tip) {
                var edited = false;
                if(!first) {
                    var p = ImGui.GetCursorScreenPos();
                    ImGui.GetWindowDrawList().AddLine(p, p + new Vector2(width, 0), ImGui.GetColorU32(UiTheme.Border));
                    ImGui.Dummy(new Vector2(width, s));
                }
                first = false;
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(label);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
                var reset = clearable ? 0 : KeyDefault(which);
                var showAction = key != reset && (clearable || reset != 0);
                if(compact && showAction) {
                    if(width >= ImGui.CalcTextSize(label).X + actionW + gap) At(width - actionW);
                    if(KeyAction(which, clearable, actionW)) {
                        if(plugin.CapturingKey == which) { plugin.CancelCapture(); capturingSoFar = 0; }
                        key = reset;
                        edited = true;
                    }
                }

                var hasOption = hasMode || which is 3 or 4;
                var beside = !compact || width >= 170 * s + gap + modeW;
                if(!compact) At(labelW + gap);
                DrawKeyCaps(which, key, compact ? width - (hasOption && beside ? gap + modeW : 0) : keyW);
                if(hasOption) {
                    if(beside) At(compact ? width - modeW : labelW + keyW + 2 * gap);
                    if(hasMode) {
                        var mode = toggle ? 1 : 0;
                        ImGui.BeginGroup();
                        if(UiTheme.Segments($"keyMode{which}", KeyModes, ref mode, MathF.Min(modeW, width))) {
                            toggle = mode == 1;
                            edited = true;
                        }
                        ImGui.EndGroup();
                        if(ImGui.IsItemHovered()) ImGui.SetTooltip(which == 8
                            ? "按住：松开鼠标后亲吻结束。切换：松开鼠标后仍保持——再按一下该键结束。点击可切换模式。"
                            : "按住：键按住时生效。切换：按一次开、再按一次关。点击可切换模式。");
                    } else if(which == 3) edited |= HideNoteTick(3, ref config.HideLockNote);
                    else edited |= HideNoteTick(4, ref config.HideMirrorNote);
                }
                if(!compact && showAction) {
                    At(width - actionW);
                    if(KeyAction(which, clearable, actionW)) {
                        if(plugin.CapturingKey == which) { plugin.CancelCapture(); capturingSoFar = 0; }
                        key = reset;
                        edited = true;
                    }
                }
                return edited;
            }

            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(MathF.Round(4f * s), MathF.Max(3f * s, MathF.Round((26f * s - ImGui.GetTextLineHeight()) * 0.5f))));
            switch(keyGroup) {
                case 0:
                    changed |= Row(10, "左手（抓取/拍打）", ref config.LeftHandKey, false, false, ref none, "按住抓取键时：用你的左手。");
                    changed |= Row(11, "右手（抓取/拍打）", ref config.RightHandKey, false, false, ref none, "按住抓取键时：用你的右手。");
                    changed |= Row(12, "滑动手掌（手 / 嘴）", ref config.SlideKey, false, false, ref none, "按住时：放在身体上的手——或你的嘴——会跟着鼠标在皮肤上滑动。");
                    changed |= Row(1, "抓取 / 拍打", ref config.Key, false, false, ref none, "按住它并点击身体：轻点是拍打，按住是抓住并拉扯。\n按住时：中键移动手掌，按住另一只手的按键并拖动可移动手肘。\n已固定的手：按住此键拖动手肘。");
                    changed |= Row(2, "双手抓取", ref config.GroupKey, false, false, ref none, "用它代替抓取键：同时抓两侧（两瓣臀部、两胸）。");
                    changed |= Row(3, "手部锁定", ref config.HandLockKey, true, false, ref none, "按一下：松开鼠标后手仍然抓着。\n再按一下：抓取松开（牵手和牵引绳保留——“全部松开”会一并结束）。");
                    changed |= Row(4, "上下镜像", ref config.UpDownMirrorKey, true, false, ref none, "双手抓取时一侧向上、另一侧向下。");
                    changed |= Row(6, "全部松开", ref config.LetGoKey, true, false, ref none, "全部松开：你的手、牵引绳（回到手中）、与任何人的同行关系——\n并且从配对玩家的牵引绳上脱离。也可用 /slappy stop");
                    break;
                case 1:
                    changed |= Row(8, "亲吻", ref config.KissKey, true, true, ref config.KissToggle, "按住它并用左键按住某人的皮肤：嘴唇会贴过去（对着嘴：就是亲嘴）。\n中键可平移；手部锁定能让嘴唇留在那里。无论亲吻模式是否开启。\n切换模式：松开鼠标后亲吻仍保持——再按一下该键结束。");
                    changed |= Row(15, "目标唇吻", ref config.LipKissKey, true, true, ref config.LipKissToggle, "按住：直接亲吻目标的嘴唇——无需点击（没有目标时：离你最近的人）。松开：吻结束。\n切换模式：按一次开始亲吻，再按一次结束。无论亲吻模式是否开启。");
                    changed |= Row(16, "拥抱", ref config.HugKey, true, false, ref none, "从你站的位置伸臂抱住目标。再按一次：松开。（/slappy hug）");
                    changed |= Row(9, "俯身下蹲", ref config.CrouchKey, true, false, ref none, "按住它并滚动滚轮：一档一档地蹲下去，再滚回来站起。");
                    changed |= Row(7, "脱衣", ref config.UndressKey, true, false, ref none, "手放在某人身上时：你最后放的那只手所在部位的衣服会被脱掉\n（头、上衣、手套、下装、鞋）——通过 Glamourer 完成；脱掉后变成什么在齿轮按钮的“脱衣”页里设置。对配对玩家会先征求同意，并且由对方的游戏执行。\n对自己：立即生效。/slappy redress 可全部穿回。");
                    break;
                case 2:
                    changed |= Row(5, "牵手", ref config.HoldHandsKey, true, false, ref none, "你的目标（5 米内）：牵起对方的手；对着已经牵着的人：松手。\n手里拿着牵引绳：改为把绳子扣在对方身上。");
                    changed |= Row(13, "抱起", ref config.CarryKey, true, false, ref none, "目标：抱起——或放下。");
                    changed |= Row(23, "牵尾拖动", ref config.TailDragKey, true, false, ref none, "目标：一只手抓住对方的尾巴，走动时牵着尾巴拖走对方——或松手。（/slappy tail）");
                    changed |= Row(14, "牵引绳", ref config.LeashKey, true, false, ref none, "牵引绳菜单。");
                    break;
                case 3:
                    changed |= Row(18, "镜头瞄准（自拍）", ref config.PhoneAimKey, true, false, ref none, "自拍模式：按住它并转动视角——手机停在原位，仅转动镜头朝向\n（向下倾可拍全身）。松开后保持当前朝向；轻按一下恢复对准脸部。");
                    break;
                case 4:
                    changed |= Row(17, "停止所有玩具", ref config.ToysStopKey, true, false, ref none, "立即停止所有玩具并关闭玩具功能（齿轮设置中的“玩具”页）。\n不受其他按键的职业、界面布局或拔刀条件限制——仅在文本框（含聊天框）打字时不触发。\n“玩具”页里的停止按钮与 /slappy toys stop 随时可用。");
                    break;
                case 5:
                    changed |= Row(19, "DPS 高潮", ref config.ClimaxKey, true, false, ref none, "同大心形按钮：在 DPS 中让同场所有人一起高潮，否则只让自己高潮。（/slappy dps climax）");
                    changed |= Row(20, "单独高潮", ref config.CumKey, true, false, ref none, "同心形按钮的「高潮」：仅自己高潮。（/slappy cum）");
                    changed |= Row(21, "定向射精", ref config.CumAimKey, true, false, ref none, "同心形按钮的「定向射精」：随后点击要射向的位置。（/slappy cum aim）");
                    changed |= Row(22, "挤奶", ref config.MilkKey, true, false, ref none, "手抓在胸部上时按住（自己或他人的均可）：挤压并挤出乳汁，松开停止。\n仅对被抓住的那一侧生效，且需对方在「液体」设置中开启乳汁。");
                    changed |= Row(24, "玩具动作", ref config.ToyMotionKey, true, false, ref none, "玩具箱：手中握持的玩具在最近部位自动进出。");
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

        internal void DrawKeyCaps(int which, int key, float width) {
            var capturing = plugin.CapturingKey == which;
            var shown = capturing ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按键...（Esc：取消）")
                : key == 0 ? "未绑定" : Plugin.ComboLabel(key);
            var companion = which switch {
                7 => "抓取", 13 or 16 => "目标", 8 => Plugin.ComboLabel(plugin.config.LeftHandKey), 9 => "滚轮", _ => "",
            };
            var prefix = which is 7 or 13 or 16;
            var gap = 6 * Scale;
            var space = width - ImGui.CalcTextSize("+").X - 2 * gap;
            var companionW = companion.Length == 0 ? 0 : Math.Clamp(space - ImGui.CalcTextSize(shown).X - 12 * Scale,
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
                if(text.X > size.X && ImGui.IsItemHovered()) ImGui.SetTooltip(companion);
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
            if(ImGui.InvisibleButton($"###Key{which}", btnSize) && plugin.CaptureMouseGuard <= 0) {
                plugin.CancelCapture();
                capturingSoFar = 0;
                if(!capturing) plugin.CapturingKey = which;
            }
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

        private static int KeyDefault(int which) => which switch {
            1 => (int)Dalamud.Game.ClientState.Keys.VirtualKey.MENU, 2 => (int)Dalamud.Game.ClientState.Keys.VirtualKey.CONTROL,
            10 => 0x01, 11 => 0x02, 12 => 0x04, _ => 0,
        };

        private bool KeyRow(int which, string label, ref int key, bool clearable, bool hasMode, ref bool toggle, string tip) {
            var changed = false;
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
            ImGui.TableNextColumn();
            var capturing = plugin.CapturingKey == which;
            var shown = capturing ? (capturingSoFar != 0 ? Plugin.ComboLabel(capturingSoFar) + " + ..." : "请按键...（Esc：取消）") : Plugin.ComboLabel(key);
            // (the crouch key, the kiss key: only half of it - the other half's what goes with it, greyed out: the wheel,
            // the left hand's button)
            var withWheel = which is 9 or 8;
            var keyWidth = withWheel ? (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2 : -1;
            // (the undress key, the carry key: the other way round - what goes with it first, greyed out: the grab key held
            // on someone; your target)
            if(which is 7 or 13 or 16) {
                var half = (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize("+").X - ImGui.GetStyle().ItemSpacing.X * 2) / 2;
                ImGui.BeginDisabled();
                ImGui.Button((which == 7 ? "抓取" : "目标") + $"###with{which}", new Vector2(half, 0));
                ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("+");
                ImGui.SameLine();
                keyWidth = -1;
            }
            if(ImGui.Button(shown + $"###Key{which}", new Vector2(keyWidth, 0)) && plugin.CaptureMouseGuard <= 0) {
                plugin.CancelCapture();
                capturingSoFar = 0;
                if(!capturing) plugin.CapturingKey = which;
            }
            if(withWheel) {
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("+");
                ImGui.SameLine();
                ImGui.BeginDisabled();
                ImGui.Button((which == 9 ? "滚轮" : Plugin.ComboLabel(plugin.config.LeftHandKey)) + $"###with{which}", new Vector2(-1, 0));
                ImGui.EndDisabled();
            }
            ImGui.TableNextColumn();
            // held down only while held, or pressed once on / once off
            if(hasMode && ImGui.Button((toggle ? "切换" : "按住") + $"###Mode{which}", new Vector2(-1, 0))) { toggle = !toggle; changed = true; }
            if(hasMode && ImGui.IsItemHovered()) ImGui.SetTooltip(which == 8
                ? "按住：松开鼠标后亲吻结束。切换：松开鼠标后仍保持——再按一下该键结束。点击可切换模式。"
                : "按住：键按住时生效。切换：按一次开、再按一次关。点击可切换模式。");
            ImGui.TableNextColumn();
            if(clearable && key != 0 && ImGui.SmallButton($"清除##clear{which}")) { key = 0; changed = true; }
            // (the ones that can't be unset: back to what they start as)
            if(!clearable && KeyDefault(which) is var start and not 0 && key != start && ImGui.SmallButton($"重置##reset{which}")) { key = start; changed = true; }
            return changed;
        }

        private static bool HideNoteTick(int which, ref bool hide) =>
            ImGui.Checkbox($"隐藏提示##hidenote{which}", ref hide);
    }
}
