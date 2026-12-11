using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class PlayerInventoryTests : IAsyncLifetime
{
    private const string Bag = "Items/bag.cs";
    private const string Sword = "Items/iron_sword.cs";

    private TestWorld _world = null!;
    private PlayerInventory _inventory = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.Write(Bag, """
            using JitRealm.Mud;
            using JitRealm.World.Std;

            public sealed class Bag : ContainerBase
            {
                protected override string GetDefaultName() => "bag";
            }
            """);
        _inventory = new PlayerInventory(_world.State);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task AmountMaterialAndWhatABagHoldsSurvive()
    {
        var first = await _world.SpawnLivingAsync();
        await _world.SpawnCoinsAsync(first, CoinMaterial.Silver, 50);
        var bag = await _world.SpawnAsync(Bag, first);
        await _world.SpawnCoinsAsync(bag, CoinMaterial.Gold, 7);

        var second = await MoveToNewPlayerAsync(first);

        var carried = _world.State.Containers.GetContents(second);
        Assert.Equal(2, carried.Count);
        var coins = Coins(second);
        Assert.Equal((CoinMaterial.Silver, 50), coins);
        var restoredBag = carried.Single(id => id.StartsWith(Bag));
        Assert.Equal((CoinMaterial.Gold, 7), Coins(restoredBag));
    }

    [Fact]
    public async Task AWieldedSwordIsStillWieldedAndThereIsOnlyOne()
    {
        var first = await _world.SpawnLivingAsync();
        var sword = await _world.SpawnAsync(Sword, first);
        _world.State.Equipment.Equip(first, EquipmentSlot.MainHand, sword);

        var second = await MoveToNewPlayerAsync(first);

        var restored = Assert.Single(_world.State.Containers.GetContents(second));
        Assert.Equal(restored, _world.State.Equipment.GetAllEquipped(second)[EquipmentSlot.MainHand]);
    }

    [Fact]
    public async Task RemovingTakesTheItemsOutOfTheWorld()
    {
        var player = await _world.SpawnLivingAsync();
        var bag = await _world.SpawnAsync(Bag, player);
        var coins = await _world.SpawnCoinsAsync(bag, CoinMaterial.Gold, 7);

        _inventory.Remove(player);

        Assert.Empty(_world.State.Containers.GetContents(player));
        Assert.Null(_world.State.Objects!.Get<IMudObject>(bag));
        Assert.Null(_world.State.Objects.Get<IMudObject>(coins));
    }

    [Fact]
    public async Task AVersionOneFileIsStillRead()
    {
        var account = JsonSerializer.Deserialize<PlayerAccountData>(
            """{"inventory":["Items/coin.cs#000001","Items/iron_sword.cs"],"equipment":{"MainHand":"Items/iron_sword.cs"}}""",
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
        var player = await _world.SpawnLivingAsync();

        await _inventory.RestoreAsync(player, account);

        Assert.False(PlayerInventory.IsNew(account));
        Assert.Equal(2, _world.State.Containers.GetContents(player).Count);
        Assert.StartsWith(Sword, _world.State.Equipment.GetAllEquipped(player)[EquipmentSlot.MainHand]);
    }

    [Fact]
    public async Task AnItemThatWillNotLoadStaysInTheFile()
    {
        var player = await _world.SpawnLivingAsync();
        var account = new PlayerAccountData { Items = [new SavedItem { Blueprint = "Items/being_edited.cs" }] };

        await _inventory.RestoreAsync(player, account);
        _inventory.Save(player, account);

        Assert.Equal("Items/being_edited.cs", Assert.Single(account.Items!).Blueprint);
    }

    [Fact]
    public async Task APlayerWhoGaveEverythingAwayIsNotNew()
    {
        var account = new PlayerAccountData();
        Assert.True(PlayerInventory.IsNew(account));

        _inventory.Save(await _world.SpawnLivingAsync(), account);

        Assert.False(PlayerInventory.IsNew(account));
    }

    /// <summary>Save, take away, and restore through JSON on a new body, as a new login does.</summary>
    private async Task<string> MoveToNewPlayerAsync(string playerId)
    {
        var account = new PlayerAccountData();
        _inventory.Save(playerId, account);
        _inventory.Remove(playerId);

        var next = await _world.SpawnLivingAsync();
        await _inventory.RestoreAsync(next, JsonSerializer.Deserialize<PlayerAccountData>(JsonSerializer.Serialize(account))!);
        return next;
    }

    private (CoinMaterial, int) Coins(string containerId)
    {
        var coin = _world.State.Containers.GetContents(containerId)
            .Select(id => _world.State.Objects!.Get<ICoin>(id))
            .Single(c => c is not null)!;
        return (coin.Material, coin.Amount);
    }
}
