using System.Numerics;
using System.Text.Json;

namespace GrabbySlappy;

public sealed partial class Plugin {
    private enum ZoneKind { Skin, Butt, Breasts, Belly }
    private enum TouchArea { None, Back }
    private sealed record Vertex(ZoneKind Kind, TouchArea Area = TouchArea.None, int MainBone = -1, string PartBone = "", int[]? Bones = null, float[]? Weights = null) {
        internal Vector3 RestNormal => Vector3.UnitZ;
    }
    private sealed record Patch(int Bone);
    private sealed class SkinCloud {
        internal List<Vertex> Vertices = [new(ZoneKind.Skin), new(ZoneKind.Butt), new(ZoneKind.Skin,TouchArea.Back), new(ZoneKind.Skin, MainBone: 0)];
        internal Patch[] Patches = [new(0)];
        internal List<string> BoneNames = ["j_asi_e_l"];
    }
    private readonly Dictionary<nint, SkinCloud> skins = new() { [1] = new() };

    private void CheckSource() {
        using var doc = JsonDocument.Parse(corruption!.Json.Single());
        var row = doc.RootElement;
        if(row.GetProperty("sourceWorld").GetString() != "B" || row.GetProperty("sourceName").GetString() != "Other")
            throw new Exception("incorrect peer");
    }

