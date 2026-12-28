using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>Draws animated pill-shaped ImGui toggle switches styled with the active UiTheme.</summary>
internal static class Toggles {
    private static uint slidingToggle;
    private static double slideUntil;
    internal static float ToggleWidth => ImGui.GetFrameHeight() * 1.65f;

    internal static bool UiToggle(string label, ref bool value) {
        var top = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var width = ToggleWidth;
        var style = ImGui.GetStyle();
        var split = label.IndexOf("##", StringComparison.Ordinal);
        var text = label.AsSpan(0, split < 0 ? label.Length : split);
        var caption = text.IsEmpty ? Vector2.Zero : ImGui.CalcTextSize(text);
        var gap = text.IsEmpty ? 0 : style.ItemInnerSpacing.X;
        var size = new Vector2(width + gap + caption.X, MathF.Max(height, caption.Y));
        var clicked = ImGui.InvisibleButton(label, size);
        if(clicked) value = !value;
        DrawToggleTrack(label, value, clicked, top, width, height);
        if(!text.IsEmpty) ImGui.GetWindowDrawList().AddText(top + new Vector2(width + gap, (size.Y - caption.Y) / 2), ImGui.GetColorU32(ImGuiCol.Text), text);
        return clicked;
    }

    internal static void DrawToggleTrack(string label, bool value, bool clicked, Vector2 top, float width, float height) {
        var now = ImGui.GetTime();
        if(clicked) {
            slidingToggle = ImGui.GetID(label);
            slideUntil = now + 0.14;
        }
        var progress = value ? 1f : 0f;
        if(now < slideUntil && slidingToggle == ImGui.GetID(label)) {
            var remaining = (float)((slideUntil - now) / 0.14);
            progress += (value ? -1 : 1) * remaining * remaining;
        }
        var draw = ImGui.GetWindowDrawList();
        var over = ImGui.IsItemHovered();
        var radius = height * 0.44f;
        var centre = top + new Vector2(0, height / 2);
        var min = centre - new Vector2(0, radius);
        var max = centre + new Vector2(width, radius);
        var off = over ? UiTheme.FrameBgHovered : UiTheme.FrameBg;
        var on = over ? UiTheme.AccentHover : UiTheme.Accent;
        var track = Vector4.Lerp(off, on, progress);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(track), radius);
        draw.AddRect(min, max, ImGui.GetColorU32(over ? UiTheme.BorderActive : UiTheme.Border), radius);
        var knob = Vector4.Lerp(UiTheme.CurrentDark ? UiTheme.TextSoft : UiTheme.CardBg, UiTheme.OnAccent, progress);
        draw.AddCircleFilled(centre + new Vector2(radius + progress * (width - 2 * radius), 0), MathF.Max(radius - 2f * ImGui.GetIO().FontGlobalScale, radius * 0.78f), ImGui.GetColorU32(knob), 20);
    }
}
