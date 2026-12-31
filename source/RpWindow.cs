using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using SlappyProps;
using static GrabbySlappy.HeldThings;
using static GrabbySlappy.PropDyes;

namespace GrabbySlappy;

internal static partial class PropNames {
    // (which of its tabs each is on: RpTabs)
    internal enum RpTab { Bar, Cafe, Snacks, Smokes, More = 5 }   // (4 was the gifts': the numbers are kept in the settings)
    internal static readonly (RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] RpGroups = [
        (RpTab.Bar, "酒杯", FontAwesomeIcon.GlassMartini, new[] { ("rp_rocks", "威士忌"), ("rp_shot", "烈酒杯"), ("rp_highball", "高球杯"), ("rp_martini", "马提尼杯"), ("rp_coupe", "碟形香槟杯"), ("rp_wine", "红酒杯"), ("rp_soda", "长饮杯") }),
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
        (RpTab.More, "运动与游戏", FontAwesomeIcon.BasketballBall, new[] { ("rp_basketball", "篮球"), ("rp_hoop", "篮筐"), ("rp_volleyball", "排球"), ("rp_dart", "飞镖"), ("rp_dartboard", "飞镖靶"), ("rp_race_mountain", "弹珠峡谷"), ("rp_chess", "国际象棋"), ("rp_cardtable", "德州扑克"), ("rp_roulette", "轮盘"), ("rp_pooltable", "台球桌") }),
        (RpTab.More, "烟花", FontAwesomeIcon.Star, new[] { ("rp_sparkler", "仙女棒"), ("rp_rocket", "冲天炮"), ("rp_cake", "礼花筒") }),
        (RpTab.More, "健身", FontAwesomeIcon.Dumbbell, new[] { ("rp_dumbbell", "哑铃"), ("rp_towel", "毛巾") }),
        (RpTab.More, "小物件", FontAwesomeIcon.Magic, new[] { ("rp_lipstick", "口红"), ("rp_fan", "折扇"), ("rp_bubbles", "肥皂泡泡"), ("rp_pistol", "手枪") }),
        (RpTab.Bar, "大酒杯", FontAwesomeIcon.Beer, [("rp_tankard", "锡制大酒杯"), ("rp_woodmug", "木制大酒杯")]),
        (RpTab.Snacks, "餐桌与厨具", FontAwesomeIcon.Utensils, [("rp_pot", "汤锅"), ("rp_ladle", "汤勺"), ("rp_bowl", "碗"), ("rp_noodles", "杯面"), ("rp_cake_choc", "巧克力蛋糕"), ("rp_cake_berry", "莓果蛋糕"), ("rp_cake_lemon", "柠檬蛋糕"), ("rp_fork", "叉子"), ("rp_soupspoon", "勺子"), ("rp_chopsticks", "筷子"), ("rp_plate", "餐盘"), ("rp_tray_round", "银托盘"), ("rp_tray_wood", "木托盘")]),
        (RpTab.Snacks, "果蔬与炸物", FontAwesomeIcon.Carrot, [("rp_tomato", "番茄"), ("rp_carrot", "胡萝卜"), ("rp_nuggets", "鸡块")]),
        (RpTab.More, "户外", FontAwesomeIcon.Bicycle, [("rp_bike", "自行车"), ("rp_skateboard", "滑板"), ("rp_scooter", "电动滑板车"), ("rp_grill", "烧烤架"), ("rp_spatula", "锅铲")]),
        (RpTab.More, "泳池与桑拿", FontAwesomeIcon.SwimmingPool, [("rp_pool_oval", "椭圆泳池"), ("rp_hottub", "温泉浴桶"), ("rp_jacuzzi", "按摩浴缸"), ("rp_sauna", "桑拿房"), ("rp_ring", "游泳圈"), ("rp_float_donut", "甜甜圈泳圈"), ("rp_float_duck", "小黄鸭泳圈"), ("rp_float_flamingo", "火烈鸟泳圈"), ("rp_float_mattress", "充气浮床"), ("rp_float_lounger", "水上躺椅"), ("rp_float_island", "双人浮岛"), ("rp_float_tray", "水上浮盘"), ("rp_sun_lounger", "日光躺椅"), ("rp_parasol", "遮阳伞")]),
        (RpTab.More, "露营与餐桌", FontAwesomeIcon.Fire, [("rp_campfire", "篝火"), ("rp_log_seat", "原木座"), ("rp_camp_chair", "露营椅"), ("rp_string_lights", "灯串"), ("rp_dining_table", "餐桌"), ("rp_dining_cloth", "桌布餐桌")]),
        (RpTab.More, "投掷玩物", FontAwesomeIcon.Snowflake, [("rp_snowball", "雪球"), ("rp_tennisball", "网球")]),
        (RpTab.More, "浪漫氛围", FontAwesomeIcon.Heart, [("rp_candle", "蜡烛"), ("rp_candles", "三支蜡烛"), ("rp_partyballoon", "派对气球"), ("rp_heartballoon", "爱心气球")]),
        (RpTab.More, "办公与拍摄", FontAwesomeIcon.Laptop, [("rp_laptop", "笔记本电脑"), ("rp_phone", "智能手机"), ("rp_flipphone", "翻盖手机"), ("rp_handcuffs", "手铐"), ("rp_greenscreen", "绿幕")]),
    ];

    // (blackjack's table is poker's, stood up another way: one model, a button of its own right after poker's)
    internal const string RpGamesGroup = "运动与游戏";           // (its props are in the Games window, not in the RP Props one: GamesWindow.cs)
    internal const string RpJack = "rp_blackjack", RpCheckers = "rp_checkers";   // (checkers: the chess board, its other game)
    internal static readonly (RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] RpMenu = Array.ConvertAll(RpGroups, g => g with { Props = g.Props.SelectMany(one => one.Type == "rp_cardtable" ? new[] { one, (RpJack, "21 点") } : one.Type == "rp_chess" ? new[] { one, (RpCheckers, "跳棋") } : new[] { one }).ToArray() });
    /// <summary>What the RP Props window has: all of it but the games, that have a window of their own - and the balls, that are in both.</summary>
    internal static readonly (RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] RpInWindow = Array.ConvertAll(RpMenu, g => g.Title == RpGamesGroup ? (g.Tab, "球类", g.Icon, Array.FindAll(g.Props, one => one.Type is "rp_basketball" or "rp_volleyball")) : g);
    /// <summary>What a button puts up: the model, and which way.</summary>
    internal static (string Type, int Pose) RpOfMenu(string id) => id == RpJack ? ("rp_cardtable", 1) : id == RpCheckers ? ("rp_chess", 0) : (id, 0);

    // (what only the dev sees till it's ready)
    private static readonly HashSet<string> RpNotReady = ["rp_grill", "rp_spatula", "rp_pot", "rp_ladle", "rp_bowl", "rp_fork", "rp_soupspoon", "rp_chopsticks", "rp_plate",
        "rp_campfire", "rp_log_seat", "rp_camp_chair", "rp_string_lights", "rp_dining_table", "rp_dining_cloth"];
    internal static bool RpDevOnly(string type) => RpNotReady.Contains(type);
    internal const bool RpPutsDown = true;                  // (putting things down)

    /// <summary>The tab something's on.</summary>
    internal static RpTab RpTabOf(string type) {
        foreach(var group in RpGroups) foreach(var (id, _) in group.Props) if(id == type) return group.Tab;
        return RpTab.Bar;
    }

    internal static string RpName(string type) {
        foreach(var group in RpMenu) foreach(var (id, name) in group.Props) if(id == type) return name;
        return type switch { "rp_match" => "火柴", "rp_spoon" => "吧勺", "rp_crisp" => "薯片", "rp_popcorn_bit" => "爆米花", "rp_fry" => "薯条", "rp_nugget" => "鸡块", "rp_flash" => "闪光灯", _ => type };
    }
    internal static string RpName(Prop p) => p.Type == "rp_chess" ? "棋盘" : RpName(p is { Type: "rp_cardtable", Pose: 1 } ? RpJack : p.Type);

