using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// A basic sword weapon that can be equipped in the main hand.
/// This serves as an example of how to create weapons.
/// </summary>
public class RustySword : JitRealm.World.Std.WeaponBase
{
    public override int Weight => 5;
    public override int Value => 10;
    public override int MinDamage => 2;
    public override int MaxDamage => 6;
    public override string WeaponType => "sword";

    protected override string GetDefaultShortDescription() => "a rusty sword";
    public override IReadOnlyList<string> Aliases => new[] { "sword", "rusty sword", "blade", "weapon" };
    protected override string GetDefaultDescription() =>
        "An old sword, covered in rust and nicks. Despite its poor condition, " +
        "it could still be useful in a fight. The hilt is wrapped in faded leather.";

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);
        ctx.State.Set("name", "rusty sword");
    }

    public override string? ActionText(ItemAction action) => action switch
    {
        ItemAction.Get => "$N $vpick up the rusty sword, and it clanks.",
        ItemAction.Drop => "$N $vdrop the rusty sword, and it clatters to the ground.",
        ItemAction.Equip => "$N $vgrip the rusty sword despite its worn condition.",
        ItemAction.Unequip => "$N $vsheathe the rusty sword.",
        _ => base.ActionText(action)
    };
}
