using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Equipment;
using JitRealm.Mud.Commands.Inventory;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What is done with an item is seen by all in the room, in one line for each.</summary>
public sealed class CarriedItemTextTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _alice = await PlayerAsync("Alice");
        _bob = await PlayerAsync("Bob");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private async Task<(string[] Alice, string[] Bob)> DoAsync(ICommand command, string input)
    {
        _world.State.Messages.Drain();
        await _world.RunAsync(command, _alice, input);
        var messages = _world.State.Messages.Drain().ToList();
        return (Lines(_alice), Lines(_bob));

        string[] Lines(string id) => messages.Where(m => m.ToId == id).Select(m => m.Content).ToArray();
    }

    [Fact]
    public async Task EquippingAndRemovingASwordIsOneLineForEachInTheRoom()
    {
        await _world.SpawnAsync("Items/iron_sword.cs", _alice);

        var (alice, bob) = await DoAsync(new EquipCommand(), "equip sword");
        Assert.Equal(new[] { "You draw the iron sword, testing its balance." }, alice);
        Assert.Equal(new[] { "Alice draws the iron sword, testing its balance." }, bob);

        (alice, bob) = await DoAsync(new UnequipCommand(), "unequip sword");
        Assert.Equal(new[] { "You sheathe the iron sword." }, alice);
        Assert.Equal(new[] { "Alice sheathes the iron sword." }, bob);
    }

    [Fact]
    public async Task GettingAndDroppingAnItemIsSeenByTheOthers()
    {
        _world.CopyFromRepo("Items/leather_vest.cs");
        await _world.SpawnAsync("Items/leather_vest.cs", TestWorld.Hub);

        var (alice, bob) = await DoAsync(new GetCommand(), "get vest");
        Assert.Equal(new[] { "You pick up a worn leather vest." }, alice);
        Assert.Equal(new[] { "Alice picks up a worn leather vest." }, bob);

        (alice, bob) = await DoAsync(new DropCommand(), "drop vest");
        Assert.Equal(new[] { "You drop a worn leather vest." }, alice);
        Assert.Equal(new[] { "Alice drops a worn leather vest." }, bob);
    }

    [Fact]
    public async Task EatingIsSeenByTheOthers()
    {
        _world.CopyFromRepo("Items/bread_loaf.cs");
        await _world.SpawnAsync("Items/bread_loaf.cs", _alice);

        var (alice, bob) = await DoAsync(new EatCommand(), "eat bread");

        Assert.Equal(new[] { "You tear off a chunk of bread and eat it.", "You feel better." }, alice);
        Assert.Equal(new[] { "Alice tears off a chunk of bread and eats it." }, bob);
    }
}
