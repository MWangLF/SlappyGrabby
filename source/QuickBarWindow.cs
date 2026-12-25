using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// The Quick Bar's two windows: its settings (a right click on it), laid out with dual-theme cards, and the picker of what
// goes in a slot. The bar itself: QuickBar.cs.
public sealed partial class Plugin {
    private sealed class QuickBarWindow : PanelWindow {
        private static readonly QuickBarSettings Usual = new();
        private QuickBarSettings? draft;
        private bool edited;
        private int slot = -1;
        private string slotName = string.Empty;
        private double confirmUntil;       // (Default slots clicked once: until when a second click does it)

        public QuickBarWindow(Plugin plugin) : base(plugin, "快捷栏###SlappyQuickBar",
            ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            Size = new Vector2(380, 480);
            SizeCondition = ImGuiCond.FirstUseEver;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(340, 320), MaximumSize = new Vector2(900, 1200) };
        }

        /// <summary>The bar as it'd be, while this is open. Where it is and what's on it are always the kept ones: those
        /// change by dragging, not here.</summary>
        internal QuickBarSettings? Draft {
            get {
                if(!PanelActive || draft == null) return null;
                var kept = plugin.mainConfig.QuickBar;
                (draft.X, draft.Y, draft.Slots) = (kept.X, kept.Y, kept.Slots);
                return draft;
            }
        }

        internal void OpenFor(int selected) {
            if(!IsOpen || draft == null) {
                draft = plugin.mainConfig.QuickBar.Copy();
                edited = false;
            }
            slot = selected < QuickBarSettings.SlotCount ? selected : -1;
            slotName = $"槽位 {slot + 1}";
            confirmUntil = 0;
            ShowPanel();
        }

        public override void OnClose() => draft = null;

        private static void Tip(string text) { if(ImGui.IsItemHovered()) PluginTip.Text(text); }

        private bool Option(string label, ref bool value, string tip) {
            var changed = UiTheme.SwitchRow(label, ref value, tip);
            edited |= changed;
            return changed;
        }

        private void Percent(string label, ref float value, float least, float most, float usual, float column, float width, string tip) {
            ImGui.PushID(label);
            var rowLeft = ImGui.GetCursorPosX();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(rowLeft + column);
            ImGui.SetNextItemWidth(MathF.Max(80f * UiScale, width - column));
            var shown = value * 100;
            if(ImGui.SliderFloat("##level", ref shown, least * 100, most * 100, "%.0f%%", ImGuiSliderFlags.AlwaysClamp)) {
                value = Math.Clamp(MathF.Round(shown) / 100, least, most);
                edited = true;
            }
            if(ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
                value = usual;
                edited = true;
            }
            if(ImGui.IsItemHovered()) PluginTip.Show(null, tip, ("调整数值", "左键"), ("恢复默认", "右键"));
            ImGui.PopID();
        }