    internal static (string Name, FontAwesomeIcon Icon, string Tip) RpUse(Use use) => use switch {
        Use.Pour => ("倒酒", FontAwesomeIcon.FillDrip, (RpPutsDown ? "倒入另一只手或附近摆放的杯子中。" : "倒入另一只手拿着的敞口杯中。") + "按住持续倒，Shift 加速，轻点倒一份。"),
        Use.Sip => ("小酌", FontAwesomeIcon.WineGlass, "轻抿一口。"),
        Use.Finish => ("喝", FontAwesomeIcon.GlassCheers, "轻点：抿一口。按住：持续喝，Shift 加速。"),
        Use.Uncap => ("打开瓶盖", FontAwesomeIcon.WineBottle, "用空着的另一只手打开，瓶盖会保持打开。"),
        Use.Recap => ("盖回瓶盖", FontAwesomeIcon.WineBottle, "重新盖上。"),
        Use.Puff => ("吸一口", FontAwesomeIcon.Wind, "轻点：吸一口。按住：按多久吸多久。"),
        Use.Shake => ("摇晃", FontAwesomeIcon.Blender, "另一只手空闲时会双手摇匀。"),
        Use.LightUp => ("点燃", FontAwesomeIcon.Fire, "用打火机点燃。需要另一只手空闲或拿着打火机。"),
        Use.ToLips => ("叼在嘴里", FontAwesomeIcon.Kiss, "叼在嘴唇间以腾出双手。"),
        Use.TakeOut => ("从嘴里拿下", FontAwesomeIcon.HandHolding, "从嘴里取下到空闲的手中。"),
        Use.Flick => ("打火", FontAwesomeIcon.Fire, "拨开并保持火焰燃烧，直到手动停止。"),
        Use.TakeOne => ("抽出一根", FontAwesomeIcon.HandHolding, "从烟盒中抽出一根拿到另一只手。"),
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
        Use.Kindle => ("点燃", FontAwesomeIcon.Fire, "点燃伸手可及处摆放的物品。"),
        Use.HangUp => ("挂回", FontAwesomeIcon.Undo, "挂回挂钩上。"),
        Use.Stir => ("搅拌", FontAwesomeIcon.UtensilSpoon, "搅拌另一只手拿着或伸手可及的饮品。"),
        Use.Cuff => ("双手铐在身前", FontAwesomeIcon.Link, "铐在自己手腕上，在点击解开前双手都会被占用。"),
        Use.CuffBack => ("双手铐在身后", FontAwesomeIcon.Link, "铐在自己手腕上并反绑于身后。"),
        Use.Scroll => ("刷手机", FontAwesomeIcon.MobileAlt, "点击滑动屏幕，直到手动停止。"),
        Use.Call => ("打电话", FontAwesomeIcon.Phone, "举到耳边通话，直到手动停止。"),
        Use.Flip => ("翻面", FontAwesomeIcon.Undo, "给身前烧烤架上的食物翻面。"),
        Use.Dine => ("进食", FontAwesomeIcon.Utensils, "用另一只手的餐具进食，直到吃完或手动停止。"),
        Use.Ladle => ("盛汤", FontAwesomeIcon.FillDrip, "从放下的汤锅中盛汤，盛入另一只手拿着或锅旁的碗里。"),
        Use.PutDown => ("放下", FontAwesomeIcon.ChevronCircleDown, string.Empty),
        Use.Dribble => ("运球", FontAwesomeIcon.ArrowsAltV, "在地面拍球直到手动停止，可边走边运球。"),
        Use.Juggle => ("抛接", FontAwesomeIcon.ArrowUp, "向上抛起并接住，直到手动停止。"),
        Use.Curl => ("弯举", FontAwesomeIcon.Dumbbell, "上下弯举直到手动停止，双手各拿一个时会交替举起。"),
        Use.Press => ("过头推举", FontAwesomeIcon.ArrowUp, "举过头顶推举，直到手动停止。"),
        Use.Read => ("阅读", FontAwesomeIcon.BookReader, "一页一页翻阅，直到手动停止。"),
        Use.Leaf => ("下一页", FontAwesomeIcon.ChevronRight, string.Empty),
        Use.LeafBack => ("上一页", FontAwesomeIcon.ChevronLeft, string.Empty),
        Use.Blow => ("吹泡泡", FontAwesomeIcon.Soap, "配合另一只手吹泡泡，直到手动停止。"),
        Use.Wave => ("挥舞", FontAwesomeIcon.Magic, "持续挥舞，直到手动停止。"),
        Use.Draw => ("画爱心", FontAwesomeIcon.Heart, "在空中划出一颗光迹爱心，光芒会短暂停留。"),
        Use.Renew => ("换一根新的", FontAwesomeIcon.Undo, string.Empty),
        Use.Fan => ("扇风", FontAwesomeIcon.Fan, "持续给自己扇风，直到手动停止。"),
        Use.Wipe => ("擦脸", FontAwesomeIcon.Tint, "擦过额头、脸颊与脖颈。"),
        Use.Sling => ("搭在肩上", FontAwesomeIcon.LevelUpAlt, "搭在肩上，解放双手。"),
        Use.Scarf => ("挂在脖子上", FontAwesomeIcon.User, "挂在脖子上，解放双手。"),
        Use.TakeOff => ("取下", FontAwesomeIcon.HandHolding, "取下拿到空着的手里。"),
        Use.HandOver => ("递出中", FontAwesomeIcon.HandHolding, "伸手递着，直到对方接走。"),
        Use.LightFor => ("帮对方点烟", FontAwesomeIcon.Fire, string.Empty),
        Use.Feed => ("喂到嘴边", FontAwesomeIcon.HandHolding, "举到对方嘴边，直到对方吃完或你收手。"),
        Use.Catch => ("已点燃", FontAwesomeIcon.Fire, string.Empty),
        Use.Present => ("展示", FontAwesomeIcon.HandHolding, "「展示」仅举起道具；选中配对玩家后会变为「递给对方」。"),
        Use.Reveal => ("打开", FontAwesomeIcon.BoxOpen, "打开盖子展示，随后合上。"),
        Use.Smell => ("闻香", FontAwesomeIcon.Seedling, "拿到鼻尖轻嗅。"),
        Use.Talk => ("说话", FontAwesomeIcon.Microphone, "举到嘴边发言，直到手动停止。"),
        Use.Film => ("录像", FontAwesomeIcon.Video, "举起并亮起红灯录像，直到手动停止。"),
        Use.Photo => ("拍照", FontAwesomeIcon.Camera, "举起并用闪光灯拍一张照片。"),
        Use.Brush => ("梳头", FontAwesomeIcon.Magic, "顺着一侧头发梳理。"),
        Use.Apply => ("涂口红", FontAwesomeIcon.Magic, "涂抹口红；若另一只手拿着镜子会对镜涂抹。"),
        Use.CheckMirror => ("照镜子", FontAwesomeIcon.Eye, "举到脸前照镜子。"),
        Use.Tug => ("轻拉", FontAwesomeIcon.ArrowDown, "轻轻拉一下绳子。"),
        _ => (use.ToString(), FontAwesomeIcon.Circle, string.Empty),
    };

    internal static readonly string[] RpPoseNames = { "随性", "举起", "捏持", "掩吸", "反握" };
    internal static readonly int[] RpPoseOrder = { 0, 1, 2, 4, 3 };
}

internal sealed partial class PropDoings {
    internal RpItem? RpInMouth(nint who) => props.Scene?.InMouth(who) is { } p && props.Find(p.Id, out var item) ? item : null;

    // (the camera's only held, nobody's interviewed yet)
    private static bool RpHasButton(Use use) => use is not (Use.Interview or Use.Film or Use.Photo);

    // (out of its pack first. Stir and toppings are further down. A click on Drink is a sip)
    internal static bool RpWindowButton(Prop p, Use use) => p.Pack == null && RpHasButton(use)
        && !(p.Rig.Kind == "drink" && use is Use.Stir or Use.Dress or Use.Sip);

    internal static bool RpCanPutDown(Prop p) => RpPutsDown && p.Rig.Kind is not ("rope" or "hose") && !p.Mouth && p.Worn == 0;
    internal static bool RpNeedsLight(Prop p) => p.Rig.Kind == "smoke" && !p.Lit;

    /// <summary>A cigarette lit: by the lighter in a hand, or one that's only there for it. No hand for one: lit all the same.</summary>
    private void RpLight(RpItem item) {
        if(props.Scene is not { } scene || SelfActor() is not { } me) return;
        for(var side = 1; side >= 0; side--) if(props.Has(me.Address, side) is { } had && had != item && (RpLighterReady(had) || item.P.Rig.Kind == "sparkler" && had.P is { Rig.Kind: "sparkler", Lit: true, Busy: false })) { RpDo(item, Use.LightUp, had.P.Id); return; }
        foreach(var side in surfaces.Leans.HandsBy(me.Address)) {
            if(!FreeHand(me.Address, side)) continue;
            if(Equip(me.Address, side, "rp_lighter", 0) is not { } lent) return;
            lent.Lent = true;
            propWaits.Models(item.P.Id, Use.LightUp, lent.P.Id, clock.Elapsed.TotalSeconds);
            return;
        }
        scene.SetLit(me.Address, item.P.Id, true);
    }

    /// <summary>There's a lighter in a hand to light one with, or a hand free for one.</summary>
    private bool RpCanLight(nint me) {
        for(var side = 0; side < 2; side++) if(FreeHand(me, side, out var had) || had != null && RpLighterReady(had)) return true;
        return false;
    }

    /// <summary>A lighter one can be lit with: shut, or burning already.</summary>
    internal bool RpLighterReady(RpItem item) => item.P.Rig.Kind == "lighter" && (!item.P.Busy || props.Scene?.Burning(item.P.Id) == true) || RpBurnsNow(item.P) && !item.P.Busy;

    /// <summary>A puff on one that isn't lit: lit first, with a lighter - if there's a hand for it.</summary>
    private void RpLightThenPuff(RpItem item) {
        propWaits.Cancel(PropWait.Lit);
        if(SelfActor() is { } me && RpCanLight(me.Address)) {
            RpLight(item);
            if(propWaits.ToLight(item.P.Id) || props.Scene?.Doing(item.P.Id) is { Action: Use.LightUp }) propWaits.AfterLight(item.P.Id);
            return;
        }
        RpDo(item, Use.Puff);
    }

    /// <summary>The one to be puffed on now: lit, the lighter shut again. (Broken off before it was lit: none.)</summary>
    private RpItem? RpPuffDue() {
        if(propWaits.Idle(PropWait.Lit, props) is not { } item || propWaits.ToLight(item.P.Id)) return null;
        propWaits.Cancel(PropWait.Lit);
        return item.P.Lit ? item : null;
    }

