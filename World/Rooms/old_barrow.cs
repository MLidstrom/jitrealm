using System.Collections.Generic;
using JitRealm.Mud;

public sealed class OldBarrow : IndoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "...............",
        "...............",
        ".......c.......",
        ".......b.......",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        ".......@.......",
        "...............",
        ".......S.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_stone",
        ['c'] = "chair",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['S'] = "south",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['b'] = "npcs/barrow_wight.cs",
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

    protected override string GetDefaultName() => "The Old Barrow";
    public override IReadOnlyList<string> Aliases => new[] { "barrow", "old barrow", "tomb" };

    protected override string GetDefaultDescription() =>
        "A low chamber of fitted stone. Rusted shields line the walls and the air tastes of " +
        "iron. A stone seat stands at the far end. Daylight reaches only a few steps in.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["chair"] = "A stone seat at the far end, cold and worn. A throne, if a barrow can be said to have one.",
        ["shields"] = "Each bears the same crowned stag, nearly eaten away by rust.",
        ["seat"] = "A throne, if a barrow can be said to have one.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/whisperwood.cs",
    };

    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/barrow_wight.cs"] = 1 };

    public void Respawn(IMudContext ctx) { }
}
