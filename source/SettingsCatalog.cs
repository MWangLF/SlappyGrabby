using System;
using Dalamud.Interface;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private sealed partial class OptionsWindow {
        private enum Page { Favorites, General, Interface, Notifications, Keybinds, Honorific, Grab, Walking, Consent, Undress, DPS, Toys, Sound, Stats, Dependencies }
        private static readonly (Page Page, string Chapter, string Label, FontAwesomeIcon Icon)[] Pages = {
            (Page.Favorites, "", "收藏", FontAwesomeIcon.Star),
            (Page.General, "General", "通用", FontAwesomeIcon.Cog),
            (Page.Interface, "General", "界面", FontAwesomeIcon.Desktop),
            (Page.Notifications, "General", "通知", FontAwesomeIcon.Bell),
            (Page.Keybinds, "General", "按键", FontAwesomeIcon.Keyboard),
            (Page.Honorific, "General", "Honorific", FontAwesomeIcon.IdBadge),
            (Page.Grab, "Interactions", "抓取", FontAwesomeIcon.HandPointer),
            (Page.Walking, "Interactions", "行走", FontAwesomeIcon.Walking),
            (Page.Consent, "Interactions", "授权", FontAwesomeIcon.UserShield),
            (Page.Undress, "Interactions", "脱衣", FontAwesomeIcon.Tshirt),
            (Page.DPS, "Advanced", "DPS（18+）", FontAwesomeIcon.Fire),
            (Page.Toys, "Advanced", "玩具", FontAwesomeIcon.Plug),
            (Page.Sound, "System", "音效", FontAwesomeIcon.VolumeUp),
            (Page.Stats, "System", "统计", FontAwesomeIcon.ChartBar),
            (Page.Dependencies, "System", "关联插件", FontAwesomeIcon.PuzzlePiece),
        };

        private static string PageLabel(Page page) => page switch {
            Page.Favorites => "收藏",
            Page.General => "通用",
            Page.Interface => "界面",
            Page.Notifications => "通知",
            Page.Keybinds => "按键",
            Page.Honorific => "Honorific",
            Page.Grab => "抓取",
            Page.Walking => "行走",
            Page.Consent => "授权",
            Page.Undress => "脱衣",
            Page.DPS => "DPS（18+）",
            Page.Toys => "玩具",
            Page.Sound => "音效",
            Page.Stats => "统计",
            Page.Dependencies => "关联插件",
            _ => page.ToString()
        };

        private static string ChapterLabel(string chapter) => chapter switch {
            "General" => "基础",
            "Interactions" => "互动",
            "Advanced" => "高级",
            "System" => "系统",
            _ => chapter
        };

        private enum Control { Toggle, Jobs, Huds, Slider, Permission, Touch, Display, Binding, Editor, Colour, Choice }
        private sealed record Option(Page Page, string Group, string Id, string Title, string Description, string Keywords,
            Func<Settings, float>? Read = null, Action<Settings, float>? Write = null, Control Kind = Control.Toggle,
            float Min = 0, float Max = 1, string Format = "", string Tip = "", string Warning = "",
            Func<Settings, string?>? Requires = null, int Detail = -1, int Key = 0, Tint? Colour = null, string[]? Choices = null, Func<Settings, bool>? Shown = null) {
            internal readonly string Index = $"{Page} {PageLabel(Page)} {Group} {Title} {Description} {Keywords} {Tip} {Warning}";
            internal readonly string Heading = $"{PageLabel(Page)}  /  {Group}";
        }

        private delegate ref bool Flag(Settings settings);
        private delegate ref System.Numerics.Vector3 Tint(Settings settings);
        private delegate ref int Shortcut(Settings settings);

        private static Option Binding(int key, string group, string id, string label, string description, Shortcut field) =>
            new(Page.Keybinds,group,id,label,description,"keyboard hotkey shortcut mouse 按键 快捷键 鼠标",
                c=>field(c),(c,v)=>field(c)=(int)v,Control.Binding,Key:key);

        private static Option Toggle(Page page, string group, string id, string label, string description, string tags, Flag field,
            string tip = "", string warning = "", Func<Settings, string?>? requires = null) =>
            new(page, group, id, label, description, tags, c => field(c) ? 1 : 0, (c,v) => field(c) = v != 0,
                Control.Toggle, Tip: tip, Warning: warning, Requires: requires);

        private static Option PreviewColour(string id, string label, string description, Tint field) =>
            new(Page.Grab, "预览", id, label, description, "hand preview ghost color hue red blue 手部 预览 颜色", Kind: Control.Colour,
                Requires: c => c.ShowHandPreview || c.ShowPosePreview ? null : "请先启用任一手部预览。", Colour: field);

        private static Option Note(string id, string label, string description, Settings.NoteWays way) =>
            new(Page.Notifications, "按键状态提示", id, label, description, "mirror hands hand lock status notes 镜像 手部锁定 状态提示",
                c => (c.StatusNoteWays & way) != 0 ? 1 : 0,
                (c,v) => c.StatusNoteWays = v != 0 ? c.StatusNoteWays | way : c.StatusNoteWays & ~way);

        private static Option Permission(string id, string label, string description, Flag allow, Flag? deny = null) =>
            new(Page.Consent, "默认权限", id, label, description, "sync pair auto accept allow ask deny block 同步 配对 自动 允许 询问 拒绝",
                c => allow(c) ? 0 : deny == null || deny(c) ? 2 : 1,
                (c,v) => { allow(c) = v == 0; if(deny != null) deny(c) = v == 2; },
                deny == null ? Control.Touch : Control.Permission,
                Tip: deny == null ? "触碰没有请求弹窗。牵手单独控制。" :
                "允许：不弹窗直接同意。询问：收到请求时弹窗。拒绝：自动拒绝请求。已单独设置的配对权限仍优先。");

        private static Option Detail(int id, string name, string tags, string warning = "") =>
            new(Page.DPS, "互动设置", "dps." + id, name, "",
                DpsSectionResets.TryGetValue(id, out var fields) ? tags + " " + string.Join(" ",fields) : tags,
                Kind: Control.Editor, Detail: id, Warning: warning);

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
            Tip: "允许：自动加入。询问：弹出请求提示。拒绝：静默拒绝。需要双方均安装 Plappy 插件。单人权限设置优先级更高。");

        private static readonly Option[] Catalog = {
            Toggle(Page.General, "插件", "Enabled", "启用插件", "关闭会结束当前互动并断开同步。", "enable plugin on off pause 开启 关闭 暂停", c => ref c.Enabled,
                "战斗中与 PvP 中互动始终禁用。"),
            Toggle(Page.General, "插件", "InGpose", "允许在集体动作中使用", "在集体动作中也可以抓取和拍打。", "gpose camera photo 集体动作 拍照", c => ref c.InGpose),
            Toggle(Page.General, "插件", "InDuty", "允许在副本中使用", "在非战斗状态下可以抓取和拍打。", "duty dungeon instance 副本", c => ref c.InDuty,
                "在副本或 PvP 中无法被牵手或牵引绳带着走。"),
            Toggle(Page.General, "功能", "DpsOn", "动态插入系统（18+）", "启用 DPS 互动并向配对玩家显示。", "dps dynamic penetration", c => ref c.DpsOn),
            Toggle(Page.Interface, "游戏界面", "ServerInfoBar", "服务器信息栏", "在游戏服务器信息栏显示附近配对玩家数量。", "server info bar dtr online count sync", c => ref c.ServerInfoBar,
                "点击该条目可打开或关闭主窗口。"),
            Toggle(Page.Interface, "第一人称", "PovHead", "第一人称下隐藏头部", "在本地隐藏你自己的头部、头发和帽子。", "pov+ camera hide head first person", c => ref c.PovHead,
                "仅在你的屏幕上缩小并下移头部。", "使用 POV+ 插件时仍可能看到部分头部。"),
            new(Page.Interface, "第一人称", "PovHeadSink", "头部下移", "在第一人称下将头部向下移动。", "camera pov head offset", c=>c.PovHeadSink,(c,v)=>c.PovHeadSink=v,
                Control.Slider,-50,100,"%.0f 厘米", Requires:HeadRequired),
            new(Page.Interface, "第一人称", "PovHeadSize", "头部大小", "", "camera pov head size", c=>c.PovHeadSize,(c,v)=>c.PovHeadSize=v,
                Control.Slider,1,100,"%.0f%%", Requires:HeadRequired),
            Toggle(Page.Interface, "RP 道具", "RpBubble", "道具气泡", "在屏幕上显示当前手持道具的快捷气泡。点击使用，悬停展开更多，拖动移动位置，滚轮缩放大小。", "rp drink smoke cigarette button heart 道具 气泡 饮品 香烟", c=>ref c.RpBubble),
            Toggle(Page.Interface, "RP 道具", "RpLoose", "轻量模型", "用于道具、手机、玩具、牵引绳和液体，可同时容纳更多物体。若不显示请关闭此项。", "rp prop model weapon character slot invisible toy leash phone liquid 轻量 模型 道具 武器", c=>ref c.RpLoose),
            new(Page.Interface, "RP 道具", "RpBubbleScale", "气泡大小", "也可以直接在气泡上滚动鼠标滚轮调整。", "rp prop size scale 气泡 大小", c=>c.RpBubbleScale,(c,v)=>c.RpBubbleScale=v,
                Control.Slider,Plugin.BubbleLeast,Plugin.BubbleMost,"%.2fx", Requires:c=>c.RpBubble ? null : "请先启用「道具气泡」。"),
            new(Page.Interface, "RP 道具", "RpBubbleOpacity", "气泡透明度", "", "rp prop transparent opacity 气泡 透明", c=>c.RpBubbleOpacity,(c,v)=>c.RpBubbleOpacity=v,
                Control.Slider,.1f,1,"%.2f", Requires:c=>c.RpBubble ? null : "请先启用「道具气泡」。"),
            Toggle(Page.Notifications, "聊天", "ChatMuted", "关闭聊天提示", "隐藏除命令帮助外的插件聊天提示。", "mute chat quiet silence", c=>ref c.ChatMuted),
            Note("NotesScreen","屏幕悬浮提示","在游戏画面上显示手部锁定与镜像抓取状态。",Settings.NoteWays.OnScreen),
            Toggle(Page.Notifications,"按键状态提示","NotesLocked","锁定位置","将提示固定在当前位置。", "lock position move drag",c=>ref c.NotesLocked,
                requires:c=>(c.StatusNoteWays & Settings.NoteWays.OnScreen)!=0 ? null : "请先启用「屏幕悬浮提示」。"),
            Note("NotesToast","弹出通知","在 Dalamud 通知中显示已开启的模式。",Settings.NoteWays.Toast),
            Note("NotesBar","服务器信息栏","点击 L 或 M 图标可切换对应模式。",Settings.NoteWays.InfoBar),
            Toggle(Page.Notifications,"按键状态提示","HideLockNote","隐藏手部锁定提示","", "keybind note hide lock",c=>ref c.HideLockNote),
            Toggle(Page.Notifications,"按键状态提示","HideMirrorNote","隐藏镜像抓取提示","", "keybind note hide mirror",c=>ref c.HideMirrorNote),
            new(Page.Keybinds,"生效条件","Keys","适用职业","选择哪些职业可以使用快捷键。", "hotkeys jobs conditions", Kind:Control.Jobs),
            new(Page.Keybinds,"生效条件","KeybindHuds","界面布局","不勾选任何项表示在所有布局中生效。", "hotkeys conditions hud layouts", c=>c.KeybindHuds,(c,v)=>c.KeybindHuds=(int)v,Control.Huds),
            Toggle(Page.Keybinds,"生效条件","KeybindNoWeapon","需要收起武器","拔出武器时禁用快捷键。","hotkeys weapon sheathed",c=>ref c.KeybindNoWeapon),
            Toggle(Page.Keybinds,"生效条件","OverrideGameKeybinds","覆盖游戏按键","防止已绑定的 Slappy 按键同时触发游戏动作。","override game keybinds modifier conflict shortcuts",c=>ref c.OverrideGameKeybinds,OverrideGameKeybindsTip),
            Binding(10,"手部","LeftHandKey","左手","配合抓取键使用。",c=>ref c.LeftHandKey),
            Binding(11,"手部","RightHandKey","右手","配合抓取键使用。",c=>ref c.RightHandKey),
            Binding(12,"手部","SlideKey","滑动手掌","沿皮肤滑动手掌或嘴唇。",c=>ref c.SlideKey),
            Binding(1,"手部","Key","抓取 / 拍打","按住后轻点为拍打，长按为抓取。",c=>ref c.Key),
            Binding(2,"手部","GroupKey","双手抓取","同时抓取两侧部位。",c=>ref c.GroupKey),
            Binding(3,"手部","HandLockKey","手部锁定","松开鼠标后手部继续保持抓取。",c=>ref c.HandLockKey),
            Binding(4,"手部","UpDownMirrorKey","镜像抓取","让双手向相反方向移动。",c=>ref c.UpDownMirrorKey),
            Binding(6,"手部","LetGoKey","全部松开","松开所有抓取与互动。",c=>ref c.LetGoKey),
            Binding(8,"身体","KissKey","亲吻","配合左手按键使用。",c=>ref c.KissKey),
            Toggle(Page.Keybinds,"身体","KissToggle","亲吻切换模式","按一次开始、再按一次结束，无需长按。","toggle kiss",c=>ref c.KissToggle),
            Binding(15,"身体","LipKissKey","目标唇吻","亲吻目标或距离最近的玩家。",c=>ref c.LipKissKey),
            Toggle(Page.Keybinds,"身体","LipKissToggle","目标唇吻切换模式","按一次开始、再按一次结束，无需长按。","toggle lip kiss",c=>ref c.LipKissToggle),
            Binding(16,"身体","HugKey","拥抱","拥抱当前目标。",c=>ref c.HugKey),
            Binding(9,"身体","CrouchKey","俯身下蹲","配合鼠标滚轮使用。",c=>ref c.CrouchKey),
            Binding(7,"身体","UndressKey","脱衣","抓取衣物部位时按下触发。",c=>ref c.UndressKey),
            Binding(5,"同行","HoldHandsKey","牵手","牵住目标或附近允许的配对玩家的手。",c=>ref c.HoldHandsKey),
            Binding(13,"同行","CarryKey","抱起","抱起或放下当前目标。",c=>ref c.CarryKey),
            Binding(23,"同行","TailDragKey","牵尾拖动","对着目标使用。",c=>ref c.TailDragKey),
            Binding(14,"同行","LeashKey","牵引绳","打开牵引绳菜单。",c=>ref c.LeashKey),
            Binding(19,"DPS","ClimaxKey","DPS 高潮","",c=>ref c.ClimaxKey),
            Binding(20,"DPS","CumKey","单独高潮","",c=>ref c.CumKey),
            Binding(21,"DPS","CumAimKey","定向射精","",c=>ref c.CumAimKey),
            Binding(22,"DPS","MilkKey","挤奶","需在「液体」设置中启用乳汁相关选项。",c=>ref c.MilkKey),
            Binding(24,"DPS","ToyMotionKey","玩具动作","玩具箱：手中握持的玩具在最近部位自动进出。",c=>ref c.ToyMotionKey),
            Binding(18,"其他","PhoneAimKey","镜头瞄准（自拍）","按住瞄准，轻按恢复对准自己。",c=>ref c.PhoneAimKey),
            Binding(17,"其他","ToysStopKey","停止所有玩具","立即停止全部设备并关闭玩具功能。",c=>ref c.ToysStopKey),
            Toggle(Page.Grab,"预览","ShowHandPreview","抓取手部预览","瞄准抓取或拍打时显示手部将会落下的位置。", "ghost hover slap gpu graphics card 预览 抓取 拍打",c=>ref c.ShowHandPreview,
                warning:"会消耗更多性能，仍在开发中。",requires:c=>c.UseHands ? null : "请先启用「用手抓取」。"),
            Toggle(Page.Grab,"预览","ShowPosePreview","姿势调整手部预览","悬停手势或玩具的手部时高亮显示，方便拖动；关闭则显示圆圈。", "ghost hover sign toy hand handle circle edit pose gpu 姿势 手势 玩具 预览",c=>ref c.ShowPosePreview,
                warning:"仍在开发中。"),
            PreviewColour("HandPreviewColor","预览颜色","",c=>ref c.HandPreviewColor),
            PreviewColour("HandPreviewFarColor","超出范围颜色","超出距离时预览会以此颜色脉冲闪烁。",c=>ref c.HandPreviewFarColor),
            Toggle(Page.Grab,"动作","GrabCrouchOn","弯腰跪下以便够到","抓取位置够不到时自动弯腰或跪下。", "crouch kneel reach",c=>ref c.GrabCrouchOn,warning:"实验性功能。角色可能会向前迈步靠近。"),
            Toggle(Page.Grab,"动作","KissCrouch","弯腰跪下亲吻","调整高度以便亲吻目标。", "crouch kneel kiss",c=>ref c.KissCrouch),
            Toggle(Page.Grab,"动作","GrabObjects","手搭物体","扶住周围的墙壁、桌子等物体。俯身键 + 滚轮：俯身靠上去。悬停脚部或膝盖可调整腿部姿势。", "surface wall table furniture lean touch rail 墙壁 桌子 家具 扶靠 腿部",c=>ref c.GrabObjects),
            Toggle(Page.Grab,"动作","GrabApproach","走过去抓够不到的人","自动走近手臂够不到的目标。", "walk approach reach",c=>ref c.GrabApproach),
            Toggle(Page.Grab,"动作","GrabTwist","转向正在抓取的对象","身体转向正在抓取的位置。", "turn rotation twist",c=>ref c.GrabTwist),
            Toggle(Page.Grab,"体型适配","MeasuredSpots","适配角色体型","夹子、玩具、射精与 DPS 自动适配角色当前体型（含体型 Mod）。", "measured spots dps pussy butthole anus breasts butt shaft tail ears ape 体型 适配 测量",c=>ref c.MeasuredSpots,
                "手动调整过的 DPS 部位会保留你的设置。在完成测量前会使用默认位置。"),
            Toggle(Page.Grab,"头发","HairOff","禁止抓我的头发","手会落到头发下面的头部。", "prevent ignore hair",c=>ref c.HairOff),
            Toggle(Page.Walking,"牵手","DelayedFollowing","延迟随机跟随","比同行伙伴稍晚一点起步、转向和停下。", "delay random walking",c=>ref c.DelayedFollowing,
                "每次延迟会略微随机浮动，仅影响你自己的角色。", "实验性功能。仅对牵手生效，不含牵引绳。"),
            new(Page.Walking,"牵手","DelayedFollowSeconds","跟随延迟","", "follow delay late",c=>c.DelayedFollowSeconds,(c,v)=>c.DelayedFollowSeconds=v,
                Control.Slider,0.05f,1,"%.2f 秒", Requires:c=>c.DelayedFollowing ? null : "请先启用「延迟随机跟随」。"),
            new(Page.Consent,"请求方式","ConsentNotifications","授权请求方式","关闭弹出提示即视为拒绝。", "permission requests notifications toast centered window popup",
                c=>(int)c.ConsentNotifications,(c,v)=>c.ConsentNotifications=(Settings.ConsentDisplay)(int)v,Control.Display),
            Permission("Hands","牵手","牵手并一起行走。",c=>ref c.DefHandsOk,c=>ref c.AutoDenyHands),
            Permission("Leash","牵引绳","被其他玩家用牵引绳牵着走。",c=>ref c.DefLeashOk,c=>ref c.AutoDenyLeash),
            Permission("Carry","抱起","被抱起或牵尾拖动。",c=>ref c.DefCarryOk,c=>ref c.AutoDenyCarry),
            Permission("Kiss","亲吻","接受他人的亲吻。",c=>ref c.DefKissOk,c=>ref c.AutoDenyKiss),
            Permission("Undress","脱衣","允许通过 Glamourer 脱去衣物。",c=>ref c.DefUndressOk,c=>ref c.AutoDenyUndress),
            Permission("DPS","DPS","开始 DPS 互动。",c=>ref c.DefDpsOk,c=>ref c.AutoDenyDps),
            EmoteOption,
            AnimOption,
            Permission("Touch","触碰","无需询问即可接受抓取与拍打。",c=>ref c.DefTouchOk),
            Toggle(Page.Undress,"衣物","PartialUndress","局部脱衣","只隐藏手所在位置的局部衣物。", "partial undressing glamourer mod",c=>ref c.PartialUndress,
                warning:"需要你的服装 Mod 提供对应的局部部件选项。"),
            new(Page.Undress,"衣物层","Layers","衣物层配置","","clothing layers underwear naked layer item dye glamourer 内衣 裸体 染色",Kind:Control.Editor),
            Toggle(Page.DPS,"行为","AutoAlign","自动对齐","攻受双方开始互动时自动对齐位置。", "auto align simpleheels",c=>ref c.AutoAlign,
                "通过 SimpleHeels 对齐并同步重新开始动画。"),
            Toggle(Page.DPS,"行为","DpsAutoOpen","自动打开 DPS 窗口","开始互动时自动打开 DPS 窗口。", "open dps automatically window",c=>ref c.DpsAutoOpen),
            new(Page.DPS,"配置","Setup","DPS 配置","调整部位位置、预设与对齐测试。","dps configurations presets gpose give receive poses group spots 穴预设",Kind:Control.Editor),
            Detail(0,"手部","hands stroke finger tapping motion speed offset thumb grip thickness left right 撸动 指交 拍弄"),
            Detail(3,"晃动","jiggle physics reactions strength 物理 身体反应"),
            Detail(4,"隆起","bulge belly depth 腹部 深度"),
            Detail(5,"口交","blowjob oral jaw mouth throat 头部起伏 喉部"),
            Detail(16,"乳交","titjob chest breasts 胸部"),
            Detail(15,"舔穴","licking rimjob pussy anus 阴部 后庭 舌头"),
            Detail(6,"后庭","anus butthole opening gape 张开 腹部鼓起"),
            Detail(7,"阴部","pussy opening gape 张开"),
            Detail(8,"面部表情","facial expressions face reactions tongue drool 吐舌 口水"),
            Detail(10,"卡点位置","knot lock 卡点","实验性功能，后续行为可能调整。"),
            Detail(14,"高潮","climax heart sequence 心形"),
            Detail(18,"液体","liquids milk squirt 喷液 乳汁 滴奶"),
            Detail(12,"射精","cum drip test 颜色 丝束 液滴"),
            Detail(13,"柱体","penis shaft cage chastity 贞操锁 睾丸 软态"),
            Detail(11,"布娃娃","dangling limbs dangle 松垂"),
            Detail(17,"音效","sounds audio volume moan echo impact slap gag distance range pitch voice mute 撞击 叫声 混响"),
            new(Page.Toys,"设备","Devices","玩具连接与路由","需要在本机运行 Intiface Central。", "device connection routing address server connect remote maximum intensity vibration strength depth slaps impact 遥控 伸缩器",Kind:Control.Editor),
            Toggle(Page.Sound,"音效开关","SoundLeash","牵引绳与链条","", "leash chain audio mute",c=>ref c.SoundLeash),
            Toggle(Page.Sound,"音效开关","SoundSlaps","拍打","", "slaps audio mute",c=>ref c.SoundSlaps),
            Toggle(Page.Sound,"音效开关","RpSounds","RP 道具","打火机、开瓶、倒酒、进食、球类与飞镖等音效。", "smoke lighter cigarette bottle can pour bite vape straw dart ball glass rp audio mute 抽烟 打火机 道具",c=>ref c.RpSounds),
            Toggle(Page.Sound,"音效开关","SoundKiss","亲吻","", "kisses audio mute",c=>ref c.SoundKiss),
            Toggle(Page.Sound,"音效开关","SoundDps","DPS 音效","播放 DPS 互动音效。", "dps sounds audio mute moan impacts",c=>ref c.SoundDps),
            Toggle(Page.Sound,"音效开关","SoundDpsOthers","其他配对的音效","听到附近与你无关的其他配对之间的 DPS 音效。", "other pairs audio mute",c=>ref c.SoundDpsOthers,requires:SoundRequired),
            new(Page.Sound,"播放","SoundVolume","音量","在游戏自带音效音量的基础上叠加。", "volume audio mute",c=>c.SoundVolume*100,(c,v)=>c.SoundVolume=v/100,
                Control.Slider,0,200,"%.0f%%",Tip:"切出窗口时，随游戏自身静音设置一并静音。"),
            new(Page.Sound,"播放","SoundDistance","可听距离","声音随与摄像机的距离逐渐减弱。", "hearing distance audio range",c=>c.SoundDistance,(c,v)=>c.SoundDistance=v,
                Control.Slider,5,35,"%.0f 米"),
            new(Page.Sound,"DPS","Effects","DPS 音效详情","","dps sound settings audio volume moan impact echo mouth 撞击 叫声 混响",Kind:Control.Editor,Requires:SoundRequired),
            Toggle(Page.Stats,"记录","StatsOn","记录统计数据","仅在本机保存统计计数。", "track statistics history counters stats",c=>ref c.StatsOn,
                "关闭后停止计数，并保留已有统计数据。"),
            new(Page.Stats,"活动","Stats","互动统计","","interaction counts history counters reset stats statistics sfw nsfw",Kind:Control.Editor),
            Toggle(Page.Honorific,"称号","HonorificOn","将统计显示为称号","通过 Honorific 在你的名牌上显示你勾选的统计数据。", "honorific nameplate stats statistics counter 称号 名牌 统计",c=>ref c.HonorificOn,
                "", "任何同步插件中与你同步的玩家都能看到，即使对方未安装 Slappy & Grabby。显示期间会临时替换你原本的 Honorific 称号。", HonorificRequired),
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
                Control.Choice,Requires:TitleRequired,Choices:new[]{"无","单色","渐变"}),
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
            new(Page.Dependencies,"其他插件","Dependencies","Slappy 联动插件","每项均为可选，未安装时仅缺少对应功能。",
                "installed plappy penumbra glamourer customize+ simple heels simpleheels honorific 关联 插件 依赖",Kind:Control.Editor),
        };
    }
}
