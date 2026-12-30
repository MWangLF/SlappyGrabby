using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using SlappyProps;

namespace GrabbySlappy;

// A drink made: picked by its name, into the hand in the right glass.
internal sealed class PropMenus(Props props, PropDoings propDoings, PropOwners propOwners, PropMakers makers) {
    /// <summary>Whose it was in the first place, on top of its menu.</summary>
    internal void RpDrawOwner(RpItem item) => ImGui.TextDisabled("归属：" + makers.NameOf(item));

    private RpRecipes.Shelf rpShelf = RpRecipes.Shelf.Cocktails;
    private string rpLooksFor = string.Empty;
    private bool rpSlowly;
    private RpRecipes.Recipe? rpPicked;

    /// <summary>Opened at the bar or in the cafe: at a shelf of theirs, if it's at one of the other's.</summary>
    internal void RpShelfFor(bool cafe) {
        var its = rpShelf is RpRecipes.Shelf.Coffee or RpRecipes.Shelf.Tea or RpRecipes.Shelf.Chocolate or RpRecipes.Shelf.Milkshakes or RpRecipes.Shelf.Sodas;
        if(its != cafe && rpShelf is not (RpRecipes.Shelf.Fresh or RpRecipes.Shelf.House or RpRecipes.Shelf.Soup)) rpShelf = cafe ? RpRecipes.Shelf.Coffee : RpRecipes.Shelf.Cocktails;
    }

    /// <summary>The menu: its shelves, and what's on the one that's picked. The one clicked, and how it's to be made.</summary>
    internal (RpRecipes.Recipe R, Bartending.RpMakeHow How)? RpDrawMenu(float em) {
        (RpRecipes.Recipe R, Bartending.RpMakeHow How)? picked = null;
        var wide = 9.4f * em;
        ImGui.SetNextItemWidth(4 * wide);
        ImGui.InputTextWithHint("##rplook", "搜索全部饮品", ref rpLooksFor, 32);
        var words = rpLooksFor.Trim();
        if(words.Length == 0) {
            var n = 0;
            foreach(var shelf in Enum.GetValues<RpRecipes.Shelf>()) {
                if(n++ % 4 != 0) ImGui.SameLine();
                if(Look.PanelChoice(RpRecipes.Name(shelf), wide - ImGui.GetStyle().ItemSpacing.X, rpShelf == shelf)) rpShelf = shelf;
                Look.PanelOutline(rpShelf == shelf);
            }
            ImGui.Separator();
        }
        if(ImGui.BeginChild("##rpdrinks", new Vector2(4 * wide, 15 * em), false)) {
            var n = 0;
            foreach(var r in RpRecipes.All) {
                if(words.Length == 0 ? r.Shelf != rpShelf : !r.Name.Contains(words, StringComparison.OrdinalIgnoreCase) && !RpRecipes.Name(r.Shelf).Contains(words, StringComparison.OrdinalIgnoreCase)) continue;
                if(n++ % 3 != 0) ImGui.SameLine((n - 1) % 3 * 4 * wide / 3);
                if(ImGui.Selectable(r.Name + "##" + r.Id, rpPicked == r && ImGui.IsPopupOpen("##rphow"), ImGuiSelectableFlags.DontClosePopups, new Vector2(4 * wide / 3 - em, 0))) { rpPicked = r; ImGui.OpenPopup("##rphow"); }
                if(ImGui.IsItemHovered()) PluginTip.Text(RpWhatIn(r));
            }
            if(PluginTip.BeginPopup("##rphow")) {
                void One(string name, Bartending.RpMakeHow how, string tip) { if(ImGui.Selectable(name, false, ImGuiSelectableFlags.None, new Vector2(11 * em, 0))) picked = (rpPicked!, how); if(ImGui.IsItemHovered()) PluginTip.Text(tip); }
                if(rpPicked != null) {
                    One("手持调制", Bartending.RpMakeHow.InHand, "一只手拿杯子，另一只手依次倒入全部原料。");
                    One("放置后调制", Bartending.RpMakeHow.Placed, "点击放置杯子的位置，随后在原地逐一倒入原料。");
                    One("直接拿成品", Bartending.RpMakeHow.Ready, "直接将调好的饮品拿在手里。");
                }
                PluginTip.EndPopup();
            }
        }
        ImGui.EndChild();
        if(picked != null) ImGui.CloseCurrentPopup();
        return picked;
    }
    private static string RpWhatIn(RpRecipes.Recipe r) {
        float ml = 0, strong = 0;
        var names = new List<string>();
        foreach(var (id, much) in r.In()) { var t = RpRecipes.Things[id]; names.Add(t.Name); strong = RpStrength.Mixed(ml, strong, much, t.Strength); ml += much; }
        return string.Join(", ", names) + (strong > .004f ? FormattableString.Invariant($"  ({strong * 100:0}%)") : string.Empty);
    }

