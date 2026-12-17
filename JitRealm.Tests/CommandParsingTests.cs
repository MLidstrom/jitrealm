using JitRealm.Mud;
using JitRealm.Mud.Commands.Inventory;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Utility;
using Xunit;

namespace JitRealm.Tests;

public sealed class CommandParsingTests
{
    private const string Bread = "Items/bread_loaf.cs";

    // === give ===

    [Theory]
    [InlineData("give bread to dummy")]
    [InlineData("give loaf of bread TO bob")]
    public async Task Give_MovesStackToTargetByNameOrAlias(string input)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        var target = await world.SpawnLivingAsync();
        await world.SpawnAsync(Bread, player, ("amount", 2));

        await world.RunAsync(new GiveCommand(), player, input);

        Assert.Equal(0, world.AmountIn(player, Bread));
        Assert.Equal(2, world.AmountIn(target, Bread));
    }

    [Theory]
    [InlineData("give bread dummy now", "Usage: give <item> to <target>")]
    [InlineData("give to the dummy", "Usage: give <item> to <target>")]
    [InlineData("give cake to dummy", "You're not carrying 'cake'.")]
    [InlineData("give bread to nobody", "You don't see 'nobody' here.")]
    public async Task Give_ReportsBadInput(string input, string expected)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnLivingAsync();
        await world.SpawnAsync(Bread, player);

        await world.RunAsync(new GiveCommand(), player, input);

        Assert.Contains(expected, world.Output);
        Assert.Equal(1, world.AmountIn(player, Bread));
    }

    [Fact]
    public async Task Give_HonoursQuantity()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        var target = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Gold, 20);

        await world.RunAsync(new GiveCommand(), player, "give 5 gold coins to bob");

        Assert.Equal(15, CoinHelper.GetCoinAmount(world.State, player, CoinMaterial.Gold));
        Assert.Equal(5, CoinHelper.GetCoinAmount(world.State, target, CoinMaterial.Gold));
    }

    [Fact]
    public async Task Give_CopperCoinsDoNotTakeGoldWhenThereIsNoCopper()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        var target = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Gold, 20);

        await world.RunAsync(new GiveCommand(), player, "give 5 copper coins to bob");

        Assert.Equal(20, CoinHelper.GetCoinAmount(world.State, player, CoinMaterial.Gold));
        Assert.Equal(0, CoinHelper.GetCoinAmount(world.State, target, CoinMaterial.Gold));
        Assert.Contains("You're not carrying 'copper coins'.", world.Output);
    }

    // === drop ===

    [Theory]
    [InlineData("drop 5 gold coins", 5)]
    [InlineData("drop 50 gold coins", 20)] // more than carried drops everything
    [InlineData("drop gold", 20)]
    public async Task Drop_HonoursQuantity(string input, int dropped)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Gold, 20);

        await world.RunAsync(new DropCommand(), player, input);

        Assert.Equal(20 - dropped, CoinHelper.GetCoinAmount(world.State, player, CoinMaterial.Gold));
        Assert.Equal(dropped, CoinHelper.GetCoinAmount(world.State, TestWorld.Hub, CoinMaterial.Gold));
    }

    [Fact]
    public async Task Drop_PutsWeaponInRoom()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnAsync("Items/iron_sword.cs", player);

        await world.RunAsync(new DropCommand(), player, "drop iron sword");

        Assert.Equal(0, world.AmountIn(player, "Items/iron_sword.cs"));
        Assert.Equal(1, world.AmountIn(TestWorld.Hub, "Items/iron_sword.cs"));
    }

    [Theory]
    [InlineData("drop iron sword")]
    [InlineData("give iron sword to bob")]
    public async Task DropAndGive_KeepWeaponInstance(string input)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnLivingAsync();
        var sword = await world.SpawnAsync("Items/iron_sword.cs", player, ("max_damage", 99));

        if (input.StartsWith("drop"))
            await world.RunAsync(new DropCommand(), player, input);
        else
            await world.RunAsync(new GiveCommand(), player, input);

        Assert.NotNull(world.State.Containers.GetContainer(sword));
        Assert.Equal(99, world.State.Objects!.GetStateStore(sword)!.Get<int>("max_damage"));
    }

    [Fact]
    public async Task Get_KeepsWeaponInstance()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        var sword = await world.SpawnAsync("Items/iron_sword.cs", TestWorld.Hub, ("max_damage", 99));

        await world.RunAsync(new GetCommand(), player, "get iron sword");

        Assert.Equal(player, world.State.Containers.GetContainer(sword));
    }

    [Fact]
    public async Task Get_MergesCoinsWithCarriedPile()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Silver, 2);
        await world.SpawnCoinsAsync(TestWorld.Hub, CoinMaterial.Silver, 3);
        world.AddSession(player, "Tester");

        await world.RunAsync(new GetCommand(), player, "get silver");

        Assert.Contains(world.State.Messages.Drain(), m => m.ToId == player && m.Content == "You pick up 3 silver coins.");
        Assert.Equal(5, CoinHelper.GetCoinAmount(world.State, player, CoinMaterial.Silver));
        Assert.Single(world.State.Containers.GetContents(player));
    }

    [Theory]
    [InlineData("drop 0 gold", "You can't drop zero items.")]
    [InlineData("drop -5 gold", "You can't drop zero items.")]
    [InlineData("give 0 gold to bob", "You can't give zero items.")]
    [InlineData("give -5 gold to bob", "You can't give zero items.")]
    public async Task DropAndGive_RejectNonPositiveQuantity(string input, string expected)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Gold, 20);

        if (input.StartsWith("drop"))
            await world.RunAsync(new DropCommand(), player, input);
        else
            await world.RunAsync(new GiveCommand(), player, input);

        Assert.Contains(expected, world.Output);
        Assert.Equal(20, CoinHelper.GetCoinAmount(world.State, player, CoinMaterial.Gold));
    }

    // === exchange ===

    [Theory]
    [InlineData("exchange 1 gold to silver", "0 GC, 100 SC, 0 CC", CoinMaterial.Gold, 1)]
    [InlineData("exchange 250 cc to sc", "0 GC, 2 SC, 50 CC", CoinMaterial.Copper, 250)]
    public async Task Exchange_ConvertsAndKeepsRemainder(string input, string wealth, CoinMaterial from, int amount)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, from, amount);

        await world.RunAsync(new ExchangeCommand(), player, input);

        Assert.Equal(wealth, CoinHelper.FormatWealth(world.State, player));
    }

    [Theory]
    [InlineData("exchange 1 gold", "Usage: exchange <amount> <material> to <material>")]
    [InlineData("exchange zero gold to silver", "Please specify a valid amount.")]
    [InlineData("exchange 1 wood to silver", "Unknown coin type: wood")]
    [InlineData("exchange 1 gold into silver", "Usage: exchange <amount> <material> to <material>")]
    [InlineData("exchange 1 gold to gc", "You can't exchange coins to the same type.")]
    [InlineData("exchange 5 copper to silver", "You need at least 100 copper coins to exchange for 1 silver coin.")]
    [InlineData("exchange 2 gold to silver", "You only have 1 gold coins.")]
    public async Task Exchange_ReportsBadInput(string input, string expected)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnCoinsAsync(player, CoinMaterial.Gold, 1);

        await world.RunAsync(new ExchangeCommand(), player, input);

        Assert.Contains(expected, world.Output);
        Assert.Equal("1 GC, 0 SC, 0 CC", CoinHelper.FormatWealth(world.State, player));
    }

    // === directions ===

    [Theory]
    [InlineData("go north")]
    [InlineData("go N")]
    [InlineData("n")]
    [InlineData("ne")]
    [InlineData("u")]
    public async Task Go_ExpandsDirections(string input)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();

        await world.RunAsync(new GoCommand(), player, input);

        Assert.Equal(TestWorld.Other, world.State.Containers.GetContainer(player));
    }

    [Theory]
    [InlineData("go west", "You can't go that way.")]
    [InlineData("go", "Usage: go <direction>")]
    public async Task Go_StaysPutOnBadInput(string input, string expected)
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();

        await world.RunAsync(new GoCommand(), player, input);

        Assert.Contains(expected, world.Output);
        Assert.Equal(TestWorld.Hub, world.State.Containers.GetContainer(player));
    }
}
