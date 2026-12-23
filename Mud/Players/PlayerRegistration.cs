using System.Collections.Concurrent;

namespace JitRealm.Mud.Players;

public enum RegistrationStatus
{
    Created,

    /// <summary>Too many new players from this address.</summary>
    Blocked,

    InvalidName,
    InvalidPassword,
    NameTaken,

    /// <summary>The server takes no new players.</summary>
    Closed
}

/// <param name="Account">The new account, when <paramref name="Status"/> is Created.</param>
/// <param name="Reason">What is wrong with the name or the password, in words for the player.</param>
public sealed record RegistrationResult(RegistrationStatus Status, PlayerAccountData? Account = null, string? Reason = null);

/// <summary>
/// The one place that creates a new player, for every way of connecting: the limit per address, the
/// rules for names and passwords, and that two who ask for a name at once do not both get it.
/// Safe to call from any thread.
/// </summary>
public sealed class PlayerRegistration
{
    private readonly PlayerAccountService _accounts;
    private readonly PlayerAuthenticator _authenticator;
    private readonly IEnumerable<string> _reserved;
    private readonly ConcurrentDictionary<string, bool> _claimed = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _addressLock = new();

    private readonly bool _open;

    public PlayerRegistration(PlayerAccountService accounts, PlayerAuthenticator authenticator, IEnumerable<string> reserved,
        bool open = true)
    {
        _open = open;
        _accounts = accounts;
        _authenticator = authenticator;
        _reserved = reserved;
    }

    public async Task<RegistrationResult> RegisterAsync(string name, string password, string? remoteAddress)
    {
        if (!_open)
            return new(RegistrationStatus.Closed);
        if (_authenticator.IsRegistrationBlocked(remoteAddress))
            return new(RegistrationStatus.Blocked);
        if (PlayerAccountService.ValidateNewPlayerName(name, _reserved) is { } nameError)
            return new(RegistrationStatus.InvalidName, Reason: nameError);
        if (PlayerAccountService.ValidatePassword(password) is { } passwordError)
            return new(RegistrationStatus.InvalidPassword, Reason: passwordError);

        if (!_claimed.TryAdd(name, true))
            return new(RegistrationStatus.NameTaken);

        try
        {
            if (await _accounts.PlayerExistsAsync(name))
            {
                _authenticator.RecordTakenName(remoteAddress);
                return new(RegistrationStatus.NameTaken);
            }

            // Checked and counted in one go, so that requests made at once cannot all pass
            lock (_addressLock)
            {
                if (_authenticator.IsRegistrationBlocked(remoteAddress))
                    return new(RegistrationStatus.Blocked);
                _authenticator.RecordRegistration(remoteAddress);
            }

            return new(RegistrationStatus.Created, await _accounts.CreateAccountAsync(name, password));
        }
        finally
        {
            // The file is there now, or was never written
            _claimed.TryRemove(name, out _);
        }
    }
}
