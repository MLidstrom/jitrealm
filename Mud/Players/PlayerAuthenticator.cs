namespace JitRealm.Mud.Players;

public enum LoginResult
{
    Success,

    /// <summary>
    /// Wrong name or wrong password. Callers must not say which.
    /// </summary>
    InvalidCredentials,

    /// <summary>
    /// The password was right but the player is banned.
    /// </summary>
    Banned,

    /// <summary>
    /// Too many recent failures from this source; the password was not even checked.
    /// </summary>
    Throttled
}

/// <summary>
/// The one place that decides whether a name and password may log in, for every way of connecting:
/// it checks the guessing limit, the credentials and the ban list, in that order.
/// </summary>
public sealed class PlayerAuthenticator
{
    private readonly PlayerAccountService _accounts;
    private readonly Func<BanManager?> _bans;
    private readonly LoginThrottle _throttle;

    public PlayerAuthenticator(PlayerAccountService accounts, Func<BanManager?> bans, LoginThrottle throttle)
    {
        _accounts = accounts;
        _bans = bans;
        _throttle = throttle;
    }

    /// <summary>
    /// True while logins from <paramref name="remoteAddress"/> are being refused.
    /// </summary>
    public bool IsThrottled(string? remoteAddress) =>
        remoteAddress is not null && _throttle.IsBlocked(remoteAddress);

    public async Task<LoginResult> AuthenticateAsync(string name, string password, string? remoteAddress)
    {
        if (IsThrottled(remoteAddress))
            return LoginResult.Throttled;

        // Never build a file path from something that is not a valid player name.
        if (PlayerAccountService.ValidatePlayerName(name) is not null)
        {
            if (remoteAddress is not null)
                _throttle.RecordFailure(remoteAddress);
            return LoginResult.InvalidCredentials;
        }

        // A banned player is told so only after proving who they are, so the ban list cannot be probed.
        if (!await _accounts.ValidateCredentialsAsync(name, password))
        {
            if (remoteAddress is not null)
                _throttle.RecordFailure(remoteAddress);
            return LoginResult.InvalidCredentials;
        }

        if (remoteAddress is not null)
            _throttle.RecordSuccess(remoteAddress);

        return _bans()?.IsBanned(name) == true ? LoginResult.Banned : LoginResult.Success;
    }
}
