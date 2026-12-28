using System.Collections.Generic;
using JitRealm.Mud;
public sealed class KeeperHut : RoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".......fh.....p",
        "...............",
        "...............",
        "w.........cTT..",
        "...............",
        "...............",
        "B......d.......",
        "B..............",
        "..............a",
        "b.............a",
        "...............",
        "...............",
        ".......@.......",
        "...............",
        ".......S.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['B'] = "bed",
        ['T'] = "table",
        ['a'] = "bookshelf",
        ['b'] = "chest",
        ['c'] = "chair",
        ['f'] = "fireplace",
        ['p'] = "plant",
        ['w'] = "wardrobe",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['S'] = "south",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['d'] = "npcs/hollow_keeper.cs",
        ['h'] = "Items/hollow_tablet.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("fireplace", 7, 0, "s"),
        ("wardrobe", 0, 3, "e"),
        ("chair", 10, 3, "e"),
        ("bookshelf", 14, 8, "w"),
        ("chest", 0, 9, "e"),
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
        (0, 0, "n", "wall_stone", "wall_stone", ""),
        (0, 0, "w", "wall_stone", "wall_stone", ""),
        (1, 0, "n", "wall_stone", "wall_stone", ""),
        (2, 0, "n", "wall_stone", "wall_stone", ""),
        (3, 0, "n", "wall_stone", "wall_stone", ""),
        (4, 0, "n", "wall_stone", "wall_stone", ""),
        (5, 0, "n", "wall_stone", "wall_stone", ""),
        (6, 0, "n", "wall_stone", "wall_stone", ""),
        (7, 0, "n", "wall_stone", "wall_stone", ""),
        (8, 0, "n", "wall_stone", "wall_stone", ""),
        (9, 0, "n", "wall_stone", "wall_stone", ""),
        (10, 0, "n", "wall_stone", "wall_stone", ""),
        (11, 0, "n", "wall_stone", "wall_stone", ""),
        (12, 0, "n", "wall_stone", "wall_stone", ""),
        (13, 0, "n", "wall_stone", "wall_stone", ""),
        (14, 0, "n", "wall_stone", "wall_stone", ""),
        (15, 0, "w", "wall_stone", "wall_stone", ""),
        (0, 1, "w", "wall_stone", "wall_stone", ""),
        (15, 1, "w", "wall_stone", "wall_stone", ""),
        (0, 2, "w", "wall_stone", "wall_stone", ""),
        (15, 2, "w", "wall_stone", "wall_stone", ""),
        (0, 3, "w", "wall_stone", "wall_stone", ""),
        (15, 3, "w", "wall_stone", "wall_stone", ""),
        (0, 4, "w", "wall_stone", "wall_stone", ""),
        (15, 4, "w", "wall_stone", "wall_stone", ""),
        (0, 5, "w", "wall_stone", "wall_stone", ""),
        (15, 5, "w", "wall_stone", "wall_stone", ""),
        (0, 6, "w", "wall_stone", "wall_stone", ""),
        (15, 6, "w", "wall_stone", "wall_stone", ""),
        (0, 7, "w", "wall_stone", "wall_stone", ""),
        (15, 7, "w", "wall_stone", "wall_stone", ""),
        (0, 8, "w", "wall_stone", "wall_stone", ""),
        (15, 8, "w", "wall_stone", "wall_stone", ""),
        (0, 9, "w", "wall_stone", "wall_stone", ""),
        (15, 9, "w", "wall_stone", "wall_stone", ""),
        (0, 10, "w", "wall_stone", "wall_stone", ""),
        (15, 10, "w", "wall_stone", "wall_stone", ""),
        (0, 11, "w", "wall_stone", "wall_stone", ""),
        (15, 11, "w", "wall_stone", "wall_stone", ""),
        (0, 12, "w", "wall_stone", "wall_stone", ""),
        (15, 12, "w", "wall_stone", "wall_stone", ""),
        (0, 13, "w", "wall_stone", "wall_stone", ""),
        (15, 13, "w", "wall_stone", "wall_stone", ""),
        (0, 14, "w", "wall_stone", "wall_stone", ""),
        (15, 14, "w", "wall_stone", "wall_stone", ""),
        (0, 15, "n", "wall_stone", "wall_stone", ""),
        (1, 15, "n", "wall_stone", "wall_stone", ""),
        (2, 15, "n", "wall_stone", "wall_stone", ""),
        (3, 15, "n", "wall_stone", "wall_stone", ""),
        (4, 15, "n", "wall_stone", "wall_stone", ""),
        (5, 15, "n", "wall_stone", "wall_stone", ""),
        (6, 15, "n", "wall_stone", "wall_stone", ""),
        (7, 15, "n", "wall_stone", "wall_stone", "door"),
        (8, 15, "n", "wall_stone", "wall_stone", ""),
        (9, 15, "n", "wall_stone", "wall_stone", ""),
        (10, 15, "n", "wall_stone", "wall_stone", ""),
        (11, 15, "n", "wall_stone", "wall_stone", ""),
        (12, 15, "n", "wall_stone", "wall_stone", ""),
        (13, 15, "n", "wall_stone", "wall_stone", ""),
        (14, 15, "n", "wall_stone", "wall_stone", ""),
    };