        protected override void DrawPanel() {
            if(Draft is not { } bar) {
                Panel.Close();
                return;
            }
            var kept = plugin.mainConfig.QuickBar;
            // (changed elsewhere - shown or hidden from the main window - with nothing changed here: as that has it)
            if(bar.Same(kept)) edited = false;
            else if(!edited) {
                draft = kept.Copy();
                bar = Draft!;
            }

            var s = UiScale;
            var dark = plugin.config.PurpleTheme;
            PanelHeader("快捷栏设置", FontAwesomeIcon.GripHorizontal);
            UiTheme.PanelRule();

            var footerH = MathF.Round(34f * s);
            var ruleGap = MathF.Round(2f * s);
            var avail = ImGui.GetContentRegionAvail();
            var bodyH = MathF.Max(120f * s, MathF.Floor(avail.Y - footerH - ruleGap - MathF.Round(6f * s)));
            var shadowPad = MathF.Round(8f * s);
            var bodyStart = UiTheme.Snap(ImGui.GetCursorScreenPos());

            if(UiTheme.BeginScrollArea("##quickbar_opts_body", new Vector2(avail.X, bodyH), out _, shadowPad: shadowPad)) {
                var space = ImGui.GetStyle().ItemSpacing.X;
                var btnH = MathF.Round(26f * s);
                if(slot >= 0) {
                    using(UiTheme.Card("qb_slot", dark, 10f))
                        SlotSection(kept.Slots[slot], btnH);
                    ImGui.Spacing();
                }

                using(UiTheme.Card("qb_toggles", dark, 10f)) {
                    Option("显示快捷栏", ref bar.On, "在屏幕上保持显示快捷栏。");
                    UiTheme.PanelRule();
                    var second = bar.Rows > 1;
                    if(Option("第二行", ref second, "额外增加五个槽位。")) bar.Rows = second ? 2 : 1;
                    UiTheme.PanelRule();
                    Option("竖向排列", ref bar.Vertical, "将快捷栏改为纵向显示。");
                    UiTheme.PanelRule();
                    Option("锁定位置", ref bar.Locked, "防止误拖快捷栏及其中的槽位。");
                    UiTheme.PanelRule();
                    Option("战斗中显示", ref bar.ShowInCombat, "进入战斗时仍保持显示快捷栏。");
                    UiTheme.PanelRule();
                    Option("Ctrl + 滚轮缩放", ref bar.WheelSize, "在快捷栏上按住 Ctrl 并滚动滚轮以调整大小。");
                }

                ImGui.Spacing();
                using(UiTheme.Card("qb_sliders", dark, 10f)) {
                    var innerW = MathF.Floor(UiTheme.InnerAvailWidth);
                    var column = MathF.Max(ImGui.CalcTextSize("图标大小").X, ImGui.CalcTextSize("空闲透明度").X) + 2 * space;
                    Percent("图标大小", ref bar.Size, QuickBarSettings.SizeLeast, QuickBarSettings.SizeMost, Usual.Size, column, innerW, "快捷栏的缩放大小。");
                    Percent("空闲透明度", ref bar.Fade, QuickBarSettings.FadeLeast, 1f, Usual.Fade, column, innerW, "鼠标移开时快捷栏的可见度。");
                    ImGui.Spacing();
                    var halfW = MathF.Floor((innerW - space) * 0.5f);
                    if(UiTheme.SoftButton("qb_reset_pos", "重置位置", FontAwesomeIcon.ArrowsAlt, halfW, btnH)) {
                        (kept.X, kept.Y) = (Usual.X, Usual.Y);
                        plugin.Save();
                    }
                    Tip("立即将快捷栏移回默认位置。");
                    ImGui.SameLine();
                    var sure = ImGui.GetTime() < confirmUntil;
                    if(UiTheme.SoftButton("qb_reset_slots", sure ? "再次点击确认" : "恢复默认槽位", FontAwesomeIcon.Undo, halfW, btnH, danger: sure)) {
                        confirmUntil = sure ? 0 : ImGui.GetTime() + 3;
                        if(sure) {
                            kept.Slots = QuickBarSettings.DefaultSlots();
                            plugin.Save();
                        }
                    }
                    Tip("将快捷栏的所有槽位恢复为初始默认动作。");
                }
            }
            UiTheme.EndScrollArea();

            ImGui.SetCursorScreenPos(new Vector2(bodyStart.X, bodyStart.Y + bodyH + ruleGap));
            UiTheme.PanelRule();
            var fBtnH = MathF.Round(26f * s);
            var fGap = MathF.Round(6f * s);
            var saveW = MathF.Round(MathF.Max(66f * s, ImGui.CalcTextSize("保存").X + 34f * s));
            var revertW = MathF.Round(MathF.Max(66f * s, ImGui.CalcTextSize("还原").X + 34f * s));
            var defW = MathF.Round(MathF.Max(88f * s, ImGui.CalcTextSize("恢复默认").X + 34f * s));
            var rowY = ImGui.GetCursorPosY() + MathF.Round((footerH - fBtnH) * 0.5f);
            ImGui.SetCursorPosY(rowY);

            ImGui.BeginDisabled(bar.Same(kept));
            if(UiTheme.SoftButton("qb_save", "保存", FontAwesomeIcon.Save, saveW, fBtnH, primary: true)) {
                (kept.On, kept.Rows, kept.Vertical, kept.Locked, kept.ShowInCombat) = (bar.On, bar.Rows, bar.Vertical, bar.Locked, bar.ShowInCombat);
                (kept.Size, kept.WheelSize, kept.Fade) = (bar.Size, bar.WheelSize, bar.Fade);
                plugin.Save();
            }
            ImGui.EndDisabled();

            ImGui.SameLine();
            var rightX = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - (revertW + fGap + defW);
            if(rightX > ImGui.GetCursorPosX()) ImGui.SetCursorPosX(rightX);
            if(UiTheme.SoftButton("qb_revert", "还原", FontAwesomeIcon.Reply, revertW, fBtnH)) {
                draft = kept.Copy();
                edited = false;
            }
            ImGui.SameLine(0, fGap);
            if(UiTheme.SoftButton("qb_default", "恢复默认", FontAwesomeIcon.Undo, defW, fBtnH)) {
                // (still shown, if it was: a reset isn't meant to make it vanish)
                draft = new QuickBarSettings { On = bar.On };
                edited = true;
            }
        }

