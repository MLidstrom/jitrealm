namespace JitRealm.Mud;

/// <summary>
/// Utility methods for stackable item manipulation.
/// Handles finding, adding, and merging stackable items in containers.
/// </summary>
public static class StackHelper
{
    /// <summary>
    /// True if the item can merge with others. Weapons and armor implement IStackable
    /// but use their own ID as StackKey, so each instance stays unique.
    /// </summary>
    public static bool CanStack(IStackable item) => item.StackKey != item.Id;

    /// <summary>
    /// Split an optional quantity prefix from an item reference.
    /// E.g., ["5", "gold", "coins"] -> (5, "gold coins"), ["sword"] -> (null, "sword").
    /// Zero and negative quantities are returned so that callers can reject them.
    /// </summary>
    public static (int? Quantity, string ItemName) ParseQuantityAndName(string[] args)
    {
        if (args.Length >= 2 && int.TryParse(args[0], out var quantity))
            return (quantity, string.Join(" ", args.Skip(1)));

        return (null, string.Join(" ", args));
    }

    /// <summary>
    /// Display name for part or all of a stack. Call before the stack is transferred.
    /// </summary>
    public static string DescribeAmount(IStackable item, int amount)
    {
        if (item is ICoin coin)
            return CoinHelper.FormatCoins(amount, coin.Material);

        if (amount >= item.Amount)
            return item.ShortDescription;

        return amount == 1 ? Grammar.Indefinite(item.Name) : $"{amount} {Grammar.Pluralize(item.Name)}";
    }

    /// <summary>
    /// Find a stackable item pile with matching StackKey in a container.
    /// </summary>
    public static string? FindStack(WorldState state, string containerId, string stackKey)
    {
        var contents = state.Containers.GetContents(containerId);
        foreach (var itemId in contents)
        {
            var stackable = state.Objects?.Get<IStackable>(itemId);
            if (stackable?.StackKey == stackKey)
                return itemId;
        }
        return null;
    }

    /// <summary>
    /// Add stackable items to a container, merging with existing piles of same StackKey.
    /// Returns the stack instance ID.
    /// </summary>
    /// <param name="initialState">Optional state values to set on newly created stacks (e.g., coin material).</param>
    public static async Task<string?> AddStackAsync(
        WorldState state,
        string containerId,
        string blueprintId,
        string stackKey,
        int amount,
        Dictionary<string, object>? initialState = null)
    {
        if (amount <= 0 || state.Objects is null)
            return null;

        var existingId = FindStack(state, containerId, stackKey);
        if (existingId is not null)
        {
            // Merge with existing pile
            var itemState = state.Objects.GetStateStore(existingId);
            var existingAmount = itemState?.Get<int>("amount") ?? 1;
            itemState?.Set("amount", existingAmount + amount);
            return existingId;
        }
        else
        {
            // Create new stack instance
            var newItem = await state.Objects.CloneAsync<IStackable>(blueprintId, state);
            var newItemState = state.Objects.GetStateStore(newItem.Id);

            // Apply initial state values (e.g., material for coins)
            if (initialState != null)
            {
                foreach (var (key, value) in initialState)
                {
                    newItemState?.Set(key, value);
                }
            }

            newItemState?.Set("amount", amount);
            state.Containers.Add(containerId, newItem.Id);
            return newItem.Id;
        }
    }

    /// <summary>
    /// Transfer stackable items from one container to another, merging at destination.
    /// Returns true if successful.
    /// </summary>
    public static async Task<bool> TransferStackAsync(
        WorldState state,
        string fromId,
        string toId,
        IStackable sourceStack,
        string sourceItemId,
        int amount)
    {
        if (amount <= 0 || amount > sourceStack.Amount)
            return false;

        var fromState = state.Objects!.GetStateStore(sourceItemId);
        var currentAmount = fromState?.Get<int>("amount") ?? 1;

        if (amount == currentAmount)
        {
            // Move entire stack - remove from source, add to destination with merge
            state.Containers.Remove(sourceItemId);

            // Check if there's an existing stack to merge with at destination
            var existingId = FindStack(state, toId, sourceStack.StackKey);
            if (existingId != null)
            {
                // Merge into existing stack
                var existingState = state.Objects.GetStateStore(existingId);
                var existingAmount = existingState?.Get<int>("amount") ?? 1;
                existingState?.Set("amount", existingAmount + amount);

                // Destruct the source item
                await state.Objects.DestructAsync(sourceItemId, state);
            }
            else
            {
                // No existing stack - just move the item
                state.Containers.Add(toId, sourceItemId);
            }
        }
        else
        {
            // Split: reduce source stack, add to destination
            fromState?.Set("amount", currentAmount - amount);

            // Get blueprint from source item
            var blueprintId = GetBlueprintId(sourceItemId);

            // For coins, preserve the material in the new stack
            Dictionary<string, object>? initialState = null;
            if (sourceStack is ICoin coin)
            {
                initialState = new Dictionary<string, object> { ["material"] = coin.Material.ToString() };
            }

            // Add to destination (will merge with existing if present)
            await AddStackToContainerAsync(state, toId, sourceStack.StackKey, blueprintId, amount, initialState);
        }

        return true;
    }

    /// <summary>
    /// Add items to a container, handling stackable merging automatically.
    /// For stackable items, merges with existing stacks.
    /// For non-stackable items, just adds to container.
    /// </summary>
    /// <param name="initialState">Optional state values to set on newly created stacks (e.g., coin material).</param>
    public static async Task AddStackToContainerAsync(
        WorldState state,
        string containerId,
        string stackKey,
        string blueprintId,
        int amount,
        Dictionary<string, object>? initialState = null)
    {
        var existingId = FindStack(state, containerId, stackKey);
        if (existingId != null)
        {
            // Merge with existing
            var existingState = state.Objects!.GetStateStore(existingId);
            var existingAmount = existingState?.Get<int>("amount") ?? 1;
            existingState?.Set("amount", existingAmount + amount);
        }
        else
        {
            // Create new stack
            var newItem = await state.Objects!.CloneAsync<IStackable>(blueprintId, state);
            var newItemState = state.Objects.GetStateStore(newItem.Id);

            // Apply initial state values (e.g., material for coins)
            if (initialState != null)
            {
                foreach (var (key, value) in initialState)
                {
                    newItemState?.Set(key, value);
                }
            }

            newItemState?.Set("amount", amount);
            state.Containers.Add(containerId, newItem.Id);
        }
    }

    /// <summary>
    /// Format a stackable item for display (e.g., "3 rusty swords", "1 health potion").
    /// </summary>
    public static string FormatStack(IStackable item)
    {
        if (item.Amount == 1)
            return item.ShortDescription;

        // For amounts > 1, use the item's ShortDescription which should handle pluralization
        return item.ShortDescription;
    }

    /// <summary>
    /// Extract blueprint ID from an instance ID.
    /// Instance IDs are formatted as "blueprint#instanceNumber".
    /// </summary>
    public static string GetBlueprintId(string instanceId)
    {
        var hashIndex = instanceId.IndexOf('#');
        return hashIndex >= 0 ? instanceId[..hashIndex] : instanceId;
    }
}
