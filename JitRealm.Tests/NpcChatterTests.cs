using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Network;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What keeps NPCs from running up LLM calls (the pause without players, the cap on replies
/// between NPCs, dropped repetitions) and what keeps a player's question from being lost.
/// </summary>
public sealed class NpcChatterTests : IAsyncLifetime
{
    private readonly FakeLlm _llm = new();
    private readonly InMemoryNpcMemory _memory = new();
    private TestWorld _world = null!;
    private string _npc = null!;
    private string _otherNpc = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.Write("npcs/chatter.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Chatter : LivingBase, ILlmNpc
            {
                public override string Name => "chatter";
                protected override bool AutonomousGoalPursuitEnabled => false;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You chat.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) =>
                    QueueLlmEvent(e, ctx);
            }
            """);

        _world.Write("npcs/thinker.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Thinker : LivingBase, ILlmNpc
            {
                public override string Name => "thinker";
                protected override double GoalThinkIntervalSeconds => 0;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You think.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) =>
                    QueueLlmEvent(e, ctx);
            }
            """);

        _world.Write("npcs/roamer.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Roamer : LivingBase, ILlmNpc
            {
                public override string Name => "roamer";
                public override int WanderChance => 1;
                protected override double GoalThinkIntervalSeconds => 0;
                protected override double GoalPauseAfterConversationSeconds => 0;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You roam.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) =>
                    QueueLlmEvent(e, ctx);
            }
            """);

        _world.State.LlmService = _llm;
        _npc = await _world.SpawnAsync("npcs/chatter.cs", TestWorld.Hub);
        _otherNpc = await _world.SpawnLivingAsync();
    }

    public async Task DisposeAsync()
    {
        if (_world.State.MemorySystem is not null)
            await _world.State.MemorySystem.DisposeAsync();
        _world.Dispose();
    }

    private async Task<string> SpawnThinkerAsync(string blueprint = "npcs/thinker.cs")
    {
        _world.State.MemorySystem = _memory.CreateSystem();
        var thinker = await _world.SpawnAsync(blueprint, TestWorld.Hub);
        _memory.Goals.Add(new NpcGoal(
            thinker, "ponder", null, GoalPlan.FromSteps("sing a song|rest").ToParams(),
            "active", GoalImportance.Default, DateTimeOffset.UtcNow));
        return thinker;
    }

    private Task QueueAsync(string npcId, string actorId, RoomEventType type, string message) =>
        ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(npcId)!).OnRoomEventAsync(
            new RoomEvent { Type = type, ActorId = actorId, ActorName = "someone", Message = message },
            _world.State.CreateContext(npcId));

    private void Heartbeat(string npcId) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npcId)!).Heartbeat(_world.State.CreateContext(npcId));

    // The fake LLM completes synchronously unless held, so the reply has happened when Heartbeat returns
    private async Task HearAsync(string speakerId)
    {
        await QueueAsync(_npc, speakerId, RoomEventType.Speech, "hello chatter");
        Heartbeat(_npc);
    }

    // What the NPC has said and done itself
    private List<string> OwnLines(string npcId) =>
        _world.State.History.Recent(npcId, 50)
            .Where(e => e.Kind.StartsWith(NpcEventKind.Own, StringComparison.Ordinal))
            .Select(e => e.Text)
            .ToList();

    private Task<string> SpawnPlayerAsync() => _world.SpawnAsync("std/player.cs", TestWorld.Hub);

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(10);
    }

    [Theory]
    [InlineData("and how are you?", 2)] // still talking to us
    [InlineData("roamer, how are you?", 1)] // now talking to someone else
    [InlineData("roamer and chatter, how are you?", 2)]
    public async Task AQuestionNamingSomeoneElseIsLeftForThem(string question, int expectedCalls)
    {
        await _world.SpawnAsync("npcs/roamer.cs", TestWorld.Hub);
        var player = await SpawnPlayerAsync();
        await HearAsync(player);

        await QueueAsync(_npc, player, RoomEventType.Speech, question);
        Heartbeat(_npc);

        Assert.Equal(expectedCalls, _llm.Calls);
    }

    [Fact]
    public async Task GoalPursuitWaitsWhileAWandererHasToStayPut()
    {
        var roamer = await SpawnThinkerAsync("npcs/roamer.cs");
        var player = await SpawnPlayerAsync();

        await QueueAsync(roamer, player, RoomEventType.Speech, "roamer, how are you?");
        Heartbeat(roamer);
        Heartbeat(roamer);

        Assert.DoesNotContain("[Autonomous drive/goal pursuit]", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task TalkingWithAnotherNpcDoesNotHoldAWandererBack()
    {
        var roamer = await SpawnThinkerAsync("npcs/roamer.cs");

        await QueueAsync(roamer, _otherNpc, RoomEventType.Speech, "roamer, nice day");
        Heartbeat(roamer);

        Assert.Equal(2, _llm.Calls);
        Assert.Contains("[Autonomous drive/goal pursuit]", _llm.Prompts[1]);
    }

    [Fact]
    public async Task RepliesToOtherNpcsStopUntilAPlayerSpeaks()
    {
        for (var i = 0; i < 6; i++)
            await HearAsync(_otherNpc);

        Assert.Equal(3, _llm.Calls);

        var player = await SpawnPlayerAsync();
        await HearAsync(player);
        await HearAsync(_otherNpc);

        Assert.Equal(5, _llm.Calls);
    }

    [Fact]
    public async Task LlmIsPausedWhileNobodyIsLoggedIn()
    {
        _world.State.PauseLlmWithoutPlayers = true;

        await HearAsync(_otherNpc);
        Assert.Equal(0, _llm.Calls);
        Assert.Null(await _world.State.CreateContext(_npc).LlmCompleteAsync("system", "user"));
        Assert.Equal(0, _llm.Calls);

        _world.State.Sessions.Add(new ConsoleSession());

        await HearAsync(_otherNpc);
        Assert.Equal(1, _llm.Calls);
    }

    [Theory]
    [InlineData("say Fine weather for the barley today")]
    [InlineData("emote scratches his chin")]
    public async Task DroppedRepetitionsAreNotRecordedAsFailures(string command)
    {
        Assert.True(await _world.State.NpcCommands.ExecuteAsync(_npc, command));
        Assert.False(await _world.State.NpcCommands.ExecuteAsync(_npc, command));
        Assert.False(await _world.State.NpcCommands.ExecuteAsync(_npc, command));

        var results = NpcCommandExecutor.PeekCommandResults(_world.State.Objects!.GetStateStore(_npc));

        Assert.StartsWith("[OK]", Assert.Single(results));
    }

    [Fact]
    public async Task APlayersQuestionIsNotReplacedByALaterNpcEvent()
    {
        var player = await SpawnPlayerAsync();

        await QueueAsync(_npc, player, RoomEventType.Speech, "chatter, how are you?");
        await QueueAsync(_npc, _otherNpc, RoomEventType.Emote, "shrugs");
        await QueueAsync(_npc, _otherNpc, RoomEventType.Speech, "chatter, nice day");
        Heartbeat(_npc);

        Assert.Contains("how are you?", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task AnEventArrivingWhileTheNpcIsThinkingIsAnsweredAfterwards()
    {
        var player = await SpawnPlayerAsync();
        var gate = _llm.Hold();
        await QueueAsync(_npc, player, RoomEventType.Speech, "chatter, first question?");
        Heartbeat(_npc);

        await QueueAsync(_npc, player, RoomEventType.Speech, "chatter, second question?");
        Heartbeat(_npc);
        Assert.Single(_llm.Prompts);

        gate.SetResult("\"First answer.\"");
        await WaitForAsync(() => OwnLines(_npc).Count > 0);
        await Task.Delay(50);
        Heartbeat(_npc);

        Assert.Equal(2, _llm.Calls);
        Assert.Contains("second question?", _llm.Prompts[1]);
    }

    [Fact]
    public async Task GoalPursuitWaitsWhileAPlayerIsTalking()
    {
        var thinker = await SpawnThinkerAsync();
        var player = await SpawnPlayerAsync();

        await QueueAsync(thinker, player, RoomEventType.Speech, "thinker, how are you?");
        Heartbeat(thinker);
        Heartbeat(thinker);

        Assert.DoesNotContain("[Autonomous drive/goal pursuit]", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task GoalPursuitDropsAReplyOvertakenByAPlayer()
    {
        var thinker = await SpawnThinkerAsync();
        var player = await SpawnPlayerAsync();
        var gate = _llm.Hold();
        Heartbeat(thinker);
        Assert.Contains("[Autonomous drive/goal pursuit]", Assert.Single(_llm.Prompts));

        await QueueAsync(thinker, player, RoomEventType.Speech, "thinker, how are you?");
        gate.SetResult("\"Back to my chores.\"");
        await Task.Delay(100);

        Assert.Empty(OwnLines(thinker));
    }

    [Fact]
    public async Task SayAndEmoteMarkupsAreCarriedOut()
    {
        await _world.State.NpcCommands.ExecuteLlmResponseAsync(
            _npc, "[cmd:emote waves] [cmd:say \"Good day to ye.\"]", canSpeak: true, canEmote: true);

        Assert.Equal(new[] { "You emote: waves", "You say: Good day to ye." }, OwnLines(_npc));
    }

    [Theory]
    [InlineData("A boat at the docks, ye say? Reckon I've not laid eyes on one since I was a lad.")]
    [InlineData("Aye, the frost came early.")]
    [InlineData("Reckon that goblin is still about.")]
    [InlineData("I've seen enough for one day.")]
    [InlineData("That field and I are old friends.")]
    public async Task WordsBetweenAsterisksAreSaid(string words)
    {
        await _world.State.NpcCommands.ExecuteLlmResponseAsync(_npc, $"*{words}*", canSpeak: true, canEmote: true);

        Assert.Equal(new[] { $"You say: {words}" }, OwnLines(_npc));
    }

    [Theory]
    [InlineData("scratches his head and frowns a little", "scratches his head and frowns a little")]
    [InlineData("looks at the well, wondering about the water.", "looks at the well, wondering about the water.")]
    [InlineData("I smile warmly", "smiles warmly")]
    public async Task ActionsBetweenAsterisksStayEmotes(string written, string shown)
    {
        await _world.State.NpcCommands.ExecuteLlmResponseAsync(_npc, $"*{written}*", canSpeak: true, canEmote: true);

        Assert.Equal(new[] { $"You emote: {shown}" }, OwnLines(_npc));
    }

    private sealed class FakeLlm : ILlmService
    {
        private TaskCompletionSource<string?>? _held;

        public List<string> Prompts { get; } = new();
        public int Calls => Prompts.Count;

        /// <summary>Keep the next call waiting until the returned source is completed.</summary>
        public TaskCompletionSource<string?> Hold() => _held = new TaskCompletionSource<string?>();

        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private Task<string?> Reply(string prompt)
        {
            Prompts.Add(prompt);
            var held = _held;
            _held = null;
            return held?.Task ?? Task.FromResult<string?>($"\"Reply number {Calls}.\"");
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Reply(userMessage);

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Reply(userMessage);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Reply(messages[^1].content);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Reply(messages[^1].content);

        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
