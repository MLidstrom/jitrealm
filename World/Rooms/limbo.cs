using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>Where dead monsters wait before they return. No way in or out on foot.</summary>
public sealed class Limbo : IndoorRoomBase, IQuietRoom, IHasFloorPlan
{
    // A room nobody walks into has no scene today; the plan says how it looks. Grey nothing
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "###############",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_stone", ['.'] = "floor_stone",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>();

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>();

    protected override string GetDefaultName() => "Limbo";
    protected override string GetDefaultDescription() => "Grey nothing, and a few creatures waiting their turn.";
    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
}
