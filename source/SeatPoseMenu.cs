using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using static GrabbySlappy.Look;

namespace GrabbySlappy;

/// <summary>How you sit, all of it in one menu under its button: which way, in the water or up on the rim, where your arms go, whether an emote has your legs too.</summary>
internal sealed class SeatPoseMenu {
    private const string Id = "##slappyseatpose";
    private bool wanted, open;
    private Vector2 at, pivot;

    /// <summary>(Its button) up, or shut if it was: a click beside a menu has shut that by then.</summary>
    internal void Toggle() => wanted = !open;
    /// <summary>By its button: under that, or over it where there's no room below - never out of the screen.</summary>
    internal void By(Vector2 button, float half, GameRoom view) {
        var up = button.Y > view.From.Y + view.Whole.Y / 2; var wide = 280 * UiScale; pivot = new(0, up ? 1 : 0);
        at = new(Math.Clamp(button.X, view.From.X, MathF.Max(view.From.X, view.From.X + view.Whole.X - wide)), button.Y + (up ? -half : half));
    }

    /// <summary>(In the window its button's in)</summary>
    /// <param name="side">You're sat on a pool's side, not on a seat.</param>
    internal void Draw(Seats seats, SitPoses poses, PoolSide? side = null) {
        if(wanted) { ImGui.OpenPopup(Id); wanted = false; }
        ImGui.SetNextWindowPos(at, ImGuiCond.Appearing, pivot);
        open = PluginTip.BeginPopup(Id); if(!open) return;
        try {
            var wide = 250 * UiScale; var gap = ImGui.GetStyle().ItemSpacing.X; var half = (wide - gap) / 2; var many = poses.Many;
            if(many > 1) {
                PanelHeading("坐姿", FontAwesomeIcon.Chair, wide);
                var row = Math.Min(many, 5); var each = (wide - gap * (row - 1)) / row;
                for(var i = 0; i < many; i++) { if(i % row != 0) ImGui.SameLine(); if(Choice("way", $"{i + 1}", each, poses.Mine == i)) poses.Mine = i; }
            }
            if(seats.Yours is { P.Rig.Wet: > 0, P.Rig.Sits.Length: > 0 }) {
                PanelHeading("位置", FontAwesomeIcon.HotTub, wide);
                if(Choice("where", "泡在水里", half, !seats.OnRim) && seats.OnRim) seats.Rim(); ImGui.SameLine(); if(Choice("where", "坐在池沿", half, seats.OnRim) && !seats.OnRim) seats.Rim();
                PanelHeading("手臂", FontAwesomeIcon.HandPaper, wide);
                if(Choice("arms", "搭在池沿", half, seats.Arms)) seats.Arms = true; ImGui.SameLine(); if(Choice("arms", "自由活动", half, !seats.Arms)) seats.Arms = false;
            }
            if(side != null) {
                PanelHeading("双手", FontAwesomeIcon.HandPaper, wide);
                if(Choice("arms", "搭在池边", half, side.Arms)) side.Sit(true, side.Legs); ImGui.SameLine(); if(Choice("arms", "自由活动", half, !side.Arms)) side.Sit(false, side.Legs);
            }
            var legs = side?.Legs ?? seats.Legs;
            PanelHeading("身体姿势", FontAwesomeIcon.Walking, wide);
            if(Choice("legs", "固定姿势", half, !legs)) Legs(false); ImGui.SameLine(); if(Choice("legs", "自由动作", half, legs)) Legs(true);
            if(ImGui.IsItemHovered()) PluginTip.Text("情感动作将完整播放（包含臀部、双腿与双臂），仅保持你的落座位置不变。");
        } finally { PluginTip.EndPopup(); }
        void Legs(bool free) { if(side != null) side.Sit(side.Arms, free); else seats.Legs = free; }
    }
    private static bool Choice(string of, string name, float wide, bool on) { ImGui.PushID(of); var clicked = PanelChoice(name, wide, on); PanelOutline(on); ImGui.PopID(); return clicked; }
}
