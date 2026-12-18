using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

/// <summary>brief and verbose: how much of a room one sees on walking into it.</summary>
public sealed class BriefTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private bool IsBrief(string id) => BriefMode.IsOn(State.CreateContext(id).State);

    /// <summary>The look a player gets after walking in, in the room they are in.</summary>
    private sealed class Arrive : CommandBase
    {
        public override string Name => "arrive";
        public override string Description => "test";
        public override string Usage => "arrive";
        public override string Category => "Test";
        public override Task ExecuteAsync(CommandContext ctx, string[] args) => LookCommand.ArrivalAsync(ctx);
    }

    [Fact]
    public async Task ARoomIsShownInFullUntilThePlayerChoosesBrief()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new GoCommand(), alice, "go north");

        Assert.False(IsBrief(alice));
        Assert.Contains(_world.Output, line => line.Contains("Entrance Hall"));
        Assert.Contains(_world.Output, line => line.Contains("Another room."));
    }

    [Fact]
    public async Task BriefShowsOnlyTheNameExitsAndWhoIsThereWhenWalkingIn()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new BriefCommand(), alice, "brief");
        _world.Output.Clear();

        await _world.RunAsync(new Arrive(), alice, "arrive");

        Assert.True(IsBrief(alice));
        Assert.Contains(_world.Output, line => line.Contains("The Test Hub"));
        Assert.Contains(_world.Output, line => line.Contains("north"));
        Assert.Contains(_world.Output, line => line.Contains("Bob"));
        Assert.DoesNotContain(_world.Output, line => line.Contains("A hub."));
        Assert.NotNull(bob);
    }

    [Fact]
    public async Task LookShowsTheWholeRoomInBriefMode()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new BriefCommand(), alice, "brief");
        _world.Output.Clear();

        await _world.RunAsync(new LookCommand(), alice, "look");

        Assert.Contains(_world.Output, line => line.Contains("A hub."));
    }

    [Fact]
    public async Task WalkingAfterBriefLeavesOutTheDescription()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new BriefCommand(), alice, "brief");
        _world.Output.Clear();

        await _world.RunAsync(new GoCommand(), alice, "go north");

        Assert.Contains(_world.Output, line => line.Contains("Entrance Hall"));
        Assert.DoesNotContain(_world.Output, line => line.Contains("Another room."));
    }

    [Fact]
    public async Task VerboseTurnsBriefOffAgain()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new BriefCommand(), alice, "brief");

        await _world.RunAsync(new VerboseCommand(), alice, "verbose");
        _world.Output.Clear();
        await _world.RunAsync(new GoCommand(), alice, "go north");

        Assert.False(IsBrief(alice));
        Assert.Contains(_world.Output, line => line.Contains("Another room."));
    }

    [Fact]
    public async Task BriefTakesOnAndOffAsArguments()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new BriefCommand(), alice, "brief on");
        Assert.True(IsBrief(alice));

        await _world.RunAsync(new BriefCommand(), alice, "brief off");
        Assert.False(IsBrief(alice));

        _world.Output.Clear();
        await _world.RunAsync(new BriefCommand(), alice, "brief maybe");
        Assert.False(IsBrief(alice));
        Assert.Contains(_world.Output, line => line.Contains("Usage: brief"));
    }

    [Fact]
    public async Task BriefIsKeptPerPlayer()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new BriefCommand(), alice, "brief");

        Assert.True(IsBrief(alice));
        Assert.False(IsBrief(bob));
    }
}
