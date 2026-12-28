using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

internal sealed partial class MainPanel {
    private bool alignNudgeOpen;
    private BezierTween alignChevron;

    private void DrawAlignmentSection(float width) {
        var s = UiTheme.Scale;
        var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
        var size = new Vector2(width, MathF.Round(26f * s));
        if(ImGui.InvisibleButton("##dpsAlignment", size)) alignNudgeOpen = !alignNudgeOpen;
        var hover = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var level = UiTheme.HoverLevel(ImGui.GetID("##dpsAlignmentHover"), hover, down);
        var open = alignChevron.Step(alignNudgeOpen ? 1f : 0f, UiTheme.DeltaTime, CollapsibleSectionAnimation.Duration, CurveMode.EaseInOut);
        var draw = ImGui.GetWindowDrawList();
        var fill = Vector4.Lerp(UiTheme.TileBg, UiTheme.TileHover, level);
        UiTheme.DrawBevelBox(draw, at, at + size, fill, UiTheme.BorderSubtle, UiTheme.ControlRounding, down, shadow: true, hovered: hover);
        var mid = at.Y + size.Y / 2;
        UiTheme.Label(draw, new Vector2(at.X + 10 * s, mid), width - 36 * s, "对齐微调", UiTheme.Text);
        UiTheme.DrawChevron(draw, new Vector2(at.X + width - 14 * s, mid), 9 * s, open, UiTheme.Highlight);
        UiTheme.Hint("参与 DPS 时，用 SimpleHeels 微调自己的位置和朝向。自动对齐后会在对齐结果上调整。");
        UiTheme.Collapsible("dpsAlignment", alignNudgeOpen, DrawAlignmentInputs);
    }

    private void DrawAlignmentInputs() {
        var lineUps = extras.LineUps;
        var ready = lineUps.NudgeReady;
        var by = lineUps.Nudge;
        var turn = lineUps.NudgeTurn;
        var changed = false;
        var s = UiTheme.Scale;
        var width = MathF.Floor(UiTheme.InnerAvailWidth);
        var gap = MathF.Round(12f * s);
        var labelWidth = ImGui.CalcTextSize("下 / 上").X + ImGui.GetStyle().ItemInnerSpacing.X;
        var paired = width >= 2 * (labelWidth + 82 * s) + gap;
        var column = paired ? MathF.Floor((width - gap) / 2) : width;

        void NextColumn() {
            if(paired) ImGui.SameLine(0f, column + gap - ImGui.GetItemRectSize().X);
        }

        void Field(string label, ref float value, bool rotation = false) {
            ImGui.SetNextItemWidth(MathF.Max(1, column - labelWidth));
            changed |= ImGui.DragFloat(label, ref value, rotation ? 0.1f : 0.05f, 0f, 0f, rotation ? "%.1f°" : "%.2f cm");
            UiTheme.Hint(ready ? "左右拖动调整，Shift 加速，Alt 精调。\n按住 Ctrl 点击可直接输入数值。" : "仅在你参与 DPS 时可调节。需要启用 SimpleHeels。");
        }

        ImGui.BeginDisabled(!ready);
        try {
            Field("下 / 上##aligny", ref by.Y);
            NextColumn();
            Field("后 / 前##alignz", ref by.Z);
            Field("左 / 右##alignx", ref by.X);
            NextColumn();
            Field("旋转##alignturn", ref turn, true);
            if(UiTheme.SoftButton("alignreset", "重置")) { by = Vector3.Zero; turn = 0f; changed = true; }
            UiTheme.Hint("清除本次微调，保留自动对齐的位置和朝向。");
        } finally { ImGui.EndDisabled(); }
        UiTheme.SameLineCenteredText(ready ? "需要 SimpleHeels" : "参与 DPS 后可调节", UiTheme.TextMuted);
        if(!ready || !changed || !float.IsFinite(by.X) || !float.IsFinite(by.Y) || !float.IsFinite(by.Z) || !float.IsFinite(turn)) return;
        lineUps.Put(by, WrapDegrees(turn));
    }
}
