using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Inventory;

/// <summary>
/// Give an item from inventory to another player or NPC.
/// </summary>
public class GiveCommand : CommandBase
{
    public override string Name => "give";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "give [quantity] <item> to <target>";
    public override string Description => "Give an item (or a quantity from a stack) to someone";
    public override string Category => "Inventory";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 3)) return; // At minimum: "item to target"

        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        // Parse "give <item> to <target>"
        var toIndex = Array.FindIndex(args, a => a.Equals("to", StringComparison.OrdinalIgnoreCase));
        if (toIndex < 1 || toIndex >= args.Length - 1)
        {
            context.Output("Usage: give <item> to <target>");
            return;
        }

        var (requestedQuantity, itemName) = StackHelper.ParseQuantityAndName(args.Take(toIndex).ToArray());
        var targetName = string.Join(" ", args.Skip(toIndex + 1));

        // Find item in player's inventory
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

        // Find target in room
        var targetId = LivingFinder.InRoom(context.State, roomId, targetName, excludeId: context.PlayerId);
        if (targetId is null)
        {
            context.Output($"You don't see '{targetName}' here.");
            return;
        }

        var target = context.State.Objects.Get<IMudObject>(targetId);
        if (target is null)
        {
            context.Output($"You don't see '{targetName}' here.");
            return;
        }

        var playerName = context.Session.PlayerName ?? "Someone";
        var itemDisplayName = item.ShortDescription;

        // Handle stackable items - merge with existing piles
        if (item is IStackable stackable && StackHelper.CanStack(stackable))
        {
            var amountToGive = requestedQuantity.HasValue
                ? Math.Min(requestedQuantity.Value, stackable.Amount)
                : stackable.Amount;

            if (amountToGive <= 0)
            {
                context.Output("You can't give zero items.");
                return;
            }

            // Format display name before the transfer changes the stack
            itemDisplayName = StackHelper.DescribeAmount(stackable, amountToGive);

            await StackHelper.TransferStackAsync(context.State, context.PlayerId, targetId, stackable, itemId, amountToGive);
        }
        else
        {
            // Move non-stackable item to target's inventory
            context.State.Containers.Move(itemId, targetId);

            // Call OnGive hook if item is carryable
            if (item is ICarryable carryable)
            {
                var itemCtx = context.CreateContext(itemId);
                carryable.OnGive(itemCtx, context.PlayerId, targetId);
            }
        }

        context.Output($"You give {itemDisplayName} to {Names.For(target, NameStyle.Definite)}.");

        // Message to room
        context.State.Messages.Enqueue(new MudMessage(
            context.PlayerId,
            null,
            MessageType.Emote,
            $"gives {itemDisplayName} to {Names.For(target, NameStyle.Definite)}.",
            roomId
        ));

        // Trigger room event for NPC reactions
        await context.TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.ItemGiven,
            ActorId = context.PlayerId,
            ActorName = playerName,
            Target = target.Name,
            TargetId = targetId,
            Message = itemDisplayName
        }, roomId);
    }
}
