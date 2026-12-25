using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// The Quick Bar's two windows: its settings (a right click on it), laid out as a pair's permissions are, and the picker of what
// goes in a slot. The bar itself: QuickBar.cs.
public sealed partial class Plugin {
    private sealed class QuickBarWindow : Window {
        private static readonly QuickBarSettings Usual = new();
        private readonly Plugin plugin;
        private QuickBarSettings? draft;
        private bool edited;
        private int slot = -1;
        private string slotName = string.Empty;
        private double confirmUntil;       // (Default slots clicked once: until when a second click does it)

        public QuickBarWindow(Plugin plugin) : base("快捷栏###SlappyQuickBar",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings) {
            this.plugin = plugin;
        }

        /// <summary>The bar as it'd be, while this is open. Where it is and what's on it are always the kept ones: those
        /// change by dragging, not here.</summary>
        internal QuickBarSettings? Draft {
            get {
                if(!IsOpen || draft == null) return null;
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
            IsOpen = true;
            BringToFront();
        }

        public override void OnClose() => draft = null;

        // (the first time: over the middle, clear of where the bar starts out)
        public override void PreDraw() {
            var view = ImGui.GetMainViewport();
            ImGui.SetNextWindowPos(view.Pos + view.Size * new Vector2(0.5f, 0.42f), ImGuiCond.FirstUseEver, new Vector2(0.5f));
        }

        private static float ActionWidth(string label) =>
            ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X + 2 * ImGui.GetStyle().FramePadding.X;

        private static bool ActionButton(string label, FontAwesomeIcon icon, float width = 0) {
            var at = ImGui.GetCursorScreenPos();
            var height = ImGui.GetFrameHeight();
            ImGui.PushID(label);
            var clicked = ImGui.Button("##action", new Vector2(width > 0 ? width : ActionWidth(label), height));
            ImGui.PopID();
            var draw = ImGui.GetWindowDrawList();
            var style = ImGui.GetStyle();
            at.X += style.FramePadding.X;
            SettingsWindow.IconText(draw, at + new Vector2(height / 2), icon, style.Colors[(int)ImGuiCol.Text], 0.8f);
            draw.AddText(at + new Vector2(height + style.ItemInnerSpacing.X, style.FramePadding.Y), ImGui.GetColorU32(ImGuiCol.Text), label);
            return clicked;
        }

        private static void Tip(string text) { if(ImGui.IsItemHovered()) PluginTip.Text(text); }

        private bool Option(string label, FontAwesomeIcon icon, ref bool value, string tip) {
            var changed = PermissionCheck(label, icon, ref value);
            Tip(tip);
            edited |= changed;
            return changed;
        }

        private void Percent(string label, ref float value, float least, float most, float usual, float column, float width, string tip) {
            ImGui.PushID(label);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(ImGui.GetStyle().WindowPadding.X + column);
            ImGui.SetNextItemWidth(width - column);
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

        public override void Draw() {
            if(Draft is not { } bar) {
                IsOpen = false;
                return;
            }
            var kept = plugin.mainConfig.QuickBar;
            // (changed elsewhere - shown or hidden from the main window - with nothing changed here: as that has it)
            if(bar.Same(kept)) edited = false;
            else if(!edited) {
                draft = kept.Copy();
                bar = Draft!;
            }
            var space = ImGui.GetStyle().ItemSpacing.X;
            var saveWidth = ActionWidth("保存");
            var groupWidth = ActionWidth("还原") + space + ActionWidth("恢复默认");
            var width = MathF.Max(saveWidth + 2 * space + groupWidth, 21 * ImGui.GetFontSize());
            ImGui.Dummy(new Vector2(width, 0));
            if(slot >= 0) {
                SlotSection(kept.Slots[slot]);
                ImGui.Separator();
            }

            Option("显示快捷栏", FontAwesomeIcon.Eye, ref bar.On, "在屏幕上保持显示快捷栏。");
            var second = bar.Rows > 1;
            if(Option("第二行", FontAwesomeIcon.Bars, ref second, "额外增加五个槽位。")) bar.Rows = second ? 2 : 1;
            Option("竖向排列", FontAwesomeIcon.ArrowsAltV, ref bar.Vertical, "将快捷栏改为纵向显示。");
            Option("锁定位置", FontAwesomeIcon.Lock, ref bar.Locked, "防止误拖快捷栏及其中的槽位。");
            Option("战斗中显示", FontAwesomeIcon.ShieldAlt, ref bar.ShowInCombat, "进入战斗时仍保持显示快捷栏。");
            Option("Ctrl + 滚轮缩放", FontAwesomeIcon.SearchPlus, ref bar.WheelSize, "在快捷栏上按住 Ctrl 并滚动滚轮以调整大小。");
            ImGui.Spacing();
            var column = MathF.Max(ImGui.CalcTextSize("图标大小").X, ImGui.CalcTextSize("空闲透明度").X) + 2 * space;
            Percent("图标大小", ref bar.Size, QuickBarSettings.SizeLeast, QuickBarSettings.SizeMost, Usual.Size, column, width, "快捷栏的缩放大小。");
            Percent("空闲透明度", ref bar.Fade, QuickBarSettings.FadeLeast, 1f, Usual.Fade, column, width, "鼠标移开时快捷栏的可见度。");
            ImGui.Spacing();
            if(ActionButton("重置位置", FontAwesomeIcon.ArrowsAlt)) {
                (kept.X, kept.Y) = (Usual.X, Usual.Y);
                plugin.Save();
            }
            Tip("立即将快捷栏移回默认位置。");
            ImGui.SameLine();
            var sure = ImGui.GetTime() < confirmUntil;
            // (as wide either way: nothing moves under the mouse between the two clicks)
            if(ActionButton(sure ? "再次点击确认" : "恢复默认槽位", FontAwesomeIcon.Undo, MathF.Max(ActionWidth("再次点击确认"), ActionWidth("恢复默认槽位")))) {
                confirmUntil = sure ? 0 : ImGui.GetTime() + 3;
                if(sure) {
                    kept.Slots = QuickBarSettings.DefaultSlots();
                    plugin.Save();
                }
            }
            Tip("将快捷栏的所有槽位恢复为初始默认动作。");
            ImGui.Separator();

            ImGui.BeginDisabled(bar.Same(kept));
            if(ActionButton("保存", FontAwesomeIcon.Save)) {
                (kept.On, kept.Rows, kept.Vertical, kept.Locked, kept.ShowInCombat) = (bar.On, bar.Rows, bar.Vertical, bar.Locked, bar.ShowInCombat);
                (kept.Size, kept.WheelSize, kept.Fade) = (bar.Size, bar.WheelSize, bar.Fade);
                plugin.Save();
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            var left = ImGui.GetContentRegionAvail().X - groupWidth;
            if(left > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + left);
            if(ActionButton("还原", FontAwesomeIcon.Reply)) {
                draft = kept.Copy();
                edited = false;
            }
            ImGui.SameLine();
            if(ActionButton("恢复默认", FontAwesomeIcon.Undo)) {
                // (still shown, if it was: a reset isn't meant to make it vanish)
                draft = new QuickBarSettings { On = bar.On };
                edited = true;
            }
        }

        private void SlotSection(string? id) {
            var action = id == null ? null : plugin.QuickFind(id);
            var height = ImGui.GetFrameHeight();
            ImGui.TextUnformatted(slotName);
            var at = ImGui.GetCursorScreenPos();
            SettingsWindow.IconText(ImGui.GetWindowDrawList(), at + new Vector2(height / 2),
                action?.Icon ?? (id == null ? FontAwesomeIcon.Plus : FontAwesomeIcon.Question), action?.Accent ?? ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled], 0.92f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + height + ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.AlignTextToFramePadding();
            if(id == null) ImGui.TextDisabled("空");
            else ImGui.TextUnformatted(plugin.QuickLabel(id));
            if(id != null && action == null) {
                ImGui.SameLine();
                ImGui.TextDisabled("（当前不可用）");
            }
            if(ActionButton(id == null ? "添加" : "更换", id == null ? FontAwesomeIcon.Plus : FontAwesomeIcon.Pen)) plugin.quickPickWindow.OpenFor(slot);
            Tip("为此槽位选择一个动作。");
            ImGui.SameLine();
            ImGui.BeginDisabled(id == null);
            if(ActionButton("清空", FontAwesomeIcon.Times)) plugin.QuickAssign(slot, null);
            Tip("立即清空此槽位。");
            ImGui.EndDisabled();
            if(action?.Stop is not { } stop || action.Now().State is not (QuickState.On or QuickState.Waiting)) return;
            ImGui.SameLine();
            if(ActionButton(action.StopName ?? "停止", FontAwesomeIcon.Stop)) stop();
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
        private float fitted;                // (the font size the labels were cut for)
        private int slot, hintSlot = -1, hintTotal;
        private string hint = string.Empty;

        public QuickPickWindow(Plugin plugin) : base(plugin, "快捷栏 - 选择动作###SlappyQuickPick") {
            Size = new Vector2(420, 520);
        }

        internal void OpenFor(int selected) {
            slot = Math.Clamp(selected, 0, QuickBarSettings.SlotCount - 1);
            if(!IsOpen) {
                search = string.Empty;
                focus = toTop = true;
            }
            stale = true;
            plugin.QuickSlotPicking = slot;
            IsOpen = true;
            BringToFront();
        }

        public override void OnClose() => plugin.QuickSlotPicking = -1;

        public override void PreDraw() {
            base.PreDraw();
            var view = ImGui.GetMainViewport();
            ImGui.SetNextWindowPos(view.Pos + view.Size * new Vector2(0.5f, 0.42f), ImGuiCond.FirstUseEver, new Vector2(0.5f));
        }

        // (a slot of the second row, that row only tried out in the settings so far: counted as there)
        private int Total => slot < QuickBarSettings.Columns ? plugin.mainConfig.QuickBar.Shown : QuickBarSettings.SlotCount;

        private static float ChipWidth(int sources, float width) => (width - sources * ImGui.GetStyle().ItemSpacing.X) / (sources + 1);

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
            sources = plugin.QuickSources;
            if(category != null && !Array.Exists(sources, s => s.Name == category)) category = null;
            var chip = ChipWidth(sources.Length, width);
            chipNames = Array.TrueForAll(sources, s => ImGui.CalcTextSize(s.Name).X + 34 * UiScale <= chip);
            // (a search looks through everything, whatever the category)
            var query = search.Trim();
            headings = category == null || query.Length > 0;
            // (beside the label: the icon, and the check's corner)
            var room = column - 22 * UiScale - 2.2f * em;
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
            var column = ListColumn();
            var gap = ImGui.GetStyle().ItemSpacing.X;
            var width = column * 2 + ImGui.GetStyle().ScrollbarSize + gap * 2;
            if(stale || fitted != ImGui.GetFontSize()) Refresh(column, width);

            if(focus) {
                ImGui.SetKeyboardFocusHere();
                focus = false;
            }
            ImGui.SetNextItemWidth(width);
            if(ImGui.InputTextWithHint("##quicksearch", "搜索全部动作...", ref search, 64)) stale = toTop = true;
            Categories(width);

            var listTop = ImGui.GetCursorPosY();
            if(ImGui.BeginChild("##quicklist", new Vector2(width, ListHeight()), false)) {
                if(toTop) {
                    ImGui.SetScrollY(0);
                    toTop = false;
                }
                if(groups.Count == 0) ImGui.TextDisabled(search.Length > 0 ? "未找到匹配项。" : "暂无可用动作。");
                foreach(var (source, entries) in groups) {
                    if(headings) PanelHeading(source.Name, source.Icon, ImGui.GetContentRegionAvail().X);
                    if(!ImGui.BeginTable(source.Name, 2, ImGuiTableFlags.SizingFixedFit)) continue;
                    ImGui.TableSetupColumn("a", ImGuiTableColumnFlags.WidthFixed, column);
                    ImGui.TableSetupColumn("b", ImGuiTableColumnFlags.WidthFixed, column);
                    foreach(var entry in entries) {
                        ImGui.TableNextColumn();
                        Choice(entry, column);
                    }
                    ImGui.EndTable();
                    ImGui.Spacing();
                }
            }
            ImGui.EndChild();

            var footerStart = ImGui.GetCursorPosY();
            if(hintSlot != slot || hintTotal != Total) {
                (hintSlot, hintTotal) = (slot, Total);
                hint = $"第 {slot + 1} / {Total} 槽位。点击添加，或直接拖到快捷栏上。";
            }
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextDisabled(hint);
            ImGui.PopTextWrapPos();
            MeasureFooter(listTop, footerStart);
        }

        private void Categories(float width) {
            var size = new Vector2(ChipWidth(sources.Length, width), ImGui.GetFrameHeight() * 1.14f);
            var searching = search.Length > 0;
            if(SettingsWindow.ActionButton("##all", null, "全部", size, searching || category == null, PanelAccent, PanelSelection)) Pick(null);
            for(var i = 0; i < sources.Length; i++) {
                var source = sources[i];
                ImGui.SameLine();
                ImGui.PushID(i);
                if(SettingsWindow.ActionButton("##source", source.Icon, chipNames ? source.Name : null, size, !searching && category == source.Name,
                    source.Accent, Vector4.Lerp(SettingsWindow.ActionBackground, source.Accent, 0.42f))) Pick(source.Name);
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
            ImGui.PushID(action.Id);
            var pressed = SettingsWindow.ActionButton("##pick", action.Icon, entry.Text, new Vector2(column, ImGui.GetFrameHeight() * 1.14f),
                slots[slot] == action.Id, action.Accent, action.Fill);
            var hovered = ImGui.IsItemHovered();
            var corner = new Vector2(ImGui.GetItemRectMax().X, ImGui.GetItemRectMin().Y);
            var dragged = plugin.QuickDragSource(action.Id);
            ImGui.PopID();
            var at = Array.IndexOf(slots, action.Id);
            if(at >= 0 && at < Total)
                SettingsWindow.IconText(ImGui.GetWindowDrawList(), corner + new Vector2(-0.6f, 0.55f) * ImGui.GetFontSize(), FontAwesomeIcon.Check, SettingsWindow.White, 0.6f);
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
            IsOpen = false;
        }
    }
}
