using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Tom's farmhouse - a cozy cottage where Tom lives with his wife Martha and children.
/// Connected to the meadow where he tends his crops.
/// </summary>
public sealed class Farmhouse : IndoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "t.....f.....w..",
        "b..............",
        "b..............",
        "b..............",
        ".....c..c......",
        "......TT.......",
        ".....c..c......",
        "............@.E",
        "...............",
        "...l...........",
        "...............",
        "...............",
        "..p....aa......",
        "...............",
        "t.............t",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['T'] = "table",
        ['a'] = "chest",
        ['b'] = "barrel",
        ['c'] = "chair",
        ['f'] = "fireplace",
        ['p'] = "plant",
        ['t'] = "torch_wall",
        ['w'] = "wardrobe",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['E'] = "east",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['l'] = "npcs/lily.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[]
    {
        ("rug", 6, 2, true),
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("fireplace", 6, 0, "s"),
        ("rug", 6, 2, "w"),
        ("chair", 5, 4, "e"),
        ("chair", 8, 4, "w"),
        ("chair", 5, 6, "e"),
        ("chair", 8, 6, "w"),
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
        (0, 7, "w", "wall_wood", "wall_wood", ""),
        (15, 7, "w", "wall_wood", "wall_wood", "door"),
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

    protected override string GetDefaultName() => "Tom's Farmhouse";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[]
    {
        "farmhouse", "farm house", "cottage", "home", "tom's home",
        "tom's farm", "greenfield farm", "farmer's home"
    };

    protected override string GetDefaultDescription() =>
        "A modest but well-kept farmhouse with whitewashed walls and a thatched roof. " +
        "The main room serves as kitchen, dining area, and living space all in one. " +
        "A worn wooden table sits in the center, surrounded by mismatched chairs. " +
        "The smell of bread and herbs fills the air. A stone hearth dominates one wall, " +
        "with cooking pots hanging nearby.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["barrel"] = "A barrel of flour or perhaps salted pork, with a flat stone on the lid to keep mice out.",
        ["chest"] = "A family chest, its lid polished by years of use as a bench.",
        ["plant"] = "A pot of herbs, kept within reach of the cook.",
        ["torch"] = "A torch in an iron bracket, lit when the daylight runs out.",
        ["wardrobe"] = "A tall wooden cupboard with a door that does not quite close. Folded linen shows inside.",
        ["table"] = "A sturdy oak table, worn smooth by years of family meals. " +
                    "A few breadcrumbs and a wooden bowl of apples sit on its surface.",
        ["hearth"] = "The stone hearth is the heart of the home. A small fire crackles, " +
                     "keeping a pot of stew warm. The mantle holds a few family keepsakes.",
        ["fire"] = "A modest fire burns in the hearth, casting warm light across the room.",
        ["chairs"] = "A collection of mismatched wooden chairs, each with its own character. " +
                     "One has a cushion, another a carved back - collected over the years.",
        ["fireplace"] = "The stone hearth is the heart of the home. A small fire crackles, " +
                        "keeping a pot of stew warm. The mantle holds a few family keepsakes.",
        ["chair"] = "A collection of mismatched wooden chairs, each with its own character. " +
                    "One has a cushion, another a carved back - collected over the years.",
        ["pots"] = "Cast iron cooking pots hang from hooks near the hearth, well-seasoned from use.",
        ["roof"] = "The thatched roof is thick and well-maintained, keeping out rain and cold.",
        ["walls"] = "The whitewashed walls are clean but show the wear of a lived-in home. " +
                    "A few dried herbs hang from wooden pegs."
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["east"] = "Rooms/meadow.cs"
    };

    // Tom's daughter lives here
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/lily.cs"] = 1
    };

    public void Respawn(IMudContext ctx)
    {
    }
}
