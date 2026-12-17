using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using Xunit;

namespace JitRealm.Tests;

/// <summary>A shopkeeper greets a player who walks in.</summary>
public sealed class GreetingTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync() => _world = await TestWorld.CreateAsync();

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task WalkingInGetsAGreetingFromTheKeeper()
    {
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("npcs/shopkeeper.cs");
        await _world.State.Objects!.LoadAsync<IRoom>(TestWorld.Other, _world.State);
        var keeper = await _world.SpawnAsync("npcs/shopkeeper.cs", TestWorld.Other);
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(player, "Alice");

        var hub = await _world.State.Objects.LoadAsync<IRoom>(TestWorld.Hub, _world.State);
        await Movement.TravelAsync(_world.CommandContextFor(player), hub, TestWorld.Other, null, null);

        // The greeting comes a second later
        await Task.Delay(1100);
        var call = Assert.Single(_world.State.CallOuts.GetDueCallouts(), c => c.TargetId == keeper);
        Assert.Equal("Greet", call.MethodName);
    }
}
