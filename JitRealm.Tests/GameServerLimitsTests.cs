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
            await first.ExpectAsync("(C)reate new player?");

            using var second = await TestPlayer.TelnetAsync(port);
            await second.ExpectAsync("Too many connections.");
            await second.WaitForCloseAsync();

            // An empty name ends the login
            await first.SendAsync("l");
            await first.SendAfterAsync("Enter player name:", "");
            await first.WaitForCloseAsync();
        }

        using var third = await TestPlayer.TelnetAsync(port);
        await third.ExpectAsync("(C)reate new player?");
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
    public async Task AnAddressGetsThreeNewPlayersAnHourOverTelnetToo()
    {
        var port = Start();
        foreach (var name in new[] { "First", "Second", "Third" })
        {
            using var player = await TestPlayer.TelnetAsync(port);
            await player.SendAfterAsync("(C)reate new player?", "c");
            await player.SendAfterAsync("Enter player name:", name);
            await player.SendAfterAsync("Enter password:", "secret-pw");
            await player.SendAfterAsync("Confirm password:", "secret-pw");
            await player.ExpectAsync("The Test Hub");
        }

        using var fourth = await TestPlayer.TelnetAsync(port);
        await fourth.SendAfterAsync("(C)reate new player?", "c");
        await fourth.ExpectAsync("Too many new players from your address.");
    }

    [Fact]
    public async Task ANewPlayerCannotTakeAVillagersName()
    {
        using var player = await TestPlayer.TelnetAsync(Start());

        await player.SendAfterAsync("(C)reate new player?", "c");
        await player.SendAfterAsync("Enter player name:", "Lily");

        await player.ExpectAsync("That name is reserved.");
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
