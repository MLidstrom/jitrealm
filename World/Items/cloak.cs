using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Cloak : ClothingBase
{
    protected override string Garment => "cloak";
    public override EquipmentSlot Slot => EquipmentSlot.Back;
    protected override IReadOnlyList<string> Colours => new[] { "green", "grey", "brown", "plum" };
    protected override int GetDefaultValue() => 8;
    protected override string GetDefaultDescription() => "A long cloak of thick wool with a hood, fastened at the neck with a round clasp.";
}
