using System.Collections.Generic;
using JitRealm.Mud;
public sealed class SunkenReliquary : RoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "...............",
        "...............",
        "......TT.......",
        "...............",
        ".....h...b.....",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        ".......@.......",
        "...............",
        ".......U.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_stone",
        ['T'] = "table",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['U'] = "up",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['b'] = "Items/beacon_lantern.cs",
        ['h'] = "Items/hollow_sickle.cs",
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

protected override string GetDefaultName() => "The Sunken Reliquary";
protected override string GetDefaultDescription() => "A small vaulted chamber that sank with the old shrine, its walls of fitted stone glistening with seepage. A broken stair climbs back up into the den, and the air here is cold and utterly silent, as though the room has waited a long time for someone to find it.";
public override IReadOnlyList<string> Aliases => new[] { "reliquary", "sunken reliquary", "vault" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["table"] = "A low slab of dark stone, its top hollowed as if something precious once rested there.",
["walls"] = "Close-fitted blocks carved with spirals worn almost smooth by centuries of damp.",
["stair"] = "Cracked steps of wet stone, leading back up toward the den.",
["seepage"] = "Beads of water run down the stone and gather in a shallow channel cut around the floor.",
["altar"] = "A low slab of dark stone at the far end, its top hollowed as if something precious once rested there.",
["channel"] = "A narrow groove cut around the floor to carry water away, and along it a few old coins are lodged.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["up"] = "Rooms/gnaw_den.cs",
};
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
{
["Items/hollow_sickle.cs"] = 1,
["Items/beacon_lantern.cs"] = 1,
};
public void Respawn(IMudContext ctx) { }
}
