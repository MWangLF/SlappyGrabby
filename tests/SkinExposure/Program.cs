using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private static void Check(bool ok, string message) {
        if(!ok) throw new InvalidOperationException(message);
    }

    private int contacts;
    private void Drain(int count, string part = "al") {
        while(linkEvents.Take(clock.TickCount64, false, out var item)) {
            // Dispatch also de-duplicates. Count the queue independently so it cannot hide duplicate hits.
            contacts++;
            Check(item.Kind == LinkKind.Layer && item.Peer == peer && item.Display == Sender && item.On == Me &&
                  item.From == peer.Real && item.Part == part, "contact attribution or anchor");
            linkEvents.Dispatch(item, clock.TickCount64, sink, "Self", "Here", "Remote", "There");
            Check(sink.Reports.Count == contacts, "queued contact did not produce one report");
            using var doc = JsonDocument.Parse(sink.Reports[^1]);
            var report = doc.RootElement;
            Check(report.GetProperty("kind").GetString() == "layer" && report.GetProperty("part").GetString() == part &&
                  report.GetProperty("eventId").GetString() == item.Ticket?.Id, "wrong report kind, anchor or ticket");
        }
        Check(contacts == count && sink.Reports.Count == count,
              $"expected {count} contacts and reports, got {contacts} and {sink.Reports.Count}");
    }

    private void Aim(RemotePlayer remote, string json) {
        using var doc = JsonDocument.Parse(json);
        ReceiveCumAim(remote, doc.RootElement);
        CumAimFor(remote);
    }

    private void NoContactFrames(int frames) {
        // Poll while the queue is fresh, even in long-running negative cases.
        for(var i = 0; i < frames; i++) { Frame(); Drain(0); }
    }

    private void AimedInterception(bool droplets) {
        var remote = AddSender();
        using var styleData = JsonDocument.Parse(droplets
            ? """{"cs":[1,1,1,1,1,1,1,0],"csp":1}"""
            : """{"cs":[1,1,1,1,1,1,0,0],"csp":1}""");
        ReceiveCumStyle(remote, styleData.RootElement);
        style = remote.CumStyle ?? throw new InvalidOperationException("missing remote style");
        Check(style.Splats && style.Droplets == droplets, "remote splat style lost");
        Aim(remote, """{"cla":[1,0,1,0.45,101,0,1,0.45]}""");
        var clicked = Vertex(new(0, 1, 0.45f));
        // The selected arm moves from +Z to +X before launch. A different patch
        // crosses the arc first, well away from both the tip and the selected arm.
        roots[Me] = new(0.45f, 0, -0.45f);
        for(int y = -4; y <= 11; y++) for(int z = -3; z <= 3; z++) {
            var v = Vertex(new(-0.30f, 1 + y * 0.01f, 0.45f + z * 0.01f));
            v.RestNormal = -Vector3.UnitX;
            v.Kind = ZoneKind.Breasts;
        }
        var batch = new ExposureBurst(Start());
        // The last pulse has only a drop. Disable drops for the separate rope case.
        EmitPulse(Sender, droplets ? ClimaxPulses.Length - 1 : 0, false, clock.Elapsed.TotalSeconds, batch);
        Check(droplets ? shotsDue.Count > 0 && !cumStrands.Any(s => s.On)
                       : shotsDue.Count == 0 && cumStrands.Any(s => s.On), "pulse paths not isolated");
        var flew = false;
        for(int i = 0; i < 50; i++) {
            Frame();
            var hit = droplets ? Stuck : Pinned;
            Drain(hit ? 1 : 0, "ch");
            if(hit) break;
            flew |= droplets ? shotPieces.Any(s => s.Stage == 1 && s.At.X > 0.04f)
                            : cumStrands.Any(s => s.On && s.P.Any(v => v.State == 1 && v.At.X > 0.04f));
        }
        Check(flew && (droplets ? Stuck && !Pinned : Pinned && !Stuck), "missing directed flight or impact");
        var vertex = droplets ? shotPieces.First(s => s.Stage == 4).OnVertex
                              : cumStrands.First(s => s.On).P.First(v => v.State == 2).Vertex;
        Check(vertex != clicked.Index && skins[Me].Vertices[vertex].Kind == ZoneKind.Breasts, "reported selected point");
        for(int i = 0; i < 30; i++) { Frame(); Drain(1, "ch"); }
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
        Run("aimed splat follows moving target and reports intercepted skin", p => p.AimedInterception(true));
        Run("aimed strand follows moving target and reports intercepted skin", p => p.AimedInterception(false));
        Run("aimed at self but misses skin", p => {
            p.speedGroup.Clear();
            p.Aim(p.AddSender(), """{"cla":[1,0.45,1,0,101,0.45,1,0]}""");
            p.Vertex(Origin + Vector3.UnitZ * 0.10f);
            p.OtherClimaxStart(Sender, false, p.Start());
            p.NoContactFrames(120);
            Check(!p.foreignShooters.Contains(Sender) && !p.Stuck && !p.Pinned, "aim treated as contact or foreign");
            Check(p.floorLandings.Any(e => e.Kind == "shot" && e.At.X > 0.2f) &&
                  p.floorLandings.Any(e => e.Kind == "rope" && e.At.X > 0.2f), "miss did not travel sideways to floor");
        });
        Run("aimed floor landing", p => {
            p.Aim(p.AddSender(), """{"cla":[1,0.5,0,0,0,0,0,0]}""");
            p.Vertex(Origin + Vector3.UnitZ * 0.10f);
            p.OtherClimaxStart(Sender, false, p.Start());
            p.NoContactFrames(95);
            Check(p.floorLandings.Any(e => e.Kind == "shot" && Vector3.Distance(e.At, new(0.5f,0,0)) < 0.12f) &&
                  p.cumStrands.Any(s => s.On && s.P.Any(v => v.State == 3 && v.TouchedFloor && v.At.X > 0.2f)),
                  "no directed ground impact");
        });
        Run("floor aim intercepted by skin before landing", p => {
            p.Aim(p.AddSender(), """{"cla":[1,0.5,0,0,0,0,0,0]}""");
            // A small front-facing patch below and to the side of the default +Z path.
            for(int y = 79; y <= 94; y++) {
                var v = p.Vertex(new(0.08f, y * 0.01f, 0), bone: "j_ude_a_r");
                v.RestNormal = -Vector3.UnitX;
            }
            p.OtherClimaxStart(Sender, false, p.Start());
            for(int i = 0; i < 70; i++) { p.Frame(); p.Drain(p.Stuck || p.Pinned ? 1 : 0, "ar"); }
            Check(p.Stuck || p.Pinned, "floor selection suppressed real interception");
        });
        Run("invalid or distant aim cannot redirect flight", p => {
            var remote = p.AddSender();
            foreach(var json in new[] {
                """{"cla":[1,0.45,1,0,101,0.45,1]}""",
                """{"cla":[1,0.45,1,0,101,5,1,0]}""",
                """{"cla":[1,16,1,0,101,0.45,1,0]}"""
            }) {
                p.Aim(remote, json);
                Check(!p.cumAims.ContainsKey(Sender), "accepted invalid aim " + json);
            }
            p.Vertex(Origin + Vector3.UnitZ * 0.06f);
            p.OtherClimaxStart(Sender, false, p.Start());
            for(int i = 0; i < 48; i++) p.Frame();
            Check(p.Pinned || p.Stuck, "missing unsteered impact"); p.Drain(1);
        });
        Run("wrong serial or expired aim falls back to emitter", p => {
            var remote = p.AddSender();
            p.Aim(remote, """{"cla":[2,0.45,1,0,101,0.45,1,0]}""");
            Check(!p.cumAims.ContainsKey(Sender), "accepted other serial");
            p.Aim(remote, """{"cla":[1,0.45,1,0,101,0.45,1,0]}""");
            Check(p.cumAims[Sender].Actor == Me, "missing resolved aim");
            p.clock.TickCount64 += 6000;
            p.Vertex(Origin + Vector3.UnitZ * 0.06f);
            p.OtherClimaxStart(Sender, false, p.Start());
            for(int i = 0; i < 55; i++) { p.Frame(); p.Drain(p.Stuck || p.Pinned ? 1 : 0); }
            Check(p.Pinned || p.Stuck, "expired aim still deflected flight");
        });
        Run("splat drops and multiple strands share one ticket per start", p => {
            p.style = p.style with { Splats = true, Amount = 2 };
            p.Vertex(Origin);
            p.OtherClimaxStart(Sender, false, p.Start());
            for(int i = 0; i < 120; i++) { p.Frame(); p.Drain(p.Stuck || p.Pinned ? 1 : 0); }
            var batch = p.otherClimaxes.Single().Exposure;
            Check(batch != null && p.shotPieces.Count(s => s.Stage == 4 && s.Exposure == batch) >= 2 &&
                  p.cumStrands.Count(s => s.On && s.Exposure == batch && s.P.Any(v => v.State == 2)) >= 2,
                  "missing shared ticket across emitted drops and strands");
            p.OtherClimaxStart(Sender, false, p.Start(2));
            for(int i = 0; i < 48; i++) p.Frame();
            Check(p.otherClimaxes.Single().Exposure != batch, "reused previous burst");
            p.Drain(2);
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
        Run("dynamic filling drain emits drip-end and reset suppresses it", p => {
            p.mainConfig.DynamicFilling = true;
            p.dpsNow.Add((Sender, Me, 1, 0));
            p.StartOther(Sender, true, new LinkEvent(p.LinkEpoch, p.clock.TickCount64, LinkKind.Remote, Sender, Me, Which: 1));
            Check(p.dynamicFilled[1] == 1 && p.fillDrips.Count == 0, "dynamic fill did not take dynamic path");
            p.EndDynamicFill(Me, 1);
            Check(p.linkEvents.Take(p.clock.TickCount64, false, out var e) && e.Kind == LinkKind.DripEnd && e.Which == 1, "missing dynamic drip-end");
            p.Drain(0);
            p.dpsNow.Clear();
            p.dpsNow.Add((Sender, Me, 0, 0));
            p.StartOther(Sender, true, new LinkEvent(p.LinkEpoch, p.clock.TickCount64, LinkKind.Remote, Sender, Me, Which: 0));
            p.ForgetObservedFills(Me);
            p.EndDynamicFill(Me, 0);
            p.Drain(0);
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
            p.Rope(burst); p.Drop(burst); p.NoContactFrames(100);
            Check(p.floorLandings.Any(e => e.Kind == "shot") && p.floorLandings.Any(e => e.Kind == "rope"), "floor paths"); p.Drain(0);
        });
        Run("lifted floor point", p => {
            p.Rope(new(p.Start())); var s = p.cumStrands[0]; s.Count = 2; s.Floor = 0;
            s.P[0].State = 3; s.P[0].At = Origin; s.P[0].TouchedFloor = true;
            s.P[1].State = 1; s.P[1].At = Origin + Vector3.UnitZ * (s.Spacing * 1.65f); s.P[1].Speed = default;
            p.Vertex(Origin); p.Frame(); Check(s.P[0].State == 2,"lifted point missed"); p.Drain(0);
        });
        Run("nonlocal skin", p => {
            p.remotes.Add("Other",new(Other)); p.Vertex(Origin,Other); p.Drop(new(p.Start())); p.Frame();
            Check(p.shotPieces.Any(x=>x.OnActor == Other),"missing third-party contact"); p.Drain(0);
        });
        Run("wrong generation", p => {
            p.Vertex(Origin); p.Drop(new(p.Start())); p.linkEvents.Reset(); p.OpenSession(); p.Frame();
            Check(p.Stuck,"stale drop not exercised"); p.Drain(0);
        });
        Run("group adds distant pair once, drops out of range and on territory change", p => {
            var remote = p.AddSender();
            p.roots[Sender] = Vector3.UnitX * 6;
            p.UpdateCumGroup();
            Check(!p.ShotTargets().Contains((nint)Sender), "distant pair already included");
            p.cumGroup.Add("Remote"); p.UpdateCumGroup();
            Check(p.CumGroupHas(Sender) && p.ShotTargets().Count(a => a == Sender) == 1, "missing grouped pair");
            p.roots[Sender] = Vector3.UnitX * (CumGroupWithin + 1); p.UpdateCumGroup();
            Check(!p.CumGroupHas(Sender) && !p.ShotTargets().Contains((nint)Sender), "group ignored distance");
            p.roots[Sender] = Vector3.UnitX * 6; p.UpdateCumGroup();
            Check(p.CumGroupHas(remote.Owner), "pair did not come back into range");
            p.Client.TerritoryType++; p.UpdateCumGroup();
            Check(p.CumGroupCount == 0 && !p.ShotTargets().Contains((nint)Sender), "old group survived zone change");
            p.Drain(0);
        });
        Run("group alone permits visual hits without an exposure start", p => {
            var remote = p.AddSender(); p.speedGroup.Clear();
            using var doc = JsonDocument.Parse("""{"cg":["Self"]}""");
            ReceiveCumGroup(remote, doc.RootElement); p.UpdateCumGroup();
            Check(p.CumGroupHas(Sender) && p.ShotTargets().Count(a => a == Sender) == 1, "incoming legacy group or duplicate target");
            using var doc2 = JsonDocument.Parse("""{"cg":[0,0,0,0,0,0,0,0,1],"cgr":["Self"]}""");
            ReceiveCumGroup(remote, doc2.RootElement); p.UpdateCumGroup();
            Check(p.CumGroupHas(Sender) && p.ShotTargets().Count(a => a == Sender) == 1, "incoming cgr group with cage cg");
            p.Vertex(Origin); p.OtherClimaxStart(Sender, false); p.NoContactFrames(60);
            Check(!p.foreignShooters.Contains(Sender) && p.Stuck && p.Pinned && p.otherClimaxes.Single().Exposure == null,
                  "unattributed group contact not exercised");
        });
        Run("new unaimed serial clears prior aim", p => {
            var remote = p.AddSender();
            p.Aim(remote, """{"cla":[1,0.45,1,0,101,0.45,1,0]}""");
            Check(p.cumAims.ContainsKey(Sender), "missing first aim");
            remote.ClimaxStarts++;
            p.Aim(remote, "{}");
            Check(!p.cumAims.ContainsKey(Sender), "old aim survived");
        });
        foreach(var change in new[] { "role", "peer", "zone", "GPose", "clone", "ended" })
            Run("delayed start cancelled on " + change, p => {
                p.Client.IsGPosing = true;
                p.dpsNow.Add((Sender, Me, DpsTits, 0)); p.titsRuns[Me] = new(Sender, 1);
                p.GposeActorClimax(Sender);
                Check(p.titsComeDue.Count == 1, "no pending callback");
                switch(change) {
                    case "role": p.dpsNow[0] = (Sender, Me, 0, 0); break;
                    case "peer": p.dpsNow[0] = (Sender, Other, DpsTits, 0); break;
                    case "zone": p.Client.TerritoryType++; break;
                    case "GPose": p.Client.IsGPosing = false; break;
                    case "clone": p.testClone = Other; break;
                    case "ended": p.dpsNow.Clear(); break;
                }
                p.Frame(); p.Frame(1700);
                Check(p.titsComeDue.Count == 0 && p.otherClimaxes.Count == 0 && p.holeCameIn.Count == 0, "stale delayed callback");
                p.Drain(0);
            });
        Run("GPose part 5 defers once then hits externally without export", p => {
            p.Client.IsGPosing = true;
            Check(DpsTits == 5 && !DpsHand(DpsTits) && !p.LinkAllowed(), "GPose or part 5 classification");
            p.Vertex(Origin).Kind = ZoneKind.Breasts;
            p.dpsNow.Add((Sender, Me, DpsTits, 0)); p.titsRuns[Me] = new(Sender, 1);
            p.GposeActorClimax(Sender); p.GposeActorClimax(Me);
            Check(p.titsComeDue.Count == 1 && p.otherClimaxAsked.IsEmpty, "missing or repeated delay");
            p.NoContactFrames((int)(TitsBuildFor * 100) - 1);
            Check(p.otherClimaxes.Count == 0, "early delayed start");
            p.NoContactFrames(2);
            Check(p.titsComeDue.Count == 0 && p.otherClimaxes.Single() is { Actor: Sender, Inside: false, Exposure: null },
                  "part 5 did not start externally");
            p.NoContactFrames(60);
            Check(p.Pinned && p.Stuck && p.holeCameIn.Count == 0 && p.fillDrips.IsEmpty, "part 5 hit or fill state");
        });
        Run("GPose group separates external part 5 from internal contact", p => {
            p.Client.IsGPosing = true; p.Vertex(Origin);
            p.dpsNow.Add((Sender, Me, DpsTits, 0)); p.dpsNow.Add((Other, Me, 1, 0));
            p.GposeGroupClimax(Me);
            Check(p.otherClimaxAsked.Count == 2 && p.otherClimaxAsked.All(a => a.Exposure == null) &&
                  !p.otherClimaxAsked.Single(a => a.Actor == Sender).Inside && p.otherClimaxAsked.Single(a => a.Actor == Other).Inside,
                  "GPose group attribution or part selection");
            p.NoContactFrames(60);
            Check(p.Pinned && p.Stuck && p.shotPieces.Where(s => s.Stage != 0).All(s => s.From == Sender) &&
                  p.cumStrands.Where(s => s.On).All(s => s.From == Sender), "wrong group emitter");
        });
        Run("part 5 clone sequence has only local visual contacts", p => {
            p.testClone = Sender; p.Vertex(Origin); p.dpsNow.Add((Sender, Me, DpsTits, 0));
            p.CloneSequence(Me);
            Check(!p.LinkAllowed() && p.otherClimaxAsked.Single() is { Actor: Sender, Inside: false, Exposure: null },
                  "part 5 clone attribution");
            p.NoContactFrames(60); Check(p.Stuck && p.Pinned, "no external clone hits");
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
        Run("APE patchless body hit keeps part", p => {
            var v = p.Vertex(new(0, 1, 0.45f), Me, "j_sebo_a");
            v.Kind = ZoneKind.Body;
            v.PartBone = string.Empty;
            v.MainBone = -1;
            v.RestNormal = Vector3.UnitZ;
            p.skins[Me].Patches = null;
            var batch = new ExposureBurst(p.Start());
            p.NoteSkinContact(batch, Sender, Me, v.Index, Vector3.UnitZ);
            p.Drain(1, "st");
        });
        Run("APE cloth flipped normal uses hit normal", p => {
            var v = p.Vertex(new(0, 1.2f, 0.45f), Me, "j_sebo_c");
            v.Kind = ZoneKind.Body;
            v.PartBone = string.Empty;
            v.MainBone = -1;
            v.RestNormal = -Vector3.UnitZ;
            v.Area = TouchArea.Back;
            p.skins[Me].Patches = null;
            var batch = new ExposureBurst(p.Start());
            p.NoteSkinContact(batch, Sender, Me, v.Index, Vector3.UnitZ);
            p.Drain(1, "ch");
        });
        Console.WriteLine($"PASS {checks} synthetic skin, pool and cleanup scenarios");
    }
}