    /// <summary>One of yours set doing something.</summary>
    internal void RpDo(RpItem item, Use use, long target = 0, int side = 1, bool fast = false, bool hold = false, float ml = 0, bool arrived = false) {
        Say(string.Empty);
        if(use == Use.Puff && rpPuffHold) (hold, rpPuffHold) = (RpMouseDown, false);
        if(props.Scene is not { } scene || SelfActor() is not { } me) return;
        // (something a pair holds: up to them)
        if(!arrived && target != 0 && others.UpToThem(item, use, target, () => RpDo(item, use, target, side, fast, hold && RpMouseDown, ml, arrived: true))) return;
        // (something that stands there: up to it first, if it's further than an arm)
        if(!arrived && use is Use.Pour or Use.Stir or Use.Tap or Use.StubOut or Use.Kindle or Use.Dine && target != 0 && scene.Props.TryGetValue(target, out var stands) && stands.Placed && item.P.Side is { } with) {
            RpUpTo(stands.Grip.At, RpSide(with), () => RpDo(item, use, target, side, fast, hold && (Drinks.RpAddingFrom(item.P.Id) || RpMouseDown), ml, arrived: true),
                use is Use.Pour or Use.Dine && propHands.RpTrack(me.Address) ? use == Use.Dine ? scene.Moves.Dishes.DineReach(item.P.Id, target) : scene.PourReach(item.P.Id, target) : null);
            return;
        }
        // (ladled: up to the pot, the bowl's with them or stands by it)
        if(!arrived && use == Use.Ladle && item.P.Side is { } dips && scene.Props.TryGetValue(target, out var fills) && scene.Moves.Dishes.PotFor(fills.Grip.At, 1) is { } pot) {
            RpUpTo(pot.Grip.At, RpSide(dips), () => RpDo(item, use, target, side, fast, hold, ml, arrived: true), SceneDishes.LadleReach(pot));
            return;
        }
        // (poured into an empty glass: that's the drink's colour from the start - a new colour's a new stand-in, made while there's nothing in it)
        if(use == Use.Pour && scene.Props.TryGetValue(target, out var into) && into.Fill <= .001f) {
            (into.Liquid, into.Strength, into.Wakes) = (item.P.Liquid, item.P.Strength, item.P.Wakes);
            if(props.Find(target, out var glass)) { into.Fill = .002f; drinkColour.Look(glass); }
        }
        if(!scene.Start(new Request(me.Address, item.P.Id, use, target, Into: RpHand(side), Ml: ml, Fast: fast, Hold: hold))) { Say(scene.Reason); return; }
        Began(item);
        if(hold && !Drinks.RpAddingFrom(item.P.Id)) Press(item.P.Id);
    }

    /// <summary>One of its buttons pressed - in the window, on its bubble. <paramref name="hand"/>: the one it's in. Which hand it, or what
    /// comes of it, is in after. (Poured, drunk for as long as it's held: RpDo.)</summary>
    internal int RpUseIt(RpItem held, Use use, int hand) {
        if(SelfActor() is not { } me) return hand;
        Say(string.Empty);
        if(RpUseMore(held, use, ref hand)) return hand;
        switch(use) {
            case Use.LightUp: RpLight(held); return hand;
            case Use.Puff when RpNeedsLight(held.P): RpLightThenPuff(held); return hand;
            case Use.TakeOne:
                if(props.Has(me.Address, 1 - hand) != null) { Say("另一只手正拿着东西。"); return hand; }
                if(RpTakeOne(me.Address, 1 - hand)) return 1 - hand;
                if(Said.Length == 0) Say("另一只手正忙。");
                return hand;
            case Use.TakeOut or Use.TakeOff: {
                var phone = others.Phone.IsOut ? others.Phone.HandSide : -1;
                var free = props.Held(me.Address, 1) == null && phone != 1 ? 1 : props.Held(me.Address, 0) == null && phone != 0 ? 0 : -1;
                if(free < 0) { Say("两只手都满了。"); return hand; }
                RpDo(held, use, 0, free);
                return free;
            }
            case Use.Uncap or Use.Recap: RpDo(held, use, fast: !FreeHand(me.Address, 1 - hand)); return hand;
            // (a mirror in the other hand: looked in, putting on lipstick)
            case Use.Apply: RpDo(held, use, props.Held(me.Address, 1 - hand) is { } other && other.P.Type == "rp_mirror" && !other.P.Busy ? other.P.Id : 0); return hand;
            default: RpDo(held, use); return hand;
        }
    }

    internal void RpStopIt(RpItem held) {
        if(Drinks.RpMakingFor(held.P.Id)) { Drinks.RpMakingEnd(); return; }
        if(Sips.RpStopSipping(held.P.Id)) return;
        if(Auto(held)) AutoSet(held, false);
        propWaits.Cancel(PropWait.Lit);
        props.Scene?.Stop(held.P.Owner, held.P.Id);
    }

    internal void RpPoseSet(Prop prop, int pose) {
        if(props.Scene?.SetPose(prop.Owner, prop.Id, pose) != true) return;
        if(prop.Rig.Kind == "drink" && pose > 0) prop.AsGripped = null;   // (taken up some other way before: not any more)
        (config.RpPoses ??= new())[prop.Type] = pose;
        Save();
    }

    /// <summary>One of yours to be lit: in a hand, in your lips.</summary>
    internal RpItem? RpUnlit(nint me) {
        foreach(var one in props.All) if(one.P is { Rig.Kind: "smoke", Lit: false, Busy: false, Placed: false, Pack: null } && !one.Going && one.P.Owner == me) return one;
        return null;
    }
}

