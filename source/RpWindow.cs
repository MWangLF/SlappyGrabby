using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using SlappyProps;

namespace GrabbySlappy;

// The RP Props window: a hand, what goes in it, what to do with it. Laid out as Signs and Toys are.
public sealed partial class Plugin {
    private PanelWindow rpWindow = null!;
    private string rpSaid = string.Empty;       // (why the last thing couldn't be done)
    private long rpPlacing;                     // (the one being put down: the next click's where)

    private static readonly (string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] RpGroups = {
        ("饮品", FontAwesomeIcon.GlassMartini, new[] { ("rp_rocks", "威士忌杯"), ("rp_shot", "烈酒杯"), ("rp_highball", "高球杯"), ("rp_martini", "马提尼杯"), ("rp_coupe", "碟形香槟杯"), ("rp_wine", "红酒杯") }),
        ("酒吧", FontAwesomeIcon.WineBottle, new[] { ("rp_bottle", "酒瓶"), ("rp_decanter", "醒酒器"), ("rp_shaker", "调酒壶") }),
        ("抽烟", FontAwesomeIcon.Smoking, new[] { ("rp_cigarette", "香烟"), ("rp_joint", "手卷烟"), ("rp_lighter", "打火机"), ("rp_pack", "烟盒"), ("rp_vape", "换弹电子烟"), ("rp_vapepen", "电子烟笔") }),
        ("鲜花与礼物", FontAwesomeIcon.Gift, new[] { ("rp_rose", "玫瑰"), ("rp_bouquet", "玫瑰花束"), ("rp_flowers", "雏菊"), ("rp_gift", "礼盒"), ("rp_ringbox", "戒指盒") }),
        ("舞台与拍摄", FontAwesomeIcon.Microphone, new[] { ("rp_mic", "麦克风"), ("rp_pressmic", "采访话筒"), ("rp_newscam", "摄像机") }),
        ("梳妆台", FontAwesomeIcon.Magic, new[] { ("rp_lipstick", "口红"), ("rp_brush", "发梳"), ("rp_mirror", "手镜") }),
        ("派对", FontAwesomeIcon.BirthdayCake, new[] { ("rp_balloon", "气球") }),
    };

    // (what's ready for everyone: the drinks and the smoking things. The rest's for the dev till it is)
    private static bool RpDevOnly(string type) => type is not ("rp_cigarette" or "rp_joint" or "rp_lighter" or "rp_pack" or "rp_vapepen"
        or "rp_rocks" or "rp_highball" or "rp_martini" or "rp_coupe" or "rp_wine" or "rp_bottle" or "rp_decanter");
    private const bool RpPutsDown = false;                 // (putting things down: off for now)

    private static string RpName(string type) {
        foreach(var group in RpGroups) foreach(var (id, name) in group.Props) if(id == type) return name;
        return type;
    }

    private static (string Name, FontAwesomeIcon Icon, string Tip) RpUse(Use use) => use switch {
        Use.Pour => ("倒酒", FontAwesomeIcon.FillDrip, RpPutsDown ? "倒入你的另一个杯子（拿在另一只手，或放在伸手可及处）。" : "倒入另一只手拿的敞口杯中。"),
        Use.Sip => ("小酌", FontAwesomeIcon.WineGlass, "抿一口。"),
        Use.Finish => ("干杯", FontAwesomeIcon.GlassCheers, "喝光杯里剩下的全部饮品。"),
        Use.Puff => ("吸一口", FontAwesomeIcon.Wind, "吸一口后吐出烟雾。"),
        Use.Shake => ("摇晃", FontAwesomeIcon.Blender, "如果另一只手空着，会用双手摇晃。"),
        Use.LightUp => ("点燃", FontAwesomeIcon.Fire, "叼在嘴里并用打火机点燃。需要另一只手空着或拿着打火机。"),
        Use.ToLips => ("叼在嘴里", FontAwesomeIcon.Kiss, "叼在嘴唇间，解放双手。"),
        Use.TakeOut => ("从嘴里拿下", FontAwesomeIcon.HandHolding, "从嘴里取下拿到空着的手里。"),
        Use.Flick => ("打火", FontAwesomeIcon.Fire, "打开打火机并保持燃烧，直到手动停止。"),
        Use.TakeOne => ("抽出一根", FontAwesomeIcon.HandHolding, "从烟盒里抽出一根拿到另一只手里。"),
        Use.PutDown => ("放下", FontAwesomeIcon.ChevronCircleDown, string.Empty),
        Use.Present => ("递出", FontAwesomeIcon.HandHolding, "伸手递向对方。"),
        Use.Reveal => ("打开", FontAwesomeIcon.BoxOpen, "掀开盖子，然后再合上。"),
        Use.Smell => ("闻香", FontAwesomeIcon.Seedling, "凑到鼻尖轻嗅。"),
        Use.Talk => ("说话", FontAwesomeIcon.Microphone, "举到嘴边保持，直到手动停止。"),
        Use.Film => ("录像", FontAwesomeIcon.Video, "举起拍摄并亮起红灯，直到手动停止。"),
        Use.Photo => ("拍照", FontAwesomeIcon.Camera, "举起拍摄并带闪光。"),
        Use.Brush => ("梳头", FontAwesomeIcon.Magic, "沿一侧梳理头发。"),
        Use.Apply => ("涂口红", FontAwesomeIcon.Magic, "沿嘴唇涂抹；另一只手拿镜子时会照着镜子涂。"),
        Use.CheckMirror => ("照镜子", FontAwesomeIcon.Eye, "举到脸前照镜子。"),
        Use.Tug => ("轻拉", FontAwesomeIcon.ArrowDown, "轻轻向下拉一下气球绳。"),
        _ => (use.ToString(), FontAwesomeIcon.Circle, string.Empty),
    };

