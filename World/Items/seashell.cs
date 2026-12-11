namespace JitRealm.World.Items;
using System.Collections.Generic;
using JitRealm.World.Std;
public sealed class Seashell : ItemBase
{
protected override string GetDefaultName() => "seashell";
protected override string GetDefaultShortDescription() => "a spiral seashell";
protected override string GetDefaultDescription() => "A pale spiral seashell, worn smooth by the tide. Held to the ear, it hums faintly of the sea.";
public override IReadOnlyList<string> Aliases => new[] { "shell", "seashell", "spiral seashell" };
protected override int GetDefaultWeight() => 1;
protected override int GetDefaultValue() => 2;
}
