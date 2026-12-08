using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public sealed class CoinAndStackHelperTests
{
    private const string Coin = "Items/coin.cs";
    private const string Bread = "Items/bread_loaf.cs";

    [Theory]
    [InlineData("50 gold", 50, CoinMaterial.Gold)]
    [InlineData("100 gc", 100, CoinMaterial.Gold)]
    [InlineData("25 silver coins", 25, CoinMaterial.Silver)]
    [InlineData("  3  COPPER coin ", 3, CoinMaterial.Copper)]
    public void ParseCoinCommand_ParsesAmountAndMaterial(string input, int amount, CoinMaterial material)
    {
        Assert.Equal((amount, material), CoinHelper.ParseCoinCommand(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("gold")]
    [InlineData("0 gold")]
    [InlineData("-5 gold")]
    [InlineData("5 wooden")]
    public void ParseCoinCommand_ReturnsNullForInvalidInput(string input)
    {
        Assert.Null(CoinHelper.ParseCoinCommand(input));
    }

    [Theory]
    [InlineData("gold", CoinMaterial.Gold)]
    [InlineData("SC", CoinMaterial.Silver)]
    [InlineData("copper coins", CoinMaterial.Copper)]
    public void ParseMaterial_AcceptsNamesAndAbbreviations(string input, CoinMaterial material)
    {
        Assert.Equal(material, CoinHelper.ParseMaterial(input));
    }

    [Theory]
    [InlineData(0, "0 CC")]
    [InlineData(99, "99 CC")]
    [InlineData(10000, "1 GC")]
    [InlineData(15003, "1 GC, 50 SC, 3 CC")]
    public void FormatPrice_BreaksDownCopper(int copper, string expected)
    {
        Assert.Equal(expected, CoinHelper.FormatPrice(copper));
    }

    [Fact]
    public async Task AddCoins_MergesSameMaterialAndKeepsOthersApart()
    {
        using var world = await TestWorld.CreateAsync();

        var first = await CoinHelper.AddCoinsAsync(world.State, "purse", 5, CoinMaterial.Gold);
        var second = await CoinHelper.AddCoinsAsync(world.State, "purse", 3, CoinMaterial.Gold);
        await CoinHelper.AddCoinsAsync(world.State, "purse", 7, CoinMaterial.Silver);

        Assert.Equal(first, second);
        Assert.Equal(2, world.State.Containers.GetContents("purse").Count);
        Assert.Equal("8 GC, 7 SC, 0 CC", CoinHelper.FormatWealth(world.State, "purse"));
        Assert.Equal(80700, CoinHelper.GetTotalCopperValue(world.State, "purse"));
    }

    [Fact]
    public async Task DeductCoins_MakesChangeFromLargerCoin()
    {
        using var world = await TestWorld.CreateAsync();
        await world.SpawnCoinsAsync("purse", CoinMaterial.Gold, 1);

        Assert.True(await CoinHelper.DeductCoinsAsync(world.State, "purse", 1));

        Assert.Equal("0 GC, 99 SC, 99 CC", CoinHelper.FormatWealth(world.State, "purse"));
    }

    [Fact]
    public async Task DeductCoins_RefusesWhenFundsAreShort()
    {
        using var world = await TestWorld.CreateAsync();
        await world.SpawnCoinsAsync("purse", CoinMaterial.Silver, 2);

        Assert.False(await CoinHelper.DeductCoinsAsync(world.State, "purse", 201));

        Assert.Equal(200, CoinHelper.GetTotalCopperValue(world.State, "purse"));
    }

    [Theory]
    [InlineData(4)]  // partial pile
    [InlineData(10)] // whole pile
    public async Task TransferCoins_MergesAtDestinationAndKeepsMaterial(int amount)
    {
        using var world = await TestWorld.CreateAsync();
        await world.SpawnCoinsAsync("from", CoinMaterial.Silver, 10);
        await world.SpawnCoinsAsync("to", CoinMaterial.Silver, 1);

        Assert.True(await CoinHelper.TransferCoinsAsync(world.State, "from", "to", amount, CoinMaterial.Silver));

        Assert.Equal(10 - amount, CoinHelper.GetCoinAmount(world.State, "from", CoinMaterial.Silver));
        Assert.Equal(1 + amount, CoinHelper.GetCoinAmount(world.State, "to", CoinMaterial.Silver));
        Assert.Single(world.State.Containers.GetContents("to"));
    }

    [Fact]
    public async Task TransferStack_SplitsAndPreservesCoinMaterial()
    {
        using var world = await TestWorld.CreateAsync();
        var pile = await world.SpawnCoinsAsync("from", CoinMaterial.Copper, 10);
        var coins = world.State.Objects!.Get<IStackable>(pile)!;

        Assert.True(await StackHelper.TransferStackAsync(world.State, "from", "to", coins, pile, 4));

        Assert.Equal(6, CoinHelper.GetCoinAmount(world.State, "from", CoinMaterial.Copper));
        Assert.Equal(4, CoinHelper.GetCoinAmount(world.State, "to", CoinMaterial.Copper));
    }

    [Fact]
    public async Task TransferStack_MergesWholeStackAndDestructsSource()
    {
        using var world = await TestWorld.CreateAsync();
        var source = await world.SpawnAsync(Bread, "from", ("amount", 3));
        await world.SpawnAsync(Bread, "to", ("amount", 2));
        var stack = world.State.Objects!.Get<IStackable>(source)!;

        Assert.True(await StackHelper.TransferStackAsync(world.State, "from", "to", stack, source, 3));

        Assert.Empty(world.State.Containers.GetContents("from"));
        Assert.Equal(5, world.AmountIn("to", Bread));
        Assert.Null(world.State.Objects.Get<IMudObject>(source));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task TransferStack_RejectsAmountOutsideStack(int amount)
    {
        using var world = await TestWorld.CreateAsync();
        var source = await world.SpawnAsync(Bread, "from", ("amount", 3));
        var stack = world.State.Objects!.Get<IStackable>(source)!;

        Assert.False(await StackHelper.TransferStackAsync(world.State, "from", "to", stack, source, amount));

        Assert.Equal(3, world.AmountIn("from", Bread));
    }

    [Fact]
    public async Task AddStack_CreatesThenMerges()
    {
        using var world = await TestWorld.CreateAsync();

        await StackHelper.AddStackAsync(world.State, "bag", Bread, Bread, 2);
        await StackHelper.AddStackAsync(world.State, "bag", Bread, Bread, 3);

        Assert.Single(world.State.Containers.GetContents("bag"));
        Assert.Equal(5, world.AmountIn("bag", Bread));
        Assert.Equal(0, world.AmountIn("bag", Coin));
    }

    [Theory]
    [InlineData("Items/coin.cs#000001", "Items/coin.cs")]
    [InlineData("Rooms/start.cs", "Rooms/start.cs")]
    public void GetBlueprintId_StripsInstanceNumber(string instanceId, string expected)
    {
        Assert.Equal(expected, StackHelper.GetBlueprintId(instanceId));
    }
}
