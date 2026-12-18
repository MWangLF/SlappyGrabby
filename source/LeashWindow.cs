using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// The leashes window: who's on which of your leashes - your left hand's 1 2 3, your right's 1 2 3 (1 nearest behind /
// in front of you, 3 furthest round) - drag one onto another spot to move them there (onto someone: the two swap).
// Right-click one to unclip them. Opens when you clip a leash on someone, closes when nobody's on one.
public sealed partial class Plugin {
    internal PanelWindow leashWindow = null!, balloonWindow = null!;
    internal PanelWindow leashPickWindow = null!;

    private static bool SameColour(Vector3? a, Vector3? b) => a is { } x && b is { } y ? Vector3.Distance(x, y) < 0.01f : a == null && b == null;

    // the handle colours to pick from (null: the skin's own leather)
    private static readonly (string Name, Vector3? Colour)[] HandleColors = {
        ("棕色", null),   // (the default: the skin's own leather - brown)
        ("黑色", new Vector3(0.06f, 0.06f, 0.07f)),
        ("浅褐色", new Vector3(0.66f, 0.47f, 0.30f)),
        ("红色", new Vector3(0.62f, 0.06f, 0.08f)),
        ("粉色", new Vector3(0.95f, 0.45f, 0.70f)),
        ("紫色", new Vector3(0.42f, 0.16f, 0.62f)),
        ("蓝色", new Vector3(0.12f, 0.24f, 0.62f)),
        ("白色", new Vector3(0.92f, 0.92f, 0.90f)),
    };

    private static readonly string[] HandleNames = Array.ConvertAll(HandleColors, c => c.Name);
    private static readonly string[] CustomHandleNames = [.. HandleNames, "自定义颜色"];

    // The leash picker: /slappy leash - which leash to take out (its look); picked: out it comes.
    private sealed class LeashPickWindow : ZoomWindow {
        private Vector3? customDraft;   // (the any-colour picker being dragged about: its colour, not taken yet)

        public LeashPickWindow(Plugin plugin) : base(plugin, "选择牵引绳###GrabbySlappyLeashPick",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse,
            icon: Dalamud.Interface.FontAwesomeIcon.Link,
            defaultSize: new Vector2(424, 344),
            minSize: new Vector2(380, 290)) {
        }

