using System.Collections.Concurrent;
using JitRealm.Mud.Mailing;

namespace JitRealm.Mud.Players;

public enum RegistrationStatus
{
    /// <summary>
    /// A mail is on its way. Said also when the address already has a player; the mail then says so.
    /// </summary>
    Sent,

    /// <summary>Too many new players from this network address.</summary>
    Blocked,

    InvalidEmail,
    InvalidName,
    InvalidPassword,
    NameTaken,

    /// <summary>Too much mail to this address or asked for from here today.</summary>
    TooManyEmails,

    /// <summary>This server cannot send mail.</summary>
    Unavailable,

    /// <summary>The server takes no new players.</summary>
    Closed
}

/// <param name="Id">Lets the page that asked ask for the mail again, when <paramref name="Status"/> is Sent.</param>
/// <param name="Reason">What is wrong with the name or the password, in words for the player.</param>
public sealed record RegistrationResult(
    RegistrationStatus Status, string? Id = null, string? Reason = null, TimeSpan RetryAfter = default);

/// <summary>
/// The one place that creates a new player: the limit per network address, the rules for names and
/// passwords, and that two who ask for a name at once do not both get it. Nobody is created before the
/// link in the mail has been used; the name is kept for them until then. Safe to call from any thread.
/// </summary>
public sealed class PlayerRegistration(
    PlayerAccountService accounts, PlayerAuthenticator authenticator, AccountEmails emails,
    IEnumerable<string> reserved, bool open = true)
{
    private readonly ConcurrentDictionary<string, bool> _claimed = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _addressLock = new();

    public async Task<RegistrationResult> RegisterAsync(string email, string name, string password, string? remoteAddress)
    {
        if (!open)
            return new(RegistrationStatus.Closed);
        if (!emails.Available)
            return new(RegistrationStatus.Unavailable);
        if (authenticator.IsRegistrationBlocked(remoteAddress))
            return new(RegistrationStatus.Blocked);
        if (EmailAddress.Normalize(email) is not { } address)
            return new(RegistrationStatus.InvalidEmail);
        if (PlayerAccountService.ValidateNewPlayerName(name, reserved) is { } nameError)
            return new(RegistrationStatus.InvalidName, Reason: nameError);
        if (PlayerAccountService.ValidatePassword(password) is { } passwordError)
            return new(RegistrationStatus.InvalidPassword, Reason: passwordError);

        if (!_claimed.TryAdd(name, true))
            return new(RegistrationStatus.NameTaken);

        try
        {
            if (await accounts.PlayerExistsAsync(name) || emails.Tickets.HoldsName(name, exceptFor: address))
            {
                authenticator.RecordTakenName(remoteAddress);
                return new(RegistrationStatus.NameTaken);
            }

            // Checked and counted in one go, so that requests made at once cannot all pass
            lock (_addressLock)
            {
                if (authenticator.IsRegistrationBlocked(remoteAddress))
                    return new(RegistrationStatus.Blocked);
                authenticator.RecordRegistration(remoteAddress);
            }

            if (emails.Refuse(address, remoteAddress) is { } refused)
                return new(RegistrationStatus.TooManyEmails, RetryAfter: refused.RetryAfter);

            // The same work and the same kept name whether or not the address has a player: neither the
            // time it takes nor asking for the name again tells the two apart
            var secret = await PlayerAccountService.HashPasswordAsync(password);
            var (id, token) = emails.Tickets.Add(new Ticket
            {
                Kind = TicketKind.Register,
                Email = address,
                PlayerName = name,
                Password = secret
            });
            await SendAsync(address, name, token);
            return new(RegistrationStatus.Sent, id);
        }
        finally
        {
            // The ticket holds the name now, or nobody does
            _claimed.TryRemove(name, out _);
        }
    }

    /// <summary>Send the mail again, with a new link in place of the old one.</summary>
    public async Task<EmailRequest> ResendAsync(string id, string? remoteAddress)
    {
        if (!emails.Available)
            return new(EmailRequestStatus.Unavailable);
        if (emails.Tickets.FindById(id) is not { Kind: TicketKind.Register } ticket)
            return new(EmailRequestStatus.Sent);
        if (emails.Refuse(ticket.Email, remoteAddress) is { } refused)
            return refused;

        if (emails.Tickets.Renew(id) is { } token)
            await SendAsync(ticket.Email, ticket.PlayerName, token);
        return new(EmailRequestStatus.Sent, id);
    }

    // Whoever owns the address is told when it already has a player; the link is then given to nobody
    private async Task SendAsync(string address, string name, string token) =>
        emails.Outbox.Post(await accounts.FindByEmailAsync(address) is null
            ? emails.Mail.Confirm(address, name, token)
            : emails.Mail.AlreadyRegistered(address));

    /// <summary>Use the link in the mail. The new player, or null when the link is used or too old.</summary>
    public async Task<PlayerAccountData?> ConfirmAsync(string token)
    {
        if (emails.Tickets.Find(token) is not { Kind: TicketKind.Register, Password: { } password } ticket
            || !emails.Tickets.Take(ticket))
            return null;

        var account = await accounts.TryCreateAccountAsync(ticket.PlayerName, password, ticket.Email);

        // One player per address, so other tries with the same address have lost their meaning
        emails.Tickets.Remove(t => t.Kind == TicketKind.Register && t.Email == ticket.Email);
        return account;
    }
}
