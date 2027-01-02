using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Mailing;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Players;

public enum EmailRequestStatus
{
    /// <summary>A mail is on its way. Said also when there was nobody to send it to, so that nobody can find out who plays.</summary>
    Sent,
    InvalidEmail,

    /// <summary>Too much mail to this address or asked for from here today.</summary>
    TooMany,

    /// <summary>This server cannot send mail.</summary>
    Unavailable
}

/// <param name="Id">Lets the page that asked ask for the mail again.</param>
public sealed record EmailRequest(EmailRequestStatus Status, string? Id = null, TimeSpan RetryAfter = default);

/// <summary>
/// The links that are mailed to the owner of an account: a forgotten password and a new address.
/// Safe to call from any thread.
/// </summary>
public sealed class AccountEmails(
    PlayerAccountService accounts, TicketStore tickets, EmailOutbox outbox, EmailQuota quota, AccountMail mail, bool available)
{
    public bool Available => available;

    internal TicketStore Tickets => tickets;
    internal EmailOutbox Outbox => outbox;
    internal AccountMail Mail => mail;

    /// <summary>
    /// Takes one mail to the address from the limits. Done before looking up who has the address, so
    /// that the limits tell nothing either. Null when it may be sent.
    /// </summary>
    internal EmailRequest? Refuse(string? address, string? remoteAddress)
    {
        if (!available)
            return new(EmailRequestStatus.Unavailable);
        if (address is null)
            return new(EmailRequestStatus.InvalidEmail);

        var wait = quota.TryTake(address, remoteAddress is null ? null : PlayerAuthenticator.Source(remoteAddress));
        return wait > TimeSpan.Zero ? new(EmailRequestStatus.TooMany, RetryAfter: wait) : null;
    }

    /// <summary>What a link is for, or null when it is used or too old.</summary>
    public Ticket? Find(string token) => tickets.Find(token);

    /// <summary>Mail a link for choosing a new password.</summary>
    public EmailRequest ForgotPassword(string email, string? remoteAddress)
    {
        var address = EmailAddress.Normalize(email);
        if (Refuse(address, remoteAddress) is { } refused)
            return refused;

        // Answered before looking, so that the time it takes does not tell whether there is an account
        _ = Task.Run(() => SendResetLinkAsync(address!));
        return new(EmailRequestStatus.Sent);
    }

    private async Task SendResetLinkAsync(string address)
    {
        try
        {
            if (await accounts.FindByEmailAsync(address) is not { } account)
                return;

            var (_, token) = tickets.Add(new Ticket
            {
                Kind = TicketKind.Password,
                Email = address,
                PlayerName = account.Name,
                PasswordStamp = account.PasswordHash
            });
            outbox.Post(mail.ResetPassword(address, account.Name, token));
        }
        catch (Exception ex)
        {
            Log.For("Accounts").LogError(ex, "A link for a new password could not be made");
        }
    }

    /// <summary>Use a link for a new password. Null when it is used, too old, or the password or address has changed since.</summary>
    public async Task<PlayerAccountData?> ResetPasswordAsync(string token, string password)
    {
        if (tickets.Find(token) is not { Kind: TicketKind.Password } ticket
            || await accounts.LoadPlayerDataAsync(ticket.PlayerName) is not { } account
            || account.PasswordHash != ticket.PasswordStamp || account.Email != ticket.Email
            || !tickets.Take(ticket))
            return null;

        await accounts.SetPasswordAsync(account.Name, password);
        tickets.Remove(t => t.Kind == TicketKind.Password && t.PlayerName == ticket.PlayerName);
        outbox.Post(mail.PasswordChanged(ticket.Email, account.Name));
        return await accounts.LoadPlayerDataAsync(account.Name);
    }

    /// <summary>Mail a link to a new address. The caller has checked the player's password.</summary>
    public async Task<EmailRequest> AskForAddressAsync(string playerName, string email, string? remoteAddress)
    {
        var address = EmailAddress.Normalize(email);
        if (Refuse(address, remoteAddress) is { } refused)
            return refused;

        var account = await accounts.LoadPlayerDataAsync(playerName)
            ?? throw new InvalidOperationException($"No player named '{playerName}'.");
        if (await accounts.FindByEmailAsync(address!) is not null)
        {
            outbox.Post(mail.AddressTaken(address!));
            return new(EmailRequestStatus.Sent);
        }

        // Only the latest wish counts
        tickets.Remove(t => t.Kind == TicketKind.Address && t.PlayerName == account.Name);
        var (_, token) = tickets.Add(new Ticket
        {
            Kind = TicketKind.Address,
            Email = address!,
            PlayerName = account.Name,
            PasswordStamp = account.PasswordHash
        });
        outbox.Post(mail.ConfirmAddress(address!, account.Name, token));
        return new(EmailRequestStatus.Sent);
    }

    /// <summary>
    /// Use a link to a new address. The caller has checked the player's password: a mistyped address
    /// belongs to a stranger, who must not get the account.
    /// </summary>
    public async Task<PlayerAccountData?> ConfirmAddressAsync(string token)
    {
        if (tickets.Find(token) is not { Kind: TicketKind.Address } ticket
            || await accounts.LoadPlayerDataAsync(ticket.PlayerName) is not { } account
            || account.PasswordHash != ticket.PasswordStamp
            || !tickets.Take(ticket)
            || !await accounts.SetEmailAsync(account.Name, ticket.Email))
            return null;

        if (account.Email is { } old)
            outbox.Post(mail.AddressChanged(old, account.Name));
        return await accounts.LoadPlayerDataAsync(account.Name);
    }
}
