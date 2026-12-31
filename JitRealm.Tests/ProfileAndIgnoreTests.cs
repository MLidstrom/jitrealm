using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Player profiles (desc, title, bio) and the ignore list.</summary>
public sealed class ProfileAndIgnoreTests : IAsyncLifetime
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

    private async Task<string> PlayerAsync(string name, bool wizard = false)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name, wizard);
        return id;
    }

    private IStateStore StateOf(string id) => State.CreateContext(id).State;

    [Fact]
    public void CleanDropsEscapeCodesAndCollapsesWhiteSpace()
    {
        var cleaned = PlayerProfile.Clean("a \u001b[31m  tall\t\nman", 100);

        Assert.Equal("a [31m tall man", cleaned);
        Assert.Null(PlayerProfile.Clean("   \u001b  ", 100));
        Assert.Equal(5, PlayerProfile.Clean("abcdefghij", 5)!.Length);
    }

    [Fact]
    public async Task DescAndTitleChangeWhatOthersSeeWhenTheyLook()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new DescCommand(), alice, "desc A tall woman with a red scarf.");
        await _world.RunAsync(new TitleCommand(), alice, "title the Wanderer");

        var seen = State.Objects!.Get<IPlayer>(alice)!.Description;
        Assert.Contains("Alice, the Wanderer", seen);
        Assert.Contains("A tall woman with a red scarf.", seen);
    }

    [Fact]
    public async Task APlayerWithoutProfileLooksAsBefore()
    {
        var alice = await PlayerAsync("Alice");

        Assert.Equal("Alice the level 1 adventurer is here.", State.Objects!.Get<IPlayer>(alice)!.Description);
    }

    [Fact]
    public async Task ClearRemovesTheText()
    {
        var alice = await PlayerAsync("Alice");
        await _world.RunAsync(new BioCommand(), alice, "bio I keep bees.");
        Assert.Equal("I keep bees.", StateOf(alice).Get<string>(PlayerProfile.BioKey));

        await _world.RunAsync(new BioCommand(), alice, "bio clear");

        Assert.False(StateOf(alice).Has(PlayerProfile.BioKey));
    }

    [Fact]
    public async Task ATitleIsKeptShort()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new TitleCommand(), alice, "title " + new string('x', 200));

        Assert.Equal(PlayerProfile.MaxTitle, StateOf(alice).Get<string>(PlayerProfile.TitleKey)!.Length);
    }

    [Fact]
    public async Task ProfileShowsAnotherOnlinePlayer()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new BioCommand(), alice, "bio I keep bees.");

        await _world.RunAsync(new ProfileCommand(), bob, "profile Alice");

        Assert.Contains(_world.Output, line => line.Contains("Alice"));
        Assert.Contains(_world.Output, line => line.Contains("I keep bees."));
    }

    [Fact]
    public async Task ProfileOfSomeoneNotOnlineSaysSo()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new ProfileCommand(), alice, "profile Nobody");

        Assert.Contains(_world.Output, line => line.Contains("not online"));
    }

    [Fact]
    public async Task AnIgnoredPlayerIsBlockedUntilUnignored()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new IgnoreCommand(), alice, "ignore Bob");

        Assert.True(IgnoreList.Blocks(State, alice, bob));
        Assert.False(IgnoreList.Blocks(State, bob, alice));

        await _world.RunAsync(new UnignoreCommand(), alice, "unignore bob");

        Assert.False(IgnoreList.Blocks(State, alice, bob));
    }

    [Fact]
    public async Task WizardsCannotBeIgnored()
    {
        var alice = await PlayerAsync("Alice");
        var wiz = await PlayerAsync("Wanda", wizard: true);

        await _world.RunAsync(new IgnoreCommand(), alice, "ignore Wanda");

        Assert.False(IgnoreList.Blocks(State, alice, wiz));
        Assert.Empty(IgnoreList.Get(StateOf(alice)));
    }

    [Fact]
    public async Task OnlyANameAPlayerCouldHaveIsKeptOnTheIgnoreList()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new IgnoreCommand(), alice, "ignore " + new string('x', 1000));

        Assert.Empty(IgnoreList.Get(StateOf(alice)));
        Assert.Contains(_world.Output, line => line.Contains("3 to 20 letters"));
    }

    [Fact]
    public async Task NpcsAreNeverFiltered()
    {
        var alice = await PlayerAsync("Alice");
        var npc = await _world.SpawnLivingAsync();
        IgnoreList.Add(StateOf(alice), "dummy");

        Assert.False(IgnoreList.Blocks(State, alice, npc));
    }

    [Fact]
    public async Task TheIgnoreListSurvivesAJsonRoundTrip()
    {
        var alice = await PlayerAsync("Alice");
        IgnoreList.Add(StateOf(alice), "Bob");
        var store = (DictionaryStateStore)State.Objects!.GetStateStore(alice)!;

        var copy = new DictionaryStateStore();
        copy.FromJsonDictionary(store.ToJsonDictionary());

        Assert.Equal(new[] { "bob" }, IgnoreList.Get(copy));
    }
}
