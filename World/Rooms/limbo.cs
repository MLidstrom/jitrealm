using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>Where dead monsters wait before they return. No way in or out on foot.</summary>
public sealed class Limbo : IndoorRoomBase, IQuietRoom
{
    protected override string GetDefaultName() => "Limbo";
    protected override string GetDefaultDescription() => "Grey nothing, and a few creatures waiting their turn.";
    public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
}
