using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Rooms made and linked in the game keep a floor plan whose doors match the exits.</summary>
public class RoomBuildingPlanTests
{
    private const string Wizard = "player#1";

    private static async Task AssertPlanAsync(TestWorld world, string roomId, params string[] exits)
    {
        var room = await world.State.Objects!.LoadAsync<IRoom>(roomId, world.State);

        var check = world.State.FloorPlans.Check(room!);

        Assert.NotNull(check);
        Assert.Empty(check!.Errors);
        Assert.NotNull(check!.Plan);
        Assert.Equal(exits.Order(), room!.Exits.Keys.Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateDigLinkAndUnlink_KeepThePlanInStep(bool outdoor)
    {
        using var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("templates/room.template");
        world.CopyFromRepo("templates/outdoor_room.template");
        world.CopyFromRepo("data/tiles.json");
        world.AddSession(Wizard, "Mats", wizard: true);

        await world.RunAsync(new CreateCommand(), Wizard,
            outdoor ? "create room Rooms/first outdoor" : "create room Rooms/first");
        var first = await world.State.Objects!.LoadAsync<IRoom>("Rooms/first.cs", world.State);
        world.State.Containers.Add(first.Id, Wizard);
        await AssertPlanAsync(world, first.Id);

        await world.RunAsync(new DigCommand(), Wizard, "dig north Rooms/second --force");
        await AssertPlanAsync(world, "Rooms/first.cs", "north");
        await AssertPlanAsync(world, "Rooms/second.cs", "south");

        await world.RunAsync(new LinkCommand(), Wizard, "link east Rooms/second --force");
        await AssertPlanAsync(world, "Rooms/first.cs", "north", "east");
        await AssertPlanAsync(world, "Rooms/second.cs", "south", "west");

        await world.RunAsync(new UnlinkCommand(), Wizard, "unlink north --both");
        await AssertPlanAsync(world, "Rooms/first.cs", "east");
        await AssertPlanAsync(world, "Rooms/second.cs", "west");
    }
}
