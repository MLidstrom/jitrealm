using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>An NPC that writes in an emote that it sits down or gets up does so. Most lines are ones the villagers have written.</summary>
public sealed class PostureEmoteTests : IAsyncLifetime
{
    private const string Inn = "Rooms/smallinn.cs";
    private const string Tom = "npcs/villager_tom.cs";
    private const string Lily = "npcs/lily.cs";

    // Chairs at (1,1) and (6,1), the second beside the fireplace; no bench and no stool
    private const string Source = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class SmallInn : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "Small Inn";
            protected override string GetDefaultDescription() => "Warm.";
            public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
                { ["chair"] = "A chair.", ["fireplace"] = "A fire." };
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string> { ["north"] = "Rooms/hub.cs" };
            public IReadOnlyList<string> FloorPlan => new[] { "##N######", "#C....CF#", "#.......#", "#.@.....#", "#.......#", "#########" };
            public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                { ['#'] = "wall_stone", ['.'] = "floor_stone", ['C'] = "chair", ['F'] = "fireplace" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
        }
        """;

    private readonly ManualClock _clock = new();
    private TestWorld _world = null!;
    private string _alice = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync(_clock);
        foreach (var folder in new[] { "npcs", "Items" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", folder), "*.cs"))
                _world.CopyFromRepo($"{folder}/{Path.GetFileName(file)}");
        foreach (var file in new[] { "std/player.cs", "data/tiles.json", "data/looks.json" })
            _world.CopyFromRepo(file);
        _world.Write(Inn, Source);
        await State.Objects!.LoadAsync<IRoom>(Inn, State);
        Assert.NotNull(State.Positions.PlanOf(Inn));
        _alice = await _world.SpawnAsync("std/player.cs", Inn);
        State.Objects!.Get<IPlayer>(_alice)!.SetPlayerName("Alice", State.CreateContext(_alice));
        _world.AddSession(_alice, "Alice");
        State.Messages.Drain();
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private Task AnswersAsync(string npc, string line) => State.NpcCommands.ExecuteLlmResponseAsync(npc, line, true, true, _alice);

    private List<string> Seen() =>
        State.Messages.Drain().Where(m => m.ToId == _alice).Select(m => m.Content.TrimEnd('.')).ToList();

    private bool Sits(string npc) => Posture.PostureOf(State, npc) == BodyPosture.Sitting && State.Seats.Of(npc) is not null;

    [Theory]
    [InlineData("settles onto a stool by the fire and nods toward Alice", "Tom settles onto a chair by the fire and nods toward you")]
    [InlineData("settles onto her stool and taps her fingers on the bar", "Tom settles onto her chair and taps her fingers on the bar")]
    [InlineData("settles onto the edge of the fountain and tunes the strings", "Tom settles onto a chair and tunes the strings")]
    [InlineData("leans back in his chair and laughs softly", "Tom leans back in his chair and laughs softly")]
    [InlineData("grins and leans forward on his stool", "Tom grins and leans forward on his chair")]
    [InlineData("sits down heavily, rubbing his knees", "Tom sits down heavily, rubbing his knees")]
    [InlineData("takes a seat near the fire", "Tom takes a seat near the fire")]
    [InlineData("lowers himself into an old armchair", "Tom lowers himself into an old chair")]
    public async Task WhoeverWritesThatItSitsDoesSit(string emote, string seen)
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        State.Messages.Drain();
        await AnswersAsync(tom, $"*{emote}*");
        Assert.Equal(seen, Assert.Single(Seen()));
        Assert.True(Sits(tom));
    }

    // Indoors there is no grass, and the chairs stay empty
    [Theory]
    [InlineData("slowly sits down on the grass", "Tom slowly sits down on the floor")]
    [InlineData("sits cross-legged on the floor and hums", "Tom sits cross-legged on the floor and hums")]
    [InlineData("lowers himself to the cold ground with a sigh", "Tom lowers himself to the cold floor with a sigh")]
    [InlineData("settles down on a rug by the fire", "Tom settles down on a rug by the fire")]
    public async Task WhoeverWritesThatItSitsOnTheGroundDoes(string emote, string seen)
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        State.Messages.Drain();
        await AnswersAsync(tom, $"*{emote}*");
        Assert.Equal(seen, Assert.Single(Seen()));
        Assert.Equal((BodyPosture.Sitting, "the floor"), (Posture.PostureOf(State, tom), Sitting.SeatOf(State, tom)));

        // Not once more, but up again, or over to a chair
        await AnswersAsync(tom, "*sits down on the floor and yawns*");
        Assert.Equal("Tom yawns", Assert.Single(Seen()));
        await AnswersAsync(tom, "*settles onto a chair*");
        Assert.True(Sits(tom));
        await AnswersAsync(tom, "*eases himself back down to the floor, humming a tune*");
        Assert.Equal("the floor", Sitting.SeatOf(State, tom));
        await AnswersAsync(tom, "*rises from the floor and waves*");
        Assert.Equal("Tom rises from the floor and waves", Seen().Last());
        Assert.Equal(BodyPosture.Standing, Posture.PostureOf(State, tom));
    }

    [Fact]
    public async Task WhereThereIsNoFurnitureItSitsOnTheGround()
    {
        var tom = await _world.SpawnAsync(Tom, TestWorld.Hub);
        await AnswersAsync(tom, "*settles onto a stool*");
        Assert.Equal(BodyPosture.Standing, Posture.PostureOf(State, tom));
        await AnswersAsync(tom, "*sits down and looks around*");
        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, tom));
        Assert.Null(State.Seats.Of(tom));
    }

    [Theory]
    [InlineData("sits down on the rug", true, "sits down on the ground")]
    [InlineData("sits down on a rug", true, "sits down on the ground")]
    [InlineData("sits down on the soft grass", true, "sits down on the soft grass")]
    [InlineData("sits down on the soft grass", false, "sits down on the soft floor")]
    public void TheGroundIsTheOneThatIsThere(string text, bool outdoors, string expected) =>
        Assert.Equal(expected, PostureEmote.WithGround(text, outdoors));

    [Theory]
    [InlineData("settles his hat and steps toward the door")]
    [InlineData("lowers the crate to the floor")]
    [InlineData("sets his pack on the ground")]
    [InlineData("sinks to one knee")]
    [InlineData("settles the lute on her knee and plucks a bright opening chord")]
    [InlineData("settles back against the bar with a broad grin")]
    [InlineData("gestures grandly toward the chair by the hearth")]
    [InlineData("grins and pats the stool beside her")]
    [InlineData("chuckles and rests a hand on the bench beside him")]
    [InlineData("brushes the snow from the bench beside her")]
    [InlineData("glances toward the door and straightens a stool by the fire")]
    [InlineData("nearly sits down on the chair")]
    [InlineData("stands by the door and hums")]
    [InlineData("stands up for his friend")]
    [InlineData("rises to the challenge")]
    [InlineData("watches the cat, who sits down on the rug")]
    public async Task OtherWordsMoveNobody(string emote)
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        State.Messages.Drain();
        await AnswersAsync(tom, $"*{emote}*");
        Assert.Equal($"Tom {emote}", Assert.Single(Seen()));
        Assert.False(Sits(tom));
    }

    [Theory]
    [InlineData("rises from the stool and gathers her lute case", "Tom rises from the chair and gathers her lute case")]
    [InlineData("brushes the snow from his shoulders and rises from the bench", "Tom brushes the snow from his shoulders and rises from the chair")]
    [InlineData("stands up and waves", "Tom stands up and waves")]
    [InlineData("slides off her stool and gives a warm grin", "Tom slides off her chair and gives a warm grin")]
    [InlineData("nods and pushes himself up off the bench", "Tom nods and pushes himself up off the chair")]
    [InlineData("rises and gives a warm nod", "Tom rises and gives a warm nod")]
    public async Task WhoeverWritesThatItGetsUpDoes(string emote, string seen)
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        await AnswersAsync(tom, "[cmd:sit on chair]");
        State.Messages.Drain();
        await AnswersAsync(tom, $"*{emote}*");
        Assert.Equal(seen, Assert.Single(Seen()));
        Assert.False(Sits(tom));
    }

    [Fact]
    public async Task ItSitsWhereTheWordsSay()
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        // He stands beside the other chair
        State.Positions.Set(tom, new Position(Inn, 1, 2));
        await AnswersAsync(tom, "*settles onto a chair by the hearth with a sigh*");
        Assert.Equal((6, 1), (State.Seats.Of(tom)!.X, State.Seats.Of(tom)!.Y));
    }

    [Fact]
    public async Task WhatCannotBeDoneIsNotShown()
    {
        var tom = await _world.SpawnAsync(Tom, Inn);
        State.Messages.Drain();
        // Already on his feet
        await AnswersAsync(tom, "*stands up and waves*");
        await AnswersAsync(tom, "*gets to his feet*");
        Assert.Equal("Tom waves", Assert.Single(Seen()));

        // Already seated: he can lean back, but not sit down once more
        await AnswersAsync(tom, "*sits down*");
        await AnswersAsync(tom, "*settles onto a stool and tips his hat*");
        await AnswersAsync(tom, "*leans back on his stool with a grin*");
        Assert.Equal(new[] { "Tom sits down", "Tom tips his hat", "Tom leans back on his chair with a grin" }, Seen());

        // Of his own accord he stays seated for a while
        await State.NpcCommands.ExecuteLlmResponseAsync(tom, "*rises from the chair and stretches his arms*", true, true);
        Assert.Equal("Tom stretches his arms", Assert.Single(Seen()));
        Assert.True(Sits(tom));

        // No seat left for a third
        var lily = await _world.SpawnAsync(Lily, Inn);
        var greta = await _world.SpawnAsync("npcs/blacksmith.cs", Inn);
        await AnswersAsync(lily, "*takes a seat*");
        State.Messages.Drain();
        await AnswersAsync(greta, "*smiles, sits down, crossing her legs, and looks around*");
        Assert.Equal("Greta smiles, and looks around", Assert.Single(Seen()));
        Assert.False(Sits(greta));
    }

    /// <summary>Every villager, both in an answer from the model and in a small gesture of its own.</summary>
    [Fact]
    public async Task ItIsTheSameForAllVillagers()
    {
        var villagers = Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", "npcs"), "*.cs")
            .Where(f => File.ReadAllText(f).Contains("IHasAppearance")).Select(f => $"npcs/{Path.GetFileName(f)}").ToList();
        Assert.True(villagers.Count >= 7, string.Join(", ", villagers));
        foreach (var villager in villagers)
        {
            foreach (var gesture in new[] { false, true })
            {
                var id = await _world.SpawnAsync(villager, Inn);
                State.Messages.Drain();
                if (gesture)
                    State.CreateContext(id).Emote("settles onto a stool with a sigh.");
                else
                    await AnswersAsync(id, "*settles onto a stool with a sigh*");
                Assert.True(Sits(id), $"{villager}, gesture: {gesture}");
                Assert.EndsWith("settles onto a chair with a sigh", Assert.Single(Seen()));
                State.Containers.Move(id, TestWorld.Hub);
            }
        }
    }

    [Fact]
    public async Task ACatSitsWithoutAChair()
    {
        var cat = await _world.SpawnAsync("npcs/cat.cs", Inn);
        State.Messages.Drain();
        State.CreateContext(cat).Emote("sits down and washes a paw.");
        Assert.EndsWith("sits down and washes a paw", Assert.Single(Seen()));
        Assert.Null(State.Seats.Of(cat));
    }
}
