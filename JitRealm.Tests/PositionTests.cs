using JitRealm.Mud;
using JitRealm.Mud.Commands.Combat;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Commands.Wizard;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Where things are on the floor of a room, how they walk there, and who walks up to whom.</summary>
public sealed class PositionTests
{
    private const string Hall = "Rooms/hall.cs";
    private const string Yard = "Rooms/yard.cs";

    private const string Catalog = """
        { "tiles": {
            "wall":  { "kind": "wall",   "sprite": "w", "walkable": false, "height": 2 },
            "floor": { "kind": "floor",  "sprite": "f", "walkable": true },
            "table": { "kind": "object", "sprite": "t", "walkable": false, "height": 1 } } }
        """;

    // The start is (1,3), the door east (6,2), the table (3,2) and the spot of bobby (5,3)
    private static readonly string[] HallRows =
    [
        "#######",
        "#.....#",
        "#..T..E",
        "#@...g#",
        "#######",
    ];

    // The start is (5,1), the door west (0,2) and the hidden door (3,0)
    private static readonly string[] YardRows =
    [
        "###K###",
        "#....@#",
        "W.....#",
        "#..#..#",
        "#######",
    ];

    private static string Room(string name, string[] rows, string exits, string doors, string spots, string hidden = "") => $$"""
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class {{name}} : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "{{name}}";
            protected override string GetDefaultDescription() => "{{name}}.";
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string> { {{exits}} };
            public override IReadOnlySet<string> HiddenExits => new HashSet<string> { {{hidden}} };
            public IReadOnlyList<string> FloorPlan => new[] { {{string.Join(", ", rows.Select(r => $"\"{r}\""))}} };
            public IReadOnlyDictionary<char, string> Legend =>
                new Dictionary<char, string> { ['#'] = "wall", ['.'] = "floor", ['T'] = "table" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { {{doors}} };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { {{spots}} };
        }
        """;

    private static string HallSource(string[] rows) => Room("Hall", rows,
        "[\"east\"] = \"Rooms/yard.cs\"", "['E'] = \"east\"", "['@'] = \"start\", ['g'] = \"npcs/bobby.cs\"");

    private sealed class Scene(TestWorld world, ManualClock clock) : IDisposable
    {
        public TestWorld World { get; } = world;
        public ManualClock Clock { get; } = clock;
        public WorldState State => World.State;

        public (int, int) At(string id)
        {
            var at = State.Positions.Get(id)!;
            return (at.X, at.Y);
        }

        public void Walk(int ticks = 40)
        {
            for (var i = 0; i < ticks; i++)
            {
                Clock.Advance(WalkService.StepTime);
                State.Walks.Tick();
            }
        }

        public void Dispose() => World.Dispose();
    }

    private static async Task<Scene> SceneAsync()
    {
        var clock = new ManualClock();
        var world = await TestWorld.CreateAsync(clock);
        world.Write("data/tiles.json", Catalog);
        world.Write(Hall, HallSource(HallRows));
        world.Write(Yard, Room("Yard", YardRows,
            "[\"west\"] = \"Rooms/hall.cs\", [\"crack\"] = \"Rooms/hall.cs\"",
            "['W'] = \"west\", ['K'] = \"crack\"", "['@'] = \"start\"", "\"crack\""));
        await world.State.Objects!.LoadAsync<IRoom>(Hall, world.State);
        await world.State.Objects!.LoadAsync<IRoom>(Yard, world.State);
        return new Scene(world, clock);
    }

    [Fact]
    public async Task SomeoneFromNowhereStandsAtTheStartAndTheNextBesideThem()
    {
        using var scene = await SceneAsync();

        var first = await scene.World.SpawnLivingAsync(Hall);
        var second = await scene.World.SpawnLivingAsync(Hall);

        Assert.Equal((1, 3), scene.At(first));
        Assert.NotEqual((1, 3), scene.At(second));
        var (x, y) = scene.At(second);
        Assert.Equal(1, Math.Abs(x - 1) + Math.Abs(y - 3));
    }

