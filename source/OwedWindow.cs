using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;

namespace GrabbySlappy;

/// <summary>Who owes whom from the tables, and what's been settled.</summary>
internal sealed class OwedWindow(GameParts parts, CardTables cards, TablePeople people, Owed owes) : FitWindow(parts, "账目结算###GrabbySlappyOwed") {
    protected override (Vector2 At, Vector2 Pivot) First { get { var view = GameRoom.Now; return (view.Pos + new Vector2(view.Size.X - 30 * UiScale, view.Size.Y * .4f), new(1, .5f)); } }
    protected override void Body(float width) {
        var owed = owes.All; if(owed.Length == 0) { ImGui.TextDisabled("当前没有任何待结算账目。"); return; } var n = 0;
        foreach(var o in owed) {
            ImGui.PushID(n++); if(n > 1) ImGui.Separator(); var much = CardRules.Full(o.Much); ImGui.TextUnformatted(o.Mine ? "你应付给 " + o.Name : o.Name + " 应付给你"); ImGui.SameLine(ImGui.GetStyle().WindowPadding.X + width - ImGui.CalcTextSize(much).X); ImGui.TextColored(o.Mine ? Look.Amber : Look.Teal, much);
            var moved = o.Mine ? Math.Clamp(o.GilThen - people.Gil(), 0, o.Much) : Math.Clamp(people.Gil() - o.GilThen, 0, o.Much); var trades = (o.Much + 999_999) / 1_000_000; Note(o.Sent && !o.Mine ? "对方已标记支付。" : o.Sent ? "等待对方确认收款。" : moved > 0 && moved < o.Much && owed.Length == 1 ? $"之后已{(o.Mine ? "支出" : "收到")}：{CardRules.Short(moved)}。" : o.Theirs ? "按对方插件在你离开期间记录的账目。" : trades > 1 ? $"需分 {trades} 次交易（每次上限 100 万）。" : "一次交易即可结清。");
            if(o.Mine && o.Sent) { if(Button("忽略此项", FontAwesomeIcon.Trash, width, Look.Coral)) { owes.Forget(o); } } else { var half = (width - Gap) / 2; if(!(o.Mine && o.Sent)) { var here = owes.Here(o) != 0; if(Button("发起交易", FontAwesomeIcon.HandHoldingUsd, half, Look.Amber, here) && owes.Trade(o) is { } why) cards.CardWarns(why); if(!here && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("对方不在附近。"); ImGui.SameLine(); } if(Button(o.Mine ? "我已支付" : "我已收到", FontAwesomeIcon.Check, half, Look.Teal)) { cards.CardPaid(o.Who, o.Mine, o.Table); owes.Settled(o); } } ImGui.PopID();
        }
        ImGui.Separator(); Note("单次交易上限为 100 万金币，更大金额可通过部队储物柜或互相交易道具结算。");
    }
}
