using System.Collections.Generic;
using JitRealm.Mud;
public sealed class SandyPath : OutdoorRoomBase
{
protected override string GetDefaultName() => "A Sandy Path";
protected override string GetDefaultDescription() => "A narrow path of loose sand slopes down between tufts of dune grass. The ground grows softer with every step, and salt air drifts up from below.";
public override IReadOnlyList<string> Aliases => new[] { "path", "sandy path" };
public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
{
["sand"] = "Pale and fine, it trickles away underfoot.",
["dune grass"] = "Stiff green blades hold the shifting sand in place.",
["salt air"] = "A sharp, clean smell that promises the sea.",
};
public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
{
["up"] = "Rooms/start.cs",
["down"] = "Rooms/sandy_beach.cs",
};
}
