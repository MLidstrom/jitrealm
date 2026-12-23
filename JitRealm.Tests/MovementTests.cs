using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

public sealed class MovementTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private sealed class TravelTo(string dest) : CommandBase
    {
        public bool Result;
        public override string Name => "travel";
        public override string Description => "test";
        public override string Usage => "travel";
        public override string Category => "Test";
        public override async Task ExecuteAsync(CommandContext ctx, string[] args)
        {
            var room = await ctx.State.Objects!.LoadAsync<IRoom>(TestWorld.Hub, ctx.State);
            Result = await Movement.TravelAsync(ctx, room, dest, "east", "west");
        }
    }

    [Fact]
    public async Task AnExitToARoomThatDoesNotExistKeepsThePlayerWhereTheyAreAndSaysSo()
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Alice", _world.State.CreateContext(id));
        _world.AddSession(id, "Alice");
        var command = new TravelTo("Rooms/not_built.cs");

        await _world.RunAsync(command, id, "travel");

        Assert.False(command.Result);
        Assert.Equal(TestWorld.Hub, _world.State.Containers.GetContainer(id));
        Assert.Contains(_world.Output, o => o.Contains("can't go that way"));
    }
}
