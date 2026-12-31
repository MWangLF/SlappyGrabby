using System;
using Dalamud.Interface;
using static GrabbySlappy.HonorificPage;

namespace GrabbySlappy;

internal sealed partial class OptionsWindow {
    private enum Page { Favorites, General, Interface, Notifications, Keybinds, Honorific, Grab, Walking, Consent, Undress, DPS, Toys, Sound, Stats, Dependencies, Diagnostics }
    private static readonly (Page Page, string Chapter, string Label, FontAwesomeIcon Icon)[] Pages = {
        (Page.Favorites, "", "收藏", FontAwesomeIcon.Star),
        (Page.General, "通用", "通用", FontAwesomeIcon.Cog),
        (Page.Interface, "通用", "界面", FontAwesomeIcon.Desktop),
        (Page.Notifications, "通用", "通知", FontAwesomeIcon.Bell),
        (Page.Keybinds, "通用", "按键", FontAwesomeIcon.Keyboard),
        (Page.Honorific, "通用", "Honorific", FontAwesomeIcon.IdBadge),
        (Page.Grab, "互动", "抓取", FontAwesomeIcon.HandPointer),
        (Page.Walking, "互动", "行走", FontAwesomeIcon.Walking),
        (Page.Consent, "互动", "授权", FontAwesomeIcon.UserShield),
        (Page.Undress, "互动", "脱衣", FontAwesomeIcon.Tshirt),
        (Page.DPS, "进阶", "DPS (18+)", FontAwesomeIcon.Fire),
        (Page.Toys, "进阶", "设备", FontAwesomeIcon.Plug),
        (Page.Sound, "系统", "音效", FontAwesomeIcon.VolumeUp),
        (Page.Stats, "系统", "统计", FontAwesomeIcon.ChartBar),
        (Page.Dependencies, "系统", "其他插件", FontAwesomeIcon.PuzzlePiece),
        (Page.Diagnostics, "系统", "诊断信息", FontAwesomeIcon.Bug),
    };

    // (18+: these pages whole. The options are marked one by one, those on them too: tests/AdultOptions has both lists, what's marked and what
    // never may be. Permissions, DPS on or off and "Stop all toys" stay in sight)
    private static bool NsfwPage(Page page) => page is Page.Undress or Page.DPS or Page.Toys;

    private enum Control { Toggle, Jobs, Huds, Slider, Permission, Touch, Display, Binding, Editor, Colour, Choice }
    private sealed record Option(Page Page, string Group, string Id, string Title, string Description, string Keywords,
        Func<Settings, float>? Read = null, Action<Settings, float>? Write = null, Control Kind = Control.Toggle,
        float Min = 0, float Max = 1, string Format = "", string Tip = "", string Warning = "",
        Func<Settings, string?>? Requires = null, int Detail = -1, KeyList.Row? Key = null, Tint? Colour = null, string[]? Choices = null, Func<Settings, bool>? Shown = null, bool Nsfw = false) {
        internal string Index { get; } = $"{Page} {Group} {Title} {Description} {Keywords} {Tip} {Warning}";
        internal string Heading { get; } = $"{Page}  /  {Group}";
    }

    private delegate ref bool Flag(Settings settings);
    private delegate ref System.Numerics.Vector3 Tint(Settings settings);

    private static Option Binding(KeyList.Row key, string group, string label, string description) =>
        new(Page.Keybinds,group,key.Id,label,description,"keyboard hotkey shortcut mouse 按键 快捷键 鼠标",
            c=>key.Field(c),(c,v)=>key.Field(c)=(int)v,Control.Binding,Key:key);

    private static Option Toggle(Page page, string group, string id, string label, string description, string tags, Flag field,
        string tip = "", string warning = "", Func<Settings, string?>? requires = null) =>
        new(page, group, id, label, description, tags, c => field(c) ? 1 : 0, (c,v) => field(c) = v != 0,
            Control.Toggle, Tip: tip, Warning: warning, Requires: requires);

    private static Option PreviewColour(string id, string label, string description, Tint field) =>
        new(Page.Grab, "预览", id, label, description, "hand preview ghost color hue red blue 手部 预览 颜色", Kind: Control.Colour,
            Requires: c => !c.DrawInPicture ? PictureNeeded : c.ShowHandPreview || c.ShowPosePreview ? null : "请先启用任一手部预览。", Colour: field);

    private const string PictureNeeded = "请先启用「在游戏画面中绘制」。";

    private static Option Note(string id, string label, string description, Settings.NoteWays way) =>
        new(Page.Notifications, "按键状态提示", id, label, description, "mirror hands hand lock status notes 镜像 手部锁定 状态提示",
            c => (c.StatusNoteWays & way) != 0 ? 1 : 0,
            (c,v) => c.StatusNoteWays = v != 0 ? c.StatusNoteWays | way : c.StatusNoteWays & ~way);

