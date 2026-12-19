using System.Collections.Generic;
using JitRealm.Mud;
/// <summary>
/// A small flask of dawn dew that restores health when drunk.
/// </summary>
public class DawnDewFlask : JitRealm.World.Std.ItemBase, IConsumable
{
public override int Weight => 1;
public override int Value => 30;
public ConsumptionType ConsumptionType => ConsumptionType.Drink;
protected override string GetDefaultShortDescription() => "a flask of dawn dew";
public override IReadOnlyList<string> Aliases => new[] { "flask", "dew", "dawn dew", "dawn dew flask", "potion" };
protected override string GetDefaultDescription() =>
"A rounded clay flask stoppered with moss. Cold, clear water beads on the clay, " +
"gathered at first light from the leaves of the hollow.";
public override void OnLoad(IMudContext ctx)
{
base.OnLoad(ctx);
ctx.State.Set("name", "dawn dew flask");
}
public void OnUse(string userId, IMudContext ctx)
{
var user = ctx.World.GetObject<ILiving>(userId);
if (user is null)
return;
ctx.HealTarget(userId, 30);
ctx.Act(userId, "$N $vdrink the dawn dew and $vfeel a cool calm settle over $p body.");
}
}
