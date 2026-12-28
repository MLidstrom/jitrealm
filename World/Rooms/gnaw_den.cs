using System.Collections.Generic;
using JitRealm.Mud;
public sealed class GnawDen : IndoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "b.b...........b",
        "...............",
        "b.............b",
        "...............",
        "...............",
        "...............",
        ".......h.......",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "b......@......b",
        "...............",
        ".......S.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_dirt",
        ['b'] = "bones",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['S'] = "south",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['h'] = "npcs/hollow_gnawer.cs",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_dirt",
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

protected override string GetDefaultName() => "The Gnaw Den";
public override IReadOnlyList<string> Aliases => new[] { "den", "gnaw den" };
protected override string GetDefaultDescription() =>
"A cramped earthen chamber beneath the shrine, rank with the smell of old blood and wet fur. " +
"Bones are heaped against the walls and the floor is worn smooth by something that paces here. " +
"Cold air seeps up through a crack in the far corner.";
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
["bones"] = "Gnawed clean and split for the marrow, some of them far too large for any village animal.",
["walls"] = "Packed earth scored with deep claw marks, over and over, as if the thing counts the days.",
["crack"] = "A narrow crack in the floor, breathing cold air from somewhere deeper still.",
["heap"] = "A midden of chewed hides and splintered bone, with a dull glint of metal near the bottom.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["south"] = "Rooms/hollow_shrine.cs",
        ["down"] = "Rooms/sunken_reliquary.cs"
    };
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/hollow_gnawer.cs"] = 1 };
// The way down is not shown in the exit list: "go down" works for those who know (or find it)
public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "down" };
public void Respawn(IMudContext ctx) { }
}
