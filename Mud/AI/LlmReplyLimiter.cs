namespace JitRealm.Mud.AI;

/// <summary>How many NPC replies one player can cause in a minute.</summary>
public sealed class LlmReplyLimiter
{
    private readonly Dictionary<string, Queue<DateTimeOffset>> _replies = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Replies per player and minute; 0 means no limit.</summary>
    public int PerMinute { get; set; } = 12;

    /// <summary>Counts one reply for the player, unless they have had their share.</summary>
    public bool TryUse(string player, DateTimeOffset now)
    {
        if (PerMinute <= 0)
            return true;

        if (!_replies.TryGetValue(player, out var times))
            _replies[player] = times = new Queue<DateTimeOffset>();

        while (times.Count > 0 && now - times.Peek() >= TimeSpan.FromMinutes(1))
            times.Dequeue();

        if (times.Count >= PerMinute)
            return false;

        times.Enqueue(now);
        return true;
    }
}
