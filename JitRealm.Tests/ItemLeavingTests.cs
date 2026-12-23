using JitRealm.Mud;
using JitRealm.Mud.Commands.Equipment;
using JitRealm.Mud.Commands.Inventory;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What leaves its wearer is no longer worn, whichever way it goes.</summary>
public sealed class ItemLeavingTests
{
    private const string Sword = "Items/iron_sword.cs";

    private static async Task<(TestWorld World, string Player, string Sword)> ArmedAsync()
    {
        var world = await TestWorld.CreateAsync();
        var player = await world.SpawnLivingAsync();
        world.AddSession(player, "Tester");
        var sword = await world.SpawnAsync(Sword, player);
        await world.RunAsync(new EquipCommand(), player, "equip sword");
        Assert.Contains(sword, world.State.Equipment.GetAllEquipped(player).Values);
        return (world, player, sword);
    }

    [Fact]
    public async Task DroppingTakesItOff()
    {
        var (world, player, sword) = await ArmedAsync();
        using var _ = world;

        await world.RunAsync(new DropCommand(), player, "drop sword");

        Assert.DoesNotContain(sword, world.State.Equipment.GetAllEquipped(player).Values);
    }

    [Fact]
    public async Task GivingTakesItOff()
    {
        var (world, player, sword) = await ArmedAsync();
        using var _ = world;
        await world.SpawnAsync("npcs/bobby.cs", TestWorld.Hub);

        await world.RunAsync(new GiveCommand(), player, "give sword to bobby");

        Assert.DoesNotContain(sword, world.State.Equipment.GetAllEquipped(player).Values);
    }

    // The shop, other world code, NPC commands and wizards all move things through the containers
    [Fact]
    public async Task MovingOrRemovingTakesItOff()
    {
        var (world, player, sword) = await ArmedAsync();
        using var _ = world;

        world.State.CreateContext(player).Move(sword, TestWorld.Hub);
        Assert.DoesNotContain(sword, world.State.Equipment.GetAllEquipped(player).Values);

        world.State.Containers.Move(sword, player);
        await world.RunAsync(new EquipCommand(), player, "equip sword");
        world.State.Containers.Remove(sword);
        Assert.DoesNotContain(sword, world.State.Equipment.GetAllEquipped(player).Values);
    }

    [Fact]
    public async Task MovingToWhereItAlreadyIsKeepsItOn()
    {
        var (world, player, sword) = await ArmedAsync();
        using var _ = world;

        world.State.Containers.Move(sword, player);

        Assert.Contains(sword, world.State.Equipment.GetAllEquipped(player).Values);
    }
}
