using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

partial class Program {
    private enum Menu { Community, Dye, Combo, CustomCombo, Bind, Window }

    private static void TestMenuTransitions() {
        int count = 0;
        foreach(var scale in new[] { 0.85f, 1f, 1.5f, 2f })
        foreach(var dark in new[] { false, true })
        foreach(var menu in Enum.GetValues<Menu>()) {
            ImGuiHelpers.GlobalScale = scale;
            ImGui.GetIO().DeltaTime = dark ? 1f / 60 : 1f / 120;
            CheckMenu(menu, dark, false);
            CheckMenu(menu, dark, true);
            count += 2;
            if(menu is Menu.Community or Menu.Dye or Menu.CustomCombo or Menu.Combo) {
                CheckMenu(menu, dark, false, reopen: true);
                count++;
            }
        }
        Console.WriteLine($"PASS {count} menu transition scenarios");
        ImGuiHelpers.GlobalScale = 1f;
        foreach(var rate in new[] { 20, 30, 48, 60, 120 }) {
            ImGui.GetIO().DeltaTime = 1f / rate;
            foreach(var dark in new[] { true, false })
                foreach(var menu in Enum.GetValues<Menu>())
                    if(menu != Menu.Window) CheckMenu(menu, dark, false);
        }
        Console.WriteLine("PASS 50 rendered menu fade scenarios at 20/30/48/60/120 fps");
    }

    // Inspect submitted colours including ImGui's disabled alpha. At handoff the surface
    // and the incoming text may legitimately live in different draw lists.
    private static unsafe void CheckPaint(string id, Menu menu, int frame) {
        const uint rgb = 0xffffff;
        var bg = ImGui.GetColorU32(UiTheme.PopupBg) & rgb;
        var content = ImGui.GetColorU32(UiTheme.TextSoft) & rgb;
        var hint = ImGui.GetColorU32(UiTheme.Text) & rgb;
        var data = ImGui.GetDrawData();
        int layers = 0, background = 0, outgoing = 0, incoming = 0;
        for(int i = 0; i < data.CmdListsCount; i++) {
            ImDrawListPtr list = data.CmdLists[i];
            var surface = false;
            for(int j = 0; j < list.CmdBuffer.Size; j++) {
                var cmd = list.CmdBuffer[j];
                var clip = cmd.ClipRect;
                for(int k = 0; k < cmd.ElemCount; k++) {
                    var v = list.VtxBuffer[(int)cmd.VtxOffset + list.IdxBuffer[(int)cmd.IdxOffset + k]];
                    var alpha = (int)(v.Col >> 24);
                    if(alpha == 0 || v.Pos.X < clip.X || v.Pos.Y < clip.Y || v.Pos.X > clip.Z || v.Pos.Y > clip.W) continue;
                    var colour = v.Col & rgb;
                    // White swatches and selected text can share the peach theme's surface RGB.
                    if(colour == bg && alpha <= 252) { surface = true; background = Math.Max(background, alpha); }
                    if(colour == content) outgoing = Math.Max(outgoing, alpha);
                    if(colour == hint) incoming = Math.Max(incoming, alpha);
                }
            }
            if(surface) layers++;
        }
        Check(layers == 1 && background == 252, $"{id} at {frame}: {layers} surfaces, alpha {background}");
        if(menu == Menu.Community)
            Check(outgoing + incoming >= 160, $"{id} at {frame}: blank surface, outgoing {outgoing}, incoming {incoming}");
    }

