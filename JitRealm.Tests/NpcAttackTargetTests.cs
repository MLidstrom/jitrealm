using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public sealed class NpcAttackTargetTests
{
    [Theory]
    [InlineData("o", false)]
    [InlineData("bobb", false)]
    [InlineData("bobby", true)]
    [InlineData("the bobby", true)]
    public async Task AnNpcAttacksOnlyWhoItNamesInFull(string named, bool attacks)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnAsync("npcs/bobby.cs", TestWorld.Hub);

        await world.State.NpcCommands.ExecuteAsync(npc, $"attack {named}");

        Assert.Equal(attacks, world.State.Combat.IsInCombat(npc));
    }

    [Theory]
    [InlineData("npcs/lily.cs")]
    [InlineData("npcs/villager_tom.cs")]
    public void VillagersCannotAttack(string file)
    {
        var source = File.ReadAllText(Path.Combine(Repository.Root, "World", file));

        Assert.Contains("NpcCapabilities.Humanoid & ~NpcCapabilities.CanAttack", source);
    }
}
