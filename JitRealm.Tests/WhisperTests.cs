using Xunit;
using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;

namespace JitRealm.Tests;

public sealed class WhisperTests : IAsyncLifetime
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
    public async Task WhisperGoesToThePlayerAsATell()
    {
        var alice = await PlayerAsync("Alice");
        var bob = await PlayerAsync("Bob");

        await _world.RunAsync(new WhisperCommand(), alice, "whisper Bob hello there");

        Assert.Contains("You whisper to Bob: hello there", _world.Output);
        Assert.Contains(State.Messages.Drain(), m => m.ToId == bob && m.Type == MessageType.Tell && m.Content == "hello there");
    }

    [Fact]
    public async Task WhisperToSomeoneWhoIsNotOnlineSaysSo()
    {
        var alice = await PlayerAsync("Alice");

        await _world.RunAsync(new WhisperCommand(), alice, "whisper Nobody hi");

        Assert.Contains("Player 'Nobody' is not online.", _world.Output);
        Assert.Empty(State.Messages.Drain());
    }
}