// The RP Props window: a hand, what goes in it, what to do with it. Laid out as Signs and Toys are.
internal sealed partial class PropsWindow(Settings mainConfig, PropWishes wishes, Props allProps, PropDoings propDoings, HeldThings heldThings,
    PlacedProps placedProps, PropOffers propOffers, PropMenus menus, Toybox toybox, Tipsiness tipsiness, DevKey devKey, Action Save,
    Phone phone, QuickBar quickBar, BallGame ballGame, Throwing throwing, Tumbling tumbling)
    : CharacterListWindow("RP 道具（实验性）###GrabbySlappyRpProps") {
    private static readonly (RpTab Tab, string Name, FontAwesomeIcon Icon)[] RpTabs = {
        (RpTab.Bar, "酒吧", FontAwesomeIcon.GlassMartini), (RpTab.Cafe, "咖啡馆", FontAwesomeIcon.Coffee), (RpTab.Snacks, "零食", FontAwesomeIcon.Hamburger), (RpTab.Smokes, "烟具", FontAwesomeIcon.Smoking), (RpTab.More, "更多", FontAwesomeIcon.EllipsisH),
    };
    private static readonly string[] RpPoseTips = { "两指低夹。", "举在脸侧。", "拇指与指尖轻捏。", "深夹指间，抽烟时手掌轻拢嘴边。", "举在肩旁，点燃端朝下捏持。" };

    private PropPack propPack => wishes.Pack;

    /// <summary>The window, at what's in that hand (2: the lips).</summary>
    internal void Show(int which) { hand = which; seek = true; IsOpen = true; }
    private bool seek = true;                              // (its tab: that of what's in the hand picked)

    private static readonly string[] SideNames = { "左", "右", "嘴唇", "穿戴" };
    private int hand = 1, phoneWas = -1;
    // (as tall as all of it, with little of what's open; the size it has, was given, has been dragged to: 0 - it fits)
    private float allTall, leastTall, tall, given, made;
    private bool anyOpen, resizing, growing;
    private Vector2 at;
    private string mixName = string.Empty;

    /// <summary>What caffeine does to your own screen (Drunk and high, its effects).</summary>
    private static void CaffeineSettings(Settings config, float wide, float em, ref bool save) {
        save |= UiToggle("水下与蒸汽镜头效果", ref config.RpRooms); if(ImGui.IsItemHovered()) PluginTip.Text("镜头浸入泳池、浴桶或桑拿房时的画面效果，仅对你本机生效。");
        save |= UiToggle("湿润皮肤", ref config.RpWetSkin); if(ImGui.IsItemHovered()) PluginTip.Text("出水后与身处桑拿房时的皮肤水润效果。");
        var seen = config.RpScreenCaffeine * 100;
        if(PanelSlider("咖啡因画面效果", ref seen, 0, 100, 100, seen < .5f ? "关闭" : "%.0f%%", "仅影响你自己的屏幕（喝了太多咖啡）。同时醉酒时会略微减轻醉酒画面效果。", wide, ref save)) config.RpScreenCaffeine = seen / 100;
        ImGui.BeginDisabled(config.RpScreenCaffeine <= 0);
        if(ImGui.Selectable("画面效果细分", false, ImGuiSelectableFlags.DontClosePopups)) ImGui.OpenPopup("##rpcaffeine");
        ImGui.EndDisabled();
        if(!PluginTip.BeginPopup("##rpcaffeine")) return;
        foreach(var (which, name, tip) in RpCaffeine.Ways) {
            var on = (config.RpCaffeineLooks & (int)which) != 0;
            if(UiToggle(name, ref on)) { config.RpCaffeineLooks ^= (int)which; save = true; }
            if(ImGui.IsItemHovered()) PluginTip.Text(tip);
        }
        PluginTip.EndPopup();
    }

    public override void OnOpen() => propPack.Ready();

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
        var rest = listTop + FooterHeight - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
        (allTall, leastTall) = (MathF.Ceiling(rest + all), MathF.Ceiling(rest + least));
        (tall, at) = (ImGui.GetWindowSize().Y, ImGui.GetWindowPos());
        if(ImGui.IsMouseDown(ImGuiMouseButton.Left)) { resizing |= anyOpen && MathF.Abs(tall - given) > 1.5f && ImGui.IsWindowFocused(ImGuiFocusedFlags.ChildWindows); return; }
        if(!resizing) return;
        resizing = false;
        made = tall > allTall - 2 ? 0 : tall;
    }

    /// <summary>A section's heading: open or not is kept.</summary>
    private bool Section(string title, FontAwesomeIcon icon, float width, bool usual = false, string? says = null) {
        var kept = mainConfig.RpSections;
        bool was = kept.GetValueOrDefault(title, usual), open = was;
        Look.PanelFold("##section" + title, says ?? title, icon, ref open, width);
        if(open != was) { kept[title] = open; (growing, made) = (open, 0); Save(); }
        return open;
    }

    /// <summary>One picked: into the hand that's chosen, or up on the ground - now, or as soon as its files are here.</summary>
    private void Take(nint me, string type, float fill) {
        if(ballGame.RpTooSoon()) return;
        if(hand >= 2) hand = phone.IsOut ? 1 - phone.HandSide : allProps.Has(me, 1) == null ? 1 : 0;
        var (into, stands) = (hand, propPack.StandsUp(type));
        if(!wishes.Later(stands ? PropWishes.Ground : into, type, () => TakeNow(into, type, fill, stands))) TakeNow(into, type, fill, stands);
    }

    private void TakeNow(int into, string type, float fill, bool stands) {
        if(SelfActor() is not { } me) return;
        toybox.PutAway(into);   // (one thing in a hand)
        if(type == "rp_cigarette" && fill > 0 && propDoings.RpTakeOne(me.Address, into)) return;
        if(stands) ballGame.RpSetUp(type); else propDoings.Equip(me.Address, into, type, fill);
    }

    private static void Gap() => ImGui.Dummy(new Vector2(0, .3f * ImGui.GetFontSize()));

    protected override void DrawBody() {
        var config = mainConfig;
        if(!config.Enabled) { ImGui.TextDisabled("启用 Slappy 后即可拿取道具。"); return; }
        if(!propPack.Ready()) {
            ImGui.TextDisabled(propPack.Problem.Length > 0 ? "无法加载道具资源，请查看 /xllog。" : "正在加载道具……");
            return;
        }
        if(SelfActor() is not { } me) return;
        var em = ImGui.GetFontSize();
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var column = ListColumn();
        var width = column * 2 + ImGui.GetStyle().ScrollbarSize + gap * 2;
        var half = (width - gap) / 2;
        var lips = propDoings.RpInMouth(me.Address);
        var worn = heldThings.RpWorn(me.Address);
        if(hand == 2 && lips == null || hand == 3 && worn == null) hand = 1;
        RpItem? InIt() => hand == 3 ? heldThings.RpWorn(me.Address) : hand == 2 ? propDoings.RpInMouth(me.Address) : allProps.Has(me.Address, hand);
        var item = InIt();
        var phoneHand = phone.IsOut ? phone.HandSide : -1;
        // (the phone come into the hand picked here: the other one, where what it held is)
        if(phoneHand != phoneWas) {
            if(phoneHand == hand) { hand = 1 - phoneHand; item = InIt(); }
            phoneWas = phoneHand;
        }

        FetchMarks.Strip(propPack.Fetch, width);

        // ---- the hands
        var spots = 2 + (lips == null ? 0 : 1) + (worn == null ? 0 : 1);
        var big = new Vector2((width - (spots - 1) * gap) / spots, ImGui.GetFrameHeight() * 1.6f);
        for(var spot = 0; spot < spots; spot++) {
            var side = spot == 2 && lips == null ? 3 : spot;
            if(side > 0) ImGui.SameLine();
            var held = side == 3 ? worn : side == 2 ? lips : allProps.Has(me.Address, side);
            if(Look.ActionButton(side == 0 ? "##rpleft" : side == 1 ? "##rpright" : side == 2 ? "##rplips" : "##rpworn", spots > 2 ? null : side == 0 ? FontAwesomeIcon.HandPointLeft : FontAwesomeIcon.HandPointRight,
                $"{SideNames[side]}: {(held != null ? RpName(held.P.Type) : side == phoneHand ? "手机" : "空")}", big, hand == side, Look.PanelAccent, Look.PanelSelection)) { hand = side; seek = true; propDoings.Say(string.Empty); }
            Outline(hand == side);
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) { if(held != null) allProps.LetGo(held.P.Id); else if(side == phoneHand) phone.PutAway(); }
            if(!ImGui.IsItemHovered()) continue;
            if(side == 2) PluginTip.Show("嘴唇间", null, ("选中", "左键"), ("收起", "右键"));
            else if(side == 3) PluginTip.Show(held?.P.Worn == 3 ? "挂在脖子上" : "搭在肩上", null, ("选中", "左键"), ("收起", "右键"));
            else if(held == null && side == phoneHand) PluginTip.Show(ToyHandNames[side], "这只手正拿着手机。", ("选择这只手", "左键"), ("收起", "右键"));
            else if(held == null) PluginTip.Show(ToyHandNames[side], "在下方选择一个道具拿在手里。", ("选择这只手", "左键"));
            else PluginTip.Show(ToyHandNames[side], "拖动手部即可调整位置。", ("选择这只手", "左键"), ("收起", "右键"));
        }

        // ---- the tabs: only those with something on them
        var devTabs = devKey.IsDev();
        var tabs = Array.FindAll(RpTabs, t => devTabs || Array.Exists(RpMenu, g => g.Tab == t.Tab && Array.Exists(g.Props, one => !RpDevOnly(one.Type))));
        if(seek && InIt() is { } showing) config.RpTab = (int)RpTabOf(showing.P.Type);
        seek = false;
        if(!Array.Exists(tabs, t => (int)t.Tab == config.RpTab)) config.RpTab = (int)tabs[0].Tab;
        for(var i = 0; i < tabs.Length; i++) {
            if(i > 0) ImGui.SameLine();
            var on = (int)tabs[i].Tab == config.RpTab;
            if(Look.PanelChoice(tabs[i].Name, (width - (tabs.Length - 1) * gap) / tabs.Length, on, width > 27 * em ? tabs[i].Icon : null) && !on) { config.RpTab = (int)tabs[i].Tab; Save(); }
            Look.PanelOutline(on);
        }
        var tab = (RpTab)config.RpTab;

        var listTop = ImGui.GetCursorPosY();

        // ---- a drink made: the glass for it into the hand, everything in it and on it
        var bar = tab is RpTab.Bar or RpTab.Cafe;
        if(bar && Look.ToolButton("调制饮品", FontAwesomeIcon.Blender, width, Look.PanelAccent, hint: "鸡尾酒、咖啡、茶饮、热可可、奶昔、汽水：自动选好对应杯型并倒入原料。")) { menus.RpShelfFor(tab == RpTab.Cafe); ImGui.OpenPopup("##rpmake"); }
        if(bar) Look.PanelOutline(false);
        if(PluginTip.BeginPopup("##rpmake")) {
            if(menus.RpDrawMenu(em) is { } made) { if(hand >= 2) hand = phoneHand >= 0 ? 1 - phoneHand : allProps.Has(me.Address, 1) == null ? 1 : 0; if(phoneHand != hand) propDoings.Drinks.RpMakePicked(me.Address, hand, made.R, made.How); }
            PluginTip.EndPopup();
        }

        // ---- the props: every heading there to be seen, whatever's open under them - as much room for them on every tab: that of the one with most
        var dev = devKey.IsDev();
        var row = ImGui.GetFrameHeight() * 1.14f;
        var between = ImGui.GetStyle().ItemSpacing.Y;
        float Rows(int count) => ((count + 1) / 2) * (row + between) - between;
        // (what's on a tab; how much each open one has; the headings, the button over them, and what's between it all)
        ((RpTab Tab, string Title, FontAwesomeIcon Icon, (string Type, string Name)[] Props)[] Groups, float[] Needs, float Heads) On(RpTab on) {
            var there = Array.FindAll(RpInWindow, g => g.Tab == on && (dev || Array.Exists(g.Props, one => !RpDevOnly(one.Type))));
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
        var room = allTall <= 0 ? float.MaxValue : ImGui.GetWindowSize().Y - ImGui.GetStyle().WindowPadding.Y - listTop - heads - (FooterHeight - between) + 1;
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
                    var accent = devOnly ? new Vector4(1, .4f, .4f, 1) : Look.PanelAccent;
                    var here = item?.P.Type == type;
                    var vessel = propPack.Rigs!.TryGetValue(type, out var rig) && PropScene.Open(rig);
                    ImGui.BeginDisabled(phoneHand == hand);
                    if(Look.ActionButton("##" + type, null, name, size, here || devOnly, accent, devOnly ? Vector4.Lerp(Look.ActionBackground, accent, here ? .42f : .16f) : Look.PanelSelection) && !quickBar.Dragging) {
                        if(here) allProps.LetGo(item!.P.Id); else Take(me.Address, type, vessel ? 0f : 1f);
                    }
                    quickBar.DragFrom("prop:" + type);
                    Look.PanelOutline(here);
                    if(!here) FetchMarks.Mark(propPack, type);
                    var packed = type == "rp_cigarette" && !here;
                    if((vessel || packed) && ImGui.IsItemClicked(ImGuiMouseButton.Right)) Take(me.Address, type, vessel ? 1f : 0f);
                    ImGui.EndDisabled();
                    if(!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) continue;
                    if(phoneHand == hand) PluginTip.Text("这只手正拿着手机。");
                    else if(vessel) PluginTip.Show(name, null, (here ? "收起" : "拿空杯", "左键"), ("拿满杯", "右键"));
                    else if(packed) PluginTip.Show(name, "若另一只手为空，会连带拿出烟盒并从中抽出一根。", ("抽出一根", "左键"), ("直接单拿（不拿烟盒）", "右键"));
                    else PluginTip.Show(name, null, (here ? "收起" : "拿取", "左键"));
                }
            }
            ImGui.EndChild();
            ImGui.Spacing();
        }
        // (what's under them where it is on every tab: at the window's end)
        if(FooterHeight > 0) ImGui.SetCursorPosY(MathF.Max(ImGui.GetCursorPosY(), ImGui.GetWindowSize().Y - ImGui.GetStyle().WindowPadding.Y - (FooterHeight - between)));
        var footerStart = ImGui.GetCursorPosY();
        item = InIt();

        // ---- what the one in this hand does
        Look.PanelHeading(item == null ? "动作" : RpName(item.P.Type), FontAwesomeIcon.HandSparkles, width);
        if(item == null) ImGui.TextDisabled("选择一个道具以使用。");
        else Actions(item);

        // ---- the ones put down
        var placed = allProps.All.Where(i => i.P.Owner == me.Address && i.P.Placed && !i.Test).ToArray();
        if(placed.Length > 0 && Section("Put down", FontAwesomeIcon.ChevronCircleDown, width, true, $"已摆放（{placed.Length}）")) {
            // (a bar's worth: the last few, the others scrolled to)
            var many = placed.Length > 5;
            if(many) { Array.Reverse(placed); ImGui.BeginChild("##down", new Vector2(width, 5 * ImGui.GetFrameHeightWithSpacing())); }
            foreach(var down in placed) {
                ImGui.PushID((int)down.P.Id);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(down.P.Capacity > 0 ? $"{RpName(down.P)}, {down.P.Fill * 100:0}%" : RpName(down.P));
                ImGui.SameLine(width - 2 * (ImGui.GetFrameHeight() + gap) + (many ? -ImGui.GetStyle().ScrollbarSize : ImGui.GetStyle().WindowPadding.X));
                ImGui.BeginDisabled(item != null || down.P.Busy || hand >= 2);
                if(Look.ToolButton("拿起", FontAwesomeIcon.HandHolding, ImGui.GetFrameHeight(), Look.PanelAccent, true, item != null ? "那只手正拿着东西" : "拿起"))
                    propDoings.RpTakeUp(down, hand);
                ImGui.EndDisabled();
                ImGui.SameLine();
                if(Look.ToolButton("删除", FontAwesomeIcon.Times, ImGui.GetFrameHeight(), Look.Coral, true)) allProps.Remove(down.P.Id);
                ImGui.PopID();
            }
            if(many) ImGui.EndChild();
        }

        Feeling();

        // ---- (its line's room kept, said or not)
        ImGui.TextDisabled(propDoings.Drinks.RpMakingDrink ? propDoings.Drinks.RpMakingSays : propDoings.Said.Length > 0 ? propDoings.Said : placedProps.IsPlacing ? "点击摆放，滚轮旋转，右键取消。" : " ");
        ImGui.BeginDisabled(!allProps.All.Any(i => i.P.Owner == me.Address));
        if(Look.ToolButton("重置位置", FontAwesomeIcon.Redo, half, Look.PanelAccent, hint: "将这只手重置为道具默认握持位置。") && item != null && config.RpEdits?.Remove($"{PhoneInUse.NameOf(item.P, allProps.Scene)}:{hand}") == true) Save();
        Look.PanelOutline(false);
        ImGui.SameLine();
        if(Look.ToolButton("全部收起", FontAwesomeIcon.HandPaper, half, Look.Coral)) allProps.PutAway(me.Address);
        Look.PanelOutline(false);
        ImGui.EndDisabled();
        Measured(listTop, footerStart, all, least);

        // What's in it: a colour of its own, one of the ready ones, one you've kept.
        void Colours(Prop prop) {
            PanelLabel("颜色");
            var shown = RpShown(prop.Liquid);
            ImGui.SetNextItemWidth(ImGui.GetFrameHeight());
            if(ImGui.ColorEdit3("##rpcolour", ref shown, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) allProps.Scene!.SetColour(prop.Id, RpLinear(shown));
            if(ImGui.IsItemHovered()) PluginTip.Text("自由选择饮品颜色。");
            ImGui.SameLine();
            var room = (width - (ImGui.GetCursorPosX() - ImGui.GetStyle().WindowPadding.X) - gap) / 2;
            if(Look.ToolButton("饮品色板", FontAwesomeIcon.Palette, room, Look.PanelAccent, hint: "预设饮品颜色，以及你保存的配方。")) ImGui.OpenPopup("##rpcolours");
            Look.PanelOutline(false);
            ImGui.SameLine();
            if(Look.ToolButton("保存配方", FontAwesomeIcon.Save, room, Look.PanelAccent, hint: "将当前颜色与酒精度保存为你的自定义饮品。")) { mixName = string.Empty; ImGui.OpenPopup("##rpkeep"); }
            Look.PanelOutline(false);
            if(PluginTip.BeginPopup("##rpcolours")) {
                var n = 0;
                foreach(var (name, colour) in RpColours) {
                    if(n++ % 6 != 0) ImGui.SameLine();
                    if(ImGui.ColorButton("##" + name, new Vector4(colour, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(1.6f * em))) allProps.Scene!.SetColour(prop.Id, RpLinear(colour));
                    if(ImGui.IsItemHovered()) PluginTip.Text(name);
                }
                RpKeptMix? gone = null;
                foreach(var kept in mainConfig.RpMixes) {
                    ImGui.PushID(kept.Name);
                    ImGui.ColorButton("##of", new Vector4(kept.Colour, 1), ImGuiColorEditFlags.NoTooltip, new Vector2(1.2f * em));
                    ImGui.SameLine();
                    if(ImGui.Selectable(kept.Name)) { allProps.Scene!.SetColour(prop.Id, RpLinear(kept.Colour)); allProps.Scene.SetStrength(prop.Id, kept.Strength, kept.Wakes); }
                    if(ImGui.IsItemHovered()) PluginTip.Show(kept.Name, FormattableString.Invariant($"{kept.Strength * 100:0.#}% 酒精"), ("使用", "左键"), ("删除", "右键"));
                    if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) gone = kept;
                    ImGui.PopID();
                }
                if(gone != null) { mainConfig.RpMixes.Remove(gone); Save(); }
                PluginTip.EndPopup();
            }
            if(PluginTip.BeginPopup("##rpkeep")) {
                ImGui.SetNextItemWidth(12 * em);
                var done = ImGui.InputTextWithHint("##name", "名称", ref mixName, 32, ImGuiInputTextFlags.EnterReturnsTrue);
                ImGui.SameLine();
                done |= ImGui.Button("保存");
                if(done && mixName.Trim().Length > 0) {
                    mainConfig.RpMixes.RemoveAll(m => m.Name == mixName.Trim());
                    if(mainConfig.RpMixes.Count < 40) mainConfig.RpMixes.Add(new RpKeptMix { Name = mixName.Trim(), Colour = shown, Strength = prop.Strength, Wakes = prop.Wakes });
                    Save();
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
                if(Look.PanelChoice(name, half, prop.Pose == i, icon)) propDoings.RpPoseSet(prop, i);
                Look.PanelOutline(prop.Pose == i);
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
                if(Look.PanelChoice(poses[i], (width - (poses.Length - 1) * gap) / poses.Length, prop.Pose == i)) propDoings.RpPoseSet(prop, i);
                Look.PanelOutline(prop.Pose == i);
                if(ImGui.IsItemHovered()) PluginTip.Text(tips[i]);
            }
            Dyes(held, dyes, sets);
        }

        // (where in the lips: its left the left of them)
        void InLips(Prop prop) {
            var aside = -prop.Lips * 100;
            var set = false;
            var said = MathF.Abs(aside) < .5f ? "0" : FormattableString.Invariant($"{MathF.Abs(aside):0} {(aside < 0 ? "left" : "right")}");
            if(PanelSlider("叼持位置", ref aside, -100, 100, 0, said, "在嘴唇间的位置：0 为正中，左右数值向两侧偏移。", width, ref set)) {
                if(MathF.Abs(aside) < 3) aside = 0;
                allProps.Scene!.SetLips(prop.Owner, prop.Id, -aside / 100);
                if(prop.Rig.Kind == "sweet") config.RpLollyAt = prop.Lips; else config.RpLipAt = prop.Lips;
            }
            if(set) Save();
        }

        // A pistol: how it's held, its four colours.
        void Pistol(RpItem held) {
            var prop = held.P;
            Gap();
            for(var i = 0; i < RpPistolPoses.Length; i++) {
                if(i % 2 == 1) ImGui.SameLine();
                if(Look.PanelChoice(RpPistolPoses[i], half, prop.Pose == i)) propDoings.RpPoseSet(prop, i);
                Look.PanelOutline(prop.Pose == i);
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
                if(ImGui.ColorEdit3("##rpdye" + zone, ref shown, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) RpDye(config, held, RpDyeWith(dyes, zone, shown));
                if(ImGui.IsItemDeactivatedAfterEdit()) Save();
                if(ImGui.IsItemHovered()) PluginTip.Text(names[zone]);
            }
            ImGui.SameLine();
            if(Look.ToolButton("预设配色", FontAwesomeIcon.Palette, width - (ImGui.GetCursorPosX() - ImGui.GetStyle().WindowPadding.X), Look.PanelAccent, hint: "搭配好的预设配色，或恢复默认外观。")) ImGui.OpenPopup("##rpdyes");
            Look.PanelOutline(false);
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
            if(Set("默认配色", string.Concat(prop.Rig.Zones))) { RpDye(config, held, string.Concat(prop.Rig.Zones)); Save(); }
            foreach(var (name, of) in sets) if(Set(name, of)) { RpDye(config, held, of); Save(); }
            PluginTip.EndPopup();
        }

        // How it's gone to your head: by what you drink and smoke.
        void Feeling() {
            if(!Section("Drunk and high", FontAwesomeIcon.Dizzy, width, true, "微醺与迷离")) return;
            ImGui.TextDisabled(tipsiness.Feels());
            if(Look.ToolButton("解酒", FontAwesomeIcon.Tint, half, Look.PanelAccent, hint: "拿一瓶矿泉水，喝几口即可快速醒酒。")) SoberUp();
            Look.PanelOutline(false);
            ImGui.SameLine();
            if(Look.ToolButton("效果设置", FontAwesomeIcon.SlidersH, half, Look.PanelAccent, hint: "设置对你自身与画面的影响。")) ImGui.OpenPopup("##rpeffects");
            Look.PanelOutline(false);
            if(!PluginTip.BeginPopup("##rpeffects")) return;
            var save = false;
            var wide = 22 * em;
            var speed = mainConfig.RpHead * 100;
            if(PanelSlider("上头速度", ref speed, 0, 300, 100, speed <= .5f ? "永不消退" : "%.0f%%", "酒精起效的快慢。设为 0 则千杯不醉。", wide, ref save)) mainConfig.RpHead = speed <= .5f ? 0 : speed / 100;
            var wears = mainConfig.RpWears;
            if(PanelSlider("消退速度", ref wears, 0, 4, 1, wears <= .02f ? "永不消退" : "%.1fx", "醒酒的快慢。1.0x 约一刻钟消退一杯的量。", wide, ref save)) mainConfig.RpWears = wears <= .02f ? 0 : wears;
            Gap();
            var seen = mainConfig.RpScreenDrunk * 100;
            if(PanelSlider("醉酒画面效果", ref seen, 0, 100, 100, seen < .5f ? "关闭" : "%.0f%%", "仅影响你自己的屏幕。过场动画、PvP 及副本外战斗中自动关闭。", wide, ref save)) mainConfig.RpScreenDrunk = seen / 100;
            seen = mainConfig.RpScreenHigh * 100;
            if(PanelSlider("微醺迷离画面", ref seen, 0, 100, 100, seen < .5f ? "关闭" : "%.0f%%", "仅影响你自己的屏幕。过场动画、PvP 及副本外战斗中自动关闭。", wide, ref save)) mainConfig.RpScreenHigh = seen / 100;
            CaffeineSettings(mainConfig, wide, em, ref save);
            ImGui.BeginDisabled(mainConfig.RpScreenDrunk <= 0 && mainConfig.RpScreenHigh <= 0 && mainConfig.RpScreenCaffeine <= 0 && (!mainConfig.RpEarsOn || mainConfig.RpEars <= 0));
            save |= UiToggle("减弱画面晃动", ref mainConfig.RpScreenCalm);
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered()) PluginTip.Text("只保留色调与模糊：不会晕眩、重影或拖尾，声音也不会摇晃起伏。");
            Gap();
            save |= UiToggle("醉酒听觉效果", ref mainConfig.RpEarsOn);
            if(ImGui.IsItemHovered()) PluginTip.Text("醉酒或抽嗨时，声音会变得发闷、摇晃并带回声。仅你自己能听到。");
            ImGui.BeginDisabled(!mainConfig.RpEarsOn);
            var heard = mainConfig.RpEars * 100;
            if(PanelSlider("听觉效果强度", ref heard, 5, 100, 100, "%.0f%%", "调整听觉失真的明显程度。", wide, ref save)) mainConfig.RpEars = heard / 100;
            var gameSound = RpGameSound.Available(() => Data.GameData.Repositories["ffxiv"].Version);
            ImGui.BeginDisabled(!gameSound);
            save |= UiToggle("同时影响游戏声音", ref mainConfig.RpEarsAll);
            ImGui.EndDisabled();
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(gameSound
                ? "包括音乐、脚步与语音。若醉酒时游戏发生崩溃，请关闭此项。"
                : "当前游戏版本暂不支持游戏内音效检测。");
            Gap();
            save |= UiToggle("过量晕倒", ref mainConfig.RpPassOut);
            if(ImGui.IsItemHovered()) PluginTip.Text("喝得太醉时会晕倒一分钟，随后点击气泡即可起身。");
            ImGui.BeginDisabled(!mainConfig.RpPassOut);
            var dark = mainConfig.RpScreenOut * 100;
            if(PanelSlider("晕倒黑屏强度", ref dark, 0, 100, 100, dark < .5f ? "关闭" : "%.0f%%", "晕倒时画面变暗与模糊的程度。", wide, ref save)) mainConfig.RpScreenOut = dark / 100;
            ImGui.EndDisabled();
            Gap();
            save |= UiToggle("身体摇晃与眼神迷离", ref mainConfig.RpTipsyBody);
            if(ImGui.IsItemHovered()) PluginTip.Text("配对玩家也能看到。");
            save |= UiToggle("咖啡因手抖与抖腿", ref mainConfig.RpCaffeineBody);
            if(ImGui.IsItemHovered()) PluginTip.Text("双手发抖、膝盖停不下来。配对玩家也能看到。");
            ImGui.BeginDisabled(!mainConfig.RpTipsyBody);
            save |= UiToggle("醉酒步态", ref mainConfig.RpTipsyWalk);
            ImGui.EndDisabled();
            if(ImGui.IsItemHovered()) PluginTip.Text("仅影响外观表现，不会偏离你的实际移动方向。");
            Gap();
            save |= UiToggle("允许配对玩家拿取我放下的道具", ref mainConfig.RpShare);
            save |= UiToggle("允许配对玩家帮我点烟与倒酒", ref mainConfig.RpLetIn);
            if(ImGui.IsItemHovered()) PluginTip.Text("对方可直接为你点烟、续杯，或无需你递出即可接过你手中的道具。");
            save |= propOffers.RpFedChoice();
            if(save) Save();
            PluginTip.EndPopup();
        }

        // Water: into a hand that's free, to be drunk.
        void SoberUp() {
            if(allProps.All.FirstOrDefault(i => i.P.Owner == me.Address && !i.Going && i.P is { Type: "rp_water", Side: not null } && i.P.Ml > 1) is { } had) { hand = RpSide(had.P.Side!.Value); propDoings.Say("你手里已经有水了，喝下去吧。"); return; }
            var to = hand < 2 && propDoings.FreeHand(me.Address, hand) ? hand : propDoings.FreeHand(me.Address, 1) ? 1 : propDoings.FreeHand(me.Address, 0) ? 0 : -1;
            if(to < 0) { propDoings.Say("两只手都满了，需要空出一只手拿水。"); return; }
            if(propDoings.Equip(me.Address, to, "rp_water", 1) == null) return;
            hand = to; propDoings.Say("喝下去吧，喝几口水就能醒酒。");
        }

        // The button just drawn: at its right end, one of its own for puffing on by itself. True: the mouse is on that.
        bool Loop(RpItem held, bool pressed) {
            Vector2 low = ImGui.GetItemRectMin(), high = ImGui.GetItemRectMax();
            var tall = high.Y - low.Y;
            var from = new Vector2(high.X - tall, low.Y);
            var over = ImGui.IsItemHovered() && ImGui.IsMouseHoveringRect(from, high);
            var draw = ImGui.GetWindowDrawList();
            var auto = propDoings.Auto(held);
            if(over || auto) draw.AddRectFilled(from + new Vector2(2), high - new Vector2(2), ImGui.GetColorU32(auto ? UiTheme.Accent : UiTheme.TileHover), tall * .18f);
            Look.IconText(draw, (from + high) / 2, FontAwesomeIcon.SyncAlt, auto ? UiTheme.OnAccent : over ? UiTheme.Text : UiTheme.TextMuted, .72f);
            if(!over) return false;
            if(pressed) { if(auto) propDoings.AutoSet(held, false); else propDoings.RpAutoStart(held); }
            PluginTip.Text(propDoings.Auto(held) ? "自动抽吸已开启，点击停止。" : "自动抽吸：自动以自然节奏间歇抽吸。");
            return true;
        }

        void Actions(RpItem held) {
            var scene = allProps.Scene!;
            var prop = held.P;
            var third = (width - 2 * gap) / 3;
            var n = 0;
            void Next() { if(n++ % 3 != 0) ImGui.SameLine(); }
            // (a lighter: the one in your other hand or lips that it can light)
            var unlit = propDoings.RpLighterReady(held) ? propDoings.RpUnlit(me.Address) : null;
            if(propDoings.Drinks.RpMakingFor(prop.Id)) {
                if(Look.ActionButton("##rpstop", FontAwesomeIcon.Stop, "停止调制", new Vector2(width, ImGui.GetFrameHeight() * 1.14f), true, Look.Coral, Vector4.Lerp(Look.ActionBackground, Look.Coral, .3f))) propDoings.Drinks.RpMakingEnd();
                if(ImGui.IsItemHovered()) PluginTip.Text("已倒入杯中的部分会保留。");
            } else if(scene.Doing(prop.Id) is { } doing) {
                var (name, icon, _) = RpUse(doing.Action);
                if(unlit != null) {
                    if(Look.PanelChoice("点燃" + RpName(unlit.P.Type).ToLowerInvariant(), half, true, FontAwesomeIcon.Smoking)) propDoings.RpDo(unlit, Use.LightUp, prop.Id);
                    Look.PanelOutline(true);
                    if(ImGui.IsItemHovered()) PluginTip.Text("使用另一只手的明火点燃。");
                    ImGui.SameLine();
                }
                if(Look.ActionButton("##rpstop", FontAwesomeIcon.Stop, "停止", new Vector2(unlit != null ? half : width, ImGui.GetFrameHeight() * 1.14f), true, Look.Coral, Vector4.Lerp(Look.ActionBackground, Look.Coral, .42f)))
                    propDoings.RpStopIt(held);
                if(ImGui.IsItemHovered()) PluginTip.Action(propDoings.Auto(held) ? "停止（同时关闭自动抽烟）" : "停止：" + name);
            } else {
                foreach(var use in PropScene.Actions(prop)) {
                    if(!PropDoings.RpWindowButton(prop, use)) continue;
                    Next();
                    var (name, icon, tip) = RpUse(use);
                    var next = use == Use.LightUp && held.Fresh;   // (just out of its pack: that's what's next)
                    var chosen = Look.PanelChoice(name, third, next, icon);
                    // (held down for as long as you want more: begun as it's pressed)
                    var holds = use is Use.Finish or Use.Pour;
                    var sip = use == Use.Finish && chosen;       // (let go of before it was held: just the one)
                    if(use == Use.Finish) chosen = ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left) && ImGui.GetIO().MouseDownDuration[0] > .25f;
                    else if(holds) chosen = ImGui.IsItemActivated();
                    if(sip && !chosen) propDoings.RpDo(held, Use.Sip);
                    var fast = holds && ImGui.GetIO().KeyShift;
                    var loop = use == Use.Puff && Loop(held, chosen);
                    // (held down: drawn on till it's let go of)
                    if(use == Use.Puff && !loop && ImGui.IsItemActive() && PropDoings.RpMouseDown && ImGui.GetIO().MouseDownDuration[0] > .25f) propDoings.RpPuffHeld(held, hand);
                    if(chosen && !loop) {
                        if(use == Use.Finish) propDoings.RpDo(held, use, fast: fast, hold: true);
                        else if(use != Use.Pour) hand = propDoings.RpUseIt(held, use, hand);
                        else {
                            var into = scene.PourTargets(me.Address, prop.Id).ToArray();
                            if(into.Length == 1) propDoings.RpDo(held, use, into[0].Id, fast: fast, hold: true);
                            else if(into.Length == 0) propDoings.Say(RpPutsDown ? "请在另一只手拿一个未满的敞口杯，或在伸手可及处放一个。" : "请在另一只手拿一个未满的敞口杯。");
                            else ImGui.OpenPopup("##rpinto");
                        }
                    }
                    Look.PanelOutline(next);
                    if(ImGui.IsItemHovered() && !loop) PluginTip.Text(use == Use.Puff && PropDoings.RpNeedsLight(prop) ? "若另一只手空闲，会先自动点燃。" : tip);
                }
                if(PluginTip.BeginPopup("##rpinto")) {
                    foreach(var glass in scene.PourTargets(me.Address, prop.Id).ToArray())
                        if(ImGui.Selectable($"{RpName(glass.Type)}, {glass.Fill * 100:0}% ({(glass.Side is { } at ? ToyHandNames[RpSide(at)] : "已摆放")})##{glass.Id}")) propDoings.RpDo(held, Use.Pour, glass.Id);
                    PluginTip.EndPopup();
                }
                if(PropDoings.RpCanPutDown(prop)) {
                    Next();
                    if(Look.PanelChoice("放下", third, placedProps.Placing(prop.Id), FontAwesomeIcon.ChevronCircleDown)) { placedProps.TogglePlacing(prop.Id); propDoings.Say(string.Empty); }
                    Look.PanelOutline(placedProps.Placing(prop.Id));
                    if(ImGui.IsItemHovered()) PluginTip.Text("摆放在附近的桌面、吧台或地面上。");
                }
                // (somebody near: for them)
                foreach(var (forThem, says, sign, tap, held_) in propOffers.RpForThem(held)) {
                    Next();
                    var pressed = Look.PanelChoice(forThem, third, false, sign);
                    if(held_ != null ? ImGui.IsItemActivated() : pressed) (held_ ?? tap)!();
                    Look.PanelOutline(false);
                    if(ImGui.IsItemHovered()) PluginTip.Text(says);
                }
                if(prop.Rig.Kind == "smoke" && prop.Lit && !prop.Mouth) {
                    Next();
                    if(Look.PanelChoice("搁在缸沿", third, false, FontAwesomeIcon.ChevronCircleDown)) propDoings.RpUseIt(held, Use.RestOn, hand);
                    Look.PanelOutline(false);
                    if(ImGui.IsItemHovered()) PluginTip.Text(RpUse(Use.RestOn).Tip);
                }
                if(propDoings.Auto(held)) {
                    Gap();
                    var often = config.RpPuffs * 100;
                    var done = false;
                    if(PanelSlider("抽吸频率", ref often, 10, 250, 50, "%.0f%%", "自动抽吸频率。真实吸烟节奏大约在 50% 左右。", width, ref done)) config.RpPuffs = often / 100;
                    if(done) Save();
                    n = 0;
                }
                if(prop.Rig.Kind == "purse") Bag(held);
                if(prop.Rig.Kind == "pistol") Pistol(held);
                if(prop.Rig.Kind is "vape" or "bong" && prop.Rig.Zones.Length == 4) { var (parts, looks) = RpGlassWords(prop.Type); Dyes(held, parts, looks); }
                else if(prop.Rig.Zones.Length == 4 && PartyDyes.Words(prop.Type) is { } words) Dyes(held, words.Parts, words.Sets);
                if((PropScene.Gym(prop) || prop.Type == "rp_lolly") && prop.Rig.Kind != "sparkler") Gym(held);
                if(prop.Rig.Kind == "sparkler") { Gap(); PanelLabel("火花配色"); allProps.Games.Of(held)?.Hues(held); }
                if(prop.Rig.Kind == "sweet" && prop.Lipping) { Gap(); InLips(prop); }
                if(PropScene.BurnsDown(prop) && !prop.Mouth) {
                    Next();
                    if(Look.PanelChoice("瞄准弹丢", third, throwing.AimedToss == prop.Id, FontAwesomeIcon.Crosshairs)) throwing.RpAimToss(held);
                    Look.PanelOutline(throwing.AimedToss == prop.Id);
                    if(ImGui.IsItemHovered()) PluginTip.Text("用鼠标选择弹丢落点。");
                }
                // (a glass: how it's held)
                if(prop.Rig.Kind == "drink" && TopHold.Of(prop.Type, prop.Rig) != null) {
                    Gap();
                    var each = (width - 2 * gap) / 3;
                    ImGui.BeginDisabled(prop.ByStraw);
                    for(var i = 0; i < 3; i++) {
                        if(i > 0) ImGui.SameLine();
                        if(Look.PanelChoice(RpTopNames_[i], each, prop.Pose == i)) propDoings.RpPoseSet(prop, i);
                        Look.PanelOutline(prop.Pose == i);
                        if(ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) PluginTip.Text(prop.ByStraw ? "插着吸管时不可用。" : RpTopTips[i]);
                    }
                    ImGui.EndDisabled();
                }
                if(prop.Rig.Kind == "smoke") {
                    if(prop.Lit) {
                        Next();
                        if(Look.PanelChoice("熄灭", third, false, FontAwesomeIcon.FireExtinguisher)) scene.SetLit(me.Address, prop.Id, false);
                        Look.PanelOutline(false);
                    }
                    Gap();
                    if(!prop.Mouth) {
                        // (how it's held)
                        var each = (width - (RpPoseOrder.Length - 1) * gap) / RpPoseOrder.Length;
                        foreach(var i in RpPoseOrder) {
                            if(i > 0) ImGui.SameLine();
                            if(Look.PanelChoice(RpPoseNames[i], each, prop.Pose == i)) propDoings.RpPoseSet(prop, i);
                            Look.PanelOutline(prop.Pose == i);
                            if(ImGui.IsItemHovered()) PluginTip.Text(RpPoseTips[i]);
                        }
                    }
                    InLips(prop);
                    if(PropScene.BurnsDown(prop)) RpBurnSettings(width, gap);
                }
                if(unlit != null) {
                    Next();
                    if(Look.PanelChoice("点燃" + RpName(unlit.P.Type).ToLowerInvariant(), third * 1.5f, false, FontAwesomeIcon.Smoking)) propDoings.RpDo(unlit, Use.LightUp, prop.Id);
                    Look.PanelOutline(false);
                }
                // (what it can have in it and on it: ice, a straw, all of it)
                var tops = PropMenus.RpTops(prop);
                if(tops.Can != 0) {
                    Next();
                    var any = tops.On != 0;
                    if(Look.PanelChoice("配料", third, any, FontAwesomeIcon.Lemon)) ImGui.OpenPopup("##rptops");
                    Look.PanelOutline(any);
                    if(ImGui.IsItemHovered()) PluginTip.Text("冰块、吸管、奶油、果片等：另一只手会为你加上。");
                    if(PluginTip.BeginPopup("##rptops")) { menus.RpDrawTops(held, tops); PluginTip.EndPopup(); }
                }
                // (nothing's poured into a bottle)
                if(PropScene.PoursOut(prop.Rig) && !prop.Rig.Can && prop.Fill < .98f) {
                    Next();
                    if(Look.PanelChoice("装满", third, false, FontAwesomeIcon.Fill)) scene.Stock(me.Address, prop.Id, prop.Capacity, prop.Liquid);
                    Look.PanelOutline(false);
                }
                if(PropScene.Open(prop.Rig)) {
                    Next();
                    if(Look.PanelChoice("加料", third, false, FontAwesomeIcon.EyeDropper)) ImGui.OpenPopup("##rpadd");
                    Look.PanelOutline(false);
                    if(ImGui.IsItemHovered()) PluginTip.Text("吧台或厨房里的任意原料：另一只手会倒入杯中。按住越久倒得越多。");
                    if(PluginTip.BeginPopup("##rpadd")) { if(menus.RpDrawAdd(em, out var slowly) is { } thing) propDoings.Drinks.RpAdd(held, thing, slowly); PluginTip.EndPopup(); }
                    if(prop.Fill > 0) {
                        Next();
                        if(Look.PanelChoice("搅拌", third, false, FontAwesomeIcon.UtensilSpoon)) propDoings.RpStir(held);
                        Look.PanelOutline(false);
                    }
                }
                if(prop.Type == "rp_highball") {
                    Next();
                    if(Look.PanelChoice("气泡", third, prop.Fizzy, FontAwesomeIcon.Soap)) scene.SetFizz(me.Address, prop.Id, !prop.Fizzy);
                    Look.PanelOutline(prop.Fizzy);
                    if(ImGui.IsItemHovered()) PluginTip.Text("加入气泡水效果。");
                }
            }
            if(prop.Capacity <= 0) return;
            if(prop.Rig.Kind == "drink") {
                // (what it is, apart from what's done with it)
                Gap();
                if(!prop.Rig.Can) Colours(prop);
                // (how much, how strong: by what's poured into it)
                ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
                ImGui.TextUnformatted(prop.Fill <= .001f ? "空杯" : prop.Strength < .005f ? FormattableString.Invariant($"液量 {prop.Fill * 100:0}%，无酒精") : FormattableString.Invariant($"液量 {prop.Fill * 100:0}%，{RpStrength.Name(prop.Strength)}，酒精度 {prop.Strength * 100:0.#}%") + (prop.Wakes * prop.Ml < 1 ? string.Empty : FormattableString.Invariant($"，{prop.Wakes * prop.Ml:0} 毫克咖啡因")));
                ImGui.PopStyleColor();
            }
        }
    }
}

