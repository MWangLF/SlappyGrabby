using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;

namespace GrabbySlappy;

/// <summary>Slide-out drawer on the DPS window for spawning, targeting, offsetting, and posing local actors.</summary>
internal sealed class ActorsPanel(Actors ownActors, Crouching crouching, DpsActors dpsActors, PosedDps posedDps,
    Func<nint, string> gposeActorName, HandModes handModes, ActorPresetsWindow presetsWindow) {
    private readonly FileDialogManager actorFiles = new();
    private bool actorDrawerOpen;
    private float actorDrawerShown;
    internal float Bottom { get; private set; }   // (the screen's Y its panel ends at - 0: put away; the GPose settings' panel goes under it)
    internal const float ActorTabDown = 44f;   // (under the align nudge's own tab)
    private bool actorOffsetOpen, actorSceneOpen;
    private nint sceneGiver, sceneReceiver;
    private int sceneSpot;
    private static readonly int[] SceneSpots = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };

    internal void Open() => actorDrawerOpen = true;
    internal void Close() { actorDrawerOpen = false; actorDrawerShown = 0f; }

    /// <summary>(The DPS window) a second tab under the align nudge's - pink, a white person: the actors' drawer.</summary>
    internal void Draw(Vector2 windowAt, Vector2 windowSize, bool alignShowing) {
        actorFiles.Draw();
        presetsWindow.Draw();
        var posing = Client.IsGPosing;
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        var style = ImGui.GetStyle();
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.1f);
        actorDrawerShown = Math.Clamp(actorDrawerShown + (actorDrawerOpen ? dt : -dt) / 0.18f, 0f, 1f);
        var t = actorDrawerShown * actorDrawerShown * (3f - 2f * actorDrawerShown);
        var pad = 8f * scale;
        var row = ImGui.GetFrameHeight();
        var gap = style.ItemSpacing.Y;
        var panel = pad + 310f * scale + pad;
        var picked = ownActors.Picked();
        var said = picked?.Note is { Length: > 0 } note ? note : ownActors.Said;
        // (as tall as what's in it: the title, the spawn row, each actor, what's said, the buttons, the two dropdowns)
        var rows = 2 + ownActors.All.Count + (said.Length > 0 ? 2 : 0) + (picked != null ? 2 + (picked is { Look.FromYou: true } ? 1 : 0) + (actorOffsetOpen ? 5 : 0) : 0) +
            (picked != null && !posing ? 1 + (actorSceneOpen ? 5 + posedDps.All.Count : 0) : 0);
        var height = pad + row * rows + gap * (rows - 1) + pad;
        var tab = 16f * scale;
        var tabHeight = 40f * scale;
        var width = tab + panel * t;
        // (under the align nudge's tab - under its whole panel while that's out)
        var alignOut = alignShowing ? pad + row * 5 + gap * 4 + pad + 4f * scale : 0f;
        var top = windowAt.Y + ImGui.GetFontSize() + style.FramePadding.Y * 2 + 4f * scale + MathF.Max(ActorTabDown * scale, alignOut);
        var view = ImGui.GetMainViewport();
        var right = windowAt.X - (tab + panel) < view.Pos.X;
        var rounding = style.WindowRounding;
        var outerCorners = right ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersLeft;
        var panelHeight = MathF.Max(height, tabHeight);
        // (the panel: its own window, beside the tab's strip - only while it's out)
        using var theme = UiTheme.PushWindow(UiHost.Dark, floating: true);
        var panelOn = t > 0.01f;
        var pos = new Vector2(right ? windowAt.X + windowSize.X + tab : windowAt.X - width, top);
        var shown = panelOn && BeginWindow("##dpsactordrawer", pos, new Vector2(MathF.Max(panel * t, 1f), panelHeight));
        if(shown) {
            var draw = ImGui.GetWindowDrawList();
            var panelAt = ImGui.GetWindowPos();
            // (as the DPS window itself: rounded, the tiles' colours)
            Look.DpsComboStyle(true);
            try {
                var panelEnd = panelAt + new Vector2(panel * t, panelHeight);
                draw.AddRectFilled(panelAt, panelEnd, ImGui.GetColorU32(ImGuiCol.WindowBg), rounding, outerCorners);
                if(style.WindowBorderSize > 0) draw.AddRect(panelAt, panelEnd, ImGui.GetColorU32(ImGuiCol.Border), rounding, outerCorners, style.WindowBorderSize);
                var x = pad - panel * (1f - t);
                var inner = panel - pad * 2;
                DrawSpawn(x, pad, inner);
                DrawRows(picked, posing, x, inner, row);
                if(said.Length > 0) {
                    ImGui.SetCursorPosX(x);
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + inner);
                    ImGui.TextDisabled(Clip(said, inner));
                    ImGui.PopTextWrapPos();
                }
                if(picked != null && ownActors.All.Contains(picked)) {
                    DrawControls(picked, posing, x);
                    DrawOffset(picked, x, 120f * scale);
                    // (GPose: who gives and receives is in the DPS window itself there)
                    if(!posing) DrawScene(x, inner, scale);
                }
            } finally { Look.DpsComboStyle(false); }
        }
        if(panelOn) ImGui.End();
        Bottom = shown ? top + panelHeight : 0f;
        var tabTop = windowAt.Y + ImGui.GetFontSize() + style.FramePadding.Y * 2 + 4f * scale + ActorTabDown * scale;
        DrawTab(new Vector2(right ? windowAt.X + windowSize.X : windowAt.X - tab, tabTop), new Vector2(tab, tabHeight), rounding, outerCorners);
    }

    private static bool BeginWindow(string id, Vector2 at, Vector2 size) {
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking;
        ImGui.SetNextWindowPos(at, ImGuiCond.Always);
        ImGui.SetNextWindowSize(size, ImGuiCond.Always);
        UiTheme.PinToMainViewport();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0, 0, 0, 0));
        var shown = ImGui.Begin(id, flags);
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
        return shown;
    }

    private void DrawSpawn(float x, float pad, float inner) {
        ImGui.SetCursorPos(new Vector2(x, pad));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(UiTheme.Rose, "演员");
        if(ownActors.ControlOn) { ImGui.SameLine(); ImGui.TextColored(UiTheme.Danger, "正在控制演员！"); }
        if(ImGui.IsItemHovered()) PluginTip.Text("在你身旁召唤额外角色（仅你自己可见）。\n你可以抓取、牵手、拴绳或抱起他们，他们也会跟着你走。");
        // (Spawn actor: not made yet - what it's to be picked first)
        ImGui.SetCursorPosX(x);
        ImGui.BeginDisabled(ownActors.Full);
        if(ImGui.Button("生成演员##actor", new Vector2(inner, 0))) { presetsWindow.ReadOfOthers(); ImGui.OpenPopup("##actorpick"); }
        ImGui.EndDisabled();
        if(PluginTip.BeginPopup("##actorpick")) {
            if(ImGui.Selectable("你的克隆体")) ownActors.SpawnActorClone();
            if(ImGui.Selectable("从 MCDF 文件加载……"))
                actorFiles.OpenFileDialog("选择 MCDF 文件", "MCDF{.mcdf}", (ok, path) => { if(ok && !string.IsNullOrEmpty(path)) ownActors.SpawnActorFromFile(path); });
            presetsWindow.DrawMenu();
            PluginTip.EndPopup();
        }
    }

    // (each one: clicked - targeted; the x: gone)
    private void DrawRows(ActorOne? picked, bool posing, float x, float inner, float row) {
        var style = ImGui.GetStyle();
        nint gone = 0;
        var closeWidth = ImGui.CalcTextSize("x").X + style.FramePadding.X * 2;
        var size = new Vector2(inner - closeWidth - style.ItemSpacing.X, row);
        var closeAt = x + inner - closeWidth;
        // (in GPose the one clicked is your GPose target: the one you pose as, whose grabs and kisses the mouse's are)
        if(posing) {
            foreach(var (address, name) in dpsActors.DpsPoseActors()) {
                if(ownActors.OfMine(address) is not { } ours) continue;   // (your own actors only - anyone else there is still in the giver / receiver lists)
                ImGui.SetCursorPosX(x);
                var chosen = picked == ours;
                if(chosen) ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Rose);
                if(ImGui.Selectable($"{name}##actorrowg{address}", chosen, ImGuiSelectableFlags.None, size)) ownActors.ClickInGpose(address, chosen);
                if(chosen) ImGui.PopStyleColor();
                if(ImGui.IsItemHovered()) PluginTip.Show(null, chosen ? "当前以该演员的身份进行抓取、亲吻、摆姿与设置。" : null, (chosen ? "切回你自己" : "扮演该演员", "左键"));
                ImGui.SameLine(closeAt);
                if(ImGui.Button($"x##actorgoneg{address}")) gone = address;
            }
        } else {
            foreach(var a in ownActors.All.ToArray()) {
                ImGui.SetCursorPosX(x);
                var isPicked = picked == a;
                if(isPicked) ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.Rose);
                var label = a.Look is { Stage: 1, FromYou: false } ? $"{a.Label}（加载中……）" : a.Label;
                if(ImGui.Selectable($"{label}##actorrow{a.Address}", isPicked, ImGuiSelectableFlags.None, size)) ownActors.Click(a.Address, isPicked);
                if(isPicked) ImGui.PopStyleColor();
                if(ImGui.IsItemHovered()) PluginTip.Show(null, isPicked ? null : a.GameTargets || !a.Drawn ? "下方显示其设置。"
                    : $"下方显示其设置。游戏无法将其设为目标（{a.GameSays}）。", (isPicked ? "取消选中演员" : a.GameTargets || !a.Drawn ? "选中并设为目标" : "选中演员", "左键"));
                ImGui.SameLine(closeAt);
                if(ImGui.Button($"x##actorgone{a.Address}")) gone = a.Address;
            }
        }
        if(gone != 0) ownActors.Remove(gone);
    }

    private void DrawControls(ActorOne picked, bool posing, float x) {
        // (the one targeted: your animation, as you are now - kept till it's let go; you targeted - its head on you)
        ImGui.SetCursorPosX(x);
        var copying = picked.Anim != 0;
        if(ImGui.Button(copying ? "释放动画##actor" : "设置动画##actor")) ownActors.SetAnimation(picked, !copying);
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Action(copying ? "恢复原本的动画" : "让演员保持你当前的动画");
        ImGui.SameLine();
        var looking = picked.TargetsYou;
        if(ImGui.Button(looking ? "取消注视你##actor" : "注视你##actor")) ownActors.TargetYou(picked, !looking);
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Action(looking ? "停止注视你" : "头部与视线跟随你");
        // (the mouse's grabs, slaps and kisses: this actor's, while it's picked - off unless ticked)
        if(!posing) {   // (GPose: the one clicked above is the one controlled - nothing to tick)
            ImGui.SameLine();
            var theirHands = picked.HandsOn;
            if(UiToggle("控制演员##actor", ref theirHands)) ownActors.SetControls(picked, theirHands, handModes.Locked);
            if(ImGui.IsItemHovered()) PluginTip.Text("选中期间，鼠标抓取、拍打、亲吻与高潮心形操作\n（射精、瞄准射精、清理、挤出）将改为控制该演员而非你自己。\n你自己的手保持不变，仅本机画面可见。");
        }
        // (a clone of you stays as you were when it was made - made you again, as you are now, only when asked)
        if(picked is { Look.FromYou: true }) {
            ImGui.SetCursorPosX(x);
            ImGui.BeginDisabled(picked.Look.Stage != 3);
            if(ImGui.Button("更新外观##actor")) ownActors.RenewLook(picked);
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("将你当前的外观复制到这个复制体上。\n否则它会保持召唤时的外观。");
        }
    }

    private void DrawOffset(ActorOne picked, float x, float sliderWidth) {
        // (moved a little from where it stands - not while it's led: that puts it back)
        ImGui.SetCursorPosX(x);
        ImGui.SetNextItemOpen(actorOffsetOpen);
        actorOffsetOpen = ImGui.TreeNodeEx("演员偏移##actoroffset", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if(ImGui.IsItemHovered()) PluginTip.Text("在原地微调所选演员的位置与下蹲高度。\n牵手、拴绳或抱起时会自动重置。");
        if(!actorOffsetOpen) return;

        var ledNow = ownActors.Led(picked.Address);
        ImGui.BeginDisabled(ledNow);
        var by = picked.Offset;
        var turn = picked.Turn;
        void Row(string label, string id, ref float value, float speed, string format) {
            ImGui.SetCursorPosX(x);
            ImGui.SetNextItemWidth(sliderWidth);
            ImGui.DragFloat($"{label}##{id}", ref value, speed, 0f, 0f, format);
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) value = 0f;
        }
        Row("下 / 上", "actory", ref by.Y, 0.1f, "%.1f 厘米");
        Row("后 / 前", "actorz", ref by.Z, 0.1f, "%.1f 厘米");
        Row("左 / 右", "actorx", ref by.X, 0.1f, "%.1f 厘米");
        Row("朝向", "actorturn", ref turn, 0.2f, "%.1f°");
        // (how far down - as the crouch key and wheel take you: knees bent, on the knees, sat back on the heels)
        var down = crouching.LevelOf(picked) / Crouching.Most * 100f;
        ImGui.SetCursorPosX(x);
        ImGui.SetNextItemWidth(sliderWidth);
        // (only when moved here: risen on the knees - the wheel's - is past the slider's end, and stays as it is)
        var crouchMoved = ImGui.SliderFloat("下蹲##actorcrouch", ref down, 0f, 100f, "%.0f%%");
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { down = 0f; crouchMoved = true; }
        if(ImGui.IsItemHovered()) PluginTip.Action("恢复站立", "右键");
        if(!ledNow) {
            if(crouchMoved) crouching.Set(picked.Address, Math.Clamp(down, 0f, 100f) / 100f * Crouching.Most);
            ownActors.SetOffset(picked, by, turn);
        }
        ImGui.EndDisabled();
    }

    private void DrawScene(float x, float inner, float scale) {
        // (who's in whom: picked by hand - you and every actor - as GPose's list)
        ImGui.SetCursorPosX(x);
        ImGui.SetNextItemOpen(actorSceneOpen);
        actorSceneOpen = ImGui.TreeNodeEx("DPS 场景##actorscene", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if(ImGui.IsItemHovered()) PluginTip.Text("为你和你的演员分配攻方、受方与部位。");
        if(!actorSceneOpen) return;

        var me = Objects.LocalPlayer?.Address ?? 0;
        var cast = new List<(nint Address, string Name)>();
        if(me != 0) cast.Add((me, "你"));
        foreach(var a in ownActors.All) cast.Add((a.Address, a.Label));
        string CastName(nint who) { foreach(var (address, name) in cast) if(address == who) return name; return "..."; }
        string ShownName(nint who) => CastName(who) is var known && known != "..." ? known : gposeActorName(who);   // (someone with no actor there - a pair brought in: by name)
        if(CastName(sceneGiver) == "...") sceneGiver = me;
        if(CastName(sceneReceiver) == "...") sceneReceiver = cast.FirstOrDefault(c => c.Address != sceneGiver).Address;

        var comboWidth = inner - ImGui.CalcTextSize("受方").X - ImGui.GetStyle().ItemInnerSpacing.X;
        void Pick(string label, ref nint who) {
            ImGui.SetCursorPosX(x);
            ImGui.SetNextItemWidth(comboWidth);
            if(!ImGui.BeginCombo(label, CastName(who))) return;
            foreach(var (address, name) in cast) if(ImGui.Selectable($"{name}##{label}{address}", address == who)) who = address;
            ImGui.EndCombo();
        }
        Pick("攻方##actorscene", ref sceneGiver);
        Pick("受方##actorscene", ref sceneReceiver);
        ImGui.SetCursorPosX(x);
        ImGui.SetNextItemWidth(comboWidth);
        if(ImGui.BeginCombo("部位##actorscene", DpsNames[Math.Clamp(sceneSpot, 0, DpsNames.Length - 1)])) {
            foreach(var i in SceneSpots) if(ImGui.Selectable(DpsNames[i], i == sceneSpot)) sceneSpot = i;
            ImGui.EndCombo();
        }
        ImGui.SetCursorPosX(x);
        var ok = sceneGiver != 0 && sceneReceiver != 0 && (sceneGiver != sceneReceiver || DpsLink.Hand(sceneSpot));
        ImGui.BeginDisabled(!ok);
        if(ImGui.Button("添加##actorscene", new Vector2(70 * scale, 0))) posedDps.AddFromPanel(sceneGiver, sceneReceiver, sceneSpot);
        ImGui.EndDisabled();
        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("将攻方与受方所选部位配对。\n选择手部时，由受方的手与攻方互动。");
        ImGui.SameLine();
        if(ImGui.Button("全部清除##actorscene")) posedDps.Clear();
        // (added with it on: the giver's put there - turned as the receiver faces, its shaft's bone on the spot's)
        ImGui.SetCursorPosX(x);
        var auto = posedDps.AutoAlign;
        if(UiToggle("自动对齐##actorscene", ref auto)) posedDps.SetAutoAlign(auto);
        if(ImGui.IsItemHovered()) PluginTip.Text("添加阴部或后庭互动时自动将攻方移动并转向合适位置\n（在集体动作外若你是攻方，则改为移动受方）。\n在集体动作中可用「对齐微调」进一步调整。");
        var remove = -1;
        for(var i = 0; i < posedDps.All.Count; i++) {
            var (giver, receiver, spot) = posedDps.All[i];
            ImGui.SetCursorPosX(x);
            if(ImGui.SmallButton($"x##actorscenex{i}")) remove = i;
            ImGui.SameLine();
            ImGui.TextUnformatted(Clip($"{ShownName(giver)} > {ShownName(receiver)}: {DpsNames[Math.Clamp(spot, 0, DpsNames.Length - 1)]}", (inner - 30 * scale) / 2f));
        }
        if(remove >= 0 && remove < posedDps.All.Count) posedDps.RemoveAt(remove);
    }

    // the tab: pink, a white person - a window of its own, always where it is (the panel goes down under the align
    // nudge's while that's out; the tab doesn't)
    private void DrawTab(Vector2 at, Vector2 tabSize, float rounding, ImDrawFlags outerCorners) {
        if(!BeginWindow("##dpsactortab", at, tabSize)) { ImGui.End(); return; }
        var draw = ImGui.GetWindowDrawList();
        var tabAt = ImGui.GetWindowPos();
        ImGui.SetCursorScreenPos(tabAt);
        if(ImGui.InvisibleButton("##actordrawertab", tabSize)) actorDrawerOpen = !actorDrawerOpen;
        var hovered = ImGui.IsItemHovered();
        draw.AddRectFilled(tabAt, tabAt + tabSize, ImGui.GetColorU32(hovered ? UiTheme.AccentHover : UiTheme.Accent), rounding, outerCorners);
        Look.IconText(draw, tabAt + tabSize / 2, Dalamud.Interface.FontAwesomeIcon.User, UiTheme.OnAccent, 0.75f);   // (a person: the actors)
        if(hovered) PluginTip.Text(actorDrawerOpen ? "隐藏演员面板" : "演员：召唤自己的复制体或从 MCDF 文件加载角色");
        ImGui.End();
    }

    private static string Clip(string text, float width) {
        if(ImGui.CalcTextSize(text).X <= width * 2f) return text;
        while(text.Length > 8 && ImGui.CalcTextSize(text + "...").X > width * 2f) text = text[..^4];
        return text + "...";
    }
}
