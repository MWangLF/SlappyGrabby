using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// The leashes window: who's on which of your leashes - your left hand's 1 2 3, your right's 1 2 3 (1 nearest behind /
// in front of you, 3 furthest round) - drag one onto another spot to move them there (onto someone: the two swap).
// Right-click one to unclip them. Opens when you clip a leash on someone, closes when nobody's on one.
internal sealed partial class LeashCommands {
    private Window leashWindow = null!, balloonWindow = null!, leashPickWindow = null!;

    internal Window MakeWindow(bool forBalloons, Func<List<(nint Address, string Name)>> actors, Action<nint> target, LeashYanks yanks) {
        var window = new LeashWindow(leashes, this, config, consents, Save, pairs, actors, target, yanks, forBalloons);
        if(forBalloons) balloonWindow = window;
        else leashWindow = window;
        return window;
    }

    internal Window MakePicker() => leashPickWindow = new LeashPickWindow(leashes, config, Save, ToggleLeash);
    private void ClosePicker() => leashPickWindow.IsOpen = false;
    internal void ToggleWindow() => leashWindow.Toggle();

    internal void UnleashCommand() {
        Say(consents.SlipLeashes() ? "[Slappy & Grabby] 已挣脱牵引绳，30 秒内无法再次被拴上。" : "[Slappy & Grabby] 你当前没有被任何人牵着。");
    }

    internal void LeashesCommand() {
        if(leashes.Count > 0) ToggleWindow();
        else Say("[Slappy & Grabby] 当前没有人拴在你的牵引绳上。");
    }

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

