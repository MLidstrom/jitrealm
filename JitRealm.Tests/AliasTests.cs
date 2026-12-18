using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Utility;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>alias and unalias: a player's own short words for commands.</summary>
public sealed class AliasTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private readonly CommandRegistry _registry = CommandFactory.CreateRegistry();
    private readonly DictionaryStateStore _state = new();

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

    private AliasResult Make(string name, string text) => PlayerAliases.Set(_state, _registry, name, text, out _);

    private string Expand(string line) => PlayerAliases.Expand(line, _state, _registry);

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    [Fact]
    public void WhatIsTypedAfterTheAliasComesLast()
    {
        Make("gac", "get all from corpse");

        Assert.Equal("get all from corpse", Expand("gac"));
        Assert.Equal("get all from corpse sword", Expand("gac sword"));
    }

    [Fact]
    public void ADollarStarMarksWhereWhatWasTypedGoes()
    {
        Make("k", "kill $*");
        Make("hi", "say hello, $* and welcome");

        Assert.Equal("kill goblin", Expand("k goblin"));
        Assert.Equal("say hello, Lily and welcome", Expand("hi Lily"));
        Assert.Equal("kill", Expand("k"));
    }

    [Fact]
    public void TheNameIsNotCaseSensitiveAndWhatFollowsKeepsItsCase()
    {
        Make("gac", "get all from corpse");

        Assert.Equal("get all from corpse Sword", Expand("GAC Sword"));
    }

    [Fact]
    public void ALineThatIsNotAnAliasIsReturnedAsItWas()
    {
        Make("gac", "get all from corpse");

        Assert.Same("look around", Expand("look around"));
        Assert.Same("nothing here", Expand("nothing here"));
    }

    [Fact]
    public void AnAliasIsExpandedOnceAndNeverCallsAnotherAlias()
    {
        Make("a", "b");
        Make("b", "look");

        Assert.Equal("b", Expand("a"));
    }

    [Fact]
    public void AnAliasCannotTakeTheNameOfACommand()
    {
        Assert.Equal(AliasResult.IsCommand, Make("look", "say hi"));
        Assert.Equal(AliasResult.IsCommand, Make("n", "say hi"));     // an alias of go
        Assert.Equal(AliasResult.IsCommand, Make("quit", "say hi"));  // handled by the server
        Assert.Equal(AliasResult.IsCommand, Make("alias", "say hi"));
        Assert.Equal(AliasResult.IsCommand, Make("password", "say hi"));
    }

    [Fact]
    public void ACommandThatCameLaterBeatsAnOldAlias()
    {
        // A player made "look" before it was a command, or the state came from elsewhere
        _state.Set(PlayerAliases.Key, new Dictionary<string, string> { ["look"] = "say hi" });

        Assert.Equal("look", Expand("look"));
    }

    [Fact]
    public void AnAliasCannotRunADialogOrLeaveTheGame()
    {
        Assert.Equal(AliasResult.BadText, Make("zpw", "password"));
        Assert.Equal(AliasResult.BadText, Make("zbye", "quit now"));
        Assert.Equal(AliasResult.BadText, Make("zalias", "alias y z"));
        Assert.Equal(AliasResult.BadText, Make("zempty", "   "));
    }

    [Theory]
    [InlineData("bad name")]
    [InlineData("x!")]
    [InlineData("thirteenchars")]
    [InlineData("")]
    public void ANameIsOneToTwelveLettersOrDigits(string name)
    {
        Assert.Equal(AliasResult.BadName, Make(name, "say hi"));
    }

    [Fact]
    public void TheTextCannotBeLongerThanTheLimit()
    {
        Assert.Equal(AliasResult.BadText, Make("long", "say " + new string('x', PlayerAliases.MaxTextLength)));
        Assert.Equal(AliasResult.Ok, Make("fits", "say " + new string('x', PlayerAliases.MaxTextLength - 4)));
    }

    [Fact]
    public void ALineThatWouldGrowTooLongIsLeftAsItWas()
    {
        Make("s", "say $* $*");
        var typed = "s " + new string('x', 200);

        Assert.Same(typed, Expand(typed));
    }

    [Fact]
    public void ThereIsALimitToTheNumberOfAliasesButAnOldOneCanBeChanged()
    {
        for (var i = 0; i < PlayerAliases.MaxCount; i++)
            Assert.Equal(AliasResult.Ok, Make($"a{i}", "say hi"));

        Assert.Equal(AliasResult.TooMany, Make("one", "say hi"));
        Assert.Equal(AliasResult.Ok, Make("a3", "say bye"));
        Assert.Equal("say bye", Expand("a3"));
    }

    [Fact]
    public void AnAliasCanBeRemoved()
    {
        Make("gac", "get all from corpse");

        Assert.True(PlayerAliases.Remove(_state, "GAC"));
        Assert.False(PlayerAliases.Remove(_state, "gac"));
        Assert.Same("gac sword", Expand("gac sword"));
        Assert.False(_state.Has(PlayerAliases.Key));
    }

    [Fact]
    public async Task TheCommandsMakeListAndRemoveAliases()
    {
        var alice = await PlayerAsync("Alice");
        var alias = new AliasCommand(_registry);

        await _world.RunAsync(alias, alice, "alias");
        Assert.Contains(_world.Output, line => line.Contains("no aliases"));

        _world.Output.Clear();
        await _world.RunAsync(alias, alice, "alias gac get   all from corpse");
        Assert.Contains(_world.Output, line => line.Contains("Alias set: gac = get all from corpse"));

        _world.Output.Clear();
        await _world.RunAsync(alias, alice, "alias");
        Assert.Contains(_world.Output, line => line.Contains("gac = get all from corpse"));

        _world.Output.Clear();
        await _world.RunAsync(alias, alice, "alias gac");
        Assert.Contains(_world.Output, line => line.Contains("gac = get all from corpse"));

        _world.Output.Clear();
        await _world.RunAsync(new UnaliasCommand(), alice, "unalias gac");
        Assert.Contains(_world.Output, line => line.Contains("Alias removed: gac"));

        _world.Output.Clear();
        await _world.RunAsync(new UnaliasCommand(), alice, "unalias gac");
        Assert.Contains(_world.Output, line => line.Contains("no alias 'gac'"));
    }

    [Fact]
    public async Task TheCommandSaysWhyAnAliasWasRefused()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new AliasCommand(_registry), alice, "alias look say hi");

        Assert.Contains(_world.Output, line => line.Contains("'look' is a command already"));
    }

    [Fact]
    public async Task AliasesAreKeptPerPlayerAndSurviveBeingSaved()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new AliasCommand(_registry), alice, "alias gac get all from corpse");

        var aliceState = _world.State.CreateContext(alice).State;
        var bobState = _world.State.CreateContext(bob).State;

        Assert.Equal("get all from corpse", PlayerAliases.Get(aliceState)["gac"]);
        Assert.Empty(PlayerAliases.Get(bobState));

        // What is saved is JSON, and it must read back the same
        var store = new DictionaryStateStore();
        store.FromJsonDictionary(((DictionaryStateStore)aliceState).ToJsonDictionary());
        Assert.Equal("get all from corpse", PlayerAliases.Get(store)["gac"]);
    }
}
