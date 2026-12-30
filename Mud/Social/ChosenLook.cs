namespace JitRealm.Mud.Social;

/// <summary>What players have chosen to look like. The command and the box in the browser both save it here.</summary>
public static class ChosenLook
{
    /// <summary>Set in the state of a player who did not want to choose, so that the browser does not ask again.</summary>
    public const string SkippedKey = "appearance_skipped";

    /// <summary>Whether the player has neither chosen nor said no to it.</summary>
    public static bool IsOpen(WorldState state, string playerId)
    {
        var own = state.CreateContext(playerId).State;
        return own.Get<string>(Appearance.StateKey) is null && !own.Get<bool>(SkippedKey);
    }

    public static void Skip(WorldState state, string playerId) => state.CreateContext(playerId).State.Set(SkippedKey, true);

    /// <summary>Saves a person who has every key. Returns a line for each change that something worn hides.</summary>
    public static IReadOnlyList<string> Save(WorldState state, string playerId, IReadOnlyDictionary<string, string> person)
    {
        var before = state.Looks.PersonOf(state.Objects?.Get<IMudObject>(playerId));
        state.CreateContext(playerId).State.Set(Appearance.StateKey, Appearance.Write(person));
        return state.Looks.WornBy(playerId)
            .Where(w => person.TryGetValue(w.Key, out var now) && now != before?[w.Key])
            .Select(w => $"Your {w.Key} shows when you take off {Names.For(w.Item, NameStyle.Definite)}.")
            .ToList();
    }
}
