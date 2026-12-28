using System.Collections.Generic;
using JitRealm.Mud;
public sealed class SandyPath : OutdoorRoomBase, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".........U,....",
        ".........,,....",
        "...p.....,,....",
        "........,,.....",
        "........,,..p..",
        "........,,.....",
        ".......,,......",
        ".......@,......",
        "..p....,,......",
        "......,,...p...",
        "......,,.......",
        "......,,.......",
        ".p...,,..p.....",
        ".....,,........",
        ".....D,........",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_sand",
        ['.'] = "floor_grass",
        ['p'] = "plant",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['D'] = "down",
        ['U'] = "up",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_grass",
        ['b'] = "floor_sand",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaaaaabaaaa",
        "aaaaaaaaabbaaaa",
        "aaaaaaaaabbaaaa",
        "aaaaaaaabbaaaaa",
        "aaaaaaaabbaaaaa",
        "aaaaaaaabbaaaaa",
        "aaaaaaabbaaaaaa",
        "aaaaaaaabaaaaaa",
        "aaaaaaabbaaaaaa",
        "aaaaaabbaaaaaaa",
        "aaaaaabbaaaaaaa",
        "aaaaaabbaaaaaaa",
        "aaaaabbaaaaaaaa",
        "aaaaabbaaaaaaaa",
        "aaaaaabaaaaaaaa",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => [];

protected override string GetDefaultName() => "A Sandy Path";
protected override string GetDefaultDescription() => "A narrow path of loose sand slopes down between tufts of dune grass. The ground grows softer with every step, and salt air drifts up from below.";
public override IReadOnlyList<string> Aliases => new[] { "path", "sandy path" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["plant"] = "Stiff green blades hold the shifting sand in place.",
["sand"] = "Pale and fine, it trickles away underfoot.",
["dune grass"] = "Stiff green blades hold the shifting sand in place.",
["salt air"] = "A sharp, clean smell that promises the sea.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["up"] = "Rooms/start.cs",
["down"] = "Rooms/sandy_beach.cs",
};
}