    [Fact]
    public async Task SomeoneWithASpotStandsThere()
    {
        using var scene = await SceneAsync();

        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);

        Assert.Equal((5, 3), scene.At(bobby));
        // To the only door, at (6,2)
        Assert.Equal("e", scene.State.Positions.FacingOf(bobby));
    }

    [Theory]
    [InlineData(1, 1, new[] { 4, 1 }, "e")]
    [InlineData(3, 2, new[] { 2, 0 }, "n")]
    [InlineData(4, 0, new[] { 0, 1 }, "w")]
    [InlineData(4, 1, new[] { 0, 0, 4, 2 }, "w")] // several doors, or none: the middle
    [InlineData(2, 0, new int[0], "s")]
    [InlineData(2, 1, new int[0], "s")]
    public void AnNpcThatIsPutSomewhereFacesTheDoorOrTheMiddle(int x, int y, int[] doors, string faces) =>
        Assert.Equal(faces, OpenPlan(null, doors.Chunk(2).Select(d => new PlanDoor(d[0], d[1], "out")).ToArray()).WayToStand(x, y));

    [Fact]
    public async Task AnNpcFacesAsItsSpotSaysAndAgainWhenItIsBack()
    {
        using var scene = await SceneAsync();
        scene.World.Write(Hall, HallSource(HallRows).Replace("public IReadOnlyDictionary<char, string> Spots",
            "public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[] { (\"npcs/bobby.cs\", 5, 3, \"n\") };\n" +
            "    public IReadOnlyDictionary<char, string> Spots"));
        await scene.State.Objects!.ReloadBlueprintAsync(Hall, scene.State);
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);
        Assert.Equal("n", scene.State.Positions.FacingOf(bobby));

        scene.State.Containers.Move(bobby, Yard);
        scene.State.Containers.Move(bobby, Hall);
        Assert.Equal("w", scene.State.Positions.FacingOf(bobby));
        scene.Walk();

        Assert.Equal((5, 3), scene.At(bobby));
        Assert.Equal("n", scene.State.Positions.FacingOf(bobby));
    }

    [Theory]
    [InlineData("blacksmith", "w")] // his anvil
    [InlineData("shopkeeper", "w", "shop")] // over the counter
    [InlineData("innkeeper", "n", "tavern")]
    [InlineData("postmaster", "e", "post_office")]
    [InlineData("hollow_keeper", "s", "keeper_hut")]
    [InlineData("villager_tom", "n", "village_square")]
    public async Task TheVillagersFaceTheirWorkOrWhoeverComesIn(string npc, string faces, string? room = null)
    {
        using var world = await TestWorld.CreateAsync();
        var path = $"Rooms/{room ?? npc}.cs";
        foreach (var file in new[] { "data/tiles.json", path })
            world.Write(file, File.ReadAllText(Path.Combine(Repository.Root, "World", file)));
        var plan = world.State.FloorPlans.Check(await world.State.Objects!.LoadAsync<IRoom>(path, world.State))!.Plan!;

        var spot = Assert.Single(plan.Spots, s => s.Blueprint == $"npcs/{npc}.cs");

        Assert.Equal(faces, spot.Facing ?? plan.WayToStand(spot.X, spot.Y));
    }

    [Fact]
    public async Task SomeoneWhoWalksInStandsAtTheDoorTheyCameThrough()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);
        scene.World.AddSession(id, "Mats");

        await scene.World.RunAsync(new GoCommand(), id, "go east");
        Assert.Equal((0, 2), scene.At(id));
        Assert.Equal("e", scene.State.Positions.FacingOf(id));

        await scene.World.RunAsync(new GoCommand(), id, "go west");
        Assert.Equal((6, 2), scene.At(id));
        Assert.Equal("w", scene.State.Positions.FacingOf(id));
    }

    [Theory]
    [InlineData(2, 0, 'n', 2, 0, "s")]
    [InlineData(2, 2, 'n', 2, 3, "n")]
    [InlineData(0, 1, 'w', 0, 1, "e")]
    [InlineData(4, 1, 'w', 5, 1, "w")]
    [InlineData(0, 0, 'w', 0, 0, "e")] // in a corner the wall with the door decides
    [InlineData(0, 0, 'n', 0, 0, "s")]
    [InlineData(2, 1, 'w', 2, 1, "e")] // a door in a wall across the room
    public void OneComesInWithOnesBackToTheWallTheDoorIsIn(int x, int y, char side, int wallX, int wallY, string faces)
    {
        var walls = new[] { new PlanWall(wallX, wallY, side, "", "", "door", "") };
        var plan = OpenPlan(new PlanDesign([], walls, new HashSet<(int, int, char)>()));

        Assert.Equal(faces, plan.WayIn(new PlanDoor(x, y, "out")));
    }

    [Theory]
    [InlineData(2, 0, "north", "s")]
    [InlineData(2, 2, "south", "n")]
    [InlineData(4, 1, "gate", "w")]
    [InlineData(0, 0, "west", "e")] // in a corner the name of the exit decides
    [InlineData(0, 0, "north", "s")]
    [InlineData(1, 1, "down", "e")] // stairs in the floor: towards the middle
    public void WithoutAWallOneComesInFromTheEdgeOfThePlan(int x, int y, string exit, string faces) =>
        Assert.Equal(faces, OpenPlan(null).WayIn(new PlanDoor(x, y, exit)));

    private static ReadPlan OpenPlan(PlanDesign? design, params PlanDoor[] doors) => new(5, 3, [], doors, [], null, [], [],
        Enumerable.Range(0, 3).Select(_ => Enumerable.Repeat(true, 5).ToArray()).ToArray(), [], null, null, design);

    [Fact]
    public async Task AnNpcComesInByTheDoorAndWalksToItsSpot()
    {
        using var scene = await SceneAsync();
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Yard);

        scene.State.Containers.Move(bobby, Hall);
        Assert.Equal((6, 2), scene.At(bobby));
        Assert.Equal("w", scene.State.Positions.FacingOf(bobby));

        scene.Walk();
        Assert.Equal((5, 3), scene.At(bobby));
    }

    [Fact]
    public async Task AnNpcWithoutASpotWalksAFewStepsInClearOfTheDoor()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Yard);

        scene.State.Containers.Move(id, Hall);
        Assert.Equal((6, 2), scene.At(id));

        scene.Walk();
        var (x, y) = scene.At(id);
        Assert.True(Math.Abs(x - 6) + Math.Abs(y - 2) >= 2);
    }

    [Fact]
    public async Task AHiddenDoorIsWallAndNobodyIsPutThere()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Yard);

        Assert.Equal((5, 1), scene.At(id));
        Assert.False(scene.State.Walks.Start(id, 3, 0));
    }

    [Fact]
    public async Task WhatIsPutDownLandsWhereTheOneHoldingItStands()
    {
        using var scene = await SceneAsync();
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);
        var bread = await scene.World.SpawnAsync("Items/bread_loaf.cs", bobby);
        Assert.Null(scene.State.Positions.Get(bread));

        scene.State.Containers.Move(bread, Hall);

        Assert.Equal((5, 3), scene.At(bread));
    }

    [Fact]
    public async Task ARoomWithoutAPlanHasNoPositions()
    {
        using var scene = await SceneAsync();

        var id = await scene.World.SpawnLivingAsync(TestWorld.Hub);

        Assert.Null(scene.State.Positions.Get(id));
        Assert.False(scene.State.Walks.Start(id, 1, 1));
    }

    [Fact]
    public async Task PositionsAreWorkedOutAgainAfterAWorldIsLoaded()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(TestWorld.Hub);

        // Loading a saved world replaces the contents without any arrivals
        scene.State.Containers.FromSerializable(new() { [Hall] = [id] });

        Assert.Equal((1, 3), scene.At(id));
    }

    [Fact]
    public async Task SomeoneMovedByAWizardStandsAtTheStartOrAtTheDoorBack()
    {
        using var scene = await SceneAsync();
        var wizard = await scene.World.SpawnLivingAsync(Yard);
        scene.World.AddSession(wizard, "Wiz", wizard: true);
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);

        // From the yard the door back is the one to the yard
        await scene.World.RunAsync(new SummonCommand(), wizard, "summon bobby");
        Assert.Equal((0, 2), scene.At(bobby));

        // goto arrives by the door that leads back to the room one came from
        await scene.World.RunAsync(new GotoCommand(), wizard, "goto Rooms/hall.cs");
        Assert.Equal((6, 2), scene.At(wizard));
    }

    [Fact]
    public async Task FollowingAndFleeingComeInThroughTheSameDoor()
    {
        using var scene = await SceneAsync();
        var leader = await scene.World.SpawnLivingAsync(Hall);
        var follower = await scene.World.SpawnLivingAsync(Hall);
        scene.World.AddSession(leader, "Mats");
        scene.World.AddSession(follower, "Bob");
        await scene.World.RunAsync(new FollowCommand(), follower, "follow Mats");

        await scene.World.RunAsync(new GoCommand(), leader, "go east");

        Assert.Equal(Yard, scene.State.Containers.GetContainer(follower));
        Assert.Equal((0, 2), scene.At(leader));
        var (x, y) = scene.At(follower);
        Assert.Equal(1, Math.Abs(x) + Math.Abs(y - 2));
        Assert.Equal("e", scene.State.Positions.FacingOf(follower));

        var dummy = await scene.World.SpawnLivingAsync(Yard);
        for (var i = 0; i < 50 && scene.State.Containers.GetContainer(leader) == Yard; i++)
        {
            scene.State.Combat.Engage(dummy, leader, scene.Clock.Now);
            await scene.World.RunAsync(new FleeCommand(), leader, "flee");
        }

        // The only exit the yard shows leads back to the hall
        Assert.Equal(Hall, scene.State.Containers.GetContainer(leader));
        Assert.Equal((6, 2), scene.At(leader));
    }

    [Fact]
    public async Task WalkingTakesAStepAtATimeAndGoesRoundTheTable()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);

        Assert.True(scene.State.Walks.Start(id, 5, 1));
        Assert.Equal((1, 3), scene.At(id));

        var seen = new List<(int, int)>();
        for (var i = 0; i < 6; i++)
        {
            scene.Walk(1);
            seen.Add(scene.At(id));
        }

        Assert.Equal((5, 1), seen[^1]);
        Assert.DoesNotContain((3, 2), seen);
        Assert.False(scene.State.Walks.IsWalking(id));
    }

    [Fact]
    public async Task TheStepsOfAKeyHeldDownAreAsEvenAsThoseOfALongWalk()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);
        Assert.True(scene.State.Walks.Start(id, 2, 3));
        scene.Walk(1);
        Assert.Equal((2, 3), scene.At(id));

        // The next step is asked for a little after the last was taken, and comes when that one was due to end
        scene.Clock.Advance(WalkService.StepTime * 0.4);
        Assert.True(scene.State.Walks.Start(id, 3, 3));
        scene.State.Walks.Tick();
        Assert.Equal((2, 3), scene.At(id));
        scene.Clock.Advance(WalkService.StepTime * 0.6);
        scene.State.Walks.Tick();
        Assert.Equal((3, 3), scene.At(id));

        // After a rest a step takes its time again
        scene.Clock.Advance(WalkService.StepTime * 8);
        Assert.True(scene.State.Walks.Start(id, 2, 3));
        scene.State.Walks.Tick();
        Assert.Equal((3, 3), scene.At(id));
        scene.Walk(1);
        Assert.Equal((2, 3), scene.At(id));
    }

    [Fact]
    public async Task ALoopThatComesRoundLateDoesNotSlowAWalkDown()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);
        Assert.True(scene.State.Walks.Start(id, 5, 1));

        var steps = 0;
        var at = scene.At(id);
        for (var time = TimeSpan.Zero; time < WalkService.StepTime * 5; time += TimeSpan.FromMilliseconds(60))
        {
            scene.Clock.Advance(TimeSpan.FromMilliseconds(60));
            scene.State.Walks.Tick();
            if (scene.At(id) != at)
                steps++;
            at = scene.At(id);
        }
        Assert.Equal(5, steps);
    }

    [Fact]
    public async Task ANewGoalReplacesTheOldOne()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);

        scene.State.Walks.Start(id, 5, 1);
        scene.Walk(1);
        scene.State.Walks.Start(id, 1, 1);
        scene.Walk();

        Assert.Equal((1, 1), scene.At(id));
    }

    [Fact]
    public async Task ABlockedGoalIsRefusedAndATakenOneEndsBesideIt()
    {
        using var scene = await SceneAsync();
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);
        var id = await scene.World.SpawnLivingAsync(Hall);

        Assert.False(scene.State.Walks.Start(id, 3, 2));
        Assert.False(scene.State.Walks.Start(id, 0, 0));
        Assert.False(scene.State.Walks.Start(id, 40, 1));

        Assert.True(scene.State.Walks.Start(id, 5, 3));
        scene.Walk();
        var (x, y) = scene.At(id);
        Assert.Equal((5, 3), scene.At(bobby));
        Assert.Equal(1, Math.Abs(x - 5) + Math.Abs(y - 3));
    }

    [Fact]
    public async Task SomeoneWhoLeavesStopsWalking()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);
        scene.State.Walks.Start(id, 5, 1);

        scene.State.Containers.Move(id, TestWorld.Hub);

        Assert.False(scene.State.Walks.IsWalking(id));
        Assert.Null(scene.State.Positions.Get(id));
    }

    [Theory]
    [InlineData(HappeningKind.Speech, true)]
    [InlineData(HappeningKind.Item, true)]
    [InlineData(HappeningKind.Combat, true)]
    [InlineData(HappeningKind.Action, false)]
    public async Task SpeakingHandingAndAttackingWalkUpToTheOneLookingDoesNot(HappeningKind kind, bool walks)
    {
        using var scene = await SceneAsync();
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);
        var id = await scene.World.SpawnLivingAsync(Hall);

        scene.State.Notifier.Publish(new Happening
        {
            Kind = kind,
            RoomId = Hall,
            Template = "$N $vturn to $t.",
            ActorId = id,
            TargetId = bobby
        });
        scene.Walk();

        var (x, y) = scene.At(id);
        if (walks)
            Assert.Equal(1, Math.Abs(x - 5) + Math.Abs(y - 3));
        else
            Assert.Equal((1, 3), (x, y));
    }

    [Fact]
    public async Task TellingSomeoneWalksUpToThem()
    {
        using var scene = await SceneAsync();
        var bobby = await scene.World.SpawnAsync("npcs/bobby.cs", Hall);
        var id = await scene.World.SpawnLivingAsync(Hall);
        scene.World.AddSession(id, "Mats");

        await scene.World.RunAsync(new TellCommand(), id, "tell bobby hello");
        scene.Walk();

        var (x, y) = scene.At(id);
        Assert.Equal(1, Math.Abs(x - 5) + Math.Abs(y - 3));
        Assert.Equal((5, 3), scene.At(bobby));
    }

    [Fact]
    public async Task AFigureWhoseCellBecomesWallIsMovedToTheNearestFreeOne()
    {
        using var scene = await SceneAsync();
        var id = await scene.World.SpawnLivingAsync(Hall);
        Assert.Equal((1, 3), scene.At(id));

        var walled = HallRows.ToArray();
        walled[3] = "##...g#";
        walled[1] = "#@....#";
        walled[2] = "#..T..E";
        scene.World.Write(Hall, HallSource(walled));
        await scene.State.Objects!.ReloadBlueprintAsync(Hall, scene.State);

        var at = scene.At(id);
        Assert.NotEqual((1, 3), at);
        Assert.Equal(1, Math.Abs(at.Item1 - 1) + Math.Abs(at.Item2 - 3));
    }
}
