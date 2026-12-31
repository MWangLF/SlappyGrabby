using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>The table of actors at the top of the DPS window: who's here, their presets, their parts in a scene, and whom to edit or target.</summary>
internal sealed class ActorStrip(Settings config, ActorSettings actorSettings, Actors ownActors, DpsActors dpsActors, PosedDps posedDps,
    GposeLinks links, PresetMemory dpsPresets, PresetMemory holePresets, SceneRoles roles, ActorRowControls controls, Func<float, string, bool> speedSlider,
    ActorSpawnMenu spawnMenu, Action save) {
    private const int RowsShown = 8;   // (more than that: the table scrolls - a crowded GPose has dozens)
    private int sceneAction;
    private bool open;                 // (out of GPose: the table asked for, in place of give and receive)
    private nint opened;               // (the actor whose row is opened - 0: none)

    private static bool GposeOnly(int type) => type is >= 2 and <= 5;   // (carried, hand in hand, leashed: nothing does them out of GPose)
    private static float RowHeight => 36f * Look.Scale;
    private static float CardUnder => ActorRowControls.Height + 16f * Look.Scale;   // (what an opened row's tile goes on down by)

    // (the columns, left to right: where each starts, from the table's left)
    private readonly record struct Columns(float Name, float Preset, float Role, float Action, float Dps, float Holes, float RoleAt, float Edit, float Target);

    private static Columns Layout(float width) {
        var scale = Look.Scale;
        float name = 140f * scale, role = 90f * scale, action = 34f * scale, gap = 4f * scale, actionGap = 8f * scale;
        var preset = MathF.Max(54f * scale, (width - 6f * scale * 2 - name - role - action * 2 - gap * 3 - actionGap * 2 - 8f * scale) / 2f);
        var dps = name + gap;
        var holes = dps + preset + gap;
        var roleAt = holes + preset + gap;
        var edit = roleAt + role + actionGap;
        return new(name, preset, role, action, dps, holes, roleAt, edit, edit + action + actionGap);
    }

    // (by itself in GPose, and for a Lalafell, who has no give and receive to go back to - else when asked for)
    private bool Fixed => Client.IsGPosing || SelfLalafell;
    private bool Shown => open || Fixed;

    /// <summary>(The table up) its title row, and how far along it is taken: the panel's Toys, Align and heart go after
    /// that. None: the table's put away, and the panel has its give and receive.</summary>
    internal (Vector2 At, float Taken)? Top { get; private set; }

    /// <summary>Keep the file picker and actor presets editor responsive even while the DPS window is closed.</summary>
    internal void DrawDialogs() => spawnMenu.DrawDialogs();

    /// <summary>(The DPS window, over everything else in it)</summary>
    internal void Draw(float width) {
        spawnMenu.DrawDialogs();   // (the file picker and the presets' window: also once the table's put away)
        Top = null;
        if(!Shown) return;
        DrawTitle();
        var there = There();
        var lalafell = SelfLalafell;   // (a Lalafell: the actors themselves, nothing of a DPS)
        if(!lalafell) roles.Update(there);
        DrawTable(width, there, lalafell);
        if(!lalafell && there.Count > 0) DrawScene(width, there.Count);
        DrawSaid();
        UiTheme.PanelRule();
    }

    // (those a DPS can go between: in GPose all there - out of it you, your actors and other plugins')
    private List<(nint Address, string Name)> There() {
        var there = dpsActors.DpsPoseActors();
        if(!Client.IsGPosing && Objects.LocalPlayer?.Address is { } me) there.Insert(0, (me, dpsActors.GposeActorName(me)));
        return there;
    }

    /// <summary>(At the cursor) the actors' button: puts the table up, or away again - its name, too, while it's up.
    /// Not there while the table's up by itself.</summary>
    internal void Button(float height) {
        var word = Shown ? "演员" : null;
        var size = new Vector2(word == null ? height : ImGui.CalcTextSize(word).X + 40f * Look.Scale, height);
        var controlling = ownActors.ControlOn;   // (their grabs are the mouse's: said even with the table put away)
        if(Look.ActionButton("##actorsview", FontAwesomeIcon.Users, word, size, controlling, controlling ? UiTheme.Danger : UiTheme.Rose, controlling ? UiTheme.DangerSoft : UiTheme.TileBg)) open = !open;
        if(!ImGui.IsItemHovered()) return;
        var about = "在你身旁召唤额外角色（仅你自己可见）。\n点击某行可编辑其设置；在表格下方分配场景角色。";
        PluginTip.Show(controlling ? "正在控制演员！" : null, about, (open ? "返回攻方 / 受方" : "显示演员表", "左键"));
    }

    // (one row: the actors' button, where it can put the table away, and "+ Add actor" - the rest of it is the panel's,
    // for Toys, Align and the heart)
    private void DrawTitle() {
        const string add = "+ 添加演员";
        var s = UiTheme.Scale;
        var height = ImGui.GetFrameHeight() + 2 * Look.Scale;
        var size = new Vector2(MathF.Max(88f * Look.Scale, ImGui.CalcTextSize(add).X + 24f * Look.Scale), height);
        var at = ImGui.GetCursorScreenPos();
        if(!Fixed) {
            Button(height);
            ImGui.SameLine();
        }
        ImGui.BeginDisabled(ownActors.Full);
        if(UiTheme.SoftButton("actorsstripaddbutton", add, null, size.X, size.Y, primary: true)) {
            spawnMenu.Opening();
            UiTheme.OpenPopup("##actorsstripadd");
        }
        ImGui.EndDisabled();
        Top = (at, ImGui.GetItemRectMax().X - at.X);
        if(UiTheme.BeginPopup("##actorsstripadd", MathF.Round(240f * s))) {
            spawnMenu.DrawThemed(UiTheme.InnerAvailWidth, s);
            UiTheme.EndPopup();
        }
    }

    private void DrawTable(float width, List<(nint Address, string Name)> there, bool lalafell) {
        var scale = Look.Scale;
        // (and any of yours a DPS can't have: a Lalafell, or not drawn yet - still to be posed or removed)
        var rows = new List<(nint Address, string Name)>(there);
        if(!Client.IsGPosing) foreach(var a in ownActors.All) if(!rows.Exists(row => row.Address == a.Address)) rows.Add((a.Address, a.Label));
        if(ownActors.OfMine(opened) == null || !rows.Exists(row => row.Address == opened)) opened = 0;
        var shown = Math.Min(rows.Count, RowsShown);
        var inside = rows.Count > shown ? width - ImGui.GetStyle().ScrollbarSize : width;
        var at = Layout(inside);
        var pad = 6f * scale;
        nint gone = 0;
        if(ImGui.BeginChild("##actorsstrip", new Vector2(width, shown * RowHeight + RowHeight / 2 + (opened != 0 ? CardUnder : 0f)), false)) {
            var top = ImGui.GetCursorScreenPos();
            void Header(string text, float x) { ImGui.SetCursorScreenPos(new Vector2(top.X + pad + x, top.Y)); ImGui.TextColored(UiTheme.TextMuted, text); }
            Header("演员", 0);
            if(!lalafell) {
                Header("DPS", at.Dps);
                Header("穴预设", at.Holes);
                Header("角色", at.RoleAt);
                Header("编辑", at.Edit + 2f * scale);
            }
            Header("目标", at.Target - 2f * scale);
            ImGui.SetCursorScreenPos(new Vector2(top.X, top.Y + RowHeight / 2));
            var hand = there.Count > 1 && GposeActions.PoseActions[sceneAction].Type == 1;   // (with a hand, one can be both)
            foreach(var (address, name) in rows) {
                var rowAt = ImGui.GetCursorScreenPos();
                var plain = lalafell || !there.Exists(row => row.Address == address);
                var size = new Vector2(inside - pad, RowHeight - 3f * scale);
                var ours = opened == address ? ownActors.OfMine(address) : null;
                var under = ours != null ? CardUnder : 0f;
                ImGui.PushID(address.ToString());
                DrawRow(rowAt, size, under, at, address, name, hand, plain);
                if(ours != null) {
                    ImGui.SetCursorScreenPos(rowAt + new Vector2(10f * scale, size.Y + 8f * scale));
                    if(controls.Draw(ours, size.X - 20f * scale)) gone = address;
                }
                ImGui.PopID();
                ImGui.SetCursorScreenPos(rowAt + new Vector2(0, RowHeight + under));
            }
        }
        ImGui.EndChild();
        if(gone != 0) ownActors.Remove(gone);
    }

    private void DrawRow(Vector2 rowAt, Vector2 size, float under, Columns at, nint address, string name, bool mayBeBoth, bool plain) {
        var scale = Look.Scale;
        var pad = 6f * scale;
        var its = actorSettings.EditedAs(address);   // (yours are edited as 0 - your row's address isn't)
        var selected = its == actorSettings.EditedActor;
        var draw = ImGui.GetWindowDrawList();
        var snapped = UiTheme.Snap(rowAt);
        var tile = size + new Vector2(0, under);

        // (the whole row picks them - what's on it takes its own clicks first)
        ImGui.SetCursorScreenPos(snapped);
        var clicked = ImGui.InvisibleButton("##actorselect", size);
        var rowHovered = ImGui.IsItemHovered();
        var rowDown = ImGui.IsItemActive();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##actorselecth"), rowHovered, rowDown);
        ImGui.SetItemAllowOverlap();

        var fill = selected ? UiTheme.Mix(UiTheme.AccentSoft, UiTheme.TileHover, hov * 0.35f)
            : under > 0 ? UiTheme.SurfaceBg
            : UiTheme.Mix(UiTheme.TileBg, UiTheme.TileHover, hov);
        var border = selected ? UiTheme.BorderActive : UiTheme.Mix(UiTheme.BorderSubtle, UiTheme.BorderActive, hov * 0.7f);
        UiTheme.DrawBevelBox(draw, snapped, snapped + tile, fill, border, UiTheme.ControlRounding, pressed: rowDown, shadow: false, hovered: rowHovered);
        if(selected) {
            var barMin = snapped + new Vector2(MathF.Round(3f * scale), MathF.Round(6f * scale));
            var barMax = new Vector2(barMin.X + MathF.Round(3f * scale), snapped.Y + size.Y - MathF.Round(6f * scale));
            draw.AddRectFilled(barMin, barMax, ImGui.GetColorU32(UiTheme.Accent), MathF.Round(1.5f * scale));
        }
        if(under > 0) draw.AddLine(snapped + new Vector2(pad, size.Y), snapped + new Vector2(size.X - pad, size.Y), ImGui.GetColorU32(UiTheme.Separator), 1f);
        if(clicked) Edit(its);

        var colour = selected ? UiTheme.Highlight : rowHovered ? UiTheme.Text : UiTheme.TextSoft;
        var arrow = 16f * scale;
        // (yours only open: what they can be told is under the row - and they're picked, as their Actor Controls need)
        if(ownActors.OfMine(address) is { } ours) {
            ImGui.SetCursorScreenPos(snapped);
            if(ImGui.InvisibleButton("##actoropen", new Vector2(pad + arrow, size.Y))) {
                opened = opened == address ? 0 : address;
                if(opened != 0) Edit(its);
            }
            var hovered = ImGui.IsItemHovered();
            Look.IconText(draw, snapped + new Vector2(pad + arrow / 2 - 1f * scale, size.Y / 2),
                opened == address ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
                hovered ? UiTheme.Highlight : UiTheme.TextMuted, 0.75f);
            if(hovered) PluginTip.Action(opened == address ? "收起" : "动画、偏移与移除", "左键");
            if(ours is { Look: { Stage: 1, FromYou: false } }) name += "（加载中……）";
        }
        UiTheme.Label(draw, new Vector2(snapped.X + pad + arrow, snapped.Y + size.Y * 0.5f), MathF.Max(16f, at.Name - arrow - 4f * scale), name, colour);

        if(!plain) DrawChoices(snapped, at, address, its, selected, mayBeBoth);

        ImGui.SetCursorScreenPos(snapped + new Vector2(pad + at.Target, 5f * scale));
        var posing = Client.IsGPosing;
        if(Look.ActionButton("##actortargetbutton", FontAwesomeIcon.Crosshairs, null, new Vector2(at.Action, 24f * scale), false, UiTheme.Highlight, UiTheme.TileBg)) {
            if(posing) dpsActors.DpsPoseTarget(address); else ownActors.Target(address);
        }
        if(ImGui.IsItemHovered()) PluginTip.Action(posing ? "将此演员设为集体动作目标" : "选中此演员为目标", "左键");
    }

    private static bool PresetPill(string id, string label, float maxWidth, float height, bool hasValue, Vector4 activeBg, Vector4 activeBorder, Vector4 activeInk) {
        var s = UiTheme.Scale;
        var padX = MathF.Round(7f * s);
        var text = Clip(label, maxWidth);
        var textSz = ImGui.CalcTextSize(text);
        var w = MathF.Min(maxWidth, MathF.Max(MathF.Round(34f * s), MathF.Ceiling(textSz.X + padX * 2f)));
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var clicked = ImGui.InvisibleButton("##pill_" + id, new Vector2(w, height));
        var hovered = ImGui.IsItemHovered();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##pillh_" + id), hovered, ImGui.IsItemActive());
        var draw = ImGui.GetWindowDrawList();
        var bg = hasValue ? UiTheme.Mix(activeBg, UiTheme.TileHover, hov * 0.35f) : UiTheme.Mix(UiTheme.SurfaceBg, UiTheme.TileHover, hov * 0.6f);
        var border = hasValue ? UiTheme.Mix(activeBorder, UiTheme.BorderActive, hov * 0.5f) : UiTheme.Mix(UiTheme.BorderSubtle, UiTheme.BorderActive, hov * 0.5f);
        var ink = hasValue ? activeInk : UiTheme.Mix(UiTheme.TextMuted, UiTheme.TextSoft, hov);
        var r = height * 0.5f;
        draw.AddRectFilled(at, at + new Vector2(w, height), ImGui.GetColorU32(bg), r);
        draw.AddRect(at, at + new Vector2(w, height), ImGui.GetColorU32(border), r, ImDrawFlags.None, 1f);
        UiTheme.Label(draw, new Vector2(at.X + padX, at.Y + height * 0.5f), MathF.Max(10f, w - padX * 2f), text, ink);
        return clicked;
    }

    private void DrawChoices(Vector2 rowAt, Columns at, nint address, nint its, bool selected, bool mayBeBoth) {
        var scale = Look.Scale;
        var pad = 6f * scale;
        var dps = dpsPresets.Active(its);
        var holes = holePresets.Active(its);
        ImGui.SetCursorScreenPos(rowAt + new Vector2(pad + at.Dps, 5f * scale));
        if(PresetPill("dps", dps.Length > 0 ? dps : "无", at.Preset, 24f * scale, dps.Length > 0, UiTheme.AccentSoft, UiTheme.BorderActive, UiTheme.Highlight)) Edit(its);
        ImGui.SetCursorScreenPos(rowAt + new Vector2(pad + at.Holes, 5f * scale));
        var holeBg = UiTheme.WithAlpha(UiTheme.Warning, UiTheme.CurrentDark ? 0.22f : 0.16f);
        var holeBorder = UiTheme.WithAlpha(UiTheme.Warning, UiTheme.CurrentDark ? 0.52f : 0.45f);
        if(PresetPill("holes", holes.Length > 0 ? holes : "无", at.Preset, 24f * scale, holes.Length > 0, holeBg, holeBorder, UiTheme.Warning)) Edit(its);

        ImGui.SetCursorScreenPos(rowAt + new Vector2(pad + at.RoleAt, 5f * scale));
        DrawRole(address, at.Role, mayBeBoth);

        ImGui.SetCursorScreenPos(rowAt + new Vector2(pad + at.Edit, 5f * scale));
        if(Look.ActionButton("##actoreditbutton", FontAwesomeIcon.Edit, null, new Vector2(at.Action, 24f * scale), selected, UiTheme.Highlight, UiTheme.Accent)) Edit(its);
        if(ImGui.IsItemHovered()) PluginTip.Action("编辑此演员的设置", "左键");
    }

    // (their settings shown - your target stays as it is; out of GPose an actor's also the one your mouse goes to, if ticked)
    private void Edit(nint its) {
        if(Client.IsGPosing) actorSettings.Edit(its);
        else ownActors.Select(its);
    }

    private void DrawRole(nint address, float width, bool mayBeBoth) {
        static string PartLabel(SceneRoles.Part p) => p switch { SceneRoles.Part.Giver => "攻方", SceneRoles.Part.Receiver => "受方", SceneRoles.Part.Both => "攻受", _ => "无" };
        var role = roles.Of(address);
        ImGui.SetNextItemWidth(width);
        if(!ImGui.BeginCombo("##actorrole", PartLabel(role))) return;
        void Choice(SceneRoles.Part part) { if(ImGui.Selectable(PartLabel(part), part == role)) roles.Pick(address, part); }
        Choice(SceneRoles.Part.None);
        Choice(SceneRoles.Part.Giver);
        Choice(SceneRoles.Part.Receiver);
        if(mayBeBoth) Choice(SceneRoles.Part.Both);
        ImGui.EndCombo();
    }

    // (under the table: what the giver does with the receiver, added - and everything posed, cleared and sped up)
    private void DrawScene(float width, int actors) {
        var scale = Look.Scale;
        var posing = Client.IsGPosing;
        var actions = GposeActions.PoseActions;
        sceneAction = Math.Clamp(sceneAction, 0, actions.Length - 1);
        if(!posing && GposeOnly(actions[sceneAction].Type)) sceneAction = 0;
        var btnH = ImGui.GetFrameHeight();
        ImGui.SetNextItemWidth(MathF.Min(128f * scale, width * 0.32f));
        if(ImGui.BeginCombo("##actorsstripaction", actions[sceneAction].Label)) {
            for(var i = 0; i < actions.Length; i++) {
                if(!posing && GposeOnly(actions[i].Type)) continue;
                if(i > 0 && GposeOnly(actions[i].Type) && actions[i - 1].Type is < 2 or 6) { ImGui.Separator(); ImGui.TextColored(UiTheme.TextMuted, "其他"); }
                if(ImGui.Selectable($"{actions[i].Label}##actorsstripaction{i}", i == sceneAction)) sceneAction = i;
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        var (giver, receiver) = (roles.Giver, roles.Receiver);
        var valid = giver != 0 && receiver != 0 && (giver != receiver || actions[sceneAction].Type == 1);
        ImGui.BeginDisabled(!valid);
        var addW = MathF.Round(ImGui.CalcTextSize("添加到场景").X + 28f * scale);
        if(UiTheme.SoftButton("actorsstrip_add", "添加到场景", FontAwesomeIcon.Plus, addW, btnH, primary: true)) {
            if(!config.DpsOn && actions[sceneAction].Type is 0 or 1 or 6) { config.DpsOn = true; save(); }   // (a DPS only)
            roles.Used();
            links.AddSceneLink(giver, receiver, sceneAction);
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        var clrW = MathF.Round(ImGui.CalcTextSize("清除").X + 28f * scale);
        if(UiTheme.SoftButton("actorsstrip_clear", "清除", FontAwesomeIcon.TrashAlt, clrW, btnH, danger: true)) posedDps.Clear();
        if(actors >= 2) speedSlider(width, "此处编排的所有 DPS 互动的播放速度");
    }

    // (the warning while the mouse is an actor's - then what there is to say of the one picked, else of the last spawn
    // that didn't come off)
    private void DrawSaid() {
        if(ownActors.ControlOn) ImGui.TextColored(UiTheme.Danger, "正在控制演员！");
        var said = ownActors.OfMine(actorSettings.EditedActor)?.Note is { Length: > 0 } note ? note : ownActors.Said;
        if(said.Length == 0) return;
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(UiTheme.TextMuted, said);
        ImGui.PopTextWrapPos();
    }

    // (a name cut short where it would run well past its column)
    private static string Clip(string text, float width) {
        if(ImGui.CalcTextSize(text).X <= width * 2f) return text;
        while(text.Length > 8 && ImGui.CalcTextSize(text + "...").X > width * 2f) text = text[..^4];
        return text + "...";
    }
}
