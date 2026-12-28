using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Millbrook Post Office - a cramped office run by Cornelius Inksworth.
/// Contains the village notice board. Letters are sent and read here (the mail command).
/// </summary>
public sealed class PostOffice : IndoorRoomBase, ISpawner, IPostOffice, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "t.............t",
        "...............",
        "B.........n.p..",
        "B.....b........",
        "a.....b........",
        "a.....b........",
        "......b........",
        "....f.b.....@.E",
        "c.....b........",
        "c.....b........",
        "d.....b........",
        "d.....b........",
        "..ee...........",
        "...............",
        "t.............t",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['.'] = "floor_wood",
        ['B'] = "bookshelf",
        ['a'] = "bookshelf",
        ['b'] = "bar",
        ['c'] = "bookshelf",
        ['d'] = "bookshelf",
        ['e'] = "chest",
        ['p'] = "plant",
        ['t'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['E'] = "east",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['f'] = "npcs/postmaster.cs",
        ['n'] = "Items/notice_board.cs",
    };

    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]
    {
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

    protected override string GetDefaultName() => "Millbrook Post Office";

    protected override string GetDefaultDescription() =>
        "A cramped office with a high wooden counter separating the public area from " +
        "towering shelves of pigeonholes stuffed with letters and parcels. Dust motes " +
        "drift through a single shaft of light from a grimy window. The smell of ink, " +
        "sealing wax, and old paper permeates everything. A brass bell sits on the " +
        "counter with a sign reading 'Ring for Service.'";

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["east"] = "Rooms/village_square.cs",
    };

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["chest"] = "A strongbox for parcels, bound in iron and stamped with the village seal.",
        ["plant"] = "A tired plant in a clay pot. Somebody has been watering it with cold tea.",
        ["torch"] = "A torch in an iron bracket, helping the grimy window along.",
        ["counter"] = "A high wooden counter worn smooth by countless elbows. A brass scale for " +
                      "weighing parcels sits at one end, alongside a stamp pad and an inkwell. " +
                      "Various official-looking forms are stacked in neat piles.",
        ["pigeonholes"] = "Rows of wooden compartments stuffed with letters, some yellowed with age. " +
                         "Each compartment is labeled with a name or address in faded ink. Some " +
                         "letters appear to have been waiting a very long time.",
        // What the scene calls the counter and the shelves
        ["bar"] = "A high wooden counter worn smooth by countless elbows. A brass scale for " +
                  "weighing parcels sits at one end, alongside a stamp pad and an inkwell. " +
                  "Various official-looking forms are stacked in neat piles.",
        ["bookshelf"] = "Rows of wooden compartments stuffed with letters, some yellowed with age. " +
                        "Each compartment is labeled with a name or address in faded ink. Some " +
                        "letters appear to have been waiting a very long time.",
        ["bell"] = "A small brass bell. The sign says 'Ring for Service' but it looks like it " +
                   "hasn't been polished in years. You suspect ringing it would bring a lengthy " +
                   "lecture about proper postal procedures.",
        ["window"] = "A grimy window letting in a single dusty shaft of light. The glass is thick " +
                     "and distorted with age, giving the view outside a watery appearance.",
        ["forms"] = "Stacks of official forms for various postal services: parcels, letters, " +
                    "registered mail, complaints, and several you don't recognize. Each form " +
                    "appears to require at least three signatures and a stamp.",
        ["letters"] = "Bundles of letters in various states - some fresh and crisp, others " +
                      "yellowed and forgotten. A few appear to be addressed to people who " +
                      "must have moved away years ago.",
    };

    /// <summary>
    /// Spawn the postmaster and notice board in this room.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/postmaster.cs"] = 1,
        ["Items/notice_board.cs"] = 1,
    };

    public void Respawn(IMudContext ctx)
    {
        // Called by driver
    }
}
