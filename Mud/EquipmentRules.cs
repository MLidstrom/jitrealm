namespace JitRealm.Mud;

/// <summary>
/// Rules for what may be equipped together. A two-handed weapon (<see cref="ITwoHanded"/>) fills
/// the main hand and keeps the off hand free.
/// </summary>
public static class EquipmentRules
{
    /// <summary>
    /// Checks whether <paramref name="item"/> can be equipped by <paramref name="livingId"/> now.
    /// Returns an error text if not. When it can, <paramref name="displacedOffHandId"/> is the off-hand
    /// item that has to be taken off first (a two-handed weapon needs both hands), or null.
    /// </summary>
    public static string? Check(WorldState state, string livingId, IEquippable item, out string? displacedOffHandId)
    {
        displacedOffHandId = null;

        if (item.Slot == EquipmentSlot.OffHand)
        {
            var mainId = state.Equipment.GetEquipped(livingId, EquipmentSlot.MainHand);
            if (mainId is not null && state.Objects?.Get<IEquippable>(mainId) is ITwoHanded twoHanded)
                return $"You are holding {twoHanded.ShortDescription} in both hands.";
        }
        else if (item is ITwoHanded && item.Slot == EquipmentSlot.MainHand)
        {
            displacedOffHandId = state.Equipment.GetEquipped(livingId, EquipmentSlot.OffHand);
        }

        return null;
    }
}