internal sealed partial class PropHandles {
    // ---- the hands' handles, and a glass being put down (while the window's open)

    private bool rpEditDirty;

    private void SetRpEdit(string name, int side, SignEditData edit) {
        if(SignEditClamp(edit) is not { } e) return;
        (config.RpEdits ??= new())[$"{name}:{side}"] = SignEditKept(e);
        rpEditDirty = true;
    }

    internal void Draw(bool aiming, bool windowOpen, long rpGrabPlaceAt) {
        if(aiming || propOffers.RpTheirsHover(placedProps.IsPlacing || placedProps.IsSliding, grabbing.GrabPressed, windowOpen)) RpPlacedNone(); else RpPlacedHover();
        if(rpEditDirty && mouseOwner.Dragging is not (MouseOwner.Kind.PropHand or MouseOwner.Kind.Elbow)) { rpEditDirty = false; Save(); }
        // (being put down: from the bubble too, the window shut)
        if(placedProps.IsPlacing && !GameGui.GameUiHidden && SelfActor() is { } placer) { mouseOwner.End(MouseOwner.Kind.PropHand); RpPlaceClick(placer.Address); return; }
        if(!placedProps.IsPlacing && !placedProps.IsSliding && Environment.TickCount64 - leanView.LastLook > 200) surfaceLook.Drop();
        if(!windowOpen || GameGui.GameUiHidden || SelfActor() is not { } me || !Root(me.Address, out var rootAt, out var rootTurn, out var rootScale)) {
            mouseOwner.End(MouseOwner.Kind.PropHand);
            placedProps.StopPlacing();
            if(!OverPlaced && !placedProps.IsSliding && Environment.TickCount64 - rpGrabPlaceAt > 120) propGhost.Drop();
            return;
        }
        if(overlay.Has(OverlayLayer.Prop) && !OverPlaced && !placedProps.IsSliding && Environment.TickCount64 - rpGrabPlaceAt > 120) propGhost.Drop();
        var anyHeld = false;
        for(var side = 0; side < 2; side++) {
            var handle = new MouseOwner.Handle(MouseOwner.Kind.PropHand, me.Address, side);
            if(props.Has(me.Address, side) is not { } item || propHands.RpArmOf(me.Address, side) is not { } arm || renderFrame - arm.Joints.Frame > 3 || !mouseOwner.Allows(handle, item.P.Busy && !PhoneInUse.Is(item.P, props.Scene))) continue;
            var world = rootAt + Vector3.Transform(arm.GizmoAt * rootScale, rootTurn);
            if(PoseHandle(handle, world, out var move, out var turn, out var held)) {
                var frame = Quaternion.Normalize(rootTurn * arm.Heading);
                var edit = propHands.PhoneInUse.Told(item, propHands.RpEditOf(item));
                SetRpEdit(PhoneInUse.NameOf(item.P, props.Scene), side, edit with {
                    Move = edit.Move + Vector3.Transform(move, Quaternion.Inverse(frame)) / rootScale / MathF.Max(arm.Length, .01f),
                    Turn = Quaternion.Normalize(Quaternion.Inverse(frame) * turn * frame * edit.Turn),
                });
            }
            anyHeld |= held;
        }
        if(!anyHeld) mouseOwner.End(MouseOwner.Kind.PropHand);
        for(var side = 0; side < 2; side++)
            if(props.Held(me.Address, side) is { } item && propHands.RpArmOf(me.Address, side) is { } arm) {
                var edit = propHands.RpEditOf(item);
                if(grabbing.ElbowHandle("prop", me.Address, side, arm.Joints, edit.Swing, false, out var swing)) SetRpEdit(RpHoldType(item.P), side, edit with { Swing = swing });
            }
    }

