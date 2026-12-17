using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>An NPC sees of a room what a player sees: a hidden exit is not named to it.</summary>
public sealed class NpcRoomViewTests : IAsyncLifetime
{
    private const string Secret = "Rooms/secret.cs";

    private TestWorld _world = null!;
    private string _npc = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.Write(Secret, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Secret : IndoorRoomBase
            {
                protected override string GetDefaultName() => "The Study";
                protected override string GetDefaultDescription() => "A study.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
                    ["north"] = "Rooms/other.cs",
                    ["bookcase"] = "Rooms/other.cs"
                };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "bookcase" };
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(Secret, _world.State);
        _npc = await _world.SpawnLivingAsync(Secret);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private Task<JitRealm.Mud.AI.NpcContext> SeeAsync() =>
        _world.State.CreateContext(_npc).BuildNpcContextAsync(_world.State.Objects!.Get<ILiving>(_npc)!);

    [Fact]
    public async Task AHiddenExitIsNotInWhatTheNpcSees()
    {
        var seen = await SeeAsync();

        Assert.Equal(new[] { "north" }, seen.RoomExits);
        Assert.DoesNotContain("bookcase", seen.BuildEnvironmentDescription());
        Assert.DoesNotContain("bookcase", seen.BuildActionInstructions());
    }

    [Fact]
    public async Task AFailedMoveDoesNotNameTheHiddenExit()
    {
        await _world.State.NpcCommands.ExecuteAsync(_npc, "go west");

        var feedback = string.Join("\n", (await SeeAsync()).LastActionResults);

        Assert.Contains("north", feedback);
        Assert.DoesNotContain("bookcase", feedback);
    }

    [Fact]
    public async Task TheNpcSeesTheRoomAsLookShowsIt()
    {
        _world.CopyFromRepo("std/player.cs");
        var player = await _world.SpawnAsync("std/player.cs", Secret);
        _world.AddSession(player, "Alice");
        var state = _world.State.CreateContext(player).State;
        state.Set("pose", "leaning on the shelves");
        state.Set("pose_room", Secret);
        await _world.SpawnLivingAsync(Secret);
        await _world.SpawnLivingAsync(Secret);

        var seen = (await SeeAsync()).BuildEnvironmentDescription();
        var shown = JitRealm.Mud.RoomView.Of(_world.State, _world.State.Objects!.Get<IRoom>(Secret)!, _npc);

        Assert.Contains("Players here: Alice", seen);
        Assert.Contains("Alice's pose: \"leaning on the shelves\"", seen);
        var others = string.Join(", ", JitRealm.Mud.RoomView.Group(shown.Present
            .Where(e => e.Kind == JitRealm.Mud.RoomViewKind.Living).Select(e => (e.Name, e.IsProperName))));
        Assert.Contains($"Others here: {others}", seen);
        Assert.Contains("2 dummies", others);
    }
}
