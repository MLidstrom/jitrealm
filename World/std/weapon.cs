namespace JitRealm.World.Std;

using JitRealm.Mud;

/// <summary>
/// Base class for all weapons.
/// Extend this class to create swords, axes, daggers, etc.
/// </summary>
public class WeaponBase : ItemBase, IRemembersKills, IAdventureOnly
{
    /// <summary>
    /// Weapons don't stack - each is unique (can have different stats/enchantments).
    /// </summary>
    public override string StackKey => Id; // Unique per instance

    public virtual EquipmentSlot Slot => EquipmentSlot.MainHand;
    public virtual int MinDamage => Ctx?.State.Get<int>("min_damage") ?? 1;
    public virtual int MaxDamage => Ctx?.State.Get<int>("max_damage") ?? 4;
    public virtual string WeaponType => Ctx?.State.Get<string>("weapon_type") ?? "melee";

    /// <summary>The name the weapon has earned, or null.</summary>
    public string? Title => Ctx?.State.Get<string>("title");

    public int Bonus => (Title is null ? 0 : 2) + ((Ctx?.State.Get<int>("kills") ?? 0) >= 10 ? 1 : 0);

    /// <summary>Three of one kind give the weapon a name; ten kills of any kind sharpen it.</summary>
    public string? RecordKill(string kind)
    {
        if (Ctx is null)
            return null;

        var kills = Ctx.State.Get<int>("kills") + 1;
        var ofKind = Ctx.State.Get<int>($"kills_{kind}") + 1;
        Ctx.State.Set("kills", kills);
        Ctx.State.Set($"kills_{kind}", ofKind);

        if (Title is null && ofKind >= 3)
        {
            var last = kind[(kind.LastIndexOf(' ') + 1)..];
            var title = char.ToUpperInvariant(last[0]) + last[1..] + "bane";
            Ctx.State.Set("title", title);
            return $"Your weapon shudders in your hand. It has earned a name: {title}!";
        }

        return kills == 10 ? "The notches on your weapon have made it a veteran. It bites deeper." : null;
    }

    protected override string FormatShortDescription() =>
        Title is { } title ? $"{base.FormatShortDescription()} called {title}" : base.FormatShortDescription();

    public override string Description
    {
        get
        {
            var kills = Ctx?.State.Get<int>("kills") ?? 0;
            if (kills == 0)
                return base.Description;

            var tally = Ctx!.State.Keys
                .Where(key => key.StartsWith("kills_"))
                .OrderBy(key => key)
                .Select(key => $"{Ctx.State.Get<int>(key)} {key["kills_".Length..]}");
            var name = Title is { } title ? $" The name {title} is scratched into it." : "";
            return $"{base.Description} Notches on the grip: {kills} ({string.Join(", ", tally)}).{name}";
        }
    }

    public override string? ActionText(ItemAction action) =>
        action == ItemAction.Equip ? "$N $vwield $o." : null;

    public virtual void OnEquip(string whoId, IMudContext ctx)
    {
        // The driver says that it is wielded (ActionText)
    }

    public virtual void OnUnequip(string whoId, IMudContext ctx)
    {
        // Default: no special behavior
    }

    /// <summary>
    /// Set the weapon's minimum damage.
    /// </summary>
    public void SetMinDamage(int damage, IMudContext ctx)
    {
        ctx.State.Set("min_damage", damage);
    }

    /// <summary>
    /// Set the weapon's maximum damage.
    /// </summary>
    public void SetMaxDamage(int damage, IMudContext ctx)
    {
        ctx.State.Set("max_damage", damage);
    }

    /// <summary>
    /// Set the weapon type (e.g., "sword", "axe", "dagger").
    /// </summary>
    public void SetWeaponType(string weaponType, IMudContext ctx)
    {
        ctx.State.Set("weapon_type", weaponType);
    }
}

/// <summary>
/// Base class for two-handed weapons. They are wielded in the main hand and keep the off hand
/// free: equipping one takes off an off-hand item, and an off-hand item cannot be equipped
/// while one is wielded (see EquipmentRules).
/// </summary>
public class TwoHandedWeaponBase : WeaponBase, ITwoHanded
{
}
