using System.Collections.Generic;
using JitRealm.Mud;
public class TravellersTonic : JitRealm.World.Std.ItemBase, IConsumable
{
public override int Weight => 1;
public override int Value => 30;
public ConsumptionType ConsumptionType => ConsumptionType.Drink;
protected override string GetDefaultShortDescription() => "a traveller's tonic";
public override IReadOnlyList<string> Aliases => new[] { "tonic", "travellers tonic", "traveller's tonic", "bottle" };
protected override string GetDefaultDescription() =>
"A stout green bottle of herbal tonic, corked and sealed with wax. " +
"It smells of mint and honey, and would restore a traveller's strength.";
public override void OnLoad(IMudContext ctx)
{
base.OnLoad(ctx);
ctx.State.Set("name", "traveller's tonic");
}
public void OnUse(string userId, IMudContext ctx)
{
var user = ctx.World.GetObject<ILiving>(userId);
if (user is null)
return;
ctx.HealTarget(userId, 20);
ctx.Act(userId, "$N $vdrink the traveller's tonic and $vfeel renewed.");
}
}
