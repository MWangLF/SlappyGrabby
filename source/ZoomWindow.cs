using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace GrabbySlappy;

// Free-resizable windows with crisp native typography (no bitmap font scaling or aspect-ratio locking).
public sealed partial class Plugin {
    /// <summary>Kept at 1.0 so fonts remain crisp at Dalamud's native GlobalScale.</summary>
    internal static float UiZoom = 1f;
    /// <summary>The UI's scale for what's being drawn now: Dalamud's native GlobalScale.</summary>
    internal static float UiScale => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;

    internal abstract class ZoomWindow : Window {
        protected readonly Plugin plugin;
        private readonly Zoom zoom;
        private readonly string displayTitle;
        private readonly Dalamud.Interface.FontAwesomeIcon? headerIcon;
        private readonly bool hasExplicitSize;
        private IDisposable? themeScope;

        protected ZoomWindow(Plugin plugin, string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None,
            Dalamud.Interface.FontAwesomeIcon? icon = null, Vector2? defaultSize = null, Vector2? minSize = null)
            : base(name, Zoom.Flags(flags) | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse) {
            this.plugin = plugin;
            var sep = name.IndexOf("###", StringComparison.Ordinal);
            displayTitle = sep >= 0 ? name[..sep] : name;
            headerIcon = icon;
            zoom = new Zoom(name);
            if(defaultSize is { } ds) {
                Size = ds;
                SizeCondition = ImGuiCond.FirstUseEver;
                hasExplicitSize = true;
            }
            SizeConstraints = new WindowSizeConstraints {
                MinimumSize = minSize ?? new Vector2(280, 160),
                MaximumSize = new Vector2(4000, 4000),
            };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme, panel: true); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        /// <summary>What's in the window.</summary>
        protected abstract void DrawBody();

        /// <summary>Whether the window wraps its whole body in one scroll area (false: the body manages its own scrolling).</summary>
        protected virtual bool ScrollBody => true;

        public sealed override void Draw() {
            var style = ImGui.GetStyle();
            var s = UiScale;
            UiTheme.SubWindowHeader(displayTitle, () => IsOpen = false, headerIcon);
            UiTheme.PanelRule();
            var headerUsed = ImGui.GetCursorPosY();
            var avail = ImGui.GetContentRegionAvail();
            Vector2? measured = null;
            if(ScrollBody) {
                if(UiTheme.BeginScrollArea("##zoom_body", new Vector2(avail.X, MathF.Max(20f, avail.Y)), out _, shadowPad: MathF.Round(8f * s)))
                    measured = zoom.Run(plugin, DrawBody);
                UiTheme.EndScrollArea();
            } else {
                measured = zoom.Run(plugin, DrawBody);
            }
            if(!hasExplicitSize && measured is { } used) {
                var vp = ImGui.GetMainViewport().Size;
                var w = Math.Clamp(MathF.Ceiling(used.X + style.WindowPadding.X * 2f + 16f * s), 280f * s, vp.X * 0.75f);
                var h = Math.Clamp(MathF.Ceiling(headerUsed + used.Y + style.WindowPadding.Y + 16f * s), 160f * s, vp.Y * 0.75f);
                ImGui.SetWindowSize(new Vector2(w, h), ImGuiCond.FirstUseEver);
            }
        }
    }

    /// <summary>Free-resizable window wrapper: fits content once on first draw, then lets the user resize width and height independently without blurring fonts.</summary>
    internal sealed class Zoom {
        private bool sized;

        public Zoom(string name) { }

        /// <summary>Make the window freely resizable with standard scrolling when content exceeds bounds.</summary>
        public static ImGuiWindowFlags Flags(ImGuiWindowFlags flags) =>
            flags & ~(ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

        public Vector2? Run(Plugin plugin, Action body) {
            var availW = ImGui.GetContentRegionAvail().X;
            ImGui.PushItemWidth(MathF.Min(ImGui.GetFontSize() * 15f, MathF.Max(120f * UiScale, availW * 0.55f)));
            ImGui.BeginGroup();
            try { body(); }
            finally {
                ImGui.EndGroup();
                ImGui.PopItemWidth();
            }
            if(!sized) {
                sized = true;
                var used = ImGui.GetItemRectSize();
                if(used.X > 1f && used.Y > 1f) return used;
            }
            return null;
        }
    }
}
