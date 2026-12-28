using System.Collections.Generic;
using JitRealm.Mud;

public sealed class Whisperwood : OutdoorRoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. Black earth under old oaks; the way north leads into the barrow
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "AAA::::N::::A,A",
        ",PA:::::::::,P,",
        "A,,:P:::::::,A,",
        "A,P:::::::P:,,,",
        ",A,:::::::::P,,",
        "A,,:::::::::,A,",
        "P,,:a:::::::,,,",
        "A,,:::::::::,,P",
        ",,A:::::::b:,,,",
        ",A,P::::::::,,A",
        ",,,::::::::P,,,",
        "A,,::::@::::,A,",
        ",P,:::::::::,P,",
        ",,A:::::::::,,A",
        ",,,::::S::::,,,",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_grass", [':'] = "floor_dirt", ['P'] = "plant", ['A'] = "tree"
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north", ['S'] = "south" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['a'] = "npcs/wolf.cs", ['b'] = "npcs/wolf.cs",
    };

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
