using System.Collections.Generic;
using System.Text;
using JitRealm.Mud;
public sealed class HollowTablet : SignBase
{
public override string Name => "a mossy stone tablet";
public override string ReadableLabel => "stone tablet";
public override IReadOnlyList<string> Aliases => new[]
{
"tablet", "stone tablet", "mossy tablet", "stone"
};
public override string ReadableText
{
get
{
var sb = new StringBuilder();
sb.AppendLine("=== THE TABLET OF THE HOLLOW ===");
sb.AppendLine();
sb.AppendLine("Long ago this hill was a shrine of the Old Faith,");
sb.AppendLine("where pilgrims came to leave offerings of dew and bread.");
sb.AppendLine();
sb.AppendLine("When the gnawing things burrowed up from below, the last");
sb.AppendLine("keeper sealed the shrine and swore to watch it forever.");
sb.AppendLine("The sickle he left here drinks the pale dawn-dew and");
sb.AppendLine("strikes true against the hollow-born.");
sb.AppendLine();
sb.AppendLine("Beyond the den of the gnawer a hidden stair leads down to the Reliquary.");
sb.AppendLine("Let none descend who have not first stilled the gnawer.");
sb.AppendLine();
sb.AppendLine(" - carved by the Keepers of the Hollow");
return sb.ToString().TrimEnd();
}
}
}