    // The leash picker: /slappy leash - which leash to take out (its look); picked: out it comes.
    private sealed class LeashPickWindow(Leashes leashes, Settings config, Action Save, Action<string?> ToggleLeash)
        : ZoomWindow("选哪条牵引绳？###GrabbySlappyLeashPick", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse) {
        private Vector3? customDraft;   // (the any-colour picker being dragged about: its colour, not taken yet)

        protected override void DrawBody() {
            var scale = UiScale;
            // the kind of leash
            ImGui.TextUnformatted("类型");
            var typeColumn = 0;
            foreach(var (typeId, typeName) in LeashTypes) {
                if(!AdultOptions.LeashTypeOffered(config, typeId, KnownType(config.LeashType))) continue;
                var on = typeId == KnownType(config.LeashType);
                if(typeColumn++ % 3 != 0) ImGui.SameLine();
                if(on) ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
                if(ImGui.Button($"{typeName}##type{typeId}", new Vector2(98 * scale, 0))) { config.LeashType = typeId; Save(); }
                if(on) ImGui.PopStyleColor();
            }
            // the metal: a round swatch each (its name on hover) - picked (out it comes with Equip)
            ImGui.Spacing();
            ImGui.TextUnformatted("金属");
            var metalRound = 22 * scale;
            var metalColumn = 0;
            foreach(var (id, name, swatch) in LeashSkins) {
                if(metalColumn++ > 0) ImGui.SameLine();
                ImGui.PushID(id);
                var at = ImGui.GetCursorScreenPos();
                var picked = ImGui.InvisibleButton(string.Empty, new Vector2(metalRound, metalRound));
                var draw = ImGui.GetWindowDrawList();
                var centre = at + new Vector2(metalRound / 2, metalRound / 2);
                var r = metalRound / 2 - 2 * scale;
                // (a little shine on it: lighter toward the top left)
                draw.AddCircleFilled(centre, r, ImGui.GetColorU32(new Vector4(swatch * 0.75f, 1)));
                draw.AddCircleFilled(centre - new Vector2(r, r) * 0.18f, r * 0.72f, ImGui.GetColorU32(new Vector4(swatch, 1)));
                draw.AddCircleFilled(centre - new Vector2(r, r) * 0.38f, r * 0.28f, ImGui.GetColorU32(new Vector4(Vector3.Min(swatch * 1.45f + new Vector3(0.1f), Vector3.One), 1)));
                var last = id == config.LeashSkin;
                draw.AddCircle(centre, metalRound / 2 - 1 * scale, last ? ImGui.GetColorU32(UiTheme.BorderActive) : ImGui.GetColorU32(UiTheme.Border), 0, last ? 2 * scale : 1 * scale);
                if(ImGui.IsItemHovered()) PluginTip.Text(name);
                ImGui.PopID();
                if(picked) { config.LeashSkin = id; Save(); }
            }
            // the handle's colour: the skin's own, a few to pick, or any
            ImGui.Spacing();
            ImGui.TextUnformatted("握柄 / 皮革");
            var handle = config.LeashHandleColor;
            var round = 22 * scale;
            for(var i = 0; i < HandleColors.Length; i++) {
                var (label, colour) = HandleColors[i];
                if(i > 0) ImGui.SameLine();
                ImGui.PushID($"handle{i}");
                var at = ImGui.GetCursorScreenPos();
                if(ImGui.InvisibleButton(string.Empty, new Vector2(round, round))) { config.LeashHandleColor = colour; Save(); }
                var draw = ImGui.GetWindowDrawList();
                var centre = at + new Vector2(round / 2, round / 2);
                // (the default: the skin's own leather - brown)
                draw.AddCircleFilled(centre, round / 2 - 2 * scale, ImGui.GetColorU32(new Vector4(colour ?? new Vector3(0.36f, 0.22f, 0.13f), 1)));
                var chosen = handle == colour || (handle is { } h && colour is { } k && Vector3.Distance(h, k) < 0.01f);
                draw.AddCircle(centre, round / 2 - 1 * scale, chosen ? ImGui.GetColorU32(UiTheme.BorderActive) : ImGui.GetColorU32(UiTheme.Border), 0, chosen ? 2 * scale : 1 * scale);
                if(ImGui.IsItemHovered()) PluginTip.Text(label);
                ImGui.PopID();
            }
            // any colour: a circle of red, green and blue slices - the picker opens on it
            ImGui.SameLine();
            {
                var at = ImGui.GetCursorScreenPos();
                if(ImGui.InvisibleButton("##handlecustom", new Vector2(round, round))) ImGui.OpenPopup("##handlecustompick");
                var draw = ImGui.GetWindowDrawList();
                var centre = at + new Vector2(round / 2, round / 2);
                var r = round / 2 - 2 * scale;
                if(customDraft is { } dragging) handle = dragging;   // (being picked: shown here already)
                var isCustom = handle is { } mine && Array.TrueForAll(HandleColors, p => !SameColour(p.Colour, mine));
                // (a custom one picked: all of it that colour - else the red / green / blue slices)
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
                draw.AddCircle(centre, round / 2 - 1 * scale, isCustom ? ImGui.GetColorU32(UiTheme.BorderActive) : ImGui.GetColorU32(UiTheme.Border), 0, isCustom ? 2 * scale : 1 * scale);
                if(ImGui.IsItemHovered()) PluginTip.Text("任意颜色");
                if(PluginTip.BeginPopup("##handlecustompick")) {
                    // (dragged about: only a draft - the leash takes the colour once the mouse lets go; every little change
                    // remade its look, and fast ones lost it)
                    var custom = customDraft ?? handle ?? new Vector3(0.36f, 0.22f, 0.13f);
                    if(ImGui.ColorPicker3("##handlecustomcolour", ref custom, ImGuiColorEditFlags.NoSidePreview | ImGuiColorEditFlags.NoSmallPreview))
                        customDraft = custom;
                    PluginTip.EndPopup();
                }
                if(customDraft is { } draft && !ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                    customDraft = null;
                    if(!SameColour(config.LeashHandleColor, draft)) { config.LeashHandleColor = draft; Save(); }
                }
            }
            ImGui.Spacing();
            // (out it comes: as picked here - at the bottom right)
            var equipWidth = 90 * scale;
            ImGui.SetCursorPosX(MathF.Max(ImGui.GetWindowContentRegionMax().X - equipWidth, ImGui.GetCursorPosX()));
            // (out: Unequip puts it away - the window stays till it's clipped on someone)
            if(ImGui.Button(leashes.Carrying ? "取下" : "装备", new Vector2(equipWidth, 0))) ToggleLeash(leashes.Carrying ? null : config.LeashSkin);
            // the one in your hands as picked here, as it's changed
            leashes.UsePickedLook();
        }
    }

