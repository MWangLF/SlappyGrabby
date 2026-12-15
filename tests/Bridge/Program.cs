using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace Dalamud.Plugin.Ipc {
    sealed class ICallGateSubscriber<T> {
        internal Action? Signal;
        internal void Subscribe(Action a) => Signal += a;
        internal void Unsubscribe(Action a) => Signal -= a;
        internal Func<T>? Read;
        internal bool HasFunction => Read != null;
        internal T InvokeFunc() => Read!();
    }
    sealed class ICallGateSubscriber<A,T> {
        internal Func<A,T>? Call { get; set; }
        internal bool HasFunction => Call != null;
        internal T InvokeFunc(A a) => Call == null ? throw new Exception("unexpected write") : Call(a);
    }
    sealed class ICallGateSubscriber<A,B,T> { internal T InvokeFunc(A a,B b) => throw new Exception("unexpected write"); }
    sealed class ICallGateSubscriber<A,B,C,D,T> { internal T InvokeFunc(A a,B b,C c,D d) => throw new Exception("unexpected write"); }
}
namespace Dalamud.Plugin {
    sealed class IDalamudPluginInterface {
        internal bool Broken;
        internal readonly List<(string Name, string InternalName, bool IsLoaded)> Plugins = [];
        internal IEnumerable<(string Name, string InternalName, bool IsLoaded)> InstalledPlugins => Broken ? throw new Exception() : Plugins;
        private readonly Dictionary<string,object> gates = new();
        internal ICallGateSubscriber<T> GetIpcSubscriber<T>(string k) {
            if(!gates.TryGetValue(k, out var o)) gates[k] = o = new ICallGateSubscriber<T>();
            return (ICallGateSubscriber<T>)o;
        }
        internal ICallGateSubscriber<A,T> GetIpcSubscriber<A,T>(string k) {
            if(k is not ("Corruption.Climax" or "Corruption.ReportExposure")) throw new Exception(k);
            if(!gates.TryGetValue(k, out var o)) gates[k] = o = new ICallGateSubscriber<A,T>();
            return (ICallGateSubscriber<A,T>)o;
        }
        internal ICallGateSubscriber<A,B,T> GetIpcSubscriber<A,B,T>(string k) => k == "Corruption.AddArousal" ? new() : throw new Exception(k);
        internal ICallGateSubscriber<A,B,C,D,T> GetIpcSubscriber<A,B,C,D,T>(string k) => k == "Corruption.Breed" ? new() : throw new Exception(k);
    }
}
namespace GrabbySlappy {
    static class Environment { internal static long TickCount64 = 100; }
    static class Program {
        static int checks;
        static void Check(bool ok) { if(!ok) throw new Exception($"check {checks + 1}"); checks++; }
        static void Main() {
            var pi = new IDalamudPluginInterface();
            var changes = 0;
            using var bridge = new CorruptionBridge(pi, () => changes++);
            var version = pi.GetIpcSubscriber<int>("Corruption.ApiVersion");
            foreach(var read in new Func<int>?[] { null, () => 1 }) {
                version.Read = read;
                try { bridge.Profile(); throw new Exception("unavailable"); } catch(InvalidOperationException) { checks++; }
            }
            version.Read = () => 2;
            pi.GetIpcSubscriber<(bool,string,string,int,string,double,double,int,string,string,string,long,int,bool,bool)>("Corruption.GetProfile").Read =
                () => (true,"Me","Home",0,"",0,0,0,"","","",0,0,true,false);
            Check(bridge.Profile() == new LinkProfile(true,"Me","Home",true,false));
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            pi.Plugins.Add(("Corruption", "Corruption", true));
            Check(bridge.ExposureApi() == ExposureSupport.Missing);
            pi.Plugins.Add(("Corruption", "CorruptionCompat", true));
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            pi.Plugins.Clear();
            var api = pi.GetIpcSubscriber<int>("Corruption.ExposureApiVersion");
            var report = pi.GetIpcSubscriber<string,string>("Corruption.ReportExposure");
            api.Read = () => 1;
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            int writes = 0;
            report.Call = json => { writes++; return json == "{}" ? "invalid" : "ignored"; };
            api.Read = null;
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            api.Read = () => throw new Exception();
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            api.Read = () => 2;
            Check(bridge.ExposureApi() == ExposureSupport.Unknown);
            api.Read = () => 1;
            Check(bridge.ExposureApi() == ExposureSupport.V1 && writes == 0);
            Check(bridge.ReportExposure("{}") == "invalid" && writes == 1);
            Check(!bridge.CummyAbsent());
            Environment.TickCount64 += 2001;
            Check(bridge.CummyAbsent());
            pi.Broken = true;
            Check(!bridge.CummyAbsent());
            pi.Broken = false;
            Check(!bridge.CummyAbsent());
            pi.Plugins.Add(("Other", "Cummy", true));
            Environment.TickCount64 += 3000;
            Check(!bridge.CummyAbsent());
            pi.Plugins[0] = ("Other", "Cummy", false);
            pi.GetIpcSubscriber<object>("Cummy.Disposing").Signal!();
            Check(!bridge.CummyAbsent());
            Environment.TickCount64 += 30000;
            Check(!bridge.CummyAbsent());
            pi.Plugins.Clear();
            var old = pi.GetIpcSubscriber<int>("Cummy.ApiVersion");
            old.Read = () => throw new Exception("must not invoke");
            Check(!bridge.CummyAbsent());
            foreach(var name in new[] { "Corruption.Ready", "Corruption.Disposing", "Cummy.Ready" }) pi.GetIpcSubscriber<object>(name).Signal!();
            Check(changes == 4);
            bridge.Dispose();
            foreach(var name in new[] { "Corruption.Ready", "Corruption.Disposing", "Cummy.Ready", "Cummy.Disposing" })
                Check(pi.GetIpcSubscriber<object>(name).Signal == null);
            Console.WriteLine($"PASS {checks} adapter checks");
        }
    }
}