    private static void CheckMenu(Menu menu, bool dark, bool moveAway, bool reopen = false) {
        UiTheme.CancelAllOverlays(clear: true);
        var s = UiTheme.Scale;
        var id = $"{menu}_{s}_{dark}_{moveAway}_{reopen}";
        var button = Origin + new Vector2(64, 80);
        var cursor = button + new Vector2(10, 10) * s;
        const string tip = "Version and community";
        var seen = false;
        var returned = false;
        var settled = false;
        var opened = false;
        var comboIndex = 0;
        var search = "";
        string[] choices = ["Rose", "Violet", "White", "Red"];
        var overlay = UiTheme.OverlayAnim;
        var lastDistance = float.MaxValue;
        for(int i = 0; i < 120; i++) {
            var mouse = moveAway && i >= 71 ? Display - new Vector2(40, 40) : cursor;
            var press = i is 31 or 73 || reopen && i is 37 or 43;
            var right = menu == Menu.Bind;
            Start(mouse, press && !right);
            using var theme = UiTheme.PushWindow(dark, panel: true);
            ImGui.SetNextWindowPos(Origin);
            ImGui.SetNextWindowSize(new(530, 450));
            ImGui.Begin(id, Flags);
            ImGui.SetCursorScreenPos(button);
            if(menu == Menu.Combo) {
                UiTheme.Combo(dark ? "Colour##combo" : "##combo", ref comboIndex, choices, 160 * s);
                UiTheme.Hint(tip);
            } else if(menu == Menu.CustomCombo) {
                if(UiTheme.BeginAnimatedCombo(dark ? "Colour##custom" : "##custom", choices[0], 160 * s)) {
                    foreach(var c in choices) ImGui.Selectable(c);
                    UiTheme.EndAnimatedCombo();
                }
                UiTheme.Hint(tip);
            } else if(menu == Menu.Bind) {
                ImGui.InvisibleButton("bind", new Vector2(120, 30) * s);
                UiTheme.Hint(tip);
                if(i == 31) overlay.OpenContextMenu(new RectF(button + new Vector2(0, 80), button + new Vector2(250, 180)));
                if(i == 73) overlay.CloseContextMenu();
            } else if(menu == Menu.Window) {
                if(UiTheme.ToolButton("settings", FontAwesomeIcon.Cog, tip, 26 * s)) opened = true;
                if(opened) {
                    ImGui.SetNextWindowPos(new Vector2(800, 400));
                    ImGui.Begin("Separate", Flags);
                    ImGui.TextUnformatted("Settings");
                    ImGui.End();
                }
            } else {
                if(menu == Menu.Community) {
                    if(UiTheme.ToolButton("more", FontAwesomeIcon.EllipsisH, tip, 26 * s))
                        UiTheme.OpenPopup("##community", button + new Vector2(0, 30 * s));
                } else {
                    if(ImGui.ColorButton("##dye", Vector4.One, ImGuiColorEditFlags.NoTooltip, new Vector2(26) * s)) UiTheme.OpenPopup("##dye");
                    UiTheme.Hint(tip);
                }
                if(UiTheme.BeginPopup(menu == Menu.Community ? "##community" : "##dye", (menu == Menu.Community ? 172 : 240) * s)) {
                    seen |= UiTheme.ActivePopup.Morphing;
                    if(menu == Menu.Community) {
                        ImGui.TextColored(UiTheme.TextMuted, "Slappy & Grabby");
                        ImGui.Separator();
                        UiTheme.SoftButton("discord", "Community", width: 152 * s);
                        UiTheme.SoftButton("support", "Support", width: 152 * s);
                    } else {
                        if(UiTheme.IsPopupAppearing) ImGui.SetKeyboardFocusHere();
                        ImGui.SetNextItemWidth(220 * s);
                        ImGui.InputTextWithHint("##find", "Search", ref search, 32);
                        ImGui.Dummy(new Vector2(220, 260) * s);
                    }
                    UiTheme.EndPopup();
                }
            }
            var target = UiTheme.MeasureTooltipRect(tip, ImGui.GetMousePos());
            Finish();
            var f = overlay.CurrentFrame;
            if(i >= 72 && !moveAway && menu != Menu.Window) CheckPaint(id, menu, i);
            if(i == 29) Check(f.TooltipAlpha > 0.98f, $"{id} missing initial tooltip");
            if(reopen && i == 41) Check(!UiTheme.AnyPopupOpen && !UiTheme.AnyComboOpen, $"{id} failed to interrupt opening");
            if(i == 68) Check(menu == Menu.Window ? opened : UiTheme.AnyPopupOpen || UiTheme.AnyComboOpen || overlay.IsContextMenuOpen, $"{id} did not open");
            if(i < 73 || f.Kind != SecondaryOverlayKind.Tooltip) continue;
            if(f.Morphing) {
                Check(!moveAway && menu != Menu.Window, $"{id} unwanted transition");
                Check(!UiTheme.AnyPopupVisible && !UiTheme.AnyComboVisible && !f.MenuInteractive, $"{id} overlapping menus");
                Check(f.BgAlpha > 0.5f, $"{id} background blink");
                var dist = Vector2.Distance(f.Rect.Min, target.Min) + Vector2.Distance(f.Rect.Max, target.Max);
                Check(dist <= lastDistance + 0.1f, $"{id} reverse jump at {i}: {lastDistance} -> {dist}");
                lastDistance = dist;
                returned = true;
            } else if(f.TooltipAlpha > 0.99f) settled = true;
        }
        if(menu is Menu.Community or Menu.Dye) Check(seen, $"{id} missing forward morph");
        Check(returned == (!moveAway && menu != Menu.Window), $"{id} reverse={returned} tip={settled}");
        Check(!UiTheme.AnyPopupVisible && !UiTheme.AnyComboVisible && !overlay.IsContextMenuVisible, $"{id} menu stuck open");
        Check(moveAway ? !overlay.Visible : settled, $"{id} incorrect final visibility");
    }
}
