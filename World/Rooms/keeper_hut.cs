using System.Collections.Generic;
using JitRealm.Mud;
public sealed class KeeperHut : RoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. One warm room: the peat fire to the north, the writing desk beside it
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#A.....Ft....P#",
        "#.............#",
        "#..........TT.#",
        "#..........h..#",
        "#.............#",
        "#B.....k......#",
        "#B............#",
        "#............K#",
        "#............K#",
        "#.............#",
        "#.............#",
        "#C.....@......#",
        "#.............#",
        "#######S#######",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_stone", ['.'] = "floor_wood", ['F'] = "fireplace", ['A'] = "wardrobe", ['T'] = "table", ['h'] = "chair", ['K'] = "bookshelf", ['C'] = "chest", ['P'] = "plant", ['B'] = "bed"
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['S'] = "south" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['k'] = "npcs/hollow_keeper.cs", ['t'] = "Items/hollow_tablet.cs",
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
