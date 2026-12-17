using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Who is seen to come and go, and what it reads like for the one going and for the others.</summary>
public sealed class MovementTextTests : IAsyncLifetime
{
    private const string Hall = "Rooms/hall.cs";
    private const string Cellar = "Rooms/cellar.cs";

    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;
    private string _carol = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        await RoomAsync(Hall, "Hall", $$"""["down"] = "{{Cellar}}", ["north"] = "{{Cellar}}", ["crack"] = "{{Cellar}}" """, "\"crack\"");
        await RoomAsync(Cellar, "Cellar", $$"""["up"] = "{{Hall}}" """, "");
        _alice = await PlayerAsync("Alice", Hall);
        _bob = await PlayerAsync("Bob", Hall);
        _carol = await PlayerAsync("Carol", Cellar);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task RoomAsync(string path, string name, string exits, string hidden)
    {
        _world.Write(path, $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{name}} : IndoorRoomBase
            {
                protected override string GetDefaultName() => "{{name}}";
                protected override string GetDefaultDescription() => "{{name}}.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string> { {{exits}} };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { {{hidden}} };
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(path, _world.State);
    }

    private async Task<string> PlayerAsync(string name, string room)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private (string Alice, string Bob, string Carol) Lines()
    {
        var messages = _world.State.Messages.Drain().ToList();
        return (Of(_alice), Of(_bob), Of(_carol));

        string Of(string id) => string.Join("|", messages.Where(m => m.ToId == id).Select(m => m.Content));
    }

    [Theory]
    [InlineData("north", "You leave north.", "Alice leaves north.", "Alice arrives from the south.")]
    [InlineData("down", "You leave down.", "Alice leaves down.", "Alice arrives from above.")]
    [InlineData("crack", "You leave.", "Alice leaves.", "Alice arrives.")]
    public async Task WalkingIsSeenInBothRooms(string exit, string own, string left, string entered)
    {
        _world.State.Messages.Drain();

        await _world.RunAsync(new GoCommand(), _alice, $"go {exit}");

        Assert.Equal((own, left, entered), Lines());
    }

    [Fact]
    public async Task ACreatureThatWalksUpArrivesFromBelow()
    {
        var dummy = await _world.SpawnLivingAsync();
        _world.State.Containers.Move(dummy, Cellar);
        _world.State.Messages.Drain();

        await new NpcCommandExecutor(_world.State, new SystemClock()).ExecuteAsync(dummy, "go up");

        Assert.Equal(("The dummy arrives from below.", "The dummy arrives from below.", "The dummy leaves up."), Lines());
    }

    [Fact]
    public void TheOneWakingReadsYou()
    {
        _world.State.Messages.Drain();
        var player = (IMudObject)_world.State.Objects!.Get<IPlayer>(_alice)!;

        player.GetType().GetMethod("Resurrect")!.Invoke(player, [_world.State.CreateContext(_alice)]);

        var lines = _world.State.Messages.Drain().Where(m => m.ToId == _alice).Select(m => m.Content).ToList();
        Assert.Contains("You wake on a bench.", lines);
    }

    [Fact]
    public async Task TheOneJoinedReadsYou()
    {
        var wizard = await _world.SpawnAsync("std/player.cs", Hall);
        _world.State.Objects!.Get<IPlayer>(wizard)!.SetPlayerName("Dora", _world.State.CreateContext(wizard));
        _world.AddSession(wizard, "Dora", wizard: true);
        _world.State.Messages.Drain();

        await _world.RunAsync(new JitRealm.Mud.Commands.Social.JoinCommand(), wizard, "join Carol");

        var messages = _world.State.Messages.Drain().ToList();
        Assert.Contains(messages, m => m.ToId == wizard && m.Content == "You leave to join Carol.");
        Assert.Contains(messages, m => m.ToId == _bob && m.Content == "Dora leaves to join Carol.");
        Assert.Contains(messages, m => m.ToId == _carol && m.Content == "Dora arrives to join you.");
    }
}
