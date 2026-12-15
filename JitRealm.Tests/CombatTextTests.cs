using JitRealm.Mud;
using JitRealm.Mud.Commands.Combat;
using Xunit;

namespace JitRealm.Tests;

/// <summary>How fights read: the creature is "the dummy", with a capital at the start of a line.</summary>
public sealed class CombatTextTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    private sealed class LaterClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset Now => now;
    }

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    [Fact]
    public async Task KillNamesTheTargetWithAnArticle()
    {
        var alice = await PlayerAsync("Alice");
        await _world.SpawnLivingAsync();

        await _world.RunAsync(new KillCommand(), alice, "kill dummy");

        Assert.Contains("You attack the dummy!", _world.Output);
    }

    [Fact]
    public async Task ARoundReadsWithTheCreatureNamedProperly()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        var dummy = await _world.SpawnLivingAsync();
        State.Combat.Engage(dummy, alice, State.Clock.Now);
        var lines = new List<(string To, string Text)>();

        State.Combat.ProcessCombatRounds(State, new LaterClock(State.Clock.Now.AddMinutes(5)), (to, text) => lines.Add((to, text)));

        Assert.Contains(lines, l => l.To == alice && l.Text.StartsWith("The dummy attacks you for "));
        Assert.Contains(lines, l => l.To == bob && l.Text.StartsWith("The dummy attacks Alice!"));
    }
}
