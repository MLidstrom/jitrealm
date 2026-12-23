using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>How things are named in game text: players by name, creatures with a proper name by it, the rest with an article.</summary>
public sealed class NamesTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write("npcs/zerg.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Zerg : LivingBase
            {
                public override string Name => "goblin";
                public override string? ProperName => "Zerg";
            }
            """);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private IMudObject Obj(string id) => State.Objects!.Get<IMudObject>(id)!;

    [Fact]
    public async Task ACreatureWithoutAProperNameGetsAnArticleByStyle()
    {
        var id = await _world.SpawnLivingAsync();   // "dummy"

        Assert.Equal("a dummy", Names.For(Obj(id), NameStyle.Indefinite));
        Assert.Equal("the dummy", Names.For(Obj(id), NameStyle.Definite));
        Assert.Equal("The dummy", Names.For(Obj(id), NameStyle.Definite, sentenceStart: true));
    }

    [Fact]
    public async Task ACreatureWithAProperNameIsCalledThatWhateverTheStyle()
    {
        var id = await _world.SpawnAsync("npcs/zerg.cs", TestWorld.Hub);

        Assert.Equal("Zerg", Names.For(Obj(id), NameStyle.Indefinite));
        Assert.Equal("Zerg", Names.For(Obj(id), NameStyle.Definite));
        Assert.Equal("Zerg", Names.For(Obj(id), NameStyle.Definite, sentenceStart: true));
        Assert.Equal("goblin", ((IHasDisplayName)Obj(id)).BareName);   // the kind is still there
    }

    [Fact]
    public async Task APlayerIsCalledByNameWithoutAnArticle()
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Bert", State.CreateContext(id));

        Assert.Equal("Bert", Names.For(Obj(id), NameStyle.Indefinite));
        Assert.Equal("Bert", Names.For(Obj(id), NameStyle.Definite));
    }

    [Fact]
    public async Task AnItemGetsAnArticleAndAStackKeepsItsCount()
    {
        var sword = await _world.SpawnAsync("Items/iron_sword.cs", TestWorld.Hub);
        var coins = await _world.SpawnAsync("Items/coin.cs", TestWorld.Hub, ("material", "Gold"), ("amount", 3));

        Assert.Equal("an iron sword", Names.For(Obj(sword), NameStyle.Indefinite));
        Assert.Equal("the iron sword", Names.For(Obj(sword), NameStyle.Definite));
        Assert.Equal("3 gold coins", Names.For(Obj(coins), NameStyle.Indefinite));
        Assert.Equal("3 gold coins", Names.For(Obj(coins), NameStyle.Definite));
    }

    [Fact]
    public async Task ByIdAPlayerIsFoundBySessionAndAnUnknownIdIsKept()
    {
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(player)!.SetPlayerName("Bert", State.CreateContext(player));
        _world.AddSession(player, "Bert");
        var npc = await _world.SpawnLivingAsync();

        Assert.Equal("Bert", Names.ForId(State, player, NameStyle.Definite));
        Assert.Equal("The dummy", Names.ForId(State, npc, NameStyle.Definite, sentenceStart: true));
        Assert.Equal("a dummy", Names.ForId(State, npc, NameStyle.Indefinite, viewerId: player));
        Assert.Equal("npcs/gone.cs#000001", Names.ForId(State, "npcs/gone.cs#000001", NameStyle.Definite));
    }

    [Fact]
    public void EveryNamedVillagerInTheShippedWorldHasAProperName()
    {
        var expected = new Dictionary<string, string>
        {
            ["villager_tom.cs"] = "Tom",
            ["lily.cs"] = "Lily",
            ["shopkeeper.cs"] = "Barnaby",
            ["innkeeper.cs"] = "Bertram",
            ["blacksmith.cs"] = "Greta",
            ["postmaster.cs"] = "Cornelius"
        };
        foreach (var (file, name) in expected)
        {
            var source = File.ReadAllText(Path.Combine(Repository.Root, "World", "npcs", file));
            Assert.Contains($"ProperName => \"{name}\"", source);
        }
    }
}
