using JitRealm.Mud.Players;

namespace JitRealm.Mud.Network.Web;

/// <summary>A browser that has logged in.</summary>
/// <param name="Key">The hash of its token: names the session without being able to open it.</param>
/// <param name="PasswordStamp">The account's password hash at login: a changed password ends the session.</param>
public sealed record WebLogin(string Key, string PlayerName, string PasswordStamp, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>
/// The logins behind the session cookies, in memory: a restart logs everyone out. Only the hash of a
/// token is kept. Safe to call from any thread.
/// </summary>
public sealed class WebSessionStore
{
    public const int MaxPerAccount = 5;

    private readonly object _lock = new();
    private readonly Dictionary<string, WebLogin> _logins = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _now;

    public WebSessionStore(Func<DateTimeOffset>? now = null) => _now = now ?? (() => DateTimeOffset.UtcNow);

    public int Count
    {
        get { lock (_lock) return _logins.Count; }
    }

    /// <summary>A new login. The token is returned here and nowhere else.</summary>
    public string Create(string playerName, string passwordStamp, TimeSpan lifetime)
    {
        var token = SecretToken.Create();
        var now = _now();
        var login = new WebLogin(SecretToken.HashOf(token), playerName, passwordStamp, now, now + lifetime);

        lock (_lock)
        {
            foreach (var expired in _logins.Values.Where(l => l.ExpiresAt <= now).ToList())
                _logins.Remove(expired.Key);

            // Room for this one: the oldest of the account's go
            var own = _logins.Values
                .Where(l => l.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(l => l.CreatedAt)
                .ToList();
            foreach (var old in own.Take(own.Count - (MaxPerAccount - 1)))
                _logins.Remove(old.Key);

            _logins[login.Key] = login;
        }

        return token;
    }

    public WebLogin? Find(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128)
            return null;

        var key = SecretToken.HashOf(token);
        lock (_lock)
        {
            if (!_logins.TryGetValue(key, out var login))
                return null;
            if (login.ExpiresAt > _now())
                return login;

            _logins.Remove(key);
            return null;
        }
    }

    public void Revoke(string key)
    {
        lock (_lock)
            _logins.Remove(key);
    }

    /// <summary>End every login of a player.</summary>
    public void RevokeAll(string playerName)
    {
        lock (_lock)
        {
            foreach (var login in _logins.Values.Where(l => l.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase)).ToList())
                _logins.Remove(login.Key);
        }
    }
}
