using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using T = GrabbySlappy.Plugin.SettingsWindow;

namespace GrabbySlappy;

// The first time the main window opens: a short introduction, page by page - what it is, consent, keybinds, the
// commands, the Discord. Skip (after a few seconds) or Done: never shown again.
public sealed partial class Plugin {
    internal Window introWindow = null!;

    private sealed class IntroWindow : Window {
        private readonly Plugin plugin;
        private IDisposable? themeScope;
        private int page;
        private double openedAt = -1;
        private const int Pages = 6;
        private const double SkipAfter = 5.0;

        public IntroWindow(Plugin plugin) : base("欢迎使用 Slappy & Grabby###GrabbySlappyIntro",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            Size = new Vector2(600, 540);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(460, 400), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }
        public override void OnOpen() { page = 0; openedAt = -1; }

        private void Finish() {
            plugin.config.IntroSeen = true;
            plugin.Save();
            IsOpen = false;
        }

        public override void Draw() {
            var s = T.Scale;
            var now = plugin.clock.Elapsed.TotalSeconds;
            if(openedAt < 0) openedAt = now;
            UiTheme.SubWindowHeader("欢迎使用 Slappy & Grabby", () => IsOpen = false, FontAwesomeIcon.QuestionCircle);
            UiTheme.PanelRule();
            var draw = ImGui.GetWindowDrawList();
            var width = ImGui.GetContentRegionAvail().X;
            var footer = 40 * s;

            // ---- the page's title, which page, a line under it
            var top = ImGui.GetCursorScreenPos();
            draw.AddText(top, ImGui.GetColorU32(T.Coral), Titles[page]);
            var count = $"{page + 1} / {Pages}";
            draw.AddText(top + new Vector2(width - ImGui.CalcTextSize(count).X, 0), ImGui.GetColorU32(T.Muted), count);
            var lineY = top.Y + ImGui.GetTextLineHeight() + 8 * s;
            var gradLeft = UiTheme.CurrentDark ? UiTheme.Accent : T.Coral;
            draw.AddRectFilledMultiColor(new Vector2(top.X, lineY), new Vector2(top.X + width, lineY + 2 * s),
                ImGui.GetColorU32(gradLeft), ImGui.GetColorU32(T.Amber), ImGui.GetColorU32(T.Amber), ImGui.GetColorU32(gradLeft));
            ImGui.SetCursorScreenPos(new Vector2(top.X, lineY + 12 * s));

            // ---- the page (scrolls when the window's small)
            var changed = false;
            var pageH = MathF.Max(40f, ImGui.GetContentRegionAvail().Y - footer);
            if(UiTheme.BeginScrollArea("##intropage", new Vector2(width, pageH), out _)) {
                switch(page) {
                    case 0: About(); break;
                    case 1: changed |= Consent(); break;
                    case 2: changed |= Keys(); break;
                    case 3: changed |= Sounds(); break;
                    case 4: Commands(); break;
                    default: Discord(); break;
                }
            }
            UiTheme.EndScrollArea();
            if(changed) plugin.Save();

            // ---- the footer: back / next in the middle, skip at the right
            var footTop = ImGui.GetCursorScreenPos() + new Vector2(0, 6 * s);
            var button = new Vector2(110 * s, 30 * s);
            var gap = 10 * s;
            var middle = top.X + width / 2;
            ImGui.SetCursorScreenPos(new Vector2(middle - button.X - gap / 2, footTop.Y));
            if(page > 0) { if(T.TextTile("introback", "上一页", button.X, button.Y, false, T.CoralLit)) page--; }
            else ImGui.Dummy(button);
            ImGui.SetCursorScreenPos(new Vector2(middle + gap / 2, footTop.Y));
            var last = page == Pages - 1;
            if(T.TextTile("intronext", last ? "完成" : "下一页", button.X, button.Y, true, last ? T.TealLit : T.CoralLit)) {
                if(last) Finish(); else page++;
            }
            var left = SkipAfter - (now - openedAt);
            var skipText = left > 0 ? $"跳过（" + Math.Ceiling(left).ToString("0") + "）" : "跳过";
            var skipSize = ImGui.CalcTextSize(skipText) + new Vector2(20 * s, 0);
            ImGui.SetCursorScreenPos(new Vector2(top.X + width - skipSize.X, footTop.Y + (button.Y - ImGui.GetFrameHeight()) / 2));
            if(left > 0) ImGui.BeginDisabled();
            if(ImGui.Button(skipText, new Vector2(skipSize.X, 0))) Finish();
            if(left > 0) ImGui.EndDisabled();
        }

        private static readonly string[] Titles = { "Slappy & Grabby 是什么？", "授权优先", "按键", "音效设置", "命令", "加入 Discord" };

        private static void Heading(string text, Vector4 colour) {
            ImGui.Spacing();
            ImGui.TextColored(colour, text);
        }

        private static void Body(string text) {
            ImGui.PushStyleColor(ImGuiCol.Text, T.Soft);
            ImGui.TextWrapped(text);
            ImGui.PopStyleColor();
        }

        private static void About() {
            Body("一个同时适合 SFW 与 NSFW 的插件，实时驱动角色骨骼——效果相当胡闹。");
            Heading("SFW", T.Teal);
            Body("抓取、拍打、牵手、抱起别人——还能亲他们！");
            Heading("NSFW (18+)", T.Amber);
            Body("抓取和拍打对 NSFW 部位同样有效。18+ 的 DPS 系统还能让已有的 NSFW 动画更到位：进入正确的部位，并带晃动、音效、表情与隆起。");
        }

