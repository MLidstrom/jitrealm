using JitRealm.Mud;
using JitRealm.Mud.Commands.Equipment;
using JitRealm.Mud.Diagnostics;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The hollow gnawer must be beatable by a new player: level 1, the rusty sword and a shield. The fights are
/// real ones (the combat scheduler and the heartbeats that heal), played to the end many times.
/// </summary>
public sealed class HollowBalanceTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        foreach (var file in new[] { "std/player.cs", "npcs/hollow_gnawer.cs", "Items/gnawer_fang.cs", "Items/rusty_sword.cs", "Items/iron_shield.cs" })
            _world.CopyFromRepo(file);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerWithAsync(params string[] items)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Newbie", State.CreateContext(id));
        _world.AddSession(id, "Newbie");
        foreach (var item in items)
        {
            await _world.SpawnAsync(item, id);
            await _world.RunAsync(new EquipCommand(), id, "equip " + (item.Contains("shield") ? "shield" : "sword"));
        }
        return id;
    }

    /// <summary>Fights the gnawer to the end. Returns the player's HP afterwards, or 0 if the player died.</summary>
    private async Task<int> FightAsync(string player)
    {
        var clock = new ManualClock(State.Clock.Now);
        var gnawer = await _world.SpawnAsync("npcs/hollow_gnawer.cs", TestWorld.Hub);
        State.CreateContext(player, clock).HealTarget(player, 999);
        State.Combat.Engage(player, gnawer, clock.Now);

        for (var second = 1; second <= 600; second++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            State.Combat.ProcessCombatRounds(State, clock, (_, _) => { });
            if (second % 2 == 0)
            {
                foreach (var id in new[] { player, gnawer })
                    if (State.Objects!.Get<IMudObject>(id) is IHeartbeat { } beating && State.Objects.Get<ILiving>(id)!.IsAlive)
                        beating.Heartbeat(State.CreateContext(id, clock));
            }

            if (!State.Objects!.Get<ILiving>(gnawer)!.IsAlive)
                return State.Objects.Get<ILiving>(player)!.HP;
            if (!State.Objects.Get<ILiving>(player)!.IsAlive)
                return 0;
        }

        return 0;
    }

    [Fact]
    public async Task ALevelOnePlayerWithSwordAndShieldAlwaysBeatsTheGnawer()
    {
        var player = await PlayerWithAsync("Items/rusty_sword.cs", "Items/iron_shield.cs");
        Assert.Equal(1, State.Objects!.Get<IPlayer>(player)!.Level);

        var left = new List<int>();
        for (var fight = 0; fight < 30; fight++)
        {
            left.Add(await FightAsync(player));
            State.Combat.EndCombat(player);
        }

        Assert.All(left, hp => Assert.True(hp > 0, "the player died"));
        // And it is a fight, not a walk: the gnawer does hurt
        Assert.True(left.Min() < 110, "the gnawer never hurt the player");
    }
}
