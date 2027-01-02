using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class PlayerAuthenticatorTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-auth-").FullName;
    private DateTimeOffset _now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private BanManager _bans = null!;
    private PlayerAuthenticator _authenticator = null!;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        var accounts = new PlayerAccountService(settings);
        await accounts.CreateAccountAsync("alice", "right-password");
        _bans = new BanManager(Path.Combine(_directory, "save-" + Guid.NewGuid().ToString("N")[..6]));
        _authenticator = new PlayerAuthenticator(accounts, () => _bans, new LoginThrottle(now: () => _now), () => _now);
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task RightNameAndPassword_LogsIn()
    {
        Assert.Equal(LoginResult.Success, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.1")).Result);
    }

    [Theory]
    [InlineData("alice", "wrong")]
    [InlineData("nobody", "right-password")]
    public async Task WrongPasswordOrUnknownPlayer_LooksTheSame(string name, string password)
    {
        Assert.Equal(LoginResult.InvalidCredentials, (await _authenticator.AuthenticateAsync(name, password, "10.0.0.1")).Result);
    }

    [Theory]
    [InlineData("../alice")]
    [InlineData("alice/../alice")]
    [InlineData("")]
    [InlineData("a")]
    public async Task ANameThatIsNotAValidPlayerName_IsNeverLookedUp(string name)
    {
        Assert.Equal(LoginResult.InvalidCredentials, (await _authenticator.AuthenticateAsync(name, "right-password", "10.0.0.1")).Result);
    }

    [Fact]
    public async Task ABannedPlayerWithTheRightPassword_IsToldSo()
    {
        _bans.Ban("alice", "wizard", "griefing");

        Assert.Equal(LoginResult.Banned, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.1")).Result);
    }

    [Fact]
    public async Task ABannedPlayerWithTheWrongPassword_LearnsNothingAboutTheBan()
    {
        _bans.Ban("alice", "wizard");

        Assert.Equal(LoginResult.InvalidCredentials, (await _authenticator.AuthenticateAsync("alice", "wrong", "10.0.0.1")).Result);
    }

    [Fact]
    public async Task LoggingInToOnesOwnAccountDoesNotBuyMoreGuesses()
    {
        for (var i = 0; i < 4; i++)
            await _authenticator.AuthenticateAsync("bob", "guess", "10.0.0.1");
        await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.1");
        await _authenticator.AuthenticateAsync("bob", "guess", "10.0.0.1");

        Assert.True(_authenticator.IsThrottled("10.0.0.1"));
    }

    [Fact]
    public async Task AfterTooManyFailures_EvenTheRightPasswordIsRefusedUntilTheLockoutEnds()
    {
        for (var i = 0; i < 5; i++)
            await _authenticator.AuthenticateAsync("alice", "wrong", "10.0.0.1");

        Assert.Equal(LoginResult.Throttled, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.1")).Result);
        Assert.True(_authenticator.IsThrottled("10.0.0.1"));

        _now = _now.AddMinutes(6);

        Assert.Equal(LoginResult.Success, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.1")).Result);
    }

    [Fact]
    public async Task OneAddressBeingThrottled_DoesNotBlockAnother()
    {
        for (var i = 0; i < 5; i++)
            await _authenticator.AuthenticateAsync("alice", "wrong", "10.0.0.1");

        Assert.Equal(LoginResult.Success, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.2")).Result);
    }

    [Fact]
    public async Task GuessingOneAccountFromManyAddresses_LocksThatAccountForAWhile()
    {
        for (var i = 0; i < 10; i++)
            await _authenticator.AuthenticateAsync("alice", "wrong", $"10.0.1.{i}");

        Assert.Equal(LoginResult.Throttled, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.9")).Result);

        _now = _now.AddMinutes(6);

        Assert.Equal(LoginResult.Success, (await _authenticator.AuthenticateAsync("alice", "right-password", "10.0.0.9")).Result);
    }

    [Fact]
    public async Task WithoutAnAddress_NothingIsThrottledByAddress()
    {
        for (var i = 0; i < 9; i++)
            await _authenticator.AuthenticateAsync("alice", "wrong", null);

        Assert.Equal(LoginResult.Success, (await _authenticator.AuthenticateAsync("alice", "right-password", null)).Result);
    }
}

public sealed class LoginThrottleTests
{
    private DateTimeOffset _now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private LoginThrottle Create() => new(maxFailures: 3, window: TimeSpan.FromMinutes(10), lockout: TimeSpan.FromMinutes(5), now: () => _now);

    [Fact]
    public void BlocksAfterTheLimit_AndLetsGoAfterTheLockout()
    {
        var throttle = Create();
        throttle.RecordFailure("a");
        throttle.RecordFailure("a");
        Assert.False(throttle.IsBlocked("a"));

        throttle.RecordFailure("a");
        Assert.True(throttle.IsBlocked("a"));

        _now = _now.AddMinutes(5).AddSeconds(1);
        Assert.False(throttle.IsBlocked("a"));
    }

    [Fact]
    public void FailuresOutsideTheWindowDoNotAddUp()
    {
        var throttle = Create();
        throttle.RecordFailure("a");
        throttle.RecordFailure("a");
        _now = _now.AddMinutes(11);
        throttle.RecordFailure("a");

        Assert.False(throttle.IsBlocked("a"));
    }

    [Fact]
    public void ASuccessClearsTheCount()
    {
        var throttle = Create();
        throttle.RecordFailure("a");
        throttle.RecordFailure("a");
        throttle.RecordSuccess("a");
        throttle.RecordFailure("a");

        Assert.False(throttle.IsBlocked("a"));
    }

    [Fact]
    public void KeepsTrackOfEachSourceSeparately()
    {
        var throttle = Create();
        for (var i = 0; i < 3; i++)
            throttle.RecordFailure("a");

        Assert.True(throttle.IsBlocked("a"));
        Assert.False(throttle.IsBlocked("b"));
    }
}
