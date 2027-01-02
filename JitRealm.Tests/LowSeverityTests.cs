using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class LowSeverityTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-low-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private (PlayerAccountService Accounts, PlayerAuthenticator Authenticator) Services()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        var accounts = new PlayerAccountService(settings);
        return (accounts, new PlayerAuthenticator(accounts, () => null, new LoginThrottle()));
    }

    [Fact]
    public async Task AskingForTakenNamesStopsAfterAWhile()
    {
        var (accounts, authenticator) = Services();
        await accounts.CreateAccountAsync("alice", "password1");
        var registration = TestEmails.Registration(accounts, authenticator, _directory);

        for (var i = 0; i < 10; i++)
            Assert.Equal(RegistrationStatus.NameTaken, (await registration.RegisterAsync("alice@example.com", "alice", "password1", "203.0.113.5")).Status);

        Assert.Equal(RegistrationStatus.Blocked, (await registration.RegisterAsync("alice@example.com", "alice", "password1", "203.0.113.5")).Status);
    }

    [Fact]
    public async Task RegistrationCanBeClosed()
    {
        var (accounts, authenticator) = Services();
        var registration = TestEmails.Registration(accounts, authenticator, _directory, open: false);

        Assert.Equal(RegistrationStatus.Closed, (await registration.RegisterAsync("alice@example.com", "alice", "password1", null)).Status);
        Assert.False(await accounts.PlayerExistsAsync("alice"));
    }

    [Fact]
    public void AnIpv6NetworkIsThrottledAsOne()
    {
        var (_, authenticator) = Services();
        for (var i = 0; i < 3; i++)
            authenticator.RecordRegistration($"2001:db8:1:2::{i + 1}");

        Assert.True(authenticator.IsRegistrationBlocked("2001:db8:1:2:ffff::9"));
        Assert.False(authenticator.IsRegistrationBlocked("2001:db8:1:3::1"));
    }

    [Fact]
    public void ABanListThatCannotBeReadStopsTheStartAndIsLeftAlone()
    {
        var path = Path.Combine(_directory, "banned_players.json");
        File.WriteAllText(path, "{ not json");

        Assert.Throws<InvalidOperationException>(() => new BanManager(_directory));
        Assert.Equal("{ not json", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("tavern", true)]
    [InlineData("/Rooms/special/boss", true)]
    [InlineData("../outside", false)]
    [InlineData("a/../../outside", false)]
    [InlineData(@"..\outside", false)]
    [InlineData(@"C:\outside", false)]
    public void NewFilesStayInTheWorld(string name, bool allowed)
    {
        Assert.Equal(allowed, WizardFilesystem.IsNewFileName(name));
    }
}
