using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;

/// <summary>
/// The Sleepy Dragon Inn - a warm tavern serving food and drinks.
/// Implements ISpawner to spawn the innkeeper NPC and menu sign.
/// Implements IHasCommands to provide buy/sell commands.
/// Implements IHasLinkedRooms to load the tavern storage.
/// </summary>
public sealed class Tavern : IndoorRoomBase, ISpawner, IHasCommands, IHallOfFame, IHasLinkedRooms, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "t......N......t",
        "...............",
        "...............",
        "..cTTc...aac...",
        "...............",
        "...............",
        "f..............",
        ".......@.ddc...",
        "...............",
        "..cbb..........",
        "...............",
        ".........eeee..",
        ".....g....i....",
        "...............",
        "...............",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['T'] = "table",
        ['a'] = "table",
        ['b'] = "table",
        ['c'] = "chair",
        ['d'] = "table",
        ['e'] = "bar",
        ['f'] = "fireplace",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['N'] = "north",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['g'] = "Items/tavern_menu.cs",
        ['i'] = "npcs/innkeeper.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[]
    {
        ("rug", 2, 5, true),
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("chair", 2, 3, "e"),
        ("chair", 5, 3, "w"),
        ("chair", 11, 3, "w"),
        ("chair", 11, 7, "w"),
        ("chair", 2, 9, "e"),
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
        (7, 0, "n", "wall_wood", "wall_wood", "door"),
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
        (0, 7, "w", "wall_wood", "wall_wood", ""),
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

    protected override string GetDefaultName() => "The Sleepy Dragon Inn";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "tavern", "inn", "pub", "sleepy dragon" };

    protected override string GetDefaultDescription() =>
        "A warm, low-ceilinged common room filled with the smell of roasting meat and " +
        "pipe smoke. Rough-hewn tables and chairs crowd the sawdust floor. A stone " +
        "fireplace crackles cheerfully against the far wall, above which hangs the " +
        "mounted head of a surprisingly small dragon. A polished oak bar dominates " +
        "one side of the room.";

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["north"] = "Rooms/village_square.cs",
    };

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["chair"] = "A sturdy chair that has been mended more than once. No two in the room are alike.",
        ["torch"] = "A torch in an iron bracket. The beam above it is black with years of smoke.",
        ["fireplace"] = "A stone fireplace with dancing flames and a well-worn hearthrug before it. " +
                        "The warmth is welcoming after a cold day outside. A brass poker and shovel " +
                        "lean against the stone surround.",
        ["fire"] = "The flames dance merrily, casting flickering shadows across the room. " +
                   "The fire is well-tended and gives off a pleasant warmth.",
        ["dragon"] = "A mounted dragon head about the size of a large dog, with dusty green scales " +
                     "and yellowed fangs. A brass plaque beneath it reads: 'Pip the Terrible - " +
                     "Vanquished by Bertram Stoutbarrel I, Year 847'. The dragon's glass eyes seem " +
                     "to follow you around the room.",
        ["bar"] = "A well-polished oak bar with brass fittings and a row of dusty bottles behind it. " +
                  "The wood is dark with age and worn smooth by countless elbows. Several stools " +
                  "line the front.",
        ["tables"] = "Scarred wooden tables bearing the marks of countless mugs and knife games. " +
                     "Each table has a few mismatched chairs around it.",
        ["bottles"] = "Rows of bottles containing liquids of various colors - ales, wines, and " +
                      "some mysterious spirits. Many are covered in a fine layer of dust.",
    };

    /// <summary>
    /// Spawn the innkeeper and menu in this room.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/innkeeper.cs"] = 1,
        ["Items/tavern_menu.cs"] = 1,
    };

    /// <summary>
    /// The storage room should be loaded when the tavern is active.
    /// </summary>
    public IReadOnlyList<string> LinkedRooms => new[] { "Rooms/tavern_storage.cs" };

    /// <summary>
    /// Local commands available in the tavern.
    /// </summary>
    public IReadOnlyList<LocalCommandInfo> LocalCommands => new LocalCommandInfo[]
    {
        new("buy", new[] { "purchase", "order" }, "buy <item>", "Purchase food or drinks from the tavern"),
        new("sell", Array.Empty<string>(), "sell <item>", "Sell an item from your inventory"),
        new("gossip", new[] { "rumours", "rumors", "listen" }, "gossip", "Hear what people are saying"),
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
            case "gossip":
                var story = ctx.World.GetDaemon<IRumourDaemon>("RUMOUR_D")?.Tell();
                ctx.Act(playerId, "$N $vlisten to the talk.");
                ctx.Notify(playerId, story is null
                    ? "Nothing worth repeating. Go and do something."
                    : $"A regular leans over: \"Did you hear? {story}\"");
                break;
        }
    }

    private async Task HandleBuyAsync(string[] args, string playerId, IMudContext ctx)
    {
        if (args.Length == 0)
        {
            ctx.Tell(playerId, "Buy what? Type 'read menu' to see available items.");
            return;
        }

        var itemName = string.Join(" ", args);

        // Find storage room
        var storageId = FindStorageRoom(ctx);
        if (storageId == null)
        {
            ctx.Tell(playerId, "The kitchen appears to be closed.");
            return;
        }

        // Find the item in storage
        var itemId = ctx.FindItem(itemName, storageId);
        if (itemId == null)
        {
            ctx.Tell(playerId, $"We don't have '{itemName}' available right now.");
            return;
        }

        var item = ctx.World.GetObject<IItem>(itemId);
        if (item == null)
        {
            ctx.Tell(playerId, "That item seems to have vanished.");
            return;
        }

        // Calculate price in copper (Value * 2.0 for tavern markup)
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

        ctx.Act(playerId, "$N $vbuy $o.", targetId: PersonIn(ctx, "npcs/innkeeper.cs"), thing: bought, text: $"{FormatPrice(priceCopper)}",
            own: "$N $vpurchase $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/innkeeper.cs", $"Enjoy your {item.Name}!");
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

        ctx.Act(playerId, "$N $vsell $o.", targetId: PersonIn(ctx, "npcs/innkeeper.cs"), thing: sold, text: FormatPrice(sellPriceCopper),
            own: "$N $vsell $o for $s.", kind: HappeningKind.Item);
        SayAs(ctx, "npcs/innkeeper.cs", "Thanks! I'm sure someone will enjoy that.");
    }

    /// <summary>
    /// Calculate buy price in copper. Tavern uses 2x markup.
    /// </summary>
    private static int CalculatePriceCopper(int baseValueInSilver)
    {
        var baseCopper = baseValueInSilver * 100;
        var price = (int)(baseCopper * 2.0);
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
            if (objId.StartsWith("Rooms/tavern_storage", StringComparison.OrdinalIgnoreCase))
                return objId;
        }
        return null;
    }

    public void Respawn(IMudContext ctx)
    {
        // Called when stock is replenished
    }
}