        protected override void DrawBody() {
            var s = UiScale;
            var width = MathF.Floor(UiTheme.InnerAvailWidth);

            // Type selection card
            using(UiTheme.Card("leash_pick_type", plugin.config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                ImGui.TextColored(UiTheme.Highlight, "类型");
                ImGui.Spacing();
                var gap = MathF.Round(6f * s);
                var cols = 3;
                var tileW = MathF.Floor((inner - gap * (cols - 1)) / cols);
                var tileH = MathF.Round(28f * s);
                var startX = ImGui.GetCursorPosX();
                var idx = 0;
                foreach(var (typeId, typeName) in LeashTypes) {
                    var col = idx % cols;
                    if(col > 0) ImGui.SameLine(startX + col * (tileW + gap));
                    var on = typeId == KnownType(plugin.config.LeashType);
                    if(SettingsWindow.TextTile($"type_{typeId}", typeName, tileW, tileH, on, UiTheme.Accent)) {
                        plugin.config.LeashType = typeId;
                        plugin.Save();
                    }
                    idx++;
                }
            }

            ImGui.Spacing();

            // Metal & handle appearance card
            using(UiTheme.Card("leash_pick_look", plugin.config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var startX = ImGui.GetCursorPosX();
                var round = MathF.Round(26f * s);
                var swatchGap = MathF.Round(7f * s);
                // (the material's name at the right edge of the card, in one line - never wrapped down its side)
                void RightValue(string text) {
                    var w = ImGui.CalcTextSize(text).X;
                    ImGui.SameLine(startX + MathF.Max(0f, inner - w - 1f));
                    ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + w + 40f * s);
                    ImGui.TextColored(UiTheme.TextMuted, text);
                    ImGui.PopTextWrapPos();
                }

                // Metal row
                var currentMetal = LeashSkinName(plugin.config.LeashSkin);
                ImGui.TextColored(UiTheme.Highlight, "金属材质");
                RightValue(currentMetal);
                ImGui.Spacing();

                var metalCol = 0;
                foreach(var (id, name, swatch) in LeashSkins) {
                    if(metalCol++ > 0) ImGui.SameLine(0f, swatchGap);
                    ImGui.PushID(id);
                    var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    var picked = ImGui.InvisibleButton("##m", new Vector2(round, round));
                    var hovered = ImGui.IsItemHovered();
                    var draw = ImGui.GetWindowDrawList();
                    var centre = at + new Vector2(round * 0.5f, round * 0.5f);
                    var r = round * 0.5f - 2.5f * s;
                    draw.AddCircleFilled(centre, r, ImGui.GetColorU32(new Vector4(swatch * 0.75f, 1)));
                    draw.AddCircleFilled(centre - new Vector2(r, r) * 0.18f, r * 0.72f, ImGui.GetColorU32(new Vector4(swatch, 1)));
                    draw.AddCircleFilled(centre - new Vector2(r, r) * 0.38f, r * 0.28f, ImGui.GetColorU32(new Vector4(Vector3.Min(swatch * 1.45f + new Vector3(0.1f), Vector3.One), 1)));
                    var last = id == plugin.config.LeashSkin;
                    var ringCol = last ? UiTheme.Accent : hovered ? UiTheme.BorderActive : UiTheme.Border;
                    draw.AddCircle(centre, round * 0.5f - 1f * s, ImGui.GetColorU32(ringCol), 24, last ? 2.2f * s : 1.2f * s);
                    UiTheme.Hint(name);
                    ImGui.PopID();
                    if(picked) { plugin.config.LeashSkin = id; plugin.Save(); }
                }

                ImGui.Spacing();
                UiTheme.PanelRule();
                ImGui.Spacing();

                // Handle / leather colour row
                var handle = plugin.config.LeashHandleColor;
                var handleLabel = "自定义颜色";
                foreach(var (lbl, colVal) in HandleColors) {
                    if(handle == colVal || (handle is { } hv && colVal is { } kv && Vector3.Distance(hv, kv) < 0.01f)) {
                        handleLabel = lbl;
                        break;
                    }
                }
                ImGui.TextColored(UiTheme.Highlight, "握柄 / 皮革");
                RightValue(handleLabel);
                ImGui.Spacing();

                for(var i = 0; i < HandleColors.Length; i++) {
                    var (label, colour) = HandleColors[i];
                    if(i > 0) ImGui.SameLine(0f, swatchGap);
                    ImGui.PushID($"handle{i}");
                    var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    if(ImGui.InvisibleButton("##h", new Vector2(round, round))) { plugin.config.LeashHandleColor = colour; plugin.Save(); }
                    var hovered = ImGui.IsItemHovered();
                    var draw = ImGui.GetWindowDrawList();
                    var centre = at + new Vector2(round * 0.5f, round * 0.5f);
                    draw.AddCircleFilled(centre, round * 0.5f - 2.5f * s, ImGui.GetColorU32(new Vector4(colour ?? new Vector3(0.36f, 0.22f, 0.13f), 1)));
                    var chosen = handle == colour || (handle is { } h && colour is { } k && Vector3.Distance(h, k) < 0.01f);
                    var ringCol = chosen ? UiTheme.Accent : hovered ? UiTheme.BorderActive : UiTheme.Border;
                    draw.AddCircle(centre, round * 0.5f - 1f * s, ImGui.GetColorU32(ringCol), 24, chosen ? 2.2f * s : 1.2f * s);
                    UiTheme.Hint(label);
                    ImGui.PopID();
                }

                // Custom any-colour swatch
                ImGui.SameLine(0f, swatchGap);
                {
                    var at = UiTheme.Snap(ImGui.GetCursorScreenPos());
                    if(ImGui.InvisibleButton("##handlecustom", new Vector2(round, round))) UiTheme.OpenPopup("##handlecustompick");
                    var hovered = ImGui.IsItemHovered();
                    var draw = ImGui.GetWindowDrawList();
                    var centre = at + new Vector2(round * 0.5f, round * 0.5f);
                    var r = round * 0.5f - 2.5f * s;
                    if(customDraft is { } dragging) handle = dragging;
                    var isCustom = handle is { } mine && Array.TrueForAll(HandleColors, p => !SameColour(p.Colour, mine));
                    if(isCustom && handle is { } shown) draw.AddCircleFilled(centre, r, ImGui.GetColorU32(new Vector4(shown, 1)));
                    else {
                        var slices = new[] { new Vector4(0.92f, 0.22f, 0.22f, 1), new Vector4(0.25f, 0.78f, 0.3f, 1), new Vector4(0.25f, 0.45f, 0.95f, 1) };
                        for(var k = 0; k < 3; k++) {
                            var from = -MathF.PI / 2 + k * MathF.Tau / 3;
                            draw.PathLineTo(centre);
                            draw.PathArcTo(centre, r, from, from + MathF.Tau / 3, 12);
                            draw.PathFillConvex(ImGui.GetColorU32(slices[k]));
                        }
                    }
                    var ringCol = isCustom ? UiTheme.Accent : hovered ? UiTheme.BorderActive : UiTheme.Border;
                    draw.AddCircle(centre, round * 0.5f - 1f * s, ImGui.GetColorU32(ringCol), 24, isCustom ? 2.2f * s : 1.2f * s);
                    UiTheme.Hint("自定义任意颜色");
                    if(UiTheme.BeginPopup("##handlecustompick", 210f * s)) {
                        var custom = customDraft ?? handle ?? new Vector3(0.36f, 0.22f, 0.13f);
                        if(ImGui.ColorPicker3("##handlecustomcolour", ref custom, ImGuiColorEditFlags.NoSidePreview | ImGuiColorEditFlags.NoSmallPreview))
                            customDraft = custom;
                        UiTheme.EndPopup();
                    }
                    if(customDraft is { } draft && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                        customDraft = null;
                        if(!SameColour(plugin.config.LeashHandleColor, draft)) { plugin.config.LeashHandleColor = draft; plugin.Save(); }
                    }
                }
            }

            ImGui.Spacing();
            var equipH = MathF.Round(30f * s);
            if(UiTheme.SoftButton("leash_equip_btn",
                plugin.leashCarry ? "取下牵引绳" : "装备牵引绳",
                plugin.leashCarry ? Dalamud.Interface.FontAwesomeIcon.Times : Dalamud.Interface.FontAwesomeIcon.Link,
                width: width, height: equipH, danger: plugin.leashCarry, primary: !plugin.leashCarry)) {
                plugin.ToggleLeash(plugin.leashCarry ? null : plugin.config.LeashSkin);
            }
            if(plugin.leashCarry && plugin.leashCarrySkin != plugin.PickedLook()) plugin.leashCarrySkin = plugin.PickedLook();
        }
    }