        private void SlotSection(string? id, float btnH) {
            var action = id == null ? null : plugin.QuickFind(id);
            var height = ImGui.GetFrameHeight();
            ImGui.TextColored(UiTheme.Highlight, slotName);
            var at = ImGui.GetCursorScreenPos();
            SettingsWindow.IconText(ImGui.GetWindowDrawList(), at + new Vector2(height / 2),
                action?.Icon ?? (id == null ? FontAwesomeIcon.Plus : FontAwesomeIcon.Question), action?.Accent ?? UiTheme.TextMuted, 0.92f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + height + ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.AlignTextToFramePadding();
            if(id == null) ImGui.TextColored(UiTheme.TextMuted, "空");
            else ImGui.TextUnformatted(plugin.QuickLabel(id));
            if(id != null && action == null) {
                ImGui.SameLine();
                ImGui.TextColored(UiTheme.TextMuted, "（当前不可用）");
            }
            ImGui.Spacing();
            if(UiTheme.SoftButton("qb_slot_pick", id == null ? "添加" : "更换", id == null ? FontAwesomeIcon.Plus : FontAwesomeIcon.Pen, height: btnH, primary: true)) plugin.quickPickWindow.OpenFor(slot);
            Tip("为此槽位选择一个动作。");
            ImGui.SameLine();
            ImGui.BeginDisabled(id == null);
            if(UiTheme.SoftButton("qb_slot_clear", "清空", FontAwesomeIcon.Times, height: btnH)) plugin.QuickAssign(slot, null);
            Tip("立即清空此槽位。");
            ImGui.EndDisabled();
            if(action?.Stop is not { } stop || action.Now().State is not (QuickState.On or QuickState.Waiting)) return;
            ImGui.SameLine();
            if(UiTheme.SoftButton("qb_slot_stop", action.StopName ?? "停止", FontAwesomeIcon.Stop, height: btnH, danger: true)) stop();
            Tip("立即结束该动作，同时保留在快捷栏中。");
        }
    }

    // (a list window as Face and Signs are: two columns wide, as tall as it's dragged)
    private sealed class QuickPickWindow : CharacterListWindow {
        private readonly record struct Entry(QuickAction Action, string Text);   // (Text: its label, cut to fit the button)

        private QuickSource[] sources = Array.Empty<QuickSource>();
        private readonly List<(QuickSource Source, List<Entry> Entries)> groups = new();
        private string search = string.Empty;
        private string? category;            // (a source's name; null: all of them)
        private bool stale, focus, toTop, headings, chipNames;
        private float fitted, fittedWidth;   // (the font size and width the labels were cut for)
        private int slot, hintSlot = -1, hintTotal;
        private string hint = string.Empty;

        public QuickPickWindow(Plugin plugin) : base(plugin, "快捷栏 - 选择动作###SlappyQuickPick", FontAwesomeIcon.PlusSquare) {
            Size = new Vector2(440, 560);
        }

        internal void OpenFor(int selected) {
            slot = Math.Clamp(selected, 0, QuickBarSettings.SlotCount - 1);
            if(!IsOpen) {
                search = string.Empty;
                focus = toTop = true;
            }
            stale = true;
            plugin.QuickSlotPicking = slot;
            ShowPanel();
        }

        public override void OnClose() => plugin.QuickSlotPicking = -1;

        // (a slot of the second row, that row only tried out in the settings so far: counted as there)
        private int Total => slot < QuickBarSettings.Columns ? plugin.mainConfig.QuickBar.Shown : QuickBarSettings.SlotCount;

        private static float ChipWidth(int count, float width) => (width - count * ImGui.GetStyle().ItemSpacing.X) / (count + 1);

        private static string Fit(string text, float room) {
            if(ImGui.CalcTextSize(text).X <= room) return text;
            var length = text.Length - 1;
            while(length > 1 && ImGui.CalcTextSize(text[..length] + "...").X > room) length--;
            return text[..Math.Max(length, 0)].TrimEnd() + "...";
        }

        /// <summary>The list made again: only as it's opened, searched, or another category or text size picked.</summary>
        private void Refresh(float column, float width) {
            var em = ImGui.GetFontSize();
            stale = false;
            fitted = em;
            fittedWidth = width;
            sources = plugin.QuickSources;
            if(category != null && !Array.Exists(sources, s => s.Name == category)) category = null;
            var chip = ChipWidth(sources.Length, width);
            chipNames = Array.TrueForAll(sources, s => ImGui.CalcTextSize(s.Name).X + 34 * UiScale <= chip);
            // (a search looks through everything, whatever the category)
            var query = search.Trim();
            headings = category == null || query.Length > 0;
            // (beside the label: the icon, and the check's corner)
            var room = MathF.Max(40 * UiScale, column - 22 * UiScale - 2.2f * em);
            groups.Clear();
            foreach(var source in sources) {
                if(query.Length == 0 && category != null && source.Name != category) continue;
                var whole = query.Length == 0 || source.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
                var entries = new List<Entry>();
                foreach(var action in source.Actions())
                    if(whole || action.Label.Contains(query, StringComparison.OrdinalIgnoreCase)) entries.Add(new(action, Fit(action.Label, room)));
                if(entries.Count > 0) groups.Add((source, entries));
            }
        }

