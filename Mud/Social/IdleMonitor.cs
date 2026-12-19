namespace JitRealm.Mud.Social;

/// <summary>
/// Marks players who have not typed anything for a while as away, as if they had typed <c>afk</c>.
/// </summary>
public static class IdleMonitor
{
    /// <summary>
    /// Marks each of <paramref name="playerIds"/> who has been without input for <paramref name="limit"/>,
    /// is not already away and is not in a fight. A limit of zero or less turns it off.
    /// </summary>
    /// <returns>The players who were marked.</returns>
    public static IReadOnlyList<string> Check(WorldState state, IEnumerable<string> playerIds, DateTimeOffset now, TimeSpan limit)
    {
        var marked = new List<string>();
        if (limit <= TimeSpan.Zero) return marked;

        foreach (var id in playerIds)
        {
            if (state.Activity.LastInput(id) is not { } last || now - last < limit) continue;
            if (state.Combat.IsInCombat(id)) continue;

            var store = state.CreateContext(id).State;
            if (AwayStatus.IsAway(store)) continue;

            AwayStatus.SetAutomatic(store, last);
            marked.Add(id);
        }

        return marked;
    }
}
