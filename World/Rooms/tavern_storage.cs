using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// The Sleepy Dragon's cellar where food and drinks are stored.
/// Items are spawned here via ISpawner and are available for purchase.
/// This room is not accessible to players directly.
/// </summary>
public sealed class TavernStorage : IndoorRoomBase, ISpawner, IQuietRoom, IHasFloorPlan
{
    // A room nobody walks into has no scene today; the plan says how it looks. Barrels along the walls
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#o....K......o#",
        "#o....K......o#",
        "#o...........o#",
        "#o...........o#",
        "#o...........o#",
        "#o...........o#",
        "#o...........o#",
        "#o...........o#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "###############",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_wood", ['.'] = "floor_wood", ['o'] = "barrel", ['K'] = "bookshelf",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>();

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>();

    protected override string GetDefaultName() => "Tavern Cellar";

    protected override string GetDefaultDescription() =>
        "A cool, dark cellar beneath the tavern. Barrels of ale line the walls " +
        "and shelves hold preserved foods. The smell of yeast and smoked meat fills the air.";

    // No exits - players shouldn't be able to enter this room
    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();

    /// <summary>
    /// Items to spawn in storage. The driver handles the actual spawning.
    /// </summary>
    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int>
    {
        ["Items/ale_mug.cs"] = 5,
        ["Items/bread_loaf.cs"] = 5,
        ["Items/meat_pie.cs"] = 3,
    };

    public void Respawn(IMudContext ctx)
    {
        // Called by driver to replenish stock
    }
}
