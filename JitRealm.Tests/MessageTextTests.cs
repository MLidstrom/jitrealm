using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The line a player sees for a speech, an emote or a tell: who it is from, and how they are named.</summary>
public sealed class MessageTextTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private WorldState State => _world.State;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write("npcs/zerg.cs", """
            using JitRealm.Mud;

            public sealed class Zerg : LivingBase
            {
                public override string Name => "goblin";
                public override string? ProperName => "Zerg";
            }
            """);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private string Line(string fromId, MessageType type, string text, string? toId = null) =>
        MessageText.Render(State, new MudMessage(fromId, toId, type, text, TestWorld.Hub));

    [Fact]
    public void ANoticeTheDriverFormattedKeepsItsColourCodesAndOtherNoticesAreCleaned()
    {
        var coloured = "\u001b[1mThe Hollow Gate\u001b[0m";
        var formatted = new MudMessage("x", "y", MessageType.Notice, coloured, null, Formatted: true);
        var plain = new MudMessage("x", "y", MessageType.Notice, coloured, null);

        Assert.Equal(coloured, MessageText.Render(State, formatted));
        Assert.Equal("[1mThe Hollow Gate[0m", MessageText.Render(State, plain));
    }

    [Fact]
    public async Task APlayerSpeaksUnderTheirName()
    {
        var bert = await PlayerAsync("Bert");

        Assert.Equal("Bert says: hello", Line(bert, MessageType.Say, "hello"));
        Assert.Equal("Bert waves.", Line(bert, MessageType.Emote, "waves."));
        Assert.Equal("Bert tells you: psst", Line(bert, MessageType.Tell, "psst", toId: "x"));
    }

    [Fact]
    public async Task AnOrdinaryCreatureIsTheWithACapitalNotALowerCaseA()
    {
        var npc = await _world.SpawnLivingAsync();   // "dummy"

        Assert.Equal("The dummy says: grr", Line(npc, MessageType.Say, "grr"));
        Assert.Equal("The dummy leaves north.", Line(npc, MessageType.Emote, "leaves north."));
    }

    [Fact]
    public async Task ACreatureWithAProperNameSpeaksUnderIt()
    {
        var zerg = await _world.SpawnAsync("npcs/zerg.cs", TestWorld.Hub);

        Assert.Equal("Zerg says: mine", Line(zerg, MessageType.Say, "mine"));
        Assert.Equal("Zerg arrives from the south.", Line(zerg, MessageType.Emote, "arrives from the south."));
    }

    [Fact]
    public async Task ANoticeIsShownAsItIs()
    {
        var npc = await _world.SpawnLivingAsync();

        Assert.Equal("The roof creaks.", Line(npc, MessageType.Notice, "The roof creaks."));
    }

    [Fact]
    public void ASpeakerWhoIsNothingKnownKeepsTheId()
    {
        Assert.Equal("Npcs/gone.cs#000001 says: hi", Line("npcs/gone.cs#000001", MessageType.Say, "hi"));
    }

    [Fact]
    public void ATellFromARoomIsJustTheText()
    {
        Assert.Equal("You purchase a meat pie for 30 SC.",
            Line(TestWorld.Hub, MessageType.Tell, "You purchase a meat pie for 30 SC.", toId: "x"));
    }
}
