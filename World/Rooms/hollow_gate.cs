using System.Collections.Generic;
using JitRealm.Mud;
public sealed class HollowGate : OutdoorRoomBase, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".......N.......",
        ".......,.......",
        ".......,.......",
        "..p....,....p..",
        ".......,.......",
        ".......,.......",
        "......_,_......",
        "W,,,,,,,,,,,,,E",
        "...............",
        ".....@.........",
        "...............",
        "...p.......p...",
        "...............",
        "...............",
        "...............",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_dirt",
        ['.'] = "floor_grass",
        ['_'] = "void",
        ['p'] = "plant",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['E'] = "east",
        ['N'] = "north",
        ['W'] = "west",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_dirt",
        ['b'] = "floor_grass",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "bbbbbbbbbbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbb a bbbbbb",
        "baaaaaaaaaaaaab",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbbbbbbbbb",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => new[]
    {
        (6, 6, "n", "wall_stone", "wall_stone", ""),
        (6, 6, "w", "wall_stone", "wall_stone", ""),
        (7, 6, "w", "wall_stone", "wall_stone", ""),
        (8, 6, "n", "wall_stone", "wall_stone", ""),
        (8, 6, "w", "wall_stone", "wall_stone", ""),
        (9, 6, "w", "wall_stone", "wall_stone", ""),
        (6, 7, "n", "wall_stone", "wall_stone", ""),
        (8, 7, "n", "wall_stone", "wall_stone", ""),
    };

protected override string GetDefaultName() => "The Hollow Gate";
protected override string GetDefaultDescription() => "Two moss-grown standing stones lean together into a crude arch, and beyond it the land sinks into a green hollow where the air is cool and very still. The grass here is unnaturally dark and pale flowers close their petals as you pass. A low keeper's hut squats to the north, and to the east a ring of broken pillars glimmers beside a dark cave mouth.";
public override IReadOnlyList<string> Aliases => new[] { "gate", "hollow gate", "arch" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["plant"] = "Grass of an unnaturally dark green. It does not stir with the wind.",
["standing stones"] = "Grey rock carved with spirals worn almost smooth, tilted together like old friends.",
["arch"] = "Cold to the touch even in the sun, and humming faintly when you listen.",
["flowers"] = "Pale hollow-bells that shut tight at the sound of footsteps.",
["pillars"] = "A ring of broken pillars, all that is left of a shrine that stood here before the village.",
["cave mouth"] = "A low dark opening ringed with claw-scratched stones; something lives down there.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["west"] = "Rooms/meadow.cs",
["north"] = "Rooms/keeper_hut.cs",
["east"] = "Rooms/hollow_shrine.cs",
};
}
