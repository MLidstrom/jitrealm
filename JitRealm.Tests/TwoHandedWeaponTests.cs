using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Equipment;
using Xunit;

namespace JitRealm.Tests;

public sealed class TwoHandedWeaponTests
{
    private const string Greatsword = "Items/greatsword.cs";
    private const string Shield = "Items/shield.cs";

    private static async Task<TestWorld> WorldAsync()
    {
        var world = await TestWorld.CreateAsync();
        world.Write(Greatsword, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Greatsword : JitRealm.World.Std.TwoHandedWeaponBase
            {
                public override string Name => "greatsword";
                protected override string GetDefaultShortDescription() => "a greatsword";
                public override IReadOnlyList<string> Aliases => new[] { "greatsword" };
            }
            """);
        world.Write(Shield, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Shield : JitRealm.World.Std.ArmorBase
            {
                public override string Name => "shield";
                public override EquipmentSlot Slot => EquipmentSlot.OffHand;
                protected override string GetDefaultShortDescription() => "a shield";
                public override IReadOnlyList<string> Aliases => new[] { "shield" };
            }
            """);
        return world;
    }

    private static string? Held(TestWorld world, string who, EquipmentSlot slot) =>
        world.State.Equipment.GetEquipped(who, slot);

    [Fact]
    public async Task ATwoHandedWeaponTakesOffTheOffHandItem()
    {
        using var world = await WorldAsync();
        var player = await world.SpawnLivingAsync();
        world.AddSession(player, "Tester");
        var shield = await world.SpawnAsync(Shield, player);
        var sword = await world.SpawnAsync(Greatsword, player);
        await world.RunAsync(new EquipCommand(), player, "equip shield");

        await world.RunAsync(new EquipCommand(), player, "equip greatsword");

        Assert.Equal(sword, Held(world, player, EquipmentSlot.MainHand));
        Assert.Null(Held(world, player, EquipmentSlot.OffHand));
        Assert.Contains(world.State.Messages.Drain(), m => m.ToId == player && m.Content == "You remove a shield.");
        Assert.Contains(shield, world.State.Containers.GetContents(player)); // still carried
    }

    [Fact]
    public async Task AnOffHandItemCannotBeEquippedWhileHoldingATwoHandedWeapon()
    {
        using var world = await WorldAsync();
        var player = await world.SpawnLivingAsync();
        await world.SpawnAsync(Shield, player);
        var sword = await world.SpawnAsync(Greatsword, player);
        await world.RunAsync(new EquipCommand(), player, "equip greatsword");

        await world.RunAsync(new EquipCommand(), player, "equip shield");

        Assert.Equal(sword, Held(world, player, EquipmentSlot.MainHand));
        Assert.Null(Held(world, player, EquipmentSlot.OffHand));
        Assert.Contains(world.Output, line => line.Contains("both hands"));
    }

    [Fact]
    public async Task AnOffHandItemCanBeEquippedAgainAfterTheTwoHandedWeaponIsRemoved()
    {
        using var world = await WorldAsync();
        var player = await world.SpawnLivingAsync();
        var shield = await world.SpawnAsync(Shield, player);
        await world.SpawnAsync(Greatsword, player);
        await world.RunAsync(new EquipCommand(), player, "equip greatsword");
        await world.RunAsync(new UnequipCommand(), player, "unequip greatsword");

        await world.RunAsync(new EquipCommand(), player, "equip shield");

        Assert.Equal(shield, Held(world, player, EquipmentSlot.OffHand));
    }

    [Fact]
    public async Task AOneHandedWeaponAndAShieldStillWorkTogether()
    {
        using var world = await WorldAsync();
        world.CopyFromRepo("Items/iron_sword.cs");
        var player = await world.SpawnLivingAsync();
        var shield = await world.SpawnAsync(Shield, player);
        var sword = await world.SpawnAsync("Items/iron_sword.cs", player);

        await world.RunAsync(new EquipCommand(), player, "equip sword");
        await world.RunAsync(new EquipCommand(), player, "equip shield");

        Assert.Equal(sword, Held(world, player, EquipmentSlot.MainHand));
        Assert.Equal(shield, Held(world, player, EquipmentSlot.OffHand));
    }

    [Fact]
    public async Task AnNpcFollowsTheSameRules()
    {
        using var world = await WorldAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnAsync(Shield, npc);
        var sword = await world.SpawnAsync(Greatsword, npc);
        var executor = new NpcCommandExecutor(world.State, new SystemClock());

        Assert.True(await executor.ExecuteAsync(npc, "equip shield"));
        Assert.True(await executor.ExecuteAsync(npc, "equip greatsword"));
        Assert.Equal(sword, Held(world, npc, EquipmentSlot.MainHand));
        Assert.Null(Held(world, npc, EquipmentSlot.OffHand));

        Assert.False(await executor.ExecuteAsync(npc, "equip shield"));
        Assert.Null(Held(world, npc, EquipmentSlot.OffHand));
    }
}