    // (what there is to add, a shelf at a time)
    private static readonly (string Name, string[] Things)[] RpShelves = {
        ("烈酒", new[] { "vodka", "gin", "rum", "darkrum", "tequila", "whiskey", "brandy", "absinthe" }),
        ("利口酒", new[] { "orangeliqueur", "blueliqueur", "coffeeliqueur", "irishcream", "melonliqueur", "peachliqueur", "elderflower", "bitterorange", "herbal", "amaretto", "mintliqueur", "redvermouth", "dryvermouth" }),
        ("红酒与啤酒", new[] { "redwine", "whitewine", "rose", "champagne", "sake", "beer", "stout", "cider" }),
        ("咖啡与可可", new[] { "espresso", "coffee", "coldbrew", "cocoa", "whitecocoa" }),
        ("茶饮", new[] { "blacktea", "greentea", "herbtea", "fruittea", "mintea", "matcha", "chai", "taro" }),
        ("奶与奶油", new[] { "milk", "foam", "creamy", "oatmilk", "coconut", "icecream" }),
        ("糖浆", new[] { "chocsyrup", "caramel", "vanilla", "honey", "mintsyrup", "melonsyrup", "sugar", "grenadine", "bluerasp", "cookie" }),
        ("水果", new[] { "lime", "lemon", "orange", "cranberry", "pineapple", "tomato", "apple", "peach", "passion", "mango", "grapefruit", "watermelon", "strawberry", "banana", "blueberry", "raspberry", "cherry", "cucumber" }),
        ("汽水与水", new[] { "soda", "tonic", "cola", "lemonade", "gingerale", "orangesoda", "creamsoda", "energy", "water", "hotwater" }),
    };
    private int rpAddShelf;

