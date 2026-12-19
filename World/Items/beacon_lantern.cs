namespace JitRealm.World.Items;
using System.Collections.Generic;
using JitRealm.World.Std;
public sealed class BeaconLantern : ItemBase
{
protected override string GetDefaultName() => "beacon lantern";
protected override string GetDefaultShortDescription() => "a beacon lantern";
protected override string GetDefaultDescription() => "A brass lantern with a bright, steady flame that never seems to dim.";
public override IReadOnlyList<string> Aliases => new[] { "lantern", "beacon lantern", "lamp" };
protected override int GetDefaultWeight() => 2;
protected override int GetDefaultValue() => 25;
}
