using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Item commands issued by NPCs through [cmd:] markup.
/// </summary>
public sealed class NpcItemCommandTests
{
    private static Task<bool> RunAsync(TestWorld world, string npcId, string command) =>
        new NpcCommandExecutor(world.State, new SystemClock()).ExecuteAsync(npcId, command);

    private static int Gold(TestWorld world, string containerId) =>
        CoinHelper.GetCoinAmount(world.State, containerId, CoinMaterial.Gold);

    [Theory]
    [InlineData("give 5 gold coins to bob")]
    [InlineData("give bob 5 gold coins")]
    public async Task Give_HonoursQuantityAndMerges(string command)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        var target = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(npc, CoinMaterial.Gold, 20);
        await world.SpawnCoinsAsync(target, CoinMaterial.Gold, 1);

        Assert.True(await RunAsync(world, npc, command));

        Assert.Equal(15, Gold(world, npc));
        Assert.Equal(6, Gold(world, target));
        Assert.Single(world.State.Containers.GetContents(target));
    }

    [Fact]
    public async Task Give_PicksTheRequestedMaterial()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        var target = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(npc, CoinMaterial.Gold, 20);
        await world.SpawnCoinsAsync(npc, CoinMaterial.Silver, 20);

        Assert.True(await RunAsync(world, npc, "give 3 silver coins to bob"));

        Assert.Equal(20, Gold(world, npc));
        Assert.Equal(3, CoinHelper.GetCoinAmount(world.State, target, CoinMaterial.Silver));
    }

    [Theory]
    [InlineData("drop 5 gold", 5)]
    [InlineData("drop gold", 20)]
    public async Task Drop_HonoursQuantityAndMerges(string command, int dropped)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(npc, CoinMaterial.Gold, 20);
        await world.SpawnCoinsAsync(TestWorld.Hub, CoinMaterial.Gold, 1);

        Assert.True(await RunAsync(world, npc, command));

        Assert.Equal(20 - dropped, Gold(world, npc));
        Assert.Equal(1 + dropped, Gold(world, TestWorld.Hub));
    }

    [Fact]
    public async Task Get_HonoursQuantityAndMerges()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(npc, CoinMaterial.Gold, 1);
        await world.SpawnCoinsAsync(TestWorld.Hub, CoinMaterial.Gold, 20);

        Assert.True(await RunAsync(world, npc, "get 5 gold coins"));

        Assert.Equal(6, Gold(world, npc));
        Assert.Equal(15, Gold(world, TestWorld.Hub));
    }

    [Theory]
    [InlineData("drop 0 gold")]
    [InlineData("give -5 gold to bob")]
    public async Task RejectsNonPositiveQuantity(string command)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(npc, CoinMaterial.Gold, 20);

        Assert.False(await RunAsync(world, npc, command));

        Assert.Equal(20, Gold(world, npc));
    }

    [Theory]
    [InlineData("drop the iron sword")]
    [InlineData("give iron sword to bob")]
    public async Task KeepsWeaponInstance(string command)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnLivingAsync();
        var sword = await world.SpawnAsync("Items/iron_sword.cs", npc);

        Assert.True(await RunAsync(world, npc, command));

        var location = world.State.Containers.GetContainer(sword);
        Assert.NotNull(location);
        Assert.NotEqual(npc, location);
    }
}
