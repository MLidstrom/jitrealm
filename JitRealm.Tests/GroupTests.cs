using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Groups: invite, accept, leave, group chat and shared kills.</summary>
public sealed class GroupTests : IAsyncLifetime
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

    private async Task<string> PlayerAsync(string name, string room = TestWorld.Hub)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private async Task<(string Alice, string Bob)> GroupAsync()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new GroupCommand(), alice, "group invite Bob");
        await _world.RunAsync(new GroupCommand(), bob, "group accept");
        _world.Output.Clear();
        State.Messages.Drain();
        return (alice, bob);
    }

    [Fact]
    public async Task AnInvitationCanBeAccepted()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new GroupCommand(), alice, "group invite Bob");
        Assert.Contains(State.Messages.Drain(), m => m.ToId == bob && m.Content.Contains("invites you"));

        await _world.RunAsync(new GroupCommand(), bob, "group accept");

        Assert.NotNull(State.Parties.PartyOf(alice));
        Assert.Same(State.Parties.PartyOf(alice), State.Parties.PartyOf(bob));
        Assert.Equal(alice, State.Parties.PartyOf(bob)!.LeaderId);
        Assert.Contains(bob, State.Parties.MatesOf(alice));
    }

    [Fact]
    public async Task WithoutAnInvitationThereIsNothingToAccept()
    {
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new GroupCommand(), bob, "group accept");

        Assert.Contains(_world.Output, l => l.Contains("no invitation"));
        Assert.Null(State.Parties.PartyOf(bob));
    }

    [Fact]
    public async Task ADeclinedInvitationMakesNoGroup()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new GroupCommand(), alice, "group invite Bob");
        await _world.RunAsync(new GroupCommand(), bob, "group decline");
        await _world.RunAsync(new GroupCommand(), bob, "group accept");

        Assert.Null(State.Parties.PartyOf(alice));
        Assert.Null(State.Parties.PartyOf(bob));
    }

    [Fact]
    public async Task ExpiredInvitationsDoNotWork()
    {
        var service = new PartyService();
        var now = DateTime.UtcNow;
        Assert.True(service.Invite("a", "b", now, out _));

        var problem = service.Accept("b", now.AddSeconds(PartyService.InviteSeconds + 1), out var party);

        Assert.NotNull(problem);
        Assert.Null(party);
    }

    [Fact]
    public async Task YouCannotInviteYourselfOrTheGrouped()
    {
        var (alice, bob) = await GroupAsync();
        var carol = await PlayerAsync("Carol");

        await _world.RunAsync(new GroupCommand(), alice, "group invite Alice");
        Assert.Contains(_world.Output, l => l.Contains("yourself"));

        _world.Output.Clear();
        await _world.RunAsync(new GroupCommand(), alice, "group invite Bob");
        Assert.Contains(_world.Output, l => l.Contains("already"));

        // Only the leader invites
        _world.Output.Clear();
        await _world.RunAsync(new GroupCommand(), bob, "group invite Carol");
        Assert.Contains(_world.Output, l => l.Contains("leader"));
        Assert.Null(State.Parties.PartyOf(carol));
    }

    [Fact]
    public async Task AGroupHoldsAtMostSixPlayers()
    {
        var service = new PartyService();
        var now = DateTime.UtcNow;
        for (var i = 0; i < PartyService.MaxMembers - 1; i++)
        {
            Assert.True(service.Invite("leader", $"p{i}", now, out _));
            Assert.Null(service.Accept($"p{i}", now, out _));
        }

        Assert.False(service.Invite("leader", "extra", now, out var problem));
        Assert.Contains("at most", problem);
    }

    [Fact]
    public async Task LeavingPassesTheLeadershipOnAndTwoMakeTheLastGroup()
    {
        var (alice, bob) = await GroupAsync();

        await _world.RunAsync(new GroupCommand(), alice, "group leave");

        Assert.Null(State.Parties.PartyOf(alice));
        Assert.Null(State.Parties.PartyOf(bob));
        Assert.Contains(State.Messages.Drain(), m => m.ToId == bob && m.Content.Contains("no more"));
    }

    [Fact]
    public async Task OnlyTheLeaderCanKick()
    {
        var (alice, bob) = await GroupAsync();

        await _world.RunAsync(new GroupCommand(), bob, "group kick Alice");
        Assert.Contains(_world.Output, l => l.Contains("leader"));
        Assert.NotNull(State.Parties.PartyOf(alice));

        await _world.RunAsync(new GroupCommand(), alice, "group kick Bob");
        Assert.Null(State.Parties.PartyOf(bob));
    }

    [Fact]
    public async Task GroupTalkReachesTheGroupWhereverTheyAre()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", TestWorld.Other);
        var carol = await PlayerAsync("Carol");
        await _world.RunAsync(new GroupCommand(), alice, "group invite Bob");
        await _world.RunAsync(new GroupCommand(), bob, "group accept");
        State.Messages.Drain();

        await _world.RunAsync(new GroupTellCommand(), alice, "gt over here");

        var sent = State.Messages.Drain();
        Assert.Contains(sent, m => m.ToId == bob && m.Content == "[Group] Alice: over here");
        Assert.DoesNotContain(sent, m => m.ToId == carol);
    }

    [Fact]
    public async Task GroupTalkWithoutAGroupSaysSo()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new GroupTellCommand(), alice, "gt hello");
        Assert.Contains(_world.Output, l => l.Contains("not in a group"));
    }

    [Fact]
    public async Task ALoggedOutPlayerLeavesTheGroup()
    {
        var (alice, bob) = await GroupAsync();

        PartyActions.PlayerGone(State, bob, "Bob");

        Assert.Null(State.Parties.PartyOf(bob));
        Assert.Null(State.Parties.PartyOf(alice));
    }

    [Fact]
    public async Task GroupMatesInTheRoomShareTheKill()
    {
        var (alice, bob) = await GroupAsync();
        var carol = await PlayerAsync("Carol");
        var dave = await PlayerAsync("Dave", TestWorld.Other);
        await _world.RunAsync(new GroupCommand(), alice, "group invite Carol");
        await _world.RunAsync(new GroupCommand(), carol, "group accept");
        await _world.RunAsync(new GroupCommand(), alice, "group invite Dave");
        await _world.RunAsync(new GroupCommand(), dave, "group accept");

        var before = State.Objects!.Get<IPlayer>(bob)!.Experience;
        CombatRewards.HandleDeath(State, new SystemClock(), alice, "ghost#1", TestWorld.Hub);

        Assert.True(State.Objects.Get<IPlayer>(alice)!.Experience > 0);
        Assert.Equal(State.Objects.Get<IPlayer>(alice)!.Experience, State.Objects.Get<IPlayer>(bob)!.Experience - before);
        Assert.Equal(State.Objects.Get<IPlayer>(alice)!.Experience, State.Objects.Get<IPlayer>(carol)!.Experience);
        Assert.Equal(0, State.Objects.Get<IPlayer>(dave)!.Experience); // not in the room
    }
}

