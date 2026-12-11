using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>A pelt that the general store will buy.</summary>
public class WolfPelt : JitRealm.World.Std.ItemBase
{
    public override int Weight => 4;
    public override int Value => 8;

    protected override string GetDefaultName() => "wolf pelt";
    protected override string GetDefaultShortDescription() => "a wolf pelt";
    public override IReadOnlyList<string> Aliases => new[] { "pelt", "wolf pelt", "fur" };
    protected override string GetDefaultDescription() => "A thick grey pelt. Someone in the village would pay for it.";
}