    /// <summary>A leash moved to another spot (a hand, and which of its leashes) - whoever's there takes its old one.</summary>
    private void MoveLeash(LeashLine line, int side, int slot) {
        if(line.Side == side && line.Slot == slot) return;
        var was = new Dictionary<LeashLine, (int, int)>();
        foreach(var l in leashLines) was[l] = (l.Side, l.Slot);
        LeashLine? there = null;
        foreach(var other in leashLines) if(other != line && other.Side == side && other.Slot == slot) there = other;
        if(there != null) {
            (there.Side, there.Slot) = (line.Side, line.Slot);
            (line.Side, line.Slot) = (side, slot);
        } else {
            var inHand = 0;
            foreach(var other in leashLines) if(other != line && other.Side == side) inHand++;
            if(inHand >= LeashesPerHand) return;
            line.Side = side;
            line.Slot = slot;   // (an empty spot: right there - the ones before it can stay empty)
        }
        leashLines.Sort((a, b) => a.Side != b.Side ? a.Side.CompareTo(b.Side) : a.Slot.CompareTo(b.Slot));
        RenumberLeashes();
        // (everyone whose spot changed walks over to the new one - now, not only once you move)
        foreach(var l in leashLines) if(was.TryGetValue(l, out var before) && before != (l.Side, l.Slot)) l.Relocating = true;
        Log.Warning($"[leash] {NameOf(line.Actor)} moved to the {(line.Side == 0 ? "left" : "right")} hand's {line.Slot + 1}");
    }

    /// <summary>One leash taken off (from the leashes window) - not back in your hands: put away.</summary>
    private void TakeLeashOff(LeashLine line, bool quiet = false) {
        if(!leashLines.Remove(line)) return;
        RenumberLeashes();
        if(!quiet) Say($"[Slappy & Grabby] {NameOf(line.Actor)} 已从你的牵引绳上脱离。");
        // the clip unclipped off them (a plug: popped out) - and a chain's rattle in your hands
        var type = TypePart(line.Skin);
        var at = ObjectAlive(line.Actor) ? ActorAt(line.Actor) + Vector3.UnitY * (type == "plug" ? 0.9f : 1.4f) : (Vector3?)null;
        PlaySound(type == "plug" ? "plug_pop" : "clip_click", at, 1, type == "plug" ? 0 : 0.75f);
        if(SelfActor() is { } me && Chainy(type)) PlaySoundOf("chain_rattle", 2, (Vector3)me.Position + Vector3.UnitY, 0.5f);
        Log.Warning($"[leash] unclipped from the window - {NameOf(line.Actor)}");
    }

    private sealed class LeashWindow : ZoomWindow {
        private LeashLine? dragging;
        private readonly Dictionary<(int Side, int Slot), (Vector2 Min, Vector2 Max)> spots = new();
        private static readonly string[] LeashModeNames = { "拉到身后", "走在身前", "自由模式" };
        // (the same window twice: your leashes - and, apart, your balloons: no modes, no lengths, no types - just colours)
        private readonly bool balloons;

        public LeashWindow(Plugin plugin, bool balloons = false) : base(plugin, balloons ? "气球###GrabbySlappyBalloons" : "牵引绳###GrabbySlappyLeashes",
            ImGuiWindowFlags.AlwaysAutoResize,
            icon: balloons ? UiTheme.BalloonIcon : Dalamud.Interface.FontAwesomeIcon.Link,
            defaultSize: new Vector2(468, 466),
            minSize: new Vector2(424, 340)) {
            this.balloons = balloons;
        }

        private bool Mine(LeashLine l) => l.Balloon == balloons;

        public override void Update() {
            if(!IsOpen) return;
            // (nobody on one any more: closed)
            if(!plugin.leashLines.Exists(Mine) && (balloons || !Client.IsGPosing)) { IsOpen = false; dragging = null; }
        }

        // (GPose: who's picked to hold one / to be on it, the hand, and its look)
        private nint poseHolder, poseLeashed;
        private int poseSide = 1;
        private string poseSkin = string.Empty;

        /// <summary>GPose: leashes put between any two of the characters there.</summary>
        private void DrawPose() {
            var config = plugin.config;
            var s = UiScale;
            var actors = plugin.DpsPoseActors();
            string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return "..."; }
            if(poseSkin.Length == 0) poseSkin = plugin.PickedLook();

