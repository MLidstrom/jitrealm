using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Commands.Utility;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The game with the adventure layer switched off: no fighting, no monsters or arms, no levels.
/// </summary>
public sealed class PeacefulGameTests
{
    private static async Task<(TestWorld World, string Player)> PeacefulWorld()
    {
        var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("std/player.cs");
        world.State.AdventureEnabled = false;

        var player = await world.SpawnAsync("std/player.cs", TestWorld.Hub);
        world.State.Objects!.Get<IPlayer>(player)!.SetPlayerName("Alice", world.State.CreateContext(player));
        world.AddSession(player, "Alice");
        return (world, player);
    }

    [Fact]
    public async Task Nobody_may_attack_and_a_spell_or_trap_does_no_damage()
    {
        var (world, player) = await PeacefulWorld();
        using var _ = world;
        var dummy = await world.SpawnLivingAsync();
        var target = world.State.Objects!.Get<ILiving>(dummy)!;
        var hp = target.HP;
        var ctx = world.State.CreateContext(player);

        Assert.NotNull(CombatRules.RefusalReason(world.State, player, dummy));
        Assert.False(ctx.Attack(dummy));
        Assert.False(ctx.DealDamage(dummy, 10));
        Assert.Equal(hp, target.HP);
    }

    [Fact]
    public async Task A_player_has_no_bounties_or_spells_and_no_level_is_shown()
    {
        var (world, player) = await PeacefulWorld();
        using var _ = world;

        Assert.Empty(((IHasCommands)world.State.Objects!.Get<IPlayer>(player)!).LocalCommands);
        Assert.DoesNotContain("level", world.State.Objects.Get<IPlayer>(player)!.Description);

        await world.RunAsync(new ScoreCommand(), player, "score");
        await world.RunAsync(new WhoCommand(), player, "who");

        var said = string.Join("\n", world.Output);
        Assert.DoesNotContain("Level", said);
        Assert.DoesNotContain("HP", said);
    }

    [Fact]
    public void The_combat_commands_are_not_there()
    {
        var registry = CommandFactory.CreateRegistry(adventure: false);

        foreach (var name in new[] { "kill", "flee", "consider" })
            Assert.Null(registry.GetCommand(name));
        Assert.NotNull(registry.GetCommand("say"));
        Assert.NotNull(CommandFactory.CreateRegistry().GetCommand("kill"));
    }

    [Fact]
    public async Task Arms_are_not_spawned_and_a_saved_one_is_taken_out_of_the_room()
    {
        using var world = await TestWorld.CreateAsync();
        var keeper = await world.SpawnLivingAsync();
        var lying = await world.SpawnAsync("Items/iron_sword.cs", TestWorld.Hub);
        var carried = await world.SpawnAsync("Items/iron_sword.cs", keeper);
        var bread = await world.SpawnAsync("Items/bread_loaf.cs", TestWorld.Hub);

        world.State.AdventureEnabled = false;
        world.State.RemoveAdventureFromRooms();

        Assert.Null(world.State.Objects!.Get<IMudObject>(lying));
        Assert.NotNull(world.State.Objects.Get<IMudObject>(carried));
        Assert.NotNull(world.State.Objects.Get<IMudObject>(bread));
        Assert.True(await world.State.Objects.IsAdventureOnlyAsync("Items/iron_sword.cs"));
        Assert.False(await world.State.Objects.IsAdventureOnlyAsync("Items/bread_loaf.cs"));
    }

    [Fact]
    public async Task The_shipped_monsters_and_arms_are_marked_and_the_cat_is_not()
    {
        using var objects = new ShippedWorld();

        foreach (var blueprint in new[] { "npcs/goblin.cs", "npcs/wolf.cs", "npcs/barrow_wight.cs", "npcs/hollow_gnawer.cs", "Items/rusty_sword.cs", "Items/iron_helm.cs" })
            Assert.True(await objects.Manager.IsAdventureOnlyAsync(blueprint), blueprint);
        foreach (var blueprint in new[] { "npcs/cat.cs", "npcs/shopkeeper.cs", "Items/health_potion.cs", "Items/bread_loaf.cs" })
            Assert.False(await objects.Manager.IsAdventureOnlyAsync(blueprint), blueprint);
    }

    [Fact]
    public void The_layer_is_on_unless_the_settings_say_otherwise()
    {
        Assert.True(new DriverSettings().Game.AdventureLayer);
        Assert.True(new WorldState().AdventureEnabled);
    }

    private sealed class ShippedWorld : IDisposable
    {
        public ObjectManager Manager { get; } = new(Path.Combine(Repository.Root, "World"), new SystemClock());

        public void Dispose() { }
    }
}
