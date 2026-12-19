namespace JitRealm.World.Items;
using JitRealm.World.Std;
public sealed class HollowSickle : WeaponBase
{
protected override string GetDefaultName() => "hollow sickle";
protected override string GetDefaultShortDescription() => "a hollow sickle";
protected override string GetDefaultDescription() => "A crescent blade cut from a single pale rib, notched along its inner edge like a row of teeth.";
protected override int GetDefaultWeight() => 3;
protected override int GetDefaultValue() => 40;
public override int MinDamage => 4;
public override int MaxDamage => 8;
}
