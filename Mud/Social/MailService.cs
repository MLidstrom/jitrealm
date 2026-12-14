using System.Text.Json;
using JitRealm.Mud.Players;

namespace JitRealm.Mud.Social;

public enum MailSendResult
{
    /// <summary>Stored, or silently dropped because the recipient ignores the sender.</summary>
    Sent,
    NoSuchPlayer,
    MailboxFull,
    TooSoon,
    EmptyText,
    /// <summary>A parcel that cannot be delivered (the recipient ignores the sender). Nothing is kept.</summary>
    Refused
}

/// <summary>
/// Letters between players, kept in the recipient's account file so they reach players who are logged out.
/// </summary>
public sealed class MailService
{
    public const int MaxLetters = 50;
    public const int MaxLength = 500;
    public const int MinSecondsBetween = 10;

    private readonly PlayerAccountService _accounts;
    private readonly object _lock = new();
    private readonly Dictionary<string, DateTime> _lastSent = new(StringComparer.OrdinalIgnoreCase);

    public MailService(PlayerAccountService accounts)
    {
        _accounts = accounts;
    }

    /// <summary>The recipient's name as the account has it, or null when there is no such player.</summary>
    public async Task<string?> FindPlayerAsync(string name) =>
        (await _accounts.LoadPlayerDataAsync(name))?.Name;

    public async Task<MailSendResult> SendAsync(string from, string to, string text, bool senderIsWizard = false,
        SavedItem? attachment = null, string? attachmentText = null)
    {
        var cleaned = PlayerProfile.Clean(text, MaxLength);
        if (cleaned is null) return MailSendResult.EmptyText;

        var recipient = await _accounts.LoadPlayerDataAsync(to);
        if (recipient is null) return MailSendResult.NoSuchPlayer;

        lock (_lock)
        {
            if (_lastSent.TryGetValue(from, out var last) && (DateTime.UtcNow - last).TotalSeconds < MinSecondsBetween)
                return MailSendResult.TooSoon;
            _lastSent[from] = DateTime.UtcNow;
        }

        // Someone who is ignored is not told: the letter is simply not kept
        if (!senderIsWizard && IgnoresSender(recipient, from))
            return attachment is null ? MailSendResult.Sent : MailSendResult.Refused;

        var full = false;
        await _accounts.UpdateAsync(recipient.Name, account =>
        {
            if (account.Mail.Count >= MaxLetters)
            {
                full = true;
                return;
            }
            account.Mail.Add(new MailMessage { From = from, SentAt = DateTimeOffset.UtcNow, Text = cleaned, Attachment = attachment, AttachmentText = attachmentText });
        });
        return full ? MailSendResult.MailboxFull : MailSendResult.Sent;
    }

    public async Task<IReadOnlyList<MailMessage>> InboxAsync(string name) =>
        (await _accounts.LoadPlayerDataAsync(name))?.Mail ?? new List<MailMessage>();

    public async Task<int> UnreadAsync(string name) => (await InboxAsync(name)).Count(m => !m.Read);

    /// <summary>Letter number <paramref name="number"/> (from 1) of the inbox, marked as read. Null when there is none.</summary>
    public async Task<MailMessage?> ReadAsync(string name, int number)
    {
        MailMessage? letter = null;
        await _accounts.UpdateAsync(name, account =>
        {
            if (number < 1 || number > account.Mail.Count) return;
            letter = account.Mail[number - 1];
            letter.Read = true;
        });
        return letter;
    }

    /// <summary>True when the letter has something attached that has not been taken.</summary>
    public async Task<bool> HasAttachmentAsync(string name, int number)
    {
        var inbox = await InboxAsync(name);
        return number >= 1 && number <= inbox.Count && inbox[number - 1].Attachment is not null;
    }

    /// <summary>Take what is attached to letter <paramref name="number"/> off the letter. Null when there is nothing.</summary>
    public async Task<SavedItem?> TakeAttachmentAsync(string name, int number)
    {
        SavedItem? item = null;
        await _accounts.UpdateAsync(name, account =>
        {
            if (number < 1 || number > account.Mail.Count) return;
            var letter = account.Mail[number - 1];
            item = letter.Attachment;
            letter.Attachment = null;
        });
        return item;
    }

    /// <summary>Put an attachment back on the letter, when it could not be handed over.</summary>
    public Task ReturnAttachmentAsync(string name, int number, SavedItem item) =>
        _accounts.UpdateAsync(name, account =>
        {
            if (number >= 1 && number <= account.Mail.Count) account.Mail[number - 1].Attachment = item;
        });

    public async Task<bool> DeleteAsync(string name, int number)
    {
        var deleted = false;
        await _accounts.UpdateAsync(name, account =>
        {
            if (number < 1 || number > account.Mail.Count) return;
            account.Mail.RemoveAt(number - 1);
            deleted = true;
        });
        return deleted;
    }

    private static bool IgnoresSender(PlayerAccountData recipient, string sender)
    {
        if (!recipient.State.TryGetValue(IgnoreList.Key, out var element)) return false;
        try
        {
            var ignored = element.Deserialize<List<string>>();
            return ignored?.Contains(sender.ToLowerInvariant()) == true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
