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

    [Fact(Skip = "Known bug: \"give 5 gold coins to bob\" gives the whole pile. " +
                 "FindItem strips the quantity and GiveCommand never reads it.")]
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

    [Theory(Skip = "Known bug: weapons implement IStackable, so drop/give destruct the instance " +
                   "and clone a new one. Instance state is lost.")]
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
