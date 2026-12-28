using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;

/// <summary>
/// A cozy shop where the shopkeeper sells wares.
/// Implements ISpawner to spawn the shopkeeper NPC and a price sign.
/// Implements IHasCommands to provide buy/sell commands.
/// Implements IHasLinkedRooms to load the storage room.
/// Stock is stored in the shop_storage room (hidden from players).
/// </summary>
public sealed class Shop : IndoorRoomBase, ISpawner, IHasCommands, IHasLinkedRooms, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "t..BBaa.bbcc..t",
        "...............",
        "...............",
        "..........d....",
        "..........d....",
        "...e......d....",
        "...e......d.s..",
        "W.@.......d....",
        "..........d....",
        "g.........d....",
        "...............",
        "..ee.......ff..",
        "..e...p........",
        "...............",
        "t.............t",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['B'] = "bookshelf",
        ['a'] = "bookshelf",
        ['b'] = "bookshelf",
        ['c'] = "bookshelf",
        ['d'] = "bar",
        ['e'] = "barrel",
        ['f'] = "chest",
        ['p'] = "plant",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['W'] = "west",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['g'] = "Items/shop_sign.cs",
        ['s'] = "npcs/shopkeeper.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[]
    {
        ("rug", 4, 6, false),
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("torch_wall", 0, 14, "e"),
        ("torch_wall", 14, 14, "w"),
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_wood",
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
        (0, 0, "n", "wall_wood", "wall_wood", ""),
        (0, 0, "w", "wall_wood", "wall_wood", ""),
        (1, 0, "n", "wall_wood", "wall_wood", ""),
        (2, 0, "n", "wall_wood", "wall_wood", ""),
        (3, 0, "n", "wall_wood", "wall_wood", ""),
        (4, 0, "n", "wall_wood", "wall_wood", ""),
        (5, 0, "n", "wall_wood", "wall_wood", ""),
        (6, 0, "n", "wall_wood", "wall_wood", ""),
        (7, 0, "n", "wall_wood", "wall_wood", ""),
        (8, 0, "n", "wall_wood", "wall_wood", ""),
        (9, 0, "n", "wall_wood", "wall_wood", ""),
        (10, 0, "n", "wall_wood", "wall_wood", ""),
        (11, 0, "n", "wall_wood", "wall_wood", ""),
        (12, 0, "n", "wall_wood", "wall_wood", ""),
        (13, 0, "n", "wall_wood", "wall_wood", ""),
        (14, 0, "n", "wall_wood", "wall_wood", ""),
        (15, 0, "w", "wall_wood", "wall_wood", ""),
        (0, 1, "w", "wall_wood", "wall_wood", ""),
        (15, 1, "w", "wall_wood", "wall_wood", ""),
        (0, 2, "w", "wall_wood", "wall_wood", ""),
        (15, 2, "w", "wall_wood", "wall_wood", ""),
        (0, 3, "w", "wall_wood", "wall_wood", ""),
        (15, 3, "w", "wall_wood", "wall_wood", ""),
        (0, 4, "w", "wall_wood", "wall_wood", ""),
        (15, 4, "w", "wall_wood", "wall_wood", ""),
        (0, 5, "w", "wall_wood", "wall_wood", ""),
        (15, 5, "w", "wall_wood", "wall_wood", ""),
        (0, 6, "w", "wall_wood", "wall_wood", ""),
        (15, 6, "w", "wall_wood", "wall_wood", ""),
        (0, 7, "w", "wall_wood", "wall_wood", "door"),
        (15, 7, "w", "wall_wood", "wall_wood", ""),
        (0, 8, "w", "wall_wood", "wall_wood", ""),
        (15, 8, "w", "wall_wood", "wall_wood", ""),
        (0, 9, "w", "wall_wood", "wall_wood", ""),
        (15, 9, "w", "wall_wood", "wall_wood", ""),
        (0, 10, "w", "wall_wood", "wall_wood", ""),
        (15, 10, "w", "wall_wood", "wall_wood", ""),
        (0, 11, "w", "wall_wood", "wall_wood", ""),
        (15, 11, "w", "wall_wood", "wall_wood", ""),
        (0, 12, "w", "wall_wood", "wall_wood", ""),
        (15, 12, "w", "wall_wood", "wall_wood", ""),
        (0, 13, "w", "wall_wood", "wall_wood", ""),
        (15, 13, "w", "wall_wood", "wall_wood", ""),
        (0, 14, "w", "wall_wood", "wall_wood", ""),
        (15, 14, "w", "wall_wood", "wall_wood", ""),
        (0, 15, "n", "wall_wood", "wall_wood", ""),
        (1, 15, "n", "wall_wood", "wall_wood", ""),
        (2, 15, "n", "wall_wood", "wall_wood", ""),
        (3, 15, "n", "wall_wood", "wall_wood", ""),
        (4, 15, "n", "wall_wood", "wall_wood", ""),
        (5, 15, "n", "wall_wood", "wall_wood", ""),
        (6, 15, "n", "wall_wood", "wall_wood", ""),
        (7, 15, "n", "wall_wood", "wall_wood", ""),
        (8, 15, "n", "wall_wood", "wall_wood", ""),
        (9, 15, "n", "wall_wood", "wall_wood", ""),
        (10, 15, "n", "wall_wood", "wall_wood", ""),
        (11, 15, "n", "wall_wood", "wall_wood", ""),
        (12, 15, "n", "wall_wood", "wall_wood", ""),
        (13, 15, "n", "wall_wood", "wall_wood", ""),
        (14, 15, "n", "wall_wood", "wall_wood", ""),
    };

    protected override string GetDefaultName() => "The General Store";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "shop", "store", "general store" };

    protected override string GetDefaultDescription() =>
        "A cluttered but cozy shop filled with all manner of goods. " +
        "Dusty shelves line the walls, stacked with potions, weapons, and curious trinkets. " +
        "A worn wooden counter separates the merchandise from a small backroom. " +
        "A wooden sign on the wall lists items for sale.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["bar"] = "The shop counter, its top scratched by countless coins. A ledger and a small brass scale rest on it.",
        ["barrel"] = "A barrel of dry goods with a loose lid. It smells faintly of apples and salt.",
        ["bookshelf"] = "Deep shelves crowded with jars, bundles and curious trinkets, all under a fine coat of dust.",
        ["chest"] = "A wooden chest with iron corners, firmly locked. The key is surely behind the counter.",
        ["plant"] = "A leafy plant in a clay pot, doing its best with the little light it gets.",
        ["torch"] = "A torch in an iron bracket, set well away from the shelves.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["west"] = "Rooms/village_square.cs"
    };

    /// <summary>
    /// Spawn the shopkeeper and sign in this room.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/shopkeeper.cs"] = 1,
        ["Items/shop_sign.cs"] = 1,
    };

    /// <summary>
    /// The storage room should be loaded when the shop is active.
    /// </summary>
    public IReadOnlyList<string> LinkedRooms => new[] { "Rooms/shop_storage.cs" };

    /// <summary>
    /// Local commands available in the shop.
    /// </summary>
    public IReadOnlyList<LocalCommandInfo> LocalCommands => new LocalCommandInfo[]
    {
        new("buy", new[] { "purchase" }, "buy <item>", "Purchase an item from the shop"),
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
            ctx.Tell(playerId, "Buy what? Type 'read sign' to see available items.");
            return;
        }

        var itemName = string.Join(" ", args);

        // Find storage room
        var storageId = FindStorageRoom(ctx);
        if (storageId == null)
        {
            ctx.Tell(playerId, "The shop appears to be closed.");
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

        // Calculate price in copper (Value * 1.5, rounded to nearest 5)
        var fullPrice = CalculatePriceCopper(item.Value);

        // The village is willing to give a discount to someone with a good name; never a surcharge
        var discount = ctx.World.GetVillageDiscountPercent(playerId);
        var priceCopper = discount > 0 ? ApplyDiscount(fullPrice, discount) : fullPrice;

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

        // Deduct coins from player (with proper change)
        // Named before it changes hands: a pile that merges with another is gone afterwards
        var bought = item.ShortDescription;
        await ctx.DeductCoinsAsync(playerId, priceCopper);
        ctx.Move(itemId, playerId);

        var discountNote = priceCopper < fullPrice ? $" (a {discount}% villager's discount)" : "";
        ctx.Act(playerId, "$N $vbuy $o.", targetId: PersonIn(ctx, "npcs/shopkeeper.cs"), thing: bought, text: $"{FormatPrice(priceCopper)}{discountNote}",
            own: "$N $vpurchase $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/shopkeeper.cs", "Thanks for your purchase!");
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

        // Calculate sell price in copper (half of base value in silver, converted to copper)
        // Item.Value is in silver units (1 SC = 100 CC)
        var sellPriceCopper = Math.Max(50, (item.Value * 100) / 2);

        // Find storage room to move item to (or just destruct it)
        var storageId = FindStorageRoom(ctx);

        var sold = item.ShortDescription;

        // Give coins to player (with optimal breakdown)
        await ctx.AddCoinsAsync(playerId, sellPriceCopper);

        // Move item to storage (or remove from world if no storage)
        if (storageId != null)
        {
            ctx.Move(itemId, storageId);
        }
        else
        {
            // Just remove from player - item goes into the void
            // Note: We can't destruct from world code, so we move it to the room
            ctx.Move(itemId, Id);
        }

        ctx.Act(playerId, "$N $vsell $o.", targetId: PersonIn(ctx, "npcs/shopkeeper.cs"), thing: sold, text: FormatPrice(sellPriceCopper),
            own: "$N $vsell $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/shopkeeper.cs", "Pleasure doing business with you!");
    }

    /// <summary>
    /// Calculate buy price in copper (Value * 1.5, rounded to nearest 5 SC).
    /// Item.Value is in silver units, so we convert to copper first.
    /// </summary>
    private static int CalculatePriceCopper(int baseValueInSilver)
    {
        // Convert from silver to copper (1 SC = 100 CC)
        var baseCopper = baseValueInSilver * 100;
        // Apply 1.5x markup
        var price = (int)(baseCopper * 1.5);
        // Round to nearest 50 copper (0.5 SC) for cleaner prices
        return Math.Max(50, ((price + 25) / 50) * 50);
    }

    /// <summary>Take a percentage off a price, rounded down to 5 copper in the buyer's favour (at least 5).</summary>
    private static int ApplyDiscount(int priceCopper, int percent) =>
        Math.Max(5, priceCopper * (100 - percent) / 100 / 5 * 5);

    /// <summary>
    /// Format a copper value as breakdown (e.g., "1 GC, 50 SC").
    /// </summary>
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
            if (objId.StartsWith("Rooms/shop_storage", StringComparison.OrdinalIgnoreCase))
                return objId;
        }
        return null;
    }

    public void Respawn(IMudContext ctx)
    {
        ctx.Say("The shop seems to come alive with activity.");
    }

    public override void Reset(IMudContext ctx)
    {
        ctx.Say("The shopkeeper tidies up the merchandise.");
    }
}