    // (the same window twice: your leashes - and, apart, your balloons: no modes, no lengths, no types - just colours)
    private sealed class LeashWindow(Leashes leashes, LeashCommands commands, Settings config, Consents consents,
        Action Save, Pairs pairs, Func<List<(nint Address, string Name)>> DpsPoseActors,
        Action<nint> DpsPoseTarget, LeashYanks yanks, bool balloons)
        : ZoomWindow(balloons ? "气球###GrabbySlappyBalloons" : "牵引绳###GrabbySlappyLeashes", ImGuiWindowFlags.AlwaysAutoResize) {
        private LeashLine? dragging;
        private readonly Dictionary<(int Side, int Slot), (Vector2 Min, Vector2 Max)> spots = new();

        public override void PreDraw() {
            // (nobody on one any more: closed)
            var empty = balloons ? !leashes.HasBalloons : leashes.FirstNonBalloon == null;
            if(empty && (balloons || !Client.IsGPosing)) { IsOpen = false; dragging = null; }
            base.PreDraw();
        }

        // (GPose: who's picked to hold one / to be on it, the hand, and its look)
        private nint poseHolder, poseLeashed;
        private int poseSide = 1;
        private string poseSkin = string.Empty;

        /// <summary>GPose: leashes put between any two of the characters there.</summary>
        private void DrawPose() {
            var scale = UiScale;
            var actors = DpsPoseActors();
            string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return "..."; }
            if(poseSkin.Length == 0) poseSkin = leashes.PickedLook();
            ImGui.TextColored(UiTheme.Highlight, "集体动作");
            if(actors.Count < 2) ImGui.TextDisabled("集体动作中需要两个角色。");
            else {
                void Pick(string label, ref nint picked) {
                    var known = picked != 0 && NameOfActor(picked) != "...";
                    if(!known) ImGui.BeginDisabled();
                    bool look;
                    try {
                        using var iconFont = SharpFonts.Icon();
                        look = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Eye)}##eye{label}");
                    } finally { if(!known) ImGui.EndDisabled(); }
                    if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("在集体动作中选中对方。");
                    if(look && known) DpsPoseTarget(picked);
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(190 * scale);
                    if(!ImGui.BeginCombo(label, NameOfActor(picked))) return;
                    foreach(var (address, name) in actors) if(ImGui.Selectable($"{name}##{address}", address == picked)) picked = address;
                    ImGui.EndCombo();
                }
                Pick("牵绳方##poseleash", ref poseHolder);
                Pick("被牵方##poseleash", ref poseLeashed);
                if(ImGui.RadioButton("左手##poseleash", poseSide == 0)) poseSide = 0;
                ImGui.SameLine();
                if(ImGui.RadioButton("右手##poseleash", poseSide == 1)) poseSide = 1;
                ImGui.SetNextItemWidth(190 * scale);
                if(ImGui.BeginCombo("类型##poseleash", LeashTypeName(poseSkin))) {
                    foreach(var (typeId, typeName) in LeashTypes)
                        if(AdultOptions.LeashTypeOffered(config, typeId, TypePart(poseSkin)) && ImGui.Selectable(typeName, typeId == TypePart(poseSkin))) poseSkin = KnownSkin(LookKey(typeId, SkinPart(poseSkin), HandlePart(poseSkin)));
                    ImGui.EndCombo();
                }
                ImGui.SetNextItemWidth(190 * scale);
                if(ImGui.BeginCombo("外观##poseleash", LeashSkinName(poseSkin))) {
                    foreach(var (skinId, skinName, _) in LeashSkins)
                        if(ImGui.Selectable(skinName, skinId == SkinPart(poseSkin))) poseSkin = KnownSkin(LookKey(TypePart(poseSkin), skinId, HandlePart(poseSkin)));
                    ImGui.EndCombo();
                }
                var ok = poseHolder != 0 && poseLeashed != 0 && poseHolder != poseLeashed && NameOfActor(poseHolder) != "..." && NameOfActor(poseLeashed) != "...";
                if(!ok) ImGui.BeginDisabled();
                if(ImGui.Button("+ 添加牵引绳##poseleash", new Vector2(140 * scale, 0))) leashes.PoseLeashAdd(poseHolder, poseLeashed, poseSide, poseSkin);
                if(!ok) ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("在牵引者的手与被牵引角色之间添加一根牵引绳。为同一对角色再次添加会更新现有牵引绳。");
            }
            ImGui.Spacing();
            // (the same as outside GPose: every leash there)
            if(leashes.Posed.Count > 0) {
                var length = Math.Max((int)MathF.Round(leashes.Posed[0].Line.Length * 100), 10);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("链条长度", ref length, 10, 100, "%d%%"))
                    leashes.SetPoseLengths(length);
                if(ImGui.IsItemHovered()) PluginTip.Text("两者之间垂下的链长，其余部分收在手中。");
            }
            {
                var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("链条尺寸", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                if(ImGui.IsItemDeactivatedAfterEdit()) Save();
                var off = (int)MathF.Round(config.LeashClearance * 100);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("身体净空", ref off, 0, 50, "%d 厘米")) config.LeashClearance = Math.Clamp(off / 100f, 0f, 0.5f);
                if(ImGui.IsItemDeactivatedAfterEdit()) Save();
            }
            // the leashes there: the hand each is in (a click swaps it), and an x to take it off
            var remove = -1;
            var changed = false;
            for(var i = 0; i < leashes.Posed.Count; i++) {
                var (holder, line) = leashes.Posed[i];
                if(ImGui.SmallButton($"x##poseleashx{i}")) remove = i;
                ImGui.SameLine();
                if(ImGui.SmallButton($"{(line.Side == 0 ? "左手" : "右手")}##poseleashside{i}")) { Leashes.SwitchPoseHand(line); changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Action("换手");
                ImGui.SameLine();
                ImGui.TextUnformatted($"{NameOfActor(holder)}  ->  {NameOfActor(line.Actor)}  ({LeashTypeName(line.Skin)}{(line.Length < 0.995f ? $", {line.Length * 100:0}%" : string.Empty)})");
                if(line.SpotRest != null) {
                    ImGui.SameLine();
                    if(ImGui.SmallButton($"重置挂点##poseleashclip{i}")) Leashes.ClipBack(line);
                    if(ImGui.IsItemHovered()) PluginTip.Text("将挂点恢复到默认位置。");
                }
            }
            leashes.FinishPoseEdit(remove, changed);
            if(leashes.Posed.Count > 0)
                ImGui.TextDisabled("按住 Ctrl 点击/拖动被牵引角色：设置挂点位置。\n按住 Ctrl 滚动滚轮：调整挂点与皮肤的距离。");
        }

        protected override void DrawBody() {
            if(Client.IsGPosing) { if(balloons) ImGui.TextDisabled("集体动作中不能使用气球。"); else DrawPose(); return; }
            var scale = UiScale;
            if(balloons) { DrawBalloonSettings(); return; }
            // the mode: pulled along behind you, walked in front, or free (/slappy cpose)
            if(ImGui.RadioButton("拉到身后", config.LeashMode == 0) && config.LeashMode != 0) { config.LeashMode = 0; Save(); }
            ImGui.SameLine();
            if(ImGui.RadioButton("走在身前", config.LeashMode == 1) && config.LeashMode != 1) { config.LeashMode = 1; Save(); }
            ImGui.SameLine();
            if(ImGui.RadioButton("自由模式", config.LeashMode == 2) && config.LeashMode != 2) { config.LeashMode = 2; Save(); }
            if(ImGui.IsItemHovered()) PluginTip.Text("不牵领、不拉拽、不减速，双方完全自由移动。");
            // free mode: the chain's length - the rest of it taken up into your hand (every leash; one alone: the mouse
            // wheel over it)
            // (every mode: walking them, they walk that much closer too - no shorter than 30% there, or they'd be in you)
            if(leashes.FirstNonBalloon is { } firstLeash) {
                var free = leashes.LeashFree;
                var least = leashes.LeastLengthPercent;
                var length = Math.Max((int)MathF.Round(firstLeash.Length * 100), least);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("链条长度", ref length, least, 100, "%d%%")) leashes.SetChainLengths(length);
                if(ImGui.IsItemHovered()) PluginTip.Text(free
                    ? "你们之间垂下的链长，其余部分收在手中。\n将鼠标悬停在下方名字上滚动滚轮可单独调节某条牵引绳。"
                    : "你们之间垂下的链长（其余部分收在手中），链子越短对方跟得越近。\n将鼠标悬停在下方名字上滚动滚轮可单独调节某条牵引绳。");
            }
            // the chain's size: bigger / smaller links - on top of the size it has (yours - the others see your leashes so too)
            {
                var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("链条尺寸", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
                if(ImGui.IsItemDeactivatedAfterEdit()) Save();
                if(ImGui.IsItemHovered()) PluginTip.Text("在基础大小上缩放链节（手柄大小不变）。\n链节越大，整条链子也会越长。");
            }
            // how far the chain keeps off the leashed one's body (yours - the others see your leashes so too)
            {
                var off = (int)MathF.Round(config.LeashClearance * 100);
                ImGui.SetNextItemWidth(150 * scale);
                if(ImGui.SliderInt("身体净空", ref off, 0, 50, "%d 厘米")) config.LeashClearance = Math.Clamp(off / 100f, 0f, 0.5f);
                if(ImGui.IsItemDeactivatedAfterEdit()) Save();
                if(ImGui.IsItemHovered()) PluginTip.Text("让链子与对方胸腹保持距离，减少穿模。");
            }
            // how far from you they walk (every spot nearer / further); let go of it: they walk to the new spots
            // (not in free mode: nobody's walked anywhere there)
            if(config.LeashMode != 2) {
                ImGui.SetNextItemWidth(150 * scale);
                var percent = (int)MathF.Round(config.LeashDistanceScale * 100);
                if(ImGui.SliderInt("跟随距离", ref percent, 40, 100, "%d%%")) config.LeashDistanceScale = percent / 100f;
                if(ImGui.IsItemDeactivatedAfterEdit()) {
                    Save();
                    leashes.RelocateAll();
                }
                if(ImGui.IsItemHovered()) PluginTip.Text("缩放对方跟随行走时的距离（默认 100%）。");
            }
            if(UiToggle("点击即猛拉", ref config.LeashYankOnClick)) Save();
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "开启后，点击牵引绳上的玩家或其名字会猛拉牵引绳。关闭后，点击玩家仍是抓取或拍打。", ("右键名字打开猛拉菜单", "右键"));
            DrawHands();
        }

        private void DrawHands() {
            var scale = UiScale;
            ImGui.Spacing();
            spots.Clear();
            var width = 150 * scale;
            var height = 26 * scale;
            LeashLine? takeOff = null;
            // (as wide as its two columns: the window sizes itself to it - nothing above was wide enough in the balloons')
            var tableWidth = width * 2 + ImGui.GetStyle().CellPadding.X * 4 + ImGui.GetStyle().ItemSpacing.X;
            if(ImGui.BeginTable("##leashhands", 2, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX, new Vector2(tableWidth, 0))) {
                ImGui.TableSetupColumn("左手", ImGuiTableColumnFlags.WidthFixed, width);
                ImGui.TableSetupColumn("右手", ImGuiTableColumnFlags.WidthFixed, width);
                ImGui.TableHeadersRow();
                for(var slot = 0; slot < Leashes.PerHand; slot++) {
                    ImGui.TableNextRow();
                    for(var side = 0; side < 2; side++) {
                        ImGui.TableNextColumn();
                        var line = leashes.AtSpot(side, slot);
                        if(line != null && line.Balloon != balloons) { DrawTakenElsewhere(line, width, height); continue; }
                        var name = line != null ? pairs.NameOf(line.Actor) + (line.Length < 0.995f ? $"  {line.Length * 100:0}%" : string.Empty) +
                            (consents.LeashAcceptedBy(line) ? string.Empty : "（询问中）") : "-";
                        var label = $"{slot + 1}.  {(line == dragging && line != null ? "..." : name)}##spot{side}{slot}";
                        if(line == null) ImGui.PushStyleColor(ImGuiCol.Button, UiTheme.TileBg);
                        // (someone there: their name, and a red x beside it to unleash them)
                        var clicked = ImGui.Button(label, new Vector2(line != null ? width - height - 3 * scale : width, height));
                        if(line == null) ImGui.PopStyleColor();
                        spots[(side, slot)] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
                        if(line != null) {
                            // (held and dragged: picked up)
                            if(dragging == null && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 4)) dragging = line;
                            // (the mouse wheel over their name: their leash shorter / longer)
                            if(!balloons && ImGui.IsItemHovered() && !ImGui.GetIO().KeyCtrl && ImGui.GetIO().MouseWheel is var turn and not 0)
                                leashes.WheelLength(line, turn);
                            // (a click - not a drag: a yank)
                            if(clicked && dragging == null && config.LeashYankOnClick) yanks.TriggerYank(Objects.LocalPlayer?.Address ?? 0, line.Actor);
                            if(ImGui.IsItemHovered() && dragging == null)
                                {
                                    var actions = new System.Collections.Generic.List<(string, string)>();
                                    if(config.LeashYankOnClick) actions.Add(("猛拉", "左键"));
                                    if(!balloons) actions.Add(("调节长度", "滚轮"));
                                    actions.Add(("移动或交换挂点", "拖动"));
                                    actions.Add((balloons ? "颜色与松手" : "解开", "右键"));
                                    PluginTip.Show(null, null, actions.ToArray());
                                }
                            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup($"##leashmenu{side}{slot}");
                            if(PluginTip.BeginPopup($"##leashmenu{side}{slot}")) {
                                ImGui.TextDisabled(name);
                                if(!balloons) {
                                    var length = (int)MathF.Round(line.Length * 100);
                                    ImGui.SetNextItemWidth(120 * scale);
                                    if(ImGui.SliderInt("牵引绳##len", ref length, 30, 100, "%d%%")) Leashes.SetLength(line, length / 100f);
                                    if(ImGui.IsItemHovered()) PluginTip.Show(null, "调节挂点伸出的距离。", ("指向玩家调节", "Ctrl + 滚轮"));
                                }
                                if(ImGui.Selectable("猛拉")) yanks.TriggerYank(Objects.LocalPlayer?.Address ?? 0, line.Actor);
                                if(line.SpotRest != null && ImGui.Selectable("重置挂点位置")) Leashes.ClipBack(line);
                                if(line.SpotRest != null && ImGui.IsItemHovered()) PluginTip.Show(null, "你选择了自定义扣点位置。", ("在玩家身上重选", "Ctrl + 左键"), ("在此恢复默认", "左键"));
                                if(ImGui.BeginMenu($"牵引绳：{LeashSkinName(line.Skin)}")) {
                                    foreach(var (skinId, skinName, _) in LeashSkins)
                                        if(ImGui.MenuItem(skinName, string.Empty, skinId == SkinPart(line.Skin)))
                                            Leashes.SetSkin(line, skinId);
                                    ImGui.EndMenu();
                                }
                                if(!balloons && ImGui.BeginMenu($"类型：{LeashTypeName(line.Skin)}")) {
                                    foreach(var (typeId, typeName) in LeashTypes)
                                        if(AdultOptions.LeashTypeOffered(config, typeId, TypePart(line.Skin)) && ImGui.MenuItem(typeName, string.Empty, typeId == TypePart(line.Skin)))
                                            Leashes.SetType(line, typeId);
                                    ImGui.EndMenu();
                                }
                                if(ImGui.BeginMenu("握柄 / 皮革")) {
                                    foreach(var (handleName, handleColour) in HandleColors)
                                        if(ImGui.MenuItem(handleName, string.Empty, SameColour(HandlePart(line.Skin), handleColour)))
                                            Leashes.SetHandle(line, handleColour);
                                    ImGui.EndMenu();
                                }
                                if(ImGui.Selectable(balloons ? "松手" : "解开")) takeOff = line;
                                PluginTip.EndPopup();
                            }
                            ImGui.SameLine(0, 3 * scale);
                            ImGui.PushStyleColor(ImGuiCol.Button, UiTheme.Danger);
                            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, UiTheme.DangerHover);
                            ImGui.PushStyleColor(ImGuiCol.ButtonActive, UiTheme.Danger);
                            ImGui.PushStyleColor(ImGuiCol.Text, UiTheme.OnAccent);
                            if(ImGui.Button($"x##off{side}{slot}", new Vector2(height, height))) takeOff = line;
                            ImGui.PopStyleColor(4);
                            if(ImGui.IsItemHovered()) PluginTip.Text(balloons ? $"松开 {pairs.NameOf(line.Actor)} 的气球——飘走了" : $"松开 {pairs.NameOf(line.Actor)} 的牵引绳");
                        }
                    }
                }
                ImGui.EndTable();
            }
            if(takeOff != null) leashes.TakeOff(takeOff);
            // another leash out (as /slappy leash): greyed when all six hands' places are taken - or one's already out
            {
                ImGui.Spacing();
                var full = leashes.HandsFull;
                var addWidth = 140 * scale;
                ImGui.SetCursorPosX(MathF.Max((ImGui.GetWindowContentRegionMax().X - addWidth) / 2, ImGui.GetCursorPosX()));
                var noTarget = balloons && commands.BalloonTarget() == 0;
                ImGui.BeginDisabled(full || leashes.Carrying || noTarget);
                if(ImGui.Button(balloons ? "+ 添加气球" : "+ 添加牵引绳", new Vector2(addWidth, 0))) { if(balloons) commands.BalloonAdd(); else commands.LeashCommand(null); }
                ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    PluginTip.Text(full ? "你的双手最多同时牵 6 条。" : leashes.Carrying ? "你手里已经拿着一条牵引绳了，请先拴到别人身上。"
                        : balloons ? (noTarget ? "请先选中目标。" : "把目标变成漂浮在手上的气球。") : "再拿出一条牵引绳拴到别人身上。");
            }
            // dragging: the name under the mouse, the spot it'd go to lit up; let go - moved
            if(dragging != null) {
                var mouse = ImGui.GetMousePos();
                var draw = ImGui.GetForegroundDrawList();
                (int Side, int Slot)? over = null;
                foreach(var (key, (min, max)) in spots)
                    if(mouse.X >= min.X && mouse.X <= max.X && mouse.Y >= min.Y && mouse.Y <= max.Y) over = key;
                if(over is { } target && spots.TryGetValue(target, out var rect))
                    draw.AddRect(rect.Min, rect.Max, ImGui.GetColorU32(UiTheme.BorderActive), 4 * scale, ImDrawFlags.None, 2 * scale);
                var dragName = pairs.NameOf(dragging.Actor);
                var dragAt = mouse + new Vector2(14, 4) * scale;
                var dragSz = ImGui.CalcTextSize(dragName);
                draw.AddRectFilled(dragAt - new Vector2(5, 2) * scale, dragAt + dragSz + new Vector2(5, 2) * scale, ImGui.GetColorU32(UiTheme.PopupBg), 4 * scale);
                draw.AddRect(dragAt - new Vector2(5, 2) * scale, dragAt + dragSz + new Vector2(5, 2) * scale, ImGui.GetColorU32(UiTheme.Border), 4 * scale, ImDrawFlags.None, 1f);
                draw.AddText(dragAt, ImGui.GetColorU32(UiTheme.Text), dragName);
                if(!ImGui.IsMouseDown(ImGuiMouseButton.Left)) {
                    if(over is { } drop) leashes.Move(dragging, drop.Side, drop.Slot);
                    dragging = null;
                }
            }
        }

        /// <summary>The balloons' settings: the rope's size, yanking - then who's on which of your hands.</summary>
        private void DrawBalloonSettings() {
            var scale = UiScale;
            var size = (int)MathF.Round(Math.Clamp(config.LeashChainScale, 0.5f, 2f) * 100);
            ImGui.SetNextItemWidth(150 * scale);
            if(ImGui.SliderInt("绳子粗细", ref size, 50, 200, "%d%%")) config.LeashChainScale = Math.Clamp(size / 100f, 0.5f, 2f);
            if(ImGui.IsItemDeactivatedAfterEdit()) Save();
            if(ImGui.IsItemHovered()) PluginTip.Text("缩放气球牵引绳粗细。");
            if(UiToggle("点击即猛拉", ref config.LeashYankOnClick)) Save();
            if(ImGui.IsItemHovered()) PluginTip.Action("点击气球或名字猛拉");
            DrawHands();
        }

        /// <summary>A hand's spot taken by the other kind (a leash in the balloons, a balloon in the leashes): greyed.</summary>
        private void DrawTakenElsewhere(LeashLine line, float width, float height) {
            ImGui.BeginDisabled();
            ImGui.Button($"{line.Slot + 1}.  ({(line.Balloon ? "气球" : "牵引绳")})##elsewhere{line.Side}{line.Slot}", new Vector2(width, height));
            ImGui.EndDisabled();
        }
    }

    /// <summary>Every frame (UI): the leashes window opened when someone's first clipped on.</summary>
    internal void UpdateLeashWindow() {
        leashes.UpdatePoseLeashes();
        var empty = leashes.FirstNonBalloon == null;
        if(!empty && leashWindowWasEmpty && config.LeashWindow) leashWindow.IsOpen = true;
        leashWindowWasEmpty = empty;
        var noBalloons = !leashes.HasBalloons;
        if(!noBalloons && balloonWindowWasEmpty) balloonWindow.IsOpen = true;
        balloonWindowWasEmpty = noBalloons;
    }

    private bool leashWindowWasEmpty = true, balloonWindowWasEmpty = true;
}
