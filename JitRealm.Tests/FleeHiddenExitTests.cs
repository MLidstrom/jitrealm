using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Nobody flees from a fight through a hidden exit, neither a player nor an NPC.</summary>
public sealed class FleeHiddenExitTests : IAsyncLifetime
{
    private const string Study = "Rooms/study.cs";
    private const string Cell = "Rooms/cell.cs";

    // Fleeing succeeds half of the time and picks an exit at random; this many tries covers both
    private const int Tries = 100;

    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        await AddRoomAsync(Study, "Study", """["north"] = "Rooms/other.cs", ["bookcase"] = "Rooms/hub.cs" """);
        await AddRoomAsync(Cell, "Cell", """["bookcase"] = "Rooms/hub.cs" """);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task AddRoomAsync(string path, string name, string exits)
    {
        _world.Write(path, $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{name}} : IndoorRoomBase
            {
                protected override string GetDefaultName() => "{{name}}";
                protected override string GetDefaultDescription() => "A room.";
                public override IReadOnlyDictionary<string, string> Exits =>
                    new Dictionary<string, string> { {{exits}} };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "bookcase" };
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(path, _world.State);
    }

    /// <summary>The exits fled through, when the same fight is fled from again and again.</summary>
    private async Task<List<string>> FleeRepeatedlyAsync(string roomId)
    {
        var fleer = await _world.SpawnLivingAsync(roomId);
        var foe = await _world.SpawnLivingAsync(roomId);
        var used = new List<string>();

        for (var i = 0; i < Tries; i++)
        {
            _world.State.Combat.Engage(fleer, foe, _world.State.Clock.Now);
            if (_world.State.Combat.AttemptFlee(fleer, _world.State, _world.State.Clock) is { } exit)
                used.Add(exit);
        }

        return used;
    }

    /// <summary>The rooms an NPC ends up in, when it flees from the same fight again and again.</summary>
    private async Task<List<string>> NpcFleeRepeatedlyAsync(string roomId)
    {
        var fleer = await _world.SpawnLivingAsync(roomId);
        var foe = await _world.SpawnLivingAsync(roomId);
        var reached = new List<string>();

        for (var i = 0; i < Tries; i++)
        {
            _world.State.Containers.Move(fleer, roomId);
            _world.State.Combat.Engage(fleer, foe, _world.State.Clock.Now);
            await _world.State.NpcCommands.ExecuteAsync(fleer, "flee");

            var now = _world.State.Containers.GetContainer(fleer)!;
            if (now != roomId)
                reached.Add(now);
        }

        return reached;
    }

    [Fact]
    public async Task APlayerFleesOnlyThroughAVisibleExit()
    {
        var used = await FleeRepeatedlyAsync(Study);

        Assert.NotEmpty(used);
        Assert.All(used, exit => Assert.Equal("north", exit));
    }

    [Fact]
    public async Task APlayerCannotFleeWhenTheOnlyExitIsHidden()
    {
        Assert.Empty(await FleeRepeatedlyAsync(Cell));
    }

    [Fact]
    public async Task AnNpcFleesOnlyThroughAVisibleExit()
    {
        var reached = await NpcFleeRepeatedlyAsync(Study);

        Assert.NotEmpty(reached);
        Assert.All(reached, room => Assert.Equal(TestWorld.Other, room));
    }

    [Fact]
    public async Task AnNpcCannotFleeWhenTheOnlyExitIsHidden()
    {
        Assert.Empty(await NpcFleeRepeatedlyAsync(Cell));
    }
}
