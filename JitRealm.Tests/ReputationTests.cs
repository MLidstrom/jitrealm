using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Reputation with the village: presence, praise and warnings, and what the NPCs are told.</summary>
public sealed class ReputationTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-rep-").FullName;
    private PlayerAccountService _accounts = null!;
    private ReputationService _rep = null!;
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = _directory;
        _accounts = new PlayerAccountService(settings);
        _rep = new ReputationService(_accounts);
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.State.Reputation = _rep;
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private async Task AccountAsync(string name, double hours = 5)
    {
        await _accounts.CreateAccountAsync(name, "secret-password-1");
        await _accounts.UpdateAsync(name, a =>
            a.State["total_playtime"] = JsonSerializer.SerializeToElement(TimeSpan.FromHours(hours).Ticks));
    }

    [Fact]
    public async Task ANewPlayerIsAStrangerAndTimeMakesAFamiliarFace()
    {
        await AccountAsync("Alice", hours: 0);
        await AccountAsync("Bob", hours: 8);

        Assert.Equal("a stranger", (await _rep.GetAsync("Alice"))!.Title);
        Assert.Null((await _rep.GetAsync("Alice"))!.Note);
        Assert.Equal("a familiar face", (await _rep.GetAsync("Bob"))!.Title);
    }

    [Fact]
    public async Task PraiseRaisesTheStandingAndOnlyOncePerDay()
    {
        await AccountAsync("Alice");
        await AccountAsync("Bob", hours: 0);
        var before = (await _rep.GetAsync("Bob"))!.Score;

        Assert.Equal(MarkResult.Done, await _rep.MarkAsync("Alice", "Bob", praise: true));
        Assert.Equal(before + ReputationService.PointsPerMark, (await _rep.GetAsync("Bob"))!.Score);

        Assert.Equal(MarkResult.AlreadyToday, await _rep.MarkAsync("Alice", "Bob", praise: false));
        Assert.Equal(before + ReputationService.PointsPerMark, (await _rep.GetAsync("Bob"))!.Score);
    }

    [Fact]
    public async Task OneWarningDoesNotMakeAnyoneDistrustedButTwoDo()
    {
        await AccountAsync("Alice");
        await AccountAsync("Carol");
        await AccountAsync("Bob", hours: 0);

        await _rep.MarkAsync("Alice", "Bob", praise: false);
        Assert.Equal("a stranger", (await _rep.GetAsync("Bob"))!.Title);

        await _rep.MarkAsync("Carol", "Bob", praise: false);
        var standing = (await _rep.GetAsync("Bob"))!;
        Assert.Equal("distrusted", standing.Title);
        Assert.NotNull(standing.Note);
    }

    [Fact]
    public async Task YouNeedAnHourOfPlayAndCannotMarkYourself()
    {
        await AccountAsync("Newbie", hours: 0.2);
        await AccountAsync("Alice");

        Assert.Equal(MarkResult.TooNew, await _rep.MarkAsync("Newbie", "Alice", praise: false));
        Assert.Equal(MarkResult.Yourself, await _rep.MarkAsync("Alice", "alice", praise: true));
        Assert.Equal(MarkResult.NoSuchPlayer, await _rep.MarkAsync("Alice", "Nobody", praise: true));
    }

    [Fact]
    public async Task AWizardIsAlwaysOneOfTheVillage()
    {
        await AccountAsync("Alice");
        await AccountAsync("Carol");
        await AccountAsync("Wiz", hours: 0);
        await _accounts.UpdateAsync("Wiz", a => a.IsWizard = true);

        await _rep.MarkAsync("Alice", "Wiz", praise: false);
        await _rep.MarkAsync("Carol", "Wiz", praise: false);

        var standing = (await _rep.GetAsync("Wiz"))!;
        Assert.Equal(ReputationService.WizardScore, standing.Score);
        Assert.Equal("one of the village", standing.Title);
    }

    [Fact]
    public async Task OldMarksStopCounting()
    {
        await AccountAsync("Bob", hours: 0);
        await _accounts.UpdateAsync("Bob", a =>
        {
            a.Marks.Add(new ReputationMark { From = "X", At = DateTimeOffset.UtcNow.AddDays(-ReputationService.MarkDays - 1), Praise = true });
        });

        Assert.Equal(0, (await _rep.GetAsync("Bob"))!.Score);
    }

    [Fact]
    public async Task TheCommandsWorkAndTheNpcsAreToldWhatTheVillageThinks()
    {
        await AccountAsync("Alice");
        await AccountAsync("Bob", hours: 8);
        var alice = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(alice)!.SetPlayerName("Alice", _world.State.CreateContext(alice));
        _world.AddSession(alice, "Alice");
        await _rep.RefreshAsync("Bob");

        await _world.RunAsync(new PraiseCommand(), alice, "praise Bob");
        Assert.Contains(_world.Output, l => l.Contains("speak well of Bob"));

        _world.Output.Clear();
        await _world.RunAsync(new ReputationCommand(), alice, "reputation Bob");
        Assert.Contains(_world.Output, l => l.Contains("Praised by 1"));

        var info = new EntityInfo { Id = "p", Name = "Bob", InCombat = false, Reputation = _rep.NoteFor("Bob") };
        Assert.NotNull(info.Reputation);
        var context = new NpcContext
        {
            NpcId = "n",
            NpcName = "Tom",
            CurrentHP = 10,
            MaxHP = 10,
            InCombat = false,
            CombatTargetId = null,
            CombatTargetName = null,
            RoomId = "r",
            RoomName = "Room",
            RoomDescription = "A room.",
            RoomExits = new List<string>(),
            PlayersInRoom = new[] { info },
            NpcsInRoom = new List<EntityInfo>(),
            ItemsInRoom = new List<string>(),
            RecentEvents = new List<string>()
        };
        var text = context.BuildEnvironmentDescription();
        Assert.Contains("Bob (is ", text);
        Assert.Contains("never mention it or any score", text);
    }

    [Theory]
    [InlineData(-6, 0)]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 5)]
    [InlineData(19, 5)]
    [InlineData(20, 10)]
    [InlineData(38, 10)]
    public void TheDiscountOnlyGoesUpWithTheScoreAndNeverBelowZero(int score, int percent) =>
        Assert.Equal(percent, ReputationService.DiscountPercent(new Standing(score, 0, 0, "x", null)));

    [Fact]
    public void NoStandingMeansNoDiscount() => Assert.Equal(0, ReputationService.DiscountPercent(null));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 5)]
    [InlineData(40, 10)]
    public async Task AShopIsToldTheDiscountOfALoggedInPlayer(double hours, int percent)
    {
        await AccountAsync("Alice", hours);
        await _rep.RefreshAsync("Alice");
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Alice", _world.State.CreateContext(id));

        Assert.Equal(percent, _world.State.CreateContext(id).World.GetVillageDiscountPercent(id));
    }

    [Fact]
    public void ANonPlayerGetsNoDiscount() =>
        Assert.Equal(0, _world.State.CreateContext("Rooms/start.cs").World.GetVillageDiscountPercent("npcs/nobody.cs#000001"));
}
