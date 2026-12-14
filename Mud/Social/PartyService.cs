namespace JitRealm.Mud.Social;

/// <summary>A group of players who play together.</summary>
public sealed class Party
{
    public required string LeaderId { get; set; }
    public List<string> Members { get; } = new();
}

/// <summary>
/// Groups of players, kept in memory: a group ends when its members leave or log out, and with the server.
/// Used on the game loop thread only, like the rest of the world's registries.
/// </summary>
public sealed class PartyService
{
    public const int MaxMembers = 6;
    public const int InviteSeconds = 120;

    private readonly Dictionary<string, Party> _byPlayer = new();
    private readonly Dictionary<string, (string InviterId, DateTime Expires)> _invites = new();

    public Party? PartyOf(string playerId) => _byPlayer.GetValueOrDefault(playerId);

    /// <summary>The player's group mates, not counting the player. Empty when not in a group.</summary>
    public IReadOnlyList<string> MatesOf(string playerId) =>
        PartyOf(playerId)?.Members.Where(m => m != playerId).ToList() ?? new List<string>();

    public bool Invite(string inviterId, string inviteeId, DateTime now, out string? problem)
    {
        problem = null;
        if (inviterId == inviteeId) problem = "You cannot invite yourself.";
        else if (PartyOf(inviteeId) is not null) problem = PartyOf(inviteeId) == PartyOf(inviterId)
            ? "They are in your group already." : "They are in a group already.";
        else if (PartyOf(inviterId) is { } own && own.LeaderId != inviterId) problem = "Only the leader of the group can invite.";
        else if (PartyOf(inviterId) is { } full && full.Members.Count >= MaxMembers) problem = $"A group holds at most {MaxMembers} players.";

        if (problem is not null) return false;

        _invites[inviteeId] = (inviterId, now.AddSeconds(InviteSeconds));
        return true;
    }

    /// <summary>
    /// Join the group of whoever invited the player. The inviter's group is made now if there is none.
    /// Null for the reason when it worked.
    /// </summary>
    public string? Accept(string inviteeId, DateTime now, out Party? joined)
    {
        joined = null;
        if (!_invites.Remove(inviteeId, out var invite) || invite.Expires < now)
            return "You have no invitation to a group.";
        if (PartyOf(inviteeId) is not null)
            return "You are in a group already. Leave it first.";

        var party = PartyOf(invite.InviterId);
        if (party is null)
        {
            party = new Party { LeaderId = invite.InviterId };
            party.Members.Add(invite.InviterId);
            _byPlayer[invite.InviterId] = party;
        }

        if (party.Members.Count >= MaxMembers)
            return "That group is full.";

        party.Members.Add(inviteeId);
        _byPlayer[inviteeId] = party;
        joined = party;
        return null;
    }

    /// <summary>The inviter of a pending invitation that is declined, or null when there was none.</summary>
    public string? Decline(string inviteeId, DateTime now) =>
        _invites.Remove(inviteeId, out var invite) && invite.Expires >= now ? invite.InviterId : null;

    /// <summary>
    /// Take a player out of their group. The leader's place goes to the next member, and a group of one ends.
    /// Returns the group as it is left, or null if the player was in none.
    /// </summary>
    public Party? Leave(string playerId)
    {
        _invites.Remove(playerId);
        foreach (var key in _invites.Where(i => i.Value.InviterId == playerId).Select(i => i.Key).ToList())
            _invites.Remove(key);

        if (!_byPlayer.Remove(playerId, out var party)) return null;

        party.Members.Remove(playerId);
        if (party.Members.Count <= 1)
        {
            foreach (var last in party.Members) _byPlayer.Remove(last);
            party.Members.Clear();
        }
        else if (party.LeaderId == playerId)
        {
            party.LeaderId = party.Members[0];
        }
        return party;
    }
}