    private static readonly string[] RpPoseNames = { "随性", "举起", "捏持", "掩吸", "反握" };
    private static readonly int[] RpPoseOrder = { 0, 1, 2, 4, 3 };
    private static readonly string[] RpPoseTips = { "低垂夹在两指之间。", "举到脸颊旁边。", "用拇指和指尖捏住。", "深夹在指间，吸时手掌遮在嘴前。", "举到肩旁，烟头朝下捏持。" };

    private RpItem? RpInMouth(nint who) => rpScene?.InMouth(who) is { } p && rpItems.TryGetValue(p.Id, out var item) ? item : null;

    /// <summary>A cigarette lit: by the lighter in a hand, or one that's only there for it. No hand for one: lit all the same.</summary>
    private void RpLight(RpItem item) {
        if(rpScene is not { } scene || SelfActor() is not { } me) return;
        for(var side = 1; side >= 0; side--) if(RpHas(me.Address, side) is { } had && RpLighterReady(had)) { RpDo(item, Use.LightUp, had.P.Id); return; }
        for(var side = 1; side >= 0; side--) {
            if(!RpFreeHand(me.Address, side)) continue;
            if(RpEquip(me.Address, side, "rp_lighter", 0, out rpSaid) is not { } lent) return;
            lent.Lent = true;
            rpLightNext = (item.P.Id, lent.P.Id, clock.Elapsed.TotalSeconds);
            return;
        }
        scene.SetLit(me.Address, item.P.Id, true);
    }

    /// <summary>Nothing in that hand of yours: no prop, no toy, no phone, nobody.</summary>
    private bool RpFreeHand(nint me, int side) => RpHas(me, side) == null && toyInHand[side] < 0 && !(phoneUp && PhoneHandSide == side) && !HandBusy(side);

    /// <summary>There's a lighter in a hand to light one with, or a hand free for one.</summary>
    private bool RpCanLight(nint me) {
        for(var side = 0; side < 2; side++) if(RpFreeHand(me, side) || RpHas(me, side) is { } had && RpLighterReady(had)) return true;
        return false;
    }

    /// <summary>A lighter one can be lit with: shut, or burning already.</summary>
    private bool RpLighterReady(RpItem item) => item.P.Type == "rp_lighter" && (!item.P.Busy || rpScene?.Burning(item.P.Id) == true);

    private long rpPuffNext;                               // (one to be puffed on, once it's been lit)

    /// <summary>A puff on one that isn't lit: lit first, with a lighter - if there's a hand for it.</summary>
    private void RpLightThenPuff(RpItem item) {
        rpPuffNext = 0;
        if(SelfActor() is { } me && RpCanLight(me.Address)) {
            RpLight(item);
            if(rpLightNext?.One == item.P.Id || rpScene?.Doing(item.P.Id) is { Action: Use.LightUp }) rpPuffNext = item.P.Id;
            return;
        }
        RpDo(item, Use.Puff);
    }

