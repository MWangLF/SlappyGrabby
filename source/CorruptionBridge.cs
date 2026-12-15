using System;
using System.Linq;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace GrabbySlappy;

// Consumers only. No plugin assembly references and no reverse action subscriptions.
internal sealed class CorruptionBridge : ICorruptionApi, IDisposable {
    private readonly IDalamudPluginInterface pi;
    private readonly Action invalidate;
    private readonly ICallGateSubscriber<int> version, cummy;
    private readonly (ICallGateSubscriber<object> Gate, Action Handler)[] lifecycle;
    private volatile bool cummySeen;
    private readonly ICallGateSubscriber<(bool, string, string, int, string, double, double, int, string, string, string, long, int, bool, bool)> profile;
    private readonly ICallGateSubscriber<string, string> climax;
    private readonly ICallGateSubscriber<string, string, string, double, string> breed;
    private readonly ICallGateSubscriber<double, string, string> arousal;
    private long absentSince;

    internal CorruptionBridge(IDalamudPluginInterface pi, Action invalidate) {
        this.pi = pi;
        this.invalidate = invalidate;
        version = pi.GetIpcSubscriber<int>("Corruption.ApiVersion");
        profile = pi.GetIpcSubscriber<(bool, string, string, int, string, double, double, int, string, string, string, long, int, bool, bool)>("Corruption.GetProfile");
        climax = pi.GetIpcSubscriber<string, string>("Corruption.Climax");
        breed = pi.GetIpcSubscriber<string, string, string, double, string>("Corruption.Breed");
        arousal = pi.GetIpcSubscriber<double, string, string>("Corruption.AddArousal");
        cummy = pi.GetIpcSubscriber<int>("Cummy.ApiVersion");
        lifecycle = [(pi.GetIpcSubscriber<object>("Corruption.Ready"), Changed), (pi.GetIpcSubscriber<object>("Corruption.Disposing"), Changed),
            (pi.GetIpcSubscriber<object>("Cummy.Ready"), CummyChanged), (pi.GetIpcSubscriber<object>("Cummy.Disposing"), CummyChanged)];
        try { foreach(var (gate, handler) in lifecycle) gate.Subscribe(handler); }
        catch { Dispose(); throw; }
    }

    private void CummyChanged() {
        cummySeen = true;
        Changed();
    }

    private void Changed() {
        ForgetAbsence();
        invalidate();
    }

    internal void ForgetAbsence() => System.Threading.Interlocked.Exchange(ref absentSince, 0);

    public LinkProfile Profile() {
        if(!version.HasFunction || version.InvokeFunc() < 2 || !profile.HasFunction) throw new InvalidOperationException();
        var p = profile.InvokeFunc();
        return new(p.Item1, p.Item2, p.Item3, p.Item14, p.Item15);
    }

    // Presence alone vetoes Breed, even for an older or broken provider. Never probe a write gate.
    public bool CummyAbsent() {
        try {
            // IsLoaded=false alone cannot distinguish a long reload from a manual disable.
            // If a previously running instance is still installed, wait for a fresh UI session.
            if(cummy.HasFunction || pi.InstalledPlugins.Any(p => (p.IsLoaded || cummySeen) &&
                (p.InternalName.Contains("Cummy", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("Cummy", StringComparison.OrdinalIgnoreCase)))) {
                cummySeen = true;
            } else {
                var now = Environment.TickCount64;
                var first = System.Threading.Interlocked.CompareExchange(ref absentSince, now, 0);
                return first != 0 && now - first >= 2000;
            }
        } catch(Exception) { }
        ForgetAbsence();
        return false;
    }

    private ICallGateSubscriber<int>? exposureVersion;
    private ICallGateSubscriber<string, string>? report;

    // Both gates must be absent on the ordinary provider. A partial registration, unknown version
    // or a failed query may be a reload, so none of those is permission to fall back to Breed.
    public ExposureSupport ExposureApi() {
        try {
            exposureVersion ??= pi.GetIpcSubscriber<int>("Corruption.ExposureApiVersion");
            report ??= pi.GetIpcSubscriber<string, string>("Corruption.ReportExposure");
            if(exposureVersion.HasFunction)
                return report.HasFunction && exposureVersion.InvokeFunc() == 1 ? ExposureSupport.V1 : ExposureSupport.Unknown;
            if(report.HasFunction) return ExposureSupport.Unknown;
            var original = false;
            foreach(var p in pi.InstalledPlugins) {
                if(!p.IsLoaded) continue;
                if(p.InternalName == "CorruptionCompat") return ExposureSupport.Unknown;
                if(p.InternalName == "Corruption") original = true;
            }
            return original ? ExposureSupport.Missing : ExposureSupport.Unknown;
        } catch(Exception) { return ExposureSupport.Unknown; }
    }

    public string ReportExposure(string json) => report?.InvokeFunc(json) ?? "unavailable";
    public string Climax(string plugin) => climax.InvokeFunc(plugin);
    public string Breed(string name, string world, string plugin, double factor) => breed.InvokeFunc(name, world, plugin, factor);
    public string Arousal(double amount, string plugin) => arousal.InvokeFunc(amount, plugin);

    public void Dispose() {
        foreach(var (gate, handler) in lifecycle) try { gate.Unsubscribe(handler); } catch(Exception) { }
    }
}
