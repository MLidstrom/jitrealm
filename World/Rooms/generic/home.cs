using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// Generic wizard home room template.
/// Copy this file to World/Rooms/Homes/{letter}/{name}/home.cs for new wizards.
/// Customize the Name and Description for each wizard.
/// </summary>
public sealed class Home : IndoorRoomBase, IHasFloorPlan
{
    // The scene of the graphical client. A desk, a chair and shelves waiting to be filled
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#..Y.......Y..#",
        "#K...........C#",
        "#K....TT......#",
        "#.....h.......#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#......@.....P#",
        "#.............#",
        "#######O#######",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_wood", ['.'] = "floor_wood", ['T'] = "table", ['h'] = "chair", ['K'] = "bookshelf", ['C'] = "chest", ['P'] = "plant", ['Y'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['O'] = "out" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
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
