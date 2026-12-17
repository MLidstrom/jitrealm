using JitRealm.Mud;
using JitRealm.Mud.Commands.Inventory;
using Xunit;

namespace JitRealm.Tests;

public sealed class StackTextTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("Items/meat_pie.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    [Fact]
    public async Task DroppingPartOfAStackNamesTheItemsWithArticleOrCount()
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Alice", State.CreateContext(id));
        _world.AddSession(id, "Alice");
        await _world.SpawnAsync("Items/meat_pie.cs", id, ("amount", 5));

        await _world.RunAsync(new DropCommand(), id, "drop 1 pie");
        await _world.RunAsync(new DropCommand(), id, "drop 2 pie");

        var lines = State.Messages.Drain().Where(m => m.ToId == id).Select(m => m.Content).ToList();
        Assert.Contains("You drop a meat pie.", lines);
        Assert.Contains("You drop 2 meat pies.", lines);
    }
}
