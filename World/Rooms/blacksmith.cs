using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;

/// <summary>
/// Millbrook Smithy - Greta Ironhand's forge selling weapons and armor.
/// Implements ISpawner to spawn the blacksmith NPC.
/// Implements IHasCommands to provide buy/sell commands.
/// Implements IHasLinkedRooms to load the blacksmith storage.
/// </summary>
public sealed class Blacksmith : IndoorRoomBase, ISpawner, IHasCommands, IHasLinkedRooms, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "t..............",
        "...............",
        "......ff......N",
        "c..............",
        "c......ae.....t",
        "...........TT..",
        "...............",
        "b..........@...",
        "b..............",
        "...............",
        "c..........dd..",
        "c..............",
        "......b........",
        "...............",
        "t.............t",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_stone",
        ['T'] = "table",
        ['a'] = "anvil",
        ['b'] = "barrel",
        ['c'] = "chest",
        ['d'] = "table",
        ['f'] = "fireplace",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['N'] = "northeast",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['e'] = "npcs/blacksmith.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("npcs/blacksmith.cs", 8, 4, "w"),
        ("torch_wall", 14, 4, "w"),
        ("torch_wall", 0, 14, "e"),
        ("torch_wall", 14, 14, "w"),
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_stone",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => new[]
    {
        (0, 0, "n", "wall_brick", "wall_brick", ""),
        (0, 0, "w", "wall_brick", "wall_brick", ""),
        (1, 0, "n", "wall_brick", "wall_brick", ""),
        (2, 0, "n", "wall_brick", "wall_brick", ""),
        (3, 0, "n", "wall_brick", "wall_brick", ""),
        (4, 0, "n", "wall_brick", "wall_brick", ""),
        (5, 0, "n", "wall_brick", "wall_brick", ""),
        (6, 0, "n", "wall_brick", "wall_brick", ""),
        (7, 0, "n", "wall_brick", "wall_brick", ""),
        (8, 0, "n", "wall_brick", "wall_brick", ""),
        (9, 0, "n", "wall_brick", "wall_brick", ""),
        (10, 0, "n", "wall_brick", "wall_brick", ""),
        (11, 0, "n", "wall_brick", "wall_brick", ""),
        (12, 0, "n", "wall_brick", "wall_brick", ""),
        (13, 0, "n", "wall_brick", "wall_brick", ""),
        (14, 0, "n", "wall_brick", "wall_brick", ""),
        (15, 0, "w", "wall_brick", "wall_brick", ""),
        (0, 1, "w", "wall_brick", "wall_brick", ""),
        (15, 1, "w", "wall_brick", "wall_brick", ""),
        (0, 2, "w", "wall_brick", "wall_brick", ""),
        (15, 2, "w", "wall_brick", "wall_brick", "door"),
        (0, 3, "w", "wall_brick", "wall_brick", ""),
        (15, 3, "w", "wall_brick", "wall_brick", ""),
        (0, 4, "w", "wall_brick", "wall_brick", ""),
        (15, 4, "w", "wall_brick", "wall_brick", ""),
        (0, 5, "w", "wall_brick", "wall_brick", ""),
        (15, 5, "w", "wall_brick", "wall_brick", ""),
        (0, 6, "w", "wall_brick", "wall_brick", ""),
        (15, 6, "w", "wall_brick", "wall_brick", ""),
        (0, 7, "w", "wall_brick", "wall_brick", ""),
        (15, 7, "w", "wall_brick", "wall_brick", ""),
        (0, 8, "w", "wall_brick", "wall_brick", ""),
        (15, 8, "w", "wall_brick", "wall_brick", ""),
        (0, 9, "w", "wall_brick", "wall_brick", ""),
        (15, 9, "w", "wall_brick", "wall_brick", ""),
        (0, 10, "w", "wall_brick", "wall_brick", ""),
        (15, 10, "w", "wall_brick", "wall_brick", ""),
        (0, 11, "w", "wall_brick", "wall_brick", ""),
        (15, 11, "w", "wall_brick", "wall_brick", ""),
        (0, 12, "w", "wall_brick", "wall_brick", ""),
        (15, 12, "w", "wall_brick", "wall_brick", ""),
        (0, 13, "w", "wall_brick", "wall_brick", ""),
        (15, 13, "w", "wall_brick", "wall_brick", ""),
        (0, 14, "w", "wall_brick", "wall_brick", ""),
        (15, 14, "w", "wall_brick", "wall_brick", ""),
        (0, 15, "n", "wall_brick", "wall_brick", ""),
        (1, 15, "n", "wall_brick", "wall_brick", ""),
        (2, 15, "n", "wall_brick", "wall_brick", ""),
        (3, 15, "n", "wall_brick", "wall_brick", ""),
        (4, 15, "n", "wall_brick", "wall_brick", ""),
        (5, 15, "n", "wall_brick", "wall_brick", ""),
        (6, 15, "n", "wall_brick", "wall_brick", ""),
        (7, 15, "n", "wall_brick", "wall_brick", ""),
        (8, 15, "n", "wall_brick", "wall_brick", ""),
        (9, 15, "n", "wall_brick", "wall_brick", ""),
        (10, 15, "n", "wall_brick", "wall_brick", ""),
        (11, 15, "n", "wall_brick", "wall_brick", ""),
        (12, 15, "n", "wall_brick", "wall_brick", ""),
        (13, 15, "n", "wall_brick", "wall_brick", ""),
        (14, 15, "n", "wall_brick", "wall_brick", ""),
    };

    protected override string GetDefaultName() => "Millbrook Smithy";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "blacksmith", "smithy", "forge", "armory" };

    protected override string GetDefaultDescription() =>
        "The heat hits you like a wall as you enter the forge. A massive stone hearth " +
        "dominates the room, its coals glowing cherry-red. Hammers, tongs, and half-finished " +
        "blades hang from hooks along soot-blackened walls. The rhythmic clang of metal on " +
        "metal fills the air, and the smell of hot iron and coal smoke is almost overwhelming.";

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["northeast"] = "Rooms/village_square.cs",
    };

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["hearth"] = "A massive stone hearth filled with glowing coals. The heat radiating from it " +
                     "is intense, and the air above it shimmers. Large bellows stand ready to fan " +
                     "the flames hotter.",
        ["forge"] = "A massive stone hearth filled with glowing coals. The heat radiating from it " +
                    "is intense. This is where raw iron becomes steel, and steel becomes weapons.",
        ["coals"] = "Cherry-red coals glow intensely in the hearth. The heat is almost unbearable " +
                    "standing this close.",
        ["anvil"] = "A heavy iron anvil scarred by countless hammer strikes. It's clearly seen years " +
                    "of hard use, and the surface is pitted and marked with the ghosts of a thousand " +
                    "blades.",
        ["tools"] = "An impressive array of blacksmithing tools: hammers of various sizes, tongs, " +
                    "files, punches, and other implements of the trade. Each tool is well-worn but " +
                    "carefully maintained.",
        ["hammers"] = "Hammers of various sizes hang from pegs on the wall - from small ball-peins " +
                      "to massive sledges. Each is polished from years of use.",
        ["weapons"] = "Finished weapons hang on display: swords, axes, and daggers, each gleaming " +
                      "with fresh oil. A small tag on each shows the price.",
        ["armor"] = "Several pieces of armor sit on wooden stands: helms, shields, and vests. " +
                    "Each piece is stamped with Greta's maker's mark - crossed hammers.",
        ["bellows"] = "Large leather bellows connected to the forge. When pumped, they make the " +
                      "coals flare to white-hot intensity.",
        // What the scene calls the hearth and the things on the floor
        ["fireplace"] = "A massive stone hearth filled with glowing coals. The heat radiating from it " +
                        "is intense, and the air above it shimmers. Large bellows stand ready to fan " +
                        "the flames hotter.",
        ["table"] = "A sturdy workbench, black with soot and scale. Half-finished blades and a few " +
                    "files lie across it.",
        ["chest"] = "An iron-bound chest, heavy enough that nobody is likely to walk off with it.",
        ["barrel"] = "A barrel of dark water for quenching hot iron. A skin of scale floats on it.",
        ["torch"] = "A torch in an iron bracket, its smoke adding to the soot on the wall.",
    };

    /// <summary>
    /// Spawn the blacksmith NPC in this room.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/blacksmith.cs"] = 1,
    };

    /// <summary>
    /// The storage room should be loaded when the smithy is active.
    /// </summary>
    public IReadOnlyList<string> LinkedRooms => new[] { "Rooms/blacksmith_storage.cs" };

    /// <summary>
    /// Local commands available in the smithy.
    /// </summary>
    public IReadOnlyList<LocalCommandInfo> LocalCommands => new LocalCommandInfo[]
    {
        new("buy", new[] { "purchase" }, "buy <item>", "Purchase weapons or armor from the smithy"),
        new("sell", Array.Empty<string>(), "sell <item>", "Sell an item from your inventory"),
    };

    public async Task HandleLocalCommandAsync(string command, string[] args, string playerId, IMudContext ctx)
    {
        switch (command)
        {
            case "buy":
                await HandleBuyAsync(args, playerId, ctx);
                break;
            case "sell":
                await HandleSellAsync(args, playerId, ctx);
                break;
        }
    }

    private async Task HandleBuyAsync(string[] args, string playerId, IMudContext ctx)
    {
        if (args.Length == 0)
        {
            ctx.Tell(playerId, "Buy what? Look around to see what's available.");
            return;
        }

        var itemName = string.Join(" ", args);

        // Find storage room
        var storageId = FindStorageRoom(ctx);
        if (storageId == null)
        {
            ctx.Tell(playerId, "The smithy appears to be out of stock.");
            return;
        }

        // Find the item in storage
        var itemId = ctx.FindItem(itemName, storageId);
        if (itemId == null)
        {
            ctx.Tell(playerId, $"We don't have '{itemName}' in stock.");
            return;
        }

        var item = ctx.World.GetObject<IItem>(itemId);
        if (item == null)
        {
            ctx.Tell(playerId, "That item seems to have vanished.");
            return;
        }

        // Calculate price in copper (Value * 1.5 for smithy markup)
        var priceCopper = CalculatePriceCopper(item.Value);

        // Check player's total coin value
        var playerWealth = ctx.GetCopperValue(playerId);

        if (playerWealth < priceCopper)
        {
            ctx.Tell(playerId, $"That costs {FormatPrice(priceCopper)}. You have {FormatPrice(playerWealth)}.");
            return;
        }

        // Check if player can carry it
        var player = ctx.World.GetObject<IPlayer>(playerId);
        if (player != null && !player.CanCarry(item.Weight))
        {
            ctx.Tell(playerId, "You can't carry any more weight.");
            return;
        }

        // Deduct coins from player
        // Named before it changes hands: a pile that merges with another is gone afterwards
        var bought = item.ShortDescription;
        await ctx.DeductCoinsAsync(playerId, priceCopper);
        ctx.Move(itemId, playerId);

        ctx.Act(playerId, "$N $vbuy $o.", targetId: PersonIn(ctx, "npcs/blacksmith.cs"), thing: bought, text: $"{FormatPrice(priceCopper)}",
            own: "$N $vpurchase $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/blacksmith.cs", "Good steel. Take care of it.");
    }

    private async Task HandleSellAsync(string[] args, string playerId, IMudContext ctx)
    {
        if (args.Length == 0)
        {
            ctx.Tell(playerId, "Sell what? Check your inventory with 'i'.");
            return;
        }

        var itemName = string.Join(" ", args);

        // Find the item in player's inventory
        var itemId = ctx.FindItem(itemName, playerId);
        if (itemId == null)
        {
            ctx.Tell(playerId, $"You're not carrying '{itemName}'.");
            return;
        }

        var item = ctx.World.GetObject<IItem>(itemId);
        if (item == null)
        {
            ctx.Tell(playerId, "That doesn't seem to be a valid item.");
            return;
        }

        // Don't allow selling coins
        if (item is ICoin)
        {
            ctx.Tell(playerId, "You can't sell coins. Use 'exchange' to convert between denominations.");
            return;
        }

        // Calculate sell price in copper (half of base value)
        var sellPriceCopper = Math.Max(50, (item.Value * 100) / 2);

        // Find storage room to move item to
        var storageId = FindStorageRoom(ctx);

        var sold = item.ShortDescription;

        // Give coins to player
        await ctx.AddCoinsAsync(playerId, sellPriceCopper);

        // Move item to storage or room
        if (storageId != null)
        {
            ctx.Move(itemId, storageId);
        }
        else
        {
            ctx.Move(itemId, Id);
        }

        ctx.Act(playerId, "$N $vsell $o.", targetId: PersonIn(ctx, "npcs/blacksmith.cs"), thing: sold, text: FormatPrice(sellPriceCopper),
            own: "$N $vsell $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/blacksmith.cs", "*grunts* Fair price.");
    }

    /// <summary>
    /// Calculate buy price in copper. Smithy uses 1.5x markup.
    /// </summary>
    private static int CalculatePriceCopper(int baseValueInSilver)
    {
        var baseCopper = baseValueInSilver * 100;
        var price = (int)(baseCopper * 1.5);
        return Math.Max(50, ((price + 25) / 50) * 50);
    }

    private static string FormatPrice(int copperAmount)
    {
        if (copperAmount <= 0)
            return "0 CC";

        var gold = copperAmount / 10000;
        var remaining = copperAmount % 10000;
        var silver = remaining / 100;
        var copper = remaining % 100;

        var parts = new List<string>();
        if (gold > 0) parts.Add($"{gold} GC");
        if (silver > 0) parts.Add($"{silver} SC");
        if (copper > 0) parts.Add($"{copper} CC");

        return parts.Count > 0 ? string.Join(", ", parts) : "0 CC";
    }

    private string? FindStorageRoom(IMudContext ctx)
    {
        foreach (var objId in ctx.World.ListObjectIds())
        {
            if (objId.StartsWith("Rooms/blacksmith_storage", StringComparison.OrdinalIgnoreCase))
                return objId;
        }
        return null;
    }

    public void Respawn(IMudContext ctx)
    {
        // Called when stock is replenished
    }
}
