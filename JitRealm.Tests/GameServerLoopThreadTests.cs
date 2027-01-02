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
    private readonly TaskCompletionSource _loopDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Exception? _loopFailure;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        var settings = new DriverSettings();
        settings.Server.TelnetEnabled = true;
        settings.Server.Port = 0;
        settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        settings.Paths.StartRoom = TestWorld.Hub;
        settings.GameLoop.LoopDelayMs = 10;
        settings.GameLoop.AutoSaveEnabled = false;

        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, settings);

        var loop = new Thread(() =>
        {
            try { GameLoopContext.Run(() => _server.RunAsync(_stop.Token)); }
            catch (Exception ex) { _loopFailure = ex; }
            finally { _loopDone.SetResult(); }
        });
        loop.Start();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (_server.Port == 0)
            await Task.Delay(10, timeout.Token);
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();

        // Waited for without blocking a thread-pool thread, which the server's shutdown may need
        var stopped = await Task.WhenAny(_loopDone.Task, Task.Delay(TimeSpan.FromSeconds(60))) == _loopDone.Task;
        Assert.True(stopped, $"the server did not stop; it was at: {_server.Stage}");
        _world.Dispose();
        Assert.Null(_loopFailure);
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
            await players[2].ExpectAsync("Players here:");
        }
        finally
        {
            foreach (var player in players) player.Dispose();
        }
    }

    [Fact]
    public async Task ATypedLineIsEchoedInTheOutput()
    {
        var player = await JoinAsync("Echo");
        try
        {
            await player.SendAsync("say anyone there");
            await player.ExpectAsync("> say anyone there");
        }
        finally
        {
            player.Dispose();
        }
    }

    [Fact]
    public async Task WhatAPlayerDoesIsToldToTheLivingsInTheRoom()
    {
        _world.Write("npcs/watcher.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Watcher : LivingBase, IRoomObserver
            {
                public override string Name => "watcher";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx)
                {
                    ctx.State.Set("seen", (ctx.State.Get<string>("seen") ?? "") + e.Description + "\n");
                    return System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """);
        var watcher = await _world.SpawnAsync("npcs/watcher.cs", TestWorld.Hub);

        using var player = await JoinAsync("Alice");
        await player.SendAsync("look");
        await player.SendAsync("smile");
        await player.SendAsync("inventory");
        await player.SendAsync("score");
        await player.SendAsync("help");
        await player.SendAsync("quit");
        await player.WaitForCloseAsync();

        var seen = _world.State.Objects!.GetStateStore(watcher)!.Get<string>("seen") ?? "";
        Assert.Contains("Alice looks around.", seen);
        Assert.Contains("Alice smiles", seen);
        Assert.Contains("Alice checks what they are carrying.", seen);
        Assert.DoesNotContain("score", seen);
        Assert.DoesNotContain("help", seen);
    }

    [Fact]
    public async Task AnEmoteThatNamesSomeoneIsSeenByThemAsAimedAtThem()
    {
        _world.Write("npcs/lily.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Lily : LivingBase, IRoomObserver
            {
                public override string Name => "young woman";
                public override System.Collections.Generic.IReadOnlyList<string> Aliases => new[] { "lily" };
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx)
                {
                    ctx.State.Set("seen", (ctx.State.Get<string>("seen") ?? "") + e.Description + "|" + e.Target + "\n");
                    return System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """);
        var lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);

        using var alice = await JoinAsync("Alice");
        using var bobby = await JoinAsync("Bobby");
        using var carol = await JoinAsync("Carol");

        await alice.SendAsync("emote pinches Lily's butt.");
        await bobby.ExpectAsync("Alice pinches Lily's butt.");
        await carol.ExpectAsync("Alice pinches Lily's butt.");
        await alice.ExpectAsync("You emote: pinches Lily's butt.");

        await alice.SendAsync("emote pats Bobby on the head.");
        await bobby.ExpectAsync("Alice pats you on the head.");
        await carol.ExpectAsync("Alice pats Bobby on the head.");

        await alice.SendAsync("smile Carol");
        await carol.ExpectAsync("Alice smiles at you.");
        await bobby.ExpectAsync("Alice smiles at Carol.");

        var seen = _world.State.Objects!.GetStateStore(lily)!.Get<string>("seen") ?? "";
        Assert.Contains("Alice pinches your butt.|lily", seen);
        Assert.Contains("Alice pats Bobby on the head.|\n", seen);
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
