namespace JitRealm.Mud.Social;

/// <summary>Who gets the welcome guide at login: players who have never played, once.</summary>
public static class Newcomer
{
    public const string WelcomedKey = "welcomed";

    /// <summary>
    /// True the first time it is asked for a player who has never finished a session (no saved play time).
    /// Everyone is marked as welcomed, so that players from before the guide existed are not shown it later.
    /// The play time of the session just begun is not counted: it is never saved before the player logs out.
    /// </summary>
    public static bool ShouldWelcome(IStateStore state)
    {
        if (state.Get<bool>(WelcomedKey)) return false;

        state.Set(WelcomedKey, true);
        return state.Get<long>("total_playtime") == 0;
    }
}
