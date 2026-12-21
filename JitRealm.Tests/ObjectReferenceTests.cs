using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>How wizard commands find what a name refers to.</summary>
public sealed class ObjectReferenceTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        foreach (var file in new[] { "std/player.cs", "npcs/lily.cs", "npcs/villager_tom.cs" })
            _world.CopyFromRepo(file);
        _world.Write(TestWorld.Other, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Other : IndoorRoomBase
            {
                protected override string GetDefaultName() => "Elsewhere";
                protected override string GetDefaultDescription() => "Another room.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>(TestWorld.Other, _world.State);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    // Lily has the alias "tom's daughter", which contains "tom"
    [Fact]
    public async Task AnExactNameComesBeforeOneThatOnlyContainsTheWord()
    {
        var wizard = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(wizard, "Wiz", wizard: true);
        var lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);
        var tom = await _world.SpawnAsync("npcs/villager_tom.cs", TestWorld.Other);

        await _world.RunAsync(new SummonCommand(), wizard, "summon tom");

        Assert.Equal(TestWorld.Hub, _world.State.Containers.GetContainer(tom));
        Assert.Equal(TestWorld.Hub, _world.State.Containers.GetContainer(lily));
    }

    // goto searches everything that exists, exact names first, so "tom" is Tom and not Lily next to the wizard
    [Theory]
    [InlineData("goto tom", TestWorld.Other)]
    [InlineData("goto lily", TestWorld.Hub)]
    [InlineData("goto daughter", TestWorld.Hub)]
    public async Task GotoFindsTheLivingTheNameMeans(string input, string expectedRoom)
    {
        var wizard = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(wizard, "Wiz", wizard: true);
        await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);
        await _world.SpawnAsync("npcs/villager_tom.cs", TestWorld.Other);
        // Start somewhere else so that arriving where Lily is also counts as a move
        if (expectedRoom == TestWorld.Hub)
            _world.State.Containers.Move(wizard, TestWorld.Other);

        await _world.RunAsync(new GotoCommand(), wizard, input);

        Assert.Equal(expectedRoom, _world.State.Containers.GetContainer(wizard));
    }

    [Fact]
    public async Task AWordThatOnlyAnAliasContainsStillFindsTheLivingInTheRoom()
    {
        var wizard = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(wizard, "Wiz", wizard: true);
        var lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);

        var context = _world.CommandContextFor(wizard, "");
        Assert.Equal(lily, context.ResolveObjectId("daughter"));
    }
}
