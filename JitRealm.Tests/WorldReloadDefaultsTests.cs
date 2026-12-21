using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>An NPC's default needs and goal follow its file when a wizard saves it, without a restart.</summary>
public sealed class WorldReloadDefaultsTests : IAsyncLifetime
{
    private const string File = "npcs/hunter.cs";

    private TestWorld _world = null!;
    private readonly InMemoryNpcMemory _memory = new();

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.State.MemorySystem = _memory.CreateSystem();
    }

    public async Task DisposeAsync()
    {
        await _world.State.MemorySystem!.DisposeAsync();
        _world.State.MemorySystem = null;
        _world.Dispose();
    }

    private static string Source(string need, int level, string goal) => $$"""
        using System.Collections.Generic;
        using JitRealm.Mud;
        using JitRealm.Mud.AI;

        public sealed class Hunter : LivingBase, IHasDefaultNeeds, IHasDefaultGoal
        {
            public override string Name => "hunter";
            public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[] { ("{{need}}", {{level}}) };
            public string? DefaultGoalType => "{{goal}}";
        }
        """;

    private void Heartbeat(string id) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(id)!).Heartbeat(_world.State.CreateContext(id));

    private async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
            await Task.Delay(50);
        Assert.True(done(), $"the database did not change in time: needs={string.Join(",", _memory.Needs.Select(n => n.NeedType))} goals={string.Join(",", _memory.Goals.Select(g => g.GoalType))}");
    }

    [Fact]
    public async Task ChangedNeedsAndGoalReachAnNpcThatIsAlreadyLoaded()
    {
        _world.Write(File, Source("hunt", NeedLevel.Primary, "patrol"));
        var id = await _world.SpawnAsync(File, TestWorld.Hub);
        Heartbeat(id); // the first heartbeat after the spawn, not 30 seconds later
        await Until(() => _memory.Needs.Any(n => n.NeedType == "hunt") && _memory.Goals.Any(g => g.GoalType == "patrol"));

        // A wizard saves the file: another need, another goal, no restart
        _world.Write(File, Source("rest", NeedLevel.Tertiary, "guard"));
        var result = await _world.State.Objects!.ApplySourceChangesAsync([File], _world.State);
        Assert.Empty(result.Errors);
        Assert.Contains(File, result.Reloaded);

        await Until(() => _memory.Needs.Any(n => n.NeedType == "rest") && _memory.Goals.Any(g => g.GoalType == "guard"));
        Assert.DoesNotContain(_memory.Needs, n => n.NeedType == "hunt");
        Assert.DoesNotContain(_memory.Goals, g => g.GoalType == "patrol");
        Assert.Equal(NeedLevel.Tertiary, _memory.Needs.Single(n => n.NeedType == "rest").Level);
    }
}