    /// <summary>The one to be puffed on now: lit, the lighter shut again. (Broken off before it was lit: none.)</summary>
    private RpItem? RpPuffDue() {
        if(rpPuffNext == 0) return null;
        if(!rpItems.TryGetValue(rpPuffNext, out var item) || item.Going) { rpPuffNext = 0; return null; }
        if(rpLightNext?.One == rpPuffNext || item.P.Busy) return null;
        rpPuffNext = 0;
        return item.P.Lit ? item : null;
    }

    /// <summary>One of yours set doing something.</summary>
    private void RpDo(RpItem item, Use use, long target = 0, int side = 1) {
        rpSaid = string.Empty;
        if(rpScene is not { } scene || SelfActor() is not { } me) return;
        // (poured into an empty glass: that's the drink's colour from the start - a new colour's a new stand-in, made while there's nothing in it)
        if(use == Use.Pour && scene.Props.TryGetValue(target, out var into) && into.Fill <= .001f) {
            into.Liquid = item.P.Liquid;
            if(rpItems.TryGetValue(target, out var glass)) { into.Fill = .002f; RpLookOf(glass); }
        }
        if(!scene.Start(new Request(me.Address, item.P.Id, use, target, Into: RpHand(side)))) rpSaid = scene.Reason;
        else item.Said++;
    }

    private sealed class RpPropsWindow : CharacterListWindow {
        private static readonly string[] SideNames = { "左", "右", "嘴唇" };
        private int hand = 1, phoneWas = -1;
        private float listTall;

        public RpPropsWindow(Plugin plugin) : base(plugin, "RP 道具（实验性）###GrabbySlappyRpProps", FontAwesomeIcon.GlassMartiniAlt) { }

        public override void OnOpen() => plugin.RpReady();

