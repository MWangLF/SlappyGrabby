using System;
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
        ImGui.SetNextWindowSize(new System.Numerics.Vector2(300, 0) * UiScale, ImGuiCond.FirstUseEver);
        if(ImGui.Begin("座位微调###slappyseat", ref open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing)) {
            Look.PanelHeading("调整位置", FontAwesomeIcon.ArrowsAlt, 270 * UiScale);
            var by = seats.Nudge; var (up, ahead, left, turn) = (by.Up * 100, by.Ahead * 100, by.Left * 100, by.Turn * 180 / MathF.PI);
            var moved = Slide("上下", ref up, SeatNudge.Low * 100, SeatNudge.High * 100, "%.0f 厘米") | Slide("前后", ref ahead, -SeatNudge.Side * 100, SeatNudge.Side * 100, "%.0f 厘米")
                | Slide("左右", ref left, -SeatNudge.Side * 100, SeatNudge.Side * 100, "%.0f 厘米") | Slide("朝向", ref turn, -180, 180, "%.0f°");
            if(moved) seats.Nudge = new(left / 100, up / 100, ahead / 100, turn * MathF.PI / 180);
            ImGui.BeginDisabled(!by.Any);
            if(Look.ToolButton("恢复原位", FontAwesomeIcon.Undo, 270 * UiScale, Look.PanelAccent, hint: "回到刚坐下时的位置。")) seats.Nudge = default;
            Look.PanelOutline(false);
            ImGui.EndDisabled();
        }
        ImGui.End();
    }
    private static bool Slide(string name, ref float value, float least, float most, string says) {
        ImGui.SetNextItemWidth(190 * UiScale); var moved = ImGui.SliderFloat(name, ref value, least, most, says, ImGuiSliderFlags.AlwaysClamp);
        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { value = 0; moved = true; }
        if(ImGui.IsItemHovered() && !ImGui.IsItemActive()) PluginTip.Text("右键点击可重置。");
        return moved;
    }
}
