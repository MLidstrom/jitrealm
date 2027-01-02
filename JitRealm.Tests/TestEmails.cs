using System.Text.RegularExpressions;
using JitRealm.Mud.Mailing;
using JitRealm.Mud.Players;

namespace JitRealm.Tests;

/// <summary>Reads the mail a server has written to its folder instead of sending.</summary>
internal sealed class TestEmails(string directory)
{
    public IReadOnlyList<string> To(string address) =>
        Directory.Exists(directory)
            ? Directory.GetFiles(directory, "*.txt").Order(StringComparer.Ordinal).Select(File.ReadAllText)
                .Where(text => text.StartsWith($"To: {address}\n", StringComparison.Ordinal)).ToList()
            : [];

    /// <summary>The mail that makes <paramref name="count"/> to the address; mail is written in the background.</summary>
    public async Task<string> ExpectAsync(string address, int count = 1)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (To(address).Count < count)
            await Task.Delay(10, timeout.Token);
        return To(address)[count - 1];
    }

    public async Task<string> TokenAsync(string address, string page, int count = 1) =>
        Regex.Match(await ExpectAsync(address, count), $@"/{page}#(\S+)").Groups[1].Value is { Length: > 0 } token
            ? token
            : throw new InvalidOperationException($"No link to {page} in the mail.");

    public static PlayerRegistration Registration(PlayerAccountService accounts, PlayerAuthenticator authenticator, string directory, bool open = true) =>
        new(accounts, authenticator, Emails(accounts, directory), [], open);

    public static AccountEmails Emails(PlayerAccountService accounts, string directory) =>
        new(accounts, new TicketStore(Path.Combine(directory, "tickets.dat")), new EmailOutbox(new FileEmailSender(Path.Combine(directory, "outbox"))),
            new EmailQuota(0, 0, 0), new AccountMail("https://play.example.com"), available: true);
}