    /// <summary>A hand's handle - the hand itself lit, or a circle: dragged, turned, pushed away with the wheel. True: moved -
    /// how far and how it's turned (the world's).</summary>
    private bool PoseHandle(MouseOwner.Handle handle, Vector3 world, out Vector3 move, out Quaternion turn, out bool held) {
        (move, turn, held) = (Vector3.Zero, Quaternion.Identity, false);
        if(!GameGui.WorldToScreen(world, out var screen)) return false;
        var who = handle.Who;
        var side = handle.Side;
        var mine = mouseOwner.Owns(handle);
        var io = ImGui.GetIO();
        var scale = UiScale;
        var radius = 22 * scale;
        var off = Vector2.Distance(io.MousePos, screen) - radius;
        var own = handleGhost.HandleReady(who, side, PosePart.Hand) && handleGhost.MouseOffHand(who, side, io.MousePos, out off);
        var circle = !own || !handleGhost.HandleSeen(who, side, PosePart.Hand);
        var over = off <= 3 * scale;
        if(!mine && (off > 50 * scale || mouseOwner.BlocksGrab)) return false;
        if(own) {
            handleGhost.LightHandle(who, side, PosePart.Hand, off, over, mine);
            if(!mine && !over && !circle) return false;
        }
        ImGui.SetNextWindowPos((own && (mine || over) ? io.MousePos : screen) - new Vector2(radius), ImGuiCond.Always);
        ImGui.SetNextWindowSize(new Vector2(radius * 2), ImGuiCond.Always);
        UiTheme.PinToMainViewport();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        bool hovered = false, changed = false;
        if(ImGui.Begin($"##prophand{side}", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking)) {
            ImGui.InvisibleButton("##handle", new Vector2(radius * 2), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
            hovered = ImGui.IsItemHovered();
            if(ImGui.IsItemActivated() && mouseOwner.TryTake(handle, right: !ImGui.IsMouseClicked(ImGuiMouseButton.Left))) mine = true;
            held = ImGui.IsItemActive() && mine;
            if(hovered || held) {
                mouseOwner.BlockGrab();
                PluginTip.Show("手部", null, ("移动", "左键拖动"), ("旋转", "右键拖动"), ("翻滚", "Shift + 右键"), ("拉近/推远", "滚轮"));
            }
            if(held && io.MouseDelta != Vector2.Zero) {
                if(!mouseOwner.Right) changed = handleScreen.ScreenMove(world, io.MouseDelta, out move);
                else if(handleScreen.ScreenWays(world, out var right, out var down)) {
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
