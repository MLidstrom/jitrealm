namespace JitRealm.Mud.Social;

public enum FollowResult
{
    Ok,
    Self,
    Already,
    Cycle,
    TooMany
}

/// <summary>
/// Who follows whom. A follower goes through the same exit as the one they follow, when that one walks out
/// of the room they are both in. It lives in memory only, like a group: it ends with the server, and when
/// either of them logs out.
/// </summary>
public sealed class FollowService
{
    public const int MaxFollowers = 6;

    private readonly Dictionary<string, string> _leaderOf = new();

    public string? LeaderOf(string followerId) => _leaderOf.GetValueOrDefault(followerId);

    public IReadOnlyList<string> FollowersOf(string leaderId) =>
        _leaderOf.Where(p => p.Value == leaderId).Select(p => p.Key).ToList();

    /// <summary>Start following. Someone who follows another is moved over to the new leader.</summary>
    public FollowResult Start(string followerId, string leaderId)
    {
        if (followerId == leaderId) return FollowResult.Self;
        if (LeaderOf(followerId) == leaderId) return FollowResult.Already;

        // A leader who follows the follower, directly or through others, would make a circle
        for (var up = (string?)leaderId; up is not null; up = LeaderOf(up))
        {
            if (up == followerId) return FollowResult.Cycle;
        }

        if (FollowersOf(leaderId).Count >= MaxFollowers) return FollowResult.TooMany;

        _leaderOf[followerId] = leaderId;
        return FollowResult.Ok;
    }

    public bool Stop(string followerId) => _leaderOf.Remove(followerId);

    /// <summary>Everyone who follows the leader stops. The followers are returned, to be told.</summary>
    public IReadOnlyList<string> LoseAll(string leaderId)
    {
        var followers = FollowersOf(leaderId);
        foreach (var follower in followers)
            _leaderOf.Remove(follower);
        return followers;
    }

    /// <summary>One follower stops following the leader. False if they were not following.</summary>
    public bool Lose(string leaderId, string followerId) =>
        LeaderOf(followerId) == leaderId && _leaderOf.Remove(followerId);

    /// <summary>The player is gone: they follow no one and no one follows them.</summary>
    public void Forget(string playerId)
    {
        _leaderOf.Remove(playerId);
        LoseAll(playerId);
    }
}
