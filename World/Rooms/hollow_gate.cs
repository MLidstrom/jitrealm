using System.Collections.Generic;
using JitRealm.Mud;
public sealed class HollowGate : OutdoorRoomBase, IHasFloorPlan
{
    // The scene of the graphical client. The two standing stones where the ways meet; the hut to the north, the shrine to the east
    public IReadOnlyList<string> FloorPlan => new[]
    {
        ",,,,,,,N,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,P,,,,:,,,,P,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,,:,,,,,,,",
        ",,,,,,#:#,,,,,,",
        "W:::::::::::::E",
        ",,,,,,,,,,,,,,,",
        ",,,,,@,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,P,,,,,,,P,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
        ",,,,,,,,,,,,,,,",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        [','] = "floor_grass", [':'] = "floor_dirt", ['#'] = "wall_stone", ['P'] = "plant",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['W'] = "west", ['N'] = "north", ['E'] = "east" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start",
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
["west"] = "Rooms/start.cs",
["north"] = "Rooms/keeper_hut.cs",
["east"] = "Rooms/hollow_shrine.cs",
};
}
