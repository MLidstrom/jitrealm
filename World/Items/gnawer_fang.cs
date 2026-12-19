namespace JitRealm.World.Items;
using System.Collections.Generic;
using JitRealm.World.Std;
public sealed class GnawerFang : ItemBase
{
protected override string GetDefaultName() => "gnawer fang";
protected override string GetDefaultShortDescription() => "a gnawer fang";
protected override string GetDefaultDescription() => "A blunt yellow fang, still warm, torn from the hollow gnawer. It is oddly heavy for its size and hums faintly when held.";
public override IReadOnlyList<string> Aliases => new[] { "fang", "gnawer fang", "tooth" };
protected override int GetDefaultWeight() => 1;
protected override int GetDefaultValue() => 12;
}
