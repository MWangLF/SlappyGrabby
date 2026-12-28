using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin.Services;

namespace GrabbySlappy;

public sealed partial class Plugin {
    [PluginService] public static IContextMenu ContextMenu { get; private set; } = null!;
    private PairPermissionsWindow pairPermissions = null!;

    // Keep only stable keys across menu clicks. A different target or a recycled
    // object address must never redirect an edit to another character.
    private sealed record PairTarget(ulong Owner, string Name, string Ident, string Uid, bool Direct) {
        public string AudioKey => Direct ? Uid : Ident;
    }

    private bool ResolvePair(PairTarget target, out SyncPair? direct, out AutoPairPref? auto) {
        direct = null;
        auto = null;
        if(!config.Enabled || !config.SyncEnabled || config.SyncOwner != target.Owner ||
           LocalCharacterId() != target.Owner || !mainConfig.CodePins.TryGetValue(target.Ident, out var pin) ||
           pin.Uid != target.Uid || (DateTime.UtcNow - pin.Seen).TotalDays >= PinDays) return false;

        syncPeers.TryGetValue(target.Uid, out var peer);
        if(peer != null && peer.Ident.Length > 0 && peer.Ident != target.Ident) return false;
        direct = config.SyncPairs.FirstOrDefault(p => p.Uid == target.Uid);
        if(direct != null) return target.Direct;
        if(target.Direct || !config.AutoPair) return false;
        auto = AutoPrefFor(target.Ident);
        // Pausing an auto pair removes its presence, but retains the preference.
        return auto?.Paused == true || (peer?.Ident == target.Ident && AutoOnly(target.Uid));
    }

    private void OnPairMenuOpened(IMenuOpenedArgs args) {
        if(args.Target is not MenuTargetDefault player || player.TargetName is not { Length: > 0 } name ||
           player.TargetHomeWorld.RowId == 0 || config.SyncOwner == 0) return;
        var ident = CharacterIdent(name, player.TargetHomeWorld.RowId);
        if(ident == MyIdent() || !mainConfig.CodePins.TryGetValue(ident, out var pin) ||
           !ValidSyncUid(pin.Uid) || pin.Uid == syncUid) return;
        var target = new PairTarget(config.SyncOwner, name, ident, pin.Uid, config.SyncPairs.Any(p => p.Uid == pin.Uid));
        if(!ResolvePair(target, out var direct, out var auto)) return;
        var paused = direct?.Paused ?? auto?.Paused ?? false;
        args.AddMenuItem(new() {
            Name = paused ? "Slappy - 恢复同步" : "Slappy - 暂停同步",
            PrefixChar = 'S',
            OnClicked = _ => {
                if(!ResolvePair(target, out var pair, out var pref) ||
                   (pair?.Paused ?? pref?.Paused ?? false) != paused) return;
                if(pair != null) SetDirectPaused(pair, !paused);
                else SetAutoPaused(AutoPrefMake(ident, name), !paused);
                Save();
            }
        });
        args.AddMenuItem(new() {
            Name = "Slappy - 修改权限",
            PrefixChar = 'S',
            OnClicked = _ => pairPermissions.OpenFor(target)
        });
    }

    private record struct PairChoices {
        public Settings.EmotePolicy? PairEmotes, AnimSync;
        public bool? Muted;
        public bool Paused, Hands, Leash, Carry, Kiss, Undress, Dps, Touch;
    }

    private PairChoices ReadChoices(SyncPair? pair, AutoPairPref? pref) => new() {
        PairEmotes = pair != null ? pair.PairEmotes : pref?.PairEmotes,
        AnimSync = pair != null ? pair.AnimSync : pref?.AnimSync,
        Paused = pair?.Paused ?? pref?.Paused ?? false,
        Hands = pair?.HandsOk ?? pref?.HandsOk ?? config.DefHandsOk,
        Leash = pair?.LeashOk ?? pref?.LeashOk ?? config.DefLeashOk,
        Carry = pair?.CarryOk ?? pref?.CarryOk ?? config.DefCarryOk,
        Kiss = pair?.KissOk ?? pref?.KissOk ?? config.DefKissOk,
        Undress = pair?.UndressOk ?? pref?.UndressOk ?? config.DefUndressOk,
        Dps = pair?.DpsOk ?? pref?.DpsOk ?? config.DefDpsOk,
        Touch = pair?.TouchOk ?? pref?.TouchOk ?? config.DefTouchOk,
    };

