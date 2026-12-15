using Corruption.Core;
using Corruption.Tests;
using GrabbySlappy;

// In-memory boundary: the real sender builds the only payload the receiver sees. No host or file store.
internal sealed class EngineCheck : ICorruptionApi {
    private sealed class Rolls : Random {
        internal int Calls;
        public override double NextDouble() { Calls++; return .99; }
    }
    private readonly Rolls rolls = new();
    private readonly EngineRig rig;
    private readonly CorruptionEvents queue = new();
    private readonly LinkPeer peer = new(new object(),2,222,"partner");
    private int serial, forbidden, requests;
    private string? last, reply;
    private CummyPresence presence = CummyPresence.Absent;
    private const long At = 9000;

    private EngineCheck(bool tag = true, bool consent = true) {
        rig = new EngineRig(rolls) { BobVisible = tag };
        rig.Save.Goals.Achievements.UnionWith(GoalCatalog.Achievements.Select(a => a.Id));
        rig.Save.Level = 50;
        rig.Save.SeenPartners.Add(rig.Bob.Key);
        rig.Save.SeenActs.Add(rig.Act.Key);
        rig.Save.PluginConsent.Allowed = true;
        PregnancyBook.Enable(rig.Save.Pregnancy, true, false, 5, rig.Now);
        rig.BobBody = BodyTag.Empty with { Flags = BodyFlags.CanBreed };
        rig.Engine.UseSlappyExposures = true;
        rig.Run(11);
        queue.Open(new(1,2,3,1,111, LinkOption.Exposure | (consent ? LinkOption.Breed : 0)), consent, ExposureSupport.V1);
        Packet(0,true);
    }

    public LinkProfile Profile() => new(true,"Alice A","W",false,false);
    public bool CummyAbsent() => presence == CummyPresence.Absent;
    public ExposureSupport ExposureApi() => ExposureSupport.V1;
    public string Breed(string name, string world, string plugin, double factor) { forbidden++; return "error"; }
    public string Climax(string plugin) { forbidden++; return "error"; }
    public string Arousal(double value, string plugin) { forbidden++; return "error"; }
    private string Deliver(string json) => ExposureRouting.Receive(json,true,e => rig.Engine.ReportExposure(e,rig.Now));
    public string ReportExposure(string json) {
        requests++;
        last = json;
        rig.Engine.UseSlappyExposures = ExposureRouting.Resolve(ExposureSource.Auto,presence,true) == ExposureSource.Slappy;
        return reply = Deliver(json);
    }
    private void Packet(int n,bool inside) => queue.Observe(new(queue.Epoch,At,LinkKind.Remote,2,1,Peer:peer,Serial:n),inside);
    private long Count(GoalKind goal) => rig.Save.Goals.Stats.GetValueOrDefault(goal.ToString());
    private static void Check(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) {
        if(!ok) throw new Exception($"engine assertion {line}");
    }
    private void Send(LinkKind kind, int which = 0, string result = "accepted") {
        var before = requests;
        if(kind is LinkKind.Remote or LinkKind.Layer) {
            Packet(++serial,kind == LinkKind.Remote);
            Packet(serial,kind == LinkKind.Remote);
            Check(queue.Take(At,true,out var start));
            if(kind == LinkKind.Remote) queue.Confirm(start with { Which = which });
            else {
                var burst = new ExposureBurst(start with { Display = 2 });
                queue.Observe(burst.Contact(2,1,queue.Epoch,At,"ch")!.Value);
                Check(burst.Contact(2,1,queue.Epoch,At,"bk") == null);
            }
        } else queue.Observe(new(queue.Epoch,At,kind,1,1,which));
        Check(queue.Take(At,false,out var ready));
        for(int i=0;i<2;i++) queue.Dispatch(ready,At,this,"Alice A","W",rig.Bob.Name,rig.Bob.World);
        Check(requests == before+1 && forbidden == 0 && reply == result);
        Check(!queue.Take(At,false,out _) && !queue.Take(At,true,out _));
        if(result == "accepted") Check(Deliver(last!) == "duplicate");
    }
    private static void Main() {
        foreach(var tagFirst in new[] { true,false }) foreach(var inside in new[] { true,false }) {
            var c = new EngineCheck();
            var own = 0;
            c.rig.Engine.Climaxed += () => own++;
            var xp = c.rig.Save.Xp;
            if(tagFirst) c.rig.BobClimaxes();
            c.Send(inside ? LinkKind.Remote : LinkKind.Layer);
            if(!tagFirst) c.rig.BobClimaxes();
            Check(own == 0 && c.Count(GoalKind.PartnerClimaxes)==1);
            Check(c.Count(GoalKind.LayersReceived)==(inside ? 0 : 1) && c.Count(GoalKind.Creampies)==(inside ? 1 : 0));
            var expected = c.rig.Balance.ClimaxXp * c.rig.Balance.PartnerClimaxShare + (inside ? CreampieRules.Xp : c.rig.Balance.LayerXp);
            Check(Math.Abs(c.rig.Save.Xp-xp-expected)<1e-6 && c.rolls.Calls==(inside ? 1 : 0));
            Check(c.rig.Host.Layers.Count == 0 && c.rig.Host.Creampies.Count == 0);
        }
        var noTag = new EngineCheck(tag:false);
        noTag.Send(LinkKind.Remote);
        noTag.Send(LinkKind.Layer);
        Check(noTag.rolls.Calls == 1 && noTag.rig.Save.Xp == 0);
        var noBirth = new EngineCheck(consent:false);
        noBirth.Send(LinkKind.Remote); noBirth.Send(LinkKind.Remote,1); noBirth.Send(LinkKind.Layer);
        Check(noBirth.rolls.Calls == 0 && noBirth.rig.Engine.ExposureLayers==1 && noBirth.rig.Engine.ExposureDrips.Count==2);
        noBirth.Send(LinkKind.Clean);
        Check(noBirth.rig.Engine.ExposureLayers==0 && noBirth.rig.Engine.ExposureDrips.Count==2);
        noBirth.Send(LinkKind.DripEnd,1);
        Check(noBirth.rig.Engine.ExposureDrips.Single().Key=="pussy");
        noBirth.Send(LinkKind.Reset);
        Check(noBirth.rig.Engine.ExposureDrips.Count==0);
        foreach(var state in new[] { CummyPresence.Unknown,CummyPresence.Active }) {
            var c = new EngineCheck { presence = state };
            c.Send(LinkKind.Remote,result:"ignored");
            Check(c.rolls.Calls==0 && c.rig.Engine.ExposureDrips.Count==0);
        }
        var revoked = new EngineCheck();
        revoked.rig.Save.PluginConsent.Allowed = false;
        revoked.Send(LinkKind.Remote,result:"not-allowed");
        Check(revoked.rolls.Calls == 0);
        var lost = new EngineCheck();
        lost.Send(LinkKind.Layer);
        lost.rig.Run(11); lost.rig.BobClimaxes();
        Check(lost.Count(GoalKind.LayersReceived)==0);
        Console.WriteLine("PASS 10 sender -> receiver engine scenarios, including both tag orders, duplicate, delayed tag and controls");
    }
}