        protected override void DrawBody() {
            var p = plugin;
            var config = p.mainConfig;
            if(!config.Enabled) { ImGui.TextColored(UiTheme.TextMuted, "启用 Slappy 后即可拿取道具。"); return; }
            if(!p.RpReady()) {
                ImGui.TextColored(UiTheme.TextMuted, p.rpProblem.Length > 0 ? "无法加载道具，请查看 /xllog。" : "正在准备道具...");
                return;
            }
            if(SelfActor() is not { } me) return;
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = ContentWidth();
            var half = (width - gap) / 2f;
            var btnH = ImGui.GetFrameHeight() * 1.18f;
            var lips = p.RpInMouth(me.Address);
            if(hand == 2 && lips == null) hand = 1;
            RpItem? InIt() => hand == 2 ? p.RpInMouth(me.Address) : p.RpHas(me.Address, hand);
            var item = InIt();
            var phoneHand = p.phoneUp ? p.PhoneHandSide : -1;
            // (the phone come into the hand picked here: the other one, where what it held is)
            if(phoneHand != phoneWas) {
                if(phoneHand == hand) { hand = 1 - phoneHand; item = InIt(); }
                phoneWas = phoneHand;
            }

            // ---- the hands
            var spots = lips == null ? 2 : 3;
            var big = new Vector2((width - (spots - 1) * gap) / spots, ImGui.GetFrameHeight() * 1.55f);
            for(var side = 0; side < spots; side++) {
                if(side > 0) ImGui.SameLine();
                var held = side == 2 ? lips : p.RpHas(me.Address, side);
                if(ChoiceTile(side == 0 ? "rpleft" : side == 1 ? "rpright" : "rplips",
                    spots == 3 ? null : side == 0 ? FontAwesomeIcon.HandPointLeft : FontAwesomeIcon.HandPointRight,
                    $"{SideNames[side]}：{(held != null ? RpName(held.P.Type) : side == phoneHand ? "手机" : "空")}",
                    big, hand == side)) { hand = side; p.rpSaid = string.Empty; }
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { if(held != null) p.RpLetGo(held.P.Id); else if(side == phoneHand) p.PutPhoneAway(); }
                if(!ImGui.IsItemHovered()) continue;
                if(side == 2) PluginTip.Show("嘴唇间", null, ("选中", "左键"), ("收起", "右键"));
                else if(held == null && side == phoneHand) PluginTip.Show(ToyHandNames[side], "这只手正拿着手机。", ("选择这只手", "左键"), ("收起手机", "右键"));
                else if(held == null) PluginTip.Show(ToyHandNames[side], "在下方选择一个道具拿在手里。", ("选择这只手", "左键"));
                else PluginTip.Show(ToyHandNames[side], "拖动手部即可调整位置。", ("选择这只手", "左键"), ("收起", "右键"));
            }

            // ---- the props
            var availListH = ListHeight(8.5f * em);
            var targetListH = listTall > 0 ? MathF.Min(availListH, listTall + 8f * UiScale) : availListH;
            if(UiTheme.BeginScrollArea("##rplist", new Vector2(width, targetListH), out var listInnerW, shadowPad: MathF.Round(4f * UiScale))) {
                var startY = ImGui.GetCursorPosY();
                var size = new Vector2(MathF.Max(80f * UiScale, MathF.Floor((listInnerW - gap) / 2f)), btnH);
                var dev = p.IsDev();
                foreach(var (title, icon, props) in RpGroups) {
                    if(!dev && Array.TrueForAll(props, one => RpDevOnly(one.Type))) continue;
                    DrawSubSectionHeading(title, icon, listInnerW);
                    var shown = 0;
                    for(var i = 0; i < props.Length; i++) {
                        var (type, name) = props[i];
                        var devOnly = RpDevOnly(type);
                        if(devOnly && !dev) continue;
                        if(shown++ % 2 == 1) ImGui.SameLine();
                        var here = item?.P.Type == type;
                        var vessel = p.rpRigs!.TryGetValue(type, out var rig) && rig.Kind == "drink" && rig.Cap.Length == 0;
                        ImGui.BeginDisabled(phoneHand == hand);
                        var clicked = devOnly
                            ? ChoiceTile(type, null, name, size, here, UiTheme.Danger, UiTheme.DangerSoft, coloured: true)
                            : ChoiceTile(type, null, name, size, here);
                        if(clicked) {
                            if(here) p.RpLetGo(item!.P.Id); else Take(type, 1f);
                        }
                        var packed = type == "rp_cigarette" && !here;
                        if((vessel || packed) && ImGui.IsItemClicked(ImGuiMouseButton.Right)) Take(type, 0f);
                        ImGui.EndDisabled();
                        if(!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) continue;
                        if(phoneHand == hand) PluginTip.Text("这只手正拿着手机。");
                        else if(vessel) PluginTip.Show(name, null, (here ? "收起" : "拿取", "左键"), ("拿空杯", "右键"));
                        else if(packed) PluginTip.Show(name, "另一只手空着时会从烟盒中抽出一根。", ("抽出一根", "左键"), ("直接单拿（不拿烟盒）", "右键"));
                        else PluginTip.Show(name, null, (here ? "收起" : "拿取", "左键"));
                    }
                    ImGui.Spacing();
                }
                listTall = ImGui.GetCursorPosY() - startY;    // (a short list: what's under it right under it)
            }
            UiTheme.EndScrollArea();
            var footerStart = ImGui.GetCursorPosY();
            item = InIt();

            // ---- what the one in this hand does
            DrawSubSectionHeading(item == null ? "动作" : RpName(item.P.Type), FontAwesomeIcon.HandSparkles, width);
            if(item == null) ImGui.TextColored(UiTheme.TextMuted, "选择一个道具以使用。");
            else Actions(item);

            // ---- the ones put down
            var placed = p.rpItems.Values.Where(i => i.P.Owner == me.Address && i.P.Placed).ToArray();
            if(placed.Length > 0) {
                DrawSubSectionHeading("已放下", FontAwesomeIcon.ChevronCircleDown, width);
                var rowStart = ImGui.GetCursorPosX();
                foreach(var down in placed) {
                    ImGui.PushID((int)down.P.Id);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(down.P.Capacity > 0 ? $"{RpName(down.P.Type)}，{down.P.Fill * 100:0}%" : RpName(down.P.Type));
                    ImGui.SameLine(rowStart + width - 2 * ImGui.GetFrameHeight() - gap);
                    ImGui.BeginDisabled(item != null || down.P.Busy || hand == 2);
                    if(UiTheme.ToolButton("rp_pickup", FontAwesomeIcon.HandHolding, item != null ? "那只手正拿着东西" : "拿起", ImGui.GetFrameHeight()))
                        p.rpSaid = p.rpScene!.PickUp(me.Address, down.P.Id, RpHand(hand)) ? string.Empty : p.rpScene.Reason;
                    ImGui.EndDisabled();
                    ImGui.SameLine();
                    if(UiTheme.ToolButton("rp_remove", FontAwesomeIcon.Times, "移除", ImGui.GetFrameHeight())) p.RpRemove(down.P.Id);
                    ImGui.PopID();
                }
            }

            // ---- (its line's room kept, said or not)
            ImGui.TextColored(UiTheme.TextMuted, p.rpSaid.Length > 0 ? p.rpSaid : p.rpPlacing != 0 ? "点击放置位置。滚轮旋转，右键取消。" : " ");
            ImGui.BeginDisabled(!p.rpItems.Values.Any(i => i.P.Owner == me.Address));
            if(UiTheme.SoftButton("rp_reset_pos", "重置位置", FontAwesomeIcon.Redo, half, btnH) && item != null && config.RpEdits?.Remove($"{RpHoldType(item.P)}:{hand}") == true) p.Save();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("将这只手恢复到此道具的默认握持位置。");
            ImGui.SameLine();
            if(UiTheme.SoftButton("rp_put_away", "全部收起", FontAwesomeIcon.HandPaper, half, btnH, danger: true)) p.RpPutAway(me.Address);
            ImGui.EndDisabled();
            MeasureFooter(footerStart);

            void Take(string type, float fill) {
                if(hand == 2) hand = phoneHand >= 0 ? 1 - phoneHand : p.RpHas(me.Address, 1) == null ? 1 : 0;
                if(p.toyInHand[hand] >= 0) p.toyInHand[hand] = -1;   // (one thing in a hand)
                if(type == "rp_cigarette" && fill > 0 && p.RpTakeOne(me.Address, hand)) return;
                p.RpEquip(me.Address, hand, type, fill, out p.rpSaid);
            }

            // The button just drawn: at its right end, one of its own for puffing on by itself. True: the mouse is on that.
            bool Loop(RpItem held, bool pressed) {
                Vector2 low = ImGui.GetItemRectMin(), high = ImGui.GetItemRectMax();
                var tall = high.Y - low.Y;
                var from = new Vector2(high.X - tall, low.Y);
                var over = ImGui.IsItemHovered() && ImGui.IsMouseHoveringRect(from, high);
                var draw = ImGui.GetWindowDrawList();
                if(over || held.Auto) draw.AddRectFilled(from + new Vector2(2), high - new Vector2(2), ImGui.GetColorU32(held.Auto ? UiTheme.Accent with { W = over ? .95f : .80f } : UiTheme.TileHover), tall * .18f);
                SettingsWindow.IconText(draw, (from + high) / 2, FontAwesomeIcon.SyncAlt, held.Auto ? UiTheme.OnAccent : over ? UiTheme.Text : UiTheme.TextMuted, .72f);
                if(!over) return false;
                if(pressed) { if(held.Auto) p.RpAutoSet(held, false); else p.RpAutoStart(held); }
                PluginTip.Text(held.Auto ? "自动抽吸已开启，点击停止。" : "自动抽吸：每隔一会儿自动吸一口。两只手都拿着时会轮流吸。");
                return true;
            }

            void Actions(RpItem held) {
                var scene = p.rpScene!;
                var prop = held.P;
                var third = (width - 2 * gap) / 3;
                var n = 0;
                void Next() { if(n++ % 3 != 0) ImGui.SameLine(); }
                // (a lighter: the one in your other hand or lips that it can light)
                RpItem? unlit = null;
                if(p.RpLighterReady(held))
                    foreach(var one in p.rpItems.Values) if(one.P is { Rig.Kind: "smoke", Lit: false, Busy: false, Placed: false, Pack: null } && !one.Going && one.P.Owner == me.Address) unlit = one;
                if(scene.Doing(prop.Id) is { } doing) {
                    var (name, icon, _) = RpUse(doing.Action);
                    if(unlit != null) {
                        if(ChoiceTile("rp_light_active", FontAwesomeIcon.Smoking, "点燃" + RpName(unlit.P.Type), new Vector2(half, btnH), true)) p.RpDo(unlit, Use.LightUp, prop.Id);
                        if(ImGui.IsItemHovered()) PluginTip.Text("用当前燃烧的火焰点燃。");
                        ImGui.SameLine();
                    }
                    if(UiTheme.SoftButton("rpstop", "停止", FontAwesomeIcon.Stop, unlit != null ? half : width, btnH, danger: true))
                    {
                        if(held.Auto) p.RpAutoSet(held, false);
                        p.rpPuffNext = 0;
                        scene.Stop(me.Address, prop.Id);
                    }
                    if(ImGui.IsItemHovered()) PluginTip.Action(held.Auto ? "停止（同时关闭自动抽吸）" : "停止：" + name);
                } else {
                    foreach(var use in PropScene.Actions(prop)) {
                        if(prop.Pack != null) continue;      // (about to be taken out of its pack)
                        if(use == Use.Interview) continue;   // (someone else's face: not yet)
                        Next();
                        var (name, icon, tip) = RpUse(use);
                        var next = use == Use.LightUp && held.Fresh;   // (just out of its pack: that's what's next)
                        var chosen = ChoiceTile($"rp_use_{use}", icon, name, new Vector2(third, btnH), next);
                        var loop = use == Use.Puff && Loop(held, chosen);
                        if(chosen && !loop) {
                            if(use == Use.LightUp) p.RpLight(held);
                            else if(use == Use.Puff && prop.Rig.Kind == "smoke" && !prop.Lit) p.RpLightThenPuff(held);
                            else if(use == Use.TakeOne) {
                                if(p.RpHas(me.Address, 1 - hand) != null) p.rpSaid = "另一只手正拿着东西。";
                                else if(!p.RpTakeOne(me.Address, 1 - hand)) p.rpSaid = p.rpSaid.Length > 0 ? p.rpSaid : "另一只手正忙。";
                                else hand = 1 - hand;
                            }
                            else if(use == Use.TakeOut) {
                                var free = p.RpHeld(me.Address, 1) == null && phoneHand != 1 ? 1 : p.RpHeld(me.Address, 0) == null && phoneHand != 0 ? 0 : -1;
                                if(free < 0) p.rpSaid = "两只手都满了。";
                                else { p.RpDo(held, use, 0, free); hand = free; }
                            } else if(use != Use.Pour) {
                                // (a mirror in the other hand: looked in, putting on lipstick)
                                var mirror = use == Use.Apply && p.RpHeld(me.Address, 1 - hand) is { } other && other.P.Type == "rp_mirror" && !other.P.Busy ? other.P.Id : 0;
                                p.RpDo(held, use, mirror);
                            } else {
                                var into = scene.PourTargets(me.Address, prop.Id).ToArray();
                                if(into.Length == 1) p.RpDo(held, use, into[0].Id);
                                else if(into.Length == 0) p.rpSaid = RpPutsDown ? "请在另一只手拿一个未满的敞口杯，或在伸手可及处放一个。" : "请在另一只手拿一个未满的敞口杯。";
                                else ImGui.OpenPopup("##rpinto");
                            }
                        }
                        if(ImGui.IsItemHovered() && !loop) PluginTip.Text(use == Use.Puff && prop.Rig.Kind == "smoke" && !prop.Lit ? "如果另一只手空着，会先用打火机点燃。" : tip);
                    }
                    if(PluginTip.BeginPopup("##rpinto")) {
                        foreach(var glass in scene.PourTargets(me.Address, prop.Id).ToArray())
                            if(ImGui.Selectable($"{RpName(glass.Type)}，{glass.Fill * 100:0}%（{(glass.Side is { } at ? ToyHandNames[RpSide(at)] : "已放下")}）##{glass.Id}")) p.RpDo(held, Use.Pour, glass.Id);
                        PluginTip.EndPopup();
                    }
                    if(RpPutsDown && prop.Rig.Kind != "rope" && !prop.Mouth) {
                        Next();
                        if(ChoiceTile("rp_putdown", FontAwesomeIcon.ChevronCircleDown, "放下", new Vector2(third, btnH), p.rpPlacing == prop.Id)) { p.rpPlacing = p.rpPlacing == prop.Id ? 0 : prop.Id; p.rpPlaceYaw = 0; p.rpSaid = string.Empty; }
                        if(ImGui.IsItemHovered()) PluginTip.Text("放到附近的桌子、吧台或地面上。");
                    }
                    if(prop.Rig.Kind == "smoke") {
                        if(prop.Lit) {
                            Next();
                            if(ChoiceTile("rp_extinguish", FontAwesomeIcon.FireExtinguisher, "熄灭", new Vector2(third, btnH), false)) scene.SetLit(me.Address, prop.Id, false);
                        }
                        if(!prop.Mouth) {
                            // (how it's held)
                            var each = (width - (RpPoseOrder.Length - 1) * gap) / RpPoseOrder.Length;
                            var firstPose = true;
                            foreach(var i in RpPoseOrder) {
                                if(!firstPose) ImGui.SameLine();
                                firstPose = false;
                                if(ChoiceTile($"rp_pose_{i}", null, RpPoseNames[i], new Vector2(each, btnH), prop.Pose == i) && scene.SetPose(me.Address, prop.Id, i)) { (config.RpPoses ??= new())[prop.Type] = i; p.Save(); }
                                if(ImGui.IsItemHovered()) PluginTip.Text(RpPoseTips[i]);
                            }
                        }
                        // (where in the lips: its left the left of them)
                        var aside = -prop.Lips * 100;
                        var set = false;
                        var said = MathF.Abs(aside) < .5f ? "0" : FormattableString.Invariant($"{MathF.Abs(aside):0} {(aside < 0 ? "偏左" : "偏右")}");
                        if(PanelSlider("嘴唇位置", ref aside, -100, 100, 0, said, "叼在嘴唇上的位置：0 为居中，可按喜好向左或向右偏移。", width, ref set)) {
                            if(MathF.Abs(aside) < 3) aside = 0;
                            scene.SetLips(me.Address, prop.Id, -aside / 100);
                            p.config.RpLipAt = prop.Lips;
                        }
                        if(set) p.Save();
                    }
                    if(unlit != null) {
                        Next();
                        if(ChoiceTile("rp_light_other", FontAwesomeIcon.Smoking, "点燃" + RpName(unlit.P.Type), new Vector2(third * 1.5f, btnH), false)) p.RpDo(unlit, Use.LightUp, prop.Id);
                    }
                    if(prop.Type == "rp_highball") {
                        Next();
                        if(ChoiceTile("rp_fizz", FontAwesomeIcon.Soap, "气泡", new Vector2(third, btnH), prop.Fizzy)) scene.SetFizz(me.Address, prop.Id, !prop.Fizzy);
                        if(ImGui.IsItemHovered()) PluginTip.Text("杯中带有气泡效果。");
                    }
                }
                if(prop.Capacity <= 0) return;
                var fill = prop.Fill * 100;
                var done = false;
                ImGui.BeginDisabled(prop.Busy);
                if(PanelSlider("液量", ref fill, 0, 100, 100, "%.0f%%", null, width, ref done)) scene.Stock(me.Address, prop.Id, prop.Capacity * Math.Clamp(fill / 100, 0, 1), prop.Liquid);
                ImGui.EndDisabled();
            }
        }
    }