        protected override void DrawBody() {
            var em = ImGui.GetFontSize();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = ContentWidth();
            var approxCol = MathF.Max(80f * UiScale, MathF.Floor((width - gap - 12f * UiScale) / 2f));
            if(stale || fitted != em || MathF.Abs(fittedWidth - width) > 1f) Refresh(approxCol, width);

            if(focus) {
                ImGui.SetKeyboardFocusHere();
                focus = false;
            }
            ImGui.SetNextItemWidth(width);
            if(ImGui.InputTextWithHint("##quicksearch", "搜索全部动作...", ref search, 64)) stale = toTop = true;
            Categories(width);

            var height = ListHeight(3.5f * em);
            if(UiTheme.BeginScrollArea("##quicklist", new Vector2(width, height), out var innerW, shadowPad: MathF.Round(4f * UiScale))) {
                var column = MathF.Max(80f * UiScale, MathF.Floor((innerW - gap) / 2f));
                if(toTop) {
                    ImGui.SetScrollY(0);
                    toTop = false;
                }
                if(groups.Count == 0) ImGui.TextColored(UiTheme.TextMuted, search.Length > 0 ? "未找到匹配项。" : "暂无可用动作。");
                foreach(var (source, entries) in groups) {
                    if(headings) DrawSubSectionHeading(source.Name, source.Icon, innerW);
                    for(var i = 0; i < entries.Count; i++) {
                        if(i % 2 == 1) ImGui.SameLine();
                        Choice(entries[i], column);
                    }
                    ImGui.Spacing();
                }
            }
            UiTheme.EndScrollArea();

            var footerStart = ImGui.GetCursorPosY();
            if(hintSlot != slot || hintTotal != Total) {
                (hintSlot, hintTotal) = (slot, Total);
                hint = $"第 {slot + 1} / {Total} 槽位。点击添加，或直接拖到快捷栏上。";
            }
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextColored(UiTheme.TextMuted, hint);
            ImGui.PopTextWrapPos();
            MeasureFooter(footerStart);
        }

        private void Categories(float width) {
            var size = new Vector2(ChipWidth(sources.Length, width), ImGui.GetFrameHeight() * 1.14f);
            var searching = search.Length > 0;
            if(ChoiceTile("qcat_all", null, "全部", size, searching || category == null)) Pick(null);
            for(var i = 0; i < sources.Length; i++) {
                var source = sources[i];
                ImGui.SameLine();
                ImGui.PushID(i);
                if(ChoiceTile("qcat_src", source.Icon, chipNames ? source.Name : null, size, !searching && category == source.Name, source.Accent, source.Accent)) Pick(source.Name);
                if(!chipNames && ImGui.IsItemHovered()) PluginTip.Text(source.Name);
                ImGui.PopID();
            }

            void Pick(string? name) {
                category = name;
                search = string.Empty;
                stale = toTop = true;
            }
        }

        private void Choice(Entry entry, float column) {
            var action = entry.Action;
            var slots = plugin.mainConfig.QuickBar.Slots;
            var pickedHere = slots[slot] == action.Id;
            ImGui.PushID(action.Id);
            var pressed = ChoiceTile("qpick", action.Icon, entry.Text, new Vector2(column, ImGui.GetFrameHeight() * 1.14f), pickedHere, action.Accent, action.Fill);
            var hovered = ImGui.IsItemHovered();
            var corner = new Vector2(ImGui.GetItemRectMax().X, ImGui.GetItemRectMin().Y);
            var dragged = plugin.QuickDragSource(action.Id);
            ImGui.PopID();
            var at = Array.IndexOf(slots, action.Id);
            if(at >= 0 && at < Total)
                SettingsWindow.IconText(ImGui.GetWindowDrawList(), corner + new Vector2(-0.6f, 0.55f) * ImGui.GetFontSize(), FontAwesomeIcon.Check, UiTheme.Highlight, 0.6f);
            if(hovered && !dragged) PluginTip.Show(action.Label, action.Tip, ($"放入槽位 {slot + 1}", "左键"), ("放入任意槽位", "拖动"));
            // (dragged off and back onto itself: a drag thought better of, not a click)
            if(!pressed || plugin.quickDrag != null) return;
            plugin.QuickAssign(slot, action.Id);
            Next();
        }

        /// <summary>On to the next empty slot, round from the last to the first - none left: done.</summary>
        private void Next() {
            var slots = plugin.mainConfig.QuickBar.Slots;
            var total = Total;
            for(var i = 1; i < total; i++) {
                var next = (slot + i) % total;
                if(slots[next] != null) continue;
                plugin.QuickSlotPicking = slot = next;
                return;
            }
            Panel.Close();
        }
    }
}
