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
        private IDisposable? themeScope;

        protected ZoomWindow(Plugin plugin, string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None) : base(name, Zoom.Flags(flags)) {
            this.plugin = plugin;
            zoom = new Zoom(name);
            var s = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(220 * s, 120 * s), MaximumSize = new Vector2(4000, 4000) };
        }

        public override void PreDraw() { themeScope = UiTheme.PushWindow(plugin.config.PurpleTheme); }
        public override void PostDraw() { themeScope?.Dispose(); themeScope = null; }

        /// <summary>What's in the window.</summary>
        protected abstract void DrawBody();

        public sealed override void Draw() => zoom.Run(plugin, DrawBody);
    }

    /// <summary>Free-resizable window wrapper: fits content once on first draw, then lets the user resize width and height independently without blurring fonts.</summary>
    internal sealed class Zoom {
        private bool sized;

        public Zoom(string name) { }

        /// <summary>Make the window freely resizable with standard scrolling when content exceeds bounds.</summary>
        public static ImGuiWindowFlags Flags(ImGuiWindowFlags flags) =>
            flags & ~(ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

        public void Run(Plugin plugin, Action body) {
            var style = ImGui.GetStyle();
            var start = ImGui.GetCursorStartPos();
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
                if(used.X > 1f && used.Y > 1f) {
                    var vp = ImGui.GetMainViewport().Size;
                    var w = Math.Clamp(MathF.Ceiling(start.X + used.X + style.WindowPadding.X + 12f * UiScale), 260f * UiScale, vp.X * 0.75f);
                    var h = Math.Clamp(MathF.Ceiling(start.Y + used.Y + style.WindowPadding.Y + 8f * UiScale), 140f * UiScale, vp.Y * 0.75f);
                    ImGui.SetWindowSize(new Vector2(w, h), ImGuiCond.FirstUseEver);
                }
            }
        }
    }
}
