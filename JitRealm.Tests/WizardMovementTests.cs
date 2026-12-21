using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What goto, summon and move show: besides the lines players read, the livings in the rooms
/// are told as an arrival or a departure, so an NPC can notice it and react.
/// </summary>
public sealed class WizardMovementTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _wizard = null!;
    private string _hubWatcher = null!;
    private string _otherWatcher = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write(TestWorld.Other, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Other : IndoorRoomBase
            {
                protected override string GetDefaultName() => "Elsewhere";
                protected override string GetDefaultDescription() => "Another room.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(TestWorld.Other, _world.State);

        // Keeps the events it is told of
        _world.Write("npcs/watcher.cs", """
            using System.Threading.Tasks;
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Watcher : LivingBase, IRoomObserver
            {
                public override string Name => "watcher";

                public Task OnRoomEventAsync(RoomEvent e, IMudContext ctx)
                {
                    ctx.State.Set("told", (ctx.State.Get<string>("told") ?? "") + e.Description + "|");
                    return Task.CompletedTask;
                }
            }
            """);

        // Keeps the lines it reads
        _world.Write("npcs/reader.cs", """
            using JitRealm.Mud;

            public sealed class Reader : LivingBase
            {
                public override string Name => "reader";

                public override void Perceive(Perception p, IMudContext ctx) =>
                    ctx.State.Set("read", (ctx.State.Get<string>("read") ?? "") + p.Line + "|");
            }
            """);

        _wizard = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(_wizard)!.SetPlayerName("Wiz", _world.State.CreateContext(_wizard));
        _world.AddSession(_wizard, "Wiz", wizard: true);
        _hubWatcher = await _world.SpawnAsync("npcs/watcher.cs", TestWorld.Hub);
        _otherWatcher = await _world.SpawnAsync("npcs/watcher.cs", TestWorld.Other);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private string Read(string reader) => _world.State.Objects!.GetStateStore(reader)!.Get<string>("read") ?? "";

    private string Told(string watcher) => _world.State.Objects!.GetStateStore(watcher)!.Get<string>("told") ?? "";

    [Fact]
    public async Task GotoIsToldToTheLivingsOfBothRooms()
    {
        await _world.RunAsync(new GotoCommand(), _wizard, "goto " + TestWorld.Other);

        Assert.Equal("Wiz has left.|", Told(_hubWatcher));
        Assert.Equal("Wiz has arrived.|", Told(_otherWatcher));
    }

    [Fact]
    public async Task SummonIsToldToTheLivingsOfBothRooms()
    {
        var bobby = await _world.SpawnAsync("npcs/bobby.cs", TestWorld.Other);

        await _world.RunAsync(new SummonCommand(), _wizard, "summon bobby");

        Assert.Equal(TestWorld.Hub, _world.State.Containers.GetContainer(bobby));
        Assert.Contains("has arrived.", Told(_hubWatcher));
        Assert.Contains("has left.", Told(_otherWatcher));
    }

    [Fact]
    public async Task MovingALivingIsToldToTheLivingsOfBothRooms()
    {
        var bobby = await _world.SpawnAsync("npcs/bobby.cs", TestWorld.Hub);

        await _world.RunAsync(new MoveCommand(), _wizard, $"move {bobby} to {TestWorld.Other}");

        Assert.Equal(TestWorld.Other, _world.State.Containers.GetContainer(bobby));
        Assert.Contains("has left.", Told(_hubWatcher));
        Assert.Contains("has arrived.", Told(_otherWatcher));
    }

    [Fact]
    public async Task ASummonedLivingReadsThatItVanishesAndWhereItAppears()
    {
        var reader = await _world.SpawnAsync("npcs/reader.cs", TestWorld.Other);

        await _world.RunAsync(new SummonCommand(), _wizard, "summon reader");

        Assert.Equal("You vanish in a flash of light!|You appear in a flash of light, summoned by Wiz!|", Read(reader));
    }

    [Fact]
    public async Task AMovedLivingReadsThatItVanishesAndAppears()
    {
        var reader = await _world.SpawnAsync("npcs/reader.cs", TestWorld.Hub);

        await _world.RunAsync(new MoveCommand(), _wizard, $"move {reader} to {TestWorld.Other}");

        Assert.Equal("You vanish in a puff of smoke.|You appear in a puff of smoke.|", Read(reader));
    }

    [Fact]
    public async Task ASummonedPlayerIsStillToldInTheOldWayOnly()
    {
        var bob = await _world.SpawnAsync("std/player.cs", TestWorld.Other);
        _world.State.Objects!.Get<IPlayer>(bob)!.SetPlayerName("Bob", _world.State.CreateContext(bob));
        _world.AddSession(bob, "Bob");
        _world.State.Messages.Drain();

        await _world.RunAsync(new SummonCommand(), _wizard, "summon bob");

        Assert.DoesNotContain(_world.State.Messages.Drain(), m => m.ToId == bob && m.Content.Contains("flash of light"));
    }
}
