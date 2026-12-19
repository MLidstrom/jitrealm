namespace JitRealm.Mud.Commands;

/// <summary>
/// A question that waits for the wizard's yes or no, such as a build that does not fit the room map.
/// One per player, in memory, and it lapses after <see cref="Lifetime"/> or when the wizard has left the room.
/// </summary>
public sealed class PendingConfirmations
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(120);

    private sealed record Pending(string RoomId, Func<CommandContext, Task> Run, DateTime Expires);

    private readonly Dictionary<string, Pending> _byPlayer = new();

    /// <summary>Ask a question: <paramref name="run"/> is what "yes" does, in the room the player is in now.</summary>
    public void Ask(string playerId, string roomId, Func<CommandContext, Task> run, DateTime now) =>
        _byPlayer[playerId] = new Pending(roomId, run, now + Lifetime);

    /// <summary>The player's waiting answer, taken away, or null if there is none or it has lapsed.</summary>
    public (Func<CommandContext, Task> Run, string RoomId)? Take(string playerId, DateTime now)
    {
        if (!_byPlayer.Remove(playerId, out var pending) || pending.Expires < now)
            return null;
        return (pending.Run, pending.RoomId);
    }

    public bool Has(string playerId, DateTime now) =>
        _byPlayer.TryGetValue(playerId, out var pending) && pending.Expires >= now;

    public void Forget(string playerId) => _byPlayer.Remove(playerId);
}
