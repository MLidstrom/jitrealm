using System.Collections.Generic;
using JitRealm.Mud;

public sealed class OldBarrow : IndoorRoomBase, ISpawner, IHasFloorPlan
{
    // The scene of the graphical client. A low stone chamber with the seat at the far end
    public IReadOnlyList<string> FloorPlan => new[]
    {
        "###############",
        "#.............#",
        "#......h......#",
        "#......w......#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#.............#",
        "#......@......#",
        "#.............#",
        "#######S#######",
    };

    public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
    {
        ['#'] = "wall_stone", ['.'] = "floor_stone", ['h'] = "chair",
    };

    public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['S'] = "south" };

    public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>
    {
        ['@'] = "start", ['w'] = "npcs/barrow_wight.cs",
    };

    protected override string GetDefaultName() => "The Old Barrow";
    public override IReadOnlyList<string> Aliases => new[] { "barrow", "old barrow", "tomb" };

    protected override string GetDefaultDescription() =>
        "A low chamber of fitted stone. Rusted shields line the walls and the air tastes of " +
        "iron. A stone seat stands at the far end. Daylight reaches only a few steps in.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        // What the scene calls the things in the room
        ["chair"] = "A stone seat at the far end, cold and worn. A throne, if a barrow can be said to have one.",
        ["shields"] = "Each bears the same crowned stag, nearly eaten away by rust.",
        ["seat"] = "A throne, if a barrow can be said to have one.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/whisperwood.cs",
    };

    public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/barrow_wight.cs"] = 1 };

    public void Respawn(IMudContext ctx) { }
}