            using(UiTheme.Card("pose_leash_add", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                ImGui.TextColored(UiTheme.Highlight, "集体动作 · 添加牵引绳");
                ImGui.Spacing();
                if(actors.Count < 2) {
                    ImGui.TextColored(UiTheme.TextMuted, "集体动作中需要两个角色。");
                } else {
                    var actorNames = new string[actors.Count];
                    for(var i = 0; i < actors.Count; i++) actorNames[i] = actors[i].Name;
                    var comboW = MathF.Max(140f * s, inner - MathF.Round(108f * s));
                    var eyeSide = MathF.Round(24f * s);

                    void Pick(string id, string label, ref nint picked) {
                        var known = picked != 0 && NameOfActor(picked) != "...";
                        ImGui.BeginDisabled(!known);
                        if(UiTheme.ToolButton($"eye_{id}", Dalamud.Interface.FontAwesomeIcon.Eye, "在集体动作中选中对方", eyeSide) && known)
                            plugin.DpsPoseTarget(picked);
                        ImGui.EndDisabled();
                        ImGui.SameLine(0f, MathF.Round(6f * s));
                        var idx = -1;
                        for(var i = 0; i < actors.Count; i++) if(actors[i].Address == picked) { idx = i; break; }
                        if(UiTheme.Combo($"{label}##pose_{id}", ref idx, actorNames, comboW) && idx >= 0 && idx < actors.Count)
                            picked = actors[idx].Address;
                    }

                    Pick("holder", "牵绳方", ref poseHolder);
                    Pick("leashed", "被牵方", ref poseLeashed);
                    ImGui.Spacing();
                    UiTheme.Segments("poseleash_hand", new[] { "左手", "右手" }, ref poseSide, inner);
                    ImGui.Spacing();

                    var typeNames = new string[LeashTypes.Length];
                    var typeIdx = 0;
                    for(var i = 0; i < LeashTypes.Length; i++) {
                        typeNames[i] = LeashTypes[i].Name;
                        if(LeashTypes[i].Id == TypePart(poseSkin)) typeIdx = i;
                    }
                    var halfW = MathF.Floor((inner - MathF.Round(8f * s)) * 0.5f);
                    if(UiTheme.Combo("##poseleashtype", ref typeIdx, typeNames, halfW))
                        poseSkin = KnownSkin(LookKey(LeashTypes[typeIdx].Id, SkinPart(poseSkin), HandlePart(poseSkin)));
                    ImGui.SameLine(0f, MathF.Round(8f * s));
                    var skinNames = new string[LeashSkins.Length];
                    var skinIdx = 0;
                    for(var i = 0; i < LeashSkins.Length; i++) {
                        skinNames[i] = LeashSkins[i].Name;
                        if(LeashSkins[i].Id == SkinPart(poseSkin)) skinIdx = i;
                    }
                    if(UiTheme.Combo("##poseleashskin", ref skinIdx, skinNames, inner - halfW - MathF.Round(8f * s)))
                        poseSkin = KnownSkin(LookKey(TypePart(poseSkin), LeashSkins[skinIdx].Id, HandlePart(poseSkin)));

                    ImGui.Spacing();
                    var ok = poseHolder != 0 && poseLeashed != 0 && poseHolder != poseLeashed && NameOfActor(poseHolder) != "..." && NameOfActor(poseLeashed) != "...";
                    ImGui.BeginDisabled(!ok);
                    if(UiTheme.SoftButton("poseleash_add_btn", "添加牵引绳", Dalamud.Interface.FontAwesomeIcon.Plus, width: inner, primary: true))
                        plugin.PoseLeashAdd(poseHolder, poseLeashed, poseSide, poseSkin);
                    ImGui.EndDisabled();
                    UiTheme.Hint("从牵绳方的手连到被牵方的牵引绳。对同两个人再次添加：把原来那条改成这一条。");
                }
            }

            ImGui.Spacing();
            using(UiTheme.Card("pose_leash_params", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var startX = ImGui.GetCursorPosX();
                var labelW = MathF.Ceiling(ImGui.CalcTextSize("与身体的距离").X + 10f * s);
                var sliderW = MathF.Max(100f * s, inner - labelW);
                if(plugin.poseLeashes.Count > 0) {
                    var length = Math.Max((int)MathF.Round(plugin.poseLeashes[0].Line.Length * 100), 10);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "链条长度");
                    ImGui.SameLine(startX + labelW);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderInt("##poselen", ref length, 10, 100, "%d%%"))
                        foreach(var (_, line) in plugin.poseLeashes) line.Length = Math.Clamp(length / 100f, 0.1f, 1f);
                    UiTheme.Hint("两人之间垂下的链条比例——剩下的部分收进手里。");
                }
                var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "链条尺寸");
                ImGui.SameLine(startX + labelW);
                ImGui.SetNextItemWidth(sliderW);
                if(ImGui.SliderInt("##posesize", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();

                var off = (int)MathF.Round(config.LeashClearance * 100);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "与身体的距离");
                ImGui.SameLine(startX + labelW);
                ImGui.SetNextItemWidth(sliderW);
                if(ImGui.SliderInt("##poseoff", ref off, 0, 50, "%d 厘米")) config.LeashClearance = Math.Clamp(off / 100f, 0f, 0.5f);
                if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
            }

