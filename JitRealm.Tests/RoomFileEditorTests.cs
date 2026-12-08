using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

public sealed class RoomFileEditorTests : IDisposable
{
    private const string Room = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class Cellar : IndoorRoomBase
        {
            protected override string GetDefaultName() => "Cellar";
            protected override string GetDefaultDescription() => "A cellar.";
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
            {
                ["up"] = "Rooms/hub",
                ["north"] = "Rooms/other"
            };
        }
        """;

    private readonly string _path = Path.GetTempFileName();

    public RoomFileEditorTests() => File.WriteAllText(_path, Room);

    public void Dispose() => File.Delete(_path);

    private string Content => File.ReadAllText(_path);

    [Fact]
    public async Task HideExit_AddsPropertyOnceAndExtendsIt()
    {
        Assert.True((await RoomFileEditor.HideExitAsync(_path, "north")).Success);
        Assert.True((await RoomFileEditor.HideExitAsync(_path, "up")).Success);
        Assert.True((await RoomFileEditor.HideExitAsync(_path, "north")).Success);

        Assert.Contains("HiddenExits => new HashSet<string> { \"north\", \"up\" };", Content);
        Assert.Equal(2, RoomFileEditor.GetExits(_path).Count);
    }

    [Fact]
    public async Task HideExit_ProducesARoomThatCompiles()
    {
        using var world = await TestWorld.CreateAsync();
        await RoomFileEditor.HideExitAsync(_path, "north");
        world.Write("Rooms/cellar.cs", Content);

        var room = await world.State.Objects!.LoadAsync<IRoom>("Rooms/cellar.cs", world.State);

        Assert.Equal(new[] { "north" }, room!.HiddenExits);
    }

    [Fact]
    public async Task RemoveExit_AlsoUnhidesIt()
    {
        await RoomFileEditor.HideExitAsync(_path, "north");

        Assert.True((await RoomFileEditor.RemoveExitAsync(_path, "north")).Success);

        Assert.DoesNotContain("north", Content);
    }

    [Fact]
    public async Task AddExit_LeavesHiddenExitsAlone()
    {
        // HiddenExits declared before Exits must not be read as the exit dictionary
        File.WriteAllText(_path, Room.Replace(
            "    public override IReadOnlyDictionary",
            "    public override IReadOnlySet<string> HiddenExits => new() { \"up\" };\n    public override IReadOnlyDictionary"));

        Assert.True((await RoomFileEditor.AddExitAsync(_path, "south", "Rooms/hub")).Success);

        Assert.Contains("HiddenExits => new() { \"up\" };", Content);
        Assert.Equal("Rooms/hub", RoomFileEditor.GetExits(_path)["south"]);
    }
}
