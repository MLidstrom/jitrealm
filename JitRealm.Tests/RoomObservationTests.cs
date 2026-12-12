using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Combat;
using JitRealm.Mud.Commands.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What a player does in a room is told to the livings there, so that they can react.
/// </summary>
public sealed class RoomObservationTests : IAsyncLifetime
{
    private readonly FakeLlm _llm = new();
    private TestWorld _world = null!;
    private string _watcher = null!;
    private string _player = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");

        // Writes down everything it is told
        _world.Write("npcs/watcher.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Watcher : LivingBase, IRoomObserver
            {
                public override string Name => "watcher";
                protected override bool AutonomousGoalPursuitEnabled => false;
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx)
                {
                    ctx.State.Set("seen", (ctx.State.Get<string>("seen") ?? "") + e.Description + "\n");
                    return System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """);

        // Reacts to anything, at once
        _world.Write("npcs/nosy.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Nosy : LivingBase, ILlmNpc
            {
                public override string Name => "nosy";
                protected override bool AutonomousGoalPursuitEnabled => false;
                protected override double AmbientReactionChance => 1.0;
                protected override double AmbientReactionCooldownSeconds => 0;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You are nosy.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) => QueueLlmEvent(e, ctx);
            }
            """);

        _world.Write("npcs/shy.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Shy : LivingBase, ILlmNpc
            {
                public override string Name => "shy";
                protected override bool AutonomousGoalPursuitEnabled => false;
                protected override double AmbientReactionChance => 0;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You are shy.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) => QueueLlmEvent(e, ctx);
            }
            """);

        _world.Write("npcs/lily.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Lily : LivingBase, ILlmNpc
            {
                public override string Name => "young woman";
                public override System.Collections.Generic.IReadOnlyList<string> Aliases => new[] { "lily" };
                protected override bool AutonomousGoalPursuitEnabled => false;
                protected override double AmbientReactionChance => 0;
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You are Lily.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) => QueueLlmEvent(e, ctx);
            }
            """);

        _world.State.LlmService = _llm;
        _watcher = await _world.SpawnAsync("npcs/watcher.cs", TestWorld.Hub);
        _player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private string Seen(string npc = null!) =>
        _world.State.Objects!.GetStateStore(npc ?? _watcher)!.Get<string>("seen") ?? "";

    private void Heartbeat(string npcId) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npcId)!).Heartbeat(_world.State.CreateContext(npcId));

    [Fact]
    public async Task ASocialEmoteReachesTheLivingsInTheRoom()
    {
        await _world.RunAsync(new SmileCommand(), _player, "smile");

        Assert.Contains("Tester smiles", Seen());
    }

    [Theory]
    [InlineData("look", new string[0], "looks around.")]
    [InlineData("look", new[] { "around" }, "looks around.")]
    [InlineData("look", new[] { "at", "the", "sword" }, "looks at the sword.")]
    [InlineData("look", new[] { "sword" }, "looks at sword.")]
    [InlineData("eat", new[] { "bread" }, "eats bread.")]
    [InlineData("equip", new[] { "sword" }, "equips sword.")]
    [InlineData("whisper", new[] { "alice", "a", "secret" }, "whispers something to alice.")]
    public void ThingsAPlayerDoesAreSeen(string command, string[] args, string expected) =>
        Assert.Equal(expected, ObservedActions.Describe(command, args));

    [Theory]
    [InlineData("save")]
    [InlineData("load")]
    [InlineData("goto")]
    [InlineData("score")]
    [InlineData("who")]
    [InlineData("help")]
    [InlineData("time")]
    [InlineData("colors")]
    [InlineData("password")]
    [InlineData("say")]
    [InlineData("go")]
    public void CommandsOutsideTheGameWorldAndOnesThatAlreadyTellTheRoomAreNotAnnouncedAgain(string command) =>
        Assert.Null(ObservedActions.Describe(command, new[] { "x" }));

    [Fact]
    public async Task ACommandAimedAtSomethingThatIsNotThereIsNotSeen()
    {
        var look = new JitRealm.Mud.Commands.Navigation.LookCommand();
        var context = _world.CommandContextFor(_player);

        await ObservedActions.AnnounceAsync(context, look, new[] { "dragon" });
        await ObservedActions.AnnounceAsync(context, look, new[] { "around" });

        Assert.DoesNotContain("dragon", Seen());
        Assert.Contains("looks around.", Seen());
    }

    [Fact]
    public void ALocalCommandBecomesAnEmote()
    {
        Assert.Equal("buys bread.", ObservedActions.DescribeLocal("buy", new[] { "bread" }));
        Assert.Equal("studies the bounties.", ObservedActions.DescribeLocal("quest", Array.Empty<string>()));
    }

    [Fact]
    public async Task StartingAFightIsSeenByEveryoneThere()
    {
        await _world.SpawnLivingAsync();

        await _world.RunAsync(new KillCommand(), _player, "kill dummy");

        Assert.Contains("attacks", Seen());
    }

    [Fact]
    public async Task ADeathIsSeenByEveryoneThere()
    {
        var victim = await _world.SpawnLivingAsync();

        CombatRewards.HandleDeath(_world.State, _world.State.Clock, _player, victim, TestWorld.Hub);
        await Task.Delay(100);

        Assert.Contains("has died", Seen());
    }

    [Fact]
    public async Task ANosyNpcReactsToWhatAPlayerDoesAndAShyOneDoesNot()
    {
        var nosy = await _world.SpawnAsync("npcs/nosy.cs", TestWorld.Hub);
        var shy = await _world.SpawnAsync("npcs/shy.cs", TestWorld.Hub);

        await _world.RunAsync(new SmileCommand(), _player, "smile");
        Heartbeat(nosy);
        Heartbeat(shy);

        Assert.Equal(1, _llm.Calls);
        Assert.Contains("smiles", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task AnEmoteThatNamesANpcMustBeReactedTo()
    {
        var lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);

        await _world.RunAsync(new EmoteCommand(), _player, "emote pats Lily on the shoulder.");
        Heartbeat(lily);

        var prompt = Assert.Single(_llm.Prompts);
        Assert.Contains("pats you on the shoulder", prompt);
        Assert.Contains("MUST react", prompt);
    }

    private sealed class FakeLlm : ILlmService
    {
        public List<string> Prompts { get; } = new();
        public int Calls => Prompts.Count;
        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private Task<string?> Answer(string prompt)
        {
            Prompts.Add(prompt);
            return Task.FromResult<string?>("*nods slowly*");
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Answer(userMessage);
        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(userMessage);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Answer(messages[^1].content);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(messages[^1].content);
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
