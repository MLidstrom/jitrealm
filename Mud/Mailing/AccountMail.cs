using System.Net;

namespace JitRealm.Mud.Mailing;

/// <summary>What the mail about accounts says. A player's name is letters and digits only, so nobody can put words in it.</summary>
public sealed class AccountMail(string siteUrl)
{
    private readonly string _site = siteUrl.TrimEnd('/');

    /// <summary>After the # and not in a query, so that the secret is in no server's log.</summary>
    private string Link(string page, string token) => $"{_site}/{page}#{token}";

    public EmailMessage Confirm(string to, string player, string token) => Compose("confirm", to,
        "Confirm your email address",
        [$"You are about to create the player {player} in JitRealm. Confirm that this is your email address to start playing.",
         "The link works once, for 24 hours. If you did not ask for this, ignore this mail and nothing happens."],
        "Confirm my address", Link("confirm", token));

    public EmailMessage AlreadyRegistered(string to) => Compose("already-registered", to,
        "You already have a JitRealm account",
        ["Someone, probably you, tried to create a JitRealm account with this email address. There already is one, so no new account was made.",
         "Log in with this address. If you have forgotten your password, choose \"Forgot your password?\" on the same page."],
        "Go to JitRealm", _site + "/");

    public EmailMessage ConfirmAddress(string to, string player, string token) => Compose("confirm-address", to,
        "Confirm your email address",
        [$"The player {player} in JitRealm wants to use this email address. Confirm it, and then log in with it.",
         "The link works once, for 24 hours. You will be asked for your JitRealm password. If you did not ask for this, ignore this mail and nothing happens."],
        "Confirm my address", Link("confirm", token));

    public EmailMessage AddressTaken(string to) => Compose("address-taken", to,
        "This address already has a JitRealm account",
        ["Someone, probably you, asked to use this email address for a player in JitRealm. It already belongs to another player, and an address can only have one, so nothing was changed."],
        "Go to JitRealm", _site + "/");

    public EmailMessage AddressChanged(string to, string player) => Compose("address-changed", to,
        "Your JitRealm email address was changed",
        [$"The player {player} now uses another email address, and this one no longer logs in.",
         "If this was not you, someone knows your password. Contact whoever runs the server."],
        "Go to JitRealm", _site + "/");

    public EmailMessage ResetPassword(string to, string player, string token) => Compose("reset-password", to,
        "Choose a new JitRealm password",
        [$"Someone, probably you, asked for a new password for the player {player}.",
         "The link works once, for one hour. If you did not ask for this, ignore this mail: your password stays as it is."],
        "Choose a new password", Link("reset", token));

    public EmailMessage PasswordChanged(string to, string player) => Compose("password-changed", to,
        "Your JitRealm password was changed",
        [$"The password of the player {player} was changed through a link sent to this address, and everyone who was logged in has been logged out.",
         "If this was not you, choose a new password at once, and check who can read your mail."],
        "Go to JitRealm", _site + "/");

    private static EmailMessage Compose(string kind, string to, string subject, string[] paragraphs, string button, string link)
    {
        var text = string.Join("\n\n", [paragraphs[0], $"{button}:\n{link}", .. paragraphs[1..]]) + "\n\nJitRealm\n";
        var url = WebUtility.HtmlEncode(link);
        string P(string words) => $"<p style=\"margin:0 0 16px\">{WebUtility.HtmlEncode(words)}</p>";
        var html = "<!doctype html><html lang=\"en\"><body style=\"margin:0;padding:24px;font:16px/1.5 sans-serif;color:#1c1c1c;background:#ffffff\">"
            + P(paragraphs[0])
            + $"<p style=\"margin:0 0 16px\"><a href=\"{url}\" style=\"display:inline-block;padding:12px 20px;background:#1f3a5f;color:#ffffff;text-decoration:none;border-radius:4px\">{WebUtility.HtmlEncode(button)}</a></p>"
            + string.Concat(paragraphs[1..].Select(P))
            + $"<p style=\"margin:0;font-size:13px;color:#555555\">If the button does not work, open this address: {url}</p></body></html>";
        return new EmailMessage(kind, to, subject, text, html);
    }
}
