using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>afk: a player who has stepped away is marked in who, in the room, and when someone speaks to them.</summary>
public sealed class AfkTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private IStateStore StateOf(string id) => State.CreateContext(id).State;

    [Fact]
    public async Task AfkMarksThePlayerAwayAndAfkAgainEndsIt()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new AfkCommand(), alice, "afk eating");
        Assert.True(AwayStatus.IsAway(StateOf(alice)));
        Assert.Equal("eating", AwayStatus.TextOf(StateOf(alice)));

        _world.Output.Clear();
        await _world.RunAsync(new AfkCommand(), alice, "afk");
        Assert.False(AwayStatus.IsAway(StateOf(alice)));
        Assert.Contains(_world.Output, line => line.Contains("no longer away"));
    }

    [Fact]
    public async Task AfkWithNewTextWhileAwayChangesTheText()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");

        await _world.RunAsync(new AfkCommand(), alice, "afk phone");

        Assert.True(AwayStatus.IsAway(StateOf(alice)));
        Assert.Equal("phone", AwayStatus.TextOf(StateOf(alice)));
    }

    [Fact]
    public async Task TheTextIsKeptShort()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new AfkCommand(), alice, "afk " + new string('x', 200));

        Assert.Equal(AwayStatus.MaxLength, AwayStatus.TextOf(StateOf(alice))!.Length);
    }

    [Fact]
    public async Task OtherPlayersSeeAwayInTheRoomListing()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");
        _world.Output.Clear();

        await _world.RunAsync(new LookCommand(), bob, "look");

        Assert.Contains(_world.Output, line => line.Contains("Alice (away)"));
    }

    [Fact]
    public async Task WhoShowsHowLongAndWhy()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        AwayStatus.Set(StateOf(alice), "eating", State.Clock.Now - TimeSpan.FromMinutes(12));
        _world.Output.Clear();

        await _world.RunAsync(new WhoCommand(), bob, "who");

        Assert.Contains(_world.Output, line => line.Contains("Alice") && line.Contains("[away 12 min: eating]"));
        Assert.DoesNotContain(_world.Output, line => line.Contains("Bob") && line.Contains("away"));
    }

    [Fact]
    public void TheTimeAwayReadsInMinutesAndHours()
    {
        var now = State.Clock.Now;
        var store = new DictionaryStateStore();

        AwayStatus.Set(store, null, now);
        Assert.Equal("away", AwayStatus.Describe(store, now));

        AwayStatus.Set(store, null, now - TimeSpan.FromMinutes(65));
        Assert.Equal("away 1 h 5 min", AwayStatus.Describe(store, now));

        AwayStatus.Set(store, "lunch", now - TimeSpan.FromMinutes(120));
        Assert.Equal("away 2 h: lunch", AwayStatus.Describe(store, now));
    }

    [Fact]
    public async Task AWhisperToSomeoneAwayIsDeliveredAndTheSenderIsTold()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");
        _world.Output.Clear();

        await _world.RunAsync(new WhisperCommand(), bob, "whisper Alice hello");

        Assert.Contains(_world.Output, line => line.Contains("You whisper to Alice: hello"));
        Assert.Contains(_world.Output, line => line.Contains("Alice is away: eating."));
    }

    [Fact]
    public async Task ATellToSomeoneAwayTellsTheSenderToo()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new AfkCommand(), alice, "afk");
        _world.Output.Clear();

        await _world.RunAsync(new TellCommand(), bob, "tell Alice hello");

        Assert.Contains(_world.Output, line => line.Contains("Alice is away."));
    }

    [Fact]
    public async Task NoNoticeForSomeoneNotAway()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        _world.Output.Clear();

        await _world.RunAsync(new WhisperCommand(), bob, "whisper Alice hello");

        Assert.DoesNotContain(_world.Output, line => line.Contains("is away"));
        Assert.NotNull(alice);
    }

    [Fact]
    public async Task SomeoneWhoIsIgnoredIsNotToldThatTheOtherIsAway()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        IgnoreList.Add(StateOf(alice), "Bob");
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");
        _world.Output.Clear();

        await _world.RunAsync(new WhisperCommand(), bob, "whisper Alice hello");

        Assert.DoesNotContain(_world.Output, line => line.Contains("is away"));
    }

    [Fact]
    public async Task ClearingEndsTheAbsenceOnceAndOnlyOnce()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new AfkCommand(), alice, "afk");

        Assert.True(AwayStatus.Clear(StateOf(alice)));
        Assert.False(AwayStatus.Clear(StateOf(alice)));
        Assert.Null(AwayStatus.TextOf(StateOf(alice)));
    }

    [Fact]
    public async Task AnNpcSeesThatAPlayerIsAway()
    {
        var alice = await PlayerAsync("Alice");
        var npc = await _world.SpawnLivingAsync(TestWorld.Hub);
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");

        var seen = await State.CreateContext(npc).BuildNpcContextAsync(State.Objects!.Get<ILiving>(npc)!);

        Assert.Contains("Alice (away from the keyboard)", seen.BuildEnvironmentDescription());
    }
}
