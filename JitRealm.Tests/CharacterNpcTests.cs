using System.Reflection;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The real Lily and Tom: where she lives, how they answer, and her small unprompted
/// actions (whispers and ambient emotes), which only go to players.
/// </summary>
public sealed class CharacterNpcTests : IAsyncLifetime
{
    private readonly FakeLlm _llm = new();
    private TestWorld _world = null!;
    private string _lily = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("npcs/lily.cs");
        _world.CopyFromRepo("npcs/villager_tom.cs");
        _world.State.LlmService = _llm;
        _lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> SpawnPlayerAsync(string roomId = TestWorld.Hub)
    {
        var id = await _world.SpawnAsync("std/player.cs", roomId);
        // What happens in a room is shown to those who are connected
        if (_world.State.Sessions.GetByPlayerId(id) is null)
            _world.AddSession(id, "Alice");
        return id;
    }

    private void Heartbeat(string npcId) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npcId)!).Heartbeat(_world.State.CreateContext(npcId));

    private async Task SayToLilyAsync(string playerId, string message)
    {
        await ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(_lily)!).OnRoomEventAsync(
            new RoomEvent { Type = RoomEventType.Speech, ActorId = playerId, ActorName = "someone", Message = message },
            _world.State.CreateContext(_lily));
        Heartbeat(_lily);
    }

    // The private async void methods of Lily, run the way the heartbeat runs them
    private async Task InvokeAsync(string method)
    {
        var lily = _world.State.Objects!.Get<IMudObject>(_lily)!;
        lily.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(lily, new object[] { _world.State.CreateContext(_lily) });
        await Task.Delay(100);
    }

    private IReadOnlyList<MudMessage> Messages() => _world.State.Messages.Drain();

    [Fact]
    public async Task TheFarmhouseSpawnsLily()
    {
        // Her own world: the shared one already has her
        using var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("npcs/lily.cs");
        world.CopyFromRepo("Rooms/farmhouse.cs");
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/farmhouse.cs", world.State);

        var spawned = await world.State.ProcessSpawnsAsync("Rooms/farmhouse.cs", world.State.Clock);

        Assert.Equal(1, spawned);
        Assert.Contains(world.State.Containers.GetContents("Rooms/farmhouse.cs"), id => id.StartsWith("npcs/lily.cs"));
    }

    [Fact]
    public async Task LilyAndTomCanFleeAndStayAtEachPlaceForMinutes()
    {
        var tom = await _world.SpawnAsync("npcs/villager_tom.cs", TestWorld.Hub);

        foreach (var id in new[] { _lily, tom })
        {
            var npc = _world.State.Objects!.Get<IMudObject>(id)!;
            Assert.True(((ILlmNpc)npc).Capabilities.HasFlag(NpcCapabilities.CanFlee));
            Assert.True(((IHasKeyLocations)npc).DwellDuration.MinSeconds >= 300);
            Assert.InRange(((ILiving)npc).GetType().GetProperty("WanderChance")!.GetValue(npc) as int? ?? 100, 1, 10);
        }
    }

    [Theory]
    [InlineData("tell me about your father", "your family")]
    [InlineData("do you like music?", "music or art")]
    [InlineData("who are you", "QUESTION")]
    [InlineData("I was thinking of whom to ask", "Someone said")]
    [InlineData("I bought a tomato", "Someone said")]
    [InlineData("let us start", "Someone said")]
    public async Task LilyAnswersTheSubjectNotTheSubstring(string said, string expected)
    {
        var player = await SpawnPlayerAsync();

        await SayToLilyAsync(player, said);

        Assert.Contains(expected, Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task TomAnswersInHisOwnWords()
    {
        var tom = await _world.SpawnAsync("npcs/villager_tom.cs", "Rooms/other.cs");
        var player = await _world.SpawnAsync("std/player.cs", "Rooms/other.cs");

        await ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(tom)!).OnRoomEventAsync(
            new RoomEvent { Type = RoomEventType.Speech, ActorId = player, ActorName = "someone", Message = "how is the harvest?" },
            _world.State.CreateContext(tom));
        ((IHeartbeat)_world.State.Objects.Get<IMudObject>(tom)!).Heartbeat(_world.State.CreateContext(tom));

        Assert.Contains("asked about farming", Assert.Single(_llm.Prompts));
    }

    // Tom answers when Lily says "Father" to the room, and only then: a stranger saying it is not talking to him
    [Theory]
    [InlineData("lily", "There you are, Father, I thought the rain had got you.", true)]
    [InlineData("lily", "Back again already, Dad?", true)]
    [InlineData("lily", "What a lovely evening it is.", false)]
    [InlineData("player", "There you are, Father.", false)]
    public async Task TomKnowsThatLilyMeansHimWhenSheSaysFather(string speaker, string said, bool answers)
    {
        var tom = await _world.SpawnAsync("npcs/villager_tom.cs", TestWorld.Hub);
        await SpawnPlayerAsync(); // so that Tom is not alone with the speaker
        var actor = speaker == "lily" ? _lily : await SpawnPlayerAsync();

        await ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(tom)!).OnRoomEventAsync(
            new RoomEvent { Type = RoomEventType.Speech, ActorId = actor, ActorName = speaker, Message = said },
            _world.State.CreateContext(tom));
        Heartbeat(tom);
        await Task.Delay(200);

        Assert.Equal(answers ? 1 : 0, _llm.Prompts.Count);
    }

    [Fact]
    public async Task LilyWhispersToAPlayerInCharacterAndOnlyOnceInAWhile()
    {
        var player = await SpawnPlayerAsync();
        _world.State.Objects!.GetStateStore(_lily)!.Set("hp", 100);

        await InvokeAsync("TryWhisperToPlayer");

        var whisper = Assert.Single(Messages(), m => m.Type == MessageType.Notice);
        Assert.Equal(player, whisper.ToId);
        Assert.Contains("Lily whispers to you", whisper.Content);
        Assert.Contains("Reply number 1.", whisper.Content);
        Assert.Contains("Never romantic", Assert.Single(_llm.Prompts));

        // The same player is not whispered to again straight away
        await InvokeAsync("TryWhisperToPlayer");
        Assert.DoesNotContain(Messages(), m => m.Type == MessageType.Notice);
    }

    [Fact]
    public async Task OtherPlayersSeeThatLilyWhispersButNotWhatSheSays()
    {
        var first = await SpawnPlayerAsync();
        var second = await SpawnPlayerAsync();

        await InvokeAsync("TryWhisperToPlayer");

        var notices = Messages().Where(m => m.Type == MessageType.Notice).ToList();
        var whisper = Assert.Single(notices, m => m.Content.Contains("Lily whispers to you"));
        var other = whisper.ToId == first ? second : first;
        var seen = Assert.Single(notices, m => m.ToId == other);
        Assert.StartsWith("Lily whispers something to ", seen.Content);
        Assert.DoesNotContain("Reply number", seen.Content);
        Assert.Equal(2, notices.Count);
    }

    [Fact]
    public async Task LilyDoesNotWhisperOrEmoteWithoutAPlayerThere()
    {
        await _world.SpawnLivingAsync();

        await InvokeAsync("TryWhisperToPlayer");
        await InvokeAsync("TryAmbientEmote");

        Assert.Empty(Messages());
        Assert.Empty(_llm.Prompts);
    }

    [Fact]
    public async Task LilysAmbientEmoteGoesToPlayersAndUsesTheModelsWords()
    {
        await SpawnPlayerAsync();
        _llm.Reply = "glances out of the window.";

        await InvokeAsync("TryAmbientEmote");

        var emote = Assert.Single(Messages(), IsLine);
        Assert.Equal("Lily glances out of the window.", emote.Content);
    }

    [Theory]
    [InlineData("walks out of the door.")]
    [InlineData("picks up the book.")]
    [InlineData("foods: none")]
    public async Task AnAmbientEmoteThatMovesOrHandlesItemsIsReplacedByAFallback(string badReply)
    {
        await SpawnPlayerAsync();
        _llm.Reply = badReply;

        await InvokeAsync("TryAmbientEmote");

        var emote = Assert.Single(Messages(), IsLine);
        Assert.DoesNotContain(badReply, emote.Content);
    }

    [Fact]
    public async Task AnAmbientEmoteMayMentionAHeadWithoutBeingRefused()
    {
        await SpawnPlayerAsync();
        _llm.Reply = "tilts her head and smiles.";

        await InvokeAsync("TryAmbientEmote");

        Assert.Equal("Lily tilts her head and smiles.", Assert.Single(Messages(), IsLine).Content);
    }

    [Fact]
    public async Task AmbientEmotesComeAtLeastThirtySecondsApart()
    {
        await SpawnPlayerAsync();
        var lily = _world.State.Objects!.Get<IMudObject>(_lily)!;
        void Set(string field, DateTime value) =>
            lily.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(lily, value);
        int AmbientPrompts() => _llm.Prompts.Count(p => p.Contains("ambient emote"));
        var now = _world.State.Clock.Now.UtcDateTime;

        // She was just spoken to and an emote is due, but she emoted five seconds ago
        Set("_lastPlayerInteraction", now);
        Set("_nextAmbientEmoteTime", now.AddSeconds(-1));
        Heartbeat(_lily);
        await Task.Delay(200);
        Assert.Equal(1, AmbientPrompts());

        // Another is due at once, but the clock has not moved: it is dropped
        Set("_lastPlayerInteraction", now);
        Set("_nextAmbientEmoteTime", now.AddSeconds(-1));
        Heartbeat(_lily);
        await Task.Delay(200);
        Assert.Equal(1, AmbientPrompts());
    }

    [Fact]
    public async Task IdleEmotesOfPlainNpcsAreOnlyPlayedForPlayers()
    {
        _world.CopyFromRepo("npcs/innkeeper.cs");
        var keeper = await _world.SpawnAsync("npcs/innkeeper.cs", TestWorld.Hub);

        // Chance 0.05 per heartbeat: with nobody there, a thousand beats stay silent
        for (var i = 0; i < 1000; i++) Heartbeat(keeper);
        Assert.DoesNotContain(Messages(), m => IsLine(m) && m.FromId == keeper);

        await SpawnPlayerAsync();
        for (var i = 0; i < 1000; i++) Heartbeat(keeper);
        Assert.Contains(Messages(), m => IsLine(m) && m.FromId == keeper);
    }

    [Fact]
    public async Task TomsAmbientEmoteNeedsAPlayerAndFallsBackOnHisOwnList()
    {
        var tom = await _world.SpawnAsync("npcs/villager_tom.cs", "Rooms/other.cs");
        var tomObj = _world.State.Objects!.Get<IMudObject>(tom)!;
        async Task Emote()
        {
            tomObj.GetType().GetMethod("TryAmbientEmote", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(tomObj, new object[] { _world.State.CreateContext(tom) });
            await Task.Delay(100);
        }

        await Emote();
        Assert.Empty(Messages());
        Assert.Empty(_llm.Prompts);

        await SpawnPlayerAsync("Rooms/other.cs");
        _llm.Reply = "walks to the door.";
        await Emote();

        var emote = Assert.Single(Messages(), IsLine);
        Assert.DoesNotContain("walks to the door.", emote.Content);
    }

    [Theory]
    [InlineData("*ignores*", false)]
    [InlineData("No reaction.", false)]
    [InlineData("\"Everyone ignores the poor scarecrow.\"", true)]
    [InlineData("\"I doesn't react well to rudeness,\" she says.", true)]
    public async Task OnlyAnAnswerThatSaysNothingButNoReactionIsDropped(string reply, bool spoken)
    {
        // In a room with no exits: Lily wanders now and then, and "leaves up." is an emote too
        _world.State.Containers.Move(_lily, TestWorld.Other);
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Other);
        _llm.Reply = reply;
        _world.AddSession(player, "Alice");

        await SayToLilyAsync(player, "hello lily");

        // What Lily says or does reaches the player as a line from Lily
        Assert.Equal(spoken, Messages().Any(m => m.FromId == _lily && m.ToId == player));
    }

    private static bool IsLine(MudMessage m) => m.Type == MessageType.Notice && m.ToId is not null;

    private sealed class FakeLlm : ILlmService
    {
        public List<string> Prompts { get; } = new();
        public string? Reply { get; set; }

        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private Task<string?> Answer(string prompt)
        {
            Prompts.Add(prompt);
            return Task.FromResult<string?>(Reply ?? $"\"Reply number {Prompts.Count}.\"");
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Answer(userMessage);

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(userMessage);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Answer(messages[^1].content);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(messages[^1].content);

        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
