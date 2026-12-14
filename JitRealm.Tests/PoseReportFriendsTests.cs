using JitRealm.Mud;
using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>pose, report and friends.</summary>
public sealed class PoseReportFriendsTests : IAsyncLifetime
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

    private async Task<string> PlayerAsync(string name, bool wizard = false, string room = TestWorld.Hub)
    {
        var id = await _world.SpawnAsync("std/player.cs", room);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name, wizard);
        return id;
    }

    private IStateStore StateOf(string id) => State.CreateContext(id).State;

    [Fact]
    public async Task APoseShowsNextToTheNameInTheRoomListing()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new PoseCommand(), alice, "pose sits by the fire");
        _world.Output.Clear();
        await _world.RunAsync(new LookCommand(), bob, "look");

        Assert.Contains(_world.Output, line => line.Contains("Alice (sits by the fire)"));
    }

    [Fact]
    public async Task APoseIsOnlyShownInTheRoomItWasTakenIn()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new PoseCommand(), alice, "pose sits by the fire");

        Assert.Equal("sits by the fire", PoseCommand.CurrentPose(StateOf(alice), TestWorld.Hub));
        Assert.Null(PoseCommand.CurrentPose(StateOf(alice), TestWorld.Other));
    }

    [Fact]
    public async Task PoseClearDropsIt()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new PoseCommand(), alice, "pose sits by the fire");

        await _world.RunAsync(new PoseCommand(), alice, "pose clear");

        Assert.Null(PoseCommand.CurrentPose(StateOf(alice), TestWorld.Hub));
    }

    [Fact]
    public async Task AReportIsStoredAndMarksWhoItIsAbout()
    {
        State.Reports = new ReportLog(Path.Combine(Path.GetTempPath(), "jitrealm-reports-" + Guid.NewGuid().ToString("N")));
        var alice = await PlayerAsync("Alice");
        await PlayerAsync("Bob");

        await _world.RunAsync(new ReportCommand(), alice, "report Bob spams the tavern");

        var stored = Assert.Single(State.Reports.Recent(10));
        Assert.Equal("Bob", stored.About);
        Assert.Equal("spams the tavern", stored.Text);
    }

    [Fact]
    public async Task AReportAboutNobodyKeepsTheWholeText()
    {
        State.Reports = new ReportLog(Path.Combine(Path.GetTempPath(), "jitrealm-reports-" + Guid.NewGuid().ToString("N")));
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new ReportCommand(), alice, "report the door in the shop is stuck");

        var stored = Assert.Single(State.Reports.Recent(10));
        Assert.Null(stored.About);
        Assert.Equal("the door in the shop is stuck", stored.Text);
    }

    [Fact]
    public async Task ASecondReportRightAfterIsRefused()
    {
        State.Reports = new ReportLog(Path.Combine(Path.GetTempPath(), "jitrealm-reports-" + Guid.NewGuid().ToString("N")));
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new ReportCommand(), alice, "report one");
        await _world.RunAsync(new ReportCommand(), alice, "report two");

        Assert.Single(State.Reports.Recent(10));
        Assert.Contains(_world.Output, line => line.Contains("Wait"));
    }

    [Fact]
    public async Task OnlyWizardsMayReadReports()
    {
        Assert.True(new ReportsCommand().IsWizardOnly);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task FriendsShowWhereOnlineOnesAreAndOfflineOnesAsOffline()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", room: TestWorld.Other);
        await _world.RunAsync(new LookCommand(), bob, "look");

        await _world.RunAsync(new FriendsCommand(), alice, "friends add bob");
        await _world.RunAsync(new FriendsCommand(), alice, "friends add Carol");
        _world.Output.Clear();
        await _world.RunAsync(new FriendsCommand(), alice, "friends");

        Assert.Contains(_world.Output, line => line.Contains("Bob - Entrance Hall"));
        Assert.Contains(_world.Output, line => line.Contains("carol (offline)"));
    }

    [Fact]
    public async Task FriendsCanBeRemovedAndBadNamesAreRefused()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new FriendsCommand(), alice, "friends add Bob");
        await _world.RunAsync(new FriendsCommand(), alice, "friends add x!");
        await _world.RunAsync(new FriendsCommand(), alice, "friends remove bob");

        Assert.Empty(NameList.Get(StateOf(alice), FriendsCommand.Key));
        Assert.Contains(_world.Output, line => line.Contains("3 to 20"));
    }

    [Fact]
    public async Task JoinTakesYouToAFriendWhoHasAddedYou()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", room: TestWorld.Other);
        await _world.RunAsync(new FriendsCommand(), bob, "friends add Alice");

        await _world.RunAsync(new JoinCommand(), alice, "join Bob");

        Assert.Equal(TestWorld.Other, State.Containers.GetContainer(alice));
    }

    [Fact]
    public async Task JoinIsRefusedWhenTheOtherHasNotAddedYou()
    {
        var alice = await PlayerAsync("Alice");
        await PlayerAsync("Bob", room: TestWorld.Other);
        await _world.RunAsync(new FriendsCommand(), alice, "friends add Bob");

        await _world.RunAsync(new JoinCommand(), alice, "join Bob");

        Assert.Equal(TestWorld.Hub, State.Containers.GetContainer(alice));
        Assert.Contains(_world.Output, line => line.Contains("has not added you"));
    }

    [Fact]
    public async Task JoinIsRefusedInTheMiddleOfAFight()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", room: TestWorld.Other);
        await _world.RunAsync(new FriendsCommand(), bob, "friends add Alice");
        var npc = await _world.SpawnLivingAsync();
        State.Combat.Engage(alice, npc, State.Clock.Now);

        await _world.RunAsync(new JoinCommand(), alice, "join Bob");

        Assert.Equal(TestWorld.Hub, State.Containers.GetContainer(alice));
    }

    [Fact]
    public async Task AWizardMayJoinWithoutBeingAdded()
    {
        var wanda = await PlayerAsync("Wanda", wizard: true);
        await PlayerAsync("Bob", room: TestWorld.Other);

        await _world.RunAsync(new JoinCommand(), wanda, "join Bob");

        Assert.Equal(TestWorld.Other, State.Containers.GetContainer(wanda));
    }

    [Fact]
    public async Task WhoShowsWhereEveryoneIsAndMarksFriends()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob", room: TestWorld.Other);
        await _world.RunAsync(new LookCommand(), bob, "look");
        await _world.RunAsync(new FriendsCommand(), alice, "friends add Bob");
        _world.Output.Clear();

        await _world.RunAsync(new WhoCommand(), alice, "who");

        Assert.Contains(_world.Output, line => line.Contains("Bob") && line.Contains("[friend]") && line.Contains("Entrance Hall"));
    }
}
