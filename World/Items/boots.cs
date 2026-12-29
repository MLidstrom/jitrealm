using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Boots : ClothingBase
{
    protected override string Garment => "boots";
    public override EquipmentSlot Slot => EquipmentSlot.Feet;
    protected override IReadOnlyList<string> Colours => new[] { "leather", "grey" };
    protected override int GetDefaultValue() => 8;
    protected override string GetDefaultDescription() => "Good boots with thick soles, made to last for years.";
    protected override bool IsPair => true;
}
