using System.Collections.Generic;
using JitRealm.Mud;

public sealed class Whisperwood : OutdoorRoomBase, ISpawner
{
    protected override string GetDefaultName() => "Deep Whisperwood";
    public override IReadOnlyList<string> Aliases => new[] { "whisperwood", "forest" };

    protected override string GetDefaultDescription() =>
        "Old oaks close overhead until the light is green and dim. Paw prints cross the black " +
        "earth. To the north a grassy mound rises between the trunks, with a doorway of stone.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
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