    private PairChoices ReadTargetChoices(PairTarget target, SyncPair? pair, AutoPairPref? pref) {
        var choices = ReadChoices(pair, pref);
        if(AudioPrefs.Overrides.TryGetValue(target.AudioKey, out var muted)) choices.Muted = muted;
        return choices;
    }

    private void SetPermissions(SyncPair pair, PairChoices value) {
        if(pair.HandsOk && !value.Hands) handsUnticked[pair.Uid] = DateTime.UtcNow;
        pair.HandsOk = value.Hands;
        pair.LeashOk = value.Leash;
        pair.CarryOk = value.Carry;
        pair.KissOk = value.Kiss;
        pair.PairEmotes = value.PairEmotes;
        pair.AnimSync = value.AnimSync;
        pair.UndressOk = value.Undress;
        pair.DpsOk = value.Dps;
        pair.TouchOk = value.Touch;
        if(!value.Leash && !value.Carry) pair.LewdOk = false;
    }

    private static void SetPermissions(AutoPairPref pref, PairChoices value) {
        // (what you've changed here is theirs from now on, whatever the Consent tab says later)
        pref.Own = Math.Max(pref.Own, 0) | (pref.HandsOk != value.Hands ? OwnHands : 0) | (pref.LeashOk != value.Leash ? OwnLeash : 0) | (pref.CarryOk != value.Carry ? OwnCarry : 0) |
            (pref.KissOk != value.Kiss ? OwnKiss : 0) | (pref.UndressOk != value.Undress ? OwnUndress : 0) | (pref.DpsOk != value.Dps ? OwnDps : 0) | (pref.TouchOk != value.Touch ? OwnTouch : 0);
        pref.HandsOk = value.Hands;
        pref.LeashOk = value.Leash;
        pref.CarryOk = value.Carry;
        pref.KissOk = value.Kiss;
        pref.PairEmotes = value.PairEmotes;
        pref.AnimSync = value.AnimSync;
        pref.UndressOk = value.Undress;
        pref.DpsOk = value.Dps;
        pref.TouchOk = value.Touch;
        if(!value.Leash && !value.Carry) pref.LewdOk = false;
    }

    private void ApplyChoices(PairTarget target, SyncPair? pair, PairChoices value) {
        if(pair != null) {
            SetPermissions(pair, value);
            SetDirectPaused(pair, value.Paused);
        } else if(ReadChoices(null, AutoPrefShown(target.Ident)) != (value with { Muted = null })) {
            var pref = AutoPrefMake(target.Ident, target.Name);
            SetPermissions(pref, value);
            SetAutoPaused(pref, value.Paused);
        }
        AudioPrefs.Set(target.AudioKey, value.Muted, target.Direct ? null : target.Name);
        RefreshPairAudio();
        Save();
    }

