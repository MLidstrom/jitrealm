using Xunit;
using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;

namespace JitRealm.Tests;

public sealed class ReplyTests : IAsyncLifetime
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
    public async Task ReplyAnswersTheLastPlayerWhoToldYouSomething()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        await _world.RunAsync(new WhisperCommand(), alice, "whisper Bob hello");
        State.Messages.Drain();

        await _world.RunAsync(new ReplyCommand(), bob, "reply hello yourself");

        Assert.Contains(State.Messages.Drain(), m => m.ToId == alice && m.Type == MessageType.Tell && m.Content == "hello yourself");
    }

    [Fact]
    public async Task ReplyWithoutAnyoneToAnswerSaysSo()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new ReplyCommand(), alice, "reply hi");

        Assert.Contains(_world.Output, o => o.Contains("Nobody has told you anything"));
        Assert.Empty(State.Messages.Drain());
    }

    [Fact]
    public async Task SomeoneYouIgnoreIsNotRememberedForReply()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");
        IgnoreList.Add(State.CreateContext(bob).State, "Alice");

        await _world.RunAsync(new WhisperCommand(), alice, "whisper Bob hello");
        State.Messages.Drain();
        await _world.RunAsync(new ReplyCommand(), bob, "reply hi");

        Assert.DoesNotContain(State.Messages.Drain(), m => m.ToId == alice);
    }
}