        private bool Consent() {
            var config = plugin.config;
            var s = T.Scale;
            var changed = false;
            Body("先过一遍设置。这里勾上的项目，你的配对玩家可以不询问就直接对你做。");
            Heading("跟随", T.Coral);
            ImGui.TextColored(T.Muted, "除非你希望所有配对都能这么做，否则别勾。");
            changed |= Row("牵手", ref config.DefHandsOk, ref config.AutoDenyHands, "别人牵起你的手，你跟着走");
            changed |= Row("牵引绳", ref config.DefLeashOk, ref config.AutoDenyLeash, "和牵手类似——只不过是被牵引绳拴着");
            changed |= Row("抱起", ref config.DefCarryOk, ref config.AutoDenyCarry, "别人可以抱起你、带着你走");
            Heading("亲吻与触碰", T.Teal);
            changed |= Row("亲吻", ref config.DefKissOk, ref config.AutoDenyKiss, "别人可以亲你");
            var noDeny = false;
            changed |= Row("触碰", ref config.DefTouchOk, ref noDeny, "别人可以用手碰你", false);
            Heading("18+", T.Amber);
            changed |= Row("脱衣", ref config.DefUndressOk, ref config.AutoDenyUndress, "碰你的人可以脱你的衣服");
            changed |= Row("DPS", ref config.DefDpsOk, ref config.AutoDenyDps, "动态插入系统");
            ImGui.Spacing();
            ImGui.TextColored(T.Muted, "自动拒绝：对方的请求会直接回绝，不再询问你。");
            ImGui.TextColored(T.Muted, "随时可以在设置 → 授权页里修改。");
            return changed;

            // (ticked: allowed; unticked: asked first - or, auto deny, refused at once)
            bool Row(string label, ref bool on, ref bool deny, string what, bool denies = true) {
                var result = ImGui.Checkbox($"{label}##introconsent", ref on);
                if(denies && !on) {
                    ImGui.SameLine(115 * s);
                    result |= ImGui.Checkbox($"自动拒绝##introdeny{label}", ref deny);
                }
                ImGui.SameLine(225 * s);
                ImGui.TextColored(T.Muted, what);
                return result;
            }
        }

        private bool Keys() {
            Body("很多功能都可以绑到按键上。");
            ImGui.Spacing();
            return plugin.settingsWindow.DrawKeys(plugin.config);
        }

        private bool Sounds() {
            Body("Slappy 会为拍打、亲吻、链子晃动和 18+ 功能播放音效——可以在这里按喜好设置：");
            return OptionsWindow.Sound(plugin.config);
        }

        private static readonly (string Command, string What)[] CommandList = {
            ("/slappy", "打开这个菜单"),
            ("/slappy settings", "打开设置"),
            ("/slappy dps", "18+ DPS 设置"),
            ("/slappy carry", "抱起目标"),
            ("/slappy handhold", "牵起目标的手"),
            ("/slappy leash", "拿起一条牵引绳"),
            ("/slappy fight", "与目标打斗"),
            ("/slappy gpose", "集体动作中的 Slappy 控制"),
            ("/slappy phone", "掏出一台搞怪手机"),
            ("/slappy cpose", "切换牵手 / 抱起的姿势"),
            ("/slappy kiss", "亲吻模式——手抓到哪就亲到哪"),
            ("/slappy kiss target", "与目标唇吻几秒"),
            ("/slappy hug", "张开双臂抱住目标——再次使用即可松开"),
            ("/slappy animsync", "让 DPS 中所有人的动画同步"),
            ("/slappy stop", "松开一切"),
        };

        private static void Commands() {
            Body("Slappy 还有很多命令：");
            ImGui.Spacing();
            if(!ImGui.BeginTable("##introcommands", 2, ImGuiTableFlags.SizingFixedFit)) return;
            foreach(var (command, what) in CommandList) {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextColored(T.Teal, command);
                ImGui.TableNextColumn();
                ImGui.TextColored(T.Soft, what);
            }
            ImGui.EndTable();
        }

        private static void Discord() {
            var s = T.Scale;
            var width = ImGui.GetContentRegionAvail().X;
            ImGui.Dummy(new Vector2(1, 30 * s));
            Centred("加入 Discord 反馈问题、提建议！", T.Soft);
            Centred("欢迎所有人", T.Soft);
            var draw = ImGui.GetWindowDrawList();
            var at = ImGui.GetCursorScreenPos();
            T.IconText(draw, new Vector2(at.X + width / 2, at.Y + 14 * s), FontAwesomeIcon.Heart, T.Coral, 1.4f);
            ImGui.Dummy(new Vector2(1, 34 * s));
            var size = ImGui.CalcTextSize("Discord") + new Vector2(16 * s, 0);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - size.X) / 2);
            if(T.Pill("Discord", Vector4.One, T.DiscordBlue, 32 * s)) Dalamud.Utility.Util.OpenLink(T.DiscordInvite);
            // (and the Ko-Fi, under it)
            ImGui.Dummy(new Vector2(1, 22 * s));
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            var note = T.KofiTip;
            var lines = ImGui.CalcTextSize(note, false, width * 0.8f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - lines.X) / 2);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + lines.X + 1);
            ImGui.TextColored(T.Muted, note);
            ImGui.PopTextWrapPos();
            ImGui.PopTextWrapPos();
            ImGui.Dummy(new Vector2(1, 8 * s));
            var kofi = ImGui.CalcTextSize("Ko-Fi") + new Vector2(16 * s, 0);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - kofi.X) / 2);
            if(T.Pill("Ko-Fi", Vector4.One, T.KofiOrange, 32 * s)) Dalamud.Utility.Util.OpenLink(T.KofiLink);

            void Centred(string text, Vector4 colour) {
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0, (width - ImGui.CalcTextSize(text).X) / 2));
                ImGui.TextColored(colour, text);
            }
        }
    }
}
