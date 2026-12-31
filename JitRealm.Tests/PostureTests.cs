using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Combat;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Network;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>sit, sleep and stand: what the room sees, what a posture stops, and what ends it.</summary>
public sealed class PostureTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    private sealed class LaterClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset Now => now;
    }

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

    private async Task<string> PlayerAsync(string name, bool wizard = false)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name, wizard);
        return id;
    }

    private IStateStore StateOf(string id) => State.CreateContext(id).State;

    private BodyPosture PostureOf(string id) => Posture.PostureOf(State, id);

    private List<string> LinesFor(string id) =>
        State.Messages.Drain().Where(m => m.ToId == id).Select(m => m.Content).ToList();

    private string? LocationOf(string id) => State.Containers.GetContainer(id);

    /// <summary>The line a player is given when the telnet dispatcher runs a command for them.</summary>
    private async Task<bool> TypeAsync(string playerId, string cmd, params string[] args)
    {
        var dispatcher = new TelnetCommandDispatcher(State, CommandFactory.CreateRegistry(), id => State.CreateContext(id));
        return await dispatcher.TryExecuteAsync(State.Sessions.GetByPlayerId(playerId)!, cmd, args);
    }

    [Fact]
    public async Task SitSleepAndStandChangeThePosture()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new SitCommand(), alice, "sit");
        Assert.Equal(BodyPosture.Sitting, PostureOf(alice));

        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        Assert.Equal(BodyPosture.Asleep, PostureOf(alice));

        await _world.RunAsync(new StandCommand(), alice, "stand");
        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
    }

    [Fact]
    public async Task EachLineReadsRightForTheOneActingAndTheOthers()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        State.Messages.Drain();

        await _world.RunAsync(new SitCommand(), alice, "sit");
        var sit = State.Messages.Drain().ToList();
        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        var sleep = State.Messages.Drain().ToList();
        await _world.RunAsync(new StandCommand(), alice, "stand");
        var wake = State.Messages.Drain().ToList();

        Assert.Contains(sit, m => m.ToId == alice && m.Content == "You sit down.");
        Assert.Contains(sit, m => m.ToId == bob && m.Content == "Alice sits down.");
        Assert.Contains(sleep, m => m.ToId == alice && m.Content == "You fall asleep.");
        Assert.Contains(sleep, m => m.ToId == bob && m.Content == "Alice falls asleep.");
        Assert.Contains(wake, m => m.ToId == alice && m.Content == "You wake up and stand up.");
        Assert.Contains(wake, m => m.ToId == bob && m.Content == "Alice wakes up and stands up.");
    }

    [Fact]
    public async Task StandingFromASitAndSittingUpFromSleepHaveTheirOwnWords()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new SitCommand(), alice, "sit");
        State.Messages.Drain();
        await _world.RunAsync(new StandCommand(), alice, "stand");
        var stand = State.Messages.Drain().ToList();

        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        State.Messages.Drain();
        await _world.RunAsync(new SitCommand(), alice, "sit");
        var sitUp = State.Messages.Drain().ToList();

        Assert.Contains(stand, m => m.ToId == alice && m.Content == "You stand up.");
        Assert.Contains(stand, m => m.ToId == bob && m.Content == "Alice stands up.");
        Assert.Contains(sitUp, m => m.ToId == alice && m.Content == "You wake up and sit up.");
        Assert.Contains(sitUp, m => m.ToId == bob && m.Content == "Alice wakes up and sits up.");
        Assert.Equal(BodyPosture.Sitting, PostureOf(alice));
    }

    [Fact]
    public async Task AlreadyInThePostureIsSaidAndNothingIsPublished()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new StandCommand(), alice, "stand");
        await _world.RunAsync(new SitCommand(), alice, "sit");
        State.Messages.Drain();
        _world.Output.Clear();
        await _world.RunAsync(new SitCommand(), alice, "sit");
        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        State.Messages.Drain();
        _world.Output.Clear();
        await _world.RunAsync(new SleepCommand(), alice, "sleep");

        Assert.Contains("You are already asleep.", _world.Output);
        Assert.Empty(LinesFor(bob));
    }

    [Fact]
    public async Task StandingWhenAlreadyStandingIsRefused()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new StandCommand(), alice, "stand");

        Assert.Contains("You are already standing.", _world.Output);
    }

    [Fact]
    public async Task WakeIsAnotherNameForStand()
    {
        Assert.IsType<StandCommand>(CommandFactory.CreateRegistry().GetCommand("wake"));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SleepIsRefusedInAFight()
    {
        var alice = await PlayerAsync("Alice");
        var dummy = await _world.SpawnLivingAsync();
        State.Combat.Engage(dummy, alice, State.Clock.Now);

        await _world.RunAsync(new SleepCommand(), alice, "sleep");

        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
        Assert.Contains("Not while you are fighting.", _world.Output);
    }

    [Fact]
    public async Task SomeoneSittingStandsUpToWalkButNotForAWayThatIsNotThere()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new SitCommand(), alice, "sit");

        Assert.Null(Posture.RefusalFor(State, new LookCommand(), alice, isWizard: false));
        Assert.True(await TypeAsync(alice, "go", "down"));
        Assert.Equal(BodyPosture.Sitting, PostureOf(alice));
        State.Messages.Drain();

        Assert.True(await TypeAsync(alice, "north"));
        Assert.Equal(TestWorld.Other, LocationOf(alice));
        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
        var lines = State.Messages.Drain().Where(m => m.ToId == alice).Select(m => m.Content).ToList();
        Assert.Equal("You stand up.", lines[0]);
        Assert.Contains("leave north", lines[1]);
    }

    [Fact]
    public async Task SomeoneStandingWalksAsBefore()
    {
        var alice = await PlayerAsync("Alice");

        await TypeAsync(alice, "north");

        Assert.Equal(TestWorld.Other, LocationOf(alice));
    }

    [Fact]
    public async Task SomeoneAsleepCanDoAlmostNothing()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new SleepCommand(), alice, "sleep");

        foreach (var cmd in new ICommand[] { new LookCommand(), new SayCommand(), new GoCommand(), new JoinCommand(), new FleeCommand() })
            Assert.Equal("You are asleep. Type 'stand' to wake up.", Posture.RefusalFor(State, cmd, alice, isWizard: false));

        foreach (var cmd in new ICommand[] { new StandCommand(), new SitCommand(), new SleepCommand(), new AfkCommand(),
                     new WhoCommand(), new Mud.Commands.Utility.HelpCommand(CommandFactory.CreateRegistry()), new Mud.Commands.Utility.ScoreCommand() })
            Assert.Null(Posture.RefusalFor(State, cmd, alice, isWizard: false));
    }

    [Fact]
    public async Task TheDispatcherStopsALookWhileAsleepButNotStand()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        State.Messages.Drain();

        Assert.True(await TypeAsync(alice, "north"));
        Assert.Equal(TestWorld.Hub, LocationOf(alice));

        Assert.True(await TypeAsync(alice, "stand"));
        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
    }

    [Fact]
    public async Task AWizardIsNeverStopped()
    {
        var wiz = await PlayerAsync("Wanda", wizard: true);
        await _world.RunAsync(new SleepCommand(), wiz, "sleep");

        Assert.Null(Posture.RefusalFor(State, new GoCommand(), wiz, isWizard: true));
        await TypeAsync(wiz, "north");
        Assert.Equal(TestWorld.Other, LocationOf(wiz));
    }

    [Fact]
    public async Task FleeStandsTheSittingPlayerUp()
    {
        var alice = await PlayerAsync("Alice");
        var dummy = await _world.SpawnLivingAsync();
        State.Combat.Engage(dummy, alice, State.Clock.Now);
        await _world.RunAsync(new SitCommand(), alice, "sit");
        State.Messages.Drain();

        // The fight itself already has them on their feet; sitting while engaged is the case tested here
        await _world.RunAsync(new FleeCommand(), alice, "flee");

        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
    }

    [Fact]
    public async Task ABlowWakesTheSleeperAndTheRoomSeesIt()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        var dummy = await _world.SpawnLivingAsync();
        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        State.Combat.Engage(dummy, alice, State.Clock.Now);
        State.Messages.Drain();

        State.Combat.ProcessCombatRounds(State, new LaterClock(State.Clock.Now.AddMinutes(5)),
            (to, text) => State.CreateContext(to).Notify(to, text));
        var lines = State.Messages.Drain().ToList();

        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
        Assert.Contains(lines, m => m.ToId == alice && m.Content == "The dummy's attack wakes you!");
        Assert.Contains(lines, m => m.ToId == alice && m.Content == "You wake up and stand up.");
        Assert.Contains(lines, m => m.ToId == bob && m.Content == "Alice wakes up and stands up.");
    }

    [Fact]
    public async Task ASittingPlayerWhoIsAttackedGetsToTheirFeet()
    {
        var alice = await PlayerAsync("Alice");
        var dummy = await _world.SpawnLivingAsync();
        await _world.RunAsync(new SitCommand(), alice, "sit");
        State.Combat.Engage(dummy, alice, State.Clock.Now);
        State.Messages.Drain();

        State.Combat.ProcessCombatRounds(State, new LaterClock(State.Clock.Now.AddMinutes(5)), (_, _) => { });

        Assert.Equal(BodyPosture.Standing, PostureOf(alice));
        Assert.Contains(LinesFor(alice), line => line == "You get to your feet.");
    }

    [Fact]
    public async Task ThePostureCountsOnlyInTheRoomItWasTakenIn()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new SitCommand(), alice, "sit");

        Assert.Equal(BodyPosture.Sitting, Posture.Of(StateOf(alice), TestWorld.Hub));
        Assert.Equal(BodyPosture.Standing, Posture.Of(StateOf(alice), TestWorld.Other));
    }

    [Fact]
    public async Task ThePostureIsShownInTheRoomListingAndInWho()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new SitCommand(), alice, "sit");
        _world.Output.Clear();

        await _world.RunAsync(new LookCommand(), bob, "look");
        await _world.RunAsync(new WhoCommand(), bob, "who");
        Assert.Contains(_world.Output, line => line.Contains("Alice (sitting on the "));
        Assert.Contains(_world.Output, line => line.Contains("Alice") && line.Contains("[sitting]"));

        await _world.RunAsync(new SleepCommand(), alice, "sleep");
        _world.Output.Clear();
        await _world.RunAsync(new LookCommand(), bob, "look");
        Assert.Contains(_world.Output, line => line.Contains("Alice (asleep)"));
    }

    [Fact]
    public async Task APoseTakesTheListingOverFromThePosture()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new SitCommand(), alice, "sit");
        await _world.RunAsync(new PoseCommand(), alice, "pose sits by the fire");
        _world.Output.Clear();

        await _world.RunAsync(new LookCommand(), bob, "look");

        Assert.Contains(_world.Output, line => line.Contains("Alice (sits by the fire)"));
    }
}
