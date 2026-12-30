using JitRealm.Mud;
using JitRealm.Mud.Commands.Utility;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

/// <summary>PATHING_D only knows rooms that are loaded, so the driver loads every room it can reach at start.</summary>
public sealed class RoomMapTests : IDisposable
{
    private readonly TestWorld _world;

    public RoomMapTests()
    {
        _world = TestWorld.CreateAsync().GetAwaiter().GetResult();
    }

    public void Dispose() => _world.Dispose();

    private void Room(string id, string exits, string hidden = "")
    {
        var cls = char.ToUpperInvariant(id[0]) + id[1..];
        _world.Write($"Rooms/{id}.cs", $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{cls}} : IndoorRoomBase
            {
                protected override string GetDefaultName() => "{{cls}}";
                protected override string GetDefaultDescription() => "{{cls}}.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
            {{exits}}
                };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { {{hidden}} };
            }
            """);
    }

    private bool Loaded(string id) => _world.State.Objects!.Get<IRoom>($"Rooms/{id}.cs") is not null;

    [Fact]
    public async Task EveryRoomThatCanBeReachedIsLoadedAndNoOtherIsTouched()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs" """);
        Room("mapb", """["east"] = "Rooms/mapc.cs", ["west"] = "Rooms/mapa.cs" """);
        Room("mapc", """["secret"] = "Rooms/mapd.cs" """, "\"secret\"");
        Room("mapd", "");
        Room("mape", "");

        var count = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(4, count);
        Assert.True(Loaded("mapa") && Loaded("mapb") && Loaded("mapc") && Loaded("mapd"));
        Assert.False(Loaded("mape"));
    }

    [Fact]
    public async Task ARoomThatDoesNotCompileOrIsMissingIsLeftOutAndTheRestIsStillMapped()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs", ["north"] = "Rooms/broken.cs", ["south"] = "Rooms/nofile.cs" """);
        Room("mapb", "");
        _world.Write("Rooms/broken.cs", "this is not C#");

        var count = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(2, count);
        Assert.True(Loaded("mapa") && Loaded("mapb"));
        Assert.False(Loaded("broken"));
    }

    [Fact]
    public async Task LoadingTwiceChangesNothing()
    {
        Room("mapa", """["east"] = "Rooms/mapb.cs" """);
        Room("mapb", """["west"] = "Rooms/mapa.cs" """);

        var first = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");
        var second = await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        Assert.Equal(2, first);
        Assert.Equal(2, second);
    }

    // ---- the grid ----

    private Task<IReadOnlyDictionary<string, RoomPlace>> PlacesAsync(string start)
    {
        return Task.FromResult(RoomMap.Build(id => _world.State.Objects!.Get<IRoom>(id), start).Places);
    }

    /// <summary>A at (0,0), B east of it, C north of A, D east of C (so D lies at (1,1)).</summary>
    private async Task SquareAsync()
    {
        Room("mapa", """
            ["east"] = "Rooms/mapb.cs",
            ["north"] = "Rooms/mapc.cs",
            """);
        Room("mapb", """["west"] = "Rooms/mapa.cs", """);
        Room("mapc", """
            ["south"] = "Rooms/mapa.cs",
            ["east"] = "Rooms/mapd.cs",
            """);
        Room("mapd", """["west"] = "Rooms/mapc.cs", """);
        _world.State.StartRoomId = "Rooms/mapa.cs";
        await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");
    }

    private async Task<string> WizardInAsync(string room)
    {
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("templates/room.template");
        var id = await _world.SpawnAsync("std/player.cs", room);
        _world.AddSession(id, "Wiz", wizard: true);
        return id;
    }

    [Fact]
    public async Task TheRoomsAreLaidOutOnAGridFromTheirExits()
    {
        await SquareAsync();

        var places = await PlacesAsync("Rooms/mapa.cs");

        Assert.Equal(new RoomPlace(0, 0, 0), places["Rooms/mapa.cs"]);
        Assert.Equal(new RoomPlace(1, 0, 0), places["Rooms/mapb.cs"]);
        Assert.Equal(new RoomPlace(0, 1, 0), places["Rooms/mapc.cs"]);
        Assert.Equal(new RoomPlace(1, 1, 0), places["Rooms/mapd.cs"]);
        Assert.Empty(RoomMap.Build(id => _world.State.Objects!.Get<IRoom>(id), "Rooms/mapa.cs").Conflicts);
    }

    /// <summary>The rooms of the real world, from the start room: each has a place of its own and every exit leads where it says.</summary>
    [Fact]
    public async Task TheRealWorldFitsOnTheMap()
    {
        var world = Path.Combine(Repository.Root, "World");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(world, "Rooms"), "*.cs", SearchOption.AllDirectories))
            _world.CopyFromRepo(Path.GetRelativePath(world, file).Replace('\\', '/'));
        await _world.State.LoadReachableRoomsAsync("Rooms/start.cs");

        var map = RoomMap.Build(id => _world.State.Objects!.Get<IRoom>(id), "Rooms/start.cs");

        Assert.Empty(map.Conflicts);
        Assert.Equal(new RoomPlace(1, 0, 0), map.Places["Rooms/library.cs"]);
        Assert.Equal(new RoomPlace(1, 1, 0), map.Places["Rooms/hollow_gate.cs"]);
    }

    [Theory]
    [InlineData("north", 0, 1, 0)]
    [InlineData("southwest", -1, -1, 0)]
    [InlineData("up", 0, 0, 1)]
    [InlineData("down", 0, 0, -1)]
    public void DirectionsStepOnTheGrid(string direction, int x, int y, int z) =>
        Assert.Equal(new RoomPlace(x, y, z), RoomMap.Step(direction));

    [Theory]
    [InlineData("in")]
    [InlineData("out")]
    [InlineData("crack")]
    public void ExitsThatAreNotCompassDirectionsArePortalsWithoutAPlace(string direction) =>
        Assert.Null(RoomMap.Step(direction));

    [Fact]
    public async Task TwoRoomsOnTheSamePlaceAndAnExitThatLeadsElsewhereAreConflicts()
    {
        Room("mapa", """
            ["east"] = "Rooms/mapb.cs",
            ["north"] = "Rooms/mapc.cs",
            """);
        Room("mapb", """["north"] = "Rooms/mapd.cs", """);
        Room("mapc", """["east"] = "Rooms/mape.cs", """);
        Room("mapd", "");
        Room("mape", "");
        await _world.State.LoadReachableRoomsAsync("Rooms/mapa.cs");

        var map = RoomMap.Build(id => _world.State.Objects!.Get<IRoom>(id), "Rooms/mapa.cs");

        // D (north of B) and E (east of C) are both at (1, 1)
        Assert.Contains(map.Conflicts, c => c.Contains("share (1, 1, 0)"));
    }

    [Fact]
    public async Task DiggingOntoAPlaceThatIsTakenAsksFirstAndCreatesNothing()
    {
        await SquareAsync();
        var wizard = await WizardInAsync("Rooms/mapb.cs");
        _world.Output.Clear();

        await _world.RunAsync(new DigCommand(), wizard, "dig north extra");

        Assert.Contains(_world.Output, l => l.Contains("already taken by Rooms/mapd.cs"));
        Assert.Contains(_world.Output, l => l.Contains("Dig anyway? Type 'yes'"));
        Assert.False(File.Exists(Path.Combine(_world.Root, "Rooms", "extra.cs")));
    }

    [Fact]
    public async Task YesGoesOnWithTheDigAndNoDropsIt()
    {
        await SquareAsync();
        var wizard = await WizardInAsync("Rooms/mapb.cs");

        await _world.RunAsync(new DigCommand(), wizard, "dig north extra");
        _world.Output.Clear();
        await _world.RunAsync(new NoCommand(), wizard, "no");
        await _world.RunAsync(new YesCommand(), wizard, "yes");
        Assert.Contains(_world.Output, l => l.Contains("Cancelled."));
        Assert.Contains(_world.Output, l => l.Contains("There is nothing to confirm."));
        Assert.False(File.Exists(Path.Combine(_world.Root, "Rooms", "extra.cs")));

        await _world.RunAsync(new DigCommand(), wizard, "dig north extra");
        await _world.RunAsync(new YesCommand(), wizard, "yes");
        Assert.True(File.Exists(Path.Combine(_world.Root, "Rooms", "extra.cs")));
    }

    [Fact]
    public async Task ADigThatFitsDoesNotAsk()
    {
        await SquareAsync();
        var wizard = await WizardInAsync("Rooms/mapb.cs");
        _world.Output.Clear();

        await _world.RunAsync(new DigCommand(), wizard, "dig south extra");

        Assert.DoesNotContain(_world.Output, l => l.Contains("anyway"));
        Assert.True(File.Exists(Path.Combine(_world.Root, "Rooms", "extra.cs")));
    }

    [Fact]
    public async Task ALinkThatLeadsToTheWrongPlaceAsksAndALinkThatFitsDoesNot()
    {
        await SquareAsync();
        var wizard = await WizardInAsync("Rooms/mapb.cs");
        _world.Output.Clear();

        await _world.RunAsync(new LinkCommand(), wizard, "link north Rooms/mapc.cs");
        Assert.Contains(_world.Output, l => l.Contains("Rooms/mapc.cs lies at (0, 1, 0)"));
        Assert.Contains(_world.Output, l => l.Contains("Link anyway? Type 'yes'"));
        Assert.DoesNotContain("mapc", File.ReadAllText(Path.Combine(_world.Root, "Rooms", "mapb.cs")));

        _world.Output.Clear();
        await _world.RunAsync(new NoCommand(), wizard, "no");
        await _world.RunAsync(new LinkCommand(), wizard, "link north Rooms/mapd.cs");
        Assert.DoesNotContain(_world.Output, l => l.Contains("anyway"));
        Assert.Contains("mapd", File.ReadAllText(Path.Combine(_world.Root, "Rooms", "mapb.cs")));
    }

    [Fact]
    public async Task OnlyTheOneWhoWasAskedCanAnswerAndTheAnswerLapsesWhenTheyLeave()
    {
        await SquareAsync();
        var wizard = await WizardInAsync("Rooms/mapb.cs");
        var other = await _world.SpawnAsync("std/player.cs", "Rooms/mapb.cs");
        _world.AddSession(other, "Other", wizard: true);

        await _world.RunAsync(new DigCommand(), wizard, "dig north extra");
        _world.Output.Clear();
        await _world.RunAsync(new YesCommand(), other, "yes");
        Assert.Contains(_world.Output, l => l.Contains("There is nothing to confirm."));

        _world.State.Containers.Move(wizard, "Rooms/mapa.cs");
        _world.Output.Clear();
        await _world.RunAsync(new YesCommand(), wizard, "yes");
        Assert.Contains(_world.Output, l => l.Contains("lapsed"));
        Assert.False(File.Exists(Path.Combine(_world.Root, "Rooms", "extra.cs")));
    }

    [Fact]
    public void AQuestionLapsesAfterTwoMinutes()
    {
        var questions = new JitRealm.Mud.Commands.PendingConfirmations();
        var now = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        questions.Ask("p", "Rooms/a.cs", _ => Task.CompletedTask, now);

        Assert.Null(questions.Take("p", now.AddSeconds(121)));

        questions.Ask("p", "Rooms/a.cs", _ => Task.CompletedTask, now);
        Assert.NotNull(questions.Take("p", now.AddSeconds(119)));
    }
}
