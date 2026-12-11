using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

/// <summary>One hand's strokes in a hand DPS (HandDps.cs).</summary>
public sealed class HandStroke {
    public float Speed = 80f;     // strokes a minute
    public float Amount = 0.6f;   // how much of the shaft each goes along (0.1 - 1)
    public int From;              // where round it: 0 the side (where the arm comes from), 1 the top, 2 underneath
    public float Left, Up;        // moved off the shaft: left / right, up / down of it (metres)
    public float Thick;           // the shaft taken as this much thicker for the grip (metres, on its radius)
    public int Thumb;             // the thumb toward: 0 the tip, 1 the base
}

/// <summary>What a piece of clothing turns into when it's taken off (nothing, unless picked) - and its dyes.</summary>
public sealed class UndressPiece {
    public uint Item;        // (the game's item; 0: nothing)
    public byte Dye1, Dye2;  // (the game's dyes; 0: none)
}

// The options window (the cog in the main window's title bar): Undress and Sound.
//   Undress - laid out as Glamourer's equipment list (dyes, item, slot): what each slot becomes once it's "off" - nothing,
//     unless something's picked, with its dyes; and each accessory can go with a piece: off (or swapped) when that piece is.
//     All of it is about YOUR character: it's your own game that takes your clothes off (Undress.cs).
public sealed partial class Plugin {
    // (Glamourer's slots: ears 9, neck 10, wrists 11, right ring 12, left ring 14)
    private static readonly (int Slot, string Name)[] UndressExtras = { (9, "耳环"), (10, "项链"), (11, "手镯"), (12, "右指环"), (14, "左指环"), (UndressFacewear, "面饰") };
    private const int UndressFacewear = 100;   // (not one of Glamourer's equipment slots: its "bonus item" - glasses and the like; no dyes)
    // (every row, named and ordered as Glamourer's own equipment list)
    private static readonly (int Slot, string Name)[] UndressRows = {
        (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部"), (9, "耳部"), (10, "颈部"), (11, "腕部"), (12, "右指环"), (14, "左指环"), (UndressFacewear, "面饰"),
    };
    private static readonly (int Slot, string Name)[] UndressPieceNames = { (3, "头部"), (4, "身体"), (5, "手部"), (7, "腿部"), (8, "脚部") };

    /// <summary>The area whose undressing changes this slot (0: none - it stays on). As it comes: clothes with their own area, accessories stay on.</summary>
    private static int UndressGoesWith(Settings config, int slot) => GoesWith(config.UndressWith, slot);
    private static int GoesWith(Dictionary<int, int> with, int slot) =>
        with.TryGetValue(slot, out var picked) ? picked : UndressSlotKnown(slot) ? slot : 0;

    private Dictionary<int, List<(uint Id, string Name)>>? wearables;     // per slot, by name
    private Dictionary<uint, string>? wearableNames;
    private List<(byte Id, string Name, Vector4 Colour)>? dyes;

    private const string UndressSmallclothes = "内衣（NPC）";
    private static uint UndressSmallclothesId(int slot) => uint.MaxValue - 256u - (uint)slot;   // (as Glamourer numbers it)

    /// <summary>The game's clothes per slot and its dyes, read once.</summary>
    private void LoadWearables() {
        if(wearables != null) return;
        var bySlot = new Dictionary<int, List<(uint, string)>>();
        foreach(var (slot, _) in UndressRows) bySlot[slot] = new List<(uint, string)>();
        var names = new Dictionary<uint, string>();
        var dyeList = new List<(byte, string, Vector4)>();
        try {
            foreach(var item in Data.GetExcelSheet<Lumina.Excel.Sheets.Item>()) {
                if(item.RowId == 0 || item.EquipSlotCategory.ValueNullable is not { } category) continue;
                var name = item.Name.ExtractText();
                if(name.Length == 0) continue;
                void Add(int slot) { bySlot[slot].Add((item.RowId, name)); names[item.RowId] = name; }
                if(category.Head == 1) Add(3);
                else if(category.Body == 1) Add(4);
                else if(category.Gloves == 1) Add(5);
                else if(category.Legs == 1) Add(7);
                else if(category.Feet == 1) Add(8);
                else if(category.Ears == 1) Add(9);
                else if(category.Neck == 1) Add(10);
                else if(category.Wrists == 1) Add(11);
                else if(category.FingerR == 1 || category.FingerL == 1) { Add(12); Add(14); }
            }
            // (facewear: its own sheet - kept apart from the items' ids)
            foreach(var glasses in Data.GetExcelSheet<Lumina.Excel.Sheets.Glasses>()) {
                if(glasses.RowId == 0) continue;
                var name = glasses.Name.ExtractText();
                if(name.Length > 0) bySlot[UndressFacewear].Add((glasses.RowId, name));
            }
            foreach(var list in bySlot.Values) list.Sort((a, b) => string.Compare(a.Item2, b.Item2, StringComparison.OrdinalIgnoreCase));
            // (Glamourer's own "Smallclothes (NPC)" - not an item in the game's list: its made-up id for each slot, first in the list)
            foreach(var slot in new[] { 3, 4, 5, 7, 8 }) {
                var smallclothes = UndressSmallclothesId(slot);
                bySlot[slot].Insert(0, (smallclothes, UndressSmallclothes));
                names[smallclothes] = UndressSmallclothes;
            }
            foreach(var stain in Data.GetExcelSheet<Lumina.Excel.Sheets.Stain>()) {
                if(stain.RowId == 0 || stain.RowId > byte.MaxValue) continue;
                var name = stain.Name.ExtractText();
                if(name.Length == 0) continue;
                var c = stain.Color;
                dyeList.Add(((byte)stain.RowId, name, new Vector4(((c >> 16) & 0xFF) / 255f, ((c >> 8) & 0xFF) / 255f, (c & 0xFF) / 255f, 1f)));
            }
        } catch(Exception ex) {
            Log.Warning($"[undress] the game's clothes couldn't be read: {ex.Message}");
        }
        wearables = bySlot;
        wearableNames = names;
        dyes = dyeList;
    }

    private sealed class OptionsWindow : Window {
        private readonly Plugin plugin;
        private string itemFind = string.Empty, dyeFind = string.Empty;
        private const int MostShown = 250;

        // (an ordinary window: one size for every tab, dragged bigger or smaller like any other - it scrolls when it's
        // smaller than what's in it)
        public OptionsWindow(Plugin plugin) : base("Slappy & Grabby - 设置###GrabbySlappyOptions") {
            this.plugin = plugin;
            Size = new System.Numerics.Vector2(640, 620);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new System.Numerics.Vector2(360, 240), MaximumSize = new System.Numerics.Vector2(4000, 4000) };
        }

        private static float Scale => UiScale;

        internal bool collapseSpots = true;
        private bool selectDps;
        public override void OnOpen() { collapseSpots = true; }

        /// <summary>(/slappy dps) The window up, on its DPS tab.</summary>
        public void ShowDps() { IsOpen = true; selectDps = true; }

        private bool selectGeneral;
        /// <summary>(The main window's "Settings":) the window up, on its General tab.</summary>
        public void ShowGeneral() { IsOpen = true; selectGeneral = true; }

        /// <summary>The General tab: on or off, where, and the plugin's chat lines.</summary>
        private static bool General(Settings config) {
            var changed = false;
            ImGui.Spacing();
            changed |= ImGui.Checkbox("开启", ref config.Enabled);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("抓取、拍打、牵手，以及配对玩家的手放在你身上。\n关闭：整个插件停止——一切松开，同步断开。\n战斗中与 PvP 中永不生效。");
            ImGui.SameLine(0, 16 * Scale);
            ImGui.BeginDisabled(!config.Enabled);
            changed |= ImGui.Checkbox("集体动作中", ref config.InGpose);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("在集体动作中也可以抓取和拍打。");
            ImGui.SameLine(0, 16 * Scale);
            changed |= ImGui.Checkbox("副本中", ref config.InDuty);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("在副本中也可以抓取和拍打（战斗中不行）。\n在副本或 PvP 中无法被牵着走或拴着走。");
            ImGui.EndDisabled();
            ImGui.Spacing();
            if(ImGui.Checkbox("关闭 Slappy 聊天提示", ref config.ChatMuted)) { ChatQuiet = config.ChatMuted; changed = true; }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("插件在聊天框里输出的内容——某条命令做了什么、谁在请求等等。\n命令列表（输入未知的 /slappy ...）仍会显示。");
            changed |= ImGui.Checkbox("在服务器信息栏显示", ref config.ServerInfoBar);
            changed |= ImGui.Checkbox("动态插入系统（18+）", ref config.DpsOn);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("关闭：完全没有 DPS——没人的会进入你，你的也不会进入任何人，你也看不到配对的。");
            return changed;
        }

        private bool selectKeys;
        /// <summary>(The main window's "Keybind configurations":) the window up, on its Keybinds tab.</summary>
        public void ShowKeys() { IsOpen = true; selectKeys = true; }

        // (GPose: who's picked as the giver / the receiver, and the spot)
        private nint poseGiver, poseReceiver;
        private int poseSpot;

        public override void Draw() {
            var config = plugin.config;
            var changed = false;
            if(ImGui.BeginTabBar("##slappyoptions")) {
                var keysFlags = selectKeys ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                selectKeys = false;
                var generalFlags = selectGeneral ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                selectGeneral = false;
                if(ImGui.BeginTabItem("通用", generalFlags)) { changed |= General(config); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("按键", keysFlags)) { ImGui.BeginDisabled(!config.Enabled); changed |= plugin.settingsWindow.DrawKeys(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("抓取")) { ImGui.BeginDisabled(!config.Enabled); changed |= Grab(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("授权")) { ImGui.BeginDisabled(!config.Enabled); changed |= Consent(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("脱衣")) { ImGui.BeginDisabled(!config.Enabled); changed |= Undress(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                var dpsFlags = selectDps ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                selectDps = false;
                if(ImGui.BeginTabItem("DPS", dpsFlags)) { ImGui.BeginDisabled(!config.Enabled); changed |= Dps(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("行走")) { ImGui.BeginDisabled(!config.Enabled); changed |= Walking(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("音效")) { ImGui.BeginDisabled(!config.Enabled); changed |= Sound(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                ImGui.EndTabBar();
            }
            if(changed) plugin.Save();
        }

        // ---------------------------------------------------------------- consent

        private static bool Consent(Settings config) {
            ImGui.TextUnformatted("所有人的默认授权设置");
            ImGui.TextDisabled("勾选：无需询问即允许。用于你还没有单独设置过的人。");
            ImGui.Spacing();
            var changed = ImGui.Checkbox("牵手##defconsent", ref config.DefHandsOk); ConsentTip("Hands"); changed |= AutoDeny(config.DefHandsOk, "hands", ref config.AutoDenyHands);
            changed |= ImGui.Checkbox("牵引绳##defconsent", ref config.DefLeashOk); ConsentTip("Leash"); changed |= AutoDeny(config.DefLeashOk, "leash", ref config.AutoDenyLeash);
            changed |= ImGui.Checkbox("抱起##defconsent", ref config.DefCarryOk); ConsentTip("Carry"); changed |= AutoDeny(config.DefCarryOk, "carry", ref config.AutoDenyCarry);
            changed |= ImGui.Checkbox("亲吻##defconsent", ref config.DefKissOk); ConsentTip("Kiss"); changed |= AutoDeny(config.DefKissOk, "kiss", ref config.AutoDenyKiss);
            changed |= ImGui.Checkbox("脱衣##defconsent", ref config.DefUndressOk); ConsentTip("Undress"); changed |= AutoDeny(config.DefUndressOk, "undress", ref config.AutoDenyUndress);
            changed |= ImGui.Checkbox("DPS##defconsent", ref config.DefDpsOk); ConsentTip("DPS"); changed |= AutoDeny(config.DefDpsOk, "dps", ref config.AutoDenyDps);
            changed |= ImGui.Checkbox("触碰##defconsent", ref config.DefTouchOk); ConsentTip("Touch");
            return changed;
        }

        /// <summary>On the right of an unticked default: its requests said no to at once, no prompt shown.</summary>
        private static bool AutoDeny(bool allowed, string id, ref bool on) {
            if(allowed) return false;
            ImGui.SameLine(110 * Scale);
            return ImGui.Checkbox($"自动拒绝##autodeny{id}", ref on);
        }

        // ---------------------------------------------------------------- grabbing

        private static bool Grab(Settings config) {
            var changed = ImGui.Checkbox("弯腰跪下以便够到##grabcrouch", ref config.GrabCrouchOn);
            ImGui.SameLine();
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.25f, 0.25f, 1f), "（实验性）");
            ImGui.TextDisabled("抓取位置太低或太远、手臂够不到时：身体会向前迈步、弯腰\n或跪下来够到那里。");
            changed |= ImGui.Checkbox("弯腰跪下亲吻##kisscrouch", ref config.KissCrouch);
            changed |= ImGui.Checkbox("走过去抓够不到的人##grabapproach", ref config.GrabApproach);
            changed |= ImGui.Checkbox("转向正在抓取的对象##grabtwist", ref config.GrabTwist);
            changed |= ImGui.Checkbox("忽略我的头发##hairoff", ref config.HairOff);
            ImGui.TextDisabled("谁都不能抓你的头发——手会落到头发下面的头上。");
            return changed;
        }

        // ---------------------------------------------------------------- DPS (the dynamic penetration system)

        // (the order they're listed in)
        private static readonly int[] DpsOrder = { 0, 2, 1 };
        private static readonly int[] DpsGoOrder = { 0, 2, 1, DpsLeftHand, DpsRightHand };

        internal bool Dps(Settings config) {
            var changed = false;
            ImGui.Spacing();
            if(SelfLalafell) {
                // (none of it for a Lalafell: nothing to set up, nothing shown)
                plugin.dpsPicking = -1;
                plugin.dpsPropOn = false;
                ImGui.TextDisabled("拉拉肥无法使用动态插入系统。");
                return false;
            }
            // (top left: lining up on Give / Receive; top right: the configurations - your spots, the test prop)
            changed |= ImGui.Checkbox("自动对齐", ref config.AutoAlign);
            ImGui.SameLine();
            const string configLabel = "DPS 配置";
            var configWidth = ImGui.CalcTextSize(configLabel).X + ImGui.GetStyle().FramePadding.X * 2;
            ImGui.SetCursorPosX(MathF.Max(ImGui.GetCursorPosX(), ImGui.GetWindowContentRegionMax().X - configWidth));
            if(ImGui.Button(configLabel + "##dpsconfig")) plugin.dpsConfigWindow.Toggle();
            // with your target: yours into theirs (top), theirs into yours (bottom) - the same as the commands (not in GPose)
            if(!Client.IsGPosing) {
                ImGui.TextColored(new Vector4(1f, 0.6f, 0.85f, 1f), "与你的目标");
                ImGui.Separator();
                for(var role = 0; role < 2; role++) {
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(role == 0 ? "攻" : "受");
                    if(ImGui.IsItemHovered()) ImGui.SetTooltip(role == 0 ? "你的插入目标的——/slappy top <部位>" : "目标的插入你的——/slappy bot <部位>");
                    foreach(var i in DpsGoOrder) {
                        ImGui.SameLine(i == DpsGoOrder[0] ? 50 * Scale : 0);
                        var goLabel = char.ToUpperInvariant(DpsNames[i][0]) + DpsNames[i][1..];
                        if(ImGui.Button($"{goLabel}##dpsgo{role}{i}", new Vector2(ImGui.CalcTextSize(goLabel).X + 16 * Scale, 0))) plugin.DpsCommand(i, role == 1);
                    }
                }
                if(ImGui.Button("停止##dpsstop", new Vector2(70 * Scale, 0))) plugin.DpsStopAll();
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("结束当前动作——你的，以及和你进行中的人。也可用 /slappy stop，或走开 5 米。");
                ImGui.SameLine();
                ImGui.TextDisabled("先选中一个配对玩家。会先征求对方同意——除非对方已为你勾选 DPS。");
            }

            ImGui.Spacing();
            // (presets: all of it saved by name - loaded, deleted)
            changed |= plugin.DpsPresetsBar(Scale);
            changed |= DpsSections(config);
            DpsPose();
            return changed;
        }

        /// <summary>The DPS settings' dropdowns: the hands, sounds, jiggle, bulge, the mouth, the spots, faces, moans, knot,
        /// dangling - each lit while what it's about is going on.</summary>
        internal bool DpsSections(Settings config) {
            var changed = false;
            // (your hands' strokes - each its own dropdown, green while that hand's going)
            changed |= plugin.HandDpsSettings(config, Scale);
            // (lit while they're in use: something in your pussy or butthole - or yours in someone's)
            var takingLow = TakingIn(0) || TakingIn(1);
            var givingLow = plugin.GivingIn(0) || plugin.GivingIn(1);
            var givingHand = plugin.GivingIn(DpsLeftHand) || plugin.GivingIn(DpsRightHand);   // (yours in a hand - someone's, or your own)
            if(DpsSection(2, "撞击音效###dpssound", takingLow)) {
                ImGui.Indent();
                const string offReceiver = "撞击声来自被插入的一方——用对方设定的音量。\n口部没有声音。";
                changed |= ImGui.Checkbox("##plapon", ref config.PlapOn);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(offReceiver);
                ImGui.SameLine();
                if(!config.PlapOn) ImGui.BeginDisabled();
                ImGui.SetNextItemWidth(160 * Scale);
                var plap = Math.Clamp(config.PlapSound, 0, PlapNames.Length - 1);
                if(ImGui.Combo("撞击声##plap", ref plap, PlapNames, PlapNames.Length)) { config.PlapSound = plap; changed = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(offReceiver);
                // (how loud: 100% is already twice the clips as they come - they're quiet - and it goes to twice that)
                ImGui.SameLine();
                ImGui.SetNextItemWidth(110 * Scale);
                var boost = Math.Clamp(config.PlapBoost, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("##plapboost", ref boost, 0f, 200f, "%.0f%%")) { config.PlapBoost = Math.Clamp(boost / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(offReceiver);
                changed |= ImGui.Checkbox("房间混响##roomecho", ref config.RoomEcho);
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("你（作为被插入方）的撞击声会带上空间感——轻微回声，距离越远越闷。\n其他人听到的也是这样。");
                if(!config.PlapOn) ImGui.EndDisabled();
                ImGui.Unindent();
            }
            if(DpsSection(3, "晃动###dpsjiggle", takingLow || givingLow)) {
                ImGui.Indent();
                JiggleSettings(config);
                var styles = JigglePartStyles(config);
                // (every part's style at once - each can still be changed on its own, on its row)
                var same = styles[0] == styles[1] && styles[1] == styles[2];   // (the belly's in Bulge)
                // (the word over the sliders, the dropdown over the parts' own dropdowns)
                ImGui.SetCursorPosX(110 * Scale);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted("风格");
                ImGui.SameLine(110 * Scale + 160 * Scale + 4 * Scale);
                ImGui.SetNextItemWidth(90 * Scale);
                if(ImGui.BeginCombo("##jigglestyleall", same ? JiggleStyleNames[styles[0]] : "混合")) {
                    for(var n = 0; n < JiggleStyleNames.Length; n++)
                        if(ImGui.Selectable(JiggleStyleNames[n], same && styles[0] == n)) { for(var j = 0; j < 3; j++) styles[j] = n; changed = true; }
                    ImGui.EndCombo();
                }
                for(var j = 0; j < 3; j++) {
                    changed |= ImGui.Checkbox($"{JiggleNames[j]}##jiggle{j}", ref config.JiggleOn![j]);
                    ImGui.SameLine(110 * Scale);
                    ImGui.SetNextItemWidth(160 * Scale);
                    var percent = config.JiggleStrength![j] * 100f;
                    if(ImGui.SliderFloat($"##jigglestrength{j}", ref percent, 0f, JiggleMostOf(j) * 100f, "%.0f%%")) { config.JiggleStrength[j] = Math.Clamp(percent / 100f, 0f, JiggleMostOf(j)); changed = true; }
                    // (how this part jiggles)
                    ImGui.SameLine(0, 4 * Scale);
                    ImGui.SetNextItemWidth(90 * Scale);
                    var style = styles[j];
                    if(ImGui.Combo($"##jigglestyle{j}", ref style, JiggleStyleNames, JiggleStyleNames.Length)) { styles[j] = style; changed = true; }
                }
                changed |= ImGui.Checkbox("身体反应##react", ref config.ReactOn);
                ImGui.SameLine(110 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var reactPercent = config.ReactStrength * 100f;
                if(ImGui.SliderFloat("##reactstrength", ref reactPercent, 0f, 300f, "%.0f%%")) { config.ReactStrength = Math.Clamp(reactPercent / 100f, 0f, 3f); changed = true; }
                ImGui.Unindent();
            }
            if(DpsSection(4, "隆起###dpsbulge", takingLow)) {
                ImGui.Indent();
                const int belly = 3;
                changed |= ImGui.Checkbox($"{JiggleNames[belly]}##jiggle{belly}", ref config.JiggleOn![belly]);
                ImGui.SameLine(110 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var bellyPercent = config.JiggleStrength![belly] * 100f;
                if(ImGui.SliderFloat($"##jigglestrength{belly}", ref bellyPercent, 0f, JiggleMostOf(belly) * 100f, "%.0f%%")) { config.JiggleStrength[belly] = Math.Clamp(bellyPercent / 100f, 0f, JiggleMostOf(belly)); changed = true; }
                // (the belly: from how deep in it starts, to how deep it's all the way)
                var depthFrom = config.BellyDepthFrom * 100f;
                var depthTo = config.BellyDepthTo * 100f;
                ImGui.SetCursorPosX(110 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##bellyfrom", ref depthFrom, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthFrom = Math.Clamp(depthFrom / 100f, 0f, BellyDeepest); if(config.BellyDepthTo < config.BellyDepthFrom + 0.01f) config.BellyDepthTo = MathF.Min(config.BellyDepthFrom + 0.01f, BellyDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##bellyto", ref depthTo, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthTo = Math.Clamp(depthTo / 100f, 0f, BellyDeepest); if(config.BellyDepthFrom > config.BellyDepthTo - 0.01f) config.BellyDepthFrom = MathF.Max(config.BellyDepthTo - 0.01f, 0f); changed = true; }
                ImGui.Unindent();
            }
            // (the mouth's own: lit while something's in yours)
            var mouthBusy = TakingIn(2);
            if(DpsSection(5, "口交###dpsblowjob", mouthBusy)) {
                ImGui.Indent();
                // (the mouth: the face goes with it)
                changed |= ImGui.Checkbox("张开嘴##mouthopens", ref config.MouthOpens);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                // (how wide: 100% as the shape was made - kept as the jaw's degrees, 18 to the 100%)
                var openPercent = Math.Clamp(config.MouthJaw / 18f, 0.25f, 2f) * 100f;
                if(ImGui.SliderFloat("##mouthjaw", ref openPercent, 25f, 200f, "%.0f%%")) { config.MouthJaw = Math.Clamp(openPercent / 100f, 0.25f, 2f) * 18f; changed = true; }
                changed |= ImGui.Checkbox("喉部隆起##throaton", ref config.ThroatOn);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var throatPercent = config.ThroatStrength * 100f;
                if(ImGui.SliderFloat("##throatstrength", ref throatPercent, 0f, 300f, "%.0f%%")) { config.ThroatStrength = Math.Clamp(throatPercent / 100f, 0f, 3f); changed = true; }
                // (the throat: from how deep in it starts, to how deep it's all the way - its own, not the belly's)
                var throatFrom = config.ThroatDepthFrom * 100f;
                var throatTo = config.ThroatDepthTo * 100f;
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##throatfrom", ref throatFrom, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthFrom = Math.Clamp(throatFrom / 100f, 0f, ThroatDeepest); if(config.ThroatDepthTo < config.ThroatDepthFrom + 0.01f) config.ThroatDepthTo = MathF.Min(config.ThroatDepthFrom + 0.01f, ThroatDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##throatto", ref throatTo, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthTo = Math.Clamp(throatTo / 100f, 0f, ThroatDeepest); if(config.ThroatDepthFrom > config.ThroatDepthTo - 0.01f) config.ThroatDepthFrom = MathF.Max(config.ThroatDepthTo - 0.01f, 0f); changed = true; }
                // (its sounds: sucking, and gagging past where the throat starts - each on or off, which, how loud)
                changed |= ImGui.Checkbox("吮吸声##bjsucks", ref config.BjSucks);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var suckPick = Math.Clamp(config.BjSuckSound, 0, BjSuckNames.Length - 1);
                if(ImGui.Combo("##bjsuckpick", ref suckPick, BjSuckNames, BjSuckNames.Length)) { config.BjSuckSound = suckPick; changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(90 * Scale);
                var suckPercent = Math.Clamp(config.BjVolume, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("##bjvolume", ref suckPercent, 0f, 200f, "%.0f%%")) { config.BjVolume = Math.Clamp(suckPercent / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("音量大小：数值越高越响，越低越轻。");
                changed |= ImGui.Checkbox("干呕声##bjgags", ref config.BjGags);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var gagPick = Math.Clamp(config.BjGagSound, 0, BjGagNames.Length - 1);
                if(ImGui.Combo("##bjgagpick", ref gagPick, BjGagNames, BjGagNames.Length)) { config.BjGagSound = gagPick; changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(90 * Scale);
                var gagPercent = Math.Clamp(config.BjGagVolume, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("##bjgagvolume", ref gagPercent, 0f, 200f, "%.0f%%")) { config.BjGagVolume = Math.Clamp(gagPercent / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("音量大小：数值越高越响，越低越轻。");
                ImGui.Unindent();
            }
            // (the butthole, the pussy: they open round it - each lit while something's in it)
            changed |= HoleHeader(6, "后庭###dpsbutthole", 1, ref config.ButtholeOpens, ref config.ButtholeStrength);
            changed |= HoleHeader(7, "阴部###dpspussy", 0, ref config.PussyOpens, ref config.PussyStrength);
            if(DpsSection(8, "面部表情###dpsfaces", takingLow || givingLow || plugin.GivingIn(2) || givingHand)) {
                ImGui.Indent();
                changed |= plugin.DrawFaces();
                ImGui.Unindent();
            }
            if(DpsSection(9, "叫声（语音音量）###dpsmoans", takingLow || givingLow || plugin.GivingIn(2) || givingHand)) {
                ImGui.Indent();
                changed |= plugin.DrawMoans();
                ImGui.Unindent();
            }
            if(DpsSection(10, "卡点位置（实验性）###dpsknot", takingLow)) {
                ImGui.Indent();
                changed |= plugin.DrawKnot();
                ImGui.Unindent();
            }
            if(DpsSection(11, "布娃娃###dpsdangle", false)) {
                ImGui.Indent();
                changed |= plugin.DrawDangleParts(110f);
                ImGui.Unindent();
            }
            return changed;
        }

        // (the DPS window's settings as a list on the left and the one picked on the right: just that one's settings drawn,
        // no bars - and each one's "in use" kept for the list)
        internal int dpsDetail = -1;
        internal static readonly string[] DpsSectionNames = { "Left hand", "Right hand", "Impact sounds", "Jiggle", "Bulge", "Blowjob", "Anus", "Pussy", "Faces", "Moans", "Knot", "Dangling limbs" };
        internal readonly bool[] dpsSectionLit = new bool[12];

        /// <summary>One of the DPS settings' sections: its bar (lit while in use) - or, the window showing one at a time,
        /// whether it's the one picked.</summary>
        internal bool DpsSection(int index, string label, bool lit, Vector4? litColour = null) {
            if(index is >= 0 and < 12) dpsSectionLit[index] = lit;
            if(dpsDetail >= 0) return index == dpsDetail;
            var colour = litColour ?? new Vector4(0.75f, 0.25f, 0.55f, 0.85f);
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, colour);
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, colour * new Vector4(1.12f, 1.12f, 1.12f, 1f));
            }
            var open = ImGui.CollapsingHeader(label);
            if(lit) ImGui.PopStyleColor(2);
            return open;
        }

        /// <summary>A dropdown, lit while what it's about is going on.</summary>
        private static bool LitHeader(string label, bool lit) {
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.75f, 0.25f, 0.55f, 0.85f));
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.85f, 0.32f, 0.63f, 0.9f));
            }
            var open = ImGui.CollapsingHeader(label);
            if(lit) ImGui.PopStyleColor(2);
            return open;
        }

        /// <summary>A spot's own dropdown: whether it opens round it, and how much - lit while something's in it.</summary>
        private bool HoleHeader(int section, string label, int which, ref bool opens, ref float strength) {
            var changed = false;
            if(!DpsSection(section, label, TakingIn(which))) return false;
            ImGui.Indent();
            changed |= ImGui.Checkbox($"张开##holeopens{which}", ref opens);
            ImGui.SameLine(130 * Scale);
            ImGui.SetNextItemWidth(160 * Scale);
            var percent = Math.Clamp(strength, 0f, 2f) * 100f;
            if(ImGui.SliderFloat($"##holestrength{which}", ref percent, 0f, 200f, "%.0f%%")) { strength = Math.Clamp(percent / 100f, 0f, 2f); changed = true; }
            ImGui.Unindent();
            return changed;
        }

        /// <summary>The DPS configurations: DPS itself, your spots (and their markers), the test prop.</summary>
        internal bool DpsConfig(Settings config) {
            var changed = false;
            ImGui.Spacing();
            if(SelfLalafell) {
                // (none of it for a Lalafell: nothing to set up, nothing shown)
                plugin.dpsPicking = -1;
                plugin.dpsPropOn = false;
                ImGui.TextDisabled("拉拉肥无法使用动态插入系统。");
                return false;
            }
            // (DPS itself: on or off in Settings, General - your spots shown on you whenever one's open here)
            ImGui.Spacing();
            var width = 160 * Scale;
            var collapse = collapseSpots;
            collapseSpots = false;
            foreach(var i in DpsOrder) {
                var name = i switch { 0 => "阴部", 1 => "后庭", _ => "口部" };
                if(collapse) ImGui.SetNextItemOpen(false);   // (closed whenever the window's opened)
                var lit = TakingIn(i);   // (yours in use: lit)
                if(lit) {
                    ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.75f, 0.25f, 0.55f, 0.85f));
                    ImGui.PushStyleColor(ImGuiCol.HeaderHovered, new Vector4(0.85f, 0.32f, 0.63f, 0.9f));
                }
                var spotOpen = ImGui.CollapsingHeader($"{name}###dpshole{i}");
                if(lit) ImGui.PopStyleColor(2);
                if(!spotOpen) continue;
                plugin.dpsShowMask |= 1 << i;   // (open: its points are shown on you)
                var hole = plugin.MyHole(i);
                ImGui.Indent();
                var picking = plugin.dpsPicking == i;
                if(ImGui.Button(picking ? $"在身上点选...（Esc）###dpsset{i}" : $"点选它的位置###dpsset{i}", new Vector2(190 * Scale, 0)))
                    plugin.dpsPicking = picking ? -1 : i;
                if(ImGui.IsItemHovered()) ImGui.SetTooltip($"然后在你自己身上点击{DpsNames[i]}的位置：起点就设在那里。");
                ImGui.SameLine();
                if(ImGui.Button($"重置##dpsclear{i}")) { config.DpsHoles![i] = DpsDefault(i); hole = config.DpsHoles[i]; changed = true; }
                if(ImGui.IsItemHovered()) ImGui.SetTooltip("恢复默认设置。");

                // the start: the opening
                ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), "起点（入口）");
                ImGui.SetNextItemWidth(width);
                var centimetres = hole.InOut * 100;
                if(ImGui.SliderFloat($"内 / 外##dps{i}", ref centimetres, -5f, 5f, "%.1f 厘米")) { hole.InOut = centimetres / 100; changed = true; }
                // (the start moved a little: left / right, up / down, forward / back)
                var start = hole.StartBy * 100;
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"左 / 右##dpsstart{i}", ref start.X, -5f, 5f, "%.1f 厘米")) { hole.StartBy = start / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"上 / 下##dpsstart{i}", ref start.Y, -5f, 5f, "%.1f 厘米")) { hole.StartBy = start / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"前 / 后##dpsstart{i}", ref start.Z, -5f, 5f, "%.1f 厘米")) { hole.StartBy = start / 100; changed = true; }

                // the middle: as deep as it goes - past it, it's pushed into itself
                ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), "中点（最深的位置——超过这里就会被压回自身）");
                ImGui.SetNextItemWidth(width);
                var along = hole.MidAlong * 100;
                if(ImGui.SliderFloat($"到终点的距离##dpsmid{i}", ref along, 5f, 95f, "%.0f%%")) { hole.MidAlong = along / 100; changed = true; }
                var off = hole.Mid * 100;
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"左 / 右##dpsmid{i}", ref off.X, -15f, 15f, "%.1f 厘米")) { hole.Mid = off / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"上 / 下##dpsmid{i}", ref off.Y, -15f, 15f, "%.1f 厘米")) { hole.Mid = off / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"前 / 后##dpsmid{i}", ref off.Z, -15f, 15f, "%.1f 厘米")) { hole.Mid = off / 100; changed = true; }

