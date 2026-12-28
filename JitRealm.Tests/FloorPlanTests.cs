using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

public sealed class FloorPlanTests
{
    private static TileCatalog Tiles() => new(
    [
        new TileInfo("wall", "wall", "stone", "wall", false, 4, null),
        new TileInfo("floor", "floor", "stone", "floor", true, 0, null),
        new TileInfo("table", "object", "wood", "table", false, 1, null),
    ]);

    private static readonly IReadOnlyDictionary<char, string> Legend =
        new Dictionary<char, string> { ['#'] = "wall", ['.'] = "floor", ['T'] = "table" };

    private static readonly IReadOnlyDictionary<char, string> Doors =
        new Dictionary<char, string> { ['N'] = "north" };

    private static readonly IReadOnlyDictionary<char, string> Spots =
        new Dictionary<char, string> { ['@'] = "start", ['i'] = "npcs/innkeeper.cs" };

    private static readonly string[] Good =
    [
        "##N##",
        "#..i#",
        "#.T.#",
        "#@..#",
        "#####",
    ];

    private static FloorPlanResult Read(
        IReadOnlyList<string>? rows = null,
        IReadOnlyDictionary<char, string>? legend = null,
        IReadOnlyDictionary<char, string>? doors = null,
        IReadOnlyDictionary<char, string>? spots = null,
        string[]? exits = null,
        string[]? hidden = null,
        TileCatalog? tiles = null) =>
        FloorPlanReader.Read(rows ?? Good, legend ?? Legend, doors ?? Doors, spots ?? Spots,
            exits ?? ["north"], new HashSet<string>(hidden ?? []), tiles ?? Tiles());

    [Fact]
    public void AGoodPlanIsRead()
    {
        var r = Read();

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(5, r.Plan!.Width);
        Assert.Equal(5, r.Plan.Height);
        Assert.Equal(new PlanDoor(2, 0, "north"), Assert.Single(r.Plan.Doors));
        Assert.Equal(new PlanSpot(3, 1, "npcs/innkeeper.cs"), Assert.Single(r.Plan.Spots));
        Assert.Equal((1, 3), r.Plan.Start);
    }

    [Fact]
    public void AnEmptyPlanIsRefused()
    {
        Assert.False(Read(rows: []).Ok);
        Assert.False(Read(rows: [""]).Ok);
    }

    [Fact]
    public void RowsOfDifferentLengthAreRefused()
    {
        var r = Read(rows: ["##N##", "#..i", "#.T.#", "#@..#", "#####"]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("Row 2"));
    }

