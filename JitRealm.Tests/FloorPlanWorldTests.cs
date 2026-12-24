using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Floor plans in a running world: checked on load and reload, and following tiles.json.</summary>
public sealed class FloorPlanWorldTests
{
    private const string Room = "Rooms/planned.cs";

    private const string Catalog = """
        { "tiles": {
            "wall":  { "kind": "wall",  "sprite": "w", "walkable": false, "height": 4 },
            "floor": { "kind": "floor", "sprite": "f", "walkable": true } } }
        """;

    private static string Source(string rows) => $$"""
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class Planned : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "A planned room";
            protected override string GetDefaultDescription() => "Planned.";
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
            {
                ["north"] = "Rooms/hub.cs"
            };

            public IReadOnlyList<string> FloorPlan => new[] { {{rows}} };
            public IReadOnlyDictionary<char, string> Legend =>
                new Dictionary<char, string> { ['#'] = "wall", ['.'] = "floor" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string>();
        }
        """;

    private const string GoodRows = "\"##N##\", \"#...#\", \"#####\"";
    private const string BadRows = "\"##N##\", \"#..#\", \"#####\"";

    private static async Task<(TestWorld, IRoom)> LoadAsync(string rows, string? catalog = Catalog)
    {
        var world = await TestWorld.CreateAsync();
        if (catalog is not null)
            world.Write("data/tiles.json", catalog);
        world.Write(Room, Source(rows));
        var room = await world.State.Objects!.LoadAsync<IRoom>(Room, world.State);
        return (world, room);
    }

    [Fact]
    public async Task ARoomWithAGoodPlanHasAPlanAndNothingIsReported()
    {
        var (world, room) = await LoadAsync(GoodRows);
        using (world)
        {
            Assert.NotNull(world.State.FloorPlans.Get(room));
            Assert.Empty(world.State.FloorPlans.TakeReports());
        }
    }

    [Fact]
    public async Task ARoomInTheSandboxCanListFlatThings()
    {
        using var world = await TestWorld.CreateAsync();
        world.Write("data/tiles.json", """
            { "tiles": {
                "wall":  { "kind": "wall",   "sprite": "w", "walkable": false, "height": 2 },
                "floor": { "kind": "floor",  "sprite": "f", "walkable": true },
                "rug":   { "kind": "object", "sprite": "r", "walkable": true, "height": 0, "size": [2, 1] } } }
            """);
        world.Write(Room, Source(GoodRows).Replace(
            "public IReadOnlyList<string> FloorPlan",
            "public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[] { (\"rug\", 1, 1, false) };\n    public IReadOnlyList<string> FloorPlan"));

        var room = await world.State.Objects!.LoadAsync<IRoom>(Room, world.State);

        var plan = world.State.FloorPlans.Get(room);
        Assert.NotNull(plan);
        Assert.Equal("rug", Assert.Single(plan.FlatThings).Tile);
    }

    [Fact]
    public async Task ARoomWithoutAPlanIsNotChecked()
    {
        using var world = await TestWorld.CreateAsync();
        var hub = world.State.Objects!.Get<IRoom>(TestWorld.Hub)!;

        Assert.Null(world.State.FloorPlans.Get(hub));
        Assert.Empty(world.State.FloorPlans.TakeReports());
    }

    [Fact]
    public async Task ARoomWithAFaultyPlanHasNoSceneAndTheFaultIsReportedOnce()
    {
        var (world, room) = await LoadAsync(BadRows);
        using (world)
        {
            var report = Assert.Single(world.State.FloorPlans.TakeReports());
            Assert.Contains(Room, report);
            Assert.Contains("Row 2", report);
            Assert.Null(world.State.FloorPlans.Get(room));
            Assert.Empty(world.State.FloorPlans.TakeReports());
        }
    }

    [Fact]
    public async Task AFixedFileGivesTheRoomItsSceneAfterAReload()
    {
        var (world, _) = await LoadAsync(BadRows);
        using (world)
        {
            world.State.FloorPlans.TakeReports();
            world.Write(Room, Source(GoodRows));

            await world.State.Objects!.ReloadBlueprintAsync(Room, world.State);

            var room = world.State.Objects.Get<IRoom>(Room)!;
            Assert.NotNull(world.State.FloorPlans.Get(room));
            Assert.Empty(world.State.FloorPlans.TakeReports());
        }
    }

    [Fact]
    public async Task AMissingCatalogGivesNoScene()
    {
        var (world, room) = await LoadAsync(GoodRows, catalog: null);
        using (world)
        {
            var reports = world.State.FloorPlans.TakeReports();

            Assert.Contains(reports, r => r.Contains("tiles.json"));
            Assert.Null(world.State.FloorPlans.Get(room));
        }
    }

    [Fact]
    public async Task ASavedTilesFileIsReadAgain()
    {
        var (world, room) = await LoadAsync(GoodRows);
        using (world)
        {
            using var watcher = new WorldWatcher(world.Root);
            Assert.NotNull(world.State.FloorPlans.Get(room));

            // The tile the plan calls "floor" is renamed, so the legend names a tile that is not there
            world.Write("data/tiles.json", Catalog.Replace("\"floor\":", "\"other\":"));
            var result = await ApplyAsync(world, watcher);

            Assert.Contains("data/tiles.json", result.Reloaded);
            Assert.Null(world.State.FloorPlans.Get(room));
            Assert.Contains(world.State.FloorPlans.TakeReports(), r => r.Contains("floor"));

            world.Write("data/tiles.json", Catalog);
            await ApplyAsync(world, watcher);

            Assert.NotNull(world.State.FloorPlans.Get(room));
        }
    }

    [Fact]
    public async Task ADamagedTilesFileLeavesTheOldCatalogInUse()
    {
        var (world, room) = await LoadAsync(GoodRows);
        using (world)
        {
            using var watcher = new WorldWatcher(world.Root);
            Assert.NotNull(world.State.FloorPlans.Get(room));

            world.Write("data/tiles.json", "{ not json");
            var result = await ApplyAsync(world, watcher);

            Assert.Contains(result.Errors, e => e.Contains("JSON"));
            Assert.NotNull(world.State.FloorPlans.Get(room));
        }
    }

    private static async Task<WorldReloadResult> ApplyAsync(TestWorld world, WorldWatcher watcher)
    {
        WorldReloadResult? result = null;
        for (var i = 0; i < 100 && result is null; i++)
        {
            await Task.Delay(50);
            result = await watcher.ApplyAsync(world.State);
        }

        return result ?? throw new InvalidOperationException("The change was never noticed.");
    }
}
