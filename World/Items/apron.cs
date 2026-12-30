using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class Apron : ClothingBase
{
    protected override string Garment => "apron";
    public override EquipmentSlot Slot => EquipmentSlot.Front;
    protected override IReadOnlyList<string> Colours => new[] { "leather", "linen", "blue" };
    protected override int GetDefaultValue() => 4;
    protected override string GetDefaultDescription() => "A sturdy apron with a bib and a pocket. It ties behind the back.";
}
