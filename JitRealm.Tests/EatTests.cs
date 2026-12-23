using JitRealm.Mud;
using JitRealm.Mud.Commands.Inventory;
using Xunit;

namespace JitRealm.Tests;

public sealed class EatTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("Items/meat_pie.cs");
        _world.CopyFromRepo("Items/bucket.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync()
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Alice", State.CreateContext(id));
        _world.AddSession(id, "Alice");
        return id;
    }

    [Fact]
    public async Task TheEaterIsTold_AndOnlyOnePieOutOfTwoIsEaten()
    {
        var player = await PlayerAsync();
        var pie = await _world.SpawnAsync("Items/meat_pie.cs", player, ("amount", 2));

        await _world.RunAsync(new EatCommand(), player, "eat pie");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == player && m.Content.StartsWith("You devour the meat pie"));
        Assert.Contains(pie, State.Containers.GetContents(player));
        Assert.Equal(1, State.Objects!.GetStateStore(pie)!.Get<int>("amount"));
    }

    [Fact]
    public async Task DrinkingFromAFullBucketEmptiesItAndKeepsIt()
    {
        var player = await PlayerAsync();
        var bucket = await _world.SpawnAsync("Items/bucket.cs", player);
        State.Objects!.GetStateStore(bucket)!.Set("has_water", true);

        await _world.RunAsync(new DrinkCommand(), player, "drink bucket");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == player && m.Content.Contains("You drink deeply from the bucket"));
        Assert.Contains(bucket, State.Containers.GetContents(player));
        Assert.False(State.Objects.GetStateStore(bucket)!.Get<bool>("has_water"));
    }

    [Fact]
    public async Task DrinkingFromAnEmptyBucketSaysSoAndKeepsTheBucket()
    {
        var player = await PlayerAsync();
        var bucket = await _world.SpawnAsync("Items/bucket.cs", player);

        await _world.RunAsync(new DrinkCommand(), player, "drink bucket");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == player && m.Content.Contains("empty"));
        Assert.Contains(bucket, State.Containers.GetContents(player));
    }
}
