using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Inventory;

/// <summary>
/// Drop an item from inventory into the current room.
/// Supports partial stack operations: "drop 5 gold coins" drops only 5 from a larger stack.
/// </summary>
public class DropCommand : CommandBase
{
    public override string Name => "drop";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "drop [quantity] <item>";
    public override string Description => "Drop an item (or a quantity from a stack)";
    public override string Category => "Inventory";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        // Parse optional quantity prefix (e.g., "drop 5 gold coins")
        var (requestedQuantity, itemName) = StackHelper.ParseQuantityAndName(args);

        // Find item in inventory
        var ctx = context.CreateContext(context.PlayerId);
        var itemId = ctx.FindItem(itemName, context.PlayerId);
        if (itemId is null)
        {
            context.Output($"You're not carrying '{itemName}'.");
            return;
        }

        var item = context.State.Objects!.Get<IItem>(itemId);
        if (item is null)
        {
            context.Output("That's not an item.");
            return;
        }

        var playerName = context.Session.PlayerName ?? "Someone";
        var itemDisplayName = item.ShortDescription;

        // Handle stackable items - merge with existing piles in room
        if (item is IStackable stackable && StackHelper.CanStack(stackable))
        {
            var currentAmount = stackable.Amount;

            // Determine how many to drop
            var amountToDrop = requestedQuantity.HasValue
                ? Math.Min(requestedQuantity.Value, currentAmount)
                : currentAmount;

            if (amountToDrop <= 0)
            {
                context.Output("You can't drop zero items.");
                return;
            }

            // Format display name before the transfer changes the stack
            itemDisplayName = item is ICoin coin
                ? CoinHelper.FormatCoins(amountToDrop, coin.Material)
                : amountToDrop == 1 ? Grammar.Indefinite(item.Name) : $"{amountToDrop} {Grammar.Pluralize(item.Name)}";

            await StackHelper.TransferStackAsync(context.State, context.PlayerId, roomId, stackable, itemId, amountToDrop);
        }
        else
        {
            // Non-stackable items ignore quantity
            ctx.Move(itemId, roomId);
        }

        context.Output($"You drop {itemDisplayName}.");

        // Trigger room event for NPC reactions
        await context.TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.ItemDropped,
            ActorId = context.PlayerId,
            ActorName = playerName,
            Target = itemDisplayName
        }, roomId);
    }
}
