using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public sealed class LivingFinderTests
{
    [Theory]
    [InlineData("dummy")]           // name
    [InlineData("BOB")]             // alias, any case
    [InlineData("dum")]             // part of the name
    [InlineData("old bob the guard")] // contains an alias
    public async Task InRoom_MatchesNameAndAlias(string search)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        Assert.Equal(npc, LivingFinder.InRoom(world.State, TestWorld.Hub, search));
    }

    [Fact]
    public async Task InRoom_PrefersExactMatchOverPartial()
    {
        using var world = await TestWorld.CreateAsync();
        await world.SpawnAsync("npcs/bobby.cs", TestWorld.Hub);
        var dummy = await world.SpawnLivingAsync(); // alias "bob"

        Assert.Equal(dummy, LivingFinder.InRoom(world.State, TestWorld.Hub, "bob"));
    }

    [Fact]
    public async Task InRoom_HonoursExclusionAndIgnoresItems()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnAsync("Items/bread_loaf.cs", TestWorld.Hub);

        Assert.Null(LivingFinder.InRoom(world.State, TestWorld.Hub, "bob", excludeId: npc));
        Assert.Null(LivingFinder.InRoom(world.State, TestWorld.Hub, "bread"));
    }

    [Fact]
    public async Task Find_DoesNotMatchAliasInsideSearchUnlessAsked()
    {
        using var world = await TestWorld.CreateAsync();
        await world.SpawnLivingAsync();

        var found = LivingFinder.Find(
            world.State, world.State.Objects!.ListInstanceIds(), "bobcat", (_, obj) => obj is ILiving);

        Assert.Null(found);
    }
}
