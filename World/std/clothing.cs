namespace JitRealm.World.Std;

using System;
using System.Collections.Generic;
using System.Linq;
using JitRealm.Mud;

/// <summary>
/// Base class for ordinary clothes: no protection, but they are seen on the figure in the graphical client.
/// The garment and its colours are named as in World/data/looks.json.
/// </summary>
public class ClothingBase : ItemBase, IWornLook
{
    /// <summary>The garment, as it is called in looks.json: "shirt", "straw_hat".</summary>
    protected virtual string Garment => "shirt";

    /// <summary>
    /// The colours it is made in; new ones take them in turn. A garment of two colours has both, with
    /// a slash between: "straw/red". Empty for a garment that is not dyed.
    /// </summary>
    protected virtual IReadOnlyList<string> Colours => new[] { "linen" };

    /// <summary>Whether it is called a pair ("a pair of boots").</summary>
    protected virtual bool IsPair => false;

    /// <summary>The kind in text, without a colour: "straw hat".</summary>
    protected virtual string Kind => Garment.Replace('_', ' ');

    public virtual EquipmentSlot Slot => EquipmentSlot.Body;

    /// <summary>The colour of this one ("blue", "straw/red"), or empty.</summary>
    protected string Colour => Ctx?.State.Get<string>("colour") ?? Colours.FirstOrDefault() ?? "";

    public string WornLook => Colour == "" ? Garment : $"{Garment}/{Colour}";

    // Two of a kind may differ in colour, and one of them may be worn
    public override string StackKey => Id;

    public override string IconKey => Garment;

    protected override string GetDefaultName() => Colour == "" ? Kind : $"{Colour.Split('/')[0]} {Kind}";
    protected override string GetDefaultShortDescription() => Grammar.Indefinite(IsPair ? $"pair of {Name}" : Name);

    public override IReadOnlyList<string> Aliases => Ctx?.State.Get<string[]>("aliases") ?? new[] { Name, Kind };

    protected override int GetDefaultValue() => 4;

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);

        // Which of the colours this one has belongs to it alone, so it is kept in the state and not in the code
        if (Colours.Count > 0 && !ctx.State.Has("colour"))
        {
            int.TryParse(Id[(Id.IndexOf('#') + 1)..], out var number);
            ctx.State.Set("colour", Colours[number % Colours.Count]);
        }
    }

    public override string? ActionText(ItemAction action) => action switch
    {
        ItemAction.Equip => "$N $vput on $o.",
        ItemAction.Unequip => "$N $vtake off $o.",
        _ => null
    };

    public virtual void OnEquip(string whoId, IMudContext ctx)
    {
        // The driver says that it is put on (ActionText)
    }

    public virtual void OnUnequip(string whoId, IMudContext ctx)
    {
        // Default: no special behavior
    }
}
