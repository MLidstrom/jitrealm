using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Eyeshade : ClothingBase
{
    protected override string Garment => "eyeshade";
    public override EquipmentSlot Slot => EquipmentSlot.Head;
    protected override IReadOnlyList<string> Colours => new[] { "green" };
    protected override int GetDefaultValue() => 3;
    protected override string GetDefaultDescription() => "A stiff peak on a band, of the kind that clerks wear to keep the lamplight out of their eyes.";
}
