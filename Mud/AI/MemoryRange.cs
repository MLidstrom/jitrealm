using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.AI;

internal static class MemoryRange
{
    /// <summary>
    /// The value if the database accepts it, otherwise the nearest that it does, with a warning
    /// naming what was wrong. World code decides these numbers, so a typo must not lose the row.
    /// </summary>
    public static int Limit(int value, int min, int max, string what, string npcId)
    {
        var limited = Math.Clamp(value, min, max);
        if (limited != value)
        {
            Log.For("Memory").LogWarning(
                "{What} {Value} for {NpcId} is outside {Min}-{Max}; stored as {Limited}",
                what, value, npcId, min, max, limited);
        }

        return limited;
    }
}
