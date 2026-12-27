using System.Collections.Generic;
using JitRealm.Mud;
public sealed class GnawDen : IndoorRoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. An earthen den; the way down is hidden and so is not drawn
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#oo..........o#",
        "#o...........o#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#......g......#",
        "#Y............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#o.....@.....o#",
        "#.............#",
        "#######S#######",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_stone", ['.'] = "floor_dirt", ['o'] = "barrel", ['Y'] = "torch_wall",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['S'] = "south" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['g'] = "npcs/hollow_gnawer.cs",
    };

protected override string GetDefaultName() => "The Gnaw Den";
public override IReadOnlyList<string> Aliases => new[] { "den", "gnaw den" };
protected override string GetDefaultDescription() =>
"A cramped earthen chamber beneath the shrine, rank with the smell of old blood and wet fur. " +
"Bones are heaped against the walls and the floor is worn smooth by something that paces here. " +
"Cold air seeps up through a crack in the far corner.";
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
["bones"] = "Gnawed clean and split for the marrow, some of them far too large for any village animal.",
["walls"] = "Packed earth scored with deep claw marks, over and over, as if the thing counts the days.",
["crack"] = "A narrow crack in the floor, breathing cold air from somewhere deeper still.",
["heap"] = "A midden of chewed hides and splintered bone, with a dull glint of metal near the bottom.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["south"] = "Rooms/hollow_shrine.cs",
        ["down"] = "Rooms/sunken_reliquary.cs"
    };
public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/hollow_gnawer.cs"] = 1 };
// The way down is not shown in the exit list: "go down" works for those who know (or find it)
public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "down" };
public void Respawn(IMudContext ctx) { }
}
