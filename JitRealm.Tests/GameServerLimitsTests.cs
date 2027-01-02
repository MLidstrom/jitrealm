using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Limits on what a connection from outside can use up.</summary>
public sealed class GameServerLimitsTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private readonly DriverSettings _settings = new();
    private TestWorld _world = null!;
    private GameServer? _server;
    private Task _running = Task.CompletedTask;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _settings.Server.TelnetEnabled = true;
        _settings.Server.Port = 0;
        _settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        _settings.Paths.StartRoom = TestWorld.Hub;
        _settings.GameLoop.LoopDelayMs = 10;
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _running;
        _world.Dispose();
    }

    private int Start()
    {
        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, _settings);
        _running = _server.RunAsync(_stop.Token);
        return _server.Port;
    }

    [Fact]
    public async Task AConnectionOverTheLimitIsRefused_AndAClosedOneFreesItsPlace()
    {
        _settings.Server.MaxConnections = 1;
        var port = Start();

        using (var first = await TestPlayer.TelnetAsync(port))
        {
            await first.ExpectAsync("Email address:");

            using var second = await TestPlayer.TelnetAsync(port);
            await second.ExpectAsync("Too many connections.");
            await second.WaitForCloseAsync();

            // An empty address ends the login
            await first.SendAsync("");
            await first.WaitForCloseAsync();
        }

        using var third = await TestPlayer.TelnetAsync(port);
        await third.ExpectAsync("Email address:");
    }

    [Fact]
    public async Task AConnectionThatDoesNotLogInIsClosed()
    {
        _settings.Server.LoginTimeoutSeconds = 1;
        using var player = await TestPlayer.TelnetAsync(Start());

        await player.ExpectAsync("Login timed out.");
        await player.WaitForCloseAsync();
    }

    [Fact]
    public async Task AccountsAreNotCreatedInTheTerminal()
    {
        _settings.Email.SiteUrl = "https://play.example.com";
        using var player = await TestPlayer.TelnetAsync(Start());

        await player.ExpectAsync("New here? Create an account in the web client: https://play.example.com");
    }

    [Fact]
    public async Task AWrongAddressAndAWrongPasswordLookTheSame()
    {
        await TestPlayer.CreateAccountsAsync(_settings, "Tester");
        using var player = await TestPlayer.TelnetAsync(Start());

        foreach (var address in new[] { "nobody@example.com", "tester@example.com" })
        {
            await player.SendAfterAsync("Email address:", address);
            await player.SendAfterAsync("Password:", "not-the-password");
            await player.ExpectAsync("Wrong email address or password.");
        }
    }

    [Fact]
    public void AReservedNameCanStillLogIn()
    {
        Assert.Null(PlayerAccountService.ValidatePlayerName("Lily"));
        Assert.NotNull(PlayerAccountService.ValidateNewPlayerName("LILY", _settings.Server.ReservedNames));
    }

    [Fact]
    public void ALineStopsGrowingAtTheLimit()
    {
        var editor = new LineEditor();
        for (var i = 0; i < LineEditor.MaxLineLength + 100; i++)
            editor.ProcessChar('a');

        Assert.Equal(LineEditor.MaxLineLength, editor.CurrentLine.Length);
    }
}