    private static void ExposureTests() {
        Scenario("both enabled", p => { p.Exposures(); p.Packet(1); p.Tick(); p.CheckSource(); }, "creampie/pussy/True");
        Scenario("exposure only", p => { p.Exposures(false); p.Packet(1); }, "creampie/pussy/False");
        Scenario("Cummy present", p => { p.corruption!.Absent = false; p.Exposures(); p.Packet(1); }, "creampie/pussy/False");
        Scenario("v2 fallback", p => { p.Exposures(support: ExposureSupport.Missing); p.Packet(3); }, "Other@B");
        Scenario("v2 without consent", p => { p.Exposures(false, ExposureSupport.Missing); p.Packet(3); });
        Scenario("uncertain provider", p => { p.Exposures(support: ExposureSupport.Unknown); p.Packet(3); });
        Scenario("v1 disappeared", p => { p.Exposures(); p.Packet(3); p.corruption!.Support = ExposureSupport.Missing; });
        Scenario("stale link before role changed", p => { p.Exposures(); p.Packet(1); p.ValidatePendingClimaxes(); p.dpsNow = [(2,1,1,new())]; });
        Scenario("duplicate packet", p => { p.Exposures(); p.Packet(9); p.Packet(9); p.Tick(); p.Packet(9); }, "creampie/pussy/True");
        Scenario("ambiguous target", p => { p.Exposures(); p.dpsNow = [(2,1,0,new()),(2,3,0,new())]; p.Packet(1); });
        Scenario("ass only", p => { p.Exposures(); p.dpsNow = [(2,1,1,new())]; p.other.Dps.Links = [("mine",1,false)]; p.Packet(1); }, "creampie/ass/False");
        Scenario("mouth excluded", p => { p.Exposures(); p.dpsNow = [(2,1,2,new())]; p.other.Dps.Links = [("mine",2,false)]; p.Packet(1); });
        Scenario("replayed inside", p => { p.Exposures(); p.autoReplaying = true; p.Packet(1); p.autoReplaying = false; p.Packet(1); });
        Scenario("direct replayed inside", p => { p.Exposures(); p.directReplaying = true; p.Packet(1); p.directReplaying = false; p.Packet(1); });
        Scenario("inside through display copy", p => { p.Exposures(); p.other.Owner = p.copy = 3; p.dpsNow = [(3,1,0,new())]; p.Packet(1); p.Tick(); p.CheckSource(); }, "creampie/pussy/True");
        Scenario("old two-field direct link", p => p.Packet(1, raw: """{"dp":["mine",0]}"""), "Other@B");
        Scenario("acknowledged local request", p => {
            p.other.Dps.Links.Clear(); p.myDps.Add(new(2,"Other11",0,true)); p.other.Dps.Accepts.Add("mine"); p.Packet(1);
        }, "Other@B");
        foreach(var json in new[] { "{}", """{"cg":["mine"]}""", """{"cgr":["mine"]}""", """{"cla":[1,0,0,0,101,0,0,0]}""",
            """{"dp":["mine",0,2]}""", """{"dp":["mine",1,0]}""", """{"dp":["mine",0,1]}""",
            """{"dp":["mine",0],"dpn":["mine"]}""", """{"dpm":[["mine",0],["unknown",1]]}""",
            """{"dp":["mine",0],"dpm":[["mine",1]]}""" })
            Scenario("later state cannot supply missing consent or rebind " + json, p => { p.Exposures(); p.Packet(1, raw: json); p.Packet(1); });
        Scenario("group cannot grant touch", p => { p.Exposures(); p.Packet(1, false, """{"cg":["mine"]}"""); p.Tick(); });
        Scenario("cgr group cannot grant touch", p => { p.Exposures(); p.Packet(1, false, """{"cgr":["mine"]}"""); p.Tick(); });
        Scenario("chest never inside", p => { p.Exposures(); p.dpsNow = [(2,1,5,new())]; p.other.Dps.Links = [("mine",5,false)]; p.Packet(1); });
        Scenario("chest missed", p => { p.Shoot(5); });
        Scenario("chest contact uses actual site", p => p.NoteSkinContact(p.Shoot(5),2,1,2), "layer/bk/False");
        Scenario("chest reverse contact", p => p.NoteSkinContact(p.Shoot(5,true),2,1,1), "layer/bt/False");
        Scenario("chest touch withdrawn", p => { var burst = p.Shoot(5); p.touch = false; p.NoteSkinContact(burst,2,1,2); });
        Scenario("chest consent withdrawn", p => { var burst = p.Shoot(5); p.consent = false; p.NoteSkinContact(burst,2,1,2); });
        Scenario("actual contact only", p => { p.Shoot(); });
        Scenario("one burst, two pathways", p => { var b = p.Shoot(); for(var i = 0; i < 40; i++) p.NoteSkinContact(b,2,1,i % 2 + 1); }, "layer/bt/False");
        Scenario("unknown part", p => p.NoteSkinContact(p.Shoot(),2,1,0), "layer//False");
        Scenario("exact anchor", p => p.NoteSkinContact(p.Shoot(),2,1,3), "layer/fl/False");
        Scenario("receiver shot hitting local", p => p.NoteSkinContact(p.Shoot(0,true),2,1,2), "layer/bk/False");
        Scenario("outside contradicts inside scene", p => p.NoteSkinContact(p.Shoot(0),2,1,2));
        Scenario("layer through display copy", p => { p.other.Owner = p.copy = 3; p.NoteSkinContact(p.Shoot(),3,1,1); p.Tick(); p.CheckSource(); }, "layer/bt/False");
        Scenario("wrong skin", p => p.NoteSkinContact(p.Shoot(),2,3,1));
        Scenario("wrong shooter", p => p.NoteSkinContact(p.Shoot(),3,1,1));
        Scenario("no origin", p => { p.Exposures(); p.NoteSkinContact(null,2,1,1); });
        Scenario("touch revoked", p => { var b = p.Shoot(); p.touch = false; p.NoteSkinContact(b,2,1,1); });
        Scenario("DPS revoked", p => { var b = p.Shoot(); p.consent = false; p.NoteSkinContact(b,2,1,1); });
        Scenario("role ended", p => { var b = p.Shoot(); p.dpsNow = []; p.NoteSkinContact(b,2,1,1); });
        Scenario("stale after reset", p => { var b = p.Shoot(); p.ResetCorruption(); p.Tick(); p.NoteSkinContact(b,2,1,1); });
        Scenario("test sequence", p => { p.Exposures(); p.SequenceOn = true; p.Packet(1); });
        Scenario("prop", p => { p.Exposures(); p.dpsPropOn = true; p.Packet(1); });
        Scenario("clean", p => { p.Exposures(false); p.ObserveExposureState(LinkKind.Clean); }, "clean//False");
        Scenario("one drip end", p => { p.Exposures(false); p.ObserveExposureState(LinkKind.DripEnd, 1); }, "drip-end/ass/False");
        Scenario("clean in GPose", p => { p.Exposures(false); Client.IsGPosing = true; p.ObserveExposureState(LinkKind.Clean); Client.IsGPosing = false; });
        Scenario("territory discards queued hit", p => { p.NoteSkinContact(p.Shoot(),2,1,1); p.TerritoryChanged(11); }, "reset//False");
        Scenario("reload drops outstanding reset", p => { p.Exposures(); p.TerritoryChanged(11); p.InvalidateCorruptionSession(); });
        Scenario("disabled before dispatch", p => { p.Exposures(); p.Packet(1); p.ValidatePendingClimaxes(); p.mainConfig.CorruptionExposure = false; });
        foreach(var reply in new[] { "duplicate", "not-allowed", "ignored", "unavailable", "throw" }) {
            Scenario("no fallback " + reply, p => { p.Exposures(); p.corruption!.Reply = reply; p.Packet(1); p.Tick(); p.Packet(1); }, "creampie/pussy/True");
        }
    }
}