    [Fact]
    public void ATooBigPlanIsRefused()
    {
        var wide = new string('.', 33);
        var r = Read(rows: [wide, wide], doors: new Dictionary<char, string>(), exits: [], spots: new Dictionary<char, string>());

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("most is 32"));
    }

    [Fact]
    public void ThirtyTwoBy32IsAllowed()
    {
        var rows = Enumerable.Repeat(new string('.', 32), 32).ToArray();
        var r = Read(rows: rows, doors: new Dictionary<char, string>(), exits: [], spots: new Dictionary<char, string>());

        Assert.True(r.Ok, string.Join("; ", r.Errors));
    }

    [Fact]
    public void AnUnknownCharacterIsRefusedWithItsPlace()
    {
        var r = Read(rows: ["##N##", "#..i#", "#.X.#", "#@..#", "#####"]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("Row 3, column 3") && e.Contains("'X'"));
    }

    [Fact]
    public void ALegendNameThatIsNotATileIsRefused()
    {
        var legend = new Dictionary<char, string>(Legend) { ['T'] = "sofa" };

        var r = Read(legend: legend);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("sofa"));
    }

    [Fact]
    public void ADoorToAnExitThatDoesNotExistIsRefused()
    {
        var r = Read(exits: ["south"]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("no such exit"));
    }

    [Fact]
    public void AVisibleExitWithoutADoorIsRefused()
    {
        var r = Read(exits: ["north", "east"]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("\"east\"") && e.Contains("no door"));
    }

    [Fact]
    public void AHiddenExitNeedsNoDoor()
    {
        var r = Read(exits: ["north", "crack"], hidden: ["crack"]);

        Assert.True(r.Ok, string.Join("; ", r.Errors));
    }

    [Fact]
    public void ADoorThatIsNotOnThePlanIsRefused()
    {
        var r = Read(rows: ["#####", "#..i#", "#.T.#", "#@..#", "#####"]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("does not appear"));
    }

    [Fact]
    public void ADoorThatCannotBeReachedIsRefused()
    {
        // The door is walled off from the start by a row of walls
        var r = Read(rows:
        [
            "##N##",
            "#####",
            "#.i.#",
            "#@..#",
            "#####",
        ]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("\"north\"") && e.Contains("cannot be reached"));
    }

    [Fact]
    public void ASpotThatCannotBeReachedIsRefused()
    {
        var r = Read(rows:
        [
            "##N##",
            "#.#i#",
            "#.#.#",
            "#@#.#",
            "#####",
        ]);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("npcs/innkeeper.cs") && e.Contains("cannot be reached"));
    }

    [Fact]
    public void ThePlanChecksFromTheFirstDoorWhenThereIsNoStart()
    {
        var spots = new Dictionary<char, string> { ['i'] = "npcs/innkeeper.cs" };

        var r = Read(rows: ["##N##", "#..i#", "#.T.#", "#...#", "#####"], spots: spots);

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Null(r.Plan!.Start);
    }

    [Fact]
    public void ACharacterThatMeansTwoThingsIsRefused()
    {
        var spots = new Dictionary<char, string>(Spots) { ['T'] = "npcs/x.cs" };

        var r = Read(spots: spots);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("more than one"));
    }

    [Fact]
    public void TwoStartsAreRefused()
    {
        var spots = new Dictionary<char, string>(Spots) { ['s'] = "start" };

        var r = Read(rows: ["##N##", "#..i#", "#.T.#", "#@.s#", "#####"], spots: spots);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("More than one"));
    }

    [Fact]
    public void ACatalogIsReadFromJson()
    {
        var (catalog, error) = TileCatalog.Parse("""
            { "tiles": {
                "floor": { "kind": "floor", "sprite": "floor_stone", "walkable": true },
                "torch": { "kind": "object", "sprite": "torch", "walkable": false, "height": 3,
                           "light": { "color": "#ffb060", "radius": 4, "flicker": 0.05 } } } }
            """);

        Assert.Null(error);
        Assert.True(catalog!.Find("floor")!.Walkable);
        Assert.Equal(4, catalog.Find("torch")!.Light!.Radius);
        Assert.Null(catalog.Find("floor")!.Light);
    }

    [Theory]
    [InlineData("""{ "tiles": { "a": { "kind": "sky", "sprite": "a", "walkable": true } } }""", "kind")]
    [InlineData("""{ "tiles": { "a": { "kind": "floor", "walkable": true } } }""", "sprite")]
    [InlineData("""{ "tiles": { "a": { "kind": "floor", "sprite": "a" } } }""", "walkable")]
    [InlineData("""{ "tiles": { "a": { "kind": "floor", "sprite": "a", "walkable": true, "height": 99 } } }""", "height")]
    [InlineData("""{ "tiles": { "a": { "kind": "object", "sprite": "a", "walkable": false, "light": { "color": "red", "radius": 3 } } } }""", "color")]
    [InlineData("""{ "tiles": { "a": { "kind": "object", "sprite": "a", "walkable": false, "light": { "color": "#ffffff", "radius": 0 } } } }""", "radius")]
    [InlineData("""{ "tiles": { "a": { "kind": "object", "sprite": "a", "walkable": false, "light": { "color": "#ffffff", "radius": 3, "flicker": 2 } } } }""", "flicker")]
    [InlineData("""{ "nothing": {} }""", "tiles")]
    [InlineData("not json", "JSON")]
    public void ACatalogWithAFaultIsRefusedAsAWhole(string json, string mentions)
    {
        var (catalog, error) = TileCatalog.Parse(json);

        Assert.Null(catalog);
        Assert.Contains(mentions, error);
    }

    private static TileCatalog Furnished() => new(
    [
        .. Tiles().All,
        new TileInfo("shelf", "object", "wood", "shelf", false, 2, null, 1, 2),
        new TileInfo("rug", "object", "cloth", "rug", true, 0, null, 3, 2),
    ]);

    private static readonly IReadOnlyDictionary<char, string> ShelfLegend =
        new Dictionary<char, string>(Legend) { ['B'] = "shelf", ['C'] = "shelf" };

    private static FloorPlanResult Furnish(string[] rows,
        params (string Tile, int X, int Y, bool Turned)[] flat) =>
        FloorPlanReader.Read(rows, ShelfLegend, new Dictionary<char, string>(), new Dictionary<char, string>(),
            [], new HashSet<string>(), Furnished(), flat);

    [Fact]
    public void AThingOfSeveralCellsIsOneThing()
    {
        var r = Furnish(["B...", "B.BB"]);

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(
            [new PlanThing("shelf", 0, 0, 1, 2, false), new PlanThing("shelf", 2, 1, 2, 1, true, "e")],
            r.Plan!.Things);
    }

    [Fact]
    public void TwoAlikeSideBySideNeedACharacterEach()
    {
        Assert.False(Furnish(["BB..", "BB.."]).Ok);

        var r = Furnish(["BC..", "BC.."]);

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(2, r.Plan!.Things.Count);
    }

    [Theory]
    [InlineData("B...", "....")]
    [InlineData("B...", "B...", "B...")]
    [InlineData("BB..", "B...")]
    public void AnAreaOfTheWrongShapeIsRefused(params string[] rows)
    {
        var r = Furnish(rows);

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("\"shelf\"") && e.Contains("1 by 2"));
    }

    [Fact]
    public void ThingsStandOnAFlatThing()
    {
        var r = Furnish(["....", ".T..", "...."], ("rug", 0, 0, false));

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(new PlanThing("rug", 0, 0, 3, 2, false), Assert.Single(r.Plan!.FlatThings));
        Assert.Equal(new PlanThing("table", 1, 1, 1, 1, false), Assert.Single(r.Plan.Things));
    }

    [Fact]
    public void AFlatThingCanBeTurned()
    {
        var r = Furnish(["....", "....", "...."], ("rug", 1, 0, true));

        Assert.True(r.Ok, string.Join("; ", r.Errors));
        Assert.Equal(new PlanThing("rug", 1, 0, 2, 3, true, "e"), Assert.Single(r.Plan!.FlatThings));
    }

    [Theory]
    [InlineData("rug", 2, 0, "outside")]
    [InlineData("rug", -1, 0, "outside")]
    [InlineData("rug", 0, 2, "outside")]
    [InlineData("table", 0, 0, "not flat")]
    [InlineData("sofa", 0, 0, "tiles.json")]
    public void AMisplacedFlatThingIsRefused(string tile, int x, int y, string mentions)
    {
        var r = Furnish(["....", "....", "...."], (tile, x, y, false));

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains(mentions));
    }

    [Fact]
    public void AFlatThingOnAWallIsRefused()
    {
        var r = Furnish(["#...", "...."], ("rug", 0, 0, false));

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("wall"));
    }

    [Fact]
    public void AFlatThingWrittenOnThePlanIsRefused()
    {
        var legend = new Dictionary<char, string>(Legend) { ['R'] = "rug" };

        var r = Read(rows: ["##N##", "#..i#", "#.R.#", "#@..#", "#####"], legend: legend, tiles: Furnished());

        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("FlatThings"));
    }

    [Theory]
    [InlineData("""{ "kind": "object", "sprite": "a", "walkable": false, "height": 1, "size": [0, 1] }""", "size")]
    [InlineData("""{ "kind": "object", "sprite": "a", "walkable": false, "height": 1, "size": 2 }""", "size")]
    [InlineData("""{ "kind": "floor", "sprite": "a", "walkable": true, "size": [2, 1] }""", "size")]
    [InlineData("""{ "kind": "object", "sprite": "a", "walkable": true, "height": 1 }""", "walkable")]
    [InlineData("""{ "kind": "object", "sprite": "a", "walkable": false, "height": 0 }""", "walkable")]
    public void ASizeOrHeightThatDoesNotFitIsRefused(string tile, string mentions)
    {
        var (catalog, error) = TileCatalog.Parse($$"""{ "tiles": { "a": {{tile}} } }""");

        Assert.Null(catalog);
        Assert.Contains(mentions, error);
    }

    // A room is as large as it needs to be, but its plan is a rectangle within what the reader takes
    [Fact]
    public void EveryRoomOfTheWorldHasARectangularPlan()
    {
        var planned = Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", "Rooms"), "*.cs", SearchOption.AllDirectories)
            .Select(file => (file, plan: System.Text.RegularExpressions.Regex.Match(File.ReadAllText(file),
                @"FloorPlan => new\[\]\s*\{(.*?)\};", System.Text.RegularExpressions.RegexOptions.Singleline)))
            .Where(room => room.plan.Success)
            .ToList();

        Assert.NotEmpty(planned);
        Assert.All(planned, room =>
        {
            var rows = System.Text.RegularExpressions.Regex.Matches(room.plan.Groups[1].Value, "\"([^\"]*)\"")
                .Select(row => row.Groups[1].Value)
                .ToList();
            Assert.True(rows.Count is >= 3 and <= FloorPlanReader.MaxSize && rows[0].Length is >= 3 and <= FloorPlanReader.MaxSize &&
                rows.All(r => r.Length == rows[0].Length), $"{Path.GetFileName(room.file)} is not a rectangle of 3 to {FloorPlanReader.MaxSize} cells.");
        });
    }

    [Fact]
    public void EveryRoomOfTheWorldHasADesignedPlan()
    {
        var without = Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", "Rooms"), "*.cs", SearchOption.AllDirectories)
            // Only a room with a design gets painted floors and walls in the client
            .Where(file => !File.ReadAllText(file).Contains("IHasRoomDesign"))
            .Select(Path.GetFileName);

        Assert.Empty(without);
    }

    [Fact]
    public void EveryPieceOfFurnitureInAShownRoomHasSomethingToSayWhenExamined()
    {
        var (catalog, _) = TileCatalog.Load(Path.Combine(Repository.Root, "World", "data", "tiles.json"));
        var furniture = catalog!.All.Where(t => t.Kind is "object" or "decal").Select(t => t.Name).ToHashSet();
        var missing = new List<string>();

        foreach (var file in Directory.EnumerateFiles(Path.Combine(Repository.Root, "World", "Rooms"), "*.cs", SearchOption.AllDirectories))
        {
            var source = File.ReadAllText(file);
            if (source.Contains("IQuietRoom")) // no scene, so nothing to click
                continue;

            var legend = System.Text.RegularExpressions.Regex.Match(source, @"\bLegend\s*=>[^;]*;").Value;
            var details = System.Text.RegularExpressions.Regex.Match(source, @"\bDetails\b[\s\S]*?\};").Value;
            foreach (var tile in furniture.Where(t => legend.Contains($"\"{t}\"")))
            {
                // As the web client says it (web/src/lib/scene/pick.ts); a plural answers too
                var name = tile == "torch_wall" ? "torch" : tile.Replace('_', ' ');
                if (!details.Contains($"[\"{name}\"]") && !details.Contains($"[\"{name}s\"]"))
                    missing.Add($"{Path.GetRelativePath(Repository.Root, file)}: {name}");
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void TheShippedCatalogIsValid()
    {
        var root = typeof(FloorPlanTests).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>().Single(a => a.Key == "RepositoryRoot").Value!;

        var (catalog, error) = TileCatalog.Load(Path.Combine(root, "World", "data", "tiles.json"));

        Assert.Null(error);
        Assert.NotEmpty(catalog!.All);
        Assert.All(catalog.All, t => Assert.False(string.IsNullOrWhiteSpace(t.Sprite)));
    }
}
