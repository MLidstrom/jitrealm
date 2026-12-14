namespace JitRealm.Mud.Social;

/// <summary>
/// The players someone has chosen not to hear from. Names are kept in lower case in the player's own state.
/// Wizards cannot be ignored, and only players can: NPCs are never filtered.
/// </summary>
public static class IgnoreList
{
    public const string Key = "ignored";

    public static IReadOnlyList<string> Get(IReadOnlyStateStore state) => NameList.Get(state, Key);

    public static bool Add(IStateStore state, string name) => NameList.Add(state, Key, name);

    public static bool Remove(IStateStore state, string name) => NameList.Remove(state, Key, name);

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
