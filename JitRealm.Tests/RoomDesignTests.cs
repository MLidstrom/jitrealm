using JitRealm.Mud;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Rooms of the room editor: written into the source, read back, walked and shown.</summary>
public sealed class RoomDesignTests
{
    private const string Cellar = "Rooms/cellar.cs";

    private static readonly string Catalogue =
        File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json"));

    private static readonly TileCatalog Tiles = Load();

    private static TileCatalog Load() =>
        TileCatalog.Load(Path.Combine(Repository.Root, "World", "data", "tiles.json")).Catalog
        ?? throw new InvalidOperationException("No tile catalogue.");

    private static readonly string Template =
        File.ReadAllText(Path.Combine(Repository.Root, "World", "templates", "room.template"))
            .Replace("{{NAME}}", "Cellar")
            .Replace("{{CLASS_NAME}}", "Cellar")
            .Replace("{{DESCRIPTION}}", "Damp.");

    private static string?[][] Floor(int width, int height, string material) =>
        Enumerable.Range(0, height).Select(_ => Enumerable.Repeat<string?>(material, width).ToArray()).ToArray();

    // Six by four cells with a wall between the third and the fourth column
    private static RoomDoc Divided(string opening)
    {
        var walls = Enumerable.Range(0, 4)
            .Select(y => new WallDoc(3, y, "w", "wall_brick", "wall_stone", y == 1 ? opening : ""))
            .ToList();
        return new RoomDoc(6, 4, Floor(6, 4, "floor_stone"), walls,
            [new ObjectDoc("barrel", 0, 0, "s"), new ObjectDoc("table", 4, 3, "s"), new ObjectDoc("rug", 0, 2, "s")],
            [], [new SpotDoc(1, 1, "start")]);
    }

    private static string Written(RoomDoc room)
    {
        var (source, errors) = RoomDesignFile.Write(Template, room, Tiles, material => material);
        Assert.Empty(errors);
        return source!;
    }

    private static async Task<(TestWorld World, IRoom Room, ReadPlan Plan)> LoadAsync(string source)
    {
        var world = await TestWorld.CreateAsync();
        world.Write("data/tiles.json", Catalogue);
        world.Write(Cellar, source);
        var room = await world.State.Objects!.LoadAsync<IRoom>(Cellar, world.State);
        var result = world.State.FloorPlans.Check(room)!;
        Assert.Empty(result.Errors);
        return (world, room, result.Plan!);
    }

    [Fact]
    public async Task WhatAWallIsBuiltOfIsKeptApartFromItsCover()
    {
        var room = Divided("door");
        var walls = room.Walls.Select(w => w.Y == 1 ? w with { Material = "wall_wood" } : w).ToList();

        var source = Written(room with { Walls = walls });
        var (read, error) = RoomDesignFile.Read(source, Tiles, tile => tile);
        var (world, _, plan) = await LoadAsync(source);
        using var _world = world;

        Assert.Null(error);
        Assert.Equal(walls, read!.Walls);
        Assert.Equal(["wall_brick", "wall_wood", "wall_brick", "wall_brick"],
            plan.Design!.Walls.OrderBy(w => w.Y).Select(w => w.Material));
        // A wall with nothing on it is not listed
        Assert.DoesNotContain("WallMaterials", Written(room));
    }

    [Fact]
    public async Task ADoorToAHiddenExitIsShownAsWall()
    {
        var room = Divided("door") with { Exits = [new ExitDoc(3, 1, "north")] };
        var withExit = Template.Replace("// [\"north\"] = \"Rooms/other_room.cs\",", "[\"north\"] = \"Rooms/other_room.cs\",");
        var (source, errors) = RoomDesignFile.Write(withExit, room, Tiles, material => material);
        Assert.Empty(errors);
        var (world, _, plan) = await LoadAsync(source!);
        using var _world = world;

        var hidden = new HashSet<string> { "north" };
        Assert.Equal(1, plan.ShownWalls(new HashSet<string>()).Count(w => w.Opening == "door"));
        Assert.DoesNotContain(plan.ShownWalls(hidden), w => w.Opening == "door");
    }

    [Fact]
    public void WhatIsWrittenIsReadBack()
    {
        var room = Divided("door");

        var (read, error) = RoomDesignFile.Read(Written(room), Tiles, tile => tile);

        Assert.Null(error);
        Assert.Equal((6, 4), (read!.Width, read.Height));
        Assert.Equal(room.Floor, read.Floor);
        Assert.Equal(room.Walls, read.Walls);
        Assert.Equal(room.Objects.OrderBy(o => o.Tile), read.Objects.OrderBy(o => o.Tile));
        Assert.Equal(room.Spots, read.Spots);
    }

