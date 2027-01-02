using System.Text.Json;
using System.Text.Json.Serialization;

namespace JitRealm.Mud.Players;

/// <summary>
/// Data class for persistent player account storage.
/// Serialized to JSON in players/{first_letter}/{name}.json.
/// </summary>
public sealed class PlayerAccountData
{
    /// <summary>
    /// File format version for migration support.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Player's display name (case-preserved).
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The confirmed address the player logs in with, as <see cref="Mailing.EmailAddress"/> writes it. Null
    /// on accounts from before addresses, which log in with the name. For the owner's eyes only: never
    /// shown to players or wizards, given to the language model or logged. Changed only through
    /// <see cref="PlayerAccountService.SetEmailAsync"/>, which also keeps the index.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// "pbkdf2-sha256$iterations$base64hash". Older accounts hold a base64 SHA256 hash.
    /// </summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>
    /// Base64-encoded random salt (16 bytes).
    /// </summary>
    public string PasswordSalt { get; set; } = "";

    /// <summary>
    /// Public keys that may log in over SSH, one OpenSSH line each (see <see cref="SshPublicKey"/>).
    /// </summary>
    public List<string> SshPublicKeys { get; set; } = new();

    /// <summary>
    /// When the account was created.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// When the player last logged in.
    /// </summary>
    public DateTimeOffset LastLogin { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Whether this player has wizard privileges.
    /// </summary>
    public bool IsWizard { get; set; }

    /// <summary>
    /// Player state variables (HP, XP, Level, etc.) from IStateStore.
    /// </summary>
    public Dictionary<string, JsonElement> State { get; set; } = new();

    /// <summary>
    /// Last known location (room ID).
    /// </summary>
    public string? Location { get; set; }

    /// <summary>
    /// What the player carries. Null until first saved in this format.
    /// </summary>
    public List<SavedItem>? Items { get; set; }

    /// <summary>
    /// Version 1 files only: item IDs without their state. Read, then replaced by <see cref="Items"/>.
    /// </summary>
    public List<string> Inventory { get; set; } = new();

    /// <summary>
    /// Version 1 files only: slot name to item ID.
    /// </summary>
    public Dictionary<string, string> Equipment { get; set; } = new();

    /// <summary>
    /// Letters sent to this player, oldest first. Changed only through <c>MailService</c>.
    /// </summary>
    public List<MailMessage> Mail { get; set; } = new();

    /// <summary>What other players have said of this one (praise and warnings). Changed only through <c>ReputationService</c>.</summary>
    public List<ReputationMark> Marks { get; set; } = new();

    /// <summary>
    /// Wizard's current working directory (relative to World/).
    /// Only used for wizard accounts.
    /// </summary>
    public string? Cwd { get; set; }
}

/// <summary>A letter in a player's mailbox.</summary>
public sealed class MailMessage
{
    public string From { get; set; } = "";
    public DateTimeOffset SentAt { get; set; } = DateTimeOffset.UtcNow;
    public string Text { get; set; } = "";
    public bool Read { get; set; }

    /// <summary>An item or coins sent with the letter, until the recipient takes it. Null when there is none.</summary>
    public SavedItem? Attachment { get; set; }

    /// <summary>What the attachment is, as the sender saw it ("5 gold coins").</summary>
    public string? AttachmentText { get; set; }
}

/// <summary>One player's praise or warning of another.</summary>
public sealed class ReputationMark
{
    public string From { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public bool Praise { get; set; }
}