    // ---- the hands' handles, and a glass being put down (while the window's open)

    private int rpDrag = -1;
    private bool rpDragTurning, rpEditDirty;

    private void SetRpEdit(RpItem item, int side, SignEditData edit) {
        if(SignEditClamp(edit) is not { } e) return;
        (config.RpEdits ??= new())[$"{RpHoldType(item.P)}:{side}"] = SignEditKept(e);
        rpEditDirty = true;
    }

    private void DrawRpHandles() {
        if(rpEditDirty && rpDrag < 0 && elbowDrag == null) { rpEditDirty = false; Save(); }
        if(rpWindow is not { IsOpen: true } || GameGui.GameUiHidden || SelfActor() is not { } me || !Root(me.Address, out var rootAt, out var rootTurn, out var rootScale)) { rpDrag = -1; rpPlacing = 0; DropRpGhost(); return; }
        if(rpPlacing != 0) { RpPlaceClick(me.Address); return; }
        if(rpGhostFrame != null) DropRpGhost();
        var anyHeld = false;
        for(var side = 0; side < 2; side++) {
            if(RpHas(me.Address, side) is not { } item || !rpArms.TryGetValue((me.Address, side), out var arm) || renderFrame - arm.Joints.Frame > 3 || item.P.Busy && rpDrag != side) continue;
            var world = rootAt + Vector3.Transform(arm.GizmoAt * rootScale, rootTurn);
            if(PoseHandle("prop", me.Address, side, world, rpDrag == side, ref rpDragTurning, out var move, out var turn, out var held)) {
                var frame = Quaternion.Normalize(rootTurn * arm.Heading);
                var edit = RpEditOf(item);
                SetRpEdit(item, side, edit with {
                    Move = edit.Move + Vector3.Transform(move, Quaternion.Inverse(frame)) / rootScale / MathF.Max(arm.Length, .01f),
                    Turn = Quaternion.Normalize(Quaternion.Inverse(frame) * turn * frame * edit.Turn),
                });
            }
            if(held) { rpDrag = side; anyHeld = true; }
        }
        if(!anyHeld) rpDrag = -1;
        for(var side = 0; side < 2; side++)
            if(RpHeld(me.Address, side) is { } item && rpArms.TryGetValue((me.Address, side), out var arm)) {
                var edit = RpEditOf(item);
                if(ElbowHandle("prop", me.Address, side, arm.Joints, edit.Swing, edit.Swing, false, out var swing)) SetRpEdit(item, side, edit with { Swing = swing });
            }
    }

