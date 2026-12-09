using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// World code reads other objects' state but changes it only through their own interfaces
/// and the coin methods of IMudContext.
/// </summary>
public sealed class WorldCodeAccessTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _player = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _player = await _world.SpawnLivingAsync();
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> LoadRoomAsync(string blueprint)
    {
        _world.CopyFromRepo(blueprint);
        var room = await _world.State.Objects!.LoadAsync<IRoom>(blueprint, _world.State);
        return room.Id;
    }

    private Task RunLocalAsync(string roomId, string command, params string[] args) =>
        ((IHasCommands)_world.State.Objects!.Get<IMudObject>(roomId)!)
            .HandleLocalCommandAsync(command, args, _player, _world.State.CreateContext(roomId));

    [Fact]
    public async Task AnotherObjectsStateCanBeReadButNotWritten()
    {
        var loaf = await _world.SpawnAsync("Items/bread_loaf.cs", TestWorld.Hub, ("flavour", "rye"));

        var view = _world.State.CreateContext(_player).World.GetStateStore(loaf);

        Assert.Equal("rye", view!.Get<string>("flavour"));
        Assert.True(view.Has("flavour"));
        Assert.IsNotAssignableFrom<IStateStore>(view);
    }

    [Fact]
    public async Task TheWellFillsABucketThroughItsOwnInterface()
    {
        _world.CopyFromRepo("Items/bucket.cs");
        var well = await LoadRoomAsync("Rooms/village_square.cs");
        var bucket = await _world.SpawnAsync("Items/bucket.cs", _player);

        await RunLocalAsync(well, "draw");

        Assert.True(_world.State.Objects!.GetStateStore(bucket)!.Get<bool>("has_water"));
    }

    [Fact]
    public async Task TheTavernTakesCoinsAndGivesCoinsThroughTheContext()
    {
        _world.CopyFromRepo("Items/ale_mug.cs");
        var tavern = await LoadRoomAsync("Rooms/tavern.cs");
        var cellar = await LoadRoomAsync("Rooms/tavern_storage.cs");
        await _world.SpawnAsync("Items/ale_mug.cs", cellar);
        await _world.SpawnCoinsAsync(_player, CoinMaterial.Gold, 1);
        var ctx = _world.State.CreateContext(_player);

        await RunLocalAsync(tavern, "buy", "ale");
        var afterBuying = ctx.GetCopperValue(_player);

        Assert.InRange(afterBuying, 1, 9999);
        Assert.NotEmpty(_world.State.Containers.GetContents(_player).Where(id => id.StartsWith("Items/ale_mug.cs")));

        await RunLocalAsync(tavern, "sell", "ale");

        Assert.True(ctx.GetCopperValue(_player) > afterBuying);
    }

    [Fact]
    public async Task TheSmithyTakesCoinsThroughTheContext()
    {
        var smithy = await LoadRoomAsync("Rooms/blacksmith.cs");
        var stockroom = await LoadRoomAsync("Rooms/blacksmith_storage.cs");
        await _world.SpawnAsync("Items/iron_sword.cs", stockroom);
        await _world.SpawnCoinsAsync(_player, CoinMaterial.Gold, 1);

        await RunLocalAsync(smithy, "buy", "sword");

        Assert.InRange(_world.State.CreateContext(_player).GetCopperValue(_player), 1, 9999);
        Assert.NotEmpty(_world.State.Containers.GetContents(_player).Where(id => id.StartsWith("Items/iron_sword.cs")));
    }
}
