using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Livings turn to what their text says they look at, and go where it says they go. Most lines are ones the villagers have written.</summary>
public sealed class GestureTests : IAsyncLifetime
{
    private const string Square = "Rooms/smallsquare.cs";
    private const string Tom = "npcs/villager_tom.cs";
    private const string Lily = "npcs/lily.cs";

    // Benches from (1,1) and from (6,7), the well in the middle; the inn lies to the south, a secret way to the west
    private const string Source = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class SmallSquare : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "Small Square";
            protected override string GetDefaultDescription() => "Open.";
            public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
                { ["bench"] = "A bench.", ["well"] = "A well." };
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                { ["north"] = "Rooms/hub.cs", ["south"] = "Rooms/smallinn.cs", ["west"] = "Rooms/cave.cs" };
            public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "west" };
            public IReadOnlyList<string> FloorPlan => new[]
                { "####N####", "#BB.....#", "#.......#", "#.......#", "W...V...#", "#.@.....#", "#.......#", "#.....BB#", "####S####" };
            public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                { ['#'] = "wall_stone", ['.'] = "floor_stone", ['B'] = "bench", ['V'] = "well" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north", ['S'] = "south", ['W'] = "west" };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
        }
        """;

    private const string Other = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class NAME : IndoorRoomBase
        {
            protected override string GetDefaultName() => "TITLE";
            protected override string GetDefaultDescription() => "Warm.";
            public override IReadOnlyList<string> Aliases => new[] { "ALIAS" };
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
        }
        """;

    private readonly ManualClock _clock = new();
    private TestWorld _world = null!;
    private string _mats = null!;
    private string _tom = null!;
    private string _lily = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync(_clock);
        foreach (var folder in new[] { "npcs", "Items" })
            foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", folder), "*.cs"))
                _world.CopyFromRepo($"{folder}/{Path.GetFileName(file)}");
        foreach (var file in new[] { "std/player.cs", "data/tiles.json", "data/looks.json" })
            _world.CopyFromRepo(file);
        _world.Write("Rooms/smallinn.cs", Other.Replace("NAME", "SmallInn").Replace("TITLE", "The Dragon Inn").Replace("ALIAS", "tavern"));
        _world.Write("Rooms/cave.cs", Other.Replace("NAME", "Cave").Replace("TITLE", "Cave").Replace("ALIAS", "cave"));
        _world.Write(Square, Source);
        foreach (var room in new[] { "Rooms/smallinn.cs", "Rooms/cave.cs", Square })
            await State.Objects!.LoadAsync<IRoom>(room, State);
        Assert.True(State.Positions.PlanOf(Square) is not null, string.Join("\n", State.FloorPlans.TakeReports()));
        _mats = await _world.SpawnAsync("std/player.cs", Square);
        State.Objects!.Get<IPlayer>(_mats)!.SetPlayerName("Mats", State.CreateContext(_mats));
        _world.AddSession(_mats, "Mats");
        _tom = await _world.SpawnAsync(Tom, Square);
        _lily = await _world.SpawnAsync(Lily, Square);
        for (var i = 0; i < 40; i++)
            Pass(WalkService.StepTime);
        // Lily stands to the right of the well, Mats to the left of it, Tom below it
        Put(_lily, 6, 4);
        Put(_mats, 2, 4);
        Put(_tom, 5, 6);
        State.Messages.Drain();
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private void Put(string id, int x, int y) => State.Positions.Set(id, new Position(Square, x, y));

    private void Pass(TimeSpan time)
    {
        _clock.Advance(time);
        State.Walks.Tick();
        State.Gestures.Tick();
    }

    private string? Faces(string id) => State.Positions.FacingOf(id);

    private Task WritesAsync(string npc, string emote) => State.NpcCommands.ExecuteLlmResponseAsync(npc, $"*{emote}*", true, true);

    [Fact]
    public async Task LilyLooksAtTheBenchWhereHerFatherSits()
    {
        // The bench farthest from her is the one he sits on
        State.Positions.Set(_tom, new Position(Square, 1, 2));
        Assert.Null(Sitting.On(State, _tom, "bench"));
        for (var i = 0; i < 20; i++)
            Pass(WalkService.StepTime);
        Assert.Equal((1, 1), (State.Positions.Get(_tom)!.X, State.Positions.Get(_tom)!.Y));
        State.Positions.Turn(_lily, "e");

        await WritesAsync(_lily, "glances toward the bench where her father sits, then up at the greying sky");

        // At once, so that she has turned when the text is read
        Assert.Equal("w", Faces(_lily));
        Pass(Gestures.LookTime);
        Assert.Equal("w", Faces(_lily));
    }

    [Theory]
    [InlineData("glances toward the tavern door", "s")]
    [InlineData("looks up the path north", "e")] // says no "at" or "toward": nothing to turn to
    [InlineData("gestures toward the inn with a broad grin", "s")]
    [InlineData("nods toward Mats", "w")]
    [InlineData("shakes her head at Mats", "w")]
    [InlineData("watches Mats for a while", "w")]
    [InlineData("smiles warmly at her father", "s")]
    [InlineData("glances over at Tom by the well and gives a small wave", "s")]
    [InlineData("glances toward the well", "w")]
    [InlineData("glances toward the moon", "e")]
    [InlineData("almost looks at Mats", "e")]
    [InlineData("closes her eyes and hums", "e")]
    [InlineData("looks toward the cave", "e")] // a hidden way out is not given away
    public async Task OneTurnsToWhatTheTextSays(string emote, string faces)
    {
        State.Positions.Turn(_lily, "e");
        await WritesAsync(_lily, emote);
        Assert.Equal(faces, Faces(_lily));
    }

    [Fact]
    public async Task OneThingAfterTheOther()
    {
        await WritesAsync(_lily, "glances toward the tavern door, then back at Mats with a hopeful smile");
        Assert.Equal("s", Faces(_lily));
        Pass(TimeSpan.FromSeconds(1));
        Assert.Equal("s", Faces(_lily));
        Pass(TimeSpan.FromSeconds(1));
        Assert.Equal("w", Faces(_lily));

        // What she says after it does not cut the look short
        Pass(TimeSpan.FromSeconds(5));
        await State.NpcCommands.ExecuteLlmResponseAsync(_lily, "*glances toward the tavern door* \"Shall we go in?\"", true, true, _mats);
        Assert.Equal("s", Faces(_lily));
        Pass(Gestures.LookTime);
        Assert.Equal("w", Faces(_lily));
    }

    [Fact]
    public async Task WhoeverGoesSomewhereGoesThere()
    {
        await WritesAsync(_tom, "ambles over to the bench and nods toward Mats");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        // The nearest bench is the one at (6,7) and (7,7)
        var at = State.Positions.Get(_tom)!;
        Assert.Equal(1, Math.Min(Math.Abs(at.X - 6), Math.Abs(at.X - 7)) + Math.Abs(at.Y - 7));
        Assert.Equal("w", Faces(_tom));

        await WritesAsync(_tom, "steps closer to Lily");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        (at, var lily) = (State.Positions.Get(_tom)!, State.Positions.Get(_lily)!);
        Assert.Equal(1, Math.Abs(at.X - lily.X) + Math.Abs(at.Y - lily.Y));

        // Seated, he gets up first
        await WritesAsync(_tom, "sits down on the bench");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        Assert.NotNull(State.Seats.Of(_tom));
        await WritesAsync(_tom, "strolls over to the well");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        at = State.Positions.Get(_tom)!;
        Assert.Null(State.Seats.Of(_tom));
        Assert.Equal(1, Math.Abs(at.X - 4) + Math.Abs(at.Y - 4));
    }

    [Fact]
    public async Task OneLooksOnceSeated()
    {
        Put(_tom, 6, 6);
        await WritesAsync(_tom, "settles onto the bench with a grunt and nods toward Mats");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        Assert.NotNull(State.Seats.Of(_tom));
        Assert.Equal("w", Faces(_tom));
    }

    [Fact]
    public async Task PlayersDoItToo()
    {
        State.Positions.Turn(_mats, "w");
        await _world.RunAsync(new EmoteCommand(), _mats, "emote grins at Lily");
        Assert.Equal("e", Faces(_mats));
        Pass(TimeSpan.FromSeconds(5));

        await _world.RunAsync(new EmoteCommand(), _mats, "emote settles onto a stool");
        for (var i = 0; i < 30; i++)
            Pass(WalkService.StepTime);
        Assert.NotNull(State.Seats.Of(_mats));
        // A player's words are left as they were written
        Assert.Contains(State.Messages.Drain(), m => m.Content.Contains("settles onto a stool"));
    }

    [Fact]
    public void ASmallGestureOfItsOwnAndACatTurnAsWell()
    {
        State.Positions.Turn(_lily, "e");
        State.CreateContext(_lily).Emote("glances at the well.");
        Assert.Equal("w", Faces(_lily));
    }
}

