using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

public sealed class RoomListingTests
{
    [Fact]
    public async Task SomeoneWithAProperNameIsListedByName_OthersWithAnArticle()
    {
        using var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("std/player.cs");
        world.Write("npcs/tom.cs", """
            using JitRealm.Mud;

            public sealed class Tom : LivingBase
            {
                public override string Name => "farmer";
                public override string? ProperName => "Tom";
            }
            """);

        var alice = await world.SpawnAsync("std/player.cs", TestWorld.Hub);
        world.AddSession(alice, "Alice");
        await world.SpawnAsync("npcs/tom.cs", TestWorld.Hub);
        await world.SpawnLivingAsync();

        await world.RunAsync(new LookCommand(), alice, "look");

        Assert.Contains("You see: Tom, a dummy", world.Output);
    }
}
