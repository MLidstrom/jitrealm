using System.Collections.Generic;
using JitRealm.Mud;
public sealed class SandyBeach : OutdoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".......U.......",
        "...............",
        ",p,,,,,,,,,,,p,",
        ",,,,,,,@,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,d,,,,,,,,,,",
        ",,,,,,,,,,s,,,,",
        "````,,,,```````",
        "```````````````",
        "```````````````",
        "```````````````",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_sand",
        ['.'] = "floor_grass",
        ['`'] = "floor_water",
        ['p'] = "plant",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['U'] = "up",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['d'] = "Items/driftwood_log.cs",
        ['s'] = "Items/seashell.cs",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_grass",
        ['b'] = "floor_sand",
        ['c'] = "floor_water",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaabaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "ccccbbbbccccccc",
        "ccccccccccccccc",
        "ccccccccccccccc",
        "ccccccccccccccc",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => [];

protected override string GetDefaultName() => "A Sandy Beach";
protected override string GetDefaultDescription() => "A wide sweep of pale sand slopes gently into the sea. Small waves curl and hiss along the shoreline, and the air is thick with salt and the cry of gulls.";
public override IReadOnlyList<string> Aliases => new[] { "beach", "sandy beach" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["plant"] = "Stiff dune grass, bent inland by the wind from the sea.",
["sand"] = "Fine and golden, dotted with tiny shells and the marks of footsteps.",
["waves"] = "Gentle white-crested waves roll in and slide back over the wet sand.",
["sea"] = "An endless grey-blue expanse stretching to the horizon.",
["gulls"] = "They wheel overhead, crying sharply against the wind.",
["shoreline"] = "The line where wet sand meets the water, strewn with seaweed and driftwood.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["up"] = "Rooms/sandy_path.cs",
};
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["Items/driftwood_log.cs"] = 1, ["Items/seashell.cs"] = 1 };
public void Respawn(IMudContext ctx) { }
}
