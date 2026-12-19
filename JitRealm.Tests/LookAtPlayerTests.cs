using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What <c>look &lt;player&gt;</c> shows: an adventurer has a level and HP, a wizard is just "the Wizard".</summary>
public sealed class LookAtPlayerTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync(string name, bool wizard = false)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name, wizard: wizard);
        return id;
    }

    [Fact]
    public async Task AWizardIsShownAsTheWizardWithoutLevelOrHp()
    {
        var viewer = await PlayerAsync("Bob");
        await PlayerAsync("Mason", wizard: true);

        await _world.RunAsync(new LookCommand(), viewer, "look mason");

        Assert.Contains(_world.Output, line => line.Contains("Mason the Wizard"));
        Assert.DoesNotContain(_world.Output, line => line.Contains("adventurer") || line.Contains("HP:"));
    }

    [Fact]
    public async Task AnAdventurerIsStillShownWithLevelAndHp()
    {
        var viewer = await PlayerAsync("Bob");
        await PlayerAsync("Anna");

        await _world.RunAsync(new LookCommand(), viewer, "look anna");

        Assert.Contains(_world.Output, line => line.Contains("Anna the level 1 adventurer"));
        Assert.Contains(_world.Output, line => line.Contains("HP:"));
    }
}
