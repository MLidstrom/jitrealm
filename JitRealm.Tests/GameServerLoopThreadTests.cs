using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The multi-player server started the way Program.cs starts it: inside the game loop thread.
/// </summary>
public sealed class GameServerLoopThreadTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private TestWorld _world = null!;
    private GameServer _server = null!;
    private Thread _loop = null!;
    private Exception? _loopFailure;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        var settings = new DriverSettings();
        settings.Server.Port = 0;
        settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        settings.Paths.StartRoom = TestWorld.Hub;
        settings.GameLoop.LoopDelayMs = 10;
        settings.GameLoop.AutoSaveEnabled = false;

        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, settings);

        _loop = new Thread(() =>
        {
            try { GameLoopContext.Run(() => _server.RunAsync(_stop.Token)); }
            catch (Exception ex) { _loopFailure = ex; }
        });
        _loop.Start();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (_server.Port == 0)
            await Task.Delay(10, timeout.Token);
    }

    public Task DisposeAsync()
    {
        _stop.Cancel();
        Assert.True(_loop.Join(TimeSpan.FromSeconds(20)), "the server did not stop");
        _world.Dispose();
        Assert.Null(_loopFailure);
        return Task.CompletedTask;
    }

    private async Task<TestPlayer> JoinAsync(string name)
    {
        var player = await TestPlayer.TelnetAsync(_server.Port);
        await player.SendAfterAsync("(C)reate new player?", "c");
        await player.SendAfterAsync("Enter player name:", name);
        await player.SendAfterAsync("Enter password:", "secret-pw");
        await player.SendAfterAsync("Confirm password:", "secret-pw");
        await player.SendAfterAsync("The Test Hub", "look");
        return player;
    }

    [Fact]
    public async Task PlayersJoiningTogetherSeeAndHearEachOther()
    {
        var joining = new[] { "Alice", "Bobby", "Carol" }.Select(JoinAsync).ToArray();
        var players = await Task.WhenAll(joining);
        try
        {
            await players[0].SendAsync("say hello everyone");
            await players[1].ExpectAsync("Alice says: hello everyone");
            await players[2].ExpectAsync("Alice says: hello everyone");

            await players[2].SendAsync("look");
            await players[2].ExpectAsync("You see:");
        }
        finally
        {
            foreach (var player in players) player.Dispose();
        }
    }

    [Fact]
    public async Task APlayerWhoQuitsOrLosesTheConnectionLeavesTheOthersPlaying()
    {
        using var alice = await JoinAsync("Alice");
        using var bobby = await JoinAsync("Bobby");

        await alice.SendAsync("quit");
        await alice.WaitForCloseAsync();

        await bobby.SendAsync("say anyone there?");
        await bobby.ExpectAsync("You say: anyone there?");

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (_world.State.Sessions.GetAll().Count() != 1)
            await Task.Delay(10, timeout.Token);
    }
}
