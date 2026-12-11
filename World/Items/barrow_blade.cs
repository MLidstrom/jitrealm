using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>The Barrow King's sword.</summary>
public class BarrowBlade : JitRealm.World.Std.WeaponBase
{
    public override int Weight => 6;
    public override int Value => 120;
    public override int MinDamage => 6;
    public override int MaxDamage => 11;
    public override string WeaponType => "sword";

    protected override string GetDefaultName() => "barrow blade";
    protected override string GetDefaultShortDescription() => "a barrow blade";
    public override IReadOnlyList<string> Aliases => new[] { "blade", "barrow blade", "sword" };
    protected override string GetDefaultDescription() =>
        "A broad bronze-hilted sword, cold to the touch. Frost forms on it in warm rooms.";
}
