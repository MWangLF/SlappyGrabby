using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>The actor presets as the player sees them: in the spawn menu, and in a window where they're edited.</summary>
internal sealed class ActorPresetsWindow(ActorPresets presets, Actors ownActors) {
    private bool open;
    private ActorPreset? edited;
    private string search = string.Empty;
    private List<(Guid Id, string Name)> collections = new(), designs = new(), profiles = new();
    private List<(string From, ActorPreset Preset)> ofOthers = new();

    /// <summary>(The spawn menu opening) Plappy's and Instant Edit's read again.</summary>
    internal void ReadOfOthers() => ofOthers = presets.OfOthers();

    private void ReadChoices() => (collections, designs, profiles) = presets.Choices();

    /// <summary>(The spawn menu) the presets: yours, then Plappy's and Instant Edit's - and the editor.</summary>
    internal void DrawMenu() {
        ImGui.Separator();
        ActorPreset? spawn = null;
        foreach(var preset in presets.Mine)
            if(ImGui.Selectable($"{preset.Name}##preset{preset.Id}")) spawn = preset;
        foreach(var (from, preset) in ofOthers)
            if(ImGui.Selectable($"{preset.Name} ({from})##theirs{preset.Id}")) spawn = preset;
        if(ImGui.Selectable("编辑预设……")) { open = true; edited = null; ReadChoices(); }
        if(spawn != null) ownActors.SpawnActorPreset(spawn);
    }

    /// <summary>Themed spawn popup section preserving all local, Plappy, and Instant Edit actor presets.</summary>
    internal void DrawThemedMenu(float width, float s) {
        var draw = ImGui.GetWindowDrawList();
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var sepY = MathF.Floor(at.Y + 4f * s);
        draw.AddLine(new Vector2(at.X, sepY), new Vector2(at.X + width, sepY), ImGui.GetColorU32(UiTheme.Separator), 1f);
        ImGui.Dummy(new Vector2(width, MathF.Round(8f * s)));

        ActorPreset? spawn = null;
        foreach(var preset in presets.Mine) {
            if(DrawPresetMenuRow($"preset_{preset.Id}", FontAwesomeIcon.Star, preset.Name, null, width, s)) {
                spawn = preset;
                UiTheme.CloseCurrentPopup();
            }
        }
        foreach(var (from, preset) in ofOthers) {
            if(DrawPresetMenuRow($"theirs_{preset.Id}", FontAwesomeIcon.UserTag, preset.Name, from, width, s)) {
                spawn = preset;
                UiTheme.CloseCurrentPopup();
            }
        }
        if(presets.Mine.Count > 0 || ofOthers.Count > 0) ImGui.Dummy(new Vector2(0f, MathF.Round(3f * s)));
        if(UiDrawerShell.DrawPickOption("edit_presets", FontAwesomeIcon.SlidersH, "编辑预设…", "管理本地、Plappy 与 Instant Edit 预设", width, s)) {
            open = true;
            edited = null;
            ReadChoices();
            UiTheme.CloseCurrentPopup();
        }
        if(spawn != null) ownActors.SpawnActorPreset(spawn);
    }

    private static bool DrawPresetMenuRow(string id, FontAwesomeIcon icon, string name, string? source, float width, float s) {
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var h = MathF.Round(26f * s);
        var size = new Vector2(MathF.Floor(width), h);
        var clicked = ImGui.InvisibleButton("##ap_" + id, size);
        var hovered = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var hov = UiTheme.HoverLevel(ImGui.GetID("##aph_" + id), hovered, down);
        var draw = ImGui.GetWindowDrawList();
        if(hov > 0.01f || down) {
            var fill = down ? UiTheme.AccentSoft : UiTheme.WithAlpha(UiTheme.TileHover, UiTheme.TileHover.W * hov);
            draw.AddRectFilled(at, at + size, ImGui.GetColorU32(fill), UiTheme.ControlRounding);
        }
        var midY = MathF.Floor(at.Y + h * 0.5f);
        UiTheme.DrawIcon(draw, icon, new Vector2(at.X + MathF.Round(12f * s), midY), UiTheme.Mix(UiTheme.Highlight, UiTheme.Accent, hov));
        var badgeW = 0f;
        if(!string.IsNullOrEmpty(source)) {
            var tagSz = ImGui.CalcTextSize(source);
            var padX = MathF.Round(5f * s);
            var tagH = MathF.Round(16f * s);
            badgeW = MathF.Round(tagSz.X + padX * 2f);
            var tagMin = UiTheme.Snap(new Vector2(at.X + size.X - badgeW - MathF.Round(6f * s), midY - tagH * 0.5f));
            draw.AddRectFilled(tagMin, tagMin + new Vector2(badgeW, tagH), ImGui.GetColorU32(UiTheme.SurfaceBg), tagH * 0.5f);
            draw.AddText(UiTheme.Snap(new Vector2(tagMin.X + padX, tagMin.Y + (tagH - tagSz.Y) * 0.5f)), ImGui.GetColorU32(UiTheme.TextMuted), source);
            badgeW += MathF.Round(10f * s);
        }
        var textX = at.X + MathF.Round(26f * s);
        UiTheme.Label(draw, new Vector2(textX, midY), MathF.Max(16f, size.X - MathF.Round(32f * s) - badgeW), name, UiTheme.Text);
        return clicked;
    }

