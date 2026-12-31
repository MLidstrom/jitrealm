using System.Text.Json;
using JitRealm.Mud.Players;

namespace JitRealm.Mud.Social;

/// <summary>An item taken off a sender for a letter. It is only gone for good after <see cref="CommitAsync"/>.</summary>
public sealed class Parcel
{
    public required SavedItem Item { get; init; }
    public required string Text { get; init; }
    public required Action Rollback { get; init; }
    public required Func<Task> CommitAsync { get; init; }
}

/// <summary>
/// Items and coins that travel with a letter: they leave the sender's inventory when the letter is sent and
/// enter the recipient's when they take them at a post office.
/// </summary>
public static class MailParcels
{
    /// <summary>
    /// Set aside <paramref name="quantity"/> (all if null) of the sender's item. Null, with the reason given
    /// to <paramref name="output"/>, when it cannot be sent. Call <see cref="Parcel.Rollback"/> if the letter is not
    /// sent, <see cref="Parcel.CommitAsync"/> when it is.
    /// </summary>
    public static Parcel? Detach(WorldState state, string playerId, int? quantity, string itemName, Action<string> output)
    {
        var itemId = state.CreateContext(playerId).FindItem(itemName, playerId);
        if (itemId is null || state.Objects!.Get<IItem>(itemId) is not { } item)
        {
            output($"You are not carrying '{itemName}'.");
            return null;
        }

        if (state.Equipment.IsEquipped(itemId))
        {
            output($"Take off {item.ShortDescription} first.");
            return null;
        }

        if (state.Containers.GetContents(itemId).Count > 0)
        {
            output($"Empty {item.ShortDescription} first; a parcel holds one thing.");
            return null;
        }

        if (state.Objects.GetStateStore(itemId) is not DictionaryStateStore store)
        {
            output("That cannot be sent.");
            return null;
        }

        var saved = new SavedItem { Blueprint = ObjectId.Parse(itemId).BlueprintPath, State = store.ToJsonDictionary() };

        if (item is IStackable stackable && StackHelper.CanStack(stackable))
        {
            var have = stackable.Amount;
            var amount = quantity.HasValue ? Math.Min(quantity.Value, have) : have;
            if (amount <= 0)
            {
                output("You cannot send nothing.");
                return null;
            }

            var text = StackHelper.DescribeAmount(stackable, amount);
            if (amount < have)
            {
                saved.State["amount"] = JsonSerializer.SerializeToElement(amount);
                store.Set("amount", have - amount);
                return new Parcel { Item = saved, Text = text, Rollback = () => store.Set("amount", store.Get<int>("amount") + amount), CommitAsync = () => Task.CompletedTask };
            }

            return Whole(state, playerId, itemId, saved, text);
        }

        return Whole(state, playerId, itemId, saved, item.ShortDescription);
    }

    private static Parcel Whole(WorldState state, string playerId, string itemId, SavedItem saved, string text)
    {
        state.Containers.Remove(itemId);
        return new Parcel
        {
            Item = saved,
            Text = text,
            Rollback = () => state.Containers.Add(playerId, itemId),
            CommitAsync = () => state.Objects!.DestructAsync(itemId, state)
        };
    }

    /// <summary>Give the saved item to the player, joining a pile they have. False when it cannot be made now.</summary>
    public static async Task<bool> GiveAsync(WorldState state, string playerId, SavedItem saved)
    {
        string itemId;
        try
        {
            itemId = (await state.Objects!.CloneAsync<IItem>(saved.Blueprint, state)).Id;
        }
        catch (Exception)
        {
            return false;
        }

        var store = state.Objects.GetStateStore(itemId)!;
        foreach (var (key, value) in saved.State)
            store.Set(key, value);

        if (state.Objects.Get<IStackable>(itemId) is { } stack && StackHelper.CanStack(stack) &&
            StackHelper.FindStack(state, playerId, stack.StackKey) is { } existingId)
        {
            var existing = state.Objects.GetStateStore(existingId);
            existing?.Set("amount", (existing.Get<int>("amount")) + stack.Amount);
            await state.Objects.DestructAsync(itemId, state);
        }
        else
        {
            state.Containers.Add(playerId, itemId);
        }

        return true;
    }
}
