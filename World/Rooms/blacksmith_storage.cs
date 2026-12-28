using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// The blacksmith's stockroom where finished goods await sale.
/// Items are spawned here via ISpawner and are available for purchase.
/// This room is not accessible to players directly.
/// </summary>
public sealed class BlacksmithStorage : IndoorRoomBase, ISpawner, IQuietRoom, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "w.....c.c.....w",
        "...............",
        "w.............w",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "b..............",
        "...............",
        "...............",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['b'] = "barrel",
        ['c'] = "chest",
        ['w'] = "wardrobe",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>();

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>();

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

    protected override string GetDefaultName() => "Smithy Stockroom";

    protected override string GetDefaultDescription() =>
        "A small back room filled with finished goods awaiting sale. " +
        "Weapons hang on wall racks and armor sits on wooden stands, " +
        "each piece gleaming with fresh oil.";

    // No exits - players shouldn't be able to enter this room
    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();

    /// <summary>
    /// Items to spawn in storage. The driver handles the actual spawning.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["Items/iron_sword.cs"] = 2,
        ["Items/iron_shield.cs"] = 1,
        ["Items/iron_helm.cs"] = 1,
        ["Items/leather_vest.cs"] = 1,
    };

    public void Respawn(IMudContext ctx)
    {
        // Called by driver to replenish stock
    }
}
