using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Sitting on chairs and benches: who gets which seat, how they get there, and what ends it.</summary>
public sealed class SittingTests : IAsyncLifetime
{
    private const string Parlour = "Rooms/parlour.cs";
    private const string Tom = "npcs/villager_tom.cs";

    // The chair (3,1) faces west; the bench is (1,3) and (2,3); the start is (1,1)
    private const string Source = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class Parlour : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "Parlour";
            protected override string GetDefaultDescription() => "Warm.";
            public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>
                { ["chair"] = "A chair.", ["bench"] = "A bench.", ["table"] = "A table." };
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string> { ["north"] = "Rooms/hub.cs" };
            public IReadOnlyList<string> FloorPlan => new[] { "##N###", "#@.CT#", "#....#", "#BB..#", "######" };
            public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                { ['#'] = "wall_stone", ['.'] = "floor_stone", ['C'] = "chair", ['T'] = "barrel", ['B'] = "bench" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[] { ("chair", 3, 1, "w") };
        }
        """;

    private readonly ManualClock _clock = new();
    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync(_clock);
        foreach (var file in new[] { "std/player.cs", "data/tiles.json", "data/looks.json", "Items/straw_hat.cs", Tom })
            _world.CopyFromRepo(file);
        _world.Write(Parlour, Source.Replace("[\"table\"] = \"A table.\"", "[\"barrel\"] = \"A barrel.\""));
        await State.Objects!.LoadAsync<IRoom>(Parlour, State);
        Assert.NotNull(State.Positions.PlanOf(Parlour));
        _alice = await PlayerAsync("Alice");
        _bob = await PlayerAsync("Bob");
        State.Messages.Drain();
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", Parlour);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private async Task<string> SitAsync(string who, string line)
    {
        _world.Output.Clear();
        await _world.RunAsync(new SitCommand(), who, line);
        return string.Join("\n", _world.Output);
    }

    private (int, int) At(string id) => (State.Positions.Get(id)!.X, State.Positions.Get(id)!.Y);

    private void Walk(int ticks = 20)
    {
        for (var i = 0; i < ticks; i++)
        {
            _clock.Advance(WalkService.StepTime);
            State.Walks.Tick();
        }
    }

    private List<string> LinesFor(string id) =>
        State.Messages.Drain().Where(m => m.ToId == id).Select(m => m.Content).ToList();

    [Fact]
    public async Task SittingDownOnAChairWalksToItAndStaysThere()
    {
        Assert.Equal("", await SitAsync(_alice, "sit on the chair"));

        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, _alice));
        Assert.Equal((1, 1), At(_alice));
        Assert.Contains("Alice sits down on a chair.", LinesFor(_bob));
        Walk();
        Assert.Equal((3, 1), At(_alice));
        // Nobody who sits is walked away, whoever wants to talk to them
        Assert.False(State.Walks.Start(_alice, 1, 2));
        Assert.Equal("You are already sitting.", await SitAsync(_alice, "sit on chair"));

        await _world.RunAsync(new StandCommand(), _alice, "stand");
        Assert.True(State.Positions.PlanOf(Parlour)!.IsWalkable(At(_alice).Item1, At(_alice).Item2));
        Assert.Null(State.Seats.Of(_alice));
        Assert.True(State.Walks.Start(_alice, 1, 2));
    }

    [Fact]
    public async Task ASeatHoldsOneAndABenchHoldsTwo()
    {
        var carl = await PlayerAsync("Carl");
        await SitAsync(_alice, "sit on chair");
        // Taken from the moment she sets off
        Assert.Equal("Every chair is taken.", await SitAsync(_bob, "sit on chair"));
        Assert.Equal(Sitting.Taken, Sitting.At(State, _bob, 3, 1));

        Assert.Null(Sitting.At(State, _bob, 1, 3));
        Assert.Null(Sitting.At(State, carl, 1, 3));
        Walk();
        Assert.Equal(((1, 3), (2, 3)), (At(_bob), At(carl)));

        var dora = await PlayerAsync("Dora");
        Assert.Equal("Every seat is taken.", await SitAsync(dora, "sit down on a seat"));
        // From the chair to nothing else that is free, and to a bench once there is room
        await _world.RunAsync(new StandCommand(), _bob, "stand");
        Assert.Equal("", await SitAsync(_alice, "sit on bench"));
        Walk();
        Assert.Equal((1, 3), At(_alice));
        Assert.Equal("", await SitAsync(dora, "sit on chair"));
    }

    [Fact]
    public async Task WhatCannotBeSatOnIsRefused()
    {
        Assert.Equal("You can't sit on that. You can sit on: chair, bench.", await SitAsync(_alice, "sit on barrel"));
        Assert.Equal(Sitting.NothingHere, Sitting.At(State, _alice, 4, 1));
        Assert.Equal(Sitting.NothingHere, Sitting.At(State, _alice, -5, 900));
        await _world.RunAsync(new SleepCommand(), _alice, "sleep");
        Assert.Contains("asleep", await SitAsync(_alice, "sit on chair"));

        // A room without a floor plan has no seats, but one can still sit on the floor
        State.Containers.Move(_bob, TestWorld.Hub);
        Assert.Equal(Sitting.NothingHere, await SitAsync(_bob, "sit on chair"));
        Assert.Equal("", await SitAsync(_bob, "sit"));
        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, _bob));
    }

    [Theory]
    [InlineData("sit on the ground")]
    [InlineData("sit down on the floor")]
    [InlineData("sit on grass")]
    public async Task OneSitsOnTheGroundWhereOneIs(string line)
    {
        State.Walks.Start(_alice, 4, 3);
        Walk(1);
        var at = At(_alice);
        Assert.Equal("", await SitAsync(_alice, line));
        Assert.Contains("Alice sits down on the floor.", LinesFor(_bob));
        // The walk ends there, and nobody who sits is walked away
        Walk();
        Assert.Equal(at, At(_alice));
        Assert.False(State.Walks.Start(_alice, 1, 2));
        Assert.Equal("You are already sitting.", await SitAsync(_alice, line));
        Assert.StartsWith("You turn", await TurnAsync(_alice, "turn around"));

        _world.Output.Clear();
        await _world.RunAsync(new LookCommand(), _bob, "look");
        Assert.Contains("Alice (sitting on the floor)", string.Join("\n", _world.Output));
        var seen = SceneBuilder.Capture(State, _bob)!.Entities.Single(e => e.Id == _alice);
        Assert.Equal(("sitting", (bool?)true), (seen.Posture, seen.OnGround));

        await _world.RunAsync(new StandCommand(), _alice, "stand");
        Assert.Equal(at, At(_alice));
        Assert.Null(SceneBuilder.Capture(State, _bob)!.Entities.Single(e => e.Id == _alice).OnGround);
        Assert.True(State.Walks.Start(_alice, 1, 2));
    }

    [Fact]
    public async Task OneWalksToAPlaceOnTheGroundAndSitsDownThere()
    {
        Assert.Null(Sitting.At(State, _alice, 4, 3));
        Assert.Equal(BodyPosture.Standing, Posture.PostureOf(State, _alice));
        Walk();
        Assert.Equal(((4, 3), BodyPosture.Sitting), (At(_alice), Posture.PostureOf(State, _alice)));
        Assert.Contains("Alice sits down on the floor.", LinesFor(_bob));
        Assert.Equal("You are already sitting.", Sitting.At(State, _alice, 4, 3));

        // To another place one gets up first, and one who goes elsewhere on the way does not sit down
        Assert.Null(Sitting.At(State, _alice, 1, 2));
        Assert.Contains("Alice stands up.", LinesFor(_bob));
        Walk(1);
        State.Walks.Start(_alice, 4, 2);
        Walk();
        Assert.Equal(((4, 2), BodyPosture.Standing), (At(_alice), Posture.PostureOf(State, _alice)));

        await _world.RunAsync(new SleepCommand(), _alice, "sleep");
        Assert.Contains("asleep", Sitting.At(State, _alice, 1, 2));
    }

    [Fact]
    public async Task FromAChairToTheGroundAndBack()
    {
        await SitAsync(_alice, "sit on chair");
        // On the way to the chair one does not sit on the ground
        Assert.Null(SceneBuilder.Capture(State, _alice)!.Entities.Single(e => e.Id == _alice).OnGround);
        Walk();
        Assert.Equal("", await SitAsync(_alice, "sit on the floor"));
        Assert.Null(State.Seats.Of(_alice));
        Assert.True(State.Positions.PlanOf(Parlour)!.IsWalkable(At(_alice).Item1, At(_alice).Item2));
        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, _alice));
        Assert.Equal("", await SitAsync(_alice, "sit on chair"));
        Walk();
        Assert.Equal((3, 1), At(_alice));
    }

    [Fact]
    public async Task AnNpcSitsOnTheGroundAndGetsUpToLeave()
    {
        var tom = await _world.SpawnAsync(Tom, Parlour);
        var npc = State.Objects!.Get<ILiving>(tom)!;
        async Task<NpcContext> Sees() => await State.CreateContext(tom).BuildNpcContextAsync(npc);
        Assert.Contains("[cmd:sit on floor]", (await Sees()).BuildActionInstructions());

        var executor = new NpcCommandExecutor(State, _clock);
        Assert.True(await executor.ExecuteAsync(tom, "sit on floor"));
        Assert.Contains("[You are sitting on the floor.]", (await Sees()).BuildEnvironmentDescription());
        Assert.Contains("[cmd:stand]", (await Sees()).BuildActionInstructions());
        _world.Output.Clear();
        await _world.RunAsync(new LookCommand(), _alice, "look");
        Assert.Contains("Tom (sitting on the floor)", string.Join("\n", _world.Output));
        Assert.True(SceneBuilder.Capture(State, _alice)!.Entities.Single(e => e.Id == tom).OnGround);

        State.Messages.Drain();
        Assert.True(await executor.ExecuteAsync(tom, "go north"));
        Assert.Contains("Tom stands up.", LinesFor(_alice));

        // One who is moved away does not sit when it comes back
        State.Containers.Move(tom, Parlour);
        await executor.ExecuteAsync(tom, "sit on floor");
        State.Containers.Move(tom, TestWorld.Hub);
        State.Containers.Move(tom, Parlour);
        Assert.Equal(BodyPosture.Standing, Posture.PostureOf(State, tom));
    }

    [Fact]
    public async Task WhereNoSeatIsFreeOneSitsDownOnTheGround()
    {
        State.Containers.Move(_bob, TestWorld.Hub);
        Assert.Equal("", await SitAsync(_bob, "sit down"));
        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, _bob));
        Assert.Equal("", await SitAsync(_alice, "sit down"));
        Assert.NotNull(State.Seats.Of(_alice));
    }

    [Fact]
    public async Task LeavingTheRoomOrAFightLetsGoOfTheSeat()
    {
        await SitAsync(_alice, "sit on chair");
        State.Containers.Move(_alice, TestWorld.Hub);
        State.Containers.Move(_alice, Parlour);
        Assert.Equal(BodyPosture.Standing, Posture.PostureOf(State, _alice));
        Assert.Equal(3, State.Seats.FreeIn(Parlour).Count());

        await SitAsync(_alice, "sit on chair");
        Walk();
        Posture.StandForFight(State, _alice, null, (_, _) => { });
        Assert.Null(State.Seats.Of(_alice));
        Assert.NotEqual((3, 1), At(_alice));
    }

    [Fact]
    public async Task WhatIsDroppedFromAChairLandsOnTheFloor()
    {
        var hat = await _world.SpawnAsync("Items/straw_hat.cs", _alice);
        await SitAsync(_alice, "sit on chair");
        Walk();
        State.Containers.Move(hat, Parlour);
        Assert.True(State.Positions.PlanOf(Parlour)!.IsWalkable(At(hat).Item1, At(hat).Item2));
    }

    [Fact]
    public async Task AnNpcSitsDownIsToldWhereAndGetsUpToLeave()
    {
        var tom = await _world.SpawnAsync(Tom, Parlour);
        var npc = State.Objects!.Get<ILiving>(tom)!;
        async Task<string> Sees() => (await State.CreateContext(tom).BuildNpcContextAsync(npc)).BuildEnvironmentDescription()
            + (await State.CreateContext(tom).BuildNpcContextAsync(npc)).BuildActionInstructions();
        Assert.Contains("[cmd:sit on <seat>]", await Sees());
        Assert.Contains("(free here: chair, bench)", await Sees());

        var executor = new NpcCommandExecutor(State, _clock);
        Assert.True(await executor.ExecuteAsync(tom, "sit on the bench"));
        Walk();
        Assert.Equal((1, 3), At(tom));
        Assert.Contains("[You are sitting on a bench.]", await Sees());
        Assert.Contains("[cmd:stand]", await Sees());

        _world.Output.Clear();
        await _world.RunAsync(new LookCommand(), _alice, "look");
        Assert.Contains("Tom (sitting on a bench)", string.Join("\n", _world.Output));
        Assert.Equal("sitting", SceneBuilder.Capture(State, _alice)!.Entities.Single(e => e.Id == tom).Posture);

        State.Messages.Drain();
        Assert.True(await executor.ExecuteAsync(tom, "go north"));
        var seen = LinesFor(_alice);
        Assert.Contains("Tom stands up.", seen);
        Assert.Null(State.Seats.Of(tom));
        Assert.False(await executor.ExecuteAsync(tom, "stand"));
    }

    [Fact]
    public async Task TheSceneSaysWhatCanBeSatOn()
    {
        await SitAsync(_alice, "sit on chair");
        Walk();
        var scene = SceneBuilder.Build(State, SceneBuilder.Capture(State, _bob)!);
        Assert.Equal(new[] { "bench", "chair" }, scene.Tiles.Where(t => t.Seat == true).Select(t => t.Name).Order());
        var alice = scene.Entities.Single(e => e.Id == _alice);
        Assert.Equal((3, 1, "sitting"), (alice.X, alice.Y, alice.Posture));
    }

    // Before the bench, below the chair and to the left of it, and where one gets up to: the side one came from
    [Theory]
    [InlineData("chair", 1, 1, "w", 2, 1)]
    [InlineData("chair", 3, 3, "s", 3, 2)]
    [InlineData("bench", 1, 1, "n", 1, 2)]
    [InlineData("bench", 4, 3, "e", 3, 3)]
    public async Task OneSitsFacingWhereOneCameFromAndGetsUpThatWay(string kind, int x, int y, string facing, int upX, int upY)
    {
        State.Containers.Move(_bob, TestWorld.Hub);
        State.Positions.Set(_alice, new Position(Parlour, x, y));
        await SitAsync(_alice, $"sit on {kind}");
        Walk();
        Assert.Equal(facing, State.Seats.FacingOf(_alice));
        Assert.Equal(Facing.Index(facing), SceneBuilder.Capture(State, _alice)!.Entities.Single(e => e.Id == _alice).Facing);

        await _world.RunAsync(new StandCommand(), _alice, "stand");
        Assert.Equal((upX, upY), At(_alice));
        Assert.Equal(Facing.Index(facing), SceneBuilder.Capture(State, _alice)!.Entities.Single(e => e.Id == _alice).Facing);
    }

    private async Task<string> TurnAsync(string who, string line)
    {
        _world.Output.Clear();
        await _world.RunAsync(new TurnCommand(), who, line);
        return string.Join("\n", _world.Output);
    }

    [Fact]
    public async Task OneTurnsWhereOneStandsAndFacesTheWayOneGoes()
    {
        Assert.Equal("e", State.Positions.FacingOf(_alice));
        Assert.Equal("You turn left.", await TurnAsync(_alice, "turn left"));
        Assert.Equal("n", State.Positions.FacingOf(_alice));
        foreach (var (line, facing) in new[] { ("right", "e"), ("right", "s"), ("right", "w"), ("around", "e"), ("to south", "s"), ("n", "n") })
        {
            await TurnAsync(_alice, $"turn {line}");
            Assert.Equal(facing, State.Positions.FacingOf(_alice));
        }
        // The others see it, but read nothing
        Assert.Empty(LinesFor(_bob));
        Assert.Equal(2, SceneBuilder.Capture(State, _bob)!.Entities.Single(e => e.Id == _alice).Facing);

        State.Walks.Start(_alice, 1, 2);
        Walk();
        Assert.Equal("s", State.Positions.FacingOf(_alice));
        State.Positions.Set(_bob, new Position(Parlour, 4, 3));
        Assert.Equal("You turn to Bob.", await TurnAsync(_alice, "turn to bob"));
        Assert.Equal("e", State.Positions.FacingOf(_alice));
        Assert.Equal("You don't see 'nobody' here.", await TurnAsync(_alice, "turn to nobody"));
    }

    [Fact]
    public async Task ATurnIsSentAsAMoveAndNotAsAChangedFigure()
    {
        var before = SceneBuilder.Capture(State, _bob)!;
        await TurnAsync(_alice, "turn left");
        var update = SceneBuilder.Diff(before, SceneBuilder.Capture(State, _bob)!)!;
        Assert.Null(update.Changed);
        Assert.Equal(new SceneMove(_alice, 1, 1, 2), Assert.Single(update.Moved!));
    }

    // The chair faces west with its back to the east; the bench lies along the x axis, its left end at (1,3)
    [Theory]
    [InlineData("chair", "w,n,s,w")]
    [InlineData("bench", "n,s,w,n")]
    public async Task OnASeatOneTurnsOnlyTheWaysOneCanSit(string kind, string ways)
    {
        State.Containers.Move(_bob, TestWorld.Hub);
        await SitAsync(_alice, $"sit on {kind}");
        Assert.Equal(Turning.OnTheWay, await TurnAsync(_alice, "turn right"));
        Walk();
        var seen = new List<string> { State.Positions.FacingOf(_alice)! };
        for (var i = 0; i < 3; i++)
        {
            await TurnAsync(_alice, "turn right");
            seen.Add(State.Positions.FacingOf(_alice)!);
        }
        Assert.Equal(ways, string.Join(",", seen));
        Assert.Equal(Turning.Blocked, await TurnAsync(_alice, "turn east"));
        Assert.Equal(BodyPosture.Sitting, Posture.PostureOf(State, _alice));
    }

    [Fact]
    public async Task AnNpcTurnsToWhomeverItIsToldByAndAnswers()
    {
        var tom = await _world.SpawnAsync(Tom, Parlour);
        Walk();
        State.Positions.Set(tom, new Position(Parlour, 4, 2));
        State.Positions.Set(_alice, new Position(Parlour, 1, 2));
        State.Positions.Set(_bob, new Position(Parlour, 4, 3));
        State.Positions.Turn(tom, "n");

        await _world.RunAsync(new TellCommand(), _alice, "tell tom hello");
        Assert.Equal("w", State.Positions.FacingOf(tom));
        // She walks up to him and looks at him
        Walk();
        Assert.Equal((3, 2), At(_alice));
        Assert.Equal("e", State.Positions.FacingOf(_alice));

        // What is said to nobody turns nobody
        await _world.RunAsync(new SayCommand(), _bob, "say what a day");
        Assert.Equal("w", State.Positions.FacingOf(tom));

        var executor = new NpcCommandExecutor(State, _clock);
        await executor.ExecuteLlmResponseAsync(tom, "\"Good day to you, Bob.\"", true, true, _bob);
        Assert.Equal("s", State.Positions.FacingOf(tom));
        // Of its own accord it talks where it stands
        await executor.ExecuteLlmResponseAsync(tom, "\"The weather will turn before evening.\"", true, true);
        Assert.Equal("s", State.Positions.FacingOf(tom));
        await executor.ExecuteLlmResponseAsync(tom, "*nods slowly*", true, true, _alice);
        Assert.Equal("w", State.Positions.FacingOf(tom));

        // Already beside him, whoever speaks turns and stays
        State.Positions.Turn(_alice, "n");
        await _world.RunAsync(new TellCommand(), _alice, "tell tom goodbye");
        Assert.Equal(((3, 2), "e"), (At(_alice), State.Positions.FacingOf(_alice)));
    }

    [Fact]
    public async Task AnNpcOnABenchTurnsAsFarAsItCanAndStaysSeated()
    {
        var tom = await _world.SpawnAsync(Tom, Parlour);
        var executor = new NpcCommandExecutor(State, _clock);
        await executor.ExecuteAsync(tom, "sit on the bench");
        Walk();
        Assert.Equal((1, 3), At(tom));
        // Behind him first, then along the bench but also a little to the north
        Assert.True(State.Seats.Turn(tom, "s"));
        State.Positions.Set(_bob, new Position(Parlour, 4, 2));
        await executor.ExecuteLlmResponseAsync(tom, "\"Good evening, Bob.\"", true, true, _bob);
        Assert.Equal(((1, 3), "n"), (At(tom), State.Positions.FacingOf(tom)));
        await executor.ExecuteAsync(tom, "give hat to bob");
        Assert.Equal((1, 3), At(tom));
    }

    [Fact]
    public async Task AnNpcLeftToItselfDoesNotSitAndStandByTurns()
    {
        var tom = await _world.SpawnAsync(Tom, Parlour);
        var npc = State.Objects!.Get<ILiving>(tom)!;
        Task Does(string line, string? toWhom = null) => State.NpcCommands.ExecuteLlmResponseAsync(tom, line, false, false, toWhom);
        BodyPosture Now() => Posture.PostureOf(State, tom);
        async Task<string> Told() => (await State.CreateContext(tom).BuildNpcContextAsync(npc)).BuildActionInstructions();
        State.Messages.Drain();

        // A step every ten seconds, as when it follows a goal with nobody to talk to
        await Does("[cmd:sit on bench]");
        for (var i = 0; i < 20; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(10));
            await Does(i % 2 == 0 ? "[cmd:stand]" : "[cmd:sit on bench]");
        }
        Assert.Equal("Tom sits down on a bench.", Assert.Single(LinesFor(_alice)));
        Assert.Equal(BodyPosture.Sitting, Now());
        Assert.Contains("only if someone asks you to: you have just sat down", await Told());

        // One who is asked does it at once, and then stays up
        await Does("[cmd:stand]", _alice);
        Assert.Equal(BodyPosture.Standing, Now());
        await Does("[cmd:sit on bench]");
        Assert.Equal(BodyPosture.Standing, Now());

        _clock.Advance(NpcCommandExecutor.SettledTime);
        Assert.DoesNotContain("you have just", await Told());
        await Does("[cmd:sit on bench]");
        Assert.Equal(BodyPosture.Sitting, Now());
    }

    [Fact]
    public async Task WhoeverSleepsDoesNotTurn()
    {
        await _world.RunAsync(new SleepCommand(), _alice, "sleep");
        Assert.NotNull(Posture.RefusalFor(State, new TurnCommand(), _alice, isWizard: false));
    }

    [Fact]
    public async Task OneGetsUpToAnotherSideWhenSomeoneStandsInFront()
    {
        await SitAsync(_alice, "sit on chair");
        Walk();
        State.Positions.Set(_bob, new Position(Parlour, 2, 1));
        await _world.RunAsync(new StandCommand(), _alice, "stand");
        Assert.Equal((3, 2), At(_alice));
    }

    [Fact]
    public async Task NobodyClimbsAChairOverItsBack()
    {
        _world.Write(Parlour, Source.Replace("[\"table\"] = \"A table.\"", "[\"barrel\"] = \"A barrel.\"").Replace("(\"chair\", 3, 1, \"w\")", "(\"chair\", 3, 1, \"e\")"));
        await State.Objects!.ReloadBlueprintAsync(Parlour, State);
        State.Positions.Set(_alice, new Position(Parlour, 2, 1));
        await SitAsync(_alice, "sit on chair");
        Assert.Equal("s", State.Seats.FacingOf(_alice));
    }

    [Fact]
    public async Task AChairTakenAwayLeavesItsOwnerOnTheFloor()
    {
        await SitAsync(_alice, "sit on chair");
        Walk();
        _world.Write(Parlour, Source.Replace("[\"table\"] = \"A table.\"", "[\"barrel\"] = \"A barrel.\"").Replace("#@.CT#", "#@.TT#").Replace("(\"chair\", 3, 1, \"w\")", "(\"barrel\", 3, 1, \"w\")"));
        await State.Objects!.ReloadBlueprintAsync(Parlour, State);
        Assert.Null(State.Seats.Of(_alice));
        Assert.NotEqual((3, 1), At(_alice));
    }
}