    private const string PermissionTags = "sync pair auto accept allow ask deny block 同步 配对 自动 允许 询问 拒绝";
    private const string AutoPairsFollow = " 对自动配对玩家，与此处默认设置相同的项不会单独固定，会随此默认项一起变动。";

    private static Option Permission(string id, string label, string description, Flag allow, Flag deny) =>
        new(Page.Consent, "默认权限", id, label, description, PermissionTags,
            c => allow(c) ? 0 : deny(c) ? 2 : 1,
            (c,v) => { allow(c) = v == 0; deny(c) = v == 2; },
            Control.Permission,
            Tip: "允许：不弹窗直接同意。询问：收到请求时弹窗。拒绝：自动拒绝请求。已单独设置的配对权限仍优先。" + AutoPairsFollow);

    /// <summary>One nobody's asked about: allowed or not.</summary>
    private static Option Unasked(string id, string label, string description, string tags, Func<Settings, bool> allowed, Action<Settings, bool> allow) =>
        new(Page.Consent, "默认权限", id, label, description, PermissionTags + " " + tags,
            c => allowed(c) ? 0 : 2, (c,v) => allow(c, v == 0), Control.Touch,
            Tip: description + " 该项不会弹出请求确认框。" + AutoPairsFollow);

    private static Option Detail(int id, string name, string tags, string warning = "") =>
        new(Page.DPS, "互动设置", "dps." + id, name, "",
            DpsSectionResets.TryGetValue(id, out var fields) ? tags + " " + string.Join(" ",fields) : tags,
            Kind: Control.Editor, Detail: id, Warning: warning, Nsfw: true);

    private static string? HeadRequired(Settings c) => c.PovHead ? null : "请先启用「第一人称下隐藏头部」。";
    private static string? SoundRequired(Settings c) => c.SoundDps ? null : "请先启用「DPS 音效」。";

    private void FindSettings(string query) {
        matches.Clear();
        if(query.Length == 0) return;
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach(var option in Catalog)
            if(Matches(option.Index, words)) matches.Add(option);
    }

