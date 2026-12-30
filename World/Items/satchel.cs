using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Satchel : ClothingBase
{
    protected override string Garment => "satchel";
    public override EquipmentSlot Slot => EquipmentSlot.Waist;
    protected override IReadOnlyList<string> Colours => new string[0];
    protected override int GetDefaultValue() => 7;
    protected override string GetDefaultDescription() => "A small leather bag on a long strap, worn across the body so that it rests on the hip.";
    protected override string Kind => "leather satchel";
    public override IReadOnlyList<string> Aliases => new[] { "leather satchel", "satchel", "bag" };
}
