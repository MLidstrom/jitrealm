using System.Collections.Generic;
using JitRealm.Mud;

public sealed class OldBarrow : IndoorRoomBase, ISpawner
{
    protected override string GetDefaultName() => "The Old Barrow";
    public override IReadOnlyList<string> Aliases => new[] { "barrow", "old barrow", "tomb" };

    protected override string GetDefaultDescription() =>
        "A low chamber of fitted stone. Rusted shields line the walls and the air tastes of " +
        "iron. A stone seat stands at the far end. Daylight reaches only a few steps in.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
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
