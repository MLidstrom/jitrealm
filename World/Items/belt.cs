using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Belt : ClothingBase
{
    protected override string Garment => "belt";
    public override EquipmentSlot Slot => EquipmentSlot.Waist;
    protected override IReadOnlyList<string> Colours => new string[0];
    protected override int GetDefaultValue() => 3;
    protected override string GetDefaultDescription() => "A broad leather belt with a simple buckle.";
    protected override string Kind => "leather belt";
    public override IReadOnlyList<string> Aliases => new[] { "leather belt", "belt" };
}