            if(plugin.poseLeashes.Count > 0) {
                ImGui.Spacing();
                using(UiTheme.Card("pose_leash_list", config.PurpleTheme, 12f)) {
                    var remove = -1;
                    var changed = false;
                    var btnH = MathF.Round(22f * s);
                    var gap = MathF.Round(6f * s);
                    for(var i = 0; i < plugin.poseLeashes.Count; i++) {
                        var (holder, line) = plugin.poseLeashes[i];
                        var rowAt = UiTheme.Snap(ImGui.GetCursorScreenPos());
                        if(UiTheme.ToolButton($"poseleashx{i}", Dalamud.Interface.FontAwesomeIcon.Times, "移除", btnH, danger: true)) remove = i;
                        ImGui.SameLine(0f, gap);
                        if(UiTheme.SoftButton($"poseleashside{i}", line.Side == 0 ? "左手" : "右手", width: MathF.Round(46f * s), height: btnH)) {
                            line.Side = 1 - line.Side;
                            changed = true;
                        }
                        UiTheme.Hint("在哪只手上——点击可换成另一只。");
                        UiTheme.SameLineCenteredText($"{NameOfActor(holder)} → {NameOfActor(line.Actor)} ({LeashTypeName(line.Skin)}{(line.Length < 0.995f ? $", {line.Length * 100:0}%" : string.Empty)})", spacing: gap);
                        if(line.SpotRest != null) {
                            ImGui.SameLine(0f, gap);
                            ImGui.SetCursorScreenPos(new Vector2(ImGui.GetCursorScreenPos().X, rowAt.Y));
                            if(UiTheme.SoftButton($"poseleashclip{i}", "扣回原位", height: btnH)) { line.SpotRest = null; line.SpotOut = 0; }
                            UiTheme.Hint("扣子在你手动选的位置上——点击可放回原位。");
                        }
                        ImGui.SetCursorScreenPos(new Vector2(rowAt.X, rowAt.Y + btnH + ImGui.GetStyle().ItemSpacing.Y));
                    }
                    if(remove >= 0) { plugin.poseLeashes.RemoveAt(remove); changed = true; }
                    if(changed) plugin.PoseLeashesChanged();
                    ImGui.Spacing();
                    ImGui.TextColored(UiTheme.TextMuted, "Ctrl + 在被牵方身上点击/拖动：调扣点 · Ctrl + 滚轮：调离体距离");
                }
            }
        }

        protected override void DrawBody() {
            if(Client.IsGPosing) { if(balloons) ImGui.TextDisabled("集体动作中不能使用气球。"); else DrawPose(); return; }
            var config = plugin.config;
            var s = UiScale;
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var draw = ImGui.GetWindowDrawList();

            if(balloons) {
                DrawBalloonParams(config, s);
                DrawHandsCard(true);
                return;
            }

            // Mode & parameters card
            using(UiTheme.Card("leash_params", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var startX = ImGui.GetCursorPosX();
                var mode = Math.Clamp(config.LeashMode, 0, 2);
                if(UiTheme.Segments("leash_mode_seg", LeashModeNames, ref mode, inner)) {
                    config.LeashMode = mode;
                    plugin.Save();
                }
                UiTheme.Hint("自由模式：不带着走、不拉扯、不减速——双方都按自己的节奏移动。");
                ImGui.Spacing();

                var labelW = MathF.Ceiling(ImGui.CalcTextSize("与身体的距离").X + 10f * s);
                var sliderW = MathF.Max(100f * s, inner - labelW);

                if(plugin.leashLines.Find(l => !l.Balloon) is { } firstLeash) {
                    var free = config.LeashMode == 2;
                    var least = free ? 10 : 30;
                    var length = Math.Max((int)MathF.Round(firstLeash.Length * 100), least);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "链条长度");
                    ImGui.SameLine(startX + labelW);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderInt("##leashlen", ref length, least, 100, "%d%%"))
                        foreach(var line in plugin.leashLines) {
                            if(line.Balloon) continue;   // (a balloon's string is its own length)
                            line.Length = Math.Clamp(length / 100f, least / 100f, 1f);
                            if(!free) line.Relocating = true;
                        }
                    UiTheme.Hint(free
                        ? "两人之间垂下的链条比例——其余部分收进你手里。\n单条牵引绳时，悬停下方名字用滚轮也可调整。"
                        : "两人之间垂下的链条比例——对方也会相应走近。\n单条牵引绳时，悬停下方名字用滚轮也可调整。");
                }

                {
                    var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "链条尺寸");
                    ImGui.SameLine(startX + labelW);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderInt("##leashsize", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                    if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                    UiTheme.Hint("链条的环更大或更小（握柄保持不变）。环更大时同一条链看起来更长。");
                }

                {
                    var off = (int)MathF.Round(config.LeashClearance * 100);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "与身体的距离");
                    ImGui.SameLine(startX + labelW);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderInt("##leashclear", ref off, 0, 50, "%d 厘米")) config.LeashClearance = Math.Clamp(off / 100f, 0f, 0.5f);
                    if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                    UiTheme.Hint("链条与对方胸部、腹部保持多远，避免垂进身体里。");
                }

