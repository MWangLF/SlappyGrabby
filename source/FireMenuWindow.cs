using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

namespace GrabbySlappy;

/// <summary>A rocket or a battery: what it does, in which colours, how high.</summary>
internal sealed class FireMenuWindow(GameParts parts, Fireworks works) : FitWindow(parts, "烟花###GrabbySlappyFire") {
    protected override (Vector2 At, Vector2 Pivot) First { get { var view = GameRoom.Now; return (view.Pos + new Vector2(view.Size.X - 30 * UiScale, view.Size.Y * .4f), new(1, .5f)); } }
    private static readonly string[] Bursts = FireShow.Rockets.Select(FireShow.NameOf).ToArray();
    protected override void Body(float width) {
        if(!its.Props.Find(works.fireAsks, out var item) || item.Going || its.Props.Scene is not { } scene || SelfActor() is not { } me || item.P.Rig.Kind != "firework" || !works.FireMine(item)) { works.FireAsksNoMore(); return; }
        var prop = item.P; var rocket = prop.Rig.Fires == "rocket"; var over = scene.FireOver(prop); var goes = prop.Lit && !over; var fire = prop.Fire; Look.PanelHeading(rocket ? "你的冲天炮" : "你的礼花筒", FontAwesomeIcon.Star, width);
        ImGui.BeginDisabled(goes);
        if(rocket) { var now = Array.IndexOf(FireShow.Rockets, (FireStyle)fire.Style); var next = Grid("burst", Bursts, now, width, 3); if(next != now) works.FireSaid(item, fire with { Style = (int)FireShow.Rockets[next] }); }
        else { var next = Grid("show", FireShow.Shows, fire.Style, width, 3); if(next != fire.Style) works.FireSaid(item, fire with { Style = next }); }
        ImGui.Spacing(); fire = prop.Fire; if(Sparks("one", "主配色", "随机", fire.A, width) is var a && a != fire.A) works.FireSaid(item, fire with { A = a, B = a < 0 ? -1 : fire.B }); fire = prop.Fire; if(fire.A >= 0 && Sparks("two", "副配色", "同上", fire.B, width) is var b && b != fire.B) works.FireSaid(item, fire with { B = b });
        var rest = Label("高度", width); var high = prop.Fire.High; ImGui.SetNextItemWidth(rest); if(ImGui.SliderInt("##high", ref high, FireSet.Lowest, FireSet.Highest, "%d 米")) scene.SetFire(prop.Id, prop.Fire with { High = Math.Clamp(high, FireSet.Lowest, FireSet.Highest) }); if(ImGui.IsItemDeactivatedAfterEdit()) works.FireSaid(item, prop.Fire);
        Percent("尺寸", prop.Fire.Wide, (f, v) => f with { Wide = v }); if(!rocket) { Percent("速度", prop.Fire.Pace, (f, v) => f with { Pace = v }); rest = Label("发数", width); var once = FireShow.Of("cake", prop.Fire.Style, null, null, prop.Fire.High, 1).Shots.Length; var many = Picks("shots", Enumerable.Range(1, FireSet.MostRounds).Select(i => (once * i).ToString()).ToArray(), prop.Fire.Rounds - 1, rest) + 1; if(many != prop.Fire.Rounds) works.FireSaid(item, prop.Fire with { Rounds = many }); }
        void Percent(string says, int now, Func<FireSet, int, FireSet> set) { var room = Label(says, width); var v = now; ImGui.SetNextItemWidth(room); if(ImGui.SliderInt("##" + says, ref v, FireSet.Least, FireSet.Most, "%d%%")) scene.SetFire(prop.Id, set(prop.Fire, Math.Clamp(v, FireSet.Least, FireSet.Most))); if(ImGui.IsItemDeactivatedAfterEdit()) works.FireSaid(item, prop.Fire); }
        if(Fireworks.FirePapers(prop) is { Length: > 0 } sets) { rest = Label("包装纸", width); ImGui.SetNextItemWidth(rest); if(ImGui.BeginCombo("##paper", sets.FirstOrDefault(s => s.Dyes == item.Dyes).Name ?? "默认外观")) { foreach(var (name, dyes) in sets) if(ImGui.Selectable(name, dyes == item.Dyes)) works.FirePaper(item, dyes); ImGui.EndCombo(); } }
        ImGui.EndDisabled(); ImGui.Spacing(); var half = (width - Gap) / 2;
        if(goes) Note("正在燃放……"); else if(over) { if(Button("再次点燃", FontAwesomeIcon.Fire, half, Look.Teal, hint: "会自动换上一枚新的并点燃。")) works.FireLight(item, its.Doings.RpHandFor(me.Address, prop.Grip.At)); ImGui.SameLine(); if(Button("换一枚新的", FontAwesomeIcon.Redo, half, Look.PanelAccent)) works.FireAgain(item); Note("已燃尽：几秒后会自动消失，除非再次点燃。"); }
        else { if(Button("亲手点燃", FontAwesomeIcon.Fire, half, Look.Teal, hint: "用打火机亲手点燃，请站近一些。")) works.FireLight(item, its.Doings.RpHandFor(me.Address, prop.Grip.At)); ImGui.SameLine(); if(Button("远程燃放", FontAwesomeIcon.Magic, half, Look.PanelAccent, hint: "在当前位置直接引燃。") && works.FireFits(item)) scene.SetLit(me.Address, prop.Id, true); }
        Note("按住 Shift 拖动可移动位置。下一枚烟花将沿用此配置。");
    }
    /// <summary>One of a few, so many to a row.</summary>
    private static int Grid(string id, string[] names, int now, float width, int row) { ImGui.PushID(id); var one = (width - (row - 1) * Gap) / row; for(var i = 0; i < names.Length; i++) { if(i % row > 0) ImGui.SameLine(); if(Look.PanelChoice(names[i], one, i == now)) now = i; Look.PanelOutline(i == now); } ImGui.PopID(); return now; }
    /// <summary>Which colour: a dot each, and none of them.</summary>
    private static int Sparks(string id, string says, string none, int now, float width) {
        ImGui.PushID(id); var rest = Label(says, width); var from = ImGui.GetCursorPosX(); var wide = 3.6f * Em; if(Look.PanelChoice(none, wide, now < 0)) now = -1; Look.PanelOutline(now < 0); var high = ImGui.GetFrameHeight(); var x = wide + Gap;
        for(var i = 0; i < FireShow.Hues.Length; i++) {
            if(x + high <= rest + .5f) { ImGui.SameLine(from + x); x += high + Gap * .6f; } else { ImGui.SetCursorPosX(from); x = high + Gap * .6f; } var (name, at) = FireShow.Hues[i];
            if(ImGui.ColorButton("##hue" + i, new Vector4(at, 1), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoAlpha | ImGuiColorEditFlags.NoDragDrop, new Vector2(high))) now = i; if(now == i) ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin() - Vector2.One, ImGui.GetItemRectMax() + Vector2.One, ImGui.GetColorU32(UiTheme.BorderActive), 3 * UiScale, ImDrawFlags.None, 1.8f * UiScale); if(ImGui.IsItemHovered()) PluginTip.Text(name);
        }
        ImGui.PopID(); return now;
    }
}
