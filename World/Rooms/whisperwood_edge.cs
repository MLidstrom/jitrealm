using System.Collections.Generic;
using JitRealm.Mud;

public sealed class WhisperwoodEdge : OutdoorRoomBase
{
    protected override string GetDefaultName() => "The Edge of Whisperwood";
    public override IReadOnlyList<string> Aliases => new[] { "whisperwood edge", "forest edge", "woods" };

    protected override string GetDefaultDescription() =>
        "The meadow grass gives way to birches and then to darker trees. The leaves murmur " +
        "although there is no wind. A shepherd's torn cloak hangs from a branch. The path " +
        "leads north into the gloom.";

    public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
    {
        ["cloak"] = "Brown wool, torn by teeth. Something north of here is hungry.",
        ["leaves"] = "You could swear one of them said your name.",
    };

    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
    {
        ["south"] = "Rooms/meadow.cs",
        ["north"] = "Rooms/whisperwood.cs",
    };
}
