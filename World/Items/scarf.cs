using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Scarf : ClothingBase
{
    protected override string Garment => "scarf";
    public override EquipmentSlot Slot => EquipmentSlot.Neck;
    protected override IReadOnlyList<string> Colours => new[] { "red", "yellow", "plum" };
    protected override int GetDefaultValue() => 3;
    protected override string GetDefaultDescription() => "A soft knitted scarf, long enough to go twice around the neck.";
}
