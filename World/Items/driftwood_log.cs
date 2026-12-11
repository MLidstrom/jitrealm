namespace JitRealm.World.Items;
using System.Collections.Generic;
using JitRealm.World.Std;
public sealed class DriftwoodLog : ItemBase
{
protected override string GetDefaultName() => "driftwood log";
protected override string GetDefaultShortDescription() => "a driftwood log";
protected override string GetDefaultDescription() => "A pale log of driftwood, smoothed by salt and surf and bleached white by the sun.";
public override IReadOnlyList<string> Aliases => new[] { "log", "driftwood", "driftwood log" };
protected override int GetDefaultWeight() => 5;
protected override int GetDefaultValue() => 2;
}