/// <summary>The open chat channel.</summary>
public sealed class ChatTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync(string name, string room = TestWorld.Hub)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    [Fact]
    public async Task ChatReachesEveryoneWhoHasItOnWhereverTheyAre()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", TestWorld.Other);

        await _world.RunAsync(new ChatCommand(), alice, "chat hello all");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == bob && m.Content == "[Chat] Alice: hello all");
    }

    [Fact]
    public async Task AMutedPlayerHearsNothingAndCannotSpeak()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new ChatCommand(), bob, "chat off");

        await _world.RunAsync(new ChatCommand(), alice, "chat hello");
        Assert.DoesNotContain(State.Messages.Drain(), m => m.ToId == bob);

        _world.Output.Clear();
        await _world.RunAsync(new ChatCommand(), bob, "chat can you hear");
        Assert.Contains(_world.Output, l => l.Contains("is off"));

        await _world.RunAsync(new ChatCommand(), bob, "chat on");
        await _world.RunAsync(new ChatCommand(), alice, "chat again");
        Assert.Contains(State.Messages.Drain(), m => m.ToId == bob);
    }

    [Fact]
    public async Task ChatSkipsThoseWhoIgnoreTheSpeaker()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        IgnoreList.Add(State.CreateContext(bob).State, "Alice");

        await _world.RunAsync(new ChatCommand(), alice, "chat hello");

        Assert.DoesNotContain(State.Messages.Drain(), m => m.ToId == bob);
    }
}
