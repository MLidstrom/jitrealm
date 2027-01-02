using JitRealm.Mud.Mailing;

namespace JitRealm.Mud.Players;

public enum LoginResult
{
    Success,

    /// <summary>
    /// Wrong address or wrong password. Callers must not say which.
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

/// <param name="PlayerName">Who it is, once <paramref name="Result"/> is Success or Banned.</param>
/// <param name="NeedsAddress">The player has no email address yet and must give one before playing.</param>
public sealed record LoginAttempt(LoginResult Result, string? PlayerName = null, bool NeedsAddress = false);

/// <summary>
/// The one place that decides whether an address and password may log in, for every way of connecting:
/// it checks the guessing limit, the credentials and the ban list, in that order. Players log in with
/// their email address; the name is accepted only for an account that has no address yet.
/// </summary>
public sealed class PlayerAuthenticator
{
    private readonly PlayerAccountService _accounts;
    private readonly Func<BanManager?> _bans;
    private readonly LoginThrottle _throttle;
    private readonly bool _addressRequired;

    // New accounts per address: after the limit (three by default) within an hour, no more until the hour is over.
    private readonly LoginThrottle _registrations;
    private readonly LoginThrottle _accountFailures;

    // "That name is taken" tells who plays here, so it cannot be asked without end
    private readonly LoginThrottle _takenNames = new(10, TimeSpan.FromHours(1), TimeSpan.FromHours(1));

    public PlayerAuthenticator(PlayerAccountService accounts, Func<BanManager?> bans, LoginThrottle throttle,
        Func<DateTimeOffset>? now = null, int registrationsPerHour = 3, bool addressRequired = false)
    {
        _addressRequired = addressRequired;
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
    public async Task<LoginAttempt> AuthenticateKeyAsync(string login, byte[] keyBlob, string? remoteAddress)
    {
        if (IsThrottled(remoteAddress))
            return new(LoginResult.Throttled);

        var account = KeyOf(login) is { } key ? await FindAsync(key) : null;
        if (account is null || !PlayerAccountService.KeysOf(account).Any(k => k.Matches(keyBlob)))
            return new(LoginResult.InvalidCredentials);

        // The address keeps its count of failures: logging in to an account of one's own
        // must not buy more guesses at the accounts of others
        return Admit(account);
    }

    private LoginAttempt Admit(PlayerAccountData account) =>
        new(_bans()?.IsBanned(account.Name) == true ? LoginResult.Banned : LoginResult.Success,
            account.Name, _addressRequired && account.Email is null);

    // What someone typed, the way failures are counted and accounts found. Null when it is neither an
    // address nor a name, so that no file path is ever built from anything else.
    private static string? KeyOf(string login) =>
        EmailAddress.Normalize(login) ?? (PlayerAccountService.ValidatePlayerName(login) is null ? login : null);

    private async Task<PlayerAccountData?> FindAsync(string key) =>
        key.Contains('@')
            ? await _accounts.FindByEmailAsync(key)
            : await _accounts.LoadPlayerDataAsync(key) is { Email: null } account ? account : null;

    /// <summary>How long a throttled login has to wait, for an address or for one account.</summary>
    public TimeSpan RetryAfter(string login, string? remoteAddress)
    {
        var account = _accountFailures.BlockedFor(KeyOf(login) ?? "");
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

    /// <param name="login">The email address, or the name of a player who has none.</param>
    public async Task<LoginAttempt> AuthenticateAsync(string login, string password, string? remoteAddress)
    {
        if (IsThrottled(remoteAddress))
            return new(LoginResult.Throttled);

        if (KeyOf(login) is not { } key)
        {
            if (remoteAddress is not null)
                _throttle.RecordFailure(Source(remoteAddress));
            return new(LoginResult.InvalidCredentials);
        }

        // A banned player is told so only after proving who they are, so the ban list cannot be probed.
        // Guessing from many addresses at one account is slowed down too. Key logins are not
        // affected, so nobody can lock out a player who uses a key.
        if (_accountFailures.IsBlocked(key))
            return new(LoginResult.Throttled);

        var account = await FindAsync(key);
        var valid = await _accounts.VerifyAsync(account, password);

        // Attempts that run at the same time were all let in above; once enough of them
        // have failed, the rest are refused even with the right password.
        if (IsThrottled(remoteAddress) || _accountFailures.IsBlocked(key))
            return new(LoginResult.Throttled);

        if (!valid)
        {
            _accountFailures.RecordFailure(key);
            if (remoteAddress is not null)
                _throttle.RecordFailure(Source(remoteAddress));
            return new(LoginResult.InvalidCredentials);
        }

        _accountFailures.RecordSuccess(key);
        return Admit(account!);
    }
}
