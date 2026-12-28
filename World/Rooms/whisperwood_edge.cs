using System.Collections.Generic;
using JitRealm.Mud;

public sealed class WhisperwoodEdge : OutdoorRoomBase, IHasFloorPlan
{
    // The scene of the graphical client. Meadow grass gives way to trees, thicker towards the north
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "AA,AAA,N,A,A,A,",
        ",PA,,,,:,,A,P,,",
        "A,,PA,,:,,,,A,,",
        ",A,,,,,:,,PA,,,",
        ",,,A,,,:,,,,,,,",
        "A,P,,,,:,,,,,P,",
        ",,,,,,,:,,,,,A,",
        ",,A,P,,:,,,,,,,",
        "A,,,,,,:,,,P,,,",
        ",,,,,,,:,,,,,,,",
        ",P,,,,,@,,,,A,,",
        "A,,,,,,:,,,,,P,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,S,,,,,,,",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_grass", [':'] = "floor_dirt", ['P'] = "plant", ['A'] = "tree"
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north", ['S'] = "south" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
    };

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
