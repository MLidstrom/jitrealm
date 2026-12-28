using System.Collections.Generic;
using JitRealm.Mud;
public sealed class HollowShrine : OutdoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ".......N.......",
        ".......,.......",
        ".......,.......",
        "...,,,,,,,,,...",
        "...,_,,,,,_,...",
        "...,,,TT,,,,...",
        "...,,,,d,,,,...",
        "W,@,,,,,,,,,...",
        "...,,,,,,,,,...",
        "...,,,,,,,,,...",
        "...,_,,,,,_,...",
        "...,,,,,,,,,...",
        "...............",
        "...............",
        "...............",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_stone",
        ['.'] = "floor_grass",
        ['T'] = "table",
        ['_'] = "void",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['N'] = "north",
        ['W'] = "west",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['d'] = "Items/dawn_dew_flask.cs",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_grass",
        ['b'] = "floor_stone",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaaaaaaaaaa",
        "aaaaaaabaaaaaaa",
        "aaaaaaabaaaaaaa",
        "aaabbbbbbbbbaaa",
        "aaab bbbbb baaa",
        "aaabbbaabbbbaaa",
        "aaabbbbabbbbaaa",
        "ababbbbbbbbbaaa",
        "aaabbbbbbbbbaaa",
        "aaabbbbbbbbbaaa",
        "aaab bbbbb baaa",
        "aaabbbbbbbbbaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
        "aaaaaaaaaaaaaaa",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => new[]
    {
        (4, 4, "n", "wall_stone", "wall_stone", ""),
        (4, 4, "w", "wall_stone", "wall_stone", ""),
        (5, 4, "w", "wall_stone", "wall_stone", ""),
        (10, 4, "n", "wall_stone", "wall_stone", ""),
        (10, 4, "w", "wall_stone", "wall_stone", ""),
        (11, 4, "w", "wall_stone", "wall_stone", ""),
        (4, 5, "n", "wall_stone", "wall_stone", ""),
        (10, 5, "n", "wall_stone", "wall_stone", ""),
        (4, 10, "n", "wall_stone", "wall_stone", ""),
        (4, 10, "w", "wall_stone", "wall_stone", ""),
        (5, 10, "w", "wall_stone", "wall_stone", ""),
        (10, 10, "n", "wall_stone", "wall_stone", ""),
        (10, 10, "w", "wall_stone", "wall_stone", ""),
        (11, 10, "w", "wall_stone", "wall_stone", ""),
        (4, 11, "n", "wall_stone", "wall_stone", ""),
        (10, 11, "n", "wall_stone", "wall_stone", ""),
    };

protected override string GetDefaultName() => "The Hollow Shrine";
protected override string GetDefaultDescription() => "A ring of broken pillars stands on mossy flagstones in the bottom of the hollow. Most of the stones have fallen, but their carved faces still turn inward toward a low stone altar. A leaning slab beside the altar is covered in faded writing, and at the northern edge of the ring the flagstones break away into a dark cleft that breathes cold air. The shrine is very still, as if it is holding its breath.";
public override IReadOnlyList<string> Aliases => new[] { "shrine", "hollow shrine" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["table"] = "A block of dark stone, hollowed on top as if something once rested there.",
["pillars"] = "Grey stone pillars, snapped off at different heights. Their carvings show knotwork and watchful eyes.",
["flagstones"] = "Moss fills the cracks between the flags, and tiny pale flowers grow where no one walks.",
["altar"] = "A block of dark stone, hollowed on top as if something once rested there. A small flask sits in the hollow now, beaded with dew.",
["flask"] = "A little clay flask stoppered with wax, cool and full of pale, glimmering dew.",
["slab"] = "A leaning slab of slate covered in a cramped, faded hand.",
["writing"] = "The words are old but readable: 'Beneath the shrine the keeper sleeps with the old blade. The gnawing thing must not reach the reliquary.'",
["carvings"] = "Eyes and spirals, worn smooth by rain, all looking toward the altar.",
["flowers"] = "Pale, closed blossoms that seem to shrink from the touch.",
["cleft"] = "A narrow split in the earth, just wide enough to enter. Claw marks score its lip.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["west"] = "Rooms/hollow_gate.cs",
["north"] = "Rooms/gnaw_den.cs",
};
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["Items/dawn_dew_flask.cs"] = 1 };
public void Respawn(IMudContext ctx) { }
}
