using System;
using System.Collections.Generic;
using JitRealm.Mud;

public sealed class Meadow : OutdoorRoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. North is up; open meadow with the path through it and a track to the farmhouse
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "AAAAAA,N,AAAAA,",
        ",A,,A,,:,,A,,A,",
        ",,,,,,,:,,,P,,,",
        ",,P,,,,:,,,,,,,",
        ",,,,,,,:,,,g,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        "W:::::::@,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,P,,:,,,,P,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,S,,,,,,,",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_grass", [':'] = "floor_dirt", ['P'] = "plant", ['A'] = "tree"
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north", ['S'] = "south", ['W'] = "west" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['g'] = "npcs/goblin.cs",
    };

    protected override string GetDefaultName() => "A Quiet Meadow";

    /// <summary>
    /// Room aliases for location matching in NPC plans.
    /// </summary>
    public override IReadOnlyList<string> Aliases => new[] { "meadow", "field", "farm", "crops", "farmland", "pasture" };

    protected override string GetDefaultDescription() => "Soft grass sways in a gentle breeze. The sky is a perfect ASCII-blue. " +
                                  "Wildflowers dot the meadow in patches of color. A modest farmhouse with a thatched roof " +
                                  "sits at the western edge of the meadow. To the north the dark line of Whisperwood begins.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["tree"] = "The first trees of Whisperwood, standing close and dark along the northern edge of the meadow.",
        // What the scene calls the things in the room
        ["plant"] = "A tuft of tough grass, taller than what grows around it.",
        ["grass"] = "The soft green grass reaches up to your knees, swaying gently in the breeze. " +
                    "It feels cool and damp beneath your feet.",
        ["sky"] = "The sky stretches endlessly above you, a perfect shade of ASCII-blue. " +
                  "Puffy white clouds drift lazily across it.",
        ["clouds"] = "Fluffy white clouds drift slowly across the blue expanse, " +
                     "occasionally casting shadows over the meadow below.",
        ["flowers"] = "Colorful wildflowers are scattered throughout the meadow - " +
                      "bright yellows, deep purples, and soft pinks create a natural tapestry.",
        ["wildflowers"] = "Colorful wildflowers are scattered throughout the meadow - " +
                          "bright yellows, deep purples, and soft pinks create a natural tapestry.",
        ["breeze"] = "A gentle breeze carries the sweet scent of grass and flowers. " +
                     "It feels refreshing against your skin.",
        ["farmhouse"] = "A cozy farmhouse with whitewashed walls and a thatched roof sits at the meadow's " +
                        "western edge. Smoke curls lazily from the chimney, and a small vegetable garden " +
                        "grows beside the door. This is Tom Greenfield's home."
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/start.cs",
        ["west"] = "Rooms/farmhouse.cs",
        ["north"] = "Rooms/whisperwood_edge.cs"
    };

    // ISpawner implementation - spawn one goblin in this room
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["npcs/goblin.cs"] = 1
    };

    public override void Reset(IMudContext ctx)
    {
        ctx.Say("The meadow rustles as creatures stir.");
    }

    public void Respawn(IMudContext ctx)
    {
        // Called by the driver to replenish spawns
        // The driver handles the actual spawning logic
        ctx.Emote("Something stirs in the tall grass...");
    }
}
