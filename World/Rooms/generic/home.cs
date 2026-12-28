using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Generic wizard home room template.
/// Copy this file to World/Rooms/Homes/{letter}/{name}/home.cs for new wizards.
/// Customize the Name and Description for each wizard.
/// </summary>
public sealed class Home : IndoorRoomBase, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "...t.......t...",
        "...............",
        "B.............c",
        "B.....TT.......",
        "......a........",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        "...............",
        ".......@......p",
        "...............",
        ".......O.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['B'] = "bookshelf",
        ['T'] = "table",
        ['a'] = "chair",
        ['c'] = "chest",
        ['p'] = "plant",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['O'] = "out",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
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
        (7, 15, "n", "wall_wood", "wall_wood", "door"),
        (8, 15, "n", "wall_wood", "wall_wood", ""),
        (9, 15, "n", "wall_wood", "wall_wood", ""),
        (10, 15, "n", "wall_wood", "wall_wood", ""),
        (11, 15, "n", "wall_wood", "wall_wood", ""),
        (12, 15, "n", "wall_wood", "wall_wood", ""),
        (13, 15, "n", "wall_wood", "wall_wood", ""),
        (14, 15, "n", "wall_wood", "wall_wood", ""),
    };

    protected override string GetDefaultName() => "Wizard's Home";

    protected override string GetDefaultDescription() =>
        "A personal sanctuary for a wizard. " +
        "The room is sparsely furnished but comfortable, with a simple desk and chair. " +
        "Shelves await books and artifacts yet to be collected.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["bookshelf"] = "Empty shelves, waiting for books and artifacts yet to be collected.",
        ["chair"] = "A simple wooden chair, comfortable enough for long thought.",
        ["chest"] = "A plain chest for whatever a wizard does not want to carry.",
        ["plant"] = "A small green plant that nobody remembers watering, yet it thrives.",
        ["table"] = "A simple desk, clear except for a few ink stains.",
        ["torch"] = "A torch in an iron bracket that burns without seeming to grow shorter.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["out"] = "Rooms/start"
    };
}
