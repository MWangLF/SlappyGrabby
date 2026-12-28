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
    private Window rpWindow = null!;
    private string rpSaid = string.Empty;       // (why the last thing couldn't be done)
    private long rpPlacing;                     // (the one being put down: the next click's where)

    // (which of its tabs each is on: RpTabs)
    private enum RpTab { Bar, Cafe, Snacks, Smokes, More = 5 }   // (4 was the gifts': the numbers are kept in the settings)
    private static readonly (RpTab Tab, string Name, FontAwesomeIcon Icon)[] RpTabs = {
        (RpTab.Bar, "酒吧", FontAwesomeIcon.GlassMartini), (RpTab.Cafe, "咖啡馆", FontAwesomeIcon.Coffee), (RpTab.Snacks, "零食", FontAwesomeIcon.Hamburger), (RpTab.Smokes, "烟具", FontAwesomeIcon.Smoking), (RpTab.More, "更多", FontAwesomeIcon.EllipsisH),
    };
    private static readonly (RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] RpGroups = {
        (RpTab.Bar, "酒杯", FontAwesomeIcon.GlassMartini, new[] { ("rp_rocks", "威士忌杯"), ("rp_shot", "烈酒杯"), ("rp_highball", "高球杯"), ("rp_martini", "马提尼杯"), ("rp_coupe", "碟形香槟杯"), ("rp_wine", "红酒杯"), ("rp_soda", "长饮杯") }),
        (RpTab.Bar, "酒瓶", FontAwesomeIcon.WineBottle, new[] { ("rp_bottle", "波本威士忌"), ("rp_decanter", "醒酒器"), ("rp_vodka", "伏特加"), ("rp_whiskey", "威士忌"), ("rp_liqueur", "草本利口酒"), ("rp_winebottle", "红酒"), ("rp_champagne", "香槟"), ("rp_sake", "清酒"), ("rp_syrup", "糖浆"), ("rp_juice", "果汁"), ("rp_shaker", "调酒壶") }),
        (RpTab.Bar, "啤酒", FontAwesomeIcon.Beer, new[] { ("rp_beer_amber", "琥珀艾尔"), ("rp_beer_lager", "拉格啤酒"), ("rp_can_dry", "干啤罐"), ("rp_can_stout", "世涛罐"), ("rp_six_amber", "六瓶装艾尔"), ("rp_six_lager", "六瓶装拉格"), ("rp_six_dry", "六罐装干啤"), ("rp_six_stout", "六罐装世涛") }),
        (RpTab.Cafe, "咖啡杯", FontAwesomeIcon.Coffee, new[] { ("rp_mug", "马克杯"), ("rp_cup", "咖啡杯"), ("rp_espresso", "浓缩咖啡杯"), ("rp_teacup", "茶杯"), ("rp_latte", "拿铁杯"), ("rp_togo", "外带纸杯"), ("rp_iced", "冷饮杯"), ("rp_shake", "奶昔杯") }),
        (RpTab.Cafe, "壶具", FontAwesomeIcon.FillDrip, new[] { ("rp_coffeepot", "咖啡壶"), ("rp_teapot", "茶壶"), ("rp_milkjug", "奶盅") }),
        (RpTab.Cafe, "软饮", FontAwesomeIcon.Tint, new[] { ("rp_can_cola", "可乐"), ("rp_can_citrus", "柑橘汽水"), ("rp_can_energy", "能量饮料"), ("rp_water", "矿泉水") }),
        (RpTab.Snacks, "餐食", FontAwesomeIcon.Hamburger, new[] { ("rp_sandwich", "总汇三明治"), ("rp_burger", "汉堡"), ("rp_pizza", "披萨片"), ("rp_hotdog", "热狗"), ("rp_taco", "塔可"), ("rp_onigiri", "饭团"), ("rp_apple", "苹果") }),
        (RpTab.Snacks, "甜点", FontAwesomeIcon.IceCream, new[] { ("rp_lolly", "棒棒糖"), ("rp_donut", "甜甜圈"), ("rp_cookie", "曲奇饼干"), ("rp_icecream", "冰淇淋"), ("rp_chocolate", "巧克力棒") }),
        (RpTab.Snacks, "分享零食", FontAwesomeIcon.ShoppingBag, new[] { ("rp_crisps", "薯片袋"), ("rp_popcorn", "爆米花"), ("rp_fries", "薯条"), ("rp_pizzabox", "披萨盒") }),
        (RpTab.Smokes, "抽烟", FontAwesomeIcon.Smoking, new[] { ("rp_cigarette", "香烟"), ("rp_joint", "手卷烟"), ("rp_lighter", "打火机"), ("rp_torch", "喷枪"), ("rp_pack", "烟盒"), ("rp_vape", "换弹电子烟"), ("rp_vapepen", "电子烟笔") }),
        (RpTab.Smokes, "可燃尽烟具", FontAwesomeIcon.Burn, new[] { ("rp_burn_cigarette", "燃烧中的香烟"), ("rp_burn_joint", "燃烧中的手卷烟"), ("rp_burn_cigar", "燃烧中的雪茄") }),
        (RpTab.Smokes, "雪茄", FontAwesomeIcon.Fire, new[] { ("rp_cigar", "雪茄"), ("rp_cigarbox", "雪茄盒"), ("rp_cutter", "雪茄剪"), ("rp_matchbox", "火柴盒"), ("rp_ashtray", "玻璃烟灰缸"), ("rp_ashtray_big", "大理石烟灰缸") }),
        (RpTab.More, "舞台与拍摄", FontAwesomeIcon.Microphone, new[] { ("rp_mic", "麦克风"), ("rp_pressmic", "采访话筒"), ("rp_newscam", "摄像机") }),
        (RpTab.More, "运动与游戏", FontAwesomeIcon.BasketballBall, new[] { ("rp_basketball", "篮球"), ("rp_hoop", "篮筐"), ("rp_volleyball", "排球"), ("rp_dart", "飞镖"), ("rp_dartboard", "飞镖靶") }),
        (RpTab.More, "健身", FontAwesomeIcon.Dumbbell, new[] { ("rp_dumbbell", "哑铃"), ("rp_towel", "毛巾") }),
        (RpTab.More, "小物件", FontAwesomeIcon.Magic, new[] { ("rp_lipstick", "口红"), ("rp_fan", "折扇"), ("rp_bubbles", "肥皂泡泡"), ("rp_pistol", "手枪") }),
    };

    // (what only the dev would see till it's ready: nothing, just now)
    private static bool RpDevOnly(string type) => false;
    private const bool RpPutsDown = true;                  // (putting things down)

    /// <summary>The tab something's on.</summary>
    private static RpTab RpTabOf(string type) {
        foreach(var group in RpGroups) foreach(var (id, _) in group.Props) if(id == type) return group.Tab;
        return RpTab.Bar;
    }

    private static string RpName(string type) {
        foreach(var group in RpGroups) foreach(var (id, name) in group.Props) if(id == type) return name;
        return type switch { "rp_match" => "火柴", "rp_spoon" => "吧勺", "rp_crisp" => "薯片", "rp_popcorn_bit" => "爆米花", "rp_fry" => "薯条", _ => type };
    }

    private static (string Name, FontAwesomeIcon Icon, string Tip) RpUse(Use use) => use switch {
        Use.Pour => ("倒酒", FontAwesomeIcon.FillDrip, (RpPutsDown ? "倒入杯中（拿在另一只手，或放在伸手可及处）。" : "倒入另一只手拿的敞口杯中。") + "按住持续倒，Shift 加速，轻点倒一份。"),
        Use.Sip => ("小酌", FontAwesomeIcon.WineGlass, "抿一口。"),
        Use.Finish => ("喝", FontAwesomeIcon.GlassCheers, "轻点：抿一口。按住：持续喝，Shift 加速。"),
        Use.Uncap => ("打开瓶盖", FontAwesomeIcon.WineBottle, "用空着的另一只手打开，瓶盖会保持打开。"),
        Use.Recap => ("盖回瓶盖", FontAwesomeIcon.WineBottle, "重新盖上。"),
        Use.Puff => ("吸一口", FontAwesomeIcon.Wind, "轻点：吸一口。按住：按多久吸多久。"),
        Use.Shake => ("摇晃", FontAwesomeIcon.Blender, "如果另一只手空着，会用双手摇晃。"),
        Use.LightUp => ("点燃", FontAwesomeIcon.Fire, "叼在嘴里并用打火机点燃。需要另一只手空着或拿着打火机。"),
        Use.ToLips => ("叼在嘴里", FontAwesomeIcon.Kiss, "叼在嘴唇间，解放双手。"),
        Use.TakeOut => ("从嘴里拿下", FontAwesomeIcon.HandHolding, "从嘴里取下拿到空着的手里。"),
        Use.Flick => ("打火", FontAwesomeIcon.Fire, "打开打火机并保持燃烧，直到手动停止。"),
        Use.TakeOne => ("抽出一根", FontAwesomeIcon.HandHolding, "从烟盒里抽出一根拿到另一只手里。"),
        Use.TakeFrom => ("取出一份", FontAwesomeIcon.HandHolding, "从中取出一份拿到另一只手里。"),
        Use.Snip => ("剪雪茄头", FontAwesomeIcon.Cut, "用另一只手拿着的雪茄剪剪开。"),
        Use.Strike => ("划火柴", FontAwesomeIcon.Fire, "在另一只手的火柴盒上划燃。"),
        Use.ShakeOut => ("甩灭", FontAwesomeIcon.Wind, string.Empty),
        Use.Tap => ("弹烟灰", FontAwesomeIcon.ArrowDown, "弹到伸手可及的烟灰缸里，或弹到一旁。"),
        Use.StubOut => ("掐灭", FontAwesomeIcon.FireExtinguisher, "按熄在伸手可及的烟灰缸里，烟蒂会留在里面。"),
        Use.RestOn => ("搁在缸沿", FontAwesomeIcon.ChevronCircleDown, "点燃状态下搁在伸手可及的烟灰缸边沿。"),
        Use.Throw => ("投掷", FontAwesomeIcon.LocationArrow, "瞄准地面或某个角色后点击投出，玻璃制品会摔碎。也可右键点击气泡投掷；六联装会逐瓶投出。"),
        Use.Toss => ("随手弹丢", FontAwesomeIcon.Share, "弹丢出去，落地几秒后消失。"),
        Use.Taste => ("品尝", FontAwesomeIcon.Cookie, string.Empty),
        Use.Bite => ("咬一口", FontAwesomeIcon.Utensils, "咬一口。"),
        Use.Eat => ("吃掉", FontAwesomeIcon.Hamburger, "一口接一口地吃，直到吃完或手动停止。"),
        Use.Play => ("玩耍", FontAwesomeIcon.Gamepad, "双手握持游玩，直到手动停止。"),
        Use.Kindle => ("点燃水烟炭", FontAwesomeIcon.Fire, "点燃放在伸手可及处的水烟壶炭火。"),
        Use.HangUp => ("挂回", FontAwesomeIcon.Undo, "挂回挂钩上。"),
        Use.Stir => ("搅拌", FontAwesomeIcon.UtensilSpoon, "搅拌另一只手拿着或伸手可及的饮品。"),
        Use.PutDown => ("放下", FontAwesomeIcon.ChevronCircleDown, string.Empty),
        Use.Dribble => ("运球", FontAwesomeIcon.ArrowsAltV, "在地面拍球直到手动停止，可边走边运球。"),
        Use.Juggle => ("抛接", FontAwesomeIcon.ArrowUp, "向上抛起并接住，直到手动停止。"),
        Use.Curl => ("弯举", FontAwesomeIcon.Dumbbell, "上下弯举直到手动停止，双手各拿一个时会交替举起。"),
        Use.Press => ("过头推举", FontAwesomeIcon.ArrowUp, "举过头顶推举，直到手动停止。"),
        Use.Read => ("阅读", FontAwesomeIcon.BookReader, "一页一页翻阅，直到手动停止。"),
        Use.Leaf => ("下一页", FontAwesomeIcon.ChevronRight, string.Empty),
        Use.LeafBack => ("上一页", FontAwesomeIcon.ChevronLeft, string.Empty),
        Use.Blow => ("吹泡泡", FontAwesomeIcon.Soap, "配合另一只手吹泡泡，直到手动停止。"),
        Use.Fan => ("扇风", FontAwesomeIcon.Fan, "持续给自己扇风，直到手动停止。"),
        Use.Wipe => ("擦脸", FontAwesomeIcon.Tint, "擦过额头、脸颊与脖颈。"),
        Use.Sling => ("搭在肩上", FontAwesomeIcon.LevelUpAlt, "搭在肩上，解放双手。"),
        Use.Scarf => ("挂在脖子上", FontAwesomeIcon.User, "挂在脖子上，解放双手。"),
        Use.TakeOff => ("取下", FontAwesomeIcon.HandHolding, "取下拿到空着的手里。"),
        Use.HandOver => ("递出中", FontAwesomeIcon.HandHolding, "伸手递着，直到对方接走。"),
        Use.LightFor => ("帮对方点烟", FontAwesomeIcon.Fire, string.Empty),
        Use.Feed => ("喂到嘴边", FontAwesomeIcon.HandHolding, "举到对方嘴边，直到对方吃完或你收手。"),
        Use.Catch => ("已点燃", FontAwesomeIcon.Fire, string.Empty),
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
        for(var side = 1; side >= 0; side--) if(RpHas(me.Address, side) is { } had && had != item && RpLighterReady(had)) { RpDo(item, Use.LightUp, had.P.Id); return; }
        foreach(var side in RpHandsBy(me.Address)) {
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
    private bool RpLighterReady(RpItem item) => item.P.Rig.Kind == "lighter" && (!item.P.Busy || rpScene?.Burning(item.P.Id) == true) || RpBurnsNow(item.P) && !item.P.Busy;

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
    private long rpHeldOn;                                 // (the one drunk or poured from for as long as the mouse is down)
    private void RpDo(RpItem item, Use use, long target = 0, int side = 1, bool fast = false, bool hold = false, float ml = 0) {
        rpSaid = string.Empty;
        if(use == Use.Puff && rpPuffHold) (hold, rpPuffHold) = (RpMouseDown, false);
        if(rpScene is not { } scene || SelfActor() is not { } me) return;
        // (something a pair holds: up to them)
        if(target != 0 && RpUpToThem(item, use, target, () => RpDo(item, use, target, side, fast, hold && Dalamud.Bindings.ImGui.ImGui.IsMouseDown(Dalamud.Bindings.ImGui.ImGuiMouseButton.Left), ml))) return;
        // (something that stands there: up to it first, if it's further than an arm)
        if(!rpArrived && use is Use.Pour or Use.Stir or Use.Tap or Use.StubOut or Use.Kindle && target != 0 && scene.Props.TryGetValue(target, out var stands) && stands.Placed && item.P.Side is { } with) {
            RpUpTo(stands.Grip.At, RpSide(with), () => {
                rpArrived = true;
                try { RpDo(item, use, target, side, fast, hold && (rpAddPours?.From == item.P.Id || Dalamud.Bindings.ImGui.ImGui.IsMouseDown(Dalamud.Bindings.ImGui.ImGuiMouseButton.Left)), ml); } finally { rpArrived = false; }
            }, use == Use.Pour && RpTrack(me.Address) ? scene.PourReach(item.P.Id, target) : null);
            return;
        }
        // (poured into an empty glass: that's the drink's colour from the start - a new colour's a new stand-in, made while there's nothing in it)
        if(use == Use.Pour && scene.Props.TryGetValue(target, out var into) && into.Fill <= .001f) {
            (into.Liquid, into.Strength, into.Wakes) = (item.P.Liquid, item.P.Strength, item.P.Wakes);
            if(rpItems.TryGetValue(target, out var glass)) { into.Fill = .002f; RpLookOf(glass); }
        }
        if(!scene.Start(new Request(me.Address, item.P.Id, use, target, Into: RpHand(side), Ml: ml, Fast: fast, Hold: hold))) { rpSaid = scene.Reason; return; }
        item.Said++;
        if(hold && rpAddPours?.From != item.P.Id) rpHeldOn = item.P.Id;
    }

    /// <summary>One of its buttons pressed - in the window, on its bubble. <paramref name="hand"/>: the one it's in. Which hand it, or what
    /// comes of it, is in after. (Poured, drunk for as long as it's held: RpDo.)</summary>
    private int RpUseIt(RpItem held, Use use, int hand) {
        if(SelfActor() is not { } me) return hand;
        rpSaid = string.Empty;
        if(RpUseMore(held, use, ref hand)) return hand;
        switch(use) {
            case Use.LightUp: RpLight(held); return hand;
            case Use.Puff when held.P.Rig.Kind == "smoke" && !held.P.Lit: RpLightThenPuff(held); return hand;
            case Use.TakeOne:
                if(RpHas(me.Address, 1 - hand) != null) { rpSaid = "另一只手正拿着东西。"; return hand; }
                if(RpTakeOne(me.Address, 1 - hand)) return 1 - hand;
                if(rpSaid.Length == 0) rpSaid = "另一只手正忙。";
                return hand;
            case Use.TakeOut or Use.TakeOff: {
                var phone = phoneUp ? PhoneHandSide : -1;
                var free = RpHeld(me.Address, 1) == null && phone != 1 ? 1 : RpHeld(me.Address, 0) == null && phone != 0 ? 0 : -1;
                if(free < 0) { rpSaid = "两只手都满了。"; return hand; }
                RpDo(held, use, 0, free);
                return free;
            }
            case Use.Uncap or Use.Recap: RpDo(held, use, fast: !RpFreeHand(me.Address, 1 - hand)); return hand;
            // (a mirror in the other hand: looked in, putting on lipstick)
            case Use.Apply: RpDo(held, use, RpHeld(me.Address, 1 - hand) is { } other && other.P.Type == "rp_mirror" && !other.P.Busy ? other.P.Id : 0); return hand;
            default: RpDo(held, use); return hand;
        }
    }

    private void RpStopIt(RpItem held) {
        if(rpMaking?.Glass == held.P.Id) { RpMakingEnd(); return; }
        // (sip after sip of what stands there: this one's finished, the hand stays)
        if(rpBar is { Goes: true } bar && bar.Id == held.P.Id) { bar.Goes = false; return; }
        if(held.Auto) RpAutoSet(held, false);
        rpPuffNext = 0;
        rpScene?.Stop(held.P.Owner, held.P.Id);
    }

    private void RpPoseSet(Prop prop, int pose) {
        if(rpScene?.SetPose(prop.Owner, prop.Id, pose) != true) return;
        if(prop.Rig.Kind == "drink" && pose > 0) prop.AsGripped = null;   // (taken up some other way before: not any more)
        (config.RpPoses ??= new())[prop.Type] = pose;
        Save();
    }

    /// <summary>What's on it, what floats in it with it.</summary>
    private static Top RpTopsOn(Prop p) => p.Tops & ~(Top.Ice | Top.Fluff) | (p.IceOn ? GlassTops.Can(p.Rig) & (Top.Ice | Top.Fluff) : 0);
    /// <summary>All it can have on it, each on or off.</summary>
    private void RpDrawTops(RpItem item) {
        var (can, on) = (GlassTops.Can(item.P.Rig), RpTopsOn(item.P));
        foreach(var (top, word, _) in RpTopNames) {
            if((can & top) == 0) continue;
            var has = (on & top) != 0;
            if(UiToggle(word, ref has)) RpDress(item, top, has);
        }
    }
    /// <summary>What floats in it is marshmallows, not ice.</summary>
    private static bool RpFluffy(Prop p) => (GlassTops.Can(p.Rig) & Top.Fluff) != 0;

    /// <summary>One of yours to be lit: in a hand, in your lips.</summary>
    private RpItem? RpUnlit(nint me) {
        foreach(var one in rpItems.Values) if(one.P is { Rig.Kind: "smoke", Lit: false, Busy: false, Placed: false, Pack: null } && !one.Going && one.P.Owner == me) return one;
        return null;
    }

    /// <summary>The window, at what's in that hand (2: the lips).</summary>
    private void RpShowWindow(int hand) {
        if(rpWindow is not RpPropsWindow window) return;
        window.Show(hand);
        window.IsOpen = true;
    }

    private sealed class RpPropsWindow : CharacterListWindow {
        internal void Show(int which) { hand = which; seek = true; }
        private bool seek = true;                              // (its tab: that of what's in the hand picked)

        private static readonly string[] SideNames = { "左", "右", "嘴唇", "穿戴" };
        private int hand = 1, phoneWas = -1;
        // (as tall as all of it, with little of what's open; the size it has, was given, has been dragged to: 0 - it fits)
        private float allTall, leastTall, tall, given, made;
        private bool anyOpen, resizing, growing;
        private Vector2 at;
        private string mixName = string.Empty;

        public RpPropsWindow(Plugin plugin) : base(plugin, "RP 道具（实验性）###GrabbySlappyRpProps") { }

        public override void OnOpen() => plugin.RpReady();

        /// <summary>As tall as what's in it, never more: folded up it's small and stays so. With a section open it can be made shorter, what's
        /// open scrolling then under its heading - till another's opened or shut: that fits it again.</summary>
        public override void PreDraw() {
            base.PreDraw();
            if(allTall <= 0) return;
            var view = ImGui.GetMainViewport();
            var (width, room) = (WindowWidth(), view.WorkSize.Y);
            var most = MathF.Min(allTall, room);
            var least = anyOpen ? MathF.Min(leastTall, most) : most;
            // (not even that much room - a small screen, a big font: scrolled, all of it)
            Flags = leastTall > room ? Flags & ~(ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) : Flags | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
            ImGui.SetNextWindowSizeConstraints(new Vector2(width, least), new Vector2(width, most));
            if(resizing) return;
            given = made > 0 ? Math.Clamp(made, least, most) : most;
            if(MathF.Abs(given - tall) < .5f) return;
            ImGui.SetNextWindowSize(new Vector2(width, given));
            // (a section opened near the bottom of the screen: up a little, all of it to be seen)
            var end = view.WorkPos.Y + room;
            if(growing && at.X >= view.WorkPos.X && at.X < view.WorkPos.X + view.WorkSize.X && at.Y < end && at.Y + given > end) ImGui.SetNextWindowPos(new Vector2(at.X, MathF.Max(view.WorkPos.Y, end - given)));
            growing = false;
        }

        /// <summary>(What's in it drawn) how tall that makes it, how tall it's been dragged.</summary>
        private void Measured(float listTop, float footerStart, float all, float least) {
            MeasureFooter(listTop, footerStart);
            var rest = listTop + footerHeight - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
            (allTall, leastTall) = (MathF.Ceiling(rest + all), MathF.Ceiling(rest + least));
            (tall, at) = (ImGui.GetWindowSize().Y, ImGui.GetWindowPos());
            if(ImGui.IsMouseDown(ImGuiMouseButton.Left)) { resizing |= anyOpen && MathF.Abs(tall - given) > 1.5f && ImGui.IsWindowFocused(ImGuiFocusedFlags.ChildWindows); return; }
            if(!resizing) return;
            resizing = false;
            made = tall > allTall - 2 ? 0 : tall;
        }

        /// <summary>A section's heading: open or not is kept.</summary>
        private bool Section(string title, FontAwesomeIcon icon, float width, bool usual = false, string? says = null) {
            var kept = plugin.mainConfig.RpSections;
            bool was = kept.GetValueOrDefault(title, usual), open = was;
            PanelFold("##section" + title, says ?? title, icon, ref open, width);
            if(open != was) { kept[title] = open; (growing, made) = (open, 0); plugin.Save(); }
            return open;
        }

        private static void Gap() => ImGui.Dummy(new Vector2(0, .3f * ImGui.GetFontSize()));

        protected override void DrawBody() {
            var p = plugin;
            var config = p.mainConfig;
            if(!config.Enabled) { ImGui.TextDisabled("启用 Slappy 后即可拿取道具。"); return; }
            if(!p.RpReady()) {
                ImGui.TextDisabled(p.rpProblem.Length > 0 ? "无法加载道具，请查看 /xllog。" : "正在准备道具...");
                return;
            }
            if(SelfActor() is not { } me) return;
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var column = ListColumn();
            var width = column * 2 + ImGui.GetStyle().ScrollbarSize + gap * 2;
            var half = (width - gap) / 2;
            var lips = p.RpInMouth(me.Address);
            var worn = p.RpWorn(me.Address);
            if(hand == 2 && lips == null || hand == 3 && worn == null) hand = 1;
            RpItem? InIt() => hand == 3 ? p.RpWorn(me.Address) : hand == 2 ? p.RpInMouth(me.Address) : p.RpHas(me.Address, hand);
            var item = InIt();
            var phoneHand = p.phoneUp ? p.PhoneHandSide : -1;
            // (the phone come into the hand picked here: the other one, where what it held is)
            if(phoneHand != phoneWas) {
                if(phoneHand == hand) { hand = 1 - phoneHand; item = InIt(); }
                phoneWas = phoneHand;
            }

            // ---- the hands
            var spots = 2 + (lips == null ? 0 : 1) + (worn == null ? 0 : 1);
            var big = new Vector2((width - (spots - 1) * gap) / spots, ImGui.GetFrameHeight() * 1.6f);
            for(var spot = 0; spot < spots; spot++) {
                var side = spot == 2 && lips == null ? 3 : spot;
                if(side > 0) ImGui.SameLine();
                var held = side == 3 ? worn : side == 2 ? lips : p.RpHas(me.Address, side);
                if(SettingsWindow.ActionButton(side == 0 ? "##rpleft" : side == 1 ? "##rpright" : side == 2 ? "##rplips" : "##rpworn", spots > 2 ? null : side == 0 ? FontAwesomeIcon.HandPointLeft : FontAwesomeIcon.HandPointRight,
                    $"{SideNames[side]}：{(held != null ? RpName(held.P.Type) : side == phoneHand ? "手机" : "空")}", big, hand == side, PanelAccent, PanelSelection)) { hand = side; seek = true; p.rpSaid = string.Empty; }
                Outline(hand == side);
                if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { if(held != null) p.RpLetGo(held.P.Id); else if(side == phoneHand) p.PutPhoneAway(); }
                if(!ImGui.IsItemHovered()) continue;
                if(side == 2) PluginTip.Show("嘴唇间", null, ("选中", "左键"), ("收起", "右键"));
                else if(side == 3) PluginTip.Show(held?.P.Worn == 3 ? "挂在脖子上" : "搭在肩上", null, ("选中", "左键"), ("收起", "右键"));
                else if(held == null && side == phoneHand) PluginTip.Show(ToyHandNames[side], "这只手正拿着手机。", ("选择这只手", "左键"), ("收起手机", "右键"));
                else if(held == null) PluginTip.Show(ToyHandNames[side], "在下方选择一个道具拿在手里。", ("选择这只手", "左键"));
                else PluginTip.Show(ToyHandNames[side], "拖动手部即可调整位置。", ("选择这只手", "左键"), ("收起", "右键"));
            }

            // ---- the tabs: only those with something on them
            var devTabs = p.IsDev();
            var tabs = Array.FindAll(RpTabs, t => devTabs || Array.Exists(RpGroups, g => g.Tab == t.Tab && Array.Exists(g.Props, one => !RpDevOnly(one.Type))));
            if(seek && InIt() is { } showing) config.RpTab = (int)RpTabOf(showing.P.Type);
            seek = false;
            if(!Array.Exists(tabs, t => (int)t.Tab == config.RpTab)) config.RpTab = (int)tabs[0].Tab;
            for(var i = 0; i < tabs.Length; i++) {
                if(i > 0) ImGui.SameLine();
                var on = (int)tabs[i].Tab == config.RpTab;
                if(PanelChoice(tabs[i].Name, (width - (tabs.Length - 1) * gap) / tabs.Length, on, width > 27 * em ? tabs[i].Icon : null) && !on) { config.RpTab = (int)tabs[i].Tab; p.Save(); }
                PanelOutline(on);
            }
            var tab = (RpTab)config.RpTab;

            var listTop = ImGui.GetCursorPosY();

            // ---- a drink made: the glass for it into the hand, everything in it and on it
            var bar = tab is RpTab.Bar or RpTab.Cafe;
            if(bar && OptionsWindow.ToolButton("调制饮品", FontAwesomeIcon.Blender, width, PanelAccent, hint: "鸡尾酒、咖啡、茶饮、热可可、奶昔、汽水：自动选好对应杯型并倒入原料。")) { p.RpShelfFor(tab == RpTab.Cafe); ImGui.OpenPopup("##rpmake"); }
            if(bar) PanelOutline(false);
            if(PluginTip.BeginPopup("##rpmake")) {
                if(p.RpDrawMenu(em) is { } made) { if(hand >= 2) hand = phoneHand >= 0 ? 1 - phoneHand : p.RpHas(me.Address, 1) == null ? 1 : 0; if(phoneHand != hand) p.RpMakePicked(me.Address, hand, made.R, made.How); }
                PluginTip.EndPopup();
            }

            // ---- the props: every heading there to be seen, whatever's open under them - as much room for them on every tab: that of the one with most
            var dev = p.IsDev();
            var row = ImGui.GetFrameHeight() * 1.14f;
            var between = ImGui.GetStyle().ItemSpacing.Y;
            float Rows(int count) => ((count + 1) / 2) * (row + between) - between;
            // (what's on a tab; how much each open one has; the headings, the button over them, and what's between it all)
            ((RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] Groups, float[] Needs, float Heads) On(RpTab on) {
                var there = Array.FindAll(RpGroups, g => g.Tab == on && (dev || Array.Exists(g.Props, one => !RpDevOnly(one.Type))));
                var each = Array.ConvertAll(there, g => config.RpSections.GetValueOrDefault(g.Title) ? Rows(dev ? g.Props.Length : g.Props.Count(one => !RpDevOnly(one.Type))) : 0);
                return (there, each, there.Length * (1.6f * em + between) + each.Count(n => n > 0) * 2 * between + (on is RpTab.Bar or RpTab.Cafe ? ImGui.GetFrameHeight() + between : 0));
            }
            var (groups, needs, heads) = On(tab);
            float all = 0, least = 0;
            anyOpen = false;
            foreach(var (other, _, _) in tabs) {
                var (_, each, fixed_) = On(other);
                (all, least) = (MathF.Max(all, fixed_ + each.Sum()), MathF.Max(least, fixed_ + each.Sum(n => MathF.Min(n, 2 * row + between))));
                anyOpen |= Array.Exists(each, n => n > 0);
            }
            // (no room for all of it: the longest give way, each scrolled by itself)
            var room = allTall <= 0 ? float.MaxValue : ImGui.GetWindowSize().Y - ImGui.GetStyle().WindowPadding.Y - listTop - heads - (footerHeight - between) + 1;
            var most = float.MaxValue;
            if(needs.Sum() > room) {
                var (left, open) = (room, needs.Where(n => n > 0).OrderBy(n => n).ToList());
                while(open.Count > 0 && open[0] <= left / open.Count) { left -= open[0]; open.RemoveAt(0); }
                most = MathF.Max(open.Count > 0 ? left / open.Count : 0, row);
            }
            for(var which = 0; which < groups.Length; which++) {
                var (_, title, icon, props) = groups[which];
                if(!Section(title, icon, width) || needs[which] <= 0) continue;
                var cut = needs[which] > most + .5f;
                if(ImGui.BeginChild("##of" + title, new Vector2(width, MathF.Min(needs[which], most)), false, cut ? ImGuiWindowFlags.None : ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)) {
                    var size = new Vector2((width - gap - (cut ? ImGui.GetStyle().ScrollbarSize : 0)) / 2, row);
                    var shown = 0;
                    for(var i = 0; i < props.Length; i++) {
                        var (type, name) = props[i];
                        var devOnly = RpDevOnly(type);
                        if(devOnly && !dev) continue;
                        if(shown++ % 2 == 1) ImGui.SameLine();
                        var accent = devOnly ? new Vector4(1, .4f, .4f, 1) : PanelAccent;
                        var here = item?.P.Type == type;
                        var vessel = p.rpRigs!.TryGetValue(type, out var rig) && PropScene.Open(rig);
                        ImGui.BeginDisabled(phoneHand == hand);
                        if(SettingsWindow.ActionButton("##" + type, null, name, size, here || devOnly, accent, devOnly ? Vector4.Lerp(SettingsWindow.ActionBackground, accent, here ? .42f : .16f) : PanelSelection) && p.quickDrag == null) {
                            if(here) p.RpLetGo(item!.P.Id); else Take(type, vessel ? 0f : 1f);
                        }
                        p.QuickDragSource("prop:" + type);
                        PanelOutline(here);
                        var packed = type == "rp_cigarette" && !here;
                        if((vessel || packed) && ImGui.IsItemClicked(ImGuiMouseButton.Right)) Take(type, vessel ? 1f : 0f);
                        ImGui.EndDisabled();
                        if(!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) continue;
                        if(phoneHand == hand) PluginTip.Text("这只手正拿着手机。");
                        else if(vessel) PluginTip.Show(name, null, (here ? "收起" : "拿空杯", "左键"), ("拿满杯", "右键"));
                        else if(packed) PluginTip.Show(name, "另一只手空着时会从烟盒中抽出一根。", ("抽出一根", "左键"), ("直接单拿（不拿烟盒）", "右键"));
                        else PluginTip.Show(name, null, (here ? "收起" : "拿取", "左键"));
                    }
                }
                ImGui.EndChild();
                ImGui.Spacing();
            }
            // (what's under them where it is on every tab: at the window's end)
            if(footerHeight > 0) ImGui.SetCursorPosY(MathF.Max(ImGui.GetCursorPosY(), ImGui.GetWindowSize().Y - ImGui.GetStyle().WindowPadding.Y - (footerHeight - between)));
            var footerStart = ImGui.GetCursorPosY();
            item = InIt();

            // ---- what the one in this hand does
            PanelHeading(item == null ? "动作" : RpName(item.P.Type), FontAwesomeIcon.HandSparkles, width);
            if(item == null) ImGui.TextDisabled("选择一个道具以使用。");
            else Actions(item);

            // ---- the ones put down
            var placed = p.rpItems.Values.Where(i => i.P.Owner == me.Address && i.P.Placed && !i.Test).ToArray();
            if(placed.Length > 0 && Section("Put down", FontAwesomeIcon.ChevronCircleDown, width, true, $"已放下（{placed.Length}）")) {
                // (a bar's worth: the last few, the others scrolled to)
                var many = placed.Length > 5;
                if(many) { Array.Reverse(placed); ImGui.BeginChild("##down", new Vector2(width, 5 * ImGui.GetFrameHeightWithSpacing())); }
                foreach(var down in placed) {
                    ImGui.PushID((int)down.P.Id);
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(down.P.Capacity > 0 ? $"{RpName(down.P.Type)}，{down.P.Fill * 100:0}%" : RpName(down.P.Type));
                    ImGui.SameLine(width - 2 * (ImGui.GetFrameHeight() + gap) + (many ? -ImGui.GetStyle().ScrollbarSize : ImGui.GetStyle().WindowPadding.X));
                    ImGui.BeginDisabled(item != null || down.P.Busy || hand >= 2);
                    if(OptionsWindow.ToolButton("拿起", FontAwesomeIcon.HandHolding, ImGui.GetFrameHeight(), PanelAccent, true, item != null ? "那只手正拿着东西" : "拿起"))
                        p.RpTakeUp(down, hand);
                    ImGui.EndDisabled();
                    ImGui.SameLine();
                    if(OptionsWindow.ToolButton("移除", FontAwesomeIcon.Times, ImGui.GetFrameHeight(), SettingsWindow.Coral, true)) p.RpRemove(down.P.Id);
                    ImGui.PopID();
                }
                if(many) ImGui.EndChild();
            }

            Feeling();

            // ---- (its line's room kept, said or not)
            ImGui.TextDisabled(p.rpMaking != null ? p.RpMakingSays : p.rpSaid.Length > 0 ? p.rpSaid : p.rpPlacing != 0 ? "点击放置位置。滚轮旋转，右键取消。" : " ");
            ImGui.BeginDisabled(!p.rpItems.Values.Any(i => i.P.Owner == me.Address));
            if(OptionsWindow.ToolButton("重置位置", FontAwesomeIcon.Redo, half, PanelAccent, hint: "将这只手恢复到此道具的默认握持位置。") && item != null && config.RpEdits?.Remove($"{RpHoldType(item.P)}:{hand}") == true) p.Save();
            PanelOutline(false);
            ImGui.SameLine();
            if(OptionsWindow.ToolButton("全部收起", FontAwesomeIcon.HandPaper, half, SettingsWindow.Coral)) p.RpPutAway(me.Address);
            PanelOutline(false);
            ImGui.EndDisabled();
            Measured(listTop, footerStart, all, least);

            // What's in it: a colour of its own, one of the ready ones, one you've kept.
            void Colours(Prop prop) {
                PanelLabel("颜色");
                var shown = RpShown(prop.Liquid);
                ImGui.SetNextItemWidth(ImGui.GetFrameHeight());
                if(ImGui.ColorEdit3("##rpcolour", ref shown, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) p.rpScene!.SetColour(prop.Id, RpLinear(shown));
                if(ImGui.IsItemHovered()) PluginTip.Text("自由选择饮品颜色。");
                ImGui.SameLine();
                var room = (width - (ImGui.GetCursorPosX() - ImGui.GetStyle().WindowPadding.X) - gap) / 2;
                if(OptionsWindow.ToolButton("饮品色板", FontAwesomeIcon.Palette, room, PanelAccent, hint: "预设饮品颜色，以及你保存的配方。")) ImGui.OpenPopup("##rpcolours");
                PanelOutline(false);
                ImGui.SameLine();
                if(OptionsWindow.ToolButton("保存配方", FontAwesomeIcon.Save, room, PanelAccent, hint: "将当前颜色与酒精度保存为你的自定义饮品。")) { mixName = string.Empty; ImGui.OpenPopup("##rpkeep"); }
                PanelOutline(false);
                if(PluginTip.BeginPopup("##rpcolours")) {
                    var n = 0;
                    foreach(var (name, colour) in RpColours) {
                        if(n++ % 6 != 0) ImGui.SameLine();
                        if(ImGui.ColorButton("##" + name, new Vector4(colour, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(1.6f * em))) p.rpScene!.SetColour(prop.Id, RpLinear(colour));
                        if(ImGui.IsItemHovered()) PluginTip.Text(name);
                    }
                    RpKeptMix? gone = null;
                    foreach(var kept in p.mainConfig.RpMixes) {
                        ImGui.PushID(kept.Name);
                        ImGui.ColorButton("##of", new Vector4(kept.Colour, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(1.2f * em));
                        ImGui.SameLine();
                        if(ImGui.Selectable(kept.Name)) { p.rpScene!.SetColour(prop.Id, RpLinear(kept.Colour)); p.rpScene.SetStrength(prop.Id, kept.Strength, kept.Wakes); }
                        if(ImGui.IsItemHovered()) PluginTip.Show(kept.Name, FormattableString.Invariant($"{kept.Strength * 100:0.#}% 酒精"), ("使用", "左键"), ("删除", "右键"));
                        if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) gone = kept;
                        ImGui.PopID();
                    }
                    if(gone != null) { p.mainConfig.RpMixes.Remove(gone); p.Save(); }
                    PluginTip.EndPopup();
                }
                if(PluginTip.BeginPopup("##rpkeep")) {
                    ImGui.SetNextItemWidth(12 * em);
                    var done = ImGui.InputTextWithHint("##name", "名称", ref mixName, 32, ImGuiInputTextFlags.EnterReturnsTrue);
                    ImGui.SameLine();
                    done |= ImGui.Button("保存");
                    if(done && mixName.Trim().Length > 0) {
                        p.mainConfig.RpMixes.RemoveAll(m => m.Name == mixName.Trim());
                        if(p.mainConfig.RpMixes.Count < 40) p.mainConfig.RpMixes.Add(new RpKeptMix { Name = mixName.Trim(), Colour = shown, Strength = prop.Strength, Wakes = prop.Wakes });
                        p.Save();
                        ImGui.CloseCurrentPopup();
                    }
                    PluginTip.EndPopup();
                }
            }

            // A bag: where it is, its four colours.
            void Bag(RpItem held) {
                var prop = held.P;
                Gap();
                var wrist = RpOnWrist(prop);
                if(prop.Worn == 0) for(var i = 0; i < PropScene.BagPoses(prop.Rig); i++) {
                    var (name, icon, tip) = i switch {
                        0 => ("手提", FontAwesomeIcon.HandHolding, wrist ? "平托在手指上。" : "自然垂在身侧。"),
                        1 => wrist ? ("挂在手腕", FontAwesomeIcon.ShoppingBag, "套在手腕上，手部可自由展示。") : ("挽在臂弯", FontAwesomeIcon.ShoppingBag, "抬起小臂，将包挽在臂弯处。"),
                        2 => ("搭在肩后", FontAwesomeIcon.LevelUpAlt, "手抬至肩头，将包搭在背后。"),
                        _ => ("手扶肩带", FontAwesomeIcon.GripLines, "背在肩上并手扶肩带；使用「搭在肩上」可解放双手。"),
                    };
                    if(i % 2 == 1) ImGui.SameLine();
                    if(PanelChoice(name, half, prop.Pose == i, icon)) p.RpPoseSet(prop, i);
                    PanelOutline(prop.Pose == i);
                    if(ImGui.IsItemHovered()) PluginTip.Text(tip);
                }
                Dyes(held, RpDyeNames, RpDyeSets);
            }

            // A dumbbell, a fan, a towel, a book, bubbles: how it's held, its four colours.
            void Gym(RpItem held) {
                var prop = held.P;
                var (poses, tips, dyes, sets) = RpShelfWords(prop.Type) ?? RpPlayWords(prop.Type) ?? RpGymWords(prop.Rig.Kind);
                Gap();
                if(prop.Worn == 0) for(var i = 0; i < poses.Length; i++) {
                    if(i > 0) ImGui.SameLine();
                    if(PanelChoice(poses[i], (width - (poses.Length - 1) * gap) / poses.Length, prop.Pose == i)) p.RpPoseSet(prop, i);
                    PanelOutline(prop.Pose == i);
                    if(ImGui.IsItemHovered()) PluginTip.Text(tips[i]);
                }
                Dyes(held, dyes, sets);
            }

            // (where in the lips: its left the left of them)
            void InLips(Prop prop) {
                var aside = -prop.Lips * 100;
                var set = false;
                var said = MathF.Abs(aside) < .5f ? "0" : FormattableString.Invariant($"{MathF.Abs(aside):0} {(aside < 0 ? "偏左" : "偏右")}");
                if(PanelSlider("嘴唇位置", ref aside, -100, 100, 0, said, "叼在嘴唇上的位置：0 为居中，可按喜好向左或向右偏移。", width, ref set)) {
                    if(MathF.Abs(aside) < 3) aside = 0;
                    p.rpScene!.SetLips(prop.Owner, prop.Id, -aside / 100);
                    if(prop.Rig.Kind == "sweet") p.config.RpLollyAt = prop.Lips; else p.config.RpLipAt = prop.Lips;
                }
                if(set) p.Save();
            }

            // A pistol: how it's held, its four colours.
            void Pistol(RpItem held) {
                var prop = held.P;
                Gap();
                for(var i = 0; i < RpPistolPoses.Length; i++) {
                    if(i % 2 == 1) ImGui.SameLine();
                    if(PanelChoice(RpPistolPoses[i], half, prop.Pose == i)) p.RpPoseSet(prop, i);
                    PanelOutline(prop.Pose == i);
                    if(ImGui.IsItemHovered()) PluginTip.Text(RpPistolPoseTips[i]);
                }
                Dyes(held, RpPistolDyes, RpPistolSets);
            }

            void Dyes(RpItem held, string[] names, (string Name, string Dyes)[] sets) {
                var prop = held.P;
                Gap();
                PanelLabel("配色");
                var dyes = RpDyesOf(held);
                for(var zone = 0; zone < names.Length; zone++) {   // (as many as it has: the rest of the four go unused)
                    if(zone > 0) ImGui.SameLine();
                    var shown = RpDyeAt(dyes, zone);
                    ImGui.SetNextItemWidth(ImGui.GetFrameHeight());
                    if(ImGui.ColorEdit3("##rpdye" + zone, ref shown, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) p.RpDye(held, RpDyeWith(dyes, zone, shown));
                    if(ImGui.IsItemDeactivatedAfterEdit()) p.Save();
                    if(ImGui.IsItemHovered()) PluginTip.Text(names[zone]);
                }
                ImGui.SameLine();
                if(OptionsWindow.ToolButton("预设配色", FontAwesomeIcon.Palette, width - (ImGui.GetCursorPosX() - ImGui.GetStyle().WindowPadding.X), PanelAccent, hint: "搭配好的预设配色，或恢复默认外观。")) ImGui.OpenPopup("##rpdyes");
                PanelOutline(false);
                if(!PluginTip.BeginPopup("##rpdyes")) return;
                bool Set(string name, string of) {
                    ImGui.PushID(name);
                    for(var zone = 0; zone < names.Length; zone++) {
                        ImGui.ColorButton("##z" + zone, new Vector4(RpDyeAt(of, zone), 1), ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoDragDrop, new Vector2(1.1f * em));
                        ImGui.SameLine(0, zone < names.Length - 1 ? 1 : gap);
                    }
                    var picked = ImGui.Selectable(name, dyes == of);
                    ImGui.PopID();
                    return picked;
                }
                if(Set("默认配色", string.Concat(prop.Rig.Zones))) { p.RpDye(held, string.Concat(prop.Rig.Zones)); p.Save(); }
                foreach(var (name, of) in sets) if(Set(name, of)) { p.RpDye(held, of); p.Save(); }
                PluginTip.EndPopup();
            }

            // How it's gone to your head: by what you drink and smoke.
            void Feeling() {
                if(!Section("Drunk and high", FontAwesomeIcon.Dizzy, width, true, "醉酒与微醺")) return;
                ImGui.TextDisabled(p.CaffeineFeels());
                if(OptionsWindow.ToolButton("解酒", FontAwesomeIcon.Tint, half, PanelAccent, hint: "拿一瓶矿泉水，喝几口即可快速醒酒。")) SoberUp();
                PanelOutline(false);
                ImGui.SameLine();
                if(OptionsWindow.ToolButton("效果设置", FontAwesomeIcon.SlidersH, half, PanelAccent, hint: "设置对你自身与画面的影响。")) ImGui.OpenPopup("##rpeffects");
                PanelOutline(false);
                if(!PluginTip.BeginPopup("##rpeffects")) return;
                var save = false;
                var wide = 22 * em;
                var speed = p.mainConfig.RpHead * 100;
                if(PanelSlider("上头速度", ref speed, 0, 300, 100, speed <= .5f ? "从不上头" : "%.0f%%", "酒精起效的快慢。设为 0 则千杯不醉。", wide, ref save)) p.mainConfig.RpHead = speed <= .5f ? 0 : speed / 100;
                var wears = p.mainConfig.RpWears;
                if(PanelSlider("消退速度", ref wears, 0, 4, 1, wears <= .02f ? "永不消退" : "%.1fx", "醒酒的快慢。1.0x 约一刻钟消退一杯的量。", wide, ref save)) p.mainConfig.RpWears = wears <= .02f ? 0 : wears;
                Gap();
                var seen = p.mainConfig.RpScreenDrunk * 100;
                if(PanelSlider("醉酒画面效果", ref seen, 0, 100, 100, seen < .5f ? "关闭" : "%.0f%%", "仅影响你自己的屏幕。过场动画、PvP 及副本外战斗中自动关闭。", wide, ref save)) p.mainConfig.RpScreenDrunk = seen / 100;
                seen = p.mainConfig.RpScreenHigh * 100;
                if(PanelSlider("微醺迷离画面", ref seen, 0, 100, 100, seen < .5f ? "关闭" : "%.0f%%", "仅影响你自己的屏幕。过场动画、PvP 及副本外战斗中自动关闭。", wide, ref save)) p.mainConfig.RpScreenHigh = seen / 100;
                p.CaffeineSettings(wide, em, ref save);
                ImGui.BeginDisabled(p.mainConfig.RpScreenDrunk <= 0 && p.mainConfig.RpScreenHigh <= 0 && p.mainConfig.RpScreenCaffeine <= 0 && (!p.mainConfig.RpEarsOn || p.mainConfig.RpEars <= 0));
                save |= UiToggle("减弱画面晃动", ref p.mainConfig.RpScreenCalm);
                ImGui.EndDisabled();
                if(ImGui.IsItemHovered()) PluginTip.Text("只保留色调与模糊：不会晕眩、重影或拖尾，声音也不会摇晃起伏。");
                Gap();
                save |= UiToggle("醉酒听觉效果", ref p.mainConfig.RpEarsOn);
                if(ImGui.IsItemHovered()) PluginTip.Text("醉酒或抽嗨时，声音会变得发闷、摇晃并带回声。仅你自己能听到。");
                ImGui.BeginDisabled(!p.mainConfig.RpEarsOn);
                var heard = p.mainConfig.RpEars * 100;
                if(PanelSlider("听觉效果强度", ref heard, 5, 100, 100, "%.0f%%", "调整听觉失真的明显程度。", wide, ref save)) p.mainConfig.RpEars = heard / 100;
                save |= UiToggle("同时影响游戏声音", ref p.mainConfig.RpEarsAll);
                ImGui.EndDisabled();
                if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text("包括音乐、脚步与语音。若醉酒时游戏发生崩溃，请关闭此项。");
                Gap();
                save |= UiToggle("过量晕倒", ref p.mainConfig.RpPassOut);
                if(ImGui.IsItemHovered()) PluginTip.Text("喝得太醉时会晕倒一分钟，随后点击气泡即可起身。");
                ImGui.BeginDisabled(!p.mainConfig.RpPassOut);
                var dark = p.mainConfig.RpScreenOut * 100;
                if(PanelSlider("晕倒黑屏强度", ref dark, 0, 100, 100, dark < .5f ? "关闭" : "%.0f%%", "晕倒时画面变暗与模糊的程度。", wide, ref save)) p.mainConfig.RpScreenOut = dark / 100;
                ImGui.EndDisabled();
                Gap();
                save |= UiToggle("身体摇晃与眼神迷离", ref p.mainConfig.RpTipsyBody);
                if(ImGui.IsItemHovered()) PluginTip.Text("配对玩家也能看到。");
                save |= UiToggle("咖啡因手抖与抖腿", ref p.mainConfig.RpCaffeineBody);
                if(ImGui.IsItemHovered()) PluginTip.Text("双手发抖、膝盖停不下来。配对玩家也能看到。");
                ImGui.BeginDisabled(!p.mainConfig.RpTipsyBody);
                save |= UiToggle("醉酒步态", ref p.mainConfig.RpTipsyWalk);
                ImGui.EndDisabled();
                if(ImGui.IsItemHovered()) PluginTip.Text("仅影响外观表现，不会偏离你的实际移动方向。");
                Gap();
                save |= UiToggle("允许配对玩家拿取我放下的道具", ref p.mainConfig.RpShare);
                save |= UiToggle("允许配对玩家帮我点烟与倒酒", ref p.mainConfig.RpLetIn);
                if(ImGui.IsItemHovered()) PluginTip.Text("帮点燃你手中的烟，或往你拿着的杯子里添酒。");
                save |= UiToggle("接住朝我扔来的球", ref p.mainConfig.RpCatch);
                save |= p.RpFedChoice();
                if(save) p.Save();
                PluginTip.EndPopup();
            }

            // Water: into a hand that's free, to be drunk.
            void SoberUp() {
                if(p.rpItems.Values.FirstOrDefault(i => i.P.Owner == me.Address && !i.Going && i.P is { Type: "rp_water", Side: not null } && i.P.Ml > 1) is { } had) { hand = RpSide(had.P.Side!.Value); p.rpSaid = "你手里已经有水了，喝下去吧。"; return; }
                var to = hand < 2 && p.RpFreeHand(me.Address, hand) ? hand : p.RpFreeHand(me.Address, 1) ? 1 : p.RpFreeHand(me.Address, 0) ? 0 : -1;
                if(to < 0) { p.rpSaid = "两只手都满了，需要空出一只手拿水。"; return; }
                if(p.RpEquip(me.Address, to, "rp_water", 1, out p.rpSaid) == null) return;
                (hand, p.rpSaid) = (to, "喝下去吧，喝几口水就能醒酒。");
            }

            void Take(string type, float fill) {
                if(hand >= 2) hand = phoneHand >= 0 ? 1 - phoneHand : p.RpHas(me.Address, 1) == null ? 1 : 0;
                if(p.toyInHand[hand] >= 0) p.toyInHand[hand] = -1;   // (one thing in a hand)
                if(type == "rp_cigarette" && fill > 0 && p.RpTakeOne(me.Address, hand)) return;
                if(p.rpRigs?.TryGetValue(type, out var stands) == true && PropScene.Fixture(stands.Kind)) { p.RpSetUp(type); return; }
                p.RpEquip(me.Address, hand, type, fill, out p.rpSaid);
            }

            // The button just drawn: at its right end, one of its own for puffing on by itself. True: the mouse is on that.
            bool Loop(RpItem held, bool pressed) {
                Vector2 low = ImGui.GetItemRectMin(), high = ImGui.GetItemRectMax();
                var tall = high.Y - low.Y;
                var from = new Vector2(high.X - tall, low.Y);
                var over = ImGui.IsItemHovered() && ImGui.IsMouseHoveringRect(from, high);
                var draw = ImGui.GetWindowDrawList();
                if(over || held.Auto) draw.AddRectFilled(from + new Vector2(2), high - new Vector2(2), ImGui.GetColorU32(held.Auto ? PanelAccent with { W = over ? .42f : .30f } : new Vector4(1, 1, 1, .12f)), tall * .18f);
                SettingsWindow.IconText(draw, (from + high) / 2, FontAwesomeIcon.SyncAlt, held.Auto ? new Vector4(1) : new Vector4(1, 1, 1, over ? .9f : .45f), .72f);
                if(!over) return false;
                if(pressed) { if(held.Auto) p.RpAutoSet(held, false); else p.RpAutoStart(held); }
                PluginTip.Text(held.Auto ? "自动抽吸已开启，点击停止。" : "自动抽吸：自动以自然节奏间歇抽吸。");
                return true;
            }

            void Actions(RpItem held) {
                var scene = p.rpScene!;
                var prop = held.P;
                var third = (width - 2 * gap) / 3;
                var n = 0;
                void Next() { if(n++ % 3 != 0) ImGui.SameLine(); }
                // (a lighter: the one in your other hand or lips that it can light)
                var unlit = p.RpLighterReady(held) ? p.RpUnlit(me.Address) : null;
                if(p.rpMaking?.Glass == prop.Id) {
                    if(SettingsWindow.ActionButton("##rpstop", FontAwesomeIcon.Stop, "停止调制", new Vector2(width, ImGui.GetFrameHeight() * 1.14f), true, SettingsWindow.Coral, Vector4.Lerp(SettingsWindow.ActionBackground, SettingsWindow.Coral, .3f))) p.RpMakingEnd();
                    if(ImGui.IsItemHovered()) PluginTip.Text("已倒入杯中的部分会保留。");
                } else if(scene.Doing(prop.Id) is { } doing) {
                    var (name, icon, _) = RpUse(doing.Action);
                    if(unlit != null) {
                        if(PanelChoice("点燃" + RpName(unlit.P.Type), half, true, FontAwesomeIcon.Smoking)) p.RpDo(unlit, Use.LightUp, prop.Id);
                        PanelOutline(true);
                        if(ImGui.IsItemHovered()) PluginTip.Text("用当前燃烧的火焰点燃。");
                        ImGui.SameLine();
                    }
                    if(SettingsWindow.ActionButton("##rpstop", FontAwesomeIcon.Stop, "停止", new Vector2(unlit != null ? half : width, ImGui.GetFrameHeight() * 1.14f), true, SettingsWindow.Coral, Vector4.Lerp(SettingsWindow.ActionBackground, SettingsWindow.Coral, .42f)))
                        p.RpStopIt(held);
                    if(ImGui.IsItemHovered()) PluginTip.Action(held.Auto ? "停止（同时关闭自动抽吸）" : "停止：" + name);
                } else {
                    foreach(var use in PropScene.Actions(prop)) {
                        if(prop.Pack != null) continue;      // (about to be taken out of its pack)
                        if(use is Use.Interview or Use.Film or Use.Photo) continue;   // (someone else's face: not yet. The camera: only to be held)
                        if(prop.Rig.Kind == "drink" && use is Use.Stir or Use.Dress or Use.Sip) continue;   // (further down; a sip: a click on Drink)
                        Next();
                        var (name, icon, tip) = RpUse(use);
                        var next = use == Use.LightUp && held.Fresh;   // (just out of its pack: that's what's next)
                        var chosen = PanelChoice(name, third, next, icon);
                        // (held down for as long as you want more: begun as it's pressed)
                        var holds = use is Use.Finish or Use.Pour;
                        var sip = use == Use.Finish && chosen;       // (let go of before it was held: just the one)
                        if(use == Use.Finish) chosen = ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left) && ImGui.GetIO().MouseDownDuration[0] > .25f;
                        else if(holds) chosen = ImGui.IsItemActivated();
                        if(sip && !chosen) p.RpDo(held, Use.Sip);
                        var fast = holds && ImGui.GetIO().KeyShift;
                        var loop = use == Use.Puff && Loop(held, chosen);
                        // (held down: drawn on till it's let go of)
                        if(use == Use.Puff && !loop && ImGui.IsItemActive() && RpMouseDown && ImGui.GetIO().MouseDownDuration[0] > .25f) p.RpPuffHeld(held, hand);
                        if(chosen && !loop) {
                            if(use == Use.Finish) p.RpDo(held, use, fast: fast, hold: true);
                            else if(use != Use.Pour) hand = p.RpUseIt(held, use, hand);
                            else {
                                var into = scene.PourTargets(me.Address, prop.Id).ToArray();
                                if(into.Length == 1) p.RpDo(held, use, into[0].Id, fast: fast, hold: true);
                                else if(into.Length == 0) p.rpSaid = RpPutsDown ? "请在另一只手拿一个未满的敞口杯，或在伸手可及处放一个。" : "请在另一只手拿一个未满的敞口杯。";
                                else ImGui.OpenPopup("##rpinto");
                            }
                        }
                        PanelOutline(next);
                        if(ImGui.IsItemHovered() && !loop) PluginTip.Text(use == Use.Puff && prop.Rig.Kind == "smoke" && !prop.Lit ? "如果另一只手空着，会先用打火机点燃。" : tip);
                    }
                    if(PluginTip.BeginPopup("##rpinto")) {
                        foreach(var glass in scene.PourTargets(me.Address, prop.Id).ToArray())
                            if(ImGui.Selectable($"{RpName(glass.Type)}，{glass.Fill * 100:0}%（{(glass.Side is { } at ? ToyHandNames[RpSide(at)] : "已放下")}）##{glass.Id}")) p.RpDo(held, Use.Pour, glass.Id);
                        PluginTip.EndPopup();
                    }
                    if(RpPutsDown && prop.Rig.Kind is not ("rope" or "hose") && !prop.Mouth && prop.Worn == 0) {
                        Next();
                        if(PanelChoice("放下", third, p.rpPlacing == prop.Id, FontAwesomeIcon.ChevronCircleDown)) { p.rpPlacing = p.rpPlacing == prop.Id ? 0 : prop.Id; p.rpPlaceYaw = 0; p.rpSaid = string.Empty; }
                        PanelOutline(p.rpPlacing == prop.Id);
                        if(ImGui.IsItemHovered()) PluginTip.Text("放到附近的桌子、吧台或地面上。");
                    }
                    // (somebody near: for them)
                    foreach(var (forThem, says, sign, tap, held_) in p.RpForThem(held)) {
                        Next();
                        var pressed = PanelChoice(forThem, third, false, sign);
                        if(held_ != null ? ImGui.IsItemActivated() : pressed) (held_ ?? tap)!();
                        PanelOutline(false);
                        if(ImGui.IsItemHovered()) PluginTip.Text(says);
                    }
                    if(prop.Rig.Kind == "smoke" && prop.Lit && !prop.Mouth) {
                        Next();
                        if(PanelChoice("搁在缸沿", third, false, FontAwesomeIcon.ChevronCircleDown)) p.RpUseIt(held, Use.RestOn, hand);
                        PanelOutline(false);
                        if(ImGui.IsItemHovered()) PluginTip.Text(RpUse(Use.RestOn).Tip);
                    }
                    if(held.Auto) {
                        Gap();
                        var often = p.config.RpPuffs * 100;
                        var done = false;
                        if(PanelSlider("抽吸频率", ref often, 40, 250, 100, "%.0f%%", "自动抽吸频率。真实吸烟节奏大约在 50% 左右。", width, ref done)) p.config.RpPuffs = often / 100;
                        if(done) p.Save();
                        n = 0;
                    }
                    if(prop.Rig.Kind == "purse") Bag(held);
                    if(prop.Rig.Kind == "pistol") Pistol(held);
                    if(prop.Rig.Kind is "vape" or "bong" && prop.Rig.Zones.Length == 4) { var (parts, looks) = RpGlassWords(prop.Type); Dyes(held, parts, looks); }
                    if(PropScene.Gym(prop) || prop.Type == "rp_lolly") Gym(held);
                    if(prop.Rig.Kind == "sweet" && prop.Lipping) { Gap(); InLips(prop); }
                    if(PropScene.BurnsDown(prop) && !prop.Mouth) {
                        Next();
                        if(PanelChoice("瞄准弹丢", third, p.rpAims == prop.Id, FontAwesomeIcon.Crosshairs)) p.RpAimToss(held);
                        PanelOutline(p.rpAims == prop.Id);
                        if(ImGui.IsItemHovered()) PluginTip.Text("用鼠标选择弹丢落点。");
                    }
                    // (a glass: how it's held)
                    if(prop.Rig.Kind == "drink" && TopHold.Of(prop.Type, prop.Rig) != null) {
                        Gap();
                        var each = (width - 2 * gap) / 3;
                        ImGui.BeginDisabled(prop.ByStraw);
                        for(var i = 0; i < 3; i++) {
                            if(i > 0) ImGui.SameLine();
                            if(PanelChoice(RpTopNames_[i], each, prop.Pose == i)) p.RpPoseSet(prop, i);
                            PanelOutline(prop.Pose == i);
                            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(prop.ByStraw ? "插着吸管时不可用。" : RpTopTips[i]);
                        }
                        ImGui.EndDisabled();
                    }
                    if(prop.Rig.Kind == "smoke") {
                        if(prop.Lit) {
                            Next();
                            if(PanelChoice("熄灭", third, false, FontAwesomeIcon.FireExtinguisher)) scene.SetLit(me.Address, prop.Id, false);
                            PanelOutline(false);
                        }
                        Gap();
                        if(!prop.Mouth) {
                            // (how it's held)
                            var each = (width - (RpPoseOrder.Length - 1) * gap) / RpPoseOrder.Length;
                            foreach(var i in RpPoseOrder) {
                                if(i > 0) ImGui.SameLine();
                                if(PanelChoice(RpPoseNames[i], each, prop.Pose == i)) p.RpPoseSet(prop, i);
                                PanelOutline(prop.Pose == i);
                                if(ImGui.IsItemHovered()) PluginTip.Text(RpPoseTips[i]);
                            }
                        }
                        InLips(prop);
                        if(PropScene.BurnsDown(prop)) p.RpBurnSettings(width, gap);
                    }
                    if(unlit != null) {
                        Next();
                        if(PanelChoice("点燃" + RpName(unlit.P.Type), third * 1.5f, false, FontAwesomeIcon.Smoking)) p.RpDo(unlit, Use.LightUp, prop.Id);
                        PanelOutline(false);
                    }
                    // (what it can have in it and on it: ice, a straw, all of it)
                    if(GlassTops.Can(prop.Rig) != 0) {
                        Next();
                        var any = RpTopsOn(prop) != 0;
                        if(PanelChoice("配料", third, any, FontAwesomeIcon.Lemon)) ImGui.OpenPopup("##rptops");
                        PanelOutline(any);
                        if(ImGui.IsItemHovered()) PluginTip.Text("冰块、吸管、奶油、果片等：另一只手会为你加上。");
                        if(PluginTip.BeginPopup("##rptops")) { p.RpDrawTops(held); PluginTip.EndPopup(); }
                    }
                    // (nothing's poured into a bottle)
                    if(PropScene.PoursOut(prop.Rig) && !prop.Rig.Can && prop.Fill < .98f) {
                        Next();
                        if(PanelChoice("装满", third, false, FontAwesomeIcon.Fill)) scene.Stock(me.Address, prop.Id, prop.Capacity, prop.Liquid);
                        PanelOutline(false);
                    }
                    if(prop.Rig.Kind == "drink" && prop.Rig.Cap.Length == 0 && prop.Rig.Spout.Length == 0 && !prop.Rig.Can) {
                        Next();
                        if(PanelChoice("加料", third, false, FontAwesomeIcon.EyeDropper)) ImGui.OpenPopup("##rpadd");
                        PanelOutline(false);
                        if(ImGui.IsItemHovered()) PluginTip.Text("吧台或厨房里的任意原料：另一只手会倒入杯中。按住越久倒得越多。");
                        if(PluginTip.BeginPopup("##rpadd")) { if(p.RpDrawAdd(em, out var slowly) is { } thing) p.RpAdd(held, thing, slowly); PluginTip.EndPopup(); }
                        if(prop.Fill > 0) {
                            Next();
                            if(PanelChoice("搅拌", third, false, FontAwesomeIcon.UtensilSpoon)) p.RpStir(held);
                            PanelOutline(false);
                        }
                    }
                    if(prop.Type == "rp_highball") {
                        Next();
                        if(PanelChoice("气泡", third, prop.Fizzy, FontAwesomeIcon.Soap)) scene.SetFizz(me.Address, prop.Id, !prop.Fizzy);
                        PanelOutline(prop.Fizzy);
                        if(ImGui.IsItemHovered()) PluginTip.Text("杯中带有气泡效果。");
                    }
                }
                if(p.RpTumbles(prop)) p.RpBreakSettings(width, prop.Rig.Bits.Length > 0);
                if(prop.Capacity <= 0) return;
                if(prop.Rig.Kind == "drink") {
                    // (what it is, apart from what's done with it)
                    Gap();
                    if(!prop.Rig.Can) Colours(prop);
                    // (how much, how strong: by what's poured into it)
                    ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
                    ImGui.TextUnformatted(prop.Fill <= .001f ? "空杯" : (prop.Strength < .005f ? FormattableString.Invariant($"液量 {prop.Fill * 100:0}%，无酒精") : FormattableString.Invariant($"液量 {prop.Fill * 100:0}%，{RpStrength.Name(prop.Strength)}，{prop.Strength * 100:0.#}% 酒精")) + (prop.Wakes * prop.Ml < 1 ? string.Empty : FormattableString.Invariant($"，{prop.Wakes * prop.Ml:0} 毫克咖啡因")));
                    ImGui.PopStyleColor();
                }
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
        RpShoutsDrawn();
        RpCountDrawn();
        if(RpTossAims() || RpThrowAims() || RpTheirsHover()) RpPlacedNone(); else RpPlacedHover();
        if(rpEditDirty && rpDrag < 0 && elbowDrag == null) { rpEditDirty = false; Save(); }
        // (being put down: from the bubble too, the window shut)
        if(rpPlacing != 0 && !GameGui.GameUiHidden && SelfActor() is { } placer) { rpDrag = -1; RpPlaceClick(placer.Address); return; }
        if(rpPlacing == 0 && rpSliding == 0 && Environment.TickCount64 - leanLooks > 200) DropSurface();
        if(rpWindow is not { IsOpen: true } || GameGui.GameUiHidden || SelfActor() is not { } me || !Root(me.Address, out var rootAt, out var rootTurn, out var rootScale)) { rpDrag = -1; rpPlacing = 0; if(rpPlacedOn == 0 && rpSliding == 0 && Environment.TickCount64 - rpGrabPlaceAt > 120) DropRpGhost(); return; }
        if(rpGhostFrame != null && rpPlacedOn == 0 && rpSliding == 0 && Environment.TickCount64 - rpGrabPlaceAt > 120) DropRpGhost();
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
        ImGui.SetNextWindowPos((own && (mine || over) ? io.MousePos : screen) - new Vector2(radius), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(radius * 2), ImGuiCond.Always);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool hovered = false, changed = false;
        if(ImGui.Begin($"##{of}hand{side}", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollWithMouse)) {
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
