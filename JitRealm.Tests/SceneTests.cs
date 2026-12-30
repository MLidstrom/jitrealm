using System.Text;
using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Formatting;
using JitRealm.Mud.Network;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What a browser is told of a room with a floor plan.</summary>
public sealed class SceneTests
{
    private const string Vault = "Rooms/vault.cs";

    private const string Source = """
        using System.Collections.Generic;
        using JitRealm.Mud;

        public sealed class Vault : IndoorRoomBase, IHasFloorPlan
        {
            protected override string GetDefaultName() => "The Vault";
            protected override string GetDefaultDescription() => "Cold.";
            public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                { ["north"] = "Rooms/hub.cs", ["crawlway"] = "Rooms/other.cs" };
            public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "crawlway" };
            public IReadOnlyList<string> FloorPlan => new[] { "##N##", "#...#", "#.T.K", "#@..#", "#####" };
            public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                { ['#'] = "wall_stone", ['.'] = "floor_stone", ['T'] = "torch_wall" };
            public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>
                { ['N'] = "north", ['K'] = "crawlway" };
            public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
        }
        """;

    private static async Task<(TestWorld World, string Player)> VaultAsync()
    {
        var world = await TestWorld.CreateAsync();
        world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        world.Write(Vault, Source);
        await world.State.Objects!.LoadAsync<IRoom>(Vault, world.State);
        var player = await world.SpawnLivingAsync(Vault);
        world.AddSession(player, "Mats");
        return (world, player);
    }

    private static string Json<T>(T message) => Encoding.UTF8.GetString(WebProtocol.Encode(message));

    [Fact]
    public async Task TheSceneHasTheRoomItsFurnitureItsLightAndWhoIsThere()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        var dummy = await world.SpawnLivingAsync(Vault);

        var scene = SceneBuilder.Build(world.State, SceneBuilder.Capture(world.State, player)!);