    internal void Draw() {
        if(!open) return;
        var s = UiTheme.Scale;
        var dark = UiHost.Dark;
        ImGui.SetNextWindowSize(new Vector2(400, 380) * s, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(340, 260) * s, new Vector2(900, 900) * s);
        UiTheme.PinToMainViewport();
        using var theme = UiTheme.PushWindow(dark, floating: true);
        if(ImGui.Begin("演员预设##slappyactorpresets", ref open, ImGuiWindowFlags.NoDocking)) {
            ActorPreset? gone = null, copy = null;
            using(UiTheme.Card("actor_presets_list", dark, padding: 10f)) {
                var cardW = UiTheme.InnerAvailWidth;
                var rowH = MathF.Round(28f * s);
                var btnSide = MathF.Round(22f * s);
                var gap = MathF.Round(4f * s);
                var draw = ImGui.GetWindowDrawList();
                var any = false;

                foreach(var preset in presets.Mine) {
                    if(any) ImGui.Dummy(new Vector2(0f, gap));
                    any = true;
                    ImGui.PushID(preset.Id.ToString());
                    var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var editingThis = edited?.Id == preset.Id;
                    var fill = editingThis ? UiTheme.AccentSoft : UiTheme.TileBg;
                    var border = editingThis ? UiTheme.BorderActive : UiTheme.BorderSubtle;
                    UiTheme.DrawBevelBox(draw, rowAt, rowAt + new Vector2(cardW, rowH), fill, border, UiTheme.ControlRounding, shadow: false);
                    var midY = MathF.Floor(rowAt.Y + rowH * 0.5f);
                    UiTheme.DrawIcon(draw, FontAwesomeIcon.Star, new Vector2(rowAt.X + MathF.Round(12f * s), midY), editingThis ? UiTheme.Highlight : UiTheme.TextMuted);
                    var rightW = btnSide * 2f + MathF.Round(10f * s);
                    UiTheme.Label(draw, new Vector2(rowAt.X + MathF.Round(26f * s), midY), MathF.Max(16f, cardW - MathF.Round(30f * s) - rightW), preset.Name, editingThis ? UiTheme.Highlight : UiTheme.Text);

                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X + cardW - btnSide * 2f - MathF.Round(8f * s), MathF.Floor(midY - btnSide * 0.5f)));
                    if(UiTheme.ToolButton($"pedit_{preset.Id}", FontAwesomeIcon.Pen, "编辑该预设", btnSide)) { edited = preset.Copy(); ReadChoices(); }
                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X + cardW - btnSide - MathF.Round(4f * s), MathF.Floor(midY - btnSide * 0.5f)));
                    if(UiTheme.ToolButton($"pdel_{preset.Id}", FontAwesomeIcon.TrashAlt, "按住 Ctrl 点击删除", btnSide, danger: true) && ImGui.GetIO().KeyCtrl) gone = preset;

