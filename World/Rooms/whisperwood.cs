using System.Collections.Generic;
using JitRealm.Mud;

public sealed class Whisperwood : OutdoorRoomBase, ISpawner, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "ttt....N....t,t",
        ",pt.........,p,",
        "t,,.p.......,t,",
        "t,p.......p.,,,",
        ",t,.........p,,",
        "t,,.........,t,",
        "p,,.w.......,,,",
        "t,,.........,,p",
        ",,t.......a.,,,",
        ",t,p........,,t",
        ",,,........p,,,",
        "t,,....@....,t,",
        ",p,.........,p,",
        ",,t.........,,t",
        ",,,....S....,,,",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_grass",
        ['.'] = "floor_dirt",
        ['p'] = "plant",
        ['t'] = "tree",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
    {
        ['N'] = "north",
        ['S'] = "south",
    };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
        ['a'] = "npcs/wolf.cs",
        ['w'] = "npcs/wolf.cs",
    };

    public IReadOnlyDictionary<char, string> FloorMaterials => new Dictionary<char, string>
    {
        ['a'] = "floor_dirt",
        ['b'] = "floor_grass",
    };

    public IReadOnlyList<string> FloorPaint => new[]
    {
        "aaaaaaaaaaaaaba",
        "baaaaaaaaaaabab",
        "abbaaaaaaaaabab",
        "abaaaaaaaaaabbb",
        "babaaaaaaaaaabb",
        "abbaaaaaaaaabab",
        "abbaaaaaaaaabbb",
        "abbaaaaaaaaabba",
        "bbaaaaaaaaaabbb",
        "babaaaaaaaaabba",
        "bbbaaaaaaaaabbb",
        "abbaaaaaaaaabab",
        "babaaaaaaaaabab",
        "bbaaaaaaaaaabba",
        "bbbaaaaaaaaabbb",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => [];

    protected override string GetDefaultName() => "Deep Whisperwood";
    public override IReadOnlyList<string> Aliases => new[] { "whisperwood", "forest" };

    protected override string GetDefaultDescription() =>
        "Old oaks close overhead until the light is green and dim. Paw prints cross the black " +
        "earth. To the north a grassy mound rises between the trunks, with a doorway of stone.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["tree"] = "An old oak, broader than a man can reach around. Its crown shuts out the sky.",
        // What the scene calls the things in the room
        ["plant"] = "Pale ferns that make do with what little light comes down.",
        ["prints"] = "Wolf prints. At least two animals, and fresh.",
        ["mound"] = "A barrow, older than the village. The doorway stands open.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/whisperwood_edge.cs",
        ["north"] = "Rooms/old_barrow.cs",
    };

    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/wolf.cs"] = 2 };

    public void Respawn(IMudContext ctx) { }
}