protected override string GetDefaultName() => "The Keeper's Hut";
protected override string GetDefaultDescription() => "A low hut of turf and grey stone crouches against the slope, its roof grown over with moss. Inside, a single round room is warm with a peat fire that never quite goes out. Bunches of dried herbs hang from the rafters, a narrow cot stands against one wall, and a battered writing desk is covered in careful notes about the hollow. A tall, stooped figure in a patched grey cloak is always here, keeping watch over what sleeps beneath the hill.";
public override IReadOnlyList<string> Aliases => new[] { "keeper hut", "hut" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        ["bed"] = "A narrow cot with a folded woollen blanket, used rarely.",
        // What the scene calls the things in the room
        ["bookshelf"] = "Shelves of turf-stained books and rolled parchments, many of them about the hollow.",
        ["chair"] = "A plain chair drawn up to the writing desk, its seat worn pale.",
        ["chest"] = "A battered travelling chest, unopened for a long while.",
        ["fireplace"] = "A peat fire that burns low and steady, sweet-smelling and stubborn.",
        ["plant"] = "A pot of yarrow, grown indoors where the frost cannot reach it.",
        ["table"] = "A battered writing desk, covered in careful notes about the hollow.",
        ["wardrobe"] = "A narrow cupboard holding a spare grey cloak and little else.",
["peat fire"] = "It burns low and steady in a ring of stones, sweet-smelling and stubborn.",
["herbs"] = "Bundles of rosemary, yarrow and something darker, gathered from the meadow and hung to dry.",
["cot"] = "A narrow cot with a folded woollen blanket, used rarely.",
["desk"] = "Scraps of parchment covered in a neat hand: notes on the hollow, the stones and the thing in the cave.",
["notes"] = "One page reads: 'The gate was raised to keep it in, not out. The old blade was buried with the shrine's keeper. Do not let the gnawing one reach the reliquary.'",
["roof"] = "Turf and moss, so the hut looks like a hillock from a distance.",
["keeper"] = "An old hermit with pale eyes and a patient smile, who left the village years ago to watch the hollow.",
["cloak"] = "Patched grey wool, faded where a shoulder strap once rested.",
["tablet"] = "A slab of dark stone propped by the fire, its worn letters glowing faintly in the peat light.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["south"] = "Rooms/hollow_gate.cs",
};
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
{
["npcs/hollow_keeper.cs"] = 1,
["Items/hollow_tablet.cs"] = 1,
};
public void Respawn(IMudContext ctx) { }
}
