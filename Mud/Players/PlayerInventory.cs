using System.Text.Json;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Players;

/// <summary>
/// One carried item as stored in a player file.
/// </summary>
public sealed class SavedItem
{
    public string Blueprint { get; set; } = "";

    /// <summary>The item's state store: amount, material, patched values and so on.</summary>
    public Dictionary<string, JsonElement> State { get; set; } = new();

    /// <summary>Slot it is worn or wielded in, or null.</summary>
    public string? Slot { get; set; }

    /// <summary>What a container holds.</summary>
    public List<SavedItem> Contents { get; set; } = new();
}

/// <summary>
/// Moves what a player carries between the world and the player file.
/// </summary>
public sealed class PlayerInventory(WorldState state)
{
    // Items whose blueprint would not load, per player. They are written back, so that a file
    // that does not compile just now does not cost the player the item.
    private readonly Dictionary<string, List<SavedItem>> _notLoaded = new();

    /// <summary>True for a player whose inventory has never been saved.</summary>
    public static bool IsNew(PlayerAccountData account) => account.Items is null && account.Inventory.Count == 0;

    /// <summary>
    /// Create the saved items and put them on the player. A new player gets starting money instead.
    /// </summary>
    public async Task RestoreAsync(string playerId, PlayerAccountData account)
    {
        var notLoaded = new List<SavedItem>();
        foreach (var saved in account.Items ?? FromOldFormat(account))
            await RestoreItemAsync(saved, playerId, playerId, notLoaded);

        if (IsNew(account))
        {
            await CoinHelper.AddCoinsAsync(state, playerId, 10, CoinMaterial.Gold);
            await CoinHelper.AddCoinsAsync(state, playerId, 50, CoinMaterial.Silver);
        }

        if (notLoaded.Count > 0)
            _notLoaded[playerId] = notLoaded;
    }

    /// <summary>Write what the player carries into the account.</summary>
    public void Save(string playerId, PlayerAccountData account)
    {
        var slots = state.Equipment.GetAllEquipped(playerId)
            .ToDictionary(equipped => equipped.Value, equipped => equipped.Key.ToString());

        var items = CaptureContents(playerId, slots);
        if (_notLoaded.TryGetValue(playerId, out var notLoaded))
            items.AddRange(notLoaded);

        account.Version = 2;
        account.Items = items;
        account.Inventory.Clear();
        account.Equipment.Clear();
    }

    /// <summary>Take the player's items out of the world, when they are safe in the file.</summary>
    public void Remove(string playerId)
    {
        _notLoaded.Remove(playerId);

        foreach (var slot in state.Equipment.GetAllEquipped(playerId).Keys.ToList())
            state.Equipment.Unequip(playerId, slot);

        foreach (var itemId in state.Containers.GetContents(playerId).ToList())
            Destroy(itemId);
    }

    private void Destroy(string itemId)
    {
        foreach (var contentId in state.Containers.GetContents(itemId).ToList())
            Destroy(contentId);

        state.Containers.Remove(itemId);
        state.Objects!.Destruct(itemId, state);
    }

    private List<SavedItem> CaptureContents(string containerId, IReadOnlyDictionary<string, string> slots)
    {
        var items = new List<SavedItem>();
        foreach (var itemId in state.Containers.GetContents(containerId))
        {
            if (state.Objects!.GetStateStore(itemId) is not DictionaryStateStore store)
                continue;

            items.Add(new SavedItem
            {
                Blueprint = ObjectId.Parse(itemId).BlueprintPath,
                State = store.ToJsonDictionary(),
                Slot = slots.GetValueOrDefault(itemId),
                Contents = CaptureContents(itemId, slots)
            });
        }

        return items;
    }

    private async Task RestoreItemAsync(SavedItem saved, string containerId, string playerId, List<SavedItem> notLoaded)
    {
        string itemId;
        try
        {
            itemId = (await state.Objects!.CloneAsync<IItem>(saved.Blueprint, state)).Id;
        }
        catch (Exception ex)
        {
            Log.For("Players").LogWarning(ex, "Could not load {Blueprint}; it stays in the player file", saved.Blueprint);
            notLoaded.Add(saved);
            return;
        }

        var store = state.Objects.GetStateStore(itemId)!;
        foreach (var (key, value) in saved.State)
            store.Set(key, value);
        state.Containers.Add(containerId, itemId);

        foreach (var content in saved.Contents)
            await RestoreItemAsync(content, itemId, playerId, notLoaded);

        if (saved.Slot is not null && containerId == playerId)
            Equip(playerId, itemId, saved.Slot);
    }

    private void Equip(string playerId, string itemId, string slotName)
    {
        var item = state.Objects!.Get<IEquippable>(itemId);
        if (item is null || !Enum.TryParse<EquipmentSlot>(slotName, out var slot) || item.Slot != slot)
            return;
        if (EquipmentRules.Check(state, playerId, item, out var displacedOffHandId) is not null || displacedOffHandId is not null)
            return;

        state.Equipment.Equip(playerId, slot, itemId);
        item.OnEquip(playerId, state.CreateContext(itemId));
    }

    // Version 1 files list blueprint (or instance) IDs, with equipment as a separate map into them.
    private static List<SavedItem> FromOldFormat(PlayerAccountData account)
    {
        var items = account.Inventory
            .Select(id => new SavedItem { Blueprint = ObjectId.Parse(id).BlueprintPath })
            .ToList();

        foreach (var (slot, id) in account.Equipment)
        {
            var blueprint = ObjectId.Parse(id).BlueprintPath;
            var item = items.FirstOrDefault(i => i.Slot is null && i.Blueprint == blueprint);
            if (item is not null)
                item.Slot = slot;
        }

        return items;
    }
}
