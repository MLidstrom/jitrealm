using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.World.Std;

public sealed class KeyBelt : ClothingBase
{
    protected override string Garment => "key_belt";
    public override EquipmentSlot Slot => EquipmentSlot.Waist;
    protected override IReadOnlyList<string> Colours => new string[0];
    protected override int GetDefaultValue() => 5;
    protected override string GetDefaultDescription() => "A leather belt with a tarnished iron ring of keys hanging from it. None of them says what it is for.";
    protected override string Kind => "leather belt with a ring of keys";
    public override IReadOnlyList<string> Aliases => new[] { "belt with keys", "belt", "keys", "ring of keys" };
}
