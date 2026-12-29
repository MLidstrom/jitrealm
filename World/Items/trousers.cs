using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Trousers : ClothingBase
{
    protected override string Garment => "trousers";
    public override EquipmentSlot Slot => EquipmentSlot.Legs;
    protected override IReadOnlyList<string> Colours => new[] { "brown", "grey", "green" };
    protected override int GetDefaultValue() => 4;
    protected override string GetDefaultDescription() => "Sturdy trousers with room for a long day's work.";
    protected override bool IsPair => true;
}
