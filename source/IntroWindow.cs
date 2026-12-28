using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using T = GrabbySlappy.Look;

namespace GrabbySlappy;

// The first time the main window opens: a short introduction, page by page - what it is, consent, keybinds, the
// commands, the Discord. Skip (after a few seconds) or Done: never shown again.
internal sealed class IntroWindow : PanelWindow {
    private readonly Settings config;
    private readonly KeyBindings bindings;
    private readonly Action save;
    private int page;
    private double openedAt = -1;
    private const int Pages = 6;
    private const double SkipAfter = 5.0;

    public IntroWindow(Settings config, KeyBindings bindings, Action save) : base("欢迎使用 Slappy & Grabby###GrabbySlappyIntro", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
        this.config = config;
        this.bindings = bindings;
        this.save = save;
        Size = new Vector2(600, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(460, 400), MaximumSize = new Vector2(4000, 4000) };
    }

    public override void OnOpen() { page = 0; openedAt = -1; }

    private void Finish() {
        config.IntroSeen = true;
        save();
        IsOpen = false;
    }

    protected override void DrawPanel() {
        PanelHeader("欢迎使用 Slappy & Grabby", FontAwesomeIcon.QuestionCircle);
        UiTheme.PanelRule();
        var s = T.Scale;
        var now = clock.Elapsed.TotalSeconds;
        if(openedAt < 0) openedAt = now;
        var draw = ImGui.GetWindowDrawList();
        var width = ImGui.GetContentRegionAvail().X;
        var footer = 40 * s;

        // ---- the page's title, which page, a line under it
        var top = ImGui.GetCursorScreenPos();
        T.BigText(draw, top, Titles[page], T.Coral, 1.35f);
        var count = $"{page + 1} / {Pages}";
        draw.AddText(top + new Vector2(width - ImGui.CalcTextSize(count).X, 4 * s), ImGui.GetColorU32(T.Muted), count);
        var lineY = top.Y + ImGui.GetFontSize() * 1.35f + 8 * s;
        draw.AddRectFilledMultiColor(new Vector2(top.X, lineY), new Vector2(top.X + width, lineY + 2 * s),
            ImGui.GetColorU32(T.Coral), ImGui.GetColorU32(T.Amber), ImGui.GetColorU32(T.Amber), ImGui.GetColorU32(T.Coral));
        ImGui.SetCursorScreenPos(new Vector2(top.X, lineY + 12 * s));

        // ---- the page (scrolls when the window's small)
        var changed = false;
        if(ImGui.BeginChild("##intropage", new Vector2(0, ImGui.GetContentRegionAvail().Y - footer), false)) {
            switch(page) {
                case 0: About(); break;
                case 1: changed |= Consent(); break;
                case 2: changed |= Keys(); break;
                case 3: changed |= Sounds(); break;
                case 4: Commands(); break;
                default: Discord(); break;
            }
        }
        ImGui.EndChild();
        if(changed) save();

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
        var skipText = left > 0 ? $"跳过（{Math.Ceiling(left):0}）" : "跳过";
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

    private void About() {
        var adult = AdultOptions.AdultShown(config);
        Body($"一款实时驱动角色骨骼的{(adult ? "全年龄与 18+ " : "")}插件——带来各种好玩又搞怪的互动效果。");
        if(adult) Heading("SFW", T.Teal);
        Body("抓取、拍打、牵手、抱起别人——还能亲他们！");
        if(!adult) return;
        Heading("NSFW (18+)", T.Amber);
        Body("抓取和拍打对 NSFW 部位同样有效。18+ 的 DPS 系统还能让已有的 NSFW 动画更到位：进入正确的部位，并带晃动、音效、表情与隆起。");
    }

    private bool Consent() {
        var s = T.Scale;
        var changed = false;
        Body("先快速过一遍基础权限设置。这里开启的项目，配对玩家无需询问即可直接对你使用。");
        Heading("跟随", T.Coral);
        ImGui.TextColored(T.Muted, "除非希望所有配对玩家都能直接操作，否则保持关闭即可。");
        changed |= Row("牵手", ref config.DefHandsOk, ref config.AutoDenyHands, "别人牵起你的手，你跟着走");
        changed |= Row("牵引绳", ref config.DefLeashOk, ref config.AutoDenyLeash, "类似牵手，但是用牵引绳拴着走");
        changed |= Row("抱起", ref config.DefCarryOk, ref config.AutoDenyCarry, "允许他人抱起你，或牵着你的尾巴拖动");
        Heading("亲吻与触碰", T.Teal);
        changed |= Row("亲吻", ref config.DefKissOk, ref config.AutoDenyKiss, "别人可以亲你");
        var noDeny = false;
        changed |= Row("触碰", ref config.DefTouchOk, ref noDeny, "别人可以用手碰你", false);
        var throws = config.DefThrows;
        if(Row("投掷物", ref throws, ref noDeny, "他人投掷的物品可以砸中你", false)) (config.DefThrows, changed) = (throws, true);
        Heading("18+", T.Amber);
        changed |= Row("脱衣", ref config.DefUndressOk, ref config.AutoDenyUndress, "碰你的人可以脱你的衣服");
        changed |= Row("DPS", ref config.DefDpsOk, ref config.AutoDenyDps, "动态插入系统");
        var fluids = config.DefFluids;
        if(Row("18+ 液体", ref fluids, ref noDeny, "他人的液体可以落在你身上", false)) (config.DefFluids, changed) = (fluids, true);
        ImGui.Spacing();
        ImGui.TextColored(T.Muted, "自动拒绝：收到对应请求时直接静默拒绝，不再弹窗提示。");
        ImGui.TextColored(T.Muted, "之后随时可在「设置 > 授权」中修改。");
        return changed;

        // (ticked: allowed; unticked: asked first - or, auto deny, refused at once)
        bool Row(string label, ref bool on, ref bool deny, string what, bool denies = true) {
            var result = UiToggle($"{label}##introconsent", ref on);
            if(denies && !on) {
                ImGui.SameLine(115 * s);
                result |= UiToggle($"自动拒绝##introdeny{label}", ref deny);
            }
            ImGui.SameLine(225 * s);
            ImGui.TextColored(T.Muted, what);
            return result;
        }
    }

    private bool Keys() {
        Body("很多功能都可以绑到按键上。");
        ImGui.Spacing();
        return bindings.DrawKeys();
    }

    private bool Sounds() {
        Body($"Slappy 支持拍打、亲吻{(AdultOptions.AdultShown(config) ? "、链条声以及 18+ 互动音效" : "与链条音效")}，你可以在这里调整：");
        return SoundOptions.Sound(config);
    }

    private static readonly (string Command, string What, bool Nsfw)[] CommandList = {
        ("/slappy", "打开主界面", false),
        ("/slappy settings", "打开设置", false),
        ("/slappy dps", "18+ DPS 设置", true),
        ("/slappy carry", "抱起目标", false),
        ("/slappy handhold", "牵起目标的手", false),
        ("/slappy leash", "拿起一条牵引绳", false),
        ("/slappy games", "赛车、台球、扑克、象棋等小游戏", false),
        ("/slappy fight", "与目标打斗", false),
        ("/slappy gpose", "集体动作中的 Slappy 控制", false),
        ("/slappy phone", "掏出一台搞怪手机", false),
        ("/slappy cpose", "切换牵手 / 抱起的姿势", false),
        ("/slappy kiss", "亲吻模式——点击即亲吻而非抓取", false),
        ("/slappy kiss target", "与目标唇吻几秒", false),
        ("/slappy hug", "张开双臂抱住目标（再次输入松开）", false),
        ("/slappy animsync", "同步附近 DPS 中所有人的动画", true),
        ("/slappy stop", "松开一切", false),
    };

    private void Commands() {
        Body("Slappy 还有很多命令：");
        ImGui.Spacing();
        if(!ImGui.BeginTable("##introcommands", 2, ImGuiTableFlags.SizingFixedFit)) return;
        foreach(var (command, what, nsfw) in CommandList) {
            if(nsfw && !AdultOptions.AdultShown(config)) continue;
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
        if(T.Pill("Discord", T.White, T.DiscordBlue, 32 * s)) Dalamud.Utility.Util.OpenLink(PluginInfo.DiscordInvite);
        // (and the Ko-Fi, under it)
        ImGui.Dummy(new Vector2(1, 22 * s));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        var note = PluginInfo.KofiTip;
        var lines = ImGui.CalcTextSize(note, false, width * 0.8f);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - lines.X) / 2);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + lines.X + 1);
        ImGui.TextColored(T.Muted, note);
        ImGui.PopTextWrapPos();
        ImGui.PopTextWrapPos();
        ImGui.Dummy(new Vector2(1, 8 * s));
        var kofi = ImGui.CalcTextSize("Ko-Fi") + new Vector2(16 * s, 0);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - kofi.X) / 2);
        if(T.Pill("Ko-Fi", T.White, T.KofiOrange, 32 * s)) Dalamud.Utility.Util.OpenLink(PluginInfo.KofiLink);

        void Centred(string text, Vector4 colour) {
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0, (width - ImGui.CalcTextSize(text).X) / 2));
            ImGui.TextColored(colour, text);
        }
    }
}
