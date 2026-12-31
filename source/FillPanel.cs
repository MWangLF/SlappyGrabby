using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GrabbySlappy;

/// <summary>Shows per-spot tap and hold controls while crossing from the heart's Push out icon.</summary>
internal sealed class FillPanel {
    private double until, began;
    private Vector2 anchor;
    private int pressed = -1;
    private bool holding;

    internal bool Open(double now) => now < until || pressed >= 0;

    internal void Hover(Vector2 at, double now) {
        anchor = at;
        until = now + .45;
    }

    internal void Close(Flood flood) {
        if(holding) flood.PushOut(pressed, 0);
        holding = false;
        pressed = -1;
        until = 0;
    }

    internal void Draw(Flood flood, double now, float scale) {
        if(!Open(now) || !flood.Levels.Any) { Close(flood); return; }
        var dark = UiHost.Dark;
        using var theme = UiTheme.PushWindow(dark, floating: true);
        var view = ImGui.GetMainViewport();
        var unit = ImGui.GetFontSize();
        const string hint = "轻点排出 50 单位，按住持续排出更多。";
        var style = ImGui.GetStyle();
        var gap = style.ItemSpacing.X;
        var label = Math.Max(ImGui.CalcTextSize("阴部").X, ImGui.CalcTextSize("后庭").X);
        var button = ImGui.CalcTextSize("排出").X + 2 * style.FramePadding.X;
        var fixedWidth = label + button + 2 * gap;
        var bar = Math.Max(unit * 9, ImGui.CalcTextSize(hint).X - fixedWidth);
        var width = MathF.Ceiling(fixedWidth + bar + 2 * style.WindowPadding.X);
        var x = anchor.X + 24 * scale;
        if(x + width > view.Pos.X + view.Size.X) x = anchor.X - 24 * scale - width;
        var pos = Vector2.Clamp(new(x, anchor.Y - unit * 2), view.Pos, Vector2.Max(view.Pos, view.Pos + view.Size - new Vector2(width, unit * 8)));
        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos(UiTheme.Snap(pos), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(width, 0), ImGuiCond.Always);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoDocking;
        var down = false;
        if(ImGui.Begin("##slappyfill", flags)) {
            if(ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)) until = now + .45;
            for(var h = 0; h < 2; h++) {
                var amount = flood.Levels.Amount(h);
                if(amount <= 0) continue;
                var ratio = amount / FillLevels.Capacity(h);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.Text, h == 0 ? "阴部" : "后庭");
                ImGui.SameLine(style.WindowPadding.X + label + gap);
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, ratio > 1 ? UiTheme.Warning : UiTheme.Accent);
                ImGui.ProgressBar(Math.Min(ratio, 1), new Vector2(bar, ImGui.GetFrameHeight()), $"{MathF.Ceiling(ratio * 100)}%");
                ImGui.PopStyleColor();
                ImGui.SameLine();
                ImGui.BeginDisabled(flood.Levels.Active >= 0 && (flood.Levels.Active != h || flood.Levels.Overflow));
                ImGui.Button(h == 0 ? "排出##front" : "排出##rear");
                if(ImGui.IsItemActivated() && flood.PushOut(h, 50)) {
                    pressed = h;
                    began = now;
                }
                if(pressed == h && ImGui.IsItemActive()) {
                    down = true;
                    until = now + .45;
                    // Extend the initial half-second before its last frame, without restarting the stream.
                    if(!holding && now - began >= .45) holding = flood.PushOut(h, -1);
                }
                ImGui.EndDisabled();
            }
            ImGui.TextColored(UiTheme.TextMuted, hint);
        }
        ImGui.End();
        if(!down && pressed >= 0) {
            if(holding) flood.PushOut(pressed, 0);
            holding = false;
            pressed = -1;
        }
    }
}
