using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;

namespace GrabbySlappy;

// A docked panel remains open in WindowSystem. Only the final frame of a real
// close asks the owner to run its normal close path.
internal sealed class UiPanelState(string id, UiSideTabs tabs) {
    public string Id => id;
    public bool Docked { get; private set; }
    public bool Animating => motion != null;
    public bool Closing => motion?.Mode == UiWindowMotion.Kind.Close;
    private UiWindowMotion? motion;
    private UiWindowMotion? lastAppliedMotion;
    private int lastAppliedFrame = -1;
    private RectF bounds;
    private Vector2? source;
    private int first;
    private bool firstOpenFrame, submitted;
    public bool Opening => motion?.Mode == UiWindowMotion.Kind.Open;
    public bool HasMotionThisFrame => lastAppliedMotion != null && lastAppliedFrame == ImGui.GetFrameCount();

    public void ApplyMotionToAttached(int attachFirst, int attachEnd) {
        if(lastAppliedMotion != null && lastAppliedFrame == ImGui.GetFrameCount())
            lastAppliedMotion.ApplyToIndependent(attachFirst, attachEnd, bounds);
    }

    // Only button handlers read the last item. Commands may run outside a frame.
    public static Vector2 ButtonCenter => (ImGui.GetItemRectMin() + ImGui.GetItemRectMax()) * 0.5f;

    public void BeforeBegin() {
        first = ImGui.GetCurrentContext().WindowsActiveCount;
        submitted = false;
    }

    // NoInputs on the root alone does not block controls in its scroll children.
    public ContentScope BeginContent() {
        submitted = true;
        var pos = ImGui.GetWindowPos();
        bounds = new(pos, pos + ImGui.GetWindowSize());
        if(Animating) {
            ImGui.PushStyleVar(ImGuiStyleVar.DisabledAlpha, 1f);
            ImGui.BeginDisabled();
        }
        return new(Animating);
    }

    internal readonly struct ContentScope(bool disabled) : System.IDisposable {
        public void Dispose() {
            if(!disabled) return;
            ImGui.EndDisabled();
            ImGui.PopStyleVar();
        }
    }

    public void Close() {
        if(Docked || (Animating && !Opening)) return;
        motion = new(UiWindowMotion.Kind.Close, motion);
        UiTheme.CancelTooltip();
    }

    public void Dock(string label, FontAwesomeIcon icon) {
        if(Docked || Animating) return;
        tabs.Add(id, label, icon);
        motion = new(UiWindowMotion.Kind.Dock);
        UiTheme.CancelTooltip();
    }

    public void Reset() {
        if(Docked || motion?.Mode == UiWindowMotion.Kind.Dock) tabs.Remove(id);
        Docked = false;
        motion = null;
        source = null;
    }

    public void Open(Vector2? button = null) {
        Reset();
        source = button;
        motion = new(UiWindowMotion.Kind.Open);
        firstOpenFrame = true;
    }

    public void Show(RectF? home, Vector2? button = null) {
        if(Docked) {
            var tab = home.HasValue ? tabs.VisibleCenter(id, home.Value) : null;
            Open(tab ?? button);
        } else if(motion?.Mode is UiWindowMotion.Kind.Close or UiWindowMotion.Kind.Dock) {
            var interrupted = motion;
            Reset();
            motion = new(UiWindowMotion.Kind.Open, interrupted);
            firstOpenFrame = true;
        }
    }

    public bool AfterEnd(RectF? home) {
        if(motion == null || (Opening && !submitted)) return false;
        var target = source;
        if(motion.Mode == UiWindowMotion.Kind.Dock && home.HasValue) target = tabs.Target(id, home.Value).Center;
        // Start on the actual anchor, even if the first drawing frame was slow.
        var dt = Opening && firstOpenFrame ? 0f : UiTheme.DeltaTime;
        firstOpenFrame = false;
        var applied = motion;
        var finished = motion.Apply(first, ImGui.GetCurrentContext().WindowsActiveCount, bounds, target, dt);
        lastAppliedMotion = applied;
        lastAppliedFrame = ImGui.GetFrameCount();
        if(!finished) return false;
        var mode = motion.Mode;
        motion = null;
        source = null;
        Docked = mode == UiWindowMotion.Kind.Dock;
        return mode == UiWindowMotion.Kind.Close;
    }
}