/// <summary>What the words of an emote are aimed at, without a world.</summary>
public sealed class GestureWordTests
{
    [Theory]
    [InlineData("settles his hat and steps out into the street, squinting toward the fields", "look the fields")]
    [InlineData("chuckles and waves Lily along toward the meadow path", "look the meadow path")]
    [InlineData("adjusts his hat and heads for the door", "walk the door")]
    [InlineData("glances toward the hearth and the empty space before it", "look the hearth")]
    [InlineData("glances toward the bar and then back at her father with a hopeful look", "look the bar;look her father")]
    [InlineData("glances toward the door as the fire crackles, then back to Bertram with a hopeful smile", "look the door;look Bertram")]
    [InlineData("glances around the square and spots the miller, then turns back to Mats with a shrug", "look Mats")]
    [InlineData("hurries on toward the inn, lute tucked snug under her arm", "walk the inn")]
    [InlineData("moves her hand toward the cup", "look the cup")]
    [InlineData("crosses his arms and sighs", "")]
    [InlineData("leans against the well and looks around the square, watching for familiar faces", "")]
    [InlineData("turns away from Mats", "")]
    public void TheWordsAreRead(string emote, string aims) =>
        Assert.Equal(aims, string.Join(";", Gestures.Read(emote).Select(a => $"{(a.Walk ? "walk" : "look")} {a.What}")));
}
