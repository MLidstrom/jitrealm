using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Shirt : ClothingBase
{
    protected override string Garment => "shirt";
    public override EquipmentSlot Slot => EquipmentSlot.Body;
    protected override IReadOnlyList<string> Colours => new[] { "blue", "linen", "red", "green" };
    protected override int GetDefaultValue() => 4;
    protected override string GetDefaultDescription() => "A plain, loose shirt with wide sleeves and a laced collar.";
}
