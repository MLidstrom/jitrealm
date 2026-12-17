using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Inventory;
using JitRealm.Mud.Commands.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What a player does is read as "You ..." by the player and by name by the others.</summary>
public sealed class CommandTextTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;
    private string _carol = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _alice = await PlayerAsync("Alice");
        _bob = await PlayerAsync("Bob");
        _carol = await PlayerAsync("Carol");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private (string Alice, string Bob, string Carol) Lines()
    {
        var messages = _world.State.Messages.Drain().ToList();
        return (Of(_alice), Of(_bob), Of(_carol));

        string Of(string id) => string.Join("|", messages.Where(m => m.ToId == id).Select(m => m.Content));
    }

    private async Task<(string Alice, string Bob, string Carol)> DoAsync(ICommand command, string input)
    {
        _world.State.Messages.Drain();
        await _world.RunAsync(command, _alice, input);
        return Lines();
    }

    private (string Alice, string Bob, string Carol) Show(ICommand command, params string[] args)
    {
        _world.State.Messages.Drain();
        ObservedActions.Show(_world.CommandContextFor(_alice), command, args);
        return Lines();
    }

    [Fact]
    public async Task Saying()
    {
        var lines = await DoAsync(new SayCommand(), "say hello $N");

        Assert.Equal(("You say: hello $N", "Alice says: hello $N", "Alice says: hello $N"), lines);
    }

    [Theory]
    [InlineData(typeof(BowCommand), "bow", "You bow gracefully.", "Alice bows gracefully.")]
    [InlineData(typeof(CryCommand), "cry", "You cry.", "Alice cries.")]
    [InlineData(typeof(ShakeCommand), "shake", "You shake your head.", "Alice shakes their head.")]
    [InlineData(typeof(DanceCommand), "dance", "You dance happily.", "Alice dances happily.")]
    public async Task SocialEmotes(Type command, string input, string own, string others)
    {
        var lines = await DoAsync((ICommand)Activator.CreateInstance(command)!, input);

        Assert.Equal((own, others, others), lines);
    }

    [Fact]
    public async Task TheOneNamedInASocialEmoteReadsYou()
    {
        var lines = await DoAsync(new SmileCommand(), "smile Bob");

        Assert.Equal(("You smile at Bob.", "Alice smiles at you.", "Alice smiles at Bob."), lines);
    }

    [Theory]
    [InlineData("smile bob", "You smile at Bob.", "Alice smiles at you.", "Alice smiles at Bob.")]
    [InlineData("smile alice", "You smile at yourself.", "Alice smiles at themself.", "Alice smiles at themself.")]
    [InlineData("smile ghost", "You smile at ghost.", "Alice smiles at ghost.", "Alice smiles at ghost.")]
    public async Task ASocialEmoteNamesItsTargetAsTheGameDoes(string input, string own, string bob, string carol)
    {
        Assert.Equal((own, bob, carol), await DoAsync(new SmileCommand(), input));
    }

    [Fact]
    public async Task ACreatureThatIsNamedGetsItsArticle()
    {
        await _world.SpawnLivingAsync();

        var lines = await DoAsync(new SmileCommand(), "smile dummy");

        Assert.Equal(("You smile at the dummy.", "Alice smiles at the dummy.", "Alice smiles at the dummy."), lines);
    }

    [Theory]
    [InlineData("pokes the Bob.", "pokes you.")]
    [InlineData("thinks Bob is great.", "thinks you are great.")]
    [InlineData("says Bob was here and Bob has left.", "says you were here and you have left.")]
    [InlineData("takes Bob's hat.", "takes your hat.")]
    [InlineData("hugs Bobby and isn't sorry.", "hugs Bobby and isn't sorry.")]
    public void TheOneNamedReadsYouInGoodEnglish(string text, string seen) =>
        Assert.Equal(seen, Mentions.AsSeenBy(text, "Bob"));

    [Theory]
    [InlineData("emote waves at Bob.", "waves at you.", "waves at Bob.")]
    [InlineData("say hello Bob", "says: hello Bob", "says: hello Bob")]
    public async Task WhatACreatureDoesIsReadByTheOneNamedAsYou(string command, string bob, string carol)
    {
        var dummy = await _world.SpawnLivingAsync();
        _world.State.Messages.Drain();

        await new JitRealm.Mud.AI.NpcCommandExecutor(_world.State, new SystemClock()).ExecuteAsync(dummy, command);

        var lines = Lines();
        Assert.Equal(($"The dummy {carol}", $"The dummy {bob}", $"The dummy {carol}"), lines);
    }

    [Theory]
    [InlineData("bow", "bows")]
    [InlineData("check", "checks")]
    [InlineData("cry", "cries")]
    [InlineData("try", "tries")]
    [InlineData("be", "is")]
    public void VerbsAgreeWithTheOneActing(string verb, string third)
    {
        Assert.Equal($"Mats {third}.", MessageTemplate.Render($"$N $v{verb}.", false, false, "Mats"));
        Assert.Equal($"You {(verb == "be" ? "are" : verb)}.", MessageTemplate.Render($"$N $v{verb}.", true, false, "Mats"));
    }

    [Fact]
    public async Task AFreeEmoteIsQuotedBackToTheOneWritingIt()
    {
        var lines = await DoAsync(new EmoteCommand(), "emote pinches Bob's ear.");

        Assert.Equal(("You emote: pinches Bob's ear.", "Alice pinches your ear.", "Alice pinches Bob's ear."), lines);
    }

    [Fact]
    public async Task Giving()
    {
        _world.CopyFromRepo("Items/leather_vest.cs");
        await _world.SpawnAsync("Items/leather_vest.cs", _alice);

        var lines = await DoAsync(new GiveCommand(), "give vest to Bob");

        Assert.Equal((
            "You give a worn leather vest to Bob.",
            "Alice gives a worn leather vest to you.",
            "Alice gives a worn leather vest to Bob."), lines);
    }

    [Fact]
    public async Task WhatIsWhisperedIsOnlyForTheOneWhisperedTo()
    {
        var lines = await DoAsync(new WhisperCommand(), "whisper Bob the key is under the mat");

        Assert.Equal(("", "Alice whispers to you: the key is under the mat", "Alice whispers something to Bob."), lines);
    }

    [Fact]
    public void Looking()
    {
        Assert.Equal(("You look around.", "Alice looks around.", "Alice looks around."), Show(new JitRealm.Mud.Commands.Navigation.LookCommand()));
        Assert.Equal(("You look at Bob.", "Alice looks at you.", "Alice looks at Bob."), Show(new JitRealm.Mud.Commands.Navigation.LookCommand(), "at", "bob"));
        Assert.Equal(("", "", ""), Show(new JitRealm.Mud.Commands.Navigation.LookCommand(), "dragon"));
    }
}