                    ImGui.SetCursorScreenPos(rowAt);
                    ImGui.Dummy(new Vector2(cardW, rowH));
                    ImGui.PopID();
                }
                foreach(var (from, preset) in ofOthers) {
                    if(any) ImGui.Dummy(new Vector2(0f, gap));
                    any = true;
                    ImGui.PushID($"theirs{preset.Id}");
                    var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    UiTheme.DrawBevelBox(draw, rowAt, rowAt + new Vector2(cardW, rowH), UiTheme.SurfaceBg, UiTheme.BorderSubtle, UiTheme.ControlRounding, shadow: false);
                    var midY = MathF.Floor(rowAt.Y + rowH * 0.5f);
                    UiTheme.DrawIcon(draw, FontAwesomeIcon.UserTag, new Vector2(rowAt.X + MathF.Round(12f * s), midY), UiTheme.TextMuted);
                    UiTheme.Label(draw, new Vector2(rowAt.X + MathF.Round(26f * s), midY), MathF.Max(16f, cardW - MathF.Round(36f * s) - btnSide), $"{preset.Name} ({from})", UiTheme.TextSoft);
                    ImGui.SetCursorScreenPos(new Vector2(rowAt.X + cardW - btnSide - MathF.Round(4f * s), MathF.Floor(midY - btnSide * 0.5f)));
                    if(UiTheme.ToolButton($"pcopy_{preset.Id}", FontAwesomeIcon.Copy, $"复制到本地（不影响 {from} 中的原预设）", btnSide)) copy = preset;
                    ImGui.SetCursorScreenPos(rowAt);
                    ImGui.Dummy(new Vector2(cardW, rowH));
                    ImGui.PopID();
                }
                if(!any) ImGui.TextColored(UiTheme.TextMuted, "暂无演员预设，点击下方按钮添加。");
            }
            if(gone != null) {
                ownActors.RemoveOfPreset(gone.Id);
                if(edited?.Id == gone.Id) edited = null;
                presets.Delete(gone);
                ReadOfOthers();
            }
            if(copy != null) {
                presets.CopyIn(copy);
                ReadOfOthers();
            }

            ImGui.Spacing();
            if(edited == null) {
                if(UiTheme.SoftButton("preset_add", "添加预设", FontAwesomeIcon.Plus, ImGui.GetContentRegionAvail().X, MathF.Round(28f * s), primary: true)) {
                    edited = new ActorPreset { Id = Guid.NewGuid() };
                    ReadChoices();
                }
            } else {
                using(UiTheme.Card("actor_preset_edit", dark, padding: 10f))
                    DrawEditor(edited);
            }
        }
        ImGui.End();
    }

    private void DrawEditor(ActorPreset preset) {
        var name = preset.Name;
        if(ImGui.InputTextWithHint("名称", "名字 姓氏", ref name, 40)) preset.Name = name;
        var problem = presets.Problem(preset.Name, preset.Id);
        if(problem != null) ImGui.TextColored(UiTheme.Warning, problem);
        preset.Collection = Pick("合集", "按 Penumbra 分配", preset.Collection, collections);
        preset.Design = Pick("外观设计", "无", preset.Design, designs);
        preset.Profile = Pick("体型配置", "无", preset.Profile, profiles);
        ImGui.Spacing();
        ImGui.BeginDisabled(problem != null);
        if(UiTheme.SoftButton("preset_save", "保存", FontAwesomeIcon.Check, primary: true)) {
            preset.Name = preset.Name.Trim();
            ownActors.RemoveOfPreset(preset.Id);
            edited = null;
            presets.Keep(preset);
            ReadOfOthers();
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if(UiTheme.SoftButton("preset_cancel", "取消", FontAwesomeIcon.Times)) edited = null;
        ImGui.Spacing();
        ImGui.TextColored(UiTheme.TextMuted, "当该演员在场时，其预设合集会在 Penumbra 中分配给此名称，\n演员消失后自动收回。");
    }

    private ActorLink? Pick(string label, string none, ActorLink? now, List<(Guid Id, string Name)> all) {
        // (nothing to pick from: the other plugin may just not be running)
        var shown = now == null ? none : all.Any(a => a.Id == now.Id) ? all.First(a => a.Id == now.Id).Name : all.Count == 0 ? now.Name : $"{now.Name}（已不存在）";
        if(!ImGui.BeginCombo(label, shown, ImGuiComboFlags.HeightLarge)) return now;
        if(ImGui.IsWindowAppearing()) search = string.Empty;
        ImGui.InputTextWithHint("##search", "搜索", ref search, 60);
        if(ImGui.Selectable(none, now == null)) now = null;
        foreach(var (id, name) in all)
            if(name.Contains(search, StringComparison.CurrentCultureIgnoreCase) && ImGui.Selectable($"{name}##{id}", id == now?.Id))
                now = new ActorLink { Id = id, Name = name };
        ImGui.EndCombo();
        return now;
    }
}