                if(config.LeashMode != 2) {
                    var percent = (int)MathF.Round(config.LeashDistanceScale * 100);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextColored(UiTheme.TextSoft, "与你的距离");
                    ImGui.SameLine(startX + labelW);
                    ImGui.SetNextItemWidth(sliderW);
                    if(ImGui.SliderInt("##leashdist", ref percent, 40, 100, "%d%%")) config.LeashDistanceScale = percent / 100f;
                    if(ImGui.IsItemDeactivatedAfterEdit()) {
                        plugin.Save();
                        foreach(var line in plugin.leashLines) line.Relocating = true;
                    }
                    UiTheme.Hint("对方身上所有挂点都更靠近你（100%：保持原设置）。");
                }

                ImGui.Spacing();
                if(UiTheme.SwitchRow("点击即猛拉", ref config.LeashYankOnClick)) plugin.Save();
                UiTheme.Hint("点击牵引绳上的人或下方名字即猛拉一下。\n关闭后点击仍是抓取/拍打（右键名字可猛拉）。");
            }

            DrawHandsCard(false);
        }

        /// <summary>The balloons' settings: the rope's size, yanking - then who's on which of your hands.</summary>
        private void DrawBalloonParams(Settings config, float s) {
            using(UiTheme.Card("balloon_params", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var startX = ImGui.GetCursorPosX();
                var labelW = MathF.Ceiling(ImGui.CalcTextSize("绳子粗细").X + 10f * s);
                var sliderW = MathF.Max(100f * s, inner - labelW);
                var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(UiTheme.TextSoft, "绳子粗细");
                ImGui.SameLine(startX + labelW);
                ImGui.SetNextItemWidth(sliderW);
                if(ImGui.SliderInt("##balloonsize", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                if(ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();
                UiTheme.Hint("绳子更粗或更细。");
                ImGui.Spacing();
                if(UiTheme.SwitchRow("点击即猛拉", ref config.LeashYankOnClick)) plugin.Save();
                UiTheme.Hint("点击气球或下方名字即猛拉绳子。");
            }
            ImGui.Spacing();
        }

        /// <summary>A hand's spot taken by the other kind (a leash in the balloons, a balloon in the leashes): greyed.</summary>
        private void DrawTakenElsewhere(LeashLine line, Vector2 min, Vector2 sz, float pad) {
            var draw = ImGui.GetWindowDrawList();
            UiTheme.DrawBevelBox(draw, min, min + sz, UiTheme.SurfaceBg, UiTheme.Border, UiTheme.ControlRounding, shadow: false, borderWidth: 1f);
            UiTheme.Label(draw, new Vector2(min.X + pad, MathF.Floor(min.Y + sz.Y * 0.5f)), MathF.Max(14f, sz.X - pad * 2),
                $"{line.Slot + 1}. {(line.Balloon ? "（气球）" : "（牵引绳）")}", UiTheme.TextMuted);
        }

        private void DrawHandsCard(bool balloons) {
            var config = plugin.config;
            var s = UiScale;
            var width = MathF.Floor(UiTheme.InnerAvailWidth);
            var draw = ImGui.GetWindowDrawList();

            ImGui.Spacing();
            spots.Clear();
            LeashLine? takeOff = null;

            // Left / Right hand slots card
            using(UiTheme.Card("leash_hands_card", config.PurpleTheme, 12f)) {
                var inner = MathF.Floor(UiTheme.InnerAvailWidth);
                var gap = MathF.Round(8f * s);
                var colW = MathF.Floor((inner - gap) * 0.5f);
                var slotH = MathF.Round(34f * s);
                var rowGap = MathF.Round(6f * s);
                var headerOrigin = UiTheme.Snap(ImGui.GetCursorScreenPos());

                // Column headers
                UiTheme.Label(draw, new Vector2(headerOrigin.X, headerOrigin.Y + MathF.Round(9f * s)), colW, "左手 (L)", UiTheme.Highlight);
                UiTheme.Label(draw, new Vector2(headerOrigin.X + inner - colW, headerOrigin.Y + MathF.Round(9f * s)), colW, "右手 (R)", UiTheme.Highlight);
                var gridTop = headerOrigin.Y + MathF.Round(22f * s);

                for(var slot = 0; slot < LeashesPerHand; slot++) {
                    for(var side = 0; side < 2; side++) {
                        LeashLine? line = null;
                        foreach(var l in plugin.leashLines) if(l.Side == side && l.Slot == slot) line = l;

                        var sx = side == 0 ? headerOrigin.X : headerOrigin.X + inner - colW;
                        var sy = gridTop + slot * (slotH + rowGap);
                        var min = new Vector2(sx, sy);
                        var sz = new Vector2(colW, slotH);
                        var pad0 = MathF.Round(8f * s);
                        if(line != null && !Mine(line)) { DrawTakenElsewhere(line, min, sz, pad0); continue; }
                        var closeSide = MathF.Round(22f * s);
                        var pad = MathF.Round(8f * s);
                        var closeMin = new Vector2(min.X + colW - pad - closeSide, MathF.Floor(min.Y + (slotH - closeSide) * 0.5f));

                        UiTheme.ToolButtonState? closeBtn = null;
                        if(line != null) {
                            ImGui.SetCursorScreenPos(closeMin);
                            closeBtn = UiTheme.HitToolButton($"off{side}{slot}", $"松开 {plugin.NameOf(line.Actor)} 的牵引绳", closeSide);
                        }

                        ImGui.SetCursorScreenPos(min);
                        var hovKey = ImGui.GetID($"##lslot_{side}_{slot}");
                        var clicked = ImGui.InvisibleButton($"##spot{side}{slot}", sz);
                        var hovered = ImGui.IsItemHovered();
                        var down = ImGui.IsItemActive();
                        var rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right);
                        spots[(side, slot)] = (min, min + sz);

                        var overClose = closeBtn is { Hovered: true } || closeBtn is { Down: true };
                        if(overClose) clicked = false;

                        var h = UiTheme.HoverLevel(hovKey, hovered && !overClose, down && !overClose);
                        var bg = line == dragging && line != null ? UiTheme.AccentSoft
                            : line != null ? Vector4.Lerp(UiTheme.TileBg, UiTheme.TileHover, h)
                            : Vector4.Lerp(UiTheme.SurfaceBg, UiTheme.TileBg, h);
                        var border = line != null
                            ? Vector4.Lerp(UiTheme.WithAlpha(UiTheme.BorderActive, 0.45f), UiTheme.BorderActive, h)
                            : Vector4.Lerp(UiTheme.Border, UiTheme.BorderActive, h);
                        UiTheme.DrawBevelBox(draw, min, min + sz, bg, border, UiTheme.ControlRounding,
                            pressed: down && !overClose, shadow: line != null, borderWidth: line != null ? 1.15f : 1f, hovered: hovered && !overClose);

                        var midY = MathF.Floor(min.Y + slotH * 0.5f);
                        var textRight = line != null ? closeMin.X - MathF.Round(5f * s) : min.X + colW - pad;
                        var name = line != null
                            ? plugin.NameOf(line.Actor) + (line.Length < 0.995f ? $" {line.Length * 100:0}%" : string.Empty) +
                              (plugin.LeashAcceptedBy(line.Actor) ? string.Empty : "（询问）")
                            : "空位";
                        var shown = $"{slot + 1}. {(line == dragging && line != null ? "移动中…" : name)}";
                        UiTheme.Label(draw, new Vector2(min.X + pad, midY), MathF.Max(14f, textRight - (min.X + pad)),
                            shown, line != null ? UiTheme.Text : UiTheme.TextMuted);

                        if(line != null) {
                            if(!overClose && dragging == null)
                                UiTheme.Hint((config.LeashYankOnClick ? "点击：猛拉 · " : string.Empty) + (balloons ? "拖动：移位/互换 · 右键：颜色、松手" : "滚轮：调长度 · 拖动：移位/互换 · 右键：更多设置"));

                            if(closeBtn is { } cb)
                                UiTheme.DrawToolButton(cb, Dalamud.Interface.FontAwesomeIcon.Times, danger: true);

                            if(closeBtn is { Clicked: true }) {
                                takeOff = line;
                            } else {
                                if(dragging == null && !overClose && down && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 4)) dragging = line;
                                if(!balloons && hovered && !overClose && !ImGui.GetIO().KeyCtrl && ImGui.GetIO().MouseWheel is var turn and not 0) {
                                    line.Length = Math.Clamp(line.Length + MathF.Sign(turn) * 0.05f, config.LeashMode == 2 ? 0.1f : 0.3f, 1f);
                                    line.Relocating = true;
                                }
                                if(clicked && dragging == null && config.LeashYankOnClick)
                                    plugin.TriggerYank(Objects.LocalPlayer?.Address ?? 0, line.Actor);
                                if(!overClose && rightClicked)
                                    UiTheme.OpenPopup($"##leashmenu{side}{slot}_{line.Actor}");
                            }

                            if(UiTheme.BeginPopup($"##leashmenu{side}{slot}_{line.Actor}", 210f * s)) {
                                ImGui.TextColored(UiTheme.Highlight, plugin.NameOf(line.Actor));
                                ImGui.Separator();
                                if(!balloons) {
                                    var length = (int)MathF.Round(line.Length * 100);
                                    ImGui.SetNextItemWidth(160f * s);
                                    if(ImGui.SliderInt("长度##len", ref length, 30, 100, "%d%%")) { line.Length = length / 100f; line.Relocating = true; }
                                    UiTheme.Hint("他们的挂点伸出多远（也可对着他们按 Ctrl + 滚轮）。");
                                }

                                var skinNames = new string[LeashSkins.Length];
                                var skinIdx = 0;
                                for(var k = 0; k < LeashSkins.Length; k++) {
                                    skinNames[k] = LeashSkins[k].Name;
                                    if(LeashSkins[k].Id == SkinPart(line.Skin)) skinIdx = k;
                                }
                                if(UiTheme.Combo("材质##lskin", ref skinIdx, skinNames, 130f * s))
                                    line.Skin = KnownSkin(LookKey(TypePart(line.Skin), LeashSkins[skinIdx].Id, HandlePart(line.Skin)));

                                if(!balloons) {
                                    var typeNames = new string[LeashTypes.Length];
                                    var typeIdx = 0;
                                    for(var k = 0; k < LeashTypes.Length; k++) {
                                        typeNames[k] = LeashTypes[k].Name;
                                        if(LeashTypes[k].Id == TypePart(line.Skin)) typeIdx = k;
                                    }
                                    if(UiTheme.Combo("类型##ltype", ref typeIdx, typeNames, 130f * s))
                                        line.Skin = KnownSkin(LookKey(LeashTypes[typeIdx].Id, SkinPart(line.Skin), HandlePart(line.Skin)));
                                }

                                var handle = HandlePart(line.Skin);
                                var handleIdx = Array.FindIndex(HandleColors, c => SameColour(handle, c.Colour));
                                var handleNames = HandleNames;
                                if(handleIdx < 0) {
                                    handleIdx = HandleColors.Length;
                                    handleNames = CustomHandleNames;
                                }
                                if(UiTheme.Combo("握柄##lhandle", ref handleIdx, handleNames, 130f * s) && handleIdx < HandleColors.Length)
                                    line.Skin = KnownSkin(LookKey(TypePart(line.Skin), SkinPart(line.Skin), HandleColors[handleIdx].Colour));

                                ImGui.Separator();
                                if(UiTheme.SoftButton("lyank", "猛拉一下", width: 190f * s)) {
                                    plugin.TriggerYank(Objects.LocalPlayer?.Address ?? 0, line.Actor);
                                    UiTheme.CloseCurrentPopup();
                                }
                                if(line.SpotRest != null && UiTheme.SoftButton("lresetclip", "扣回原位", width: 190f * s)) {
                                    line.SpotRest = null;
                                    line.SpotOut = 0;
                                    UiTheme.CloseCurrentPopup();
                                }
                                if(UiTheme.SoftButton("lunclip", balloons ? "松手" : "解开牵引绳", Dalamud.Interface.FontAwesomeIcon.Times, width: 190f * s, danger: true)) {
                                    takeOff = line;
                                    UiTheme.CloseCurrentPopup();
                                }
                                UiTheme.EndPopup();
                            }
                        }
                    }
                }
                ImGui.SetCursorScreenPos(new Vector2(headerOrigin.X, gridTop + LeashesPerHand * (slotH + rowGap) - rowGap));
                ImGui.Dummy(new Vector2(inner, 1f));
            }

            if(takeOff != null) plugin.TakeLeashOff(takeOff);

            ImGui.Spacing();
            var full = plugin.leashLines.Count >= LeashesPerHand * 2;
            var noTarget = balloons && plugin.BalloonTarget() == 0;
            ImGui.BeginDisabled(full || plugin.leashCarry || noTarget);
            if(UiTheme.SoftButton("add_leash_btn", balloons ? "添加气球" : "添加牵引绳", Dalamud.Interface.FontAwesomeIcon.Plus, width: width, height: MathF.Round(28f * s), primary: true)) {
                if(balloons) plugin.BalloonAdd(); else plugin.LeashCommand(null, UiPanelState.ButtonCenter);
            }
            ImGui.EndDisabled();
            UiTheme.Hint(full ? "两只手最多只能拿六个。" : plugin.leashCarry ? "你已经拿出来一条了——把它扣到别人身上吧。"
                : balloons ? (noTarget ? "请先选中目标。" : "把你的目标变成气球。") : "再拿一条牵引绳出来（用来扣在别人身上）。");

            if(dragging != null) {
                var mouse = ImGui.GetMousePos();
                var fg = ImGui.GetForegroundDrawList();
                (int Side, int Slot)? over = null;
                foreach(var (key, (min, max)) in spots)
                    if(mouse.X >= min.X && mouse.X <= max.X && mouse.Y >= min.Y && mouse.Y <= max.Y) over = key;
                if(over is { } target && spots.TryGetValue(target, out var rect))
                    UiTheme.DrawGlowBorder(fg, rect.Min, rect.Max, 0.9f, UiTheme.ControlRounding);
                var pillText = plugin.NameOf(dragging.Actor);
                var pillSz = ImGui.CalcTextSize(pillText) + new Vector2(16f, 8f) * s;
                var pillMin = UiTheme.Snap(mouse + new Vector2(12f, 4f) * s);
                UiTheme.DrawBevelBox(fg, pillMin, pillMin + pillSz, UiTheme.PopupBg, UiTheme.BorderActive, UiTheme.ControlRounding, shadow: true);
                fg.AddText(UiTheme.Snap(pillMin + new Vector2(8f, 4f) * s), ImGui.GetColorU32(UiTheme.Text), pillText);
                if(!ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                    if(over is { } drop && plugin.leashLines.Contains(dragging)) plugin.MoveLeash(dragging, drop.Side, drop.Slot);
                    dragging = null;
                }
            }
        }
    }

    /// <summary>Every frame (UI): the leashes window opened when someone's first clipped on.</summary>
    private void UpdateLeashWindow() {
        UpdatePoseLeashes();
        var empty = !leashLines.Exists(l => !l.Balloon);
        if(!empty && leashWindowWasEmpty && config.LeashWindow) leashWindow.OpenIfClosed();
        leashWindowWasEmpty = empty;
        var noBalloons = !leashLines.Exists(l => l.Balloon);
        if(!noBalloons && balloonWindowWasEmpty) balloonWindow.OpenIfClosed(balloonButtonOrigin);
        balloonButtonOrigin = null;
        balloonWindowWasEmpty = noBalloons;
    }

    private bool leashWindowWasEmpty = true, balloonWindowWasEmpty = true;
}
