namespace JitRealm.Mud.Social;

/// <summary>
/// When each player last typed something, even an empty line. Kept in memory only: a player who has
/// no entry (not logged in, or the server just started) is never counted as idle.
/// </summary>
public sealed class PlayerActivity
{
    private readonly Dictionary<string, DateTimeOffset> _lastInput = new();

    public void Touch(string playerId, DateTimeOffset now) => _lastInput[playerId] = now;

    public DateTimeOffset? LastInput(string playerId) =>
        _lastInput.TryGetValue(playerId, out var at) ? at : null;

    public void Forget(string playerId) => _lastInput.Remove(playerId);
}
