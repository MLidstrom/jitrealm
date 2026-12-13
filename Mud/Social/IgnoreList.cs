namespace JitRealm.Mud.Social;

/// <summary>
/// The players someone has chosen not to hear from. Names are kept in lower case in the player's own state.
/// Wizards cannot be ignored, and only players can: NPCs are never filtered.
/// </summary>
public static class IgnoreList
{
    public const string Key = "ignored";
    public const int MaxEntries = 100;

    public static IReadOnlyList<string> Get(IReadOnlyStateStore state) =>
        state.Get<List<string>>(Key) ?? new List<string>();

    public static bool Add(IStateStore state, string name)
    {
        var list = Get(state).ToList();
        var key = name.ToLowerInvariant();
        if (list.Contains(key) || list.Count >= MaxEntries) return false;
        list.Add(key);
        state.Set(Key, list);
        return true;
    }

    public static bool Remove(IStateStore state, string name)
    {
        var list = Get(state).ToList();
        if (list.RemoveAll(n => n == name.ToLowerInvariant()) == 0) return false;
        if (list.Count == 0) state.Remove(Key);
        else state.Set(Key, list);
        return true;
    }

    /// <summary>Whether the recipient has asked not to hear from the sender.</summary>
    public static bool Blocks(WorldState state, string? recipientId, string? senderId)
    {
        if (recipientId is null || senderId is null || recipientId == senderId) return false;
        if (state.Objects?.Get<IPlayer>(senderId) is not { } sender) return false;
        if (state.Sessions.GetByPlayerId(senderId)?.IsWizard == true) return false;

        var ignored = Get(state.CreateContext(recipientId).State);
        return ignored.Count > 0 && ignored.Contains(sender.PlayerName.ToLowerInvariant());
    }
}
