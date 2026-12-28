using System.Collections.Generic;
using JitRealm.Mud;
public sealed class SunkenReliquary : RoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. A small vault with the altar at the far end
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#.............#",
        "#.....TT......#",
        "#.............#",
        "#....s...l....#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#......@......#",
        "#.............#",
        "#######U#######",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_stone", ['.'] = "floor_stone", ['T'] = "table",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['U'] = "up" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['s'] = "Items/hollow_sickle.cs", ['l'] = "Items/beacon_lantern.cs",
    };

protected override string GetDefaultName() => "The Sunken Reliquary";
protected override string GetDefaultDescription() => "A small vaulted chamber that sank with the old shrine, its walls of fitted stone glistening with seepage. A broken stair climbs back up into the den, and the air here is cold and utterly silent, as though the room has waited a long time for someone to find it.";
public override IReadOnlyList<string> Aliases => new[] { "reliquary", "sunken reliquary", "vault" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
        // What the scene calls the things in the room
        ["table"] = "A low slab of dark stone, its top hollowed as if something precious once rested there.",
["walls"] = "Close-fitted blocks carved with spirals worn almost smooth by centuries of damp.",
["stair"] = "Cracked steps of wet stone, leading back up toward the den.",
["seepage"] = "Beads of water run down the stone and gather in a shallow channel cut around the floor.",
["altar"] = "A low slab of dark stone at the far end, its top hollowed as if something precious once rested there.",
["channel"] = "A narrow groove cut around the floor to carry water away, and along it a few old coins are lodged.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["up"] = "Rooms/gnaw_den.cs",
};
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
{
["Items/hollow_sickle.cs"] = 1,
["Items/beacon_lantern.cs"] = 1,
};
public void Respawn(IMudContext ctx) { }
}
