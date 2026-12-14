using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The hall of fame board and the postmaster's word about waiting letters.</summary>
public sealed class HallOfFameTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-fame-").FullName;
    private PlayerAccountService _accounts = null!;
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = _directory;
        _accounts = new PlayerAccountService(settings);
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write("Rooms/inn.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Inn : IndoorRoomBase, IHallOfFame
            {
                protected override string GetDefaultName() => "The Inn";
                protected override string GetDefaultDescription() => "An inn.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        _world.Write("Rooms/post.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Post : IndoorRoomBase, IPostOffice
            {
                protected override string GetDefaultName() => "The Post";
                protected override string GetDefaultDescription() => "A post office.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        State.Fame = new HallOfFame(_accounts);
        State.Mail = new MailService(_accounts);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private async Task AccountAsync(string name, double hours, int level, bool wizard = false)
    {
        await _accounts.CreateAccountAsync(name, "secret-password-1");
        await _accounts.UpdateAsync(name, a =>
        {
            a.IsWizard = wizard;
            a.State["total_playtime"] = JsonSerializer.SerializeToElement(TimeSpan.FromHours(hours).Ticks);
            a.State["level"] = JsonSerializer.SerializeToElement(level);
        });
    }

    private async Task<string> PlayerAsync(string name, string room)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        await State.Objects.LoadAsync<IRoom>(room, State);
        return id;
    }

    [Fact]
    public async Task TheBoardRanksByTimeAndLevelAndLeavesWizardsOut()
    {
        await AccountAsync("Alice", 5, 2);
        await AccountAsync("Bob", 12, 1);
        await AccountAsync("Wiz", 99, 30, wizard: true);

        var text = string.Join('\n', await State.Fame!.BuildAsync());

        Assert.DoesNotContain("Wiz", text);
        Assert.True(text.IndexOf("1. Bob - 12 h", StringComparison.Ordinal) >= 0);
        Assert.True(text.IndexOf("2. Alice - 5 h", StringComparison.Ordinal) >= 0);
        Assert.Contains("1. Alice - level 2", text);
    }

    [Fact]
    public async Task AnEmptyVillageHasABareBoard()
    {
        var lines = await State.Fame!.BuildAsync();
        Assert.Contains(lines, l => l.Contains("bare"));
    }

    [Fact]
    public async Task FameIsALocalCommandOfTheInnOnly()
    {
        await AccountAsync("Alice", 1, 1);
        var alice = await PlayerAsync("Alice", "Rooms/inn.cs");
        var bob = await PlayerAsync("Bob", TestWorld.Hub);
        var dispatcher = new LocalCommandDispatcher(State);

        Assert.Contains(dispatcher.GetAvailableCommands(alice), c => c.Command.Name == "fame");
        Assert.DoesNotContain(dispatcher.GetAvailableCommands(bob), c => c.Command.Name == "fame");

        State.Messages.Drain();
        Assert.True(await dispatcher.TryExecuteAsync(alice, "fame", Array.Empty<string>(), id => State.CreateContext(id)));
        Assert.Contains(State.Messages.Drain(), m => m.ToId == alice && m.Content.Contains("Hall of Fame"));
        Assert.False(await dispatcher.TryExecuteAsync(bob, "fame", Array.Empty<string>(), id => State.CreateContext(id)));
    }

    [Fact]
    public async Task ThePostmasterMentionsWaitingLettersOnArrival()
    {
        await _accounts.CreateAccountAsync("Alice", "secret-password-1");
        await _accounts.CreateAccountAsync("Bob", "secret-password-2");
        await State.Mail!.SendAsync("Bob", "Alice", "Hello");
        var alice = await PlayerAsync("Alice", TestWorld.Hub);
        var from = (await State.Objects!.LoadAsync<IRoom>(TestWorld.Hub, State));

        _world.Output.Clear();
        await Movement.TravelAsync(_world.CommandContextFor(alice), from, "Rooms/post.cs", null, null);

        Assert.Contains(_world.Output, l => l.Contains("One letter for you"));
    }

    [Fact]
    public async Task ThePostmasterSaysNothingWithoutLetters()
    {
        await _accounts.CreateAccountAsync("Alice", "secret-password-1");
        var alice = await PlayerAsync("Alice", TestWorld.Hub);
        var from = (await State.Objects!.LoadAsync<IRoom>(TestWorld.Hub, State));

        _world.Output.Clear();
        await Movement.TravelAsync(_world.CommandContextFor(alice), from, "Rooms/post.cs", null, null);

        Assert.DoesNotContain(_world.Output, l => l.Contains("for you"));
    }
}
