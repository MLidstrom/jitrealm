namespace JitRealm.Mud;

/// <summary>
/// Finds a living (or other object) by name or alias.
/// </summary>
public static class LivingFinder
{
    /// <summary>
    /// Find a living in a room.
    /// </summary>
    public static string? InRoom(WorldState state, string roomId, string search, string? excludeId = null) =>
        Find(state, state.Containers.GetContents(roomId), search,
            (id, obj) => id != excludeId && obj is ILiving, matchAliasInSearch: true);

    /// <summary>
    /// Find the best match among the candidates. Ranking: exact name or alias, then a name or alias
    /// containing the search text, then (if enabled) the search text containing an alias.
    /// </summary>
    /// <param name="matchAliasInSearch">
    /// Allow "the old barnaby" to match the alias "barnaby". Only suitable for narrow searches such as a room.
    /// </param>
    public static string? Find(
        WorldState state,
        IEnumerable<string> candidateIds,
        string search,
        Func<string, IMudObject, bool> filter,
        bool matchAliasInSearch = false)
    {
        if (state.Objects is null || string.IsNullOrWhiteSpace(search))
            return null;

        var candidates = new List<(string Id, IReadOnlyList<string> Names)>();
        foreach (var id in candidateIds)
        {
            var obj = state.Objects.Get<IMudObject>(id);
            if (obj is not null && filter(id, obj))
                candidates.Add((id, NamesOf(id, obj)));
        }

        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;

        return First(name => name.Equals(search, ignoreCase))
            ?? First(name => name.Contains(search, ignoreCase))
            ?? (matchAliasInSearch ? First(name => name.Length > 0 && search.Contains(name, ignoreCase)) : null);

        string? First(Func<string, bool> matches) =>
            candidates.FirstOrDefault(c => c.Names.Any(matches)).Id;
    }

    private static IReadOnlyList<string> NamesOf(string id, IMudObject obj)
    {
        var names = new List<string> { obj.Name };

        if (obj is ILiving living)
            names.AddRange(living.Aliases);

        // Player sessions can be addressed by the name in their ID
        if (id.StartsWith("session:", StringComparison.Ordinal))
            names.Add(id[(id.LastIndexOf(':') + 1)..]);

        return names;
    }
}
