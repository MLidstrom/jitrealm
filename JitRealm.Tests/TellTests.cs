using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using Xunit;

namespace JitRealm.Tests;

public sealed class TellTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    [Fact]
    public async Task TellingAPlayerInTheRoomIsHeardAsMeantForThemAndSeenByTheOthers()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        var carol = await PlayerAsync("Carol");

        await _world.RunAsync(new TellCommand(), alice, "tell Bob meet me at the well");

        var sent = State.Messages.Drain();
        Assert.Contains(sent, m => m.ToId == alice && m.Content == "You tell Bob: meet me at the well");
        Assert.Contains(sent, m => m.ToId == bob && m.Content == "Alice tells you: meet me at the well");
        Assert.Contains(sent, m => m.ToId == carol && m.Type == MessageType.Notice && m.Content == "Alice tells Bob: meet me at the well");
    }

    [Fact]
    public async Task TellingACreatureNamesItWithAnArticle()
    {
        var alice = await PlayerAsync("Alice");
        await _world.SpawnLivingAsync();

        await _world.RunAsync(new TellCommand(), alice, "tell dummy hello there");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == alice && m.Content == "You tell the dummy: hello there");
    }

    [Fact]
    public async Task TellingSomeoneWhoIsNotHereSaysSo()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new TellCommand(), alice, "tell nobody hello");

        Assert.Contains("You don't see 'nobody' here.", _world.Output);
        Assert.Empty(State.Messages.Drain());
    }

    [Fact]
    public void WhisperHasNoAliases_AndTellIsItsOwnCommand()
    {
        Assert.Empty(new WhisperCommand().Aliases);
        Assert.Equal("tell", new TellCommand().Name);
    }

    [Fact]
    public async Task AskingAPlayerReadsAsAQuestionToThemAndToTheOthers()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        var carol = await PlayerAsync("Carol");

        await _world.RunAsync(new AskCommand(), alice, "ask Bob where is the well");

        var sent = State.Messages.Drain();
        Assert.Contains(sent, m => m.ToId == alice && m.Content == "You ask Bob: where is the well");
        Assert.Contains(sent, m => m.ToId == bob && m.Type == MessageType.Notice && m.Content == "Alice asks you: where is the well");
        Assert.Contains(sent, m => m.ToId == carol && m.Type == MessageType.Notice && m.Content == "Alice asks Bob: where is the well");
    }

    [Fact]
    public async Task AskWithoutAQuestionShowsItsOwnUsage()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new AskCommand(), alice, "ask Bob");

        Assert.Contains("Usage: ask <person> <message>", _world.Output);
    }
}