    private static bool PermissionCheck(string label, FontAwesomeIcon icon, ref bool value) {
        var at = ImGui.GetCursorScreenPos();
        var height = ImGui.GetFrameHeight();
        var gap = ImGui.GetStyle().ItemInnerSpacing;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(height + 2 * gap.X, gap.Y));
        var changed = ImGui.Checkbox(label, ref value);
        ImGui.PopStyleVar();
        var center = at + new Vector2(1.5f * height + gap.X, height / 2);
        SettingsWindow.IconText(ImGui.GetWindowDrawList(), center, icon, ImGui.GetStyle().Colors[(int)ImGuiCol.Text], 0.85f);
        return changed;
    }

    private sealed class PairPermissionsWindow : PanelWindow {
        private PairTarget? target;
        private PairChoices saved, draft;
        private string title = string.Empty;

        public PairPermissionsWindow(Plugin plugin) : base(plugin, "权限###SlappyPairPermissions",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse) {
        }

        public void OpenFor(PairTarget selected) {
            if(!plugin.ResolvePair(selected, out var pair, out var pref)) return;
            target = selected;
            saved = draft = plugin.ReadTargetChoices(selected, pair, pref);
            title = $"权限 - {selected.Name} - {FormatUid(selected.Uid)}";
            WindowName = title + "###SlappyPairPermissions";
            ShowPanel();
        }

        // Reserve space inside the checkbox so the icon, label and box share one hit area.
        private static void Option(string label, ref bool value) {
            PermissionCheck($"{PermissionLabel(label)}##{label}", PermissionIcon(label), ref value);
            ConsentTip(label);
        }

        private static float ActionWidth(string label) =>
            ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X + 2 * ImGui.GetStyle().FramePadding.X;

        private static bool ActionButton(string id, string label, FontAwesomeIcon icon, float width) {
            var at = ImGui.GetCursorScreenPos();
            var height = ImGui.GetFrameHeight();
            var clicked = ImGui.Button(id, new Vector2(width, height));
            var draw = ImGui.GetWindowDrawList();
            var style = ImGui.GetStyle();
            var color = style.Colors[(int)ImGuiCol.Text];
            at.X += style.FramePadding.X;
            SettingsWindow.IconText(draw, at + new Vector2(height / 2), icon, color, 0.8f);
            draw.AddText(at + new Vector2(height + style.ItemInnerSpacing.X, style.FramePadding.Y),
                ImGui.GetColorU32(color), label);
            return clicked;
        }

        protected override void DrawPanel() {
            if(target == null || !plugin.ResolvePair(target, out var pair, out var pref)) {
                IsOpen = false;
                return;
            }
            PanelHeader(title.Length > 0 ? title : "权限", FontAwesomeIcon.UserShield);
            UiTheme.PanelRule();
            ImGui.Spacing();
            var current = plugin.ReadTargetChoices(target, pair, pref);
            if(saved == draft) saved = draft = current;
            var conflict = current != saved;
            var saveWidth = ActionWidth("保存");
            var revertWidth = ActionWidth("还原");
            var resetWidth = ActionWidth("恢复默认");
            var groupWidth = revertWidth + resetWidth + ImGui.GetStyle().ItemSpacing.X;
            var footerWidth = saveWidth + 2 * ImGui.GetStyle().ItemSpacing.X + groupWidth;
            ImGui.Dummy(new Vector2(MathF.Max(footerWidth, ImGui.CalcTextSize(title).X + 2 * ImGui.GetFrameHeight()), 0));
            ImGui.TextColored(SettingsWindow.Teal, target.Direct ? "直接配对" : "自动配对");
            ImGui.SameLine();
            ImGui.TextDisabled("将鼠标悬停在权限项上查看详情。");
            ImGui.Separator();
            PermissionCheck("暂停同步", FontAwesomeIcon.Pause, ref draft.Paused);
            if(ImGui.IsItemHovered()) PluginTip.Text("暂停与该配对的同步，但不会移除对方。");
            var configured = (draft with { Muted = null, Paused = false }) != plugin.ReadChoices(null, null);
            var muted = draft.Muted ?? plugin.AudioPrefs.Inherited(target.Direct, configured);
            if(PermissionCheck("静音", FontAwesomeIcon.VolumeMute, ref muted)) draft.Muted = muted;
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) draft.Muted = null;
            if(ImGui.IsItemHovered()) PluginTip.Show(null, "仅影响你自己的听觉。", (muted ? "取消静音" : "静音", "左键"), ("恢复默认", "右键"));
            ImGui.Spacing();
            ImGui.TextUnformatted("无需询问直接允许");
            Option("Hands", ref draft.Hands);
            Option("Leash", ref draft.Leash);
            Option("Carry", ref draft.Carry);
            Option("Kiss", ref draft.Kiss);
            Option("Undress", ref draft.Undress);
            Option("DPS", ref draft.Dps);
            ImGui.Separator();
            Option("Touch", ref draft.Touch);
            ImGui.Separator();
            plugin.PairEmoteOverride(ref draft.PairEmotes, footerWidth, "pairctx_emotes");
            ImGui.Spacing();
            plugin.AnimSyncOverride(target.Uid, ref draft.AnimSync, footerWidth, "pairctx_anim");
            ImGui.Separator();
            if(conflict) ImGui.TextColored(SettingsWindow.Coral, "设置已变更，请点击「还原」载入最新值。");
            ImGui.BeginDisabled(conflict || draft == saved);
            if(ActionButton("##Save", "保存", FontAwesomeIcon.Save, saveWidth)) {
                plugin.ApplyChoices(target, pair, draft);
                saved = draft;
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            var space = ImGui.GetContentRegionAvail().X - groupWidth;
            if(space > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + space);
            if(ActionButton("##Revert", "还原", FontAwesomeIcon.Reply, revertWidth)) saved = draft = current;
            ImGui.SameLine();
            if(ActionButton("##Reset to Default", "恢复默认", FontAwesomeIcon.Undo, resetWidth)) {
                var paused = draft.Paused;
                draft = plugin.ReadChoices(null, null);
                draft.Paused = paused;
            }
        }
    }
}
