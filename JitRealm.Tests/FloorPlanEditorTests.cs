using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>A new room has a floor plan, and dig, link and unlink keep its doors in step with the exits.</summary>
public sealed class FloorPlanEditorTests
{
    private static readonly string[] Directions =
    [
        "north", "south", "east", "west", "northeast", "northwest", "southeast", "southwest",
        "up", "down", "in", "out", "enter", "exit"
    ];

    private static string FromTemplate(string template) =>
        File.ReadAllText(Path.Combine(Repository.Root, "World", "templates", template))
            .Replace("{{NAME}}", "New")
            .Replace("{{CLASS_NAME}}", "NewRoom")
            .Replace("{{DESCRIPTION}}", "A new room.");

    private static async Task<IReadOnlyList<string>> FaultsAsync(string source, int doors)
    {
        using var world = await TestWorld.CreateAsync();
        world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        world.Write("Rooms/new.cs", source);
        var room = await world.State.Objects!.LoadAsync<IRoom>("Rooms/new.cs", world.State);
        var result = world.State.FloorPlans.Check(room)!;
        if (result.Errors.Count == 0)
            Assert.Equal(doors, result.Plan!.Doors.Count);
        return result.Errors;
    }

    [Theory]
    [InlineData("room.template")]
    [InlineData("outdoor_room.template")]
    public async Task ANewRoomHasASoundPlan(string template) => Assert.Empty(await FaultsAsync(FromTemplate(template), 0));

    [Theory]
    [InlineData("room.template")]
    [InlineData("outdoor_room.template")]
    public async Task EveryExitGetsADoorAndLosesItAgain(string template)
    {
        var path = Path.Combine(Path.GetTempPath(), $"jitrealm-plan-{Guid.NewGuid():N}.cs");
        try
        {
            var empty = FromTemplate(template);
            await File.WriteAllTextAsync(path, empty);

            foreach (var direction in Directions)
                Assert.True((await RoomFileEditor.AddExitAsync(path, direction, "Rooms/hub.cs")).Success, direction);
            Assert.Empty(await FaultsAsync(await File.ReadAllTextAsync(path), Directions.Length));

            foreach (var direction in Directions)
                Assert.True((await RoomFileEditor.RemoveExitAsync(path, direction)).Success, direction);
            var after = await File.ReadAllTextAsync(path);
            Assert.Empty(await FaultsAsync(after, 0));
            // The walls and the grass are whole again
            Assert.Equal(Rows(empty), Rows(after));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ADoorIsOnTheSideItsDirectionNames()
    {
        var rows = Rows(FloorPlanEditor.AddDoor(FloorPlanEditor.AddDoor(FromTemplate("room.template"), "north"), "west"));

        Assert.Equal('N', rows[0][7]);
        Assert.Equal('W', rows[7][0]);
    }

    [Fact]
    public void ADoorOpensTheWallOutsideItAndClosesItAgain()
    {
        var empty = FromTemplate("room.template");

        var north = FloorPlanEditor.AddDoor(empty, "north");
        var east = FloorPlanEditor.AddDoor(empty, "east");

        Assert.Contains("(7, 0, \"n\", \"wall_wood\", \"wall_wood\", \"door\")", north);
        // The far side of the last column is the west edge of the column beyond it
        Assert.Contains("(15, 7, \"w\", \"wall_wood\", \"wall_wood\", \"door\")", east);
        Assert.DoesNotContain("\"door\"", FloorPlanEditor.RemoveDoor(north, "north"));
        Assert.DoesNotContain("\"door\"", FloorPlanEditor.RemoveDoor(east, "east"));
    }

    [Fact]
    public void ARoomWithoutAPlanIsLeftAlone()
    {
        const string source = "public sealed class Plain : IndoorRoomBase { }";

        Assert.Equal(source, FloorPlanEditor.AddDoor(source, "north"));
        Assert.Equal(source, FloorPlanEditor.RemoveDoor(source, "north"));
    }

    private static List<string> Rows(string source) =>
        System.Text.RegularExpressions.Regex.Matches(source, "^\\s*\"([^\"]{15})\",\\s*$", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value)
            .ToList();
}