        Assert.Equal((5, 5), (scene.Width, scene.Height));
        Assert.Equal("north", Assert.Single(scene.Doors).Exit);
        Assert.Equal(player, scene.You);
        Assert.Equal(new[] { player, dummy }, scene.Entities.Select(e => e.Id));
        var light = Assert.Single(scene.Lights);
        Assert.Equal((2.0, 2.0, "#ffb060"), (light.X, light.Y, light.Color));
        Assert.Equal("torch_wall", scene.Tiles[Assert.Single(scene.Things)[0]].Name);
        Assert.Equal("floor_stone", scene.Tiles[scene.Cells[0][2]].Name);
        Assert.False(scene.Outdoors);
    }

    private sealed class Sky : IWeatherDaemon
    {
        public string Id => "daemons/sky.cs";
        public string Name => "sky";
        public string Description => "";
        public IReadOnlyDictionary<string, string> Details => new Dictionary<string, string>();
        public string DaemonId => "WEATHER_D";
        public void Initialize(IMudContext ctx) { }
        public void Create(WorldState state) { }
        public bool IsRaining { get; set; }
        public bool IsLowVisibility { get; set; }
        public bool IsDangerous => false;
        public string WeatherDescription => "";
    }

    [Fact]
    public async Task RainAndFogAreToldOfOutdoorsOnly()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        var sky = new Sky { IsRaining = true, IsLowVisibility = true };
        world.State.Daemons.Register(sky, sky.Id);

        var indoors = SceneBuilder.Capture(world.State, player)!;
        Assert.Equal("clear", indoors.Weather);

        world.Write("Rooms/yard.cs", Source.Replace("class Vault : IndoorRoomBase", "class Vault : OutdoorRoomBase"));
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/yard.cs", world.State);
        var walker = await world.SpawnLivingAsync("Rooms/yard.cs");
        world.AddSession(walker, "Tom");

        var rain = SceneBuilder.Capture(world.State, walker)!;
        sky.IsRaining = false;
        var fog = SceneBuilder.Capture(world.State, walker)!;
        sky.IsLowVisibility = false;
        var clear = SceneBuilder.Capture(world.State, walker)!;

        Assert.Equal(("rain", "fog", "clear"), (rain.Weather, fog.Weather, clear.Weather));
        Assert.Equal("fog", SceneBuilder.Diff(rain, fog)!.Weather);
        Assert.Equal("rain", SceneBuilder.Build(world.State, rain).Weather);
    }

    [Fact]
    public async Task OnlyALivingThatMayBeAttackedIsMarkedSo()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        world.Write("npcs/monk.cs", """
            using JitRealm.Mud;
            public sealed class Monk : LivingBase, IPeaceful
            {
                public override string Name => "monk";
            }
            """);
        var dummy = await world.SpawnLivingAsync(Vault);
        var monk = await world.SpawnAsync("npcs/monk.cs", Vault);

        var entities = SceneBuilder.Capture(world.State, player)!.Entities.ToDictionary(e => e.Id);

        Assert.True(entities[dummy].Attackable);
        Assert.Null(entities[monk].Attackable);
        Assert.Null(entities[player].Attackable);
    }

    [Fact]
    public async Task NothingSentNamesAHiddenExitAndItsDoorIsWall()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        var before = SceneBuilder.Capture(world.State, player)!;
        var scene = SceneBuilder.Build(world.State, before);
        var dummy = await world.SpawnLivingAsync(Vault);
        var update = SceneBuilder.Diff(before, SceneBuilder.Capture(world.State, player)!)!;

        var sent = Json(new SceneMessage(scene)) + Json(update);

        Assert.DoesNotContain("crawlway", sent);
        Assert.DoesNotContain("other", sent);
        Assert.Equal("wall_stone", scene.Tiles[scene.Cells[2][4]].Name);
        Assert.Contains(dummy, sent);
    }

    [Fact]
    public async Task AnUpdateSaysWhoCameMovedChangedAndLeft()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        var stays = await world.SpawnLivingAsync(Vault);
        var goes = await world.SpawnLivingAsync(Vault);
        var before = SceneBuilder.Capture(world.State, player)!;
        Assert.Null(SceneBuilder.Diff(before, SceneBuilder.Capture(world.State, player)!));

        world.State.Containers.Move(goes, TestWorld.Hub);
        var comes = await world.SpawnLivingAsync(Vault);
        var at = world.State.Positions.Get(stays)!;
        world.State.Positions.Set(stays, at with { X = 3, Y = 3 });
        world.State.CreateContext(player).State.Set("posture", "sitting");
        world.State.CreateContext(player).State.Set("posture_room", Vault);
        var after = SceneBuilder.Capture(world.State, player)!;
        var update = SceneBuilder.Diff(before, after)!;

        Assert.True(after.SameRoomAs(before));
        Assert.Equal(comes, Assert.Single(update.Entered!).Id);
        Assert.Equal(goes, Assert.Single(update.Left!));
        Assert.Equal(new SceneMove(stays, 3, 3, 3), Assert.Single(update.Moved!));
        Assert.Equal("sitting", Assert.Single(update.Changed!).Posture);
    }

    [Fact]
    public async Task WhoLeavesByADoorThePlayerSeesHasAWayToItAndByAHiddenOneNone()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        world.Write("Rooms/other.cs", Source.Replace("class Vault ", "class Other "));
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/other.cs", world.State);
        var seen = await world.SpawnLivingAsync(Vault);
        var sneaks = await world.SpawnLivingAsync(Vault);
        var before = SceneBuilder.Capture(world.State, player)!;

        world.State.Containers.Move(seen, TestWorld.Hub);
        world.State.Containers.Move(sneaks, "Rooms/other.cs");
        var update = SceneBuilder.WithWaysOut(world.State, before,
            SceneBuilder.Diff(before, SceneBuilder.Capture(world.State, player)!)!);

        var leave = Assert.Single(update.Leaving!);
        Assert.Equal(seen, leave.Id);
        Assert.Equal(new[] { 2, 0 }, leave.Path[^1]);
    }

    [Fact]
    public async Task ARoomWithoutAPlanOrAQuietRoomHasNoScene()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        world.State.Containers.Move(player, TestWorld.Hub);
        Assert.Null(SceneBuilder.Capture(world.State, player));

        world.Write(Vault.Replace("vault", "waiting"), Source.Replace("class Vault : IndoorRoomBase, ",
            "class Waiting : IndoorRoomBase, IQuietRoom, "));
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/waiting.cs", world.State);
        world.State.Containers.Move(player, "Rooms/waiting.cs");

        Assert.Null(SceneBuilder.Capture(world.State, player));
        Assert.Contains("\"scene\":null", Json(new SceneMessage(null)));
    }

    private sealed class Viewer : ISceneViewer, ISession
    {
        public List<(string Actor, string Text)> Bubbles { get; } = new();
        public void Bubble(string actorId, string text) => Bubbles.Add((actorId, text));

        public string SessionId { get; } = "viewer";
        public string? PlayerId { get; set; }
        public string? PlayerName { get; set; } = "Eve";
        public bool IsWizard { get; set; }
        public bool SupportsAnsi { get; set; }
        public Mud.Formatting.IMudFormatter Formatter { get; } = new Mud.Formatting.PlainTextFormatter();
        public ITerminalUI? TerminalUI => null;
        public bool SupportsSplitScreen => false;
        public (int Width, int Height) TerminalSize { get; set; } = (80, 24);
        public bool IsConnected => true;
        public bool HasPendingInput => false;
        public bool HideInput { get; set; }
        public Task WriteLineAsync(string text) => Task.CompletedTask;
        public Task WriteAsync(string text) => Task.CompletedTask;
        public Task<string?> ReadLineAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<char?> ReadCharAsync(CancellationToken cancellationToken = default) => Task.FromResult<char?>(null);
        public Task CloseAsync() => Task.CompletedTask;
    }

    [Fact]
    public async Task SpeechGivesABubbleButNotFromSomeoneIgnoredAndNotAWhisper()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        var eve = await world.SpawnLivingAsync(Vault);
        var viewer = new Viewer { PlayerId = eve };
        world.State.Sessions.Add(viewer);

        await world.RunAsync(new SayCommand(), player, "say hello there");
        Assert.Equal((player, "hello there"), Assert.Single(viewer.Bubbles));

        await world.RunAsync(new WhisperCommand(), player, "whisper Eve psst");
        await world.RunAsync(new ChatCommand(), player, "chat everyone");
        Assert.Single(viewer.Bubbles);

        // Only players can be ignored
        var bob = await world.SpawnAsync("std/player.cs", Vault);
        world.State.Objects!.Get<IPlayer>(bob)!.SetPlayerName("Bob", world.State.CreateContext(bob));
        world.AddSession(bob, "Bob");
        await world.RunAsync(new SayCommand(), bob, "say one");
        Assert.Equal((bob, "one"), viewer.Bubbles[^1]);

        IgnoreList.Add(world.State.CreateContext(eve).State, "bob");
        await world.RunAsync(new SayCommand(), bob, "say two");
        Assert.Equal(2, viewer.Bubbles.Count);
    }

    [Fact]
    public async Task TheLargestPlanFitsInOneMessage()
    {
        var (world, player) = await VaultAsync();
        using var _ = world;
        // A wall with torches and chairs on every other cell, and more beings than are shown
        var rows = Enumerable.Range(0, 32).Select(y => string.Concat(Enumerable.Range(0, 32).Select(x =>
            y == 0 && x == 1 ? 'N' : y % 2 == 1 ? '.' : x % 2 == 0 ? 'T' : 'c'))).ToArray();
        var flat = Enumerable.Repeat(("rug", 0, 0, false), 400).ToList();
        var result = FloorPlanReader.Read(rows,
            new Dictionary<char, string> { ['.'] = "floor_stone", ['T'] = "torch_wall", ['c'] = "chair" },
            new Dictionary<char, string> { ['N'] = "north" }, new Dictionary<char, string>(), ["north"],
            new HashSet<string>(), world.State.FloorPlans.Tiles, flat);
        var name = new string('x', SceneBuilder.MaxNameLength);
        var entities = Enumerable.Range(0, SceneBuilder.MaxEntities)
            .Select(i => new SceneEntity($"npcs/villager_somebody.cs#{i:000000}", "living", name, name, 31, 31, "sitting", null,
                i < SceneBuilder.MaxLookText / LookCatalog.MaxLine ? new string('l', LookCatalog.MaxLine) : null))
            .ToList();
        var snapshot = new SceneSnapshot(Vault, name, result.Plan!, [new SceneDoor(1, 0, "north")], true,
            new string('s', 300), 0.25, player, entities);

        var sent = WebProtocol.Encode(new SceneMessage(SceneBuilder.Build(world.State, snapshot)));

        Assert.InRange(sent.Length, 1, 64 * 1024);
    }

    [Theory]
    [InlineData(0, 0, 0.25)]
    [InlineData(6, 0, 0.6)]
    [InlineData(12, 0, 1.0)]
    [InlineData(20, 0, 0.6)]
    [InlineData(23, 0, 0.25)]
    public void DaylightFollowsTheClock(int hour, int minute, double expected) =>
        Assert.Equal(expected, SceneBuilder.Ambient(hour, minute), 1);

    [Theory]
    [InlineData("Rooms/village_square.cs", 6)]
    [InlineData("Rooms/library.cs", 1)]
    [InlineData("Rooms/tavern.cs", 1)]
    [InlineData("Rooms/shop.cs", 1)]
    [InlineData("Rooms/farmhouse.cs", 1)]
    [InlineData("Rooms/post_office.cs", 1)]
    [InlineData("Rooms/blacksmith.cs", 1)]
    [InlineData("Rooms/start.cs", 3)]
    [InlineData("Rooms/meadow.cs", 4)]
    [InlineData("Rooms/sandy_path.cs", 2)]
    [InlineData("Rooms/sandy_beach.cs", 1)]
    [InlineData("Rooms/whisperwood_edge.cs", 2)]
    [InlineData("Rooms/whisperwood.cs", 2)]
    [InlineData("Rooms/old_barrow.cs", 1)]
    [InlineData("Rooms/gnaw_den.cs", 1)]
    [InlineData("Rooms/hollow_gate.cs", 3)]
    [InlineData("Rooms/hollow_shrine.cs", 2)]
    [InlineData("Rooms/keeper_hut.cs", 1)]
    [InlineData("Rooms/sunken_reliquary.cs", 1)]
    [InlineData("Rooms/limbo.cs", 0)]
    [InlineData("Rooms/shop_storage.cs", 0)]
    [InlineData("Rooms/tavern_storage.cs", 0)]
    [InlineData("Rooms/blacksmith_storage.cs", 0)]
    [InlineData("Rooms/generic/home.cs", 1)]
    public async Task TheRoomsOfTheWorldHaveSoundPlans(string path, int doors)
    {
        using var world = await TestWorld.CreateAsync();
        world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        world.Write(path, File.ReadAllText(Path.Combine(Repository.Root, "World", path)));

        var room = await world.State.Objects!.LoadAsync<IRoom>(path, world.State);
        var result = world.State.FloorPlans.Check(room)!;

        Assert.Empty(result.Errors);
        Assert.Equal(doors, result.Plan!.Doors.Count);
        // Every spot names something that is in the world
        Assert.All(result.Plan.Spots, spot =>
            Assert.True(File.Exists(Path.Combine(Repository.Root, "World", spot.Blueprint)), spot.Blueprint));
    }
}
