using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Those in a room notice what turns up there and what is gone.</summary>
public sealed class PresenceTextTests : IAsyncLifetime
{
    private const string Den = "Rooms/den.cs";

    private TestWorld _world = null!;
    private string _alice = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write(Den, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Den : IndoorRoomBase, ISpawner
            {
                protected override string GetDefaultName() => "A Den";
                protected override string GetDefaultDescription() => "A den.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
                public IReadOnlyDictionary<string, int> Spawns => new Dictionary<string, int> { ["npcs/dummy.cs"] = 1 };
                public void Respawn(IMudContext ctx) { }
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(Den, _world.State);
        _alice = await _world.SpawnAsync("std/player.cs", Den);
        _world.AddSession(_alice, "Alice", wizard: true);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private string Read() => string.Join("|",
        _world.State.Messages.Drain().Where(m => m.ToId == _alice).Select(m => m.Content));

    [Fact]
    public async Task ASpawnAndADestructAreNoticed()
    {
        Read();
        await _world.State.ProcessSpawnsAsync(Den, _world.State.Clock);
        Assert.Equal("A dummy appears.", Read());

        var dummy = _world.State.Containers.GetContents(Den).Single(id => id != _alice);
        await _world.RunAsync(new DestructCommand(), _alice, $"destruct {dummy}");
        Assert.Equal("The dummy vanishes.", Read());
    }
}
