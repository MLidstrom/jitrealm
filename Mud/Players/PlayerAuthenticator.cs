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

    // New accounts per address: after the limit (three by default) within an hour, no more until the hour is over.
    private readonly LoginThrottle _registrations;
    private readonly LoginThrottle _accountFailures;

    // "That name is taken" tells who plays here, so it cannot be asked without end
    private readonly LoginThrottle _takenNames = new(10, TimeSpan.FromHours(1), TimeSpan.FromHours(1));

    public PlayerAuthenticator(PlayerAccountService accounts, Func<BanManager?> bans, LoginThrottle throttle,
        Func<DateTimeOffset>? now = null, int registrationsPerHour = 3)
    {
        _registrations = new LoginThrottle(Math.Max(1, registrationsPerHour), TimeSpan.FromHours(1), TimeSpan.FromHours(1));
        _accounts = accounts;
        _bans = bans;
        _accountFailures = new LoginThrottle(10, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(5), now);
        _throttle = throttle;
    }

    /// <summary>
    /// True while logins from <paramref name="remoteAddress"/> are being refused.
    /// </summary>
    public bool IsThrottled(string? remoteAddress) =>
        remoteAddress is not null && _throttle.IsBlocked(Source(remoteAddress));

    // Whoever has one IPv6 address has the whole /64 around it, so that is what is counted
    internal static string Source(string address)
    {
        if (!System.Net.IPAddress.TryParse(address, out var ip)
            || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
            return address;
        if (ip.IsIPv4MappedToIPv6)
            return ip.MapToIPv4().ToString();
        if (System.Net.IPAddress.IsLoopback(ip))
            return address;

        var bytes = ip.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new System.Net.IPAddress(bytes) + "/64";
    }

    /// <summary>
    /// Whether <paramref name="keyBlob"/> is one of the player's authorized keys. Proof of owning the
    /// key (the signature) is checked by the SSH server before this is asked. A key that is not
    /// authorized is not counted as a guess: public keys are not secrets and cannot be guessed.
    /// </summary>
    public async Task<LoginResult> AuthenticateKeyAsync(string name, byte[] keyBlob, string? remoteAddress)
    {
        if (IsThrottled(remoteAddress))
            return LoginResult.Throttled;

        if (PlayerAccountService.ValidatePlayerName(name) is not null)
            return LoginResult.InvalidCredentials;

        var keys = await _accounts.GetSshKeysAsync(name);
        if (!keys.Any(k => k.Matches(keyBlob)))
            return LoginResult.InvalidCredentials;

        // The address keeps its count of failures: logging in to an account of one's own
        // must not buy more guesses at the accounts of others
        return _bans()?.IsBanned(name) == true ? LoginResult.Banned : LoginResult.Success;
    }

    /// <summary>How long a throttled login has to wait, for an address or for one account.</summary>
    public TimeSpan RetryAfter(string name, string? remoteAddress)
    {
        var account = _accountFailures.BlockedFor(name);
        var address = remoteAddress is null ? TimeSpan.Zero : _throttle.BlockedFor(Source(remoteAddress));
        return account > address ? account : address;
    }

    public TimeSpan RegistrationRetryAfter(string? remoteAddress)
    {
        if (remoteAddress is null)
            return TimeSpan.Zero;

        var created = _registrations.BlockedFor(Source(remoteAddress));
        var asked = _takenNames.BlockedFor(Source(remoteAddress));
        return created > asked ? created : asked;
    }

    public bool IsRegistrationBlocked(string? remoteAddress) =>
        remoteAddress is not null
        && (_registrations.IsBlocked(Source(remoteAddress)) || _takenNames.IsBlocked(Source(remoteAddress)));

    public void RecordTakenName(string? remoteAddress)
    {
        if (remoteAddress is not null)
            _takenNames.RecordFailure(Source(remoteAddress));
    }

    public void RecordRegistration(string? remoteAddress)
    {
        if (remoteAddress is not null)
            _registrations.RecordFailure(Source(remoteAddress));
    }

    public async Task<LoginResult> AuthenticateAsync(string name, string password, string? remoteAddress)
    {
        if (IsThrottled(remoteAddress))
            return LoginResult.Throttled;

        // Never build a file path from something that is not a valid player name.
        if (PlayerAccountService.ValidatePlayerName(name) is not null)
        {
            if (remoteAddress is not null)
                _throttle.RecordFailure(Source(remoteAddress));
            return LoginResult.InvalidCredentials;
        }

        // A banned player is told so only after proving who they are, so the ban list cannot be probed.
        // Guessing from many addresses at one account is slowed down too. Key logins are not
        // affected, so nobody can lock out a player who uses a key.
        if (_accountFailures.IsBlocked(name))
            return LoginResult.Throttled;

        var valid = await _accounts.ValidateCredentialsAsync(name, password);

        // Attempts that run at the same time were all let in above; once enough of them
        // have failed, the rest are refused even with the right password.
        if (IsThrottled(remoteAddress) || _accountFailures.IsBlocked(name))
            return LoginResult.Throttled;

        if (!valid)
        {
            _accountFailures.RecordFailure(name);
            if (remoteAddress is not null)
                _throttle.RecordFailure(Source(remoteAddress));
            return LoginResult.InvalidCredentials;
        }

        _accountFailures.RecordSuccess(name);

        return _bans()?.IsBanned(name) == true ? LoginResult.Banned : LoginResult.Success;
    }
}
