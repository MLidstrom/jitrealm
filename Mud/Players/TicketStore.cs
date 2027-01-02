using System.Text.Json;
using System.Text.Json.Serialization;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Players;

[JsonConverter(typeof(JsonStringEnumConverter<TicketKind>))]
public enum TicketKind
{
    /// <summary>A new player who has not confirmed the address yet. Holds the name meanwhile.</summary>
    Register,

    /// <summary>An existing player's new address.</summary>
    Address,

    /// <summary>A forgotten password.</summary>
    Password
}

/// <summary>What a link in a mail stands for.</summary>
public sealed record Ticket
{
    /// <summary>Lets the page that asked for the mail ask for it again. Opens nothing.</summary>
    public string Id { get; init; } = "";
    public TicketKind Kind { get; init; }
    public string TokenHash { get; init; } = "";
    public string Email { get; init; } = "";
    public string PlayerName { get; init; } = "";

    /// <summary>The new player's password.</summary>
    public PasswordSecret? Password { get; init; }

    /// <summary>The account's password hash when the mail was asked for: a changed password makes the link worthless.</summary>
    public string? PasswordStamp { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>
/// The links that have been mailed and not used, in one file so that they survive a restart. Only the
/// hash of a link is kept. Those that have run out are cleared away. Safe to call from any thread.
/// </summary>
public sealed class TicketStore
{
    public static readonly TimeSpan ConfirmLifetime = TimeSpan.FromHours(24);
    public static readonly TimeSpan PasswordLifetime = TimeSpan.FromHours(1);

    private readonly string _path;
    private readonly Func<DateTimeOffset> _now;
    private readonly object _lock = new();
    private readonly List<Ticket> _tickets;

    public TicketStore(string path, Func<DateTimeOffset>? now = null)
    {
        _path = path;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _tickets = Read(path);
    }

    public int Count
    {
        get { lock (_lock) return Current().Count(); }
    }

    /// <summary>Keep a new ticket. The token is returned here and nowhere else.</summary>
    public (string Id, string Token) Add(Ticket ticket)
    {
        var token = SecretToken.Create();
        var lifetime = ticket.Kind == TicketKind.Password ? PasswordLifetime : ConfirmLifetime;
        var kept = ticket with { Id = SecretToken.Create(), TokenHash = SecretToken.HashOf(token), ExpiresAt = _now() + lifetime };
        Change(() => _tickets.Add(kept));
        return (kept.Id, token);
    }

    public Ticket? FindById(string id)
    {
        lock (_lock)
            return Current().FirstOrDefault(t => t.Id == id);
    }

    /// <summary>A new token in place of the old one, since the old one is not known. Null when the ticket is gone.</summary>
    public string? Renew(string id)
    {
        var token = SecretToken.Create();
        var found = false;
        Change(() =>
        {
            var at = _tickets.FindIndex(t => t.Id == id);
            if (at < 0)
                return;
            found = true;
            _tickets[at] = _tickets[at] with { TokenHash = SecretToken.HashOf(token), ExpiresAt = _now() + ConfirmLifetime };
        });
        return found ? token : null;
    }

    public Ticket? Find(string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128)
            return null;

        var hash = SecretToken.HashOf(token);
        lock (_lock)
            return Current().FirstOrDefault(t => t.TokenHash == hash);
    }

    /// <summary>Use up a ticket. False when someone else just did.</summary>
    public bool Take(Ticket ticket)
    {
        var taken = false;
        Change(() => taken = _tickets.RemoveAll(t => t.Id == ticket.Id) > 0);
        return taken;
    }

    public void Remove(Predicate<Ticket> which) => Change(() => _tickets.RemoveAll(which));

    /// <summary>Whether someone with another address is about to take the name.</summary>
    public bool HoldsName(string name, string exceptFor)
    {
        lock (_lock)
            return Current().Any(t => t.Kind == TicketKind.Register && t.Email != exceptFor
                && t.PlayerName.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<Ticket> Current()
    {
        var now = _now();
        return _tickets.Where(t => t.ExpiresAt > now);
    }

    private void Change(Action change)
    {
        lock (_lock)
        {
            var now = _now();
            _tickets.RemoveAll(t => t.ExpiresAt <= now);
            change();
            AtomicFile.WriteText(_path, JsonSerializer.Serialize(_tickets));
        }
    }

    private static List<Ticket> Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<Ticket>>(File.ReadAllText(path)) ?? [] : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Whoever waits for a mail has to ask again; the accounts are not touched
            Log.For("Accounts").LogError("The links that wait to be used could not be read ({Reason}); they no longer work", ex.GetType().Name);
            return [];
        }
    }
}