    /// <summary>A hand's handle - the hand itself lit, or a circle: dragged, turned, pushed away with the wheel. True: moved -
    /// how far and how it's turned (the world's).</summary>
    private bool PoseHandle(string of, nint who, int side, Vector3 world, bool mine, ref bool turning, out Vector3 move, out Quaternion turn, out bool held) {
        (move, turn, held) = (Vector3.Zero, Quaternion.Identity, false);
        if(!GameGui.WorldToScreen(world, out var screen)) return false;
        var io = ImGui.GetIO();
        var scale = UiScale;
        var radius = 22 * scale;
        var off = Vector2.Distance(io.MousePos, screen) - radius;
        var own = HandleReady(who, side, PosePart.Hand) && MouseOffHand(who, side, io.MousePos, out off);
        var circle = !own || !HandleSeen(who, side, PosePart.Hand);
        var over = off <= 3 * scale;
        if(!mine && (off > 50 * scale || signGizmoBusy)) return false;
        if(own) {
            LightHandle(who, side, PosePart.Hand, off, over, mine);
            if(!mine && !over && !circle) return false;
        }
        UiTheme.PinToMainViewport();
        ImGui.SetNextWindowPos((own && (mine || over) ? io.MousePos : screen) - new Vector2(radius), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(radius * 2), ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool hovered = false, changed = false;
        if(ImGui.Begin($"##{of}hand{side}", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking)) {
            ImGui.InvisibleButton("##handle", new Vector2(radius * 2), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
            hovered = ImGui.IsItemHovered();
            if(ImGui.IsItemActivated()) turning = ImGui.IsMouseDown(ImGuiMouseButton.Right);
            held = ImGui.IsItemActive();
            if(hovered || held) {
                signGizmoBusy = true;
                PluginTip.Show("手部", null, ("移动", "左键拖动"), ("旋转", "右键拖动"), ("翻滚", "Shift + 右键"), ("拉近/推远", "滚轮"));
            }
            if(held && io.MouseDelta != Vector2.Zero) {
                if(!turning) changed = ScreenMove(world, io.MouseDelta, out move);
                else if(ScreenWays(world, out var right, out var down)) {
                    const float degrees = MathF.PI / 180 * .45f;
                    var across = Vector3.Normalize(right);
                    turn = io.KeyShift ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(right, down)), io.MouseDelta.X * degrees)
                        : Quaternion.CreateFromAxisAngle(Vector3.UnitY, io.MouseDelta.X * degrees) * Quaternion.CreateFromAxisAngle(across, io.MouseDelta.Y * degrees);
                    changed = true;
                }
            } else if(hovered && io.MouseWheel != 0 && CameraPosition(out var camera) && (world - camera).LengthSquared() > 1e-6f) {
                move = Vector3.Normalize(world - camera) * (io.MouseWheel * .02f);
                changed = true;
            }
        }
        ImGui.End();
        ImGui.PopStyleVar();
        if(circle) {
            var draw = ImGui.GetForegroundDrawList();
            draw.AddCircleFilled(screen, radius, held ? 0x70FFD840u : hovered ? 0x50FFFFFFu : 0x30FFFFFFu);
            draw.AddCircle(screen, radius, held || hovered ? 0xFF40D8FFu : 0xE0FFFFFFu, 0, 2.5f * scale);
        }
        return changed;
    }
}
