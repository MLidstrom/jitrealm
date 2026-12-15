using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Combat;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Who may attack whom: no fights between players, none against wizards or the village's own.</summary>
public sealed class CombatRulesTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("std/npc.cs");
        _world.Write("npcs/keeper.cs", """
            using JitRealm.Mud;

            public sealed class Keeper : NPCBase
            {
                public override string Name => "keeper";
            }
            """);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name, bool wizard = false)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name, wizard);
        return id;
    }

    [Fact]
    public async Task APlayerCannotAttackAnotherPlayer()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new KillCommand(), alice, "kill Bob");

        Assert.Null(State.Combat.GetCombatTarget(alice));
        Assert.Null(State.Combat.GetCombatTarget(bob));
        Assert.Contains("Fighting other players is not allowed.", _world.Output);
        Assert.False(State.CreateContext(alice).Attack(bob));
    }

    [Fact]
    public async Task NobodyCanAttackAWizard()
    {
        var alice = await PlayerAsync("Alice");
        var wizard = await PlayerAsync("Merlin", wizard: true);
        var npc = await _world.SpawnLivingAsync();

        await _world.RunAsync(new KillCommand(), alice, "kill Merlin");

        Assert.Null(State.Combat.GetCombatTarget(alice));
        Assert.Contains("You cannot attack a wizard.", _world.Output);
        Assert.False(State.CreateContext(npc).Attack(wizard));
    }

    [Fact]
    public async Task APeacefulNpcCannotBeAttackedByAPlayerOrAnNpc_ButAWizardMay()
    {
        var alice = await PlayerAsync("Alice");
        var wizard = await PlayerAsync("Merlin", wizard: true);
        var keeper = await _world.SpawnAsync("npcs/keeper.cs", TestWorld.Hub);
        var other = await _world.SpawnLivingAsync();

        await _world.RunAsync(new KillCommand(), alice, "kill keeper");
        Assert.Null(State.Combat.GetCombatTarget(alice));
        Assert.Contains("You cannot bring yourself to attack the keeper.", _world.Output);
        Assert.False(State.CreateContext(other).Attack(keeper));

        await _world.RunAsync(new KillCommand(), wizard, "kill keeper");
        Assert.Equal(keeper, State.Combat.GetCombatTarget(wizard));
    }

    [Fact]
    public async Task APlayerCanStillAttackAMonster_AndAMonsterCanAttackAPlayer()
    {
        var alice = await PlayerAsync("Alice");
        var dummy = await _world.SpawnLivingAsync();   // not peaceful

        await _world.RunAsync(new KillCommand(), alice, "kill dummy");
        Assert.Equal(dummy, State.Combat.GetCombatTarget(alice));

        State.Combat.EndCombat(alice);
        Assert.True(State.CreateContext(dummy).Attack(alice));
    }

    [Fact]
    public async Task TheRuleAnswersForEachPairOfAttackerAndTarget()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        var keeper = await _world.SpawnAsync("npcs/keeper.cs", TestWorld.Hub);
        var monster = await _world.SpawnLivingAsync();

        Assert.NotNull(CombatRules.RefusalReason(State, alice, bob));       // player against player
        Assert.NotNull(CombatRules.RefusalReason(State, monster, keeper));  // anyone against the village's own
        Assert.Null(CombatRules.RefusalReason(State, monster, alice));      // monster against player
        Assert.Null(CombatRules.RefusalReason(State, alice, monster));      // player against monster
    }
}
