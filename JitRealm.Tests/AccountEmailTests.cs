using JitRealm.Mud.Configuration;
using JitRealm.Mud.Mailing;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class AccountEmailTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-email-").FullName;
    private readonly PlayerAccountService _accounts;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    public AccountEmailTests()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        _accounts = new PlayerAccountService(settings);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData(" Anna.Berg+mud@Example.COM ", "anna.berg+mud@example.com")]
    [InlineData("anna@räksmörgås.se", "anna@xn--rksmrgs-5wao1o.se")]
    [InlineData("anna", null)]
    [InlineData("anna@localhost", null)]
    [InlineData("anna@example.com\r\nBcc: all@example.com", null)]
    [InlineData("anna@example.com,bob@example.com", null)]
    [InlineData("Anna <anna@example.com>", null)]
    [InlineData("an na@example.com", null)]
    [InlineData(".anna@example.com", null)]
    [InlineData("anna@example..com", null)]
    [InlineData("", null)]
    public void AnAddressIsWrittenInOneWay(string typed, string? expected) =>
        Assert.Equal(expected, EmailAddress.Normalize(typed));

    [Fact]
    public async Task AnAddressBelongsToOnePlayer_AlsoWhenTwoAskAtOnce()
    {
        var secret = await PlayerAccountService.HashPasswordAsync("secret-pw");
        var made = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => _accounts.TryCreateAccountAsync($"Player{i}", secret, "one@example.com")));

        var only = Assert.Single(made, a => a is not null);
        Assert.Equal(only!.Name, (await _accounts.FindByEmailAsync("ONE@example.com"))?.Name);

        await _accounts.CreateAccountAsync("Other", "secret-pw");
        Assert.False(await _accounts.SetEmailAsync("Other", "one@example.com"));
    }

    [Fact]
    public async Task TheIndexIsNoAccountAndIsNotBelieved()
    {
        await _accounts.CreateAccountAsync("Anna", "secret-pw", "anna@example.com");
        Assert.Equal(["anna"], _accounts.AllNames());

        // As after a crash between the two files, or an account file put back from a backup
        await _accounts.UpdateAsync("Anna", a => a.Email = "new@example.com");

        Assert.Null(await _accounts.FindByEmailAsync("anna@example.com"));
        await _accounts.CreateAccountAsync("Bob", "secret-pw", "anna@example.com");
        Assert.Equal("Bob", (await _accounts.FindByEmailAsync("anna@example.com"))?.Name);
    }

    [Fact]
    public void ALinkRunsOutAndSurvivesARestart()
    {
        var path = Path.Combine(_directory, "tickets.dat");
        TicketStore Open() => new(path, () => _now);
        var (_, token) = Open().Add(new Ticket { Kind = TicketKind.Register, Email = "a@example.com", PlayerName = "Anna" });
        var (_, password) = Open().Add(new Ticket { Kind = TicketKind.Password, Email = "b@example.com", PlayerName = "Bob" });

        Assert.DoesNotContain(token, File.ReadAllText(path));
        Assert.Equal("Anna", Open().Find(token)?.PlayerName);
        Assert.True(Open().HoldsName("ANNA", exceptFor: "b@example.com"));

        _now += TimeSpan.FromMinutes(61);
        Assert.Null(Open().Find(password));
        Assert.NotNull(Open().Find(token));

        _now += TimeSpan.FromHours(23);
        Assert.Null(Open().Find(token));
        Assert.False(Open().HoldsName("Anna", exceptFor: "b@example.com"));
    }

    [Fact]
    public async Task ATicketIsUsedOnce_AlsoByTwoAtOnce()
    {
        var emails = TestEmails.Emails(_accounts, _directory);
        var registration = new PlayerRegistration(_accounts, new PlayerAuthenticator(_accounts, () => null, new LoginThrottle()), emails, []);
        await registration.RegisterAsync("anna@example.com", "Anna", "secret-pw", null);
        var token = await new TestEmails(Path.Combine(_directory, "outbox")).TokenAsync("anna@example.com", "confirm");

        var made = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => registration.ConfirmAsync(token))));

        Assert.Single(made, a => a is not null);
    }

    [Fact]
    public async Task AChangedPasswordMakesOldLinksWorthless()
    {
        await _accounts.CreateAccountAsync("Anna", "secret-pw", "anna@example.com");
        var emails = TestEmails.Emails(_accounts, _directory);
        emails.ForgotPassword("anna@example.com", null);
        var token = await new TestEmails(Path.Combine(_directory, "outbox")).TokenAsync("anna@example.com", "reset");

        await _accounts.SetPasswordAsync("Anna", "changed-in-game");

        Assert.Null(await emails.ResetPasswordAsync(token, "from-the-link"));
        Assert.True(await _accounts.ValidateCredentialsAsync("Anna", "changed-in-game"));
    }

    [Fact]
    public void TheQuotaCountsAddressesSourcesAndEverything()
    {
        var quota = new EmailQuota(perAddress: 2, perSource: 3, total: 4, () => _now);

        Assert.Equal(TimeSpan.Zero, quota.TryTake("a", "1"));
        Assert.Equal(TimeSpan.Zero, quota.TryTake("a", "1"));
        Assert.Equal(TimeSpan.FromDays(1), quota.TryTake("a", "2"));
        Assert.Equal(TimeSpan.Zero, quota.TryTake("b", "1"));
        Assert.NotEqual(TimeSpan.Zero, quota.TryTake("c", "1"));
        Assert.Equal(TimeSpan.Zero, quota.TryTake("c", "2"));
        Assert.NotEqual(TimeSpan.Zero, quota.TryTake("d", "3"));

        _now += TimeSpan.FromDays(1);
        Assert.Equal(TimeSpan.Zero, quota.TryTake("a", "1"));
    }

    [Fact]
    public void MailIsComposedForAMailServer()
    {
        var message = new AccountMail("https://play.example.com/").Confirm("anna@example.com", "Anna", "TOKEN");
        using var mail = SmtpEmailSender.Compose(new EmailSettings(), message);

        Assert.Equal("jitrealm@gothiaai.se", mail.From!.Address);
        Assert.Equal("anna@example.com", Assert.Single(mail.To).Address);
        Assert.Contains("https://play.example.com/confirm#TOKEN", mail.Body);
        Assert.Contains("https://play.example.com/confirm#TOKEN", message.Html);
        Assert.EndsWith("@gothiaai.se>", mail.Headers["Message-ID"]);
    }

    [Fact]
    public void MailIsNotLeftInAFolderOnAServerOpenToOthers()
    {
        var settings = new DriverSettings();
        Assert.False(settings.EmailAvailable);
        settings.Web.Enabled = true;
        Assert.True(settings.EmailAvailable);
        settings.Web.BehindProxy = true;
        Assert.False(settings.EmailAvailable);
        settings.Web.BehindProxy = false;
        settings.Web.BindAddress = "any";
        Assert.False(settings.EmailAvailable);
        settings.Email.Delivery = "smtp";
        Assert.True(settings.EmailAvailable);

        Assert.Equal(4, settings.Validate().Count(e => e.Contains("Email.")));
        (settings.Email.Host, settings.Email.UserName, settings.Email.Password) = ("smtp.example.com", "user", "secret");
        settings.Email.SiteUrl = "https://play.example.com";
        Assert.Empty(settings.Validate());
    }

    [Fact]
    public async Task APlayerWithoutAnAddressGivesOneInTheTerminal()
    {
        using var world = await TestWorld.CreateAsync();
        var settings = new DriverSettings();
        settings.Server.TelnetEnabled = true;
        settings.Server.Port = 0;
        settings.Web.Enabled = true;
        settings.Web.Port = 0;
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        settings.Paths.StartRoom = TestWorld.Hub;
        settings.Email.OutboxDirectory = Path.Combine(_directory, "outbox");
        settings.GameLoop.LoopDelayMs = 10;
        await _accounts.CreateAccountAsync("Anna", "secret-pw");
        using var stop = new CancellationTokenSource();
        var server = new GameServer(world.State, new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_directory, "world.json"))), settings);
        var running = server.RunAsync(stop.Token);
        try
        {
            using var player = await TestPlayer.TelnetAsync(server.Port);
            await player.SendAfterAsync("Email address:", "anna");
            await player.SendAfterAsync("Password:", "secret-pw");
            await player.SendAfterAsync("Your email address:", "not an address");
            await player.ExpectAsync("That is not an email address.");
            await player.SendAfterAsync("Your email address:", "anna@example.com");
            await player.ExpectAsync("Check your email");
            await player.WaitForCloseAsync();

            Assert.Contains("The player Anna", await new TestEmails(Path.Combine(_directory, "outbox")).ExpectAsync("anna@example.com"));
        }
        finally
        {
            await stop.CancelAsync();
            await running;
        }
    }
}
