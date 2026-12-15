using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private static void Check(bool ok, string message) {
        if(!ok) throw new InvalidOperationException(message);
    }

    private void Drain(int count) {
        while(linkEvents.Take(clock.TickCount64, false, out var item)) {
            Check(item.Kind == LinkKind.Layer && item.Peer == peer && item.Display == Sender && item.On == Me, "contact attribution");
            linkEvents.Dispatch(item, clock.TickCount64, sink, "Self", "Here", "Remote", "There");
        }
        Check(sink.Reports.Count == count, $"expected {count} reports, got {sink.Reports.Count}");
        foreach(var json in sink.Reports) {
            using var doc = JsonDocument.Parse(json);
            Check(doc.RootElement.GetProperty("part").GetString() == "al", "wrong anchor");
        }
    }

    private void Drop(ExposureBurst? burst) {
        var p = shotPieces[FreeShotPieceIndex()];
        p.Stage = 1;
        p.At = Origin; p.Speed = Vector3.UnitZ; p.From = Sender; p.Exposure = burst;
        p.Since = clock.Elapsed.TotalSeconds;
    }

    private void Rope(ExposureBurst? burst) => StartStrand(5,1,1,clock.Elapsed.TotalSeconds,Vector3.Zero,Sender,burst);
    private bool Pinned => cumStrands.Any(s => s.On && s.P.Any(point => point.State == 2 && point.Actor == Me));
    private bool Stuck => shotPieces.Any(p => p.Stage == 4 && p.OnActor == Me);

    private static unsafe void Main() {
        var checks = 0;
        void Run(string label, Action<Plugin> action) {
            var stackPose = new FakePose { ModelInSync = 1 };
            var p = new Plugin(&stackPose);
            action(p);
            Console.WriteLine("PASS " + label);
            checks++;
        }
        Run("real projectile contact", p => {
            p.Vertex(Origin); p.Drop(new(p.Start())); p.Frame(); Check(p.Stuck, "drop missed"); p.Drain(1);
        });
        Run("real strand contact", p => {
            p.Vertex(Origin); p.Rope(new(p.Start())); p.Frame(); Check(p.Pinned, "strand missed"); p.Drain(1);
        });
        Run("mixed batch", p => {
            p.Vertex(Origin); var batch = new ExposureBurst(p.Start());
            p.Drop(batch); p.Drop(batch); p.Rope(batch); p.Frame();
            Check(p.Pinned && p.Stuck, "both paths must hit"); p.Drain(1);
            p.Drop(batch); p.Frame(); p.Drain(1);
        });
        Run("remote start and pulses", p => {
            for(var i=0;i<12;i++) p.Vertex(Origin + i * 0.003f * Vector3.UnitZ);
            p.OtherClimaxStart(Sender,false,p.Start());
            for(var i=0;i<470;i++) { p.Frame(); if(p.Pinned || p.Stuck) p.Drain(1); }
            Check(p.Pinned || p.Stuck,"no pulse contact"); p.Drain(1);
        });
        Run("hidden effects skip queued contacts and clear once", p => {
            p.Vertex(Origin); var batch = new ExposureBurst(p.Start());
            p.Drop(batch); p.Rope(batch); p.mainConfig.CumOn = false; p.Frame();
            Check(!p.Pinned && !p.Stuck && p.CumJustHidden() && !p.CumJustHidden(), "hidden contact or repeated cleanup");
            Check(!p.keptClearAsked && !p.keptCleanSelfAsked, "hide requested an explicit clean"); p.Drain(0);
        });
        Run("hidden pulses and re-enable", p => {
            p.mainConfig.CumOn = false; p.CumJustHidden(); p.Vertex(Origin);
            p.OtherClimaxStart(Sender,false,p.Start());
            for(var i=0;i<470;i++) p.Frame();
            Check(!p.Pinned && !p.Stuck && p.shotsDue.Count == 0 && !p.cumStrands.Any(s=>s.On), "emission while hidden");
            p.mainConfig.CumOn = true; Check(!p.CumJustHidden(), "cleanup on enable"); p.Frame(); p.Drain(0);
            p.Drop(new(p.Start(2))); p.Frame(); p.Drain(1);
        });
        Run("hiding does not end an authorized timer", p => {
            p.FillDripStart(Me,0,new LinkEvent(p.LinkEpoch,p.clock.TickCount64,LinkKind.Remote,Sender,Me));
            p.mainConfig.CumOn = false; p.CumJustHidden(); p.Drain(0);
            p.FillDripStop(Me,0);
            Check(p.linkEvents.Take(p.clock.TickCount64,false,out var e) && e.Kind==LinkKind.DripEnd,"lost explicit end"); p.Drain(0);
        });
        Run("pool residue", p => {
            p.Vertex(Origin); var old = new ExposureBurst(p.Start());
            foreach(var slot in p.shotPieces) { slot.Exposure = old; slot.From = Sender; slot.Stage = 2; slot.Since = 10; }
            p.MessPiece(Origin,Vector3.UnitZ,1,0,10);
            Check(p.shotPieces.Single(s => s.Stage == 1).Exposure == null, "stale pool tag");
            p.Frame(); Check(p.Stuck,"residue not exercised"); p.Drain(0);
        });
        Run("reused strand", p => {
            p.Vertex(Origin); p.Rope(new(p.Start())); p.cumStrands[0].On = false;
            p.cumStrands[0].P[0].TouchedFloor = true; p.Rope(null);
            Check(p.cumStrands[0].Exposure == null && !p.cumStrands[0].P[0].TouchedFloor, "strand reuse");
            p.Frame(); Check(p.Pinned,"strand reuse not exercised"); p.Drain(0);
        });
        Run("puddle duration, cap and movement", p => {
            p.mainConfig.CumOn = false; p.DripIntoPool(0,Origin,1); Check(p.dripPools.Count==0,"hidden puddle");
            p.mainConfig.CumOn = true; p.DripIntoPool(0,Origin,400);
            var pool = p.dripPools[0]; Check(pool.Wants == 2.4f, "volume changed initial width");
            pool.Width = pool.Wants; // start the simulated renderer at the initial width
            p.clock.TickCount64 += 60000; p.DripIntoPool(0,Origin,1);
            Check(pool.DripFor == 3,"gap counted as continuous drips");
            for(var i=2; i<=1201; i++) {
                p.clock.TickCount64 += 3000; p.DripIntoPool(0,Origin,1);
                if(i==600) Check(pool.Wants == CumPuddleMost/2,"half hour width");
            }
            Check(pool.Wants == CumPuddleMost && pool.Width == 2.4f,"one hour cap or direct width jump");
            p.DripIntoPool(0,Origin+Vector3.UnitX,1); Check(p.dripPools[0].DripFor==0,"moved puddle reused"); p.Drain(0);
        });
        Run("floor only", p => {
            p.tipAt = Vector3.Zero; var burst = new ExposureBurst(p.Start());
            p.Rope(burst); p.Drop(burst); for(int i=0;i<100;i++) p.Frame();
            Check(p.floorLandings.Any(e => e.Kind == "shot") && p.floorLandings.Any(e => e.Kind == "rope"), "floor paths"); p.Drain(0);
        });
        Run("lifted floor point", p => {
            p.Rope(new(p.Start())); var s = p.cumStrands[0]; s.Count = 2; s.Floor = 0;
            s.P[0].State = 3; s.P[0].At = Origin; s.P[0].TouchedFloor = true;
            s.P[1].State = 1; s.P[1].At = Origin + Vector3.UnitZ * (s.Spacing * 1.65f); s.P[1].Speed = default;
            p.Vertex(Origin); p.Frame(); Check(s.P[0].State == 2,"lifted point missed"); p.Drain(0);
        });
        Run("nonlocal skin", p => {
            p.remotes.Add(Other,new(Other)); p.Vertex(Origin,Other); p.Drop(new(p.Start())); p.Frame();
            Check(p.shotPieces.Any(x=>x.OnActor == Other),"missing third-party contact"); p.Drain(0);
        });
        Run("wrong generation", p => {
            p.Vertex(Origin); p.Drop(new(p.Start())); p.linkEvents.Reset(); p.OpenSession(); p.Frame();
            Check(p.Stuck,"stale drop not exercised"); p.Drain(0);
        });
        Run("GPose and test clone", p => {
            p.Client.IsGPosing = true; p.testClone = Sender; p.dpsNow.Add((Sender,Me,3,0));
            Check(!p.LinkAllowed(),"test scene accepted"); p.GposeActorClimax(Sender); p.GposeGroupClimax(Me); p.CloneSequence(Me);
            Check(p.otherClimaxAsked.Count>0 && p.otherClimaxAsked.All(a=>a.Exposure == null),"test acquired origin"); p.Drain(0);
        });
        Run("clean surfaces once", p => {
            p.CleanSelfCum(); p.CleanUpCum();
            Check(p.linkEvents.Take(p.clock.TickCount64,false,out var e) && e.Kind==LinkKind.Clean,"missing clean");
            p.Drain(0);
        });
        Run("GPose cleanup not exported", p => { p.gposeProfilesWas=true; p.CleanUpCum(); p.Drain(0); });
        Run("independent timer ends", p => {
            for(int i=0;i<2;i++) p.FillDripStart(Me,i,new LinkEvent(p.LinkEpoch,p.clock.TickCount64,LinkKind.Remote,Sender,Me,i));
            p.FillDripStop(Me,1); p.FillDripStop(Me,1);
            Check(p.fillDrips.ContainsKey((Me,0)) && p.linkEvents.Take(p.clock.TickCount64,false,out var e) &&
                  e.Kind==LinkKind.DripEnd && e.Which==1,"wrong timer end");
            p.Drain(0);
        });
        Run("expired or replaced timer", p => {
            for(int i=0;i<2;i++) p.FillDripStart(Me,i,new LinkEvent(p.LinkEpoch,p.clock.TickCount64,LinkKind.Remote,Sender,Me,i));
            p.FillDripStart(Me,1); p.FillDripStop(Me,1);
            p.clock.TickCount64+=60001; p.FillDripStop(Me,0); p.Drain(0);
        });
        Run("old fill after lifecycle reset", p => {
            p.FillDripStart(Me,0,new LinkEvent(p.LinkEpoch,p.clock.TickCount64,LinkKind.Remote,Sender,Me));
            p.linkEvents.Reset(); p.OpenSession(); p.FillDripStop(Me,0); p.Drain(0);
        });
        Console.WriteLine($"PASS {checks} synthetic skin, pool and cleanup scenarios");
    }
}
