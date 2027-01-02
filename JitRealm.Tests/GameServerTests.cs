using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// A real server on a free port, used as a player would over telnet.
/// </summary>
public sealed class GameServerTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private TestWorld _world = null!;
    private GameServer _server = null!;
    private Task _running = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        var settings = new DriverSettings();
        settings.Server.TelnetEnabled = true;
        settings.Server.Port = 0;
        settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        settings.Paths.StartRoom = TestWorld.Hub;
        settings.GameLoop.LoopDelayMs = 10;
        settings.GameLoop.AutoSaveIntervalMinutes = 0.005;

        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, settings);
        _running = _server.RunAsync(_stop.Token);
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _running;
        _world.Dispose();
    }

    [Fact]
    public async Task APlayerKeepsWhatTheyCarryUntilTheNextLogin()
    {
        using (var player = await CreatePlayerWithBreadAsync())
        {
            await player.SendAfterAsync("You pick up", "quit");
            await player.WaitForCloseAsync();
        }

        await AssertStillCarriedAsync();
    }

    [Fact]
    public async Task ALostConnectionSavesThePlayerAndFreesTheName()
    {
        using (var player = await CreatePlayerWithBreadAsync())
        {
            await player.ExpectAsync("You pick up");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (_world.State.Sessions.GetAll().Any())
            await Task.Delay(10, timeout.Token);

        await AssertStillCarriedAsync();
    }

    [Fact]
    public async Task ALostConnectionIsClosedOnTheServerSideToo()
    {
        using var player = await CreatePlayerWithBreadAsync();
        await player.ExpectAsync("You pick up");

        player.StopSending();

        // Closed by the server, not whenever the socket happens to be collected
        await player.WaitForCloseAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task StoppingTheServerSavesThePlayersWhoAreIn()
    {
        using var player = await CreatePlayerWithBreadAsync();
        await player.ExpectAsync("You pick up");

        _stop.Cancel();
        await _running;

        var account = File.ReadAllText(Directory.GetFiles(_world.Root, "tester.json", SearchOption.AllDirectories).Single());
        Assert.Contains("Items/bread_loaf.cs", account);
    }

    [Fact]
    public async Task APlayerAndTheWorldAreSavedWhileTheServerRuns()
    {
        using var player = await CreatePlayerWithBreadAsync();
        await player.ExpectAsync("You pick up");

        // Nothing has logged out or stopped: this is what a crash would leave behind
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!SavedWithBread("tester.json") || !SavedWithBread("world.json"))
            await Task.Delay(50, timeout.Token);
    }

    private bool SavedWithBread(string fileName)
    {
        try
        {
            var file = Directory.GetFiles(_world.Root, fileName, SearchOption.AllDirectories).SingleOrDefault();
            return file is not null && File.ReadAllText(file).Contains("Items/bread_loaf.cs");
        }
        catch (IOException)
        {
            return false; // Being replaced just now
        }
    }

    private async Task<TestPlayer> CreatePlayerWithBreadAsync()
    {
        await _world.SpawnAsync("Items/bread_loaf.cs", TestWorld.Hub);

        var player = await TestPlayer.TelnetAsync(_server.Port);
        await player.SendAfterAsync("(C)reate new player?", "c");
        await player.SendAfterAsync("Enter player name:", "Tester");
        await player.SendAfterAsync("Enter password:", "secret-pw");
        await player.SendAfterAsync("Confirm password:", "secret-pw");
        await player.SendAfterAsync("The Test Hub", "look");
        await player.SendAfterAsync("The Test Hub", "get bread");
        return player;
    }

    /// <summary>The starting money and the bread, in the amounts they had.</summary>
    private async Task AssertStillCarriedAsync()
    {
        using var player = await TestPlayer.TelnetAsync(_server.Port);
        await player.SendAfterAsync("(C)reate new player?", "l");
        await player.SendAfterAsync("Enter player name:", "Tester");
        await player.SendAfterAsync("Enter password:", "secret-pw");
        await player.SendAfterAsync("The Test Hub", "inventory");
        await player.ExpectAsync("You are carrying:");
        var carried = await player.ReadUntilAsync("Total weight");

        Assert.Contains("10 gold coins", carried);
        Assert.Contains("50 silver coins", carried);
        Assert.Contains("bread", carried);
    }
}
