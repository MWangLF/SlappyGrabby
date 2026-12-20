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
    public float FingerLeft, FingerHigh, FingerForward;   // fingering, moved off her pussy: toward her left / right, up / down her, her front / her back (metres, 5 cm at most)
    public float Thick;           // the shaft taken as this much thicker for the grip (metres, on its radius)
    public int Thumb;             // the thumb toward: 0 the tip, 1 the base
    public int Motion;                // on a penis: 0 by itself (tapped if it's the flaccid one), 1 always stroked, 2 always tapped
    public float PatSpeed = 60f;      // a flaccid penis: pats a minute
    public float PatStrength = 0.5f;  // ...how hard (0.1 - 1)
    public float PatTurn, PatTilt, PatRoll;    // ...the hand turned round them (from their left / right), tilted, rolled (degrees)
    public float PatLeft, PatUp, PatForward;   // ...the hand moved: toward their left / up / out in front (metres)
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
        private bool General(Settings config) {
            var changed = false;
            ImGui.Spacing();
            changed |= ImGui.Checkbox("开启", ref config.Enabled);
            if(ImGui.IsItemHovered()) PluginTip.Text("抓取、拍打、牵手，以及配对玩家的手放在你身上。\n关闭：整个插件停止——一切松开，同步断开。\n战斗中与 PvP 中永不生效。");
            ImGui.SameLine(0, 16 * Scale);
            ImGui.BeginDisabled(!config.Enabled);
            changed |= ImGui.Checkbox("集体动作中", ref config.InGpose);
            if(ImGui.IsItemHovered()) PluginTip.Text("在集体动作中也可以抓取和拍打。");
            ImGui.SameLine(0, 16 * Scale);
            changed |= ImGui.Checkbox("副本中", ref config.InDuty);
            if(ImGui.IsItemHovered()) PluginTip.Text("在副本中也可以抓取和拍打（战斗中不行）。\n在副本或 PvP 中无法被牵着走或拴着走。");
            ImGui.EndDisabled();
            ImGui.Spacing();
            if(ImGui.Checkbox("关闭 Slappy 聊天提示", ref config.ChatMuted)) { ChatQuiet = config.ChatMuted; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("插件在聊天框里输出的内容——某条命令做了什么、谁在请求等等。\n命令列表（输入未知的 /slappy ...）仍会显示。");
            changed |= ImGui.Checkbox("在服务器信息栏显示", ref config.ServerInfoBar);
            changed |= ImGui.Checkbox("动态插入系统（18+）", ref config.DpsOn);
            if(ImGui.IsItemHovered()) PluginTip.Text("关闭：完全没有 DPS——没人的会进入你，你的也不会进入任何人，你也看不到配对的。");
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();
            ImGui.TextDisabled("用第一人称 POV+ 插件时仍会看到自己头的一部分，所以顺手在这里加了个可选项");
            changed |= ImGui.Checkbox("POV+ 调整（第一人称下隐藏头部）", ref config.PovHead);
            if(ImGui.IsItemHovered()) PluginTip.Text("在第一人称视角下将自己的头部（头发、脸部、耳朵、帽子）缩小并下移到颈部，\n避免第一人称看身体时看到头部内部。仅在你的屏幕上生效。");
            if(config.PovHead) {
                ImGui.Indent();
                ImGui.SetNextItemWidth(200 * Scale);
                changed |= ImGui.SliderFloat("头部下移##povsink", ref config.PovHeadSink, -50f, 100f, "%.0f 厘米");
                changed |= plugin.ResetIconMine("PovHeadSink");
                ImGui.SetNextItemWidth(200 * Scale);
                changed |= ImGui.SliderFloat("头部大小##povsize", ref config.PovHeadSize, 1f, 100f, "%.0f%%");
                changed |= plugin.ResetIconMine("PovHeadSize");
                ImGui.Unindent();
            }
            return changed;
        }

        private bool selectKeys;
        /// <summary>(The main window's "Keybind configurations":) the window up, on its Keybinds tab.</summary>
        public void ShowKeys() { IsOpen = true; selectKeys = true; }

        // (GPose: who's picked as the giver / the receiver, and the spot)
        private nint poseGiver, poseReceiver;
        private int poseAction;
        // (Type: 0 a shaft in a spot (Hole: which); 1 a hand (Hole: 0 left, 1 right - Kind: 0 a stroke, 1 fingering her pussy, 2 the butthole);
        // 2 carried; 3 a hand held; 4 a leash; 5 a balloon; 6 a rimjob - the giver's mouth)
        private static readonly (string Label, int Type, int Hole, int Kind)[] PoseActions = {
            ("阴部", 0, 0, 0), ("后庭", 0, 1, 0), ("口部", 0, 2, 0), ("舔后庭", 6, 0, 0), ("乳交", 0, DpsTits, 0),
            ("右手撸动", 1, 1, 0), ("左手撸动", 1, 0, 0), ("右手阴部指交", 1, 1, 1), ("左手阴部指交", 1, 0, 1), ("右手后庭指交", 1, 1, 2), ("左手后庭指交", 1, 0, 2),
            ("抱起", 2, 0, 0), ("牵手", 3, 0, 0), ("牵引绳", 4, 0, 0), ("气球", 5, 0, 0),
        };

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
                if(ImGui.BeginTabItem("玩具")) { ImGui.BeginDisabled(!config.Enabled); changed |= plugin.DrawToys(); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("行走")) { ImGui.BeginDisabled(!config.Enabled); changed |= Walking(config); ImGui.EndDisabled(); ImGui.EndTabItem(); }
                if(ImGui.BeginTabItem("音效")) {
                    ImGui.BeginDisabled(!config.Enabled);
                    changed |= Sound(config);
                    // (the DPS's own, all of them - as in the DPS settings' Sounds)
                    ImGui.Spacing();
                    ImGui.TextColored(new Vector4(0.95f, 0.55f, 0.85f, 1f), "DPS");
                    ImGui.Separator();
                    ImGui.BeginDisabled(!config.SoundDps);
                    changed |= DpsSoundsBody(config);
                    ImGui.EndDisabled();
                    ImGui.EndDisabled();
                    ImGui.EndTabItem();
                }
                if(ImGui.BeginTabItem("统计")) { changed |= Stats(); ImGui.EndTabItem(); } else statsResetStep = 0;
                ImGui.EndTabBar();
            }
            if(changed) plugin.Save();
        }

        // ---------------------------------------------------------------- stats

        private int statsResetStep;   // (the reset: 0 not asked, 1 asked once, 2 asked twice)

        private bool Stats() {
            var main = plugin.mainConfig;
            var changed = ImGui.Checkbox("记录统计数据（仅保存在本地，不会上传）##statson", ref main.StatsOn);
            if(ImGui.IsItemHovered()) PluginTip.Text("关闭后停止计数，保留已有统计数据。");
            if(ImGui.Button("查看统计##statsshow")) plugin.statsWindow.Toggle();
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();
            switch(statsResetStep) {
                case 0:
                    if(ImGui.Button("重置统计##statsreset")) statsResetStep = 1;
                    break;
                case 1:
                    ImGui.TextColored(new Vector4(1f, 0.75f, 0.3f, 1f), "要将所有统计数据清零吗？");
                    if(ImGui.Button("是，重置##statsreset1")) statsResetStep = 2;
                    ImGui.SameLine();
                    if(ImGui.Button("取消##statscancel1")) statsResetStep = 0;
                    break;
                default:
                    ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), "确定要清零吗？此操作无法撤销。");
                    if(ImGui.Button("全部清零##statsreset2")) { plugin.ResetStats(); statsResetStep = 0; Say("[Slappy & Grabby] 统计数据已清零。"); }
                    ImGui.SameLine();
                    if(ImGui.Button("取消##statscancel2")) statsResetStep = 0;
                    break;
            }
            return changed;
        }

        // ---------------------------------------------------------------- consent

        private static readonly string[] ConsentModes = { "Dalamud 弹出提示", "居中窗口" };

        internal static bool Consent(Settings config) {
            var mode = (int)config.ConsentNotifications;
            ImGui.TextUnformatted("授权请求方式");
            ImGui.SetNextItemWidth(18 * ImGui.GetFontSize());
            var changed = ImGui.Combo("##permissionRequests", ref mode, ConsentModes, ConsentModes.Length);
            if(changed) config.ConsentNotifications = (Settings.ConsentDisplay)mode;
            if(config.ConsentNotifications == Settings.ConsentDisplay.DalamudToast)
                ImGui.TextDisabled("关闭弹出提示即视为拒绝。");
            ImGui.Separator();
            ImGui.TextUnformatted("无需询问直接允许");
            ImGui.TextDisabled("未单独设置权限的配对将使用以下默认值。");
            var denyX = ImGui.GetCursorPosX() + 2 * ImGui.GetFrameHeight() +
                ImGui.CalcTextSize("牵引绳").X + 4 * ImGui.GetStyle().ItemInnerSpacing.X;
            changed |= DefaultPermission("Hands", ref config.DefHandsOk, ref config.AutoDenyHands, denyX);
            changed |= DefaultPermission("Leash", ref config.DefLeashOk, ref config.AutoDenyLeash, denyX);
            changed |= DefaultPermission("Carry", ref config.DefCarryOk, ref config.AutoDenyCarry, denyX);
            changed |= DefaultPermission("Kiss", ref config.DefKissOk, ref config.AutoDenyKiss, denyX);
            changed |= DefaultPermission("Undress", ref config.DefUndressOk, ref config.AutoDenyUndress, denyX);
            changed |= DefaultPermission("DPS", ref config.DefDpsOk, ref config.AutoDenyDps, denyX);
            changed |= PermissionCheck("触碰##defconsent", PermissionIcon("Touch"), ref config.DefTouchOk);
            ConsentTip("Touch");
            return changed;
        }

        private static bool DefaultPermission(string name, ref bool allowed, ref bool deny, float denyX) {
            var changed = PermissionCheck(PermissionLabel(name) + "##defconsent", PermissionIcon(name), ref allowed);
            ConsentTip(name);
            if(allowed) return changed;
            ImGui.SameLine(denyX);
            changed |= ImGui.Checkbox("自动拒绝##autodeny" + name, ref deny);
            if(ImGui.IsItemHovered()) PluginTip.Text("不显示提示，自动拒绝请求。");
            return changed;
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
            ImGui.TextDisabled("没有人能抓或拉你的头发——手会落到头发下面的头上。");
            return changed;
        }

        // ---------------------------------------------------------------- DPS (the dynamic penetration system)

        // (the order they're listed in)
        private static readonly int[] DpsOrder = { 0, 2, 1 };
        private static readonly int[] DpsGoOrder = { 0, 2, 1, DpsTits, DpsLeftHand, DpsRightHand };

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
                    if(ImGui.IsItemHovered()) PluginTip.Text(role == 0 ? "你的插入目标的——/slappy top <部位>" : "目标的插入你的——/slappy bot <部位>");
                    foreach(var i in DpsGoOrder) {
                        ImGui.SameLine(i == DpsGoOrder[0] ? 50 * Scale : 0);
                        var goLabel = char.ToUpperInvariant(DpsNames[i][0]) + DpsNames[i][1..];
                        if(ImGui.Button($"{goLabel}##dpsgo{role}{i}", new Vector2(ImGui.CalcTextSize(goLabel).X + 16 * Scale, 0))) plugin.DpsCommand(i, role == 1);
                    }
                }
                if(ImGui.Button("停止##dpsstop", new Vector2(70 * Scale, 0))) plugin.DpsStopAll();
                if(ImGui.IsItemHovered()) PluginTip.Text("结束当前动作——你的，以及和你进行中的人。也可用 /slappy stop，或走开 5 米。");
                ImGui.SameLine();
                ImGui.TextDisabled("先选中一个配对玩家。会先征求对方同意——除非对方已为你勾选 DPS。");
                // (together without a DPS: just to come on each other)
                if(ImGui.Button("切换目标分组##cumgroup")) plugin.CumGroupToggle();
                if(ImGui.IsItemHovered()) PluginTip.Text("将目标加入或移出射精分组。组内无需开始 DPS 即可互相射精（/slappy group）。");
                if(plugin.cumGroup.Count > 0) {
                    ImGui.SameLine();
                    if(ImGui.Button("清空分组##cumgroup")) plugin.CumGroupClear();
                    ImGui.SameLine();
                    ImGui.TextDisabled($"已添加 {plugin.cumGroup.Count} 人");
                }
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
            if(dpsResetDone) { dpsResetDone = false; changed = true; }
            // (lit while they're in use: something in your pussy or butthole - or yours in someone's)
            var takingLow = TakingIn(0) || TakingIn(1);
            var givingLow = plugin.GivingIn(0) || plugin.GivingIn(1);
            var givingHand = plugin.GivingIn(DpsLeftHand) || plugin.GivingIn(DpsRightHand);
            var titsBusy = plugin.GivingIn(DpsTits);   // (yours between someone's breasts)   // (yours in a hand - someone's, or your own)
            // (what's going on with you now - which sounds are in use: their names lit)
            var handNow = givingHand || TakingIn(DpsLeftHand) || TakingIn(DpsRightHand);
            var titsNow = titsBusy || TakingIn(DpsTits);
            var mouthNow = TakingIn(2) || plugin.GivingIn(2) || plugin.LickingNow();
            var anyNow = takingLow || givingLow || handNow || titsNow || mouthNow;
            if(DpsSection(17, "音效###dpssounds", anyNow || plugin.ClimaxOn || plugin.SequenceOn, isNew: true)) {
                ImGui.Indent();
                changed |= DpsSoundsBody(config);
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
                changed |= plugin.ResetIcon("JigglePartStyle[0]", "JigglePartStyle[1]", "JigglePartStyle[2]");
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
                    changed |= plugin.ResetIcon($"JiggleOn[{j}]", $"JiggleStrength[{j}]", $"JigglePartStyle[{j}]");
                }
                changed |= ImGui.Checkbox("身体反应##react", ref config.ReactOn);
                ImGui.SameLine(110 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var reactPercent = config.ReactStrength * 100f;
                if(ImGui.SliderFloat("##reactstrength", ref reactPercent, 0f, 300f, "%.0f%%")) { config.ReactStrength = Math.Clamp(reactPercent / 100f, 0f, 3f); changed = true; }
                changed |= plugin.ResetIcon("ReactOn", "ReactStrength");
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
                changed |= plugin.ResetIcon("JiggleOn[3]", "JiggleStrength[3]");
                // (the belly: from how deep in it starts, to how deep it's all the way)
                var depthFrom = config.BellyDepthFrom * 100f;
                var depthTo = config.BellyDepthTo * 100f;
                ImGui.SetCursorPosX(110 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##bellyfrom", ref depthFrom, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthFrom = Math.Clamp(depthFrom / 100f, 0f, BellyDeepest); if(config.BellyDepthTo < config.BellyDepthFrom + 0.01f) config.BellyDepthTo = MathF.Min(config.BellyDepthFrom + 0.01f, BellyDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##bellyto", ref depthTo, 0f, BellyDeepest * 100f, "%.0f 厘米")) { config.BellyDepthTo = Math.Clamp(depthTo / 100f, 0f, BellyDeepest); if(config.BellyDepthFrom > config.BellyDepthTo - 0.01f) config.BellyDepthFrom = MathF.Max(config.BellyDepthTo - 0.01f, 0f); changed = true; }
                changed |= plugin.ResetIcon("BellyDepthFrom", "BellyDepthTo");
                ImGui.Unindent();
            }
            // (the mouth's own: lit while something's in yours - not while it's on a pussy)
            var mouthBusy = TakingIn(2) && !plugin.LickingNow();
            if(DpsSection(5, "口交###dpsblowjob", mouthBusy)) {
                ImGui.Indent();
                // (the head bobbing on it by itself: how fast, from how far in to how far)
                changed |= ImGui.Checkbox("头部起伏##oralbob", ref config.OralBob);
                if(ImGui.IsItemHovered()) PluginTip.Text("头部会自己在柱体上前后起伏。你这里设置的速度与深度，配对玩家会照此看到你的头部起伏。");
                if(!config.OralBob) ImGui.BeginDisabled();
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var bobSpeed = Math.Clamp(config.OralBobSpeed, 10f, 120f);
                if(ImGui.SliderFloat("##oralbobspeed", ref bobSpeed, 10f, 120f, "%.0f 次/分")) { config.OralBobSpeed = Math.Clamp(bobSpeed, 10f, 120f); changed = true; }
                changed |= plugin.ResetIcon("OralBob", "OralBobSpeed");
                var bobFrom = config.OralBobFrom * 100f;
                var bobTo = config.OralBobTo * 100f;
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##oralbobfrom", ref bobFrom, 2f, 95f, "%.0f%%")) { config.OralBobFrom = Math.Clamp(bobFrom / 100f, 0.02f, 0.93f); if(config.OralBobTo < config.OralBobFrom + 0.02f) config.OralBobTo = MathF.Min(config.OralBobFrom + 0.02f, 0.95f); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##oralbobto", ref bobTo, 2f, 95f, "%.0f%%")) { config.OralBobTo = Math.Clamp(bobTo / 100f, 0.04f, 0.95f); if(config.OralBobFrom > config.OralBobTo - 0.02f) config.OralBobFrom = MathF.Max(config.OralBobTo - 0.02f, 0.02f); changed = true; }
                changed |= plugin.ResetIcon("OralBobFrom", "OralBobTo");
                if(!config.OralBob) ImGui.EndDisabled();
                // (the mouth: the face goes with it)
                changed |= ImGui.Checkbox("张开嘴##mouthopens", ref config.MouthOpens);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                // (how wide: 100% as the shape was made - kept as the jaw's degrees, 18 to the 100%)
                var openPercent = Math.Clamp(config.MouthJaw / 18f, 0.25f, 2f) * 100f;
                if(ImGui.SliderFloat("##mouthjaw", ref openPercent, 25f, 200f, "%.0f%%")) { config.MouthJaw = Math.Clamp(openPercent / 100f, 0.25f, 2f) * 18f; changed = true; }
                changed |= plugin.ResetIcon("MouthOpens", "MouthJaw");
                changed |= ImGui.Checkbox("喉部隆起##throaton", ref config.ThroatOn);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var throatPercent = config.ThroatStrength * 100f;
                if(ImGui.SliderFloat("##throatstrength", ref throatPercent, 0f, 300f, "%.0f%%")) { config.ThroatStrength = Math.Clamp(throatPercent / 100f, 0f, 3f); changed = true; }
                changed |= plugin.ResetIcon("ThroatOn", "ThroatStrength");
                // (the throat: from how deep in it starts, to how deep it's all the way - its own, not the belly's)
                var throatFrom = config.ThroatDepthFrom * 100f;
                var throatTo = config.ThroatDepthTo * 100f;
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("##throatfrom", ref throatFrom, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthFrom = Math.Clamp(throatFrom / 100f, 0f, ThroatDeepest); if(config.ThroatDepthTo < config.ThroatDepthFrom + 0.01f) config.ThroatDepthTo = MathF.Min(config.ThroatDepthFrom + 0.01f, ThroatDeepest); changed = true; }
                ImGui.SameLine(0, 4 * Scale);
                ImGui.SetNextItemWidth(78 * Scale);
                if(ImGui.SliderFloat("深度##throatto", ref throatTo, 0f, ThroatDeepest * 100f, "%.0f 厘米")) { config.ThroatDepthTo = Math.Clamp(throatTo / 100f, 0f, ThroatDeepest); if(config.ThroatDepthFrom > config.ThroatDepthTo - 0.01f) config.ThroatDepthFrom = MathF.Max(config.ThroatDepthTo - 0.01f, 0f); changed = true; }
                changed |= plugin.ResetIcon("ThroatDepthFrom", "ThroatDepthTo");
                ImGui.Unindent();
            }
            // (your mouth on a pussy: the head licks by itself - lit while it's on one)
            // (between the breasts: lit while a shaft's between yours)
            if(DpsSection(16, "乳交###dpstitjob", TakingIn(DpsTits), isNew: true)) {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160 * Scale);
                var titsMove = Math.Clamp(config.TitsMove, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("胸部起伏##titsmove", ref titsMove, 0f, 200f, "%.0f%%")) { config.TitsMove = Math.Clamp(titsMove / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsMove = 0.5f; changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "调整胸部上下移动的幅度", ("恢复为 50%", "右键"));
                changed |= plugin.ResetIcon("TitsMove");
                changed |= ImGui.Checkbox("左右交替##titsmirror", ref config.TitsMirror);
                if(ImGui.IsItemHovered()) PluginTip.Text("一侧上升时，另一侧下降。");
                changed |= plugin.ResetIcon("TitsMirror");
                changed |= ImGui.Checkbox("下蹲贴近柱体##titscrouch", ref config.TitsCrouch);
                if(ImGui.IsItemHovered()) PluginTip.Text("开始时自动下蹲，让胸部贴近柱体。\n按住俯身下蹲键并滚动滚轮可继续调整。");
                changed |= plugin.ResetIcon("TitsCrouch");
                ImGui.SetNextItemWidth(160 * Scale);
                var titsBob = Math.Clamp(config.TitsBob, 0f, 3f) * 100f;
                if(ImGui.SliderFloat("身体起伏##titsbob", ref titsBob, 0f, 300f, "%.0f%%")) { config.TitsBob = Math.Clamp(titsBob / 100f, 0f, 3f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsBob = 0.25f; changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "调整身体随胸部起伏的幅度", ("恢复为 25%", "右键"));
                changed |= plugin.ResetIcon("TitsBob");
                ImGui.SetNextItemWidth(160 * Scale);
                var titsDepth = Math.Clamp(config.TitsDepth, -0.1f, 0.04f) * 100f;
                if(ImGui.SliderFloat("深度##titsdepth", ref titsDepth, -10f, 4f, "%.1f 厘米")) { config.TitsDepth = Math.Clamp(titsDepth / 100f, -0.1f, 0.04f); changed = true; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.TitsDepth = 0f; changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "调整柱体在乳沟中的深度：数值越大越贴近胸口", ("归零", "右键"));
                changed |= plugin.ResetIcon("TitsDepth");
                ImGui.Unindent();
            }
            if(DpsSection(15, "舔穴（阴部 / 后庭）###dpslicking", plugin.LickingNow(), isNew: true)) {
                ImGui.Indent();
                changed |= ImGui.Checkbox("舔舐##orallick", ref config.OralLick);
                if(ImGui.IsItemHovered()) PluginTip.Text("头部会自己在阴部上上下舔舐（未显示柱体时）。");
                if(!config.OralLick) ImGui.BeginDisabled();
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var lickSpeed = Math.Clamp(config.OralLickSpeed, 10f, 150f);
                if(ImGui.SliderFloat("##orallickspeed", ref lickSpeed, 10f, 150f, "%.0f 次/分")) { config.OralLickSpeed = Math.Clamp(lickSpeed, 10f, 150f); changed = true; }
                changed |= plugin.ResetIcon("OralLick", "OralLickSpeed");
                // (each lick this long: kept in m - the lips sweep half of it, the head nodding)
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var lickLength = Math.Clamp(config.OralLickLength, 0.01f, 0.1f) * 100f;
                if(ImGui.SliderFloat("长度##orallicklength", ref lickLength, 1f, 10f, "%.0f 厘米")) { config.OralLickLength = Math.Clamp(lickLength / 100f, 0.01f, 0.1f); changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Text("每次舔舐的长度。头部点动、身体轻微摇晃，嘴唇在阴蒂上下的移动距离约为该值的四分之一。");
                changed |= plugin.ResetIcon("OralLickLength");
                changed |= ImGui.Checkbox("伸出舌头##oraltongue", ref config.OralTongue);
                ImGui.SameLine(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var lickPercent = Math.Clamp(config.OralLickVolume, 0f, 2f) * 100f;
                if(ImGui.SliderFloat("舔舐声##orallickvolume", ref lickPercent, 0f, 200f, "%.0f%%")) { config.OralLickVolume = Math.Clamp(lickPercent / 100f, 0f, 2f); changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Text("舔舐声的音量：数值越高越响，越低越轻。");
                changed |= plugin.ResetIcon("OralTongue", "OralLickVolume");
                if(!config.OralLick) ImGui.EndDisabled();
                // (how close the mouth gets - each its own: a pussy, a rimjob; whether it licks by itself or not)
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var gapFront = Math.Clamp(config.OralLickGap, -20f, 20f);
                if(ImGui.SliderFloat("距离（阴部）##orallickgap", ref gapFront, -20f, 20f, "%.1f 厘米")) { config.OralLickGap = Math.Clamp(gapFront, -20f, 20f); changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "调整嘴与阴部之间的距离：数值越大越远，小于 0 贴得更近", ("归零", "右键"));
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralLickGap = 0f; changed = true; }
                changed |= plugin.ResetIcon("OralLickGap");
                ImGui.SetCursorPosX(130 * Scale);
                ImGui.SetNextItemWidth(160 * Scale);
                var gapBehind = Math.Clamp(config.OralRimGap, -20f, 20f);
                if(ImGui.SliderFloat("距离（后庭）##oralrimgap", ref gapBehind, -20f, 20f, "%.1f 厘米")) { config.OralRimGap = Math.Clamp(gapBehind, -20f, 20f); changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "舔后庭时调整嘴与后庭之间的距离：数值越大越远，小于 0 贴得更近", ("归零", "右键"));
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { config.OralRimGap = 0f; changed = true; }
                changed |= plugin.ResetIcon("OralRimGap");
                ImGui.Unindent();
            }
            // (the butthole, the pussy: they open round it - each lit while something's in it)
            changed |= HoleHeader(6, "后庭###dpsbutthole", 1, ref config.ButtholeOpens, ref config.ButtholeStrength, ref config.ButtholeGapes, config);
            changed |= HoleHeader(7, "阴部###dpspussy", 0, ref config.PussyOpens, ref config.PussyStrength, ref config.PussyGapes, null, config);
            if(DpsSection(8, "面部表情###dpsfaces", takingLow || givingLow || plugin.GivingIn(2) || givingHand || titsBusy, isNew: true)) {
                ImGui.Indent();
                changed |= plugin.DrawFaces();
                ImGui.Unindent();
            }
            if(DpsSection(10, "卡点位置（实验性）###dpsknot", takingLow)) {
                ImGui.Indent();
                changed |= plugin.DrawKnot();
                ImGui.Unindent();
            }
            if(DpsSection(14, "高潮###dpsclimax", plugin.ClimaxOn, isNew: true)) {
                ImGui.Indent();
                changed |= ImGui.Checkbox("启用高潮悬浮按钮##climaxui", ref config.ClimaxUi);
                if(ImGui.IsItemHovered()) PluginTip.Show("心形按钮", "高潮、设置、清理与排出。", ("调节 DPS 速度", "滚轮"));
                changed |= plugin.ResetIcon("ClimaxUi");
                ImGui.SameLine();
                changed |= ImGui.Checkbox("随游戏界面隐藏##heartuihide", ref plugin.mainConfig.HeartHideWithUi);
                if(ImGui.IsItemHovered()) PluginTip.Text("随游戏界面一起隐藏。关闭后，即使隐藏游戏 UI 也会继续显示。");
                changed |= plugin.ResetIconMine("HeartHideWithUi");
                if(!config.ClimaxUi) ImGui.BeginDisabled();
                ImGui.SetNextItemWidth(220 * Scale);
                var heartSize = (int)MathF.Round(config.HeartScale * 100f);
                if(ImGui.SliderInt("高潮按钮大小##climaxui", ref heartSize, 50, 200, "%d%%")) { config.HeartScale = Math.Clamp(heartSize / 100f, 0.5f, 2f); changed = true; }
                changed |= plugin.ResetIcon("HeartScale");
                ImGui.SetNextItemWidth(220 * Scale);
                var heartOpacity = (int)MathF.Round(config.HeartOpacity * 100f);
                if(ImGui.SliderInt("高潮按钮不透明度##climaxui", ref heartOpacity, 10, 100, "%d%%")) { config.HeartOpacity = Math.Clamp(heartOpacity / 100f, 0.1f, 1f); changed = true; }
                changed |= plugin.ResetIcon("HeartOpacity");
                if(!config.ClimaxUi) ImGui.EndDisabled();
                ImGui.Unindent();
            }
            if(DpsSection(18, "液体###dpsliquids", plugin.SquirtBusy || plugin.MilkBusy, isNew: true)) {
                ImGui.Indent();
                // (where the milk comes out - clicked on a nipple, the other mirrored)
                if(ImGui.Button(plugin.fluidPicking == 2 ? "正在选择…（Esc 取消）##liqnipple" : "选择乳头位置##liqnipple")) plugin.fluidPicking = plugin.fluidPicking == 2 ? 0 : 2;
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "另一侧胸部会同步使用对应位置。未选择时使用两侧乳尖。", ("选择一侧乳头", "左键"));
                if(config.MilkSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqnipple")) { config.MilkSpotSet = false; changed = true; } }
                ImGui.SetNextItemWidth(160 * Scale);
                var milkThick = Math.Clamp(config.MilkThickness, 0.3f, 6f) * 100f;
                if(ImGui.SliderFloat("乳汁粗细##milkthick", ref milkThick, 30f, 600f, "%.0f%%")) { config.MilkThickness = Math.Clamp(milkThick / 100f, 0.3f, 6f); changed = true; }
                changed |= plugin.ResetIcon("MilkThickness");
                changed |= ImGui.Checkbox("乳交时滴奶##milkdrips", ref config.MilkDrips);
                if(ImGui.IsItemHovered()) PluginTip.Text("胸部夹住柱体期间，乳头会滴出乳汁。");
                changed |= plugin.ResetIcon("MilkDrips");
                changed |= ImGui.Checkbox("插入时滴奶##milkdripsdps", ref config.MilkDripsDps);
                if(ImGui.IsItemHovered()) PluginTip.Text("任何使用你的口部、后庭、阴部或柱体的 DPS 持续半分钟后，乳头开始滴奶——直到结束。");
                changed |= plugin.ResetIcon("MilkDripsDps");
                changed |= ImGui.Checkbox("高潮时喷奶##lactateclimax", ref config.LactateOnClimax);
                if(ImGui.IsItemHovered()) PluginTip.Text("高潮时胸部会喷出乳汁——心形旁也会出现「喷奶」按钮（与「高潮 / 喷液」并列；单独触发高潮或喷液不会带出乳汁）。");
                changed |= plugin.ResetIcon("LactateOnClimax");
                // (where squirting and the drips come out - clicked on your pussy)
                if(ImGui.Button(plugin.fluidPicking == 1 ? "正在选择…（Esc 取消）##liqpussy" : "选择阴部液体位置##liqpussy")) plugin.fluidPicking = plugin.fluidPicking == 1 ? 0 : 1;
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "未选择时使用「配置穴」中的阴部位置。", ("在身上选择位置", "左键"));
                if(config.SquirtSpotSet) { ImGui.SameLine(); if(ImGui.Button("清除##liqpussy")) { config.SquirtSpotSet = false; changed = true; } }
                ImGui.SetNextItemWidth(160 * Scale);
                var pussyThick = Math.Clamp(config.SquirtThickness, 0.3f, 6f) * 100f;
                if(ImGui.SliderFloat("阴部液体粗细##squirtthick", ref pussyThick, 30f, 600f, "%.0f%%")) { config.SquirtThickness = Math.Clamp(pussyThick / 100f, 0.3f, 6f); changed = true; }
                changed |= plugin.ResetIcon("SquirtThickness");
                changed |= ImGui.Checkbox("阴部滴液##pussydrips", ref config.PussyDrips);
                if(ImGui.IsItemHovered()) PluginTip.Text("被手指抚弄半分钟后，阴部开始滴液——直到手指离开。");
                changed |= plugin.ResetIcon("PussyDrips");
                changed |= ImGui.Checkbox("高潮时喷液##squirtclimax", ref config.SquirtOnClimax);
                if(ImGui.IsItemHovered()) PluginTip.Text("拥有阴部时：高潮会让你喷液——呈水柱状，或在插入物周围喷溅。");
                changed |= plugin.ResetIcon("SquirtOnClimax");
                ImGui.TextDisabled(plugin.EditingAnActor ? "该演员的设置——仅在你屏幕上显示。" : "8 米内的配对玩家可以看到。");
                plugin.DrawFluidSpots();   // (the picked spots shown while this is open)
                ImGui.Unindent();
            }
            if(DpsSection(12, "射精###dpscum", plugin.DripTestBusy || plugin.ClimaxOn || takingLow || givingLow || givingHand || plugin.GivingIn(2) || titsBusy)) {   // (lit: your holes used, yours stroked or sucked - not while you stroke or suck someone)
                ImGui.Indent();
                changed |= CumSettings(config);
                ImGui.Unindent();
            }
            if(DpsSection(13, "柱体###dpspenis", plugin.ClimaxOn)) {
                ImGui.Indent();
                changed |= PenisSettings(config);
                ImGui.Unindent();
            }
            if(DpsSection(11, "布娃娃###dpsdangle", false)) {
                ImGui.Indent();
                changed |= ImGui.Checkbox("保持布娃娃##dpspermadangle", ref config.PermaDangle);
                if(ImGui.IsItemHovered()) PluginTip.Text("使用「全部停止」或 /slappy stop 时，保留当前的布娃娃效果。");
                changed |= plugin.ResetIcon("PermaDangle");
                changed |= plugin.DrawDangleParts(110f);
                ImGui.Unindent();
            }
            if(dpsResetDone) { dpsResetDone = false; changed = true; }
            return changed;
        }

        // (the DPS window's settings as a list on the left and the one picked on the right: just that one's settings drawn,
        // no bars - and each one's "in use" kept for the list)
        internal int dpsDetail = -1;
        internal static readonly string[] DpsSectionNames = { "手部", "", "音效", "晃动", "隆起", "口交", "后庭", "阴部", "面部表情", "叫声", "卡点位置", "布娃娃", "射精", "柱体", "高潮", "舔穴", "乳交", "音效", "液体" };
        internal readonly bool[] dpsSectionLit = new bool[20];
        internal bool dpsResetDone;   // (a dropdown's Reset clicked: saved like any change)
        internal static readonly Vector4 SoundLit = new(1f, 0.55f, 0.82f, 1f);

        /// <summary>A dropdown inside a section - its name lit while it's in use.</summary>
        private static bool LitTreeNode(string label, bool lit) {
            if(lit) ImGui.PushStyleColor(ImGuiCol.Text, SoundLit);
            var open = ImGui.TreeNode(label);
            if(lit) ImGui.PopStyleColor();
            return open;
        }

        /// <summary>One of the DPS settings' sections: its bar (lit while in use) - or, the window showing one at a time,
        /// whether it's the one picked.</summary>
        internal bool DpsSection(int index, string label, bool lit, Vector4? litColour = null, bool isNew = false) {
            if(index is >= 0 and < 20) dpsSectionLit[index] = lit;
            if(dpsDetail >= 0) return index == dpsDetail;
            var colour = litColour ?? new Vector4(0.75f, 0.25f, 0.55f, 0.85f);
            if(lit) {
                ImGui.PushStyleColor(ImGuiCol.Header, colour);
                ImGui.PushStyleColor(ImGuiCol.HeaderHovered, colour * new Vector4(1.12f, 1.12f, 1.12f, 1f));
            }
            var open = ImGui.CollapsingHeader(label, ImGuiTreeNodeFlags.AllowItemOverlap);   // (Reset over its bar: clicked, not the bar)
            if(lit) ImGui.PopStyleColor(2);
            var barMin = ImGui.GetItemRectMin();
            var barMax = ImGui.GetItemRectMax();
            // (new: a yellow "NEW!" at the bar's far right)
            if(isNew) {
                const string tag = "新!";
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                var size = ImGui.CalcTextSize(tag);
                ImGui.GetWindowDrawList().AddText(new Vector2(max.X - size.X - ImGui.GetStyle().FramePadding.X * 2, min.Y + (max.Y - min.Y - size.Y) / 2), 0xFF33DDFF, tag);
            }
            // (open: Reset at the bar's far right - everything in it back to as it comes)
            if(open && plugin.DpsSectionHasReset(index)) {
                var back = ImGui.GetCursorScreenPos();
                var same = plugin.DpsSectionIsDefault(index);
                const string word = "重置";
                var h = barMax.Y - barMin.Y - 4 * Scale;
                var w = ImGui.CalcTextSize(word).X + 20 * Scale;
                var right = barMax.X - (isNew ? ImGui.CalcTextSize("新!").X + ImGui.GetStyle().FramePadding.X * 3 : ImGui.GetStyle().FramePadding.X);
                ImGui.SetCursorScreenPos(new Vector2(right - w, barMin.Y + 2 * Scale));
                ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, h / 2);
                ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10 * Scale, 0));
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0f, 0f, 0f, 0.35f));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.85f, 0.3f, 0.6f, 0.9f));
                ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.95f, 0.4f, 0.7f, 1f));
                ImGui.BeginDisabled(same);
                if(ImGui.Button($"{word}##dpsreset{index}", new Vector2(w, h))) { plugin.DpsSectionReset(index); dpsResetDone = true; }
                ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(same ? "此分区全部为默认值" : "将此分区全部恢复默认值");
                ImGui.PopStyleColor(3);
                ImGui.PopStyleVar(2);
                ImGui.SetCursorScreenPos(back);
            }
            return open;
        }

        private Vector3? cumColourEdit;   // (the colour being picked - put on once it's let go of: each new colour is a new model)

        /// <summary>The Cum dropdown: its colour, glow, how solid, how thick - and the test, dripping out of a spot.</summary>
        private bool CumSettings(Settings config) {
            var changed = false;
            changed |= ImGui.Checkbox("显示精液##cumon", ref plugin.mainConfig.CumOn);
            if(ImGui.IsItemHovered()) PluginTip.Text("关闭后隐藏自己和其他人的所有精液效果，仅影响你的画面。");
            changed |= plugin.ResetIconMine("CumOn");
            ImGui.BeginDisabled(!plugin.mainConfig.CumOn);
            var colour = cumColourEdit ?? config.CumColor;
            ImGui.SetNextItemWidth(220 * Scale);
            if(ImGui.ColorEdit3("颜色##cum", ref colour, ImGuiColorEditFlags.NoInputs)) cumColourEdit = colour;
            if(cumColourEdit is { } picked && !ImGui.IsItemActive() && !ImGui.IsPopupOpen("##cumpicker", ImGuiPopupFlags.AnyPopupId)) {
                config.CumColor = picked;
                cumColourEdit = null;
                changed = true;
            }
            if(plugin.ResetIcon("CumColor")) { cumColourEdit = null; changed = true; }
            // (ropes only, or droplets with them)
            ImGui.SetNextItemWidth(220 * Scale);
            var style = config.CumDroplets ? 1 : 0;
            if(ImGui.Combo("样式##cum", ref style, CumStyleNames, CumStyleNames.Length)) { config.CumDroplets = style == 1; changed = true; }
            changed |= plugin.ResetIcon("CumDroplets");
            ImGui.SetNextItemWidth(220 * Scale);
            var shape = config.CumSplats ? 1 : 0;
            if(ImGui.Combo("形状##cum", ref shape, CumShapeNames, CumShapeNames.Length)) { config.CumSplats = shape == 1; changed = true; }
            changed |= plugin.ResetIcon("CumSplats");
            ImGui.SetNextItemWidth(220 * Scale);
            var thick = (int)MathF.Round(config.CumThickness * 100f);
            if(ImGui.SliderInt("粗细##cum", ref thick, 40, 200, "%d%%")) { config.CumThickness = Math.Clamp(thick / 100f, 0.4f, 2f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("液滴和滴落的大小。");
            changed |= plugin.ResetIcon("CumThickness");
            // (each rope's thickness: somewhere between the two - on top of the thickness)
            var thin = (int)MathF.Round(config.CumRopeThickMin * 100f);
            var fat = (int)MathF.Round(config.CumRopeThickMax * 100f);
            ImGui.SetNextItemWidth(100 * Scale);
            if(ImGui.SliderInt("##cumropethin", ref thin, 30, 100, "%d%%")) { config.CumRopeThickMin = Math.Clamp(thin / 100f, 0.3f, 1f); if(config.CumRopeThickMax < config.CumRopeThickMin) config.CumRopeThickMax = config.CumRopeThickMin; changed = true; }
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("至");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * Scale);
            if(ImGui.SliderInt("丝束粗细##cum", ref fat, 30, 100, "%d%%")) { config.CumRopeThickMax = Math.Clamp(fat / 100f, 0.3f, 1f); if(config.CumRopeThickMin > config.CumRopeThickMax) config.CumRopeThickMin = config.CumRopeThickMax; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("每道射束的粗细会在这两个值之间随机变化。");
            changed |= plugin.ResetIcon("CumRopeThickMin", "CumRopeThickMax");
            ImGui.SetNextItemWidth(220 * Scale);
            var amountPercent = (int)MathF.Round(config.CumAmount * 100f);
            if(ImGui.SliderInt("总量##cum", ref amountPercent, 25, 300, "%d%%")) { config.CumAmount = Math.Clamp(amountPercent / 100f, 0.25f, 3f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("射出的量。");
            changed |= plugin.ResetIcon("CumAmount");
            // (how far: each throb somewhere between the two)
            var near = (int)MathF.Round(config.CumDistanceMin * 100f);
            var far = (int)MathF.Round(config.CumDistanceMax * 100f);
            ImGui.SetNextItemWidth(100 * Scale);
            if(ImGui.SliderInt("##cumnear", ref near, 10, 150, "%d%%")) { config.CumDistanceMin = Math.Clamp(near / 100f, 0.1f, 1.5f); if(config.CumDistanceMax < config.CumDistanceMin) config.CumDistanceMax = config.CumDistanceMin; changed = true; }
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("至");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(100 * Scale);
            if(ImGui.SliderInt("射程##cum", ref far, 10, 150, "%d%%")) { config.CumDistanceMax = Math.Clamp(far / 100f, 0.1f, 1.5f); if(config.CumDistanceMin > config.CumDistanceMax) config.CumDistanceMin = config.CumDistanceMax; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("射出的距离远近。");
            changed |= plugin.ResetIcon("CumDistanceMin", "CumDistanceMax");
            ImGui.SetNextItemWidth(220 * Scale);
            var spreadPercent = (int)MathF.Round(config.CumSpread * 100f);
            if(ImGui.SliderInt("散布##cum", ref spreadPercent, 0, 100, "%d%%")) { config.CumSpread = Math.Clamp(spreadPercent / 100f, 0f, 1f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("射束的分散程度——每道朝向略有不同，轨迹更曲折。");
            changed |= plugin.ResetIcon("CumSpread");
            if(ImGui.Checkbox("入眼时闭眼反应##cum", ref config.CumEyeClose)) changed = true;
            if(ImGui.IsItemHovered()) PluginTip.Text("落在眼睛上或眼周时会自动闭上那只眼。");
            changed |= plugin.ResetIcon("CumEyeClose");
            ImGui.SameLine();
            ImGui.BeginDisabled(plugin.KeptCount == 0);
            if(ImGui.Button("清理##cum")) plugin.CleanUpCum();
            ImGui.EndDisabled();
            ImGui.EndDisabled();
            return changed;
        }

        private static readonly string[] CumStyleNames = { "仅丝束", "丝束 + 液滴" };
        private static readonly string[] CumShapeNames = { "平滑", "飞溅" };

        private static readonly string[] CageSquirtStyles = { "水柱", "喷溅" };

        /// <summary>The Penis dropdown - and at its bottom, the cages set up.</summary>
        private bool PenisSettings(Settings config) {
            var changed = PenisSettingsBody(config);
            if(!plugin.EditingAnActor && ImGui.TreeNode("贞操锁设置##cagesetup")) {
                if(SelfActor() is { } me && plugin.CageOf(me.Address) is { } cage)
                    ImGui.TextDisabled($"已穿戴贞操锁：{(cage.Item != 0 && plugin.wearableNames != null && plugin.wearableNames.TryGetValue(cage.Item, out var n) ? n : "已配置")}——射精与滴落从锁孔流出。");
                changed |= ImGui.Checkbox("锁内喷液##cagesquirt", ref config.CageSquirt);
                if(ImGui.IsItemHovered()) PluginTip.Text("穿戴贞操锁高潮时：从锁孔喷出透明液体而非精液。");
                changed |= plugin.ResetIcon("CageSquirt");
                if(config.CageSquirt) {
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(110 * Scale);
                    changed |= ImGui.Combo("##cagesquirtstyle", ref config.CageSquirtStyle, CageSquirtStyles, CageSquirtStyles.Length);
                }
                if(ImGui.Button("配置贞操锁##setupcages")) plugin.cageWindow.IsOpen = true;
                if(ImGui.IsItemHovered()) PluginTip.Text("选择作为贞操锁的装备，并设置每件的锁孔与滴落位置。");
                ImGui.TreePop();
            }
            return changed;
        }

        /// <summary>The Penis dropdown: whether you shoot taking it - and the tip's opening, where the shots come from.</summary>
        private bool PenisSettingsBody(Settings config) {
            var changed = false;
            // (the four toggles: two a row)
            var column = 190 * Scale;
            if(ImGui.Checkbox(plugin.EditingAnActor ? "该演员有柱体##ihavepenis" : "我有柱体##ihavepenis", ref config.IHavePenis)) {
                if(config.IHavePenis) config.IHavePussy = false;   // (the two: one or the other)
                changed = true;
            }
            if(ImGui.IsItemHovered()) PluginTip.Text("即使身上未检测到，也始终视为拥有柱体。\n关闭：照常从角色模型检测。");
            changed |= plugin.ResetIcon("IHavePenis");
            ImGui.SameLine(column);
            changed |= ImGui.Checkbox("动态软硬##penisrests", ref config.PenisRests);
            if(ImGui.IsItemHovered()) PluginTip.Text("无人触碰时逐渐变软，被触碰时重新变硬。");
            changed |= plugin.ResetIcon("PenisRests");
            changed |= ImGui.Checkbox("始终保持柔软##penispermasoft", ref config.PenisPermaSoft);
            if(ImGui.IsItemHovered()) PluginTip.Text("你的柱体始终保持柔软，即使被触碰或使用也不会变硬。");
            changed |= plugin.ResetIcon("PenisPermaSoft");
            ImGui.SameLine(column);
            changed |= ImGui.Checkbox("柱体物理##penisphysicson", ref config.PenisPhysicsOn);
            if(ImGui.IsItemHovered()) PluginTip.Text("移动时随身体晃动弹跳——硬时幅度小，软时幅度大。");
            changed |= plugin.ResetIcon("PenisPhysicsOn");
            // (which one you wear - read off your body, looked at again now: only its opening shown)
            // (an actor's settings shown: its body's, not yours)
            var theirs = plugin.EditingAnActor;
            var whose = theirs ? plugin.HoleActor : SelfActor()?.Address ?? 0;
            var mode = whose != 0 ? plugin.PenisModeOf(whose) : PenisNone;
            if(whose != 0) plugin.RequestSkin(whose);
            ImGui.TextUnformatted(theirs
                ? mode switch { PenisErect => "该演员佩戴的是硬态柱体模型。", PenisFlaccid => "该演员佩戴的是软态柱体模型。", _ => "未检测到柱体——该演员承受时不会触发射精。" }
                : mode switch { PenisErect => "当前佩戴的是硬态柱体模型。", PenisFlaccid => "当前佩戴的是软态柱体模型。", _ => "未检测到柱体——承受时不会触发射精。" });
            if(mode == PenisNone) return changed;   // (the ticks above still saved - "I have a penis" matters most just now)
            if(mode == PenisErect) {
                changed |= ImGui.Checkbox("高潮后变软，次数：##penissoftens", ref config.PenisSoftens);
                if(ImGui.IsItemHovered()) PluginTip.Text("如果仍在撸动，只会半软——10–20 秒后再次变硬。也可用 /slappy soft | hard | penis 0-100 手动设置。");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(90 * Scale);
                var cums = config.PenisSoftAfterCums;
                if(ImGui.InputInt("##penissoftcums", ref cums)) { config.PenisSoftAfterCums = Math.Clamp(cums, 1, 10); changed = true; }
                changed |= plugin.ResetIcon("PenisSoftens", "PenisSoftAfterCums");
                ImGui.SameLine();
                ImGui.TextUnformatted("次");
                if(config.PenisRests) {
                    ImGui.SetNextItemWidth(220 * Scale);
                    changed |= ImGui.SliderFloat("保持硬度时长##penisstays", ref config.PenisStaysHard, 0.5f, 30f, "%.1f 分钟");
                    if(ImGui.IsItemHovered()) PluginTip.Text("无人触碰超过这段时间后会开始变软。触碰、撸动或拍打会再次变硬。");
                    changed |= plugin.ResetIcon("PenisStaysHard");
                }
                if(ImGui.TreeNode("常驻软态柱体设置##penissoftset")) {
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("朝向腹部##penisup", ref config.PenisSwingUp, 0f, 180f, "%.0f\u00b0");
                if(ImGui.IsItemHovered()) PluginTip.Text("站立或躺下时，相对硬态朝向能向上身方向偏转的最大角度。");
                changed |= plugin.ResetIcon("PenisSwingUp");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("朝向双腿##penisdown", ref config.PenisSwingDown, 0f, 180f, "%.0f\u00b0");
                if(ImGui.IsItemHovered()) PluginTip.Text("相对硬态朝向能向双腿方向下垂的最大角度。");
                changed |= plugin.ResetIcon("PenisSwingDown");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("左 / 右##penisside", ref config.PenisSwingSides, 0f, 180f, "%.0f\u00b0");
                if(ImGui.IsItemHovered()) PluginTip.Text("相对硬态朝向能向左或向右摆动的最大角度。");
                changed |= plugin.ResetIcon("PenisSwingSides");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("向外 / 向内偏移##penissoftout", ref config.PenisSoftOut, -5f, 5f, "%.2f 厘米");
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "软态时，正值向身体外侧偏移，负值向内偏移。", ("输入数值", "Ctrl + 左键"));
                changed |= plugin.ResetIcon("PenisSoftOut");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("向上 / 向下偏移##penissoftup", ref config.PenisSoftUp, -5f, 5f, "%.2f 厘米");
                if(ImGui.IsItemHovered()) PluginTip.Show(null, "软态时，正值向上偏移，负值向下偏移。", ("输入数值", "Ctrl + 左键"));
                changed |= plugin.ResetIcon("PenisSoftUp");
                ImGui.TreePop();
                }
            }
            if(ImGui.TreeNode("睾丸##ballsset")) {
            changed |= ImGui.Checkbox("睾丸物理##ballphysics", ref config.BallPhysics);
            if(ImGui.IsItemHovered()) PluginTip.Text("移动时随身体晃动，躺下或弯腰时随重力下垂。");
            changed |= plugin.ResetIcon("BallPhysics");
            if(config.BallPhysics) {
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂程度##balldroop", ref config.BallDroop, 0f, 100f, "%.0f%%");
                if(ImGui.IsItemHovered()) PluginTip.Text("躺下或弯腰时朝地面下垂的幅度。");
                changed |= plugin.ResetIcon("BallDroop");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下垂上限##balldroopmost", ref config.BallDroopMost, 0f, 120f, "%.0f\u00b0");
                if(ImGui.IsItemHovered()) PluginTip.Text("相对正常悬挂位置最多能偏转的角度。");
                changed |= plugin.ResetIcon("BallDroopMost");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("软态时更低##balllower", ref config.BallLower, 0f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("BallLower");
            }
            changed |= ImGui.Checkbox("高潮后收紧##ballsshrink", ref config.BallsShrink);
            if(ImGui.IsItemHovered()) PluginTip.Text("3 分钟后恢复正常。");
            changed |= plugin.ResetIcon("BallsShrink");
            ImGui.TreePop();
            }
            if(!ImGui.TreeNode(mode == PenisFlaccid ? "顶端开口（软态）###penistip" : "顶端开口（硬态）###penistip")) return changed;
            plugin.penisSettingsSeenAt = Environment.TickCount64;   // (its marker: only while this is open)
            // (the very end: clicked on your model - where drips come out)
            var tipSet = mode == PenisFlaccid ? config.PenisTipSetF : config.PenisTipSet;
            // (an actor's settings shown: picked on the actor, into its own)
            if(ImGui.Button(plugin.penisTipPicking ? (theirs ? "请在演员身上点击顶端...##picktip" : "请在自己身上点击顶端...##picktip") : tipSet ? "重新拾取顶端##picktip" : "拾取顶端##picktip")) {
                plugin.penisTipPicking = !plugin.penisTipPicking;
                plugin.penisTipFor = theirs ? plugin.HoleActor : 0;
            }
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "点击柱体最前端以设置滴落起点（蓝点）。", (theirs ? "在演员身上选择" : "在角色身上选择", "左键"));
            ImGui.SameLine();
            if(mode == PenisFlaccid) { if(tipSet && ImGui.Button("清除##cleartip")) { config.PenisTipSetF = false; changed = true; } }
            else if(ImGui.Button("默认##cleartip")) { config.PenisTip = Settings.DefaultPenisTip; config.PenisTipSet = true; changed = true; }
            ImGui.TextDisabled("高潮后滴落偏移（相对顶端蓝点）：");
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("沿轴向##driptip", ref config.DripTipAlong, -5f, 5f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipAlong");
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下 / 上##driptip", ref config.DripTipUp, -3f, 3f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipUp");
            ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("左 / 右##driptip", ref config.DripTipSide, -3f, 3f, "%.1f 厘米");
            changed |= plugin.ResetIcon("DripTipSide");
            if(ImGui.Button("重置##driptip")) { config.DripTipAlong = 1.5f; config.DripTipUp = -0.8f; config.DripTipSide = -0.2f; changed = true; }
            ImGui.Separator();
            ImGui.TextDisabled("射精起点位置（粉点）：");
            changed |= ImGui.Checkbox("显示标记##cumtip", ref config.CumShowTip);
            if(ImGui.IsItemHovered()) PluginTip.Text("在射精起点显示粉色圆点及方向线。仅在展开此项时显示。");
            changed |= plugin.ResetIcon("CumShowTip");
            if(mode == PenisFlaccid) {
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("沿轴向##cumtipf", ref config.CumTipAlongF, -5f, 5f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipAlongF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下 / 上##cumtipf", ref config.CumTipUpF, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipUpF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("左 / 右##cumtipf", ref config.CumTipSideF, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipSideF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtipf", ref config.CumTipPitchF, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipPitchF");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtipf", ref config.CumTipYawF, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipYawF");
                if(ImGui.Button("重置##cumtipf")) { config.CumTipAlongF = config.CumTipUpF = config.CumTipSideF = config.CumTipPitchF = config.CumTipYawF = 0; changed = true; }
            } else {
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("沿轴向##cumtip", ref config.CumTipAlong, -5f, 5f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipAlong");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("下 / 上##cumtip", ref config.CumTipUp, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipUp");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("左 / 右##cumtip", ref config.CumTipSide, -3f, 3f, "%.1f 厘米");
                changed |= plugin.ResetIcon("CumTipSide");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("俯仰角（下 / 上）##cumtip", ref config.CumTipPitch, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipPitch");
                ImGui.SetNextItemWidth(220 * Scale); changed |= ImGui.SliderFloat("偏航角（左 / 右）##cumtip", ref config.CumTipYaw, -180f, 180f, "%.0f\u00b0");
                changed |= plugin.ResetIcon("CumTipYaw");
                if(ImGui.Button("重置##cumtip")) { config.CumTipAlong = config.CumTipSide = config.CumTipPitch = config.CumTipYaw = 0; config.CumTipUp = 0.5f; changed = true; }
            }
            ImGui.TreePop();
            return changed;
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
        private bool HoleHeader(int section, string label, int which, ref bool opens, ref float strength, ref bool gapes, Settings? belly, Settings? pussyOf = null) {
            var changed = false;
            if(!DpsSection(section, label, TakingIn(which))) return false;
            ImGui.Indent();
            // (the pussy's: counted as having one whatever's found on the body - and so no penis: "I have a penis" off)
            if(pussyOf != null) {
                if(ImGui.Checkbox(plugin.EditingAnActor ? "该演员有阴部##ihavepussy" : "我有阴部##ihavepussy", ref pussyOf.IHavePussy)) {
                    if(pussyOf.IHavePussy) pussyOf.IHavePenis = false;
                    changed = true;
                }
                if(ImGui.IsItemHovered()) PluginTip.Text("即使身上未检测到，也始终视为拥有阴部（且无柱体）。\n关闭：照常从角色模型检测。");
                changed |= plugin.ResetIcon("IHavePussy");
            }
            changed |= ImGui.Checkbox($"张开##holeopens{which}", ref opens);
            ImGui.SameLine(130 * Scale);
            ImGui.SetNextItemWidth(160 * Scale);
            var percent = Math.Clamp(strength, 0f, 2f) * 100f;
            if(ImGui.SliderFloat($"##holestrength{which}", ref percent, 0f, 200f, "%.0f%%")) { strength = Math.Clamp(percent / 100f, 0f, 2f); changed = true; }
            changed |= plugin.ResetIcon(which == 1 ? new[] { "ButtholeOpens", "ButtholeStrength" } : new[] { "PussyOpens", "PussyStrength" });
            changed |= ImGui.Checkbox($"自动适配粗细##holesfit{which}", ref plugin.mainConfig.HolesFit);
            if(ImGui.IsItemHovered()) PluginTip.Text("根据插入物的实际粗细调整张开程度。");
            changed |= plugin.ResetIconMine("HolesFit");
            changed |= ImGui.Checkbox($"之后保持张开##holegapes{which}", ref gapes);
            if(ImGui.IsItemHovered()) PluginTip.Text("内射高潮后，或持续使用 2 分钟以上生效。");
            changed |= plugin.ResetIcon(which == 1 ? "ButtholeGapes" : "PussyGapes");
            if(belly != null) {
                changed |= ImGui.Checkbox("腹部鼓起##bellyfills", ref belly.BellyFills);
                if(ImGui.IsItemHovered()) PluginTip.Text("每次内射高潮后腹部隆起。点击“排出”可清空。");
                changed |= plugin.ResetIcon("BellyFills");
            }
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
                { plugin.dpsPicking = picking ? -1 : i; plugin.dpsPickActor = plugin.HoleActor; plugin.dpsPickSettings = config; }
                if(ImGui.IsItemHovered()) PluginTip.Show(null, $"设置{DpsNames[i]}的起始位置。", (Client.IsGPosing || plugin.EditingAnActor ? "在演员身上选择" : "在角色身上选择", "左键"));
                ImGui.SameLine();
                if(ImGui.Button($"重置##dpsclear{i}")) { config.DpsHoles![i] = DpsDefault(i); hole = config.DpsHoles[i]; changed = true; }
                if(ImGui.IsItemHovered()) PluginTip.Text("恢复默认设置。");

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
            if(!Client.IsGPosing) { ImGui.TextDisabled("在集体动作中，谁攻谁受在这里指定。"); return; }
            var actors = plugin.DpsPoseActors();
            // (a DPS brought in with someone who has no actor here is listed all the same)
            if(actors.Count < 2 && plugin.dpsPose.Count == 0) { ImGui.TextDisabled("集体动作中需要两个角色。"); return; }
            string NameOfActor(nint a) { foreach(var (address, name) in actors) if(address == a) return name; return "..."; }
            // (as the rest of the DPS window: rounded, the tiles' colours)
            SettingsWindow.DpsComboStyle(true);
            try { DpsPoseBody(actors, NameOfActor); } finally { SettingsWindow.DpsComboStyle(false); }
        }

        private void DpsPoseBody(List<(nint Address, string Name)> actors, Func<nint, string> NameOfActor) {
            // (the room to the right of it: the climax heart, brought up and put away)
            {
                var back = ImGui.GetCursorPos();
                var side = ImGui.GetFrameHeight() * 2 + ImGui.GetStyle().ItemSpacing.Y;
                var rightEdge = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X;
                if(rightEdge - side > back.X + 330 * Scale) {
                    ImGui.SetCursorPos(new Vector2(rightEdge - side, back.Y));
                    var up = plugin.heartForced;
                    ImGui.PushStyleColor(ImGuiCol.Button, up ? new Vector4(0.86f, 0.36f, 0.63f, 1f) : new Vector4(0.86f, 0.36f, 0.63f, 0.35f));
                    ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.95f, 0.45f, 0.72f, 1f));
                    ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, side / 2);   // (round)
                    ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Vector2.Zero);
                    SharpFonts.PushIcon();
                    var pressed = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Heart)}##dpsposeheart", new Vector2(side));
                    ImGui.PopFont();
                    ImGui.PopStyleVar(2);
                    ImGui.PopStyleColor(2);
                    if(pressed) plugin.HeartToggle();
                    if(ImGui.IsItemHovered()) PluginTip.Text(up ? "收起高潮心形按钮" : "显示高潮心形按钮");
                    ImGui.SetCursorPos(back);
                }
            }
            void Pick(string label, ref nint picked) {
                // (the eye: that one targeted in GPose - to see who's who)
                var known = picked != 0 && NameOfActor(picked) != "...";
                if(!known) ImGui.BeginDisabled();
                SharpFonts.PushIcon();
                var look = ImGui.Button($"{Dalamud.Interface.FontAwesomeExtensions.ToIconString(Dalamud.Interface.FontAwesomeIcon.Eye)}##eye{label}");
                ImGui.PopFont();
                if(!known) ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("在集体动作中选中对方。");
                if(look && known) plugin.DpsPoseTarget(picked);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(190 * Scale);
                if(!ImGui.BeginCombo(label, NameOfActor(picked))) return;
                foreach(var (address, name) in actors) if(ImGui.Selectable($"{name}##{address}", address == picked)) picked = address;
                ImGui.EndCombo();
            }
            Pick("攻方##dpspose", ref poseGiver);
            // (Stop all: to the right of who gives and receives)
            ImGui.SameLine();
            // (what's posed here - not what you have going with a pair out of GPose: that's kept, and goes on after)
            if(SettingsWindow.DpsPill("dpsposestop", "全部停止", new Vector2(ImGui.CalcTextSize("全部停止").X + 20 * Scale, ImGui.GetFrameHeight()), SettingsWindow.Stop)) { plugin.dpsPose.Clear(); plugin.dpsPropOn = false; }
            if(ImGui.IsItemHovered()) PluginTip.Text("结束此处所有进行中的动作。");
            Pick("受方##dpspose", ref poseReceiver);
            // (what the giver does with the receiver: a DPS - or one of the other things two of them do)
            poseAction = Math.Clamp(poseAction, 0, PoseActions.Length - 1);
            ImGui.SetNextItemWidth(190 * Scale);
            if(ImGui.BeginCombo("动作##dpspose", PoseActions[poseAction].Label)) {
                ImGui.TextDisabled("DPS");
                for(var i = 0; i < PoseActions.Length; i++) {
                    if(i > 0 && PoseActions[i].Type is >= 2 and <= 5 && PoseActions[i - 1].Type is < 2 or 6) { ImGui.Separator(); ImGui.TextDisabled("其他"); }
                    if(ImGui.Selectable($"{PoseActions[i].Label}##poseaction{i}", i == poseAction)) poseAction = i;
                }
                ImGui.EndCombo();
            }
            var action = PoseActions[poseAction];
            var ok = poseGiver != 0 && poseReceiver != 0 && (poseGiver != poseReceiver || action.Type == 1) && NameOfActor(poseGiver) != "..." && NameOfActor(poseReceiver) != "...";
            if(!ok) ImGui.BeginDisabled();
            if(ImGui.Button("添加##dpspose", new Vector2(90 * Scale, 0))) {
                switch(action.Type) {
                    case 0: plugin.DpsPoseAdd(poseGiver, poseReceiver, action.Hole); break;                      // (the giver's, into the receiver's spot)
                    case 1: plugin.DpsPoseAddHand(poseGiver, poseReceiver, action.Hole, action.Kind); break;      // (the giver's hand, on the receiver)
                    case 2: plugin.SceneCarryAdd(poseGiver, poseReceiver); break;
                    case 3: plugin.GposeHandHold(poseGiver, poseReceiver); break;
                    case 4: plugin.GposeLeashAdd(poseGiver, poseReceiver, false); break;
                    case 5: plugin.GposeLeashAdd(poseGiver, poseReceiver, true); break;
                    case 6: plugin.DpsPoseAddRim(poseGiver, poseReceiver); break;                                 // (the giver's mouth, on the receiver's anus)
                }
            }
            if(!ok) ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("DPS：攻方插入受方的部位——手部：攻方的手放在受方身上。\n其他：攻方抱起受方、牵手、拴上牵引绳或变成气球。\n每个正在进行的动作都会显示在窗口顶部的行中，可在那里结束；抱起和牵手还可选择方式。");
            ImGui.SameLine();
            if(ImGui.Button("全部清除##dpspose")) plugin.dpsPose.Clear();
            // (added with it on: the giver's put there - turned as the receiver faces, its shaft's bone on the spot's)
            // (the switch, as out of GPose)
            ImGui.SameLine();
            {
                var auto = plugin.mainConfig.AutoAlign;
                var at = ImGui.GetCursorScreenPos();
                var wide = ImGui.CalcTextSize("自动对齐").X + 8 * Scale + 36 * Scale;
                if(SettingsWindow.DpsSwitch("dpsposeautoalign", "自动对齐", ref auto, new Vector2(at.X + 6 * Scale + wide, at.Y + (ImGui.GetFrameHeight() - 18 * Scale) / 2))) { plugin.mainConfig.AutoAlign = auto; plugin.Save(); }
            }
            if(ImGui.IsItemHovered()) PluginTip.Text("添加阴部或后庭动作时：攻方会被移动并转向对准该部位。\n对齐微调可从该位置继续微调。");
            // (every DPS posed here at this speed - under Add, over the list)
            plugin.settingsWindow.DpsSpeedSlider(ImGui.GetContentRegionAvail().X, "此处所有 DPS 的动作速度");
            // (each one going: in the rows at the top of the window - ended there)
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
            if(ImGui.IsItemHovered()) PluginTip.Text("手：举在你面前，由你自己的手撸动——速度和幅度在「左手 / 右手」设置里。仅在你的屏幕上。");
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
            // (its own dropdown in this one - shut till opened; one id whichever spot, so it stays as it was left)
            var offsetLabel = $"玩具偏移（{(propEditSpot switch { 0 => "阴部", 1 => "后庭", 2 => "口部", _ => "手部" })}）###dpspropoffsetnode";
            if(!ImGui.TreeNodeEx(offsetLabel, ImGuiTreeNodeFlags.SpanAvailWidth)) return changed;
            if(plugin.dpsPropHole < 0) ImGui.TextDisabled("（玩具当前所在的部位）");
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
            ImGui.TreePop();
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
            if(hovered) PluginTip.Text("牵着配对玩家走时，你会比对方慢半拍起步、转向和停下\n（延迟量见下方设置，每次略有不同）——走同样的路线，站在同样的位置。\n只影响你自己角色的跟随方式，对方不必开启。");
            ImGui.BeginDisabled(!config.DelayedFollowing);
            ImGui.SetNextItemWidth(220 * Scale);
            var late = Math.Clamp(config.DelayedFollowSeconds, 0.05f, 1f);
            if(ImGui.SliderFloat("延迟量##walk", ref late, 0.05f, 1f, "%.2f 秒")) { config.DelayedFollowSeconds = Math.Clamp(late, 0.05f, 1f); changed = true; }
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Show(null, "大致落后对方多少——实际会在此基础上随机浮动一点。", ("输入数值", "Ctrl + 左键"));
            ImGui.EndDisabled();
            ImGui.TextDisabled("试用范围：仅牵手，不含牵引绳。");
            return changed;
        }

        /// <summary>The DPS's sounds - each on or off, loud, heard how far; impacts, moans, mouth sounds as dropdowns; room
        /// echo. (The DPS settings' Sounds, and the Sound tab's DPS part.)</summary>
        internal bool DpsSoundsBody(Settings config) {
            var changed = false;
            var takingLow = TakingIn(0) || TakingIn(1);
            var givingLow = plugin.GivingIn(0) || plugin.GivingIn(1);
            var givingHand = plugin.GivingIn(DpsLeftHand) || plugin.GivingIn(DpsRightHand);
            var titsBusy = plugin.GivingIn(DpsTits);
            var handNow = givingHand || TakingIn(DpsLeftHand) || TakingIn(DpsRightHand);
            var titsNow = titsBusy || TakingIn(DpsTits);
            var mouthNow = TakingIn(2) || plugin.GivingIn(2) || plugin.LickingNow();
            var anyNow = takingLow || givingLow || handNow || titsNow || mouthNow;
            changed |= plugin.DpsSoundSettings(config, Scale, handNow, titsNow, takingLow || givingLow, plugin.ClimaxOn || plugin.SequenceOn, plugin.SequenceOn || plugin.SoloSeqOn, plugin.FingeringAnyNow());
            // (the impacts, moans and mouth sounds: each its own dropdown in here)
            if(LitTreeNode("撞击音效##sndimpacts", takingLow || givingLow)) {
            const string offReceiver = "撞击声来自被插入的一方——用对方设定的音量。\n口部没有声音。";
            changed |= ImGui.Checkbox("##plapon", ref config.PlapOn);
            if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
            ImGui.SameLine();
            if(!config.PlapOn) ImGui.BeginDisabled();
            ImGui.SetNextItemWidth(160 * Scale);
            var plap = Math.Clamp(config.PlapSound, 0, PlapNames.Length - 1);
            if(ImGui.Combo("撞击声##plap", ref plap, PlapNames, PlapNames.Length)) { config.PlapSound = plap; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
            changed |= plugin.ResetIcon("PlapOn", "PlapSound");
            // (how loud: 100% is already twice the clips as they come - they're quiet - and it goes to twice that)
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110 * Scale);
            var boost = Math.Clamp(config.PlapBoost, 0f, 2f) * 100f;
            if(ImGui.SliderFloat("##plapboost", ref boost, 0f, 200f, "%.0f%%")) { config.PlapBoost = Math.Clamp(boost / 100f, 0f, 2f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(offReceiver);
            changed |= plugin.ResetIcon("PlapBoost");
            if(!config.PlapOn) ImGui.EndDisabled();
                changed |= plugin.SoundFarSlider("可听距离##plapfar", ref plugin.mainConfig.PlapFar, 16f, Scale, reset: "PlapFar");
                ImGui.TreePop();
            }
            if(LitTreeNode("叫声（语音音量）##sndmoans", anyNow)) {
                changed |= plugin.DrawMoans();
                changed |= plugin.SoundFarSlider("可听距离##moanfar", ref plugin.mainConfig.MoanFar, 13f, Scale, reset: "MoanFar");
                ImGui.TreePop();
            }
            if(LitTreeNode("口交吮吸与干呕##sndmouth", mouthNow)) {
            // (its sounds: sucking, and gagging past where the throat starts - each on or off, which, how loud)
            changed |= ImGui.Checkbox("吮吸声##bjsucks", ref config.BjSucks);
            ImGui.SameLine(130 * Scale);
            ImGui.SetNextItemWidth(160 * Scale);
            var suckPick = Math.Clamp(config.BjSuckSound, 0, BjSuckNames.Length - 1);
            if(ImGui.Combo("##bjsuckpick", ref suckPick, BjSuckNames, BjSuckNames.Length)) { config.BjSuckSound = suckPick; changed = true; }
            changed |= plugin.ResetIcon("BjSucks", "BjSuckSound");
            ImGui.SameLine(0, 4 * Scale);
            ImGui.SetNextItemWidth(90 * Scale);
            var suckPercent = Math.Clamp(config.BjVolume, 0f, 2f) * 100f;
            if(ImGui.SliderFloat("##bjvolume", ref suckPercent, 0f, 200f, "%.0f%%")) { config.BjVolume = Math.Clamp(suckPercent / 100f, 0f, 2f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("音量大小：数值越高越响，越低越轻。");
            changed |= plugin.ResetIcon("BjVolume");
            changed |= ImGui.Checkbox("干呕声##bjgags", ref config.BjGags);
            ImGui.SameLine(130 * Scale);
            ImGui.SetNextItemWidth(160 * Scale);
            var gagPick = Math.Clamp(config.BjGagSound, 0, BjGagNames.Length - 1);
            if(ImGui.Combo("##bjgagpick", ref gagPick, BjGagNames, BjGagNames.Length)) { config.BjGagSound = gagPick; changed = true; }
            changed |= plugin.ResetIcon("BjGags", "BjGagSound");
            ImGui.SameLine(0, 4 * Scale);
            ImGui.SetNextItemWidth(90 * Scale);
            var gagPercent = Math.Clamp(config.BjGagVolume, 0f, 2f) * 100f;
            if(ImGui.SliderFloat("##bjgagvolume", ref gagPercent, 0f, 200f, "%.0f%%")) { config.BjGagVolume = Math.Clamp(gagPercent / 100f, 0f, 2f); changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("音量大小：数值越高越响，越低越轻。");
                changed |= plugin.ResetIcon("BjGagVolume");
                changed |= plugin.SoundFarSlider("可听距离（含舔穴）##mouthfar", ref plugin.mainConfig.MouthFar, 10f, Scale, reset: "MouthFar");
                ImGui.TreePop();
            }
            changed |= ImGui.Checkbox("房间混响##roomecho", ref config.RoomEcho);
            if(ImGui.IsItemHovered()) PluginTip.Text("你（作为被插入方）的撞击声会带上空间感——轻微回声，距离越远越闷。\n其他人听到的也是这样。");
            changed |= plugin.ResetIcon("RoomEcho");
            return changed;
        }

        internal static bool Sound(Settings config) {
            var changed = false;
            ImGui.Spacing();
            changed |= ImGui.Checkbox("牵引绳 / 链子音效##snd", ref config.SoundLeash);
            changed |= ImGui.Checkbox("拍打音效##snd", ref config.SoundSlaps);
            changed |= ImGui.Checkbox("亲吻音效##snd", ref config.SoundKiss);
            changed |= ImGui.Checkbox("DPS（18+）音效##snd", ref config.SoundDps);
            if(ImGui.IsItemHovered()) PluginTip.Text("叫声、撞击、吮吸与干呕。");
            ImGui.Indent();
            ImGui.BeginDisabled(!config.SoundDps);
            changed |= ImGui.Checkbox("其他人的 DPS 音效##snd", ref config.SoundDpsOthers);
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("附近其他与你无关的配对玩家之间的 DPS 音效。\n关闭：只听见你所在场景的声音——你自己、与你正在 DPS 的人，以及和他们正在 DPS 的人。");
            ImGui.EndDisabled();
            ImGui.Unindent();
            ImGui.Spacing();
            ImGui.SetNextItemWidth(220 * Scale);
            var percent = (int)MathF.Round(config.SoundVolume * 100);
            if(ImGui.SliderInt("音量##snd", ref percent, 0, 200, "%d%%")) { config.SoundVolume = percent / 100f; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("在游戏自带音效音量的基础上叠加。");
            ImGui.SetNextItemWidth(220 * Scale);
            var meters = (int)MathF.Round(config.SoundDistance);
            if(ImGui.SliderInt("距离（离镜头）##snd", ref meters, 5, 35, "%d 米")) { config.SoundDistance = meters; changed = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text("距离摄像机多远以内还能听到声音——声音会随距离减弱，超出该距离则完全静音。");
            ImGui.TextDisabled("切出窗口时：随游戏自身静音设置一并静音（系统设置 → 声音设置）。");
            return changed;
        }

        // ---------------------------------------------------------------- Undress

        private bool underwearShown;   // (which layer the tab shows: naked or underwear)

        private bool Undress(Settings config) {
            var changed = false;
            plugin.LoadWearables();
            ImGui.Spacing();
            changed |= ImGui.Checkbox("允许局部脱衣", ref config.PartialUndress);
            if(ImGui.IsItemHovered()) PluginTip.Text("当你的 Mod 提供了对应部件选项时，只脱下手所在位置的局部衣物。");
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
                // the two dyes (facewear has none)
                if(slot == UndressFacewear) ImGui.Dummy(new Vector2(square * 2 + style.ItemInnerSpacing.X, square));
                else {
                    if(DyeSquare($"##dye1{slot}", piece?.Dye1 ?? 0, false, square, out var dye1)) { PieceFor(wearAs, slot).Dye1 = dye1; changed = true; }
                    ImGui.SameLine(0, style.ItemInnerSpacing.X);
                    if(DyeSquare($"##dye2{slot}", piece?.Dye2 ?? 0, false, square, out var dye2)) { PieceFor(wearAs, slot).Dye2 = dye2; changed = true; }
                }
                // the item
                ImGui.SameLine(0, style.ItemInnerSpacing.X);
                ImGui.SetNextItemWidth(itemWidth);
                if(ItemCombo(slot, piece?.Item ?? 0, out var item)) {
                    // (nothing: its dyes kept - a "nothing" can still have dyeable bits)
                    if(item == 0 && (piece == null || piece.Dye1 == 0 && piece.Dye2 == 0)) wearAs.Remove(slot);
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
                    if(ImGui.IsItemHovered()) PluginTip.Text("哪个部位脱衣时会连带改变这一格。");
                }
            }
            if(underwearShown && !config.UnderwearOn) ImGui.EndDisabled();
            ImGui.Spacing();
            if(ImGui.Button("重新穿好")) plugin.RedressCommand();
            if(ImGui.IsItemHovered()) PluginTip.Text("等同于 /slappy redress：把第一件衣服脱下之前穿的东西重新穿上。");
            ImGui.SameLine();
            if(ImGui.Button("为目标穿好")) plugin.RedressTargetCommand();
            if(ImGui.IsItemHovered()) PluginTip.Text("等同于 /slappy dress target：请求你的目标（配对玩家）把脱掉之前的穿着全部穿回。\n由对方的游戏执行——会先征求同意，除非对方已为你勾选“脱衣”。");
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
                if(ImGui.IsItemHovered()) PluginTip.Text(shown);
                if(current != 0 && ImGui.IsItemClicked(ImGuiMouseButton.Right)) { picked = 0; done = true; }
            }
            if(PluginTip.BeginPopup(id + "pick")) {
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
                PluginTip.EndPopup();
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
