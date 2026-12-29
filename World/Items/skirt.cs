using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Skirt : ClothingBase
{
    protected override string Garment => "skirt";
    public override EquipmentSlot Slot => EquipmentSlot.Legs;
    protected override IReadOnlyList<string> Colours => new[] { "plum", "green", "blue" };
    protected override int GetDefaultValue() => 4;
    protected override string GetDefaultDescription() => "A long skirt of sturdy wool that reaches the ankles.";
}
