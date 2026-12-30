using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Millbrook Library - an old stone reading room on the northeast corner of the square, the room of the mockup
/// (docs/plan_graphical_client_2026-12-23.md, G7.0). Nobody keeps it: readers look after it themselves.
/// </summary>
public sealed class MillbrookLibrary : IndoorRoomBase, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".BBtaa.bbpc",
        "...........",
        "d..........",
        "d....e.....",
        "t...eTTe...",
        "f..........",
        "f..........",
        "...........",
        "...@.......",
        "gS.......p.",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_stone",
        ['B'] = "bookshelf",
        ['T'] = "table",
        ['a'] = "bookshelf",
        ['b'] = "bookshelf",
        ['c'] = "chest",
        ['d'] = "bookshelf",
        ['e'] = "chair",
        ['f'] = "bookshelf",
        ['g'] = "barrel",
        ['p'] = "plant",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['S'] = "southwest",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
    };

    public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[]
    {
        ("rug", 5, 5, false),
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
        ("torch_wall", 0, 4, "e"),
        ("chair", 4, 4, "e"),
        ("chair", 7, 4, "w"),
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_stone",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
        "aaaaaaaaaaa",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => new[]
    {
        (0, 0, "n", "wall_brick", "wall_brick", ""),
        (0, 0, "w", "wall_brick", "wall_brick", ""),
        (1, 0, "n", "wall_brick", "wall_brick", ""),
        (2, 0, "n", "wall_brick", "wall_brick", ""),
        (3, 0, "n", "wall_brick", "wall_brick", ""),
        (4, 0, "n", "wall_brick", "wall_brick", ""),
        (5, 0, "n", "wall_brick", "wall_brick", ""),
        (6, 0, "n", "wall_brick", "wall_brick", ""),
        (7, 0, "n", "wall_brick", "wall_brick", ""),
        (8, 0, "n", "wall_brick", "wall_brick", ""),
        (9, 0, "n", "wall_brick", "wall_brick", ""),
        (10, 0, "n", "wall_brick", "wall_brick", ""),
        (11, 0, "w", "wall_brick", "wall_brick", ""),
        (0, 1, "w", "wall_brick", "wall_brick", ""),
        (11, 1, "w", "wall_brick", "wall_brick", ""),
        (0, 2, "w", "wall_brick", "wall_brick", ""),
        (11, 2, "w", "wall_brick", "wall_brick", ""),
        (0, 3, "w", "wall_brick", "wall_brick", ""),
        (11, 3, "w", "wall_brick", "wall_brick", ""),
        (0, 4, "w", "wall_brick", "wall_brick", ""),
        (11, 4, "w", "wall_brick", "wall_brick", ""),
        (0, 5, "w", "wall_brick", "wall_brick", ""),
        (11, 5, "w", "wall_brick", "wall_brick", ""),
        (0, 6, "w", "wall_brick", "wall_brick", ""),
        (11, 6, "w", "wall_brick", "wall_brick", ""),
        (0, 7, "w", "wall_brick", "wall_brick", ""),
        (11, 7, "w", "wall_brick", "wall_brick", ""),
        (0, 8, "w", "wall_brick", "wall_brick", ""),
        (11, 8, "w", "wall_brick", "wall_brick", ""),
        (0, 9, "w", "wall_brick", "wall_brick", ""),
        (11, 9, "w", "wall_brick", "wall_brick", ""),
        (0, 10, "n", "wall_brick", "wall_brick", ""),
        (1, 10, "n", "wall_brick", "wall_brick", "door"),
        (2, 10, "n", "wall_brick", "wall_brick", ""),
        (3, 10, "n", "wall_brick", "wall_brick", ""),
        (4, 10, "n", "wall_brick", "wall_brick", ""),
        (5, 10, "n", "wall_brick", "wall_brick", ""),
        (6, 10, "n", "wall_brick", "wall_brick", ""),
        (7, 10, "n", "wall_brick", "wall_brick", ""),
        (8, 10, "n", "wall_brick", "wall_brick", ""),
        (9, 10, "n", "wall_brick", "wall_brick", ""),
        (10, 10, "n", "wall_brick", "wall_brick", ""),
    };

    protected override string GetDefaultName() => "Millbrook Library";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "library", "reading room", "books" };

    protected override string GetDefaultDescription() =>
        "A quiet reading room with a flagstone floor and walls of dark brick, older than " +
        "anything else on the square. Tall bookshelves line two of the walls, so full that " +
        "the shelves sag. Torches burn at a careful distance from the paper, and on the " +
        "table in the middle two candles stand beside a book that someone has left open. " +
        "Nobody keeps the library. A line painted on the door asks readers to " +
        "put things back where they found them.";

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["southwest"] = "Rooms/village_square.cs",
    };

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["bookshelf"] = "Parish rolls, almanacs, three different histories of the same bridge, and a whole " +
                        "shelf on the keeping of bees. The books stand in an order that must have made " +
                        "sense to somebody.",
        ["table"] = "A heavy oak table, its edge dented by elbows. Two candles burn down in their own " +
                    "wax beside an open book, and somebody has forgotten a mug.",
        ["chair"] = "A plain wooden chair with a seat worn to a shine. It creaks when somebody sits " +
                    "down, and in here that sounds very loud.",
        ["chest"] = "An iron-bound chest of loose pages waiting to be bound again. By the dust on the lid " +
                    "they have waited a while.",
        ["barrel"] = "A barrel of sand by the wall, for the day a torch falls. So far the only thing " +
                     "put out in it is a pipe.",
        ["plant"] = "A fern in a clay pot. It does well here, though nobody remembers watering it.",
        ["rug"] = "A woven rug, faded by many feet. It lies where one stops to look round for a free chair.",
        ["torch"] = "A torch in an iron bracket, set well clear of the shelves. The brick above it is black with soot.",
        ["books"] = "Leather, cloth and bare board. Some have lost their titles, and someone has written " +
                    "new ones on the spines from memory.",
        ["book"] = "It lies open at a drawing of Millbrook as it once was: a well, a mill, and four " +
                   "houses. In the margin someone has written: 'Where is the inn?'",
        ["candles"] = "Two stubs of tallow in a pool of wax. Whoever lit them cannot be far away.",
        ["mug"] = "A pewter mug, empty. It belongs at the Sleepy Dragon.",
        ["door"] = "An old oak door. On the inside someone has painted in neat white letters: 'Put " +
                   "things back where you found them.'",
        ["walls"] = "Dark, uneven brick, laid long before the rest of the square was built. What the " +
                    "house was at first, nobody in the village agrees on.",
        ["floor"] = "Flagstones, worn into a shallow path from the door to the table.",
    };
}