    /// <summary>One more thing for a glass there is, by its shelf. The one just pressed. slowly: so it stays in a layer. menus: in a menu - each shelf one of its own.</summary>
    internal string? RpDrawAdd(float em, out bool slowly, bool menus = false) {
        string? picked = null;
        UiToggle("缓慢倒入（分层）", ref rpSlowly);
        slowly = rpSlowly;
        ImGui.TextDisabled("按住持续倒入，轻点加一点。");
        void One(string id, float wide) {
            var t = RpRecipes.Things[id];
            ImGui.ColorButton("##c" + id, new Vector4(t.Colour, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(em));
            ImGui.SameLine();
            // (from when it's pressed: poured for as long as it is)
            ImGui.Selectable(t.Name + "##" + id, false, ImGuiSelectableFlags.DontClosePopups, new Vector2(wide, 0));
            if(ImGui.IsItemActivated()) picked = id;
        }
        if(menus) {
            foreach(var (name, things) in RpShelves) {
                if(!ImGui.BeginMenu(name)) continue;
                foreach(var id in things) One(id, 12 * em);
                ImGui.EndMenu();
            }
            return picked;
        }
        const int across = 3;
        var gap = ImGui.GetStyle().ItemSpacing.X;
        for(var i = 0; i < RpShelves.Length; i++) {
            if(i % across != 0) ImGui.SameLine();
            if(Look.PanelChoice(RpShelves[i].Name, 9.6f * em, rpAddShelf == i)) rpAddShelf = i;
            Look.PanelOutline(rpAddShelf == i);
        }
        ImGui.Separator();
        if(ImGui.BeginChild("##rpthings", new Vector2(across * 9.6f * em + (across - 1) * gap, 11 * em), false)) {
            var n = 0;
            foreach(var id in RpShelves[Math.Clamp(rpAddShelf, 0, RpShelves.Length - 1)].Things) {
                if(n++ % 2 != 0) ImGui.SameLine(14.5f * em);
                One(id, 11.5f * em);
            }
        }
        ImGui.EndChild();
        return picked;
    }

    /// <summary>What can be made in that glass: the one clicked.</summary>
    internal static RpRecipes.Recipe? RpDrawFor(string glass, float em) {
        RpRecipes.Recipe? picked = null;
        var n = RpRecipes.All.Count(r => r.Fits(glass));
        if(ImGui.BeginChild("##rpfor", new Vector2(17 * em, MathF.Min(n, 12) * ImGui.GetTextLineHeightWithSpacing() + 4), false))
            foreach(var r in RpRecipes.All) {
                if(!r.Fits(glass)) continue;
                if(ImGui.Selectable(r.Name + "##" + r.Id)) { picked = r; ImGui.CloseCurrentPopup(); }
                if(ImGui.IsItemHovered()) PluginTip.Text(RpWhatIn(r));
            }
        ImGui.EndChild();
        return picked;
    }

    /// <summary>What the glass can have and what's on it, including ice or marshmallows.</summary>
    internal static (Top Can, Top On) RpTops(Prop p) {
        var can = GlassTops.Can(p.Rig);
        const Top floating = Top.Ice | Top.Fluff;
        return (can, p.Tops & ~floating | (p.IceOn ? can & floating : 0));
    }

    /// <summary>All it can have on it, each on or off.</summary>
    internal void RpDrawTops(RpItem item, (Top Can, Top On) tops) {
        foreach(var (top, word, _) in Bartending.RpTopNames) {
            if((tops.Can & top) == 0) continue;
            var has = (tops.On & top) != 0;
            if(UiToggle(word, ref has)) propDoings.RpDress(item, top, has);
        }
    }

    /// <summary>What's to be done with a drink that's put down (its menu).</summary>
    internal void RpDrinkMore(RpItem item, nint me) {
        var p = item.P;
        var free = propDoings.RpHandFor(me, p.Grip.At) >= 0 || propDoings.Sips.RpBarAt(p.Id) != null;
        void Line(string name, bool can, Action does) { ImGui.BeginDisabled(!can); if(ImGui.Selectable(name)) does(); ImGui.EndDisabled(); }
        var shut = p.Rig.Cap.Length > 0 || p.Rig.Tab.Length > 0;
        if(shut && !p.Uncapped) Line("打开", true, () => { if(propOwners.RpAdopt(item)) props.Scene?.SetCap(p.Id, true); });
        if(p.Rig.Spout.Length == 0) {
            Line("小酌一口", free && BarSips.RpSips(p), () => propDoings.Sips.RpBarSip(item));
            if(propDoings.Sips.RpBarAt(p.Id) is { Goes: true }) Line("停止持续小酌", true, () => propDoings.Sips.RpStopSipping(p.Id));
            else Line("持续小酌", free && BarSips.RpSips(p), () => propDoings.Sips.RpBarSip(item, true));
        }
        if(propDoings.Sips.RpBarAt(p.Id) != null) Line("把手拿开", true, propDoings.Sips.RpBarEnd); else Line("把手搭上", free, () => propDoings.Sips.RpBarSip(item, only: true));
        if(!p.Rig.Can && !shut && p.Rig.Spout.Length == 0) {
            Line("搅拌", p.Fill > 0, () => { if(propOwners.RpAdopt(item)) propDoings.RpStir(item); });
            if(ImGui.BeginMenu("添加")) { if(RpDrawAdd(ImGui.GetFontSize(), out var slowly, true) is { } thing && propOwners.RpAdopt(item)) propDoings.Drinks.RpAdd(item, thing, slowly); ImGui.EndMenu(); }
            var tops = RpTops(p);
            if(tops.Can != 0 && ImGui.BeginMenu("装饰与配料")) { RpDrawTops(item, tops); ImGui.EndMenu(); }
            if(propDoings.Drinks.RpMakingFor(p.Id)) Line("停止调制", true, propDoings.Drinks.RpMakingEnd);
            else if(ImGui.BeginMenu("调制饮品")) { if(RpDrawFor(p.Type, ImGui.GetFontSize()) is { } made) propDoings.Drinks.RpMakeIn(item, made); ImGui.EndMenu(); }
        }
        // (nothing's poured into a bottle, a pot)
        if(PropScene.PoursOut(p.Rig) && !p.Rig.Can) Line("倒满", p.Fill < .98f, () => { if(propOwners.RpAdopt(item)) props.Scene?.Stock(me, p.Id, p.Capacity, p.Liquid); });
        ImGui.Separator();
    }
}