    private static bool Matches(string index, string[] words) {
        foreach(var word in words)
            if(!index.Contains(word, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static readonly Option EmoteOption = new(Page.Consent, "默认权限", "PairEmotes", "双人动作",
        "响应收到的双人动作邀请。", "pair emotes signs gestures auto join invite allow ask deny block 双人动作 邀请 手势 自动 加入 允许 询问 拒绝",
        c => (int)c.PairEmotes, (c,v) => c.PairEmotes = (Settings.EmotePolicy)(int)v, Control.Permission,
        Tip: "允许：双手空闲时自动加入。询问：弹出请求提示。拒绝：静默拒绝。单人权限设置优先级更高。");

    private static readonly Option AnimOption = new(Page.Consent, "默认权限", "AnimSync", "动画同步",
        "响应他人通过 Plappy 向你发起的双人动画。", "plappy pair animation emote dance pose allow ask deny block 动画 同步 双人",
        c => (int)c.AnimSync, (c,v) => c.AnimSync = (Settings.EmotePolicy)(int)v, Control.Permission,
        Tip: "允许时自动加入，但若会打断你当前正在播放的动画仍会先询问；询问会弹出请求；拒绝会静默忽略。需要双方均安装 Plappy 插件，单人权限优先于此处设置。");

    private static readonly Option[] Catalog = {
        Toggle(Page.General, "插件", "Enabled", "启用插件", "关闭会结束当前互动并断开同步。", "enable plugin on off pause 开启 关闭 暂停", c => ref c.Enabled,
            "战斗中与 PvP 中互动始终禁用。"),
        Toggle(Page.General, "插件", "InGpose", "允许在集体动作中使用", "在集体动作中也可以抓取和拍打。", "gpose camera photo 集体动作 拍照", c => ref c.InGpose),
        Toggle(Page.General, "集体动作", "AutoTargetNewActors", "自动选中新生成的演员", "在集体动作中，将新生成的复制体或 MCDF 演员自动设为相机目标。", "gpose camera target clone mcdf actor 集体动作 目标 演员 复制体", c => ref c.AutoTargetNewActors),
        Toggle(Page.General, "插件", "InDuty", "允许在副本中使用", "在非战斗状态下可以抓取和拍打。", "duty dungeon instance 副本", c => ref c.InDuty,
            "在副本或 PvP 中无法被牵手或牵引绳带着走。"),
        Toggle(Page.General, "功能", "DpsOn", "动态插入系统（18+）", "启用 DPS 互动并向配对玩家显示。", "dps", c => ref c.DpsOn),
        Toggle(Page.Interface, "游戏界面", "ServerInfoBar", "服务器信息栏", "在游戏服务器信息栏显示附近配对玩家数量。", "dtr online count sync", c => ref c.ServerInfoBar,
            "点击该条目可打开或关闭主窗口。"),
        Toggle(Page.Interface, "名牌状态", "ShowStatuses", "显示配对玩家状态", "在配对玩家名牌上方显示对方选择的状态。", "nameplate name plate afk status line 名牌 状态", c => ref c.ShowStatuses,
            "你自己的状态始终会显示。可在主窗口点击「状态」按钮进行选择。"),
        Toggle(Page.Interface, "名牌状态", "ShowAdultStatuses", "显示 18+ 状态", "同时显示配对玩家的 18+ 名牌状态。", "nameplate name plate adult nsfw status line 名牌 状态", c => ref c.ShowAdultStatuses,
            "状态仅作展示，不代表授权，也不会改变任何权限。", requires: c => c.ShowStatuses ? null : "请先启用「显示配对玩家状态」。"),
        Toggle(Page.Interface, "18+ 选项", "ShowNsfwOptions", "显示 18+ 选项", "在窗口与菜单中显示 DPS、脱衣与玩具选项。", "adult nsfw sfw hide dps undress toys 成人 隐藏", c => ref c.ShowNsfwOptions,
            "关闭时：除已单独允许的配对外，DPS、脱衣、玩具、18+ 牵引绳及倒挂抱姿请求也会被自动拒绝。权限、提问与停止按钮仍保留。"),
        new(Page.Interface, "游戏界面", "RpGameKeyboard", "小游戏键盘布局",
            "「自动」跟随 Windows 设置。也可选择 QWERTY（WASD）或 AZERTY（ZQSD）以修正赛车操控与键位提示。",
            "keyboard layout minigames kart race keys fight movement qwerty azerty wasd zqsd 键盘 布局 小游戏 赛车",
            c => c.RpGameKeyboard is 1 or 2 ? c.RpGameKeyboard : 0, (c,v) => c.RpGameKeyboard = (int)v,
            Control.Choice, Choices: new[] { "自动", "QWERTY", "AZERTY" }),
        Toggle(Page.Interface, "游戏界面", "RpGameHidesHud", "游玩小游戏时隐藏界面栏", "赛车或坐上牌桌/棋桌/台球桌时自动隐藏血条、目标栏和热键栏，不会隐藏聊天框。", "games hud ui race kart pool poker chess minigame 小游戏 隐藏 界面", c => ref c.RpGameHidesHud),
        Toggle(Page.Interface, "第一人称", "PovHead", "第一人称下隐藏头部", "在本地隐藏你自己的头部、头发和帽子。", "pov+ camera", c => ref c.PovHead,
            "仅在你的屏幕上缩小并下移头部。", "使用 POV+ 插件时仍可能看到部分头部。"),
        new(Page.Interface, "第一人称", "PovHeadSink", "头部下移", "在第一人称下将头部向下移动。", "camera pov", c=>c.PovHeadSink,(c,v)=>c.PovHeadSink=v,
            Control.Slider,-50,100,"%.0f 厘米", Requires:HeadRequired),
        new(Page.Interface, "第一人称", "PovHeadSize", "头部大小", "", "camera pov", c=>c.PovHeadSize,(c,v)=>c.PovHeadSize=v,
            Control.Slider,1,100,"%.0f%%", Requires:HeadRequired),
        Toggle(Page.Interface, "RP 道具", "RpBubble", "道具气泡", "在屏幕上显示当前手持道具的快捷气泡。点击使用，悬停展开更多，拖动移动位置，滚轮缩放大小。", "rp drink smoke cigarette button heart 道具 气泡 饮品 香烟", c=>ref c.RpBubble),
        Toggle(Page.Interface, "RP 道具", "RpLoose", "轻量模型", "用于道具、手机、玩具、牵引绳和液体，可同时容纳更多物体。若不显示请关闭此项。", "rp prop model weapon character slot invisible toy leash phone liquid 轻量 模型 道具 武器", c=>ref c.RpLoose),
        Toggle(Page.Interface, "RP 道具", "FetchPropsAhead", "提前下载道具模型", "关闭后，仅在你或附近玩家首次使用某个道具时才下载。", "rp prop model download fetch internet data github 下载 道具 模型", c=>ref c.FetchPropsAhead),
        Toggle(Page.Interface, "RP 道具", "FetchBubble", "下载进度气泡", "下载道具时在屏幕上显示进度气泡，可拖动移动位置。", "rp prop model download progress fetch 下载 气泡 进度", c=>ref c.FetchBubble),
        new(Page.Interface, "RP 道具", "RpBubbleScale", "气泡大小", "也可以直接在气泡上滚动鼠标滚轮调整。", "rp prop size scale 气泡 大小", c=>c.RpBubbleScale,(c,v)=>c.RpBubbleScale=v,
            Control.Slider,BubbleLeast,BubbleMost,"%.2fx", Requires:c=>c.RpBubble ? null : "请先启用「道具气泡」。"),
        new(Page.Interface, "RP 道具", "RpBubbleOpacity", "气泡透明度", "", "rp prop transparent opacity 气泡 透明", c=>c.RpBubbleOpacity,(c,v)=>c.RpBubbleOpacity=v,
            Control.Slider,.1f,1,"%.2f", Requires:c=>c.RpBubble ? null : "请先启用「道具气泡」。"),
        Toggle(Page.Notifications, "聊天", "ChatMuted", "关闭聊天提示", "隐藏除命令帮助外的插件聊天提示。", "quiet silence", c=>ref c.ChatMuted),
        Note("NotesScreen","屏幕悬浮提示","在游戏画面上显示手部锁定与镜像抓取状态。",Settings.NoteWays.OnScreen),
        Toggle(Page.Notifications,"按键状态提示","NotesLocked","锁定位置","将提示固定在当前位置。", "move drag",c=>ref c.NotesLocked,
            requires:c=>(c.StatusNoteWays & Settings.NoteWays.OnScreen)!=0 ? null : "请先启用「屏幕悬浮提示」。"),
        Note("NotesToast","弹出通知","在 Dalamud 通知中显示已开启的模式。",Settings.NoteWays.Toast),
        Note("NotesBar","服务器信息栏","点击 L 或 M 图标可切换对应模式。",Settings.NoteWays.InfoBar),
        Toggle(Page.Notifications,"按键状态提示","HideLockNote","隐藏手部锁定提示","", "keybind note",c=>ref c.HideLockNote),
        Toggle(Page.Notifications,"按键状态提示","HideMirrorNote","隐藏镜像抓取提示","", "keybind note",c=>ref c.HideMirrorNote),
        new(Page.Keybinds,"生效条件","Keys","适用职业","选择哪些职业可以使用快捷键。", "hotkeys jobs conditions", Kind:Control.Jobs),
        new(Page.Keybinds,"生效条件","KeybindHuds","界面布局","不勾选任何项表示在所有布局中生效。", "hotkeys conditions hud", c=>c.KeybindHuds,(c,v)=>c.KeybindHuds=(int)v,Control.Huds),
        Toggle(Page.Keybinds,"生效条件","KeybindNoWeapon","需要收起武器","拔出武器时禁用快捷键。","hotkeys",c=>ref c.KeybindNoWeapon),
        Toggle(Page.Keybinds,"生效条件","OverrideGameKeybinds","覆盖游戏按键","防止已绑定的 Slappy 按键同时触发游戏动作。","modifier conflict shortcuts",c=>ref c.OverrideGameKeybinds,KeyConditions.OverrideGameKeybindsTip),
        Binding(KeyList.LeftHand,"手部","左手","配合抓取键使用。"),
        Binding(KeyList.RightHand,"手部","右手","配合抓取键使用。"),
        Binding(KeyList.Slide,"手部","滑动手掌","沿皮肤滑动手掌或嘴唇。"),
        Binding(KeyList.Grab,"手部","抓取 / 拍打","按住后轻点为拍打，长按为抓取。"),
        Binding(KeyList.Group,"手部","双手抓取","同时抓取两侧部位。"),
        Binding(KeyList.HandLock,"手部","手部锁定","松开鼠标后手部继续保持抓取。"),
        Binding(KeyList.UpDownMirror,"手部","镜像抓取","让双手向相反方向移动。"),
        Binding(KeyList.LetGo,"手部","全部松开","松开所有抓取与互动。"),
        Binding(KeyList.Kiss,"身体","亲吻","配合左手按键使用。"),
        Toggle(Page.Keybinds,"身体","KissToggle","亲吻切换模式","按一次开始、再按一次结束，无需长按。","",c=>ref c.KissToggle),
        Binding(KeyList.LipKiss,"身体","目标唇吻","亲吻目标或距离最近的玩家。"),
        Toggle(Page.Keybinds,"身体","LipKissToggle","目标唇吻切换模式","按一次开始、再按一次结束，无需长按。","",c=>ref c.LipKissToggle),
        Binding(KeyList.Hug,"身体","拥抱","拥抱当前目标。"),
        Binding(KeyList.Crouch,"身体","俯身下蹲","配合鼠标滚轮使用。"),
        Binding(KeyList.Undress,"身体","脱衣","抓取衣物部位时按下触发。") with { Nsfw = true },
        Binding(KeyList.HoldHands,"同行","牵手","牵住目标或附近允许的配对玩家的手。"),
        Binding(KeyList.Carry,"同行","抱起","抱起或放下当前目标。"),
        Binding(KeyList.TailDrag,"同行","牵尾拖动","对着目标使用。"),
        Binding(KeyList.Leash,"同行","牵引绳","打开牵引绳菜单。"),
        Binding(KeyList.Climax,"DPS","高潮","") with { Nsfw = true },
        Binding(KeyList.Cum,"DPS","射精","") with { Nsfw = true },
        Binding(KeyList.CumAim,"DPS","定向射精","") with { Nsfw = true },
        Binding(KeyList.Milk,"DPS","挤奶","需在「液体」设置中启用乳汁相关选项。") with { Nsfw = true },
        Binding(KeyList.ToyMotion,"DPS","玩具动作","让手持玩具在最近的部位抽插移动。") with { Nsfw = true },
        Binding(KeyList.PhoneAim,"其他","镜头瞄准（自拍）","按住瞄准，轻按恢复对准自己。"),
        Binding(KeyList.ToysStop,"其他","停止所有设备","立即停止所有玩具与设备并断开连接。"),
        Toggle(Page.Grab,"预览","DrawInPicture","在游戏画面中绘制","用于手部预览、烟雾、倒酒液流以及醉酒/抽嗨/咖啡因画面效果。如果因此崩溃请关闭此项。", "overlay gpu graphics card crash ghost smoke pour drunk high directx 画面 叠加 绘制 烟雾 预览",c=>ref c.DrawInPicture,
            tip:"关闭此项或关闭两项预览时：手搭物体与放下道具将退回使用游戏碰撞检测，精度会有所下降。"),
        Toggle(Page.Grab,"预览","ShowHandPreview","抓取手部预览","瞄准抓取或拍打时显示手部将会落下的位置。", "ghost hover slap gpu graphics card 预览 抓取 拍打",c=>ref c.ShowHandPreview,
            warning:"性能开销较高，仍在开发中。",requires:c=>!c.DrawInPicture ? PictureNeeded : c.UseHands ? null : "请先启用「用手抓取」。"),
        Toggle(Page.Grab,"预览","ShowPosePreview","姿势调整手部预览","悬停在手势或玩具手部时高亮显示以便拖动；关闭时改用圆圈标记。", "ghost hover sign toy hand handle circle edit pose gpu 姿势 手势 玩具 预览",c=>ref c.ShowPosePreview,
            warning:"仍在开发中。",requires:c=>c.DrawInPicture ? null : PictureNeeded),
        PreviewColour("HandPreviewColor","预览颜色","",c=>ref c.HandPreviewColor),
        PreviewColour("HandPreviewFarColor","够不到时的颜色","超出距离时预览会以此颜色闪烁。",c=>ref c.HandPreviewFarColor),
        Toggle(Page.Grab,"动作","GrabCrouchOn","弯腰跪下以便够到","抓取位置够不到时自动弯腰或跪下。", "kneel",c=>ref c.GrabCrouchOn,warning:"实验性功能。角色可能会向前迈步靠近。"),
        Toggle(Page.Grab,"动作","KissCrouch","弯腰跪下亲吻","调整高度以便亲吻目标。", "kneel",c=>ref c.KissCrouch),
        Toggle(Page.Grab,"动作","GrabObjects","手搭物体","扶住周围的墙壁、桌子等物体。俯身键 + 滚轮：俯身靠上去。悬停脚部或膝盖可调整腿部姿势。", "surface wall table furniture lean touch rail 墙壁 桌子 家具 扶靠 腿部",c=>ref c.GrabObjects),
        Toggle(Page.Grab,"动作","GrabApproach","走过去抓够不到的人","自动走近手臂够不到的目标。", "approach",c=>ref c.GrabApproach),
        Toggle(Page.Grab,"动作","GrabTwist","转向正在抓取的对象","身体转向正在抓取的位置。", "rotation twist",c=>ref c.GrabTwist),
        Toggle(Page.Grab,"体型适配","MeasuredSpots","适配角色体型","根据各角色实际 Mod 体型自动调整抓取、夹紧与 DPS 位置。", "measured spots dps pussy butthole anus breasts butt shaft tail ears ape 体型 适配 测量",c=>ref c.MeasuredSpots,
            "你手动设置的 DPS 位置会被保留；体型测量完成前会先使用默认位置。"),
        Toggle(Page.Grab,"头发","HairOff","禁止抓我的头发","手会落到头发下面的头部。", "ignore hair",c=>ref c.HairOff),
        Toggle(Page.Walking,"牵手","FollowThroughDoors","跟随穿门与跨区","当领路人穿过门、切换区域或使用以太之光时，自动跟随前往。", "house room apartment ward zone line teleport shard aethernet leash carry travel 穿门 跨区 房屋 公寓 以太之光 跟随",c=>ref c.FollowThroughDoors,
            "角色会自动走过去并在游戏菜单中选择对应路线，仅使用免费路线；手动移动或按 Esc 可随时停止。", "需要双方均开启此项。被你领路的伙伴会收到你的去向。", requires:c=>c.WalkWithPair ? null : "请先启用「与配对玩家同行」。"),
        Toggle(Page.Walking,"牵手","DelayedFollowing","延迟随机跟随","比同行伙伴稍晚一点起步、转向和停下。", "random walking",c=>ref c.DelayedFollowing,
            "每次延迟会略微随机浮动，仅影响你自己的角色。", "实验性功能。仅对牵手生效，不含牵引绳。"),
        new(Page.Walking,"牵手","DelayedFollowSeconds","跟随延迟","", "late",c=>c.DelayedFollowSeconds,(c,v)=>c.DelayedFollowSeconds=v,
            Control.Slider,0.05f,1,"%.2f 秒", Requires:c=>c.DelayedFollowing ? null : "请先启用「延迟随机跟随」。"),
        new(Page.Consent,"请求方式","ConsentNotifications","授权请求方式","关闭弹出提示即视为拒绝。", "notifications toast centered window popup",
            c=>(int)c.ConsentNotifications,(c,v)=>c.ConsentNotifications=(Settings.ConsentDisplay)(int)v,Control.Display),
        Permission("手部","手部","牵手并一起行走。",c=>ref c.DefHandsOk,c=>ref c.AutoDenyHands),
        Permission("牵引绳","牵引绳","被其他玩家用牵引绳牵着走。",c=>ref c.DefLeashOk,c=>ref c.AutoDenyLeash),
        Permission("抱起","抱起","被抱起或牵尾拖动。",c=>ref c.DefCarryOk,c=>ref c.AutoDenyCarry),
        Permission("亲吻","亲吻","接受他人的亲吻。",c=>ref c.DefKissOk,c=>ref c.AutoDenyKiss),
        Permission("脱衣","脱衣","允许通过 Glamourer 脱去衣物。",c=>ref c.DefUndressOk,c=>ref c.AutoDenyUndress),
        Permission("DPS","DPS","开始 DPS 互动。",c=>ref c.DefDpsOk,c=>ref c.AutoDenyDps),
        EmoteOption,
        AnimOption,
        Unasked("触碰","触碰","允许对方抓取与拍打你。","hands 触碰",c=>c.DefTouchOk,(c,v)=>c.DefTouchOk=v),
        Unasked("Throws","投掷物","允许他人投掷的物品砸中你。","props throw knock back 投掷 砸中",c=>c.DefThrows,(c,v)=>c.DefThrows=v),
        Unasked("Fluids","18+ 液体","允许他人的液体落在你身上。","nsfw adult cum effects vfx 液体 精液",c=>c.DefFluids,(c,v)=>c.DefFluids=v),
        Toggle(Page.Undress,"衣物","PartialUndress","局部脱衣","只隐藏手所在位置的局部衣物。", "glamourer mod",c=>ref c.PartialUndress,
            warning:"需要你的服装 Mod 提供对应的局部部件选项。") with { Nsfw = true },
        new(Page.Undress,"衣物层","衣物层","衣物层配置","","clothing layers underwear naked layer item dye glamourer 内衣 裸体 染色",Kind:Control.Editor,Nsfw:true),
        Toggle(Page.DPS,"行为","AutoAlign","自动对齐","攻受双方开始互动时自动对齐位置。", "simpleheels",c=>ref c.AutoAlign,
            "通过 SimpleHeels 对齐并同步重新开始动画。") with { Nsfw = true },
        Toggle(Page.DPS,"行为","DpsAutoOpen","自动打开 DPS 窗口","开始互动时自动打开 DPS 窗口。", "window",c=>ref c.DpsAutoOpen) with { Nsfw = true },
        new(Page.DPS,"行为","DpsRestHands","空闲手搭在对方身上","DPS 期间空闲的手自动放置的位置。","hips thighs butt breasts hold arms 空闲手 搭手 扶腰",
            c=>Math.Clamp(c.DpsRestHands,0,RestingHands.DpsRestNames.Length-1),(c,v)=>c.DpsRestHands=(int)v,Control.Choice,
            Tip:"每只手会自然搭在离自己最近的一侧；手动移开后直到本次 DPS 结束都不会再放回。",Warning:"实验性功能。",
            Requires:c=>c.MeasuredSpots ? null : "请先在「抓取」中启用「适配角色体型」。",Choices:RestingHands.DpsRestNames,Nsfw:true),
        new(Page.DPS,"配置","配置","DPS 配置","调整部位位置、预设与对齐测试。","dps configurations presets gpose give receive poses group spots 穴预设",Kind:Control.Editor,Nsfw:true),
        Detail(0,"手部","hands stroke finger tapping motion speed offset thickness left right 撸动 指交 拍弄"),
        Detail(3,"晃动","jiggle physics reactions strength 物理 身体反应"),
        Detail(4,"隆起","bulge belly depth 腹部 深度"),
        Detail(5,"口交","blowjob oral jaw mouth throat 头部起伏 喉部"),
        Detail(16,"乳交","titjob chest breasts 胸部"),
        Detail(15,"舔穴","licking rimjob pussy anus 阴部 后庭 舌头"),
        Detail(6,"后庭","anus opening gape belly filling strength 张开 腹部 填充 强度"),
        Detail(7,"阴部","pussy opening gape belly filling strength 张开 腹部 填充 强度"),
        Detail(8,"面部表情","facial expressions face reactions tongue drool 吐舌 口水"),
        Detail(10,"卡点位置","knot lock 卡点","实验性功能，后续行为可能调整。"),
        Detail(14,"高潮","climax heart sequence 心形"),
        Detail(18,"液体","liquids milk squirt floor fade droplets ropes puddles dynamic filling internal 喷液 乳汁 滴奶 地面 淡化 液滴 丝束 积液 动态填充 体内"),
        Detail(12,"射精","cum drip test 颜色 丝束 液滴"),
        Detail(13,"柱体","shaft cage chastity soft customize+ spacing resting bend curve 弯曲"),
        Detail(11,"布娃娃","dangling limbs dangle 松垂"),
        Detail(17,"音效","sounds audio volume moan echo impact slap gag distance range pitch voice mute 撞击 叫声 混响"),
        new(Page.Toys,"设备","设备","玩具连接与路由","需要在本机运行 Intiface Central。", "toys vibrator intiface address server connect remote maximum intensity vibration strength depth slaps impact",Kind:Control.Editor,Nsfw:true),
        Toggle(Page.Sound,"音效开关","SoundLeash","牵引绳与链条","", "audio mute",c=>ref c.SoundLeash),
        Toggle(Page.Sound,"音效开关","SoundSlaps","拍打","", "audio mute",c=>ref c.SoundSlaps),
        Toggle(Page.Sound,"音效开关","RpSounds","RP 道具","打火机、开瓶、倒酒、进食、球类与飞镖等音效。", "smoke lighter cigarette bottle can pour bite vape straw dart ball glass rp audio mute 抽烟 打火机 道具",c=>ref c.RpSounds),
        Toggle(Page.Sound,"音效开关","SoundKiss","亲吻","", "audio mute",c=>ref c.SoundKiss),
        Toggle(Page.Sound,"音效开关","SoundDps","DPS 音效","播放 DPS 互动音效。", "audio mute moan impacts",c=>ref c.SoundDps) with { Nsfw = true },
        Toggle(Page.Sound,"音效开关","SoundDpsOthers","其他配对的音效","听到附近与你无关的其他配对之间的 DPS 音效。", "audio mute",c=>ref c.SoundDpsOthers,requires:SoundRequired) with { Nsfw = true },
        new(Page.Sound,"播放","SoundVolume","音量","在游戏自带音效音量的基础上叠加。", "audio mute",c=>c.SoundVolume*100,(c,v)=>c.SoundVolume=v/100,
            Control.Slider,0,200,"%.0f%%",Tip:"切出窗口时，随游戏自身静音设置一并静音。"),
        new(Page.Sound,"播放","SoundDistance","可听距离","声音随与摄像机的距离逐渐减弱。", "audio range",c=>c.SoundDistance,(c,v)=>c.SoundDistance=v,
            Control.Slider,5,35,"%.0f 米"),
        new(Page.Sound,"DPS","音效开关","DPS 音效详情","","dps sound settings audio volume moan impact echo mouth 撞击 叫声 混响",Kind:Control.Editor,Requires:SoundRequired,Nsfw:true),
        Toggle(Page.Stats,"记录","StatsOn","记录统计数据","仅在本机保存统计计数。", "history counters stats",c=>ref c.StatsOn,
            "关闭后停止计数，并保留已有统计数据。"),
        new(Page.Stats,"活动","Stats","互动统计","","history counters reset stats statistics sfw nsfw",Kind:Control.Editor),
        Toggle(Page.Honorific,"称号","HonorificOn","将统计显示为称号","通过 Honorific 在你的名牌上显示你勾选的统计数据。", "honorific nameplate stats statistics counter 称号 名牌 统计",c=>ref c.HonorificOn,
            "", "任何同步插件中与你同步的玩家都能看到，即使对方未安装 Slappy & Grabby。显示期间会临时替换你原本的 Honorific 称号。"),
        new(Page.Honorific,"称号","HonorificAlways","显示时机","选择「始终轮播」时，每项统计轮流显示 10 秒。","honorific title trigger always rotate counter 显示 轮播",c=>c.HonorificAlways ? 1 : 0,(c,v)=>c.HonorificAlways=v!=0,
            Control.Choice,Requires:TitleRequired,Choices:new[]{"计数增加时显示","始终依次轮播"}),
        new(Page.Honorific,"称号","HonorificSeconds","显示时长","从最后一次计数增加时开始计时。","honorific title trigger seconds time duration 时长 秒",c=>c.HonorificSeconds,(c,v)=>c.HonorificSeconds=(int)MathF.Round(v),
            Control.Slider,1,5,"%.0f 秒",Requires:TitleRequired,Tip:"显示时间过短时，配对玩家可能来不及同步看到。",Shown:c=>!c.HonorificAlways),
        new(Page.Honorific,"称号","HonorificStats","统计项与文案","开启想显示的统计项，并可自定义每项的显示文案。","honorific nameplate stats statistics counter text 文案",Kind:Control.Editor,Requires:TitleRequired),
        new(Page.Honorific,"样式","HonorificUnder","位置","","honorific title nameplate prefix suffix 位置 上方 下方",c=>c.HonorificUnder ? 1 : 0,(c,v)=>c.HonorificUnder=v!=0,
            Control.Choice,Requires:TitleRequired,Choices:new[]{"名字上方","名字下方"}),
        Toggle(Page.Honorific,"样式","HonorificColourOn","自定义文字颜色","关闭时使用游戏默认称号颜色。", "honorific title nameplate color 颜色",c=>ref c.HonorificColourOn,requires:TitleRequired),
        new(Page.Honorific,"样式","HonorificColour","文字颜色","","honorific title nameplate color 颜色",Kind:Control.Colour,Requires:TitleRequired,Colour:c=>ref c.HonorificColour,
            Shown:c=>c.HonorificColourOn),
        new(Page.Honorific,"样式","HonorificGlowKind","描边发光","","honorific title nameplate outline gradient rainbow 发光 描边 渐变",c=>c.HonorificGlowKind,(c,v)=>c.HonorificGlowKind=(int)v,
            Control.Choice,Requires:TitleRequired,Choices:new[]{"无","单色","渐变样式"}),
        Toggle(Page.Honorific,"样式","HonorificSupporter","Honorific 赞助者","渐变效果仅对在 Ko-fi 赞助 Honorific 作者的用户开放（与 Honorific 自身规则一致）。", "gradient rainbow kofi 赞助",c=>ref c.HonorificSupporter,
            requires:TitleRequired) with { Shown = ShowsGradient },
        new(Page.Honorific,"样式","HonorificGradient","渐变样式","","honorific title glow rainbow pride two colours 渐变",c=>c.HonorificGradient+1,(c,v)=>c.HonorificGradient=(int)v-1,
            Control.Choice,Requires:GradientRequired,Choices:StatTitle.GradientNames,Shown:ShowsGradient),
        new(Page.Honorific,"样式","HonorificMotion","动画效果","","honorific title glow gradient wave pulse static 动画",c=>c.HonorificMotion,(c,v)=>c.HonorificMotion=(int)v,
            Control.Choice,Requires:GradientRequired,Choices:StatTitle.Motions,Shown:ShowsGradient),
        new(Page.Honorific,"样式","HonorificGlow","发光颜色","","honorific title nameplate outline color 发光颜色",Kind:Control.Colour,Requires:TitleRequired,Colour:c=>ref c.HonorificGlow,
            Shown:c=>c.HonorificGlowKind==GlowOne || ShowsTwoColours(c)),
        new(Page.Honorific,"样式","HonorificGlow2","第二发光颜色","","honorific title nameplate outline color gradient 第二发光颜色",Kind:Control.Colour,Requires:GradientRequired,Colour:c=>ref c.HonorificGlow2,
            Shown:ShowsTwoColours),
        new(Page.Dependencies,"其他插件","Dependencies","Slappy 联动插件","均为可选插件；未安装时仅对应联动功能不可用。",
            "installed plappy penumbra glamourer customize+ simple heels simpleheels honorific 关联 插件 依赖",Kind:Control.Editor),
        new(Page.Diagnostics,"支持","SupportLog","支持日志","记录最近三次会话中的操作与异常，用于反馈问题。",
            "diagnostics crash bug report error file folder save send debug 诊断 崩溃 日志 反馈",Kind:Control.Editor),
    };
}
