using System.Collections.Generic;
using System.Linq;
using JitRealm.Mud;
using JitRealm.World.Std;

/// <summary>A hat with a band. The first colour is the straw and the second the band.</summary>
public sealed class StrawHat : ClothingBase
{
    protected override string Garment => "straw_hat";
    public override EquipmentSlot Slot => EquipmentSlot.Head;
    protected override IReadOnlyList<string> Colours => new[] { "straw/red", "straw/blue", "straw/green" };
    protected override int GetDefaultValue() => 5;

    private string Band => Colour.Split('/').Last();

    protected override string GetDefaultName() => "straw hat";
    protected override string GetDefaultShortDescription() => $"{Grammar.Indefinite(Name)} with {Grammar.Indefinite(Band)} band";
    public override IReadOnlyList<string> Aliases => new[] { "straw hat", "hat", $"{Band} hat", $"{Band} straw hat" };
    protected override string GetDefaultDescription() =>
        $"A wide-brimmed hat of plaited straw with {Grammar.Indefinite(Band)} band. It keeps off the sun and most of the rain.";
}
