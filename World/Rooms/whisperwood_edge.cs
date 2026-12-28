using System.Collections.Generic;
using JitRealm.Mud;

public sealed class WhisperwoodEdge : OutdoorRoomBase, IHasRoomDesign
{

    // The room as drawn in the room editor (tools/RoomEditor). North is up
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "tt.ttt.N.t.t.t.",
        ".pt....,..t.p..",
        "t..pt..,....t..",
        ".t.....,..pt...",
        "...t...,.......",
        "t.p....,.....p.",
        ".......,.....t.",
        "..t.p..,.......",
        "t......,...p...",
        ".......,.......",
        ".p.....@....t..",
        "t......,.....p.",
        ".......,.......",
        ".......,.......",
        ".......S.......",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_dirt",
        ['.'] = "floor_grass",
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
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbbbbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbabbbbbbb",
        "bbbbbbbbbbbbbbb",
    };

    public IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls => [];

    protected override string GetDefaultName() => "The Edge of Whisperwood";
    public override IReadOnlyList<string> Aliases => new[] { "whisperwood edge", "forest edge", "woods" };

    protected override string GetDefaultDescription() =>
        "The meadow grass gives way to birches and then to darker trees. The leaves murmur " +
        "although there is no wind. A shepherd's torn cloak hangs from a branch. The path " +
        "leads north into the gloom.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["tree"] = "Pale birches in front, and behind them darker trunks that let no light through.",
        // What the scene calls the things in the room
        ["plant"] = "Grass and bracken, thickening towards the trees.",
        ["cloak"] = "Brown wool, torn by teeth. Something north of here is hungry.",
        ["leaves"] = "You could swear one of them said your name.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/meadow.cs",
        ["north"] = "Rooms/whisperwood.cs",
    };
}
