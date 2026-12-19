using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Automatic afk: a player who types nothing for a while is marked away, as if they had typed afk.</summary>
public sealed class IdleMonitorTests : IAsyncLifetime
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);

    private TestWorld _world = null!;
    private WorldState State => _world.State;
    private DateTimeOffset T0 => State.Clock.Now;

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
        State.Activity.Touch(id, T0);
        return id;
    }

    private IStateStore StateOf(string id) => State.CreateContext(id).State;

    private IReadOnlyList<string> Check(DateTimeOffset now, params string[] ids) =>
        IdleMonitor.Check(State, ids, now, Limit);

    [Fact]
    public async Task APlayerIsMarkedAwayOnceTheLimitHasPassedAndNotBefore()
    {
        var alice = await PlayerAsync("Alice");

        Assert.Empty(Check(T0 + Limit - TimeSpan.FromSeconds(1), alice));
        Assert.False(AwayStatus.IsAway(StateOf(alice)));

        Assert.Equal(new[] { alice }, Check(T0 + Limit, alice));
        Assert.True(AwayStatus.IsAway(StateOf(alice)));
        Assert.True(AwayStatus.IsAutomatic(StateOf(alice)));
    }

    [Fact]
    public async Task TheTimeAwayCountsFromTheLastInputAndSaysIdle()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        State.Activity.Touch(alice, T0 - TimeSpan.FromMinutes(15));
        Check(T0, alice);
        _world.Output.Clear();

        await _world.RunAsync(new WhoCommand(), bob, "who");

        Assert.Contains(_world.Output, line => line.Contains("Alice") && line.Contains("[away 15 min (idle)]"));
    }

    [Fact]
    public async Task OthersSeeAwayInTheRoomListing()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        Check(T0 + Limit, alice);
        _world.Output.Clear();

        await _world.RunAsync(new LookCommand(), bob, "look");

        Assert.Contains(_world.Output, line => line.Contains("Alice (away)"));
    }

    [Fact]
    public async Task TypingResetsTheClock()
    {
        var alice = await PlayerAsync("Alice");
        State.Activity.Touch(alice, T0 + TimeSpan.FromMinutes(9));

        Assert.Empty(Check(T0 + TimeSpan.FromMinutes(12), alice));
        Assert.Equal(new[] { alice }, Check(T0 + TimeSpan.FromMinutes(19), alice));
    }

    [Fact]
    public async Task SomeoneAlreadyAwayIsLeftAsTheyWere()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new AfkCommand(), alice, "afk eating");

        Assert.Empty(Check(T0 + TimeSpan.FromHours(1), alice));

        Assert.False(AwayStatus.IsAutomatic(StateOf(alice)));
        Assert.Equal("eating", AwayStatus.TextOf(StateOf(alice)));
    }

    [Fact]
    public async Task SomeoneInAFightIsNotMarked()
    {
        var alice = await PlayerAsync("Alice");
        var dummy = await _world.SpawnLivingAsync();
        State.Combat.Engage(dummy, alice, T0);

        Assert.Empty(Check(T0 + TimeSpan.FromHours(1), alice));
        Assert.False(AwayStatus.IsAway(StateOf(alice)));
    }

    [Fact]
    public async Task ALimitOfZeroTurnsItOff()
    {
        var alice = await PlayerAsync("Alice");

        Assert.Empty(IdleMonitor.Check(State, new[] { alice }, T0 + TimeSpan.FromDays(1), TimeSpan.Zero));
        Assert.False(AwayStatus.IsAway(StateOf(alice)));
    }

    [Fact]
    public async Task SomeoneWithoutAnyRecordedInputIsNeverMarked()
    {
        var alice = await PlayerAsync("Alice");
        State.Activity.Forget(alice);

        Assert.Empty(Check(T0 + TimeSpan.FromDays(1), alice));
    }

    [Fact]
    public async Task ASleepingPlayerIsMarkedToo()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new SleepCommand(), alice, "sleep");

        Assert.Equal(new[] { alice }, Check(T0 + Limit, alice));
    }

    [Fact]
    public async Task AnAutomaticAbsenceIsNotCheckedAgainAndEndsLikeAnyOther()
    {
        var alice = await PlayerAsync("Alice");
        Check(T0 + Limit, alice);

        Assert.Empty(Check(T0 + TimeSpan.FromHours(2), alice));

        Assert.True(AwayStatus.Clear(StateOf(alice)));
        Assert.False(AwayStatus.IsAway(StateOf(alice)));
        Assert.False(AwayStatus.IsAutomatic(StateOf(alice)));
    }

    [Fact]
    public async Task AfkWithATextAfterAnAutomaticAbsenceBecomesTheirOwn()
    {
        var alice = await PlayerAsync("Alice");
        Check(T0 + Limit, alice);

        await _world.RunAsync(new AfkCommand(), alice, "afk phone");

        Assert.True(AwayStatus.IsAway(StateOf(alice)));
        Assert.False(AwayStatus.IsAutomatic(StateOf(alice)));
        Assert.Equal("phone", AwayStatus.TextOf(StateOf(alice)));
    }

    [Fact]
    public async Task ATellToSomeoneIdleGetsTheUsualAwayNotice()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        Check(T0 + Limit, alice);
        _world.Output.Clear();

        await _world.RunAsync(new WhisperCommand(), bob, "whisper Alice hello");

        Assert.Contains(_world.Output, line => line.Contains("Alice is away."));
    }

    [Fact]
    public void ActivityIsForgottenAtLogout()
    {
        var activity = new PlayerActivity();
        var now = DateTimeOffset.UtcNow;
        activity.Touch("p", now);
        Assert.Equal(now, activity.LastInput("p"));

        activity.Forget("p");

        Assert.Null(activity.LastInput("p"));
    }

    [Fact]
    public void TheLimitIsTenMinutesByDefaultAndCannotBeNegative()
    {
        Assert.Equal(10, new DriverSettings().Player.AutoAfkMinutes);

        var settings = new DriverSettings();
        settings.Player.AutoAfkMinutes = -1;
        Assert.Contains(settings.Validate(), e => e.Contains("Player.AutoAfkMinutes"));
    }
}
