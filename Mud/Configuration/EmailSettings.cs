namespace JitRealm.Mud.Configuration;

/// <summary>
/// The mail the game sends about accounts: confirm an address, a forgotten password.
/// The password belongs in the environment variable JITREALM_Email__Password, never in a file.
/// </summary>
public sealed class EmailSettings
{
    public const string File = "file";
    public const string Smtp = "smtp";

    /// <summary>
    /// "file" writes each mail to <see cref="OutboxDirectory"/> and sends nothing, which only works for
    /// a server used from its own machine. "smtp" sends them.
    /// </summary>
    public string Delivery { get; set; } = File;

    public string OutboxDirectory { get; set; } = "outbox";

    public string Host { get; set; } = "";

    /// <summary>A port that starts in clear text and turns to TLS (STARTTLS); without TLS nothing is sent.</summary>
    public int Port { get; set; } = 2587;

    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public string From { get; set; } = "jitrealm@gothiaai.se";

    public string FromName { get; set; } = "JitRealm";

    /// <summary>
    /// Where players reach the web client, such as https://play.example.com; the links in the mail start
    /// with it. Never taken from a request, whose host name anyone can choose. Empty: this machine.
    /// </summary>
    public string SiteUrl { get; set; } = "";

    /// <summary>Mail to one address in 24 hours; 0 = no limit.</summary>
    public int MaxPerAddressPerDay { get; set; } = 5;

    /// <summary>Mail asked for from one network address in 24 hours; 0 = no limit.</summary>
    public int MaxPerSourcePerDay { get; set; } = 20;

    /// <summary>All mail in 24 hours; 0 = no limit.</summary>
    public int MaxPerDay { get; set; } = 200;

    public bool UsesSmtp => Delivery.Equals(Smtp, StringComparison.OrdinalIgnoreCase);
}
