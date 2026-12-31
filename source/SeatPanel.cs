using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

/// <summary>A small window to move yourself about on what you sit on.</summary>
internal sealed class SeatPanel {
    private bool open;
    internal void Toggle() => open = !open;
    internal void Close() => open = false;

    internal void Draw(Seats seats) {
        if(!open) return;
        var dark = UiHost.Dark;
        var s = UiTheme.Scale;
        UiTheme.PinToMainViewport();
        using var theme = UiTheme.PushWindow(dark, floating: true);
        ImGui.SetNextWindowSize(new Vector2(304, 0) * s, ImGuiCond.FirstUseEver);
        if(ImGui.Begin("座位微调###slappyseat", ref open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoDocking)) {
            var wide = MathF.Round(276f * s);
            Look.PanelHeading("调整位置", FontAwesomeIcon.ArrowsAlt, wide);
            var by = seats.Nudge;
            var (up, ahead, left, turn) = (by.Up * 100, by.Ahead * 100, by.Left * 100, by.Turn * 180 / MathF.PI);
            var moved = false;
            using(UiTheme.Card("seat_nudge", dark, padding: 10f)) {
                moved = Slide("上下", ref up, SeatNudge.Low * 100, SeatNudge.High * 100, "%.0f 厘米")
                    | Slide("前后", ref ahead, -SeatNudge.Side * 100, SeatNudge.Side * 100, "%.0f 厘米")
                    | Slide("左右", ref left, -SeatNudge.Side * 100, SeatNudge.Side * 100, "%.0f 厘米")
                    | Slide("朝向", ref turn, -180, 180, "%.0f°");
            }
            if(moved) seats.Nudge = new(left / 100, up / 100, ahead / 100, turn * MathF.PI / 180);
            ImGui.Spacing();
            ImGui.BeginDisabled(!by.Any);
            if(UiTheme.SoftButton("seat_reset", "恢复原位", FontAwesomeIcon.Undo, wide, MathF.Round(28f * s))) seats.Nudge = default;
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("回到刚坐下时的位置。");
            ImGui.EndDisabled();
        }
        ImGui.End();
    }

    private static bool Slide(string name, ref float value, float least, float most, string says) {
        var s = UiTheme.Scale;
        var labelW = MathF.Round(44f * s);
        var ctrlW = MathF.Max(120f * s, UiTheme.InnerAvailWidth - labelW);
        var rowX = ImGui.GetCursorPosX();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(UiTheme.TextSoft, name);
        ImGui.SameLine(rowX + labelW);
        ImGui.SetNextItemWidth(ctrlW);
        var moved = ImGui.SliderFloat($"##seat_{name}", ref value, least, most, says, ImGuiSliderFlags.AlwaysClamp);
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { value = 0; moved = true; }
        if(ImGui.IsItemHovered() && !ImGui.IsItemActive()) PluginTip.Text("右键点击可重置。");
        return moved;
    }
}