    [Fact]
    public void TheWayThingsFaceIsSavedWithTheRoom()
    {
        var room = Divided("door") with
        {
            Objects =
            [
                new ObjectDoc("chair", 0, 0, "n"), new ObjectDoc("chair", 1, 0, "e"), new ObjectDoc("chair", 2, 0, "w"),
                new ObjectDoc("chair", 0, 3, "s"), new ObjectDoc("table", 4, 3, "n"), new ObjectDoc("bookshelf", 4, 0, "w"),
                new ObjectDoc("bench", 1, 1, "e"), new ObjectDoc("rug", 3, 0, "n"),
            ],
            Spots = [new SpotDoc(3, 1, "start"), new SpotDoc(5, 1, "npcs/smith.cs", "w"), new SpotDoc(5, 2, "npcs/cat.cs")]
        };
        var source = Written(room);

        var (read, error) = RoomDesignFile.Read(source, Tiles, tile => tile);

        Assert.Null(error);
        Assert.Equal(room.Objects.OrderBy(o => (o.Tile, o.X, o.Y)), read!.Objects.OrderBy(o => (o.Tile, o.X, o.Y)));
        Assert.Equal(room.Spots, read.Spots);
        Assert.Contains("(\"chair\", 0, 0, \"n\")", source);
        // What the plan already implies is not written out
        Assert.DoesNotContain("(\"chair\", 0, 3,", source);
        Assert.Equal(source, RoomDesignFile.Write(source, read, Tiles, material => material).Source);
    }

    [Fact]
    public async Task APlanGivesEachThingTheWayItFaces()
    {
        var (world, _, plan) = await LoadAsync(Written(Divided("door") with
        {
            Objects = [new ObjectDoc("chair", 0, 0, "n"), new ObjectDoc("table", 4, 3, "n")]
        }));
        using var _ = world;

        Assert.Equal(["chair n", "table n"], plan.Things.Select(t => $"{t.Tile} {t.Facing}").Order());
    }

    [Fact]
    public void AWayThatDoesNotMatchTheCellsIsAFault()
    {
        var (source, errors) = RoomDesignFile.Write(Template, Divided("door") with
        {
            Objects = [new ObjectDoc("chair", 0, 0, "up")]
        }, Tiles, material => material);

        Assert.Null(source);
        Assert.Contains(errors, e => e.Contains("must face"));
    }

    [Fact]
    public void WritingAgainChangesNothingAndKeepsTheRestOfTheFile()
    {
        var source = Written(Divided("window"));
        var (read, _) = RoomDesignFile.Read(source, Tiles, tile => tile);

        var (again, errors) = RoomDesignFile.Write(source, read!, Tiles, material => material);

        Assert.Empty(errors);
        Assert.Equal(source, again);
        Assert.Contains("IHasRoomDesign", again);
        Assert.Contains("\"Damp.\"", again);
    }

    [Fact]
    public void APlanWithoutADesignGetsWallsOnTheEdges()
    {
        var rows = string.Join(", ", new[] { "#####", "#...#", "#.@.#", "#...#", "#####" }.Select(row => $"\"{row}\""));
        var source = $$"""
            public sealed class Old : IndoorRoomBase, IHasFloorPlan
            {
                public IReadOnlyList<string> FloorPlan => new[] { {{rows}} };
                public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string> { ['#'] = "wall_wood", ['.'] = "floor_wood" };
                public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>();
                public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            }
            """;

        var (room, error) = RoomDesignFile.Read(source, Tiles, tile => tile);

        Assert.Null(error);
        // The ring of wall tiles has no floor, and three walls stand on each side within it
        Assert.Null(room!.Floor[0][0]);
        Assert.Equal("floor_wood", room.Floor[1][1]);
        Assert.Equal(4 * 3, room.Walls.Count);
        Assert.All(room.Walls, w => Assert.Equal("wall_wood", w.Near));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("window", false)]
    [InlineData("door", true)]
    public async Task OnlyADoorLetsOneThroughAWall(string opening, bool through)
    {
        var (world, _, plan) = await LoadAsync(Written(Divided(opening)));
        using var _ = world;

        var path = PathFinder.Find(plan, (1, 1), (5, 1));

        Assert.False(plan.CanStep((2, 0), (3, 0)));
        Assert.Equal(through, plan.CanStep((2, 1), (3, 1)));
        Assert.Equal(through, path is not null);
        // What cannot be reached from the start is not walkable
        Assert.Equal(through, plan.IsWalkable(5, 1));
    }

    [Fact]
    public async Task TheSceneCarriesTheDesign()
    {
        var (world, _, _) = await LoadAsync(Written(Divided("door")));
        using var _ = world;
        var player = await world.SpawnLivingAsync(Cellar);
        world.AddSession(player, "Mats");

        var scene = SceneBuilder.Build(world.State, SceneBuilder.Capture(world.State, player)!);

        var design = scene.Design!;
        Assert.Equal("floor_stone", design.Materials[design.Floor[0][0]]);
        Assert.Equal(4, design.Walls.Count);
        var door = Assert.Single(design.Walls, w => w[5] == 1);
        Assert.Equal((3, 1, 1), (door[0], door[1], door[2]));
        Assert.Equal("wall_brick", design.Materials[door[3]]);
    }

    [Fact]
    public void AWallThroughFurnitureIsRefused()
    {
        var room = Divided("door") with { Objects = [new ObjectDoc("table", 2, 0, "s")] };

        var (source, errors) = RoomDesignFile.Write(Template, room, Tiles, material => material);

        Assert.Null(source);
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void ARoomThatComputesItsPlanCannotBeEdited()
    {
        const string source = """
            public sealed class Odd : IndoorRoomBase, IHasFloorPlan
            {
                public IReadOnlyList<string> FloorPlan => Make();
            }
            """;

        var (room, error) = RoomDesignFile.Read(source, Tiles, tile => tile);

        Assert.Null(room);
        Assert.NotNull(error);
    }
}
