using JitRealm.Mud.AI;

namespace JitRealm.Mud;

/// <summary>What a living does with an item, where the driver says it for them.</summary>
public enum ItemAction
{
    Get,
    Drop,
    Equip,
    Unequip
}

/// <summary>
/// An item with its own words for what is done with it. The answer is a <see cref="MessageTemplate"/>
/// ("$N $vdraw the sword."), or null for the ordinary line. Using, eating and drinking are not here:
/// the item calls <see cref="IMudContext.Act"/> itself, as only it knows whether anything happened.
/// </summary>
public interface IActionText
{
    string? ActionText(ItemAction action);
}

/// <summary>Publishes the line for something a living does with an item.</summary>
internal static class ItemActions
{
    /// <summary>Ask before the item is moved: a pile that merges with another is gone afterwards.</summary>
    public static string TemplateFor(object? item, ItemAction action) =>
        (item as IActionText)?.ActionText(action) ?? action switch
        {
            ItemAction.Get => "$N $vpick up $o.",
            ItemAction.Drop => "$N $vdrop $o.",
            ItemAction.Equip => "$N $vequip $o.",
            _ => "$N $vremove $o."
        };

    public static void Announce(
        WorldState state, string actorId, string roomId, string template, string thing, RoomEvent? heard = null) =>
        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Item,
            RoomId = roomId,
            Template = template,
            ActorId = actorId,
            Object = thing,
            Heard = heard
        });

    public static void Announce(WorldState state, string actorId, IItem item, ItemAction action)
    {
        if (state.Containers.GetContainer(actorId) is { } roomId)
            Announce(state, actorId, roomId, TemplateFor(item, action), item.ShortDescription);
    }
}