                // the end: where inside the body it heads for
                ImGui.TextColored(new Vector4(0.8f, 0.8f, 0.8f, 1f), i == 2 ? "终点（朝向的位置——从颈部算起）" : "终点（朝向的位置——从脊柱中点算起）");
                var by = hole.Inside * 100;
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"左 / 右##dpsin{i}", ref by.X, -15f, 15f, "%.1f 厘米")) { hole.Inside = by / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"上 / 下##dpsin{i}", ref by.Y, -25f, 25f, "%.1f 厘米")) { hole.Inside = by / 100; changed = true; }
                ImGui.SetNextItemWidth(width);
                if(ImGui.SliderFloat($"前 / 后##dpsin{i}", ref by.Z, -20f, 20f, "%.1f 厘米")) { hole.Inside = by / 100; changed = true; }
                ImGui.Unindent();
                ImGui.Spacing();
            }
            return changed;
        }

        /// <summary>GPose: givers and receivers picked by hand - any number of givers on a receiver, a giver a receiver too.</summary>
        internal void DpsPose() {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(1f, 0.6f, 0.85f, 1f), "集体动作");
            ImGui.Separator();
            if(!Client.IsGPosing) { ImGui.TextDisabled("在集体动作中，谁攻谁受在这里指定。"); return; }
            var actors = plugin.DpsPoseActors();
            if(actors.Count < 2) { ImGui.TextDisabled("集体动作中需要两个角色。"); return; }
            string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return "..."; }
            void Pick(string label, ref nint picked) {
                // (the eye: that one targeted in GPose - to see who's who)
                var known = picked != 0 && NameOfActor(picked) != "...";
                if(!known) ImGui.BeginDisabled();
                ImGui.PushFont(Dalamud.Interface.UiBuilder.IconFont);
                var look = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Eye)}##eye{label}");
                ImGui.PopFont();
                if(!known) ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("在集体动作中选中对方。");
                if(look && known) plugin.DpsPoseTarget(picked);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(190 * Scale);
                if(!ImGui.BeginCombo(label, NameOfActor(picked))) return;
                foreach(var (address, name) in actors) if(ImGui.Selectable($"{name}##{address}", address == picked)) picked = address;
                ImGui.EndCombo();
            }
            Pick("攻方##dpspose", ref poseGiver);
            Pick("受方##dpspose", ref poseReceiver);
            ImGui.SetNextItemWidth(190 * Scale);
            if(ImGui.BeginCombo("部位##dpspose", DpsNames[Math.Clamp(poseSpot, 0, DpsNames.Length - 1)])) {
                foreach(var i in DpsGoOrder) if(ImGui.Selectable(DpsNames[i], i == poseSpot)) poseSpot = i;
                ImGui.EndCombo();
            }
            var ok = poseGiver != 0 && poseReceiver != 0 && (poseGiver != poseReceiver || DpsHand(poseSpot)) && NameOfActor(poseGiver) != "..." && NameOfActor(poseReceiver) != "...";
            if(!ok) ImGui.BeginDisabled();
            if(ImGui.Button("添加##dpspose", new Vector2(90 * Scale, 0))) plugin.DpsPoseAdd(poseGiver, poseReceiver, poseSpot);
            if(!ok) ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("攻方的插入受方的部位。一个受方可以接多个攻方，一个攻方也可以同时是别人的受方——\n但一个攻方自己同时只能插入一处（重复添加即改到别处）。");
            ImGui.SameLine();
            if(ImGui.Button("全部清除##dpspose")) plugin.dpsPose.Clear();
            var remove = -1;
            for(var i = 0; i < plugin.dpsPose.Count; i++) {
                var (giver, receiver, spot) = plugin.dpsPose[i];
                if(ImGui.SmallButton($"x##dpsposex{i}")) remove = i;
                ImGui.SameLine();
                ImGui.TextUnformatted($"{NameOfActor(giver)}  →  {NameOfActor(receiver)} 的 {DpsNames[spot]}");
            }
            if(remove >= 0) plugin.dpsPose.RemoveAt(remove);
        }

        /// <summary>One of your spots in use: something of a pair's in it - or the test prop at it.</summary>
        private bool TakingIn(int which) => plugin.ReceivingIn(which) || (plugin.dpsPropOn && plugin.dpsPropShown == which);

        private int propEditSpot;   // (whose offset the test prop's sliders show)

        /// <summary>The test toy's settings (the DPS window, its Test Toy button on): which spot, how fast, how big, and each
        /// spot's own offset for it.</summary>
        internal bool DpsToySettings(Settings config) {
            var changed = false;
            ImGui.SetNextItemWidth(160 * Scale);
            var into = plugin.dpsPropHole;
            const string none = "依次进入每个部位";
            string[] spotNames = { "阴部", "后庭", "口部", "左手", "右手", "双手" };
            if(ImGui.BeginCombo("插入##dpsprop", into is >= 0 and <= 5 ? spotNames[into] : none)) {
                if(ImGui.Selectable(none, into < 0)) { plugin.dpsPropHole = -1; changed = true; }
                for(var i = 0; i < spotNames.Length; i++) {
                    if(i == 3) ImGui.Separator();
                    if(ImGui.Selectable(spotNames[i], into == i)) { plugin.dpsPropHole = i; changed = true; }
                }
                ImGui.EndCombo();
            }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("手：举在你面前，由你自己的手撸动——速度和幅度在「左手 / 右手」设置里。仅在你的屏幕上。");
            if(!plugin.dpsPropOn) return changed;
            var inHands = plugin.dpsPropHole is >= 3 and <= 5;
            ImGui.SetNextItemWidth(220 * Scale);
            if(!inHands) changed |= ImGui.SliderFloat("每分钟抽动##dpsprop", ref config.DpsToySpeed, 5f, 150f, "%.0f");
            ImGui.SetNextItemWidth(220 * Scale);
            changed |= ImGui.SliderFloat("大小##dpsprop", ref config.DpsToySize, 0.5f, 2f, "%.2f");
            // (each spot's own offset for it: the one it's going into now - or the one picked here)
            var spot = inHands ? 3 : plugin.dpsPropHole is >= 0 and <= 2 ? plugin.dpsPropHole : plugin.dpsPropInto >= 0 ? plugin.dpsPropInto : plugin.dpsPropShown is >= 0 and <= 2 ? plugin.dpsPropShown : propEditSpot;
            if(spot is >= 0 and <= 3) propEditSpot = spot;
            if(!inHands && propEditSpot == 3) propEditSpot = 0;
            ImGui.Spacing();
            ImGui.TextUnformatted(propEditSpot == 3 ? "握持位置" : $"调整{(propEditSpot switch { 0 => "阴部", 1 => "后庭", _ => "口部" })}的偏移");
            if(plugin.dpsPropHole < 0) {
                ImGui.SameLine();
                ImGui.TextDisabled("（它现在所在的部位）");
            }
            var by = plugin.DpsPropOffset(propEditSpot) * 100f;
            var angles = plugin.DpsPropAngles(propEditSpot);
            var moved = false;
            var reach = propEditSpot == 3 ? 40f : 15f;
            var swing = propEditSpot == 3 ? 180f : 60f;
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("左 / 右##dpspropx", ref by.X, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("下 / 上##dpspropy", ref by.Y, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("后 / 前##dpspropz", ref by.Z, -reach, reach, "%.1f 厘米");
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("俯仰##dpsproptilt", ref angles.X, -swing, swing, "%.0f°");
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("左右转##dpspropturn", ref angles.Y, -swing, swing, "%.0f°");
            ImGui.SetNextItemWidth(220 * Scale); moved |= ImGui.SliderFloat("翻滚##dpsproproll", ref angles.Z, -180f, 180f, "%.0f°");
            if(ImGui.Button("重置##dpspropoffset")) { by = Vector3.Zero; angles = Vector3.Zero; moved = true; }
            if(moved) { plugin.SetDpsPropOffset(propEditSpot, by / 100f, angles); changed = true; }
            return changed;
        }

        // ---------------------------------------------------------------- Sound

        // ---- walking: how you follow a pair
        private static bool Walking(Settings config) {
            var changed = ImGui.Checkbox("延迟随机跟随", ref config.DelayedFollowing);
            var hovered = ImGui.IsItemHovered();
            ImGui.SameLine();
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.25f, 0.25f, 1f), "（实验性）");
            hovered |= ImGui.IsItemHovered();
            if(hovered) ImGui.SetTooltip("牵着配对玩家走时，你会比对方慢半拍起步、转向和停下\n（延迟量见下方设置，每次略有不同）——走同样的路线，站在同样的位置。\n只影响你自己角色的跟随方式，对方不必开启。");
            ImGui.BeginDisabled(!config.DelayedFollowing);
            ImGui.SetNextItemWidth(220 * Scale);
            var late = Math.Clamp(config.DelayedFollowSeconds, 0.05f, 1f);
            if(ImGui.SliderFloat("延迟量##walk", ref late, 0.05f, 1f, "%.2f 秒")) { config.DelayedFollowSeconds = Math.Clamp(late, 0.05f, 1f); changed = true; }
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("大致落后对方多少——实际会在此基础上随机浮动一点。\n按住 Ctrl 点击可直接输入数值。");
            ImGui.EndDisabled();
            ImGui.TextDisabled("试用范围：仅牵手，不含牵引绳。");
            return changed;
        }

        internal static bool Sound(Settings config) {
            var changed = false;
            ImGui.Spacing();
            changed |= ImGui.Checkbox("牵引绳 / 链子音效##snd", ref config.SoundLeash);
            changed |= ImGui.Checkbox("拍打音效##snd", ref config.SoundSlaps);
            changed |= ImGui.Checkbox("亲吻音效##snd", ref config.SoundKiss);
            changed |= ImGui.Checkbox("DPS（18+）音效##snd", ref config.SoundDps);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("叫声、撞击、吮吸与干呕。");
            ImGui.Spacing();
            ImGui.SetNextItemWidth(220 * Scale);
            var percent = (int)MathF.Round(config.SoundVolume * 100);
            if(ImGui.SliderInt("音量##snd", ref percent, 0, 200, "%d%%")) { config.SoundVolume = percent / 100f; changed = true; }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("在游戏自带音效音量的基础上叠加。");
            ImGui.SetNextItemWidth(220 * Scale);
            var meters = (int)MathF.Round(config.SoundDistance);
            if(ImGui.SliderInt("距离（离镜头）##snd", ref meters, 5, 35, "%d 米")) { config.SoundDistance = meters; changed = true; }
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("距离摄像机多远以内还能听到声音——声音会随距离减弱，超出该距离则完全静音。");
            changed |= ImGui.Checkbox("切出窗口时静音##snd", ref config.SoundsMutedTabbedOut);
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("游戏不是前台窗口时不发声。");
            return changed;
        }

        // ---------------------------------------------------------------- Undress

        private bool underwearShown;   // (which layer the tab shows: naked or underwear)

        private bool Undress(Settings config) {
            var changed = false;
            plugin.LoadWearables();
            ImGui.Spacing();
            // the two layers: a button each (top left) - the one shown, highlighted
            foreach(var (label, underwear) in new[] { ("裸体层", false), ("内衣层", true) }) {
                if(underwear) ImGui.SameLine();
                var selected = underwearShown == underwear;
                if(selected) {
                    ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
                    ImGui.PushStyleColor(ImGuiCol.ButtonHovered, ImGui.GetColorU32(ImGuiCol.ButtonActive));
                }
                if(ImGui.Button($"{label}##undresslayer")) underwearShown = underwear;
                if(selected) ImGui.PopStyleColor(2);
            }
            ImGui.Separator();
            ImGui.Spacing();
            var wearAs = underwearShown ? config.UnderwearAs : config.UndressAs;
            var wearWith = underwearShown ? config.UnderwearWith : config.UndressWith;
            if(underwearShown) {
                changed |= ImGui.Checkbox("启用内衣层", ref config.UnderwearOn);
                ImGui.TextDisabled("开启：衣服会先脱成这一层——再脱一次，才到裸体层。");
                ImGui.Spacing();
                if(!config.UnderwearOn) ImGui.BeginDisabled();
            }
            ImGui.TextDisabled(underwearShown ? "你自己的角色：各部位作为内衣时会变成什么（通过 Glamourer 实现）。"
                : "你自己的角色：各部位脱掉后会变成什么（通过 Glamourer 实现）。");
            ImGui.Spacing();
            var style = ImGui.GetStyle();
            var square = ImGui.GetFrameHeight();
            var itemWidth = 300 * Scale;
            var labelWidth = 90 * Scale;
            foreach(var (slot, name) in UndressRows) {
                wearAs.TryGetValue(slot, out var piece);
                var nothing = piece == null || piece.Item == 0;
                // the two dyes (facewear has none)
                if(slot == UndressFacewear) ImGui.Dummy(new Vector2(square * 2 + style.ItemInnerSpacing.X, square));
                else {
                    if(DyeSquare($"##dye1{slot}", piece?.Dye1 ?? 0, nothing, square, out var dye1)) { PieceFor(wearAs, slot).Dye1 = dye1; changed = true; }
                    ImGui.SameLine(0, style.ItemInnerSpacing.X);
                    if(DyeSquare($"##dye2{slot}", piece?.Dye2 ?? 0, nothing, square, out var dye2)) { PieceFor(wearAs, slot).Dye2 = dye2; changed = true; }
                }
                // the item
                ImGui.SameLine(0, style.ItemInnerSpacing.X);
                ImGui.SetNextItemWidth(itemWidth);
                if(ItemCombo(slot, piece?.Item ?? 0, out var item)) {
                    if(item == 0) wearAs.Remove(slot);
                    else PieceFor(wearAs, slot).Item = item;
                    changed = true;
                }
                // the slot's name (as Glamourer's: a small plate)
                ImGui.SameLine(0, style.ItemInnerSpacing.X);
                ImGui.BeginDisabled();
                ImGui.Button($"{name}##slot{slot}", new Vector2(labelWidth, 0));
                ImGui.EndDisabled();
                // what it comes off with (a piece of clothing: itself, unless picked otherwise; an accessory: stays on)
                {
                    var goesWith = GoesWith(wearWith, slot);
                    ImGui.SameLine(0, style.ItemSpacing.X);
                    ImGui.SetNextItemWidth(150 * Scale);
                    if(ImGui.BeginCombo($"##with{slot}", goesWith == 0 ? "保持穿着" : $"随{PieceName(goesWith)}一起脱下")) {
                        if(ImGui.Selectable("保持穿着", goesWith == 0)) { SetGoesWith(wearWith, slot, 0); changed = true; }
                        foreach(var (pieceSlot, pieceName) in UndressPieceNames)
                            if(ImGui.Selectable($"随{pieceName}一起脱下", goesWith == pieceSlot)) { SetGoesWith(wearWith, slot, pieceSlot); changed = true; }
                        ImGui.EndCombo();
                    }
                    if(ImGui.IsItemHovered()) ImGui.SetTooltip("哪个部位脱衣时会连带改变这一格。");
                }
            }
            if(underwearShown && !config.UnderwearOn) ImGui.EndDisabled();
            ImGui.Spacing();
            if(ImGui.Button("重新穿好")) plugin.RedressCommand();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("等同于 /slappy redress：把第一件衣服脱下之前穿的东西重新穿上。");
            ImGui.SameLine();
            if(ImGui.Button("为目标穿好")) plugin.RedressTargetCommand();
            if(ImGui.IsItemHovered()) ImGui.SetTooltip("等同于 /slappy dress target：请求你的目标（配对玩家）把脱掉之前的穿着全部穿回。\n由对方的游戏执行——会先征求同意，除非对方已为你勾选“脱衣”。");
            return changed;
        }

        /// <summary>A dye as Glamourer shows it: a square of its colour - click: pick one (with a search), right-click: none.</summary>
        private bool DyeSquare(string id, byte current, bool disabled, float size, out byte picked) {
            picked = current;
            var done = false;
            var colour = new Vector4(0.13f, 0.13f, 0.13f, 1f);
            var shown = "无染色";
            if(current != 0 && plugin.dyes != null) foreach(var d in plugin.dyes) if(d.Id == current) { colour = d.Colour; shown = d.Name; break; }
            if(disabled) ImGui.BeginDisabled();
            if(ImGui.ColorButton(id, colour, ImGuiColorEditFlags.NoTooltip, new Vector2(size, size))) { dyeFind = string.Empty; ImGui.OpenPopup(id + "pick"); }
            if(disabled) ImGui.EndDisabled();
            else {
                if(ImGui.IsItemHovered()) ImGui.SetTooltip(shown);
                if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; done = true; }
            }
            if(ImGui.BeginPopup(id + "pick")) {
                if(ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
                ImGui.SetNextItemWidth(220 * Scale);
                ImGui.InputTextWithHint("##finddye", "搜索...", ref dyeFind, 32);
                if(ImGui.BeginChild("##dyelist", new Vector2(220 * Scale, 300 * Scale), false)) {
                    if(ImGui.Selectable("无染色", current == 0)) { picked = 0; done = true; ImGui.CloseCurrentPopup(); }
                    if(plugin.dyes != null) {
                        var swatch = ImGui.GetTextLineHeight();
                        foreach(var (dye, name, dyeColour) in plugin.dyes) {
                            if(dyeFind.Length > 0 && !name.Contains(dyeFind, StringComparison.OrdinalIgnoreCase)) continue;
                            ImGui.ColorButton($"##sw{dye}", dyeColour, ImGuiColorEditFlags.NoTooltip, new Vector2(swatch, swatch));
                            ImGui.SameLine();
                            if(ImGui.Selectable($"{name}##{dye}", dye == current)) { picked = dye; done = true; ImGui.CloseCurrentPopup(); }
                        }
                    }
                }
                ImGui.EndChild();
                ImGui.EndPopup();
            }
            return done;
        }

        /// <summary>(Kept only when it isn't the slot's default.)</summary>
        private static void SetGoesWith(Dictionary<int, int> with, int slot, int with_) {
            if(with_ == (UndressSlotKnown(slot) ? slot : 0)) with.Remove(slot);
            else with[slot] = with_;
        }

        private static UndressPiece PieceFor(Dictionary<int, UndressPiece> wearAs, int slot) {
            if(!wearAs.TryGetValue(slot, out var piece) || piece == null) wearAs[slot] = piece = new UndressPiece();
            return piece;
        }

        private static string PieceName(int slot) {
            foreach(var (s, name) in UndressPieceNames) if(s == slot) return name;
            return "保持穿着";
        }

        /// <summary>A piece's clothes to pick from, with a search box.</summary>
        private bool ItemCombo(int slot, uint current, out uint picked) {
            picked = current;
            var done = false;
            var shown = current == 0 ? "无" : $"物品 {current}";
            if(current != 0 && slot == UndressFacewear) {
                if(plugin.wearables != null && plugin.wearables.TryGetValue(slot, out var faces)) foreach(var (id, name) in faces) if(id == current) { shown = name; break; }
            } else if(current != 0 && plugin.wearableNames != null && plugin.wearableNames.TryGetValue(current, out var n)) shown = n;
            if(!ImGui.BeginCombo($"##item{slot}", shown, ImGuiComboFlags.HeightLarge)) {
                if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; return true; }
                return false;
            }
            if(ImGui.IsWindowAppearing()) { itemFind = string.Empty; ImGui.SetKeyboardFocusHere(); }
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##finditem", "搜索...", ref itemFind, 64);
            if(ImGui.Selectable("无", current == 0)) { picked = 0; done = true; }
            var count = 0;
            if(plugin.wearables != null && plugin.wearables.TryGetValue(slot, out var list)) {
                foreach(var (id, name) in list) {
                    if(itemFind.Length > 0 && !name.Contains(itemFind, StringComparison.OrdinalIgnoreCase)) continue;
                    if(++count > MostShown) { ImGui.TextDisabled("... 还有更多——输入关键词缩小范围"); break; }
                    if(ImGui.Selectable($"{name}##{id}", id == current)) { picked = id; done = true; }
                }
            }
            ImGui.EndCombo();
            return done;
        }
    }
}
