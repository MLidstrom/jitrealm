using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>PATHING_D only knows rooms that are loaded, so the driver loads every room it can reach at start.</summary>
public sealed class RoomMapTests : IDisposable
{
    private readonly TestWorld _world;

    public RoomMapTests()
    {
        _world = TestWorld.CreateAsync().GetAwaiter().GetResult();
    }

    public void Dispose() => _world.Dispose();

    private void Room(string id, string exits, string hidden = "")
    {
        var cls = char.ToUpperInvariant(id[0]) + id[1..];
        _world.Write($"Rooms/{id}.cs", $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{cls}} : IndoorRoomBase
            {
                protected override string GetDefaultName() => "{{cls}}";
                protected override string GetDefaultDescription() => "{{cls}}.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
            {{exits}}
                };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { {{hidden}} };
            }
            """);
    }

    private bool Loaded(string id) => _world.State.Objects!.Get<IRoom>($"Rooms/{id}.cs") is not null;

    [Fact]
    public async Task EveryRoomThatCanBeReachedIsLoadedAndNoOtherIsTouched()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs" """);
        Room("mapb", """["east"] = "Rooms/mapc.cs", ["west"] = "Rooms/mapa.cs" """);
        Room("mapc", """["secret"] = "Rooms/mapd.cs" """, "\"secret\"");
        Room("mapd", "");
        Room("mape", "");

        var count = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(4, count);
        Assert.True(Loaded("mapa") && Loaded("mapb") && Loaded("mapc") && Loaded("mapd"));
        Assert.False(Loaded("mape"));
    }

    [Fact]
    public async Task ARoomThatDoesNotCompileOrIsMissingIsLeftOutAndTheRestIsStillMapped()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs", ["north"] = "Rooms/broken.cs", ["south"] = "Rooms/nofile.cs" """);
        Room("mapb", "");
        _world.Write("Rooms/broken.cs", "this is not C#");

        var count = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(2, count);
        Assert.True(Loaded("mapa") && Loaded("mapb"));
        Assert.False(Loaded("broken"));
    }

    [Fact]
    public async Task LoadingTwiceChangesNothing()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs" """);
        Room("mapb", """["west"] = "Rooms/mapa.cs" """);

        var first = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");
        var second = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(2, first);
        Assert.Equal(2, second);
    }
}
