using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>follow and lose: a follower goes through the exit the one they follow takes.</summary>
public sealed class FollowTests : IAsyncLifetime
{
    private const string Hall = "Rooms/hall.cs";
    private const string Cellar = "Rooms/cellar.cs";

    private TestWorld _world = null!;
    private WorldState State => _world.State;
    private string _alice = null!;
    private string _bob = null!;
    private string _carol = null!;
    private string _dave = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        await RoomAsync(Hall, "Hall", $$"""["down"] = "{{Cellar}}", ["north"] = "{{Cellar}}", ["crack"] = "{{Cellar}}" """, "\"crack\"");
        await RoomAsync(Cellar, "Cellar", $$"""["up"] = "{{Hall}}" """, "");
        _alice = await PlayerAsync("Alice", Hall);
        _bob = await PlayerAsync("Bob", Hall);
        _carol = await PlayerAsync("Carol", Hall);
        _dave = await PlayerAsync("Dave", Hall);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task RoomAsync(string path, string name, string exits, string hidden)
    {
        _world.Write(path, $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{name}} : IndoorRoomBase
            {
                protected override string GetDefaultName() => "{{name}}";
                protected override string GetDefaultDescription() => "{{name}}.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string> { {{exits}} };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { {{hidden}} };
            }
            """);
        await State.Objects!.LoadAsync<IRoom>(path, State);
    }

    private async Task<string> PlayerAsync(string name, string room)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private string Where(string id) => State.Containers.GetContainer(id)!;

    private string Said(string id, List<MudMessage> messages) =>
        string.Join("|", messages.Where(m => m.ToId == id).Select(m => m.Content));

    private Task Run(string id, string input) =>
        _world.RunAsync(input.StartsWith("follow") ? new FollowCommand()
            : input.StartsWith("unfollow") ? new UnfollowCommand()
            : input.StartsWith("lose") ? new LoseCommand()
            : new GoCommand(), id, input);

    [Fact]
    public async Task AFollowerGoesThroughTheExitTheLeaderTakes()
    {
        await Run(_bob, "follow Alice");

        await Run(_alice, "go north");

        Assert.Equal(Cellar, Where(_alice));
        Assert.Equal(Cellar, Where(_bob));
        Assert.Equal(Hall, Where(_carol));
    }

    [Fact]
    public async Task ThoseWhoSeeItReadThatTheFollowerFollows()
    {
        await Run(_bob, "follow Alice");
        State.Messages.Drain().ToList();

        await Run(_alice, "go north");
        var messages = State.Messages.Drain().ToList();

        // Bob follows (he reads "You follow"), Carol stays behind and sees both go
        Assert.Contains("You follow Alice north.", Said(_bob, messages));
        Assert.Contains("Bob follows Alice north.", Said(_carol, messages));
        Assert.Contains("Alice leaves north.", Said(_carol, messages));
    }

    [Fact]
    public async Task TheFollowerSeesTheNewRoomAndTheLeaderGetsNoFollowerText()
    {
        await Run(_bob, "follow Alice");
        State.Messages.Drain().ToList();
        _world.Output.Clear();

        await Run(_alice, "go north");
        var messages = State.Messages.Drain().ToList();

        Assert.Contains("Cellar", Said(_bob, messages));
        Assert.DoesNotContain(_world.Output, line => line.Contains("You follow"));

        // The look is the follower's own output, coloured by their formatter: it must reach them with the ESC codes
        Assert.All(messages.Where(m => m.ToId == _bob && m.Content.Contains("Cellar")), m => Assert.True(m.Formatted));
    }

    [Fact]
    public async Task TheFollowersOfTheFollowersGoTooButNoFurtherThanThat()
    {
        await Run(_bob, "follow Alice");
        await Run(_carol, "follow Bob");
        await Run(_dave, "follow Carol");

        await Run(_alice, "go north");

        Assert.Equal(Cellar, Where(_bob));
        Assert.Equal(Cellar, Where(_carol));
        Assert.Equal(Hall, Where(_dave));
    }

    [Fact]
    public async Task AFollowerWhoIsNotInTheRoomStaysWhereTheyAre()
    {
        await Run(_bob, "follow Alice");
        State.Containers.Move(_bob, Cellar);

        await Run(_alice, "go north");

        Assert.Equal(Cellar, Where(_bob));
        Assert.Equal(Cellar, Where(_alice));
    }

    [Fact]
    public async Task AFollowerInCombatStaysAndIsToldWhy()
    {
        var foe = await _world.SpawnLivingAsync(Hall);
        await Run(_bob, "follow Alice");
        State.Combat.Engage(_bob, foe, State.Clock.Now);
        State.Messages.Drain().ToList();

        await Run(_alice, "go north");
        var messages = State.Messages.Drain().ToList();

        Assert.Equal(Hall, Where(_bob));
        Assert.Contains("cannot follow while you are fighting", Said(_bob, messages));
    }

    [Fact]
    public async Task ADoorThatIsHiddenIsNotFollowedThrough()
    {
        await Run(_bob, "follow Alice");
        State.Messages.Drain().ToList();

        await Run(_alice, "go crack");
        var messages = State.Messages.Drain().ToList();

        Assert.Equal(Cellar, Where(_alice));
        Assert.Equal(Hall, Where(_bob));
        Assert.DoesNotContain("crack", Said(_bob, messages));
    }

    [Fact]
    public async Task OnlyThoseInTheSameRoomCanBeFollowed()
    {
        State.Containers.Move(_carol, Cellar);
        _world.Output.Clear();

        await Run(_bob, "follow Carol");

        Assert.Contains(_world.Output, line => line.Contains("You don't see 'Carol' here."));
        Assert.Null(State.Follows.LeaderOf(_bob));
    }

    [Fact]
    public async Task SomeoneWhoIgnoresYouLooksLikeSomeoneNotThere()
    {
        IgnoreList.Add(State.CreateContext(_alice).State, "Bob");
        _world.Output.Clear();

        await Run(_bob, "follow Alice");

        Assert.Contains(_world.Output, line => line.Contains("You don't see 'Alice' here."));
        Assert.Null(State.Follows.LeaderOf(_bob));
    }

    [Fact]
    public async Task TheLeaderIsToldWhenSomeoneStartsFollowing()
    {
        State.Messages.Drain().ToList();

        await Run(_bob, "follow Alice");
        var messages = State.Messages.Drain().ToList();

        Assert.Contains("Bob starts following you.", Said(_alice, messages));
        Assert.Contains(_world.Output, line => line.Contains("You start following Alice."));
    }

    [Fact]
    public async Task YouCannotFollowYourselfOrFollowTwiceOrMakeACircle()
    {
        await Run(_bob, "follow Bob");
        Assert.Contains(_world.Output, line => line.Contains("cannot follow yourself"));

        await Run(_bob, "follow Alice");
        _world.Output.Clear();
        await Run(_bob, "follow Alice");
        Assert.Contains(_world.Output, line => line.Contains("already following Alice"));

        _world.Output.Clear();
        await Run(_alice, "follow Bob");
        Assert.Contains(_world.Output, line => line.Contains("Bob is following you, so you cannot follow them."));
        Assert.Null(State.Follows.LeaderOf(_alice));
    }

    [Fact]
    public void ALeaderHasAtMostSixFollowers()
    {
        var follows = new FollowService();
        for (var i = 0; i < FollowService.MaxFollowers; i++)
            Assert.Equal(FollowResult.Ok, follows.Start($"f{i}", "leader"));

        Assert.Equal(FollowResult.TooMany, follows.Start("one-more", "leader"));
        Assert.Equal(FollowResult.Ok, follows.Start("f0", "other"));          // moving over frees a place
        Assert.Equal(FollowResult.Ok, follows.Start("one-more", "leader"));
    }

    [Fact]
    public async Task FollowingSomeoneNewMovesYouOverFromTheOldLeader()
    {
        await Run(_bob, "follow Alice");
        await Run(_bob, "follow Carol");

        Assert.Equal(_carol, State.Follows.LeaderOf(_bob));
        Assert.Empty(State.Follows.FollowersOf(_alice));
    }

    [Fact]
    public async Task FollowOffAndUnfollowStopAndFollowAloneSaysWho()
    {
        await Run(_bob, "follow");
        Assert.Contains(_world.Output, line => line.Contains("not following anyone"));

        await Run(_bob, "follow Alice");
        _world.Output.Clear();
        await Run(_bob, "follow");
        Assert.Contains(_world.Output, line => line.Contains("You are following Alice."));

        await Run(_bob, "follow off");
        Assert.Null(State.Follows.LeaderOf(_bob));

        await Run(_bob, "follow Alice");
        await Run(_bob, "unfollow");
        Assert.Null(State.Follows.LeaderOf(_bob));
    }

    [Fact]
    public async Task LoseShakesOffAllOrOne()
    {
        await Run(_bob, "follow Alice");
        await Run(_carol, "follow Alice");
        State.Messages.Drain().ToList();

        await Run(_alice, "lose Bob");
        var messages = State.Messages.Drain().ToList();
        Assert.Null(State.Follows.LeaderOf(_bob));
        Assert.Equal(_alice, State.Follows.LeaderOf(_carol));
        Assert.Contains("You are no longer following Alice.", Said(_bob, messages));

        await Run(_alice, "lose");
        Assert.Null(State.Follows.LeaderOf(_carol));

        _world.Output.Clear();
        await Run(_alice, "lose");
        Assert.Contains(_world.Output, line => line.Contains("No one is following you."));
    }

    [Fact]
    public async Task ThoseWhoWereShakenOffNoLongerGoWithTheLeader()
    {
        await Run(_bob, "follow Alice");
        await Run(_alice, "lose");

        await Run(_alice, "go north");

        Assert.Equal(Hall, Where(_bob));
    }

    [Fact]
    public async Task APlayerWhoIsGoneIsNeitherFollowedNorFollowing()
    {
        await Run(_bob, "follow Alice");
        await Run(_carol, "follow Bob");

        State.Follows.Forget(_bob);

        Assert.Null(State.Follows.LeaderOf(_bob));
        Assert.Null(State.Follows.LeaderOf(_carol));
        Assert.Empty(State.Follows.FollowersOf(_alice));
    }
}
