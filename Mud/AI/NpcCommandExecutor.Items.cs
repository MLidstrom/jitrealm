using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>Item and equipment commands.</summary>
public sealed partial class NpcCommandExecutor
{
    private async Task<bool> ExecuteGetAsync(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return Fail("cannot manipulate items");

        if (args.Length == 0)
            return Fail("no item specified");

        var (quantity, itemName) = StackHelper.ParseQuantityAndName(args);

        // Find item in room
        var itemId = FindItemInContainer(itemName, roomId);
        if (itemId is null)
            return Fail($"'{itemName}' not found in room");

        var item = _state.Objects?.Get<IItem>(itemId);
        if (item is null)
            return Fail("not a valid item");

        // Move item to NPC inventory
        var line = ItemActions.TemplateFor(item, ItemAction.Get);
        var itemDisplayName = await MoveItemAsync(item, itemId, roomId, npcId, quantity);
        if (itemDisplayName is null)
            return Fail("cannot take zero items");

        ItemActions.Announce(_state, npcId, roomId, line, itemDisplayName,
            new RoomEvent { Type = RoomEventType.ItemTaken, ActorId = npcId, ActorName = npcName, Target = itemDisplayName });

        // Record event
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} picks up {itemDisplayName}."));

        return true;
    }

    private async Task<bool> ExecuteDropAsync(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return Fail("cannot manipulate items");

        if (args.Length == 0)
            return Fail("no item specified");

        var (quantity, itemName) = StackHelper.ParseQuantityAndName(args);

        // Find item in NPC inventory
        var itemId = FindItemInContainer(itemName, npcId);
        if (itemId is null)
            return Fail($"'{itemName}' not in inventory");

        var item = _state.Objects?.Get<IItem>(itemId);
        if (item is null)
            return Fail("not a valid item");

        // Move item to room
        var line = ItemActions.TemplateFor(item, ItemAction.Drop);
        var itemDisplayName = await MoveItemAsync(item, itemId, npcId, roomId, quantity);
        if (itemDisplayName is null)
            return Fail("cannot drop zero items");

        ItemActions.Announce(_state, npcId, roomId, line, itemDisplayName,
            new RoomEvent { Type = RoomEventType.ItemDropped, ActorId = npcId, ActorName = npcName, Target = itemDisplayName });

        // Record event
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} drops {itemDisplayName}."));

        return true;
    }

    private async Task<bool> ExecuteGiveAsync(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return false;

        // Parse "give <item> to <target>" or "give <target> <item>"
        if (args.Length < 2)
            return false;

        string itemName;
        string targetName;

        // Check for "to" separator
        var toIndex = Array.FindIndex(args, a => a.Equals("to", StringComparison.OrdinalIgnoreCase));
        if (toIndex > 0 && toIndex < args.Length - 1)
        {
            // "give <item> to <target>"
            itemName = string.Join(" ", args.Take(toIndex));
            targetName = string.Join(" ", args.Skip(toIndex + 1));
        }
        else
        {
            // "give <target> <item>" - last word is item, rest is target
            targetName = args[0];
            itemName = string.Join(" ", args.Skip(1));
        }

        // An optional quantity may precede the item name
        var (quantity, parsedName) = StackHelper.ParseQuantityAndName(
            itemName.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        itemName = parsedName;

        // Find item in NPC inventory
        var itemId = FindItemInContainer(itemName, npcId);
        if (itemId is null)
            return false;

        var item = _state.Objects?.Get<IItem>(itemId);
        if (item is null)
            return false;

        // Find target in room
        var targetId = FindLivingInRoom(targetName.ToLowerInvariant(), roomId, npcId);
        if (targetId is null)
            return false;

        var target = _state.Objects?.Get<IMudObject>(targetId);
        if (target is null)
            return false;

        // Move item to target's inventory
        var itemDisplayName = await MoveItemAsync(item, itemId, npcId, targetId, quantity);
        if (itemDisplayName is null)
            return Fail("cannot give zero items");

        // Record event
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} gives {itemDisplayName} to {Names.For(target, NameStyle.Definite)}."));

        _state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Item,
            RoomId = roomId,
            Template = "$N $vgive $o to $t.",
            ActorId = npcId,
            TargetId = targetId,
            Object = itemDisplayName
        });

        return true;
    }

    private bool ExecuteEquip(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return false;

        if (args.Length == 0)
            return false;

        var itemName = string.Join(" ", args);

        // Find item in NPC inventory
        var itemId = FindItemInContainer(itemName, npcId);
        if (itemId is null)
            return false;

        var item = _state.Objects?.Get<IEquippable>(itemId);
        if (item is null)
            return false; // Not equippable

        if (EquipmentRules.Check(_state, npcId, item, out var displacedOffHandId) is not null)
            return false; // e.g. an off-hand item while holding a two-handed weapon

        // A two-handed weapon needs the off hand free
        if (displacedOffHandId is not null)
        {
            var offHand = _state.Objects?.Get<IEquippable>(displacedOffHandId);
            offHand?.OnUnequip(npcId, _state.CreateContext(displacedOffHandId, _clock));
            _state.Equipment.Unequip(npcId, EquipmentSlot.OffHand);
            if (offHand is not null)
                ItemActions.Announce(_state, npcId, offHand, ItemAction.Unequip);
        }

        // Check if something is already equipped in that slot
        var existingItemId = _state.Equipment.GetEquipped(npcId, item.Slot);
        if (existingItemId is not null)
        {
            var existingItem = _state.Objects?.Get<IEquippable>(existingItemId);
            if (existingItem is not null)
            {
                // Unequip existing item first
                var existingCtx = _state.CreateContext(existingItemId, _clock);
                existingItem.OnUnequip(npcId, existingCtx);
                ItemActions.Announce(_state, npcId, existingItem, ItemAction.Unequip);
            }
        }

        // Equip the new item
        _state.Equipment.Equip(npcId, item.Slot, itemId);

        // Call OnEquip hook
        var itemCtx = _state.CreateContext(itemId, _clock);
        item.OnEquip(npcId, itemCtx);

        // Record event
        var itemDisplayName = item.ShortDescription;
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} equips {itemDisplayName}."));

        ItemActions.Announce(_state, npcId, item, ItemAction.Equip);

        return true;
    }

    private bool ExecuteUnequip(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return false;

        if (args.Length == 0)
            return false;

        var slotOrItemName = string.Join(" ", args).ToLowerInvariant();

        // Try to parse as slot name
        if (Enum.TryParse<EquipmentSlot>(slotOrItemName, ignoreCase: true, out var slot))
        {
            var itemId = _state.Equipment.GetEquipped(npcId, slot);
            if (itemId is null)
                return false;

            var item = _state.Objects?.Get<IEquippable>(itemId);
            if (item is not null)
            {
                var itemCtx = _state.CreateContext(itemId, _clock);
                item.OnUnequip(npcId, itemCtx);
            }

            _state.Equipment.Unequip(npcId, slot);

            var itemDisplayName = item?.ShortDescription ?? itemId;
            _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} removes {itemDisplayName}."));
            if (item is not null)
                ItemActions.Announce(_state, npcId, item, ItemAction.Unequip);

            return true;
        }

        // Try to find by item name in equipped items
        foreach (var s in Enum.GetValues<EquipmentSlot>())
        {
            var equippedId = _state.Equipment.GetEquipped(npcId, s);
            if (equippedId is null) continue;

            var equippedItem = _state.Objects?.Get<IEquippable>(equippedId);
            if (equippedItem is null) continue;

            if (equippedItem.Name.ToLowerInvariant().Contains(slotOrItemName) ||
                equippedItem.ShortDescription.ToLowerInvariant().Contains(slotOrItemName))
            {
                var itemCtx = _state.CreateContext(equippedId, _clock);
                equippedItem.OnUnequip(npcId, itemCtx);
                _state.Equipment.Unequip(npcId, s);

                var itemDisplayName = equippedItem.ShortDescription;
                _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} removes {itemDisplayName}."));
                ItemActions.Announce(_state, npcId, equippedItem, ItemAction.Unequip);

                return true;
            }
        }

        return false;
    }

    private bool ExecuteUse(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return false;

        if (args.Length == 0)
            return false;

        var itemName = string.Join(" ", args);

        // Find item in NPC inventory
        var itemId = FindItemInContainer(itemName, npcId);
        if (itemId is null)
            return false;

        var item = _state.Objects?.Get<IItem>(itemId);
        if (item is null)
            return false;

        // Check if item is usable (has IUsable interface)
        if (item is not IUsable usable)
            return false;

        // Create context and use the item
        var itemCtx = _state.CreateContext(itemId, _clock);
        usable.OnUse(npcId, itemCtx);

        // Record event
        var itemDisplayName = item.ShortDescription;
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} uses {itemDisplayName}."));

        return true;
    }

    /// <summary>
    /// Move an item between containers, splitting and merging stacks.
    /// Returns the display name of what was moved, or null if the quantity is not positive.
    /// </summary>
    private async Task<string?> MoveItemAsync(IItem item, string itemId, string fromId, string toId, int? quantity)
    {
        if (item is IStackable stackable && StackHelper.CanStack(stackable))
        {
            var amount = Math.Min(quantity ?? stackable.Amount, stackable.Amount);
            if (amount <= 0)
                return null;

            var name = StackHelper.DescribeAmount(stackable, amount);
            await StackHelper.TransferStackAsync(_state, fromId, toId, stackable, itemId, amount);
            return name;
        }

        _state.Containers.Move(itemId, toId);
        return item.ShortDescription;
    }
}
