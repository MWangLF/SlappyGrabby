using System;
using SlappyProps;

namespace GrabbySlappy;

/// <summary>What the props ask of a bicycle, a skateboard, a scooter.</summary>
internal sealed class RideProps(GameParts its, GameHub Games) : TableGame {
    private Rides Rides => Games.Around.Rides;

    internal override bool Has(string kind) => kind == "ride";
    internal override float Ahead => 1.3f;
    internal override string PutUpSays(string type) => "点击骑乘，按住 Shift 拖动可移动位置。";
    internal override (string[] Poses, string[] Tips, string[] Dyes, (string Name, string Dyes)[] Sets)? Words(string type) => PartyDyes.Words(type) is { } w ? ([], [], w.Parts, w.Sets) : null;
    internal override bool Stirs(RpItem item) => Rides.RiddenBy(item) != 0;
    internal override bool MineIs(RpItem item) => Rides.Mine.Length > 0 && Rides.Mine == Game.PoolKey(item);
    internal override bool Played(RpItem item) => Rides.RiddenBy(item) != 0;
    internal override Part[]? Parts(RpItem item) => Rides.Bodies.Parts(item);
    internal override (string Name, Action Does)? First(RpItem item, int free) => Rides.Mine == Game.PoolKey(item) ? ("下来", Rides.GetOff) : Rides.RiddenBy(item) != 0 ? null : ("骑上去", () => Rides.Click(item));
    internal override void Menu(RpItem item, nint me) { if(Rides.Mine == Game.PoolKey(item)) { if(Dalamud.Bindings.ImGui.ImGui.Selectable("下来")) Rides.GetOff(); } else if(Rides.RiddenBy(item) == 0 && Dalamud.Bindings.ImGui.ImGui.Selectable("骑上去")) Rides.Click(item); }
}
