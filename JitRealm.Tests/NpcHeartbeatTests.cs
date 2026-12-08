using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Autonomous goal pursuit and key location wandering. The fake stores and LLM complete
/// synchronously, so everything has happened when Heartbeat returns.
/// </summary>
public sealed class NpcHeartbeatTests : IAsyncLifetime
{
    private readonly InMemoryNpcMemory _memory = new();
    private readonly FakeLlm _llm = new();
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("daemons/pathing_d.cs");
        _world.Write("npcs/seeker.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Seeker : LivingBase, ILlmNpc
            {
                public override string Name => "seeker";
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "You seek.";
                public System.Threading.Tasks.Task OnRoomEventAsync(RoomEvent e, IMudContext ctx) =>
                    System.Threading.Tasks.Task.CompletedTask;
            }
            """);
        _world.Write("npcs/patrol.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Patrol : LivingBase, IHasKeyLocations
            {
                public override string Name => "patrol";
                public override int WanderChance => 100;
                public IReadOnlyList<string> DefaultKeyLocations => new[] { "Entrance Hall" };
            }
            """);

        // Wandering needs a way out of the destination too
        _world.Write(TestWorld.Other, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Other : IndoorRoomBase
            {
                protected override string GetDefaultName() => "Entrance Hall";
                protected override string GetDefaultDescription() => "Another room.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
                    ["south"] = "Rooms/hub.cs"
                };
            }
            """);

        _world.State.LlmService = _llm;
        _world.State.MemorySystem = _memory.CreateSystem();
        await _world.State.Objects!.LoadAsync<IRoom>(TestWorld.Other, _world.State);
        await _world.State.LoadDaemonsAsync(_world.Root);
    }

    public async Task DisposeAsync()
    {
        await _world.State.MemorySystem!.DisposeAsync();
        _world.Dispose();
    }

    private void Heartbeat(string npcId) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npcId)!).Heartbeat(_world.State.CreateContext(npcId));

    private void AddGoal(string npcId, string type, string plan) =>
        _memory.Goals.Add(new NpcGoal(
            npcId, type, null, GoalPlan.FromSteps(plan).ToParams(), "active", GoalImportance.Default, DateTimeOffset.UtcNow));

    private string? RoomOf(string npcId) => _world.State.Containers.GetContainer(npcId);

    [Fact]
    public async Task Pursuit_DerivesAGoalFromTheTopNeedAndAsksForAPlan()
    {
        var npc = await _world.SpawnAsync("npcs/seeker.cs", TestWorld.Hub);
        _memory.Goals.Clear();
        _memory.Needs.Clear();
        _memory.Needs.Add(new NpcNeed(npc, "hunt", NeedLevel.Primary, JsonDocument.Parse("{}"), "active", DateTimeOffset.UtcNow));

        Heartbeat(npc);

        Assert.Equal("hunt", Assert.Single(_memory.Goals).GoalType);
        Assert.Contains("You have NO PLAN", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task Pursuit_WalksTowardANavigationStepWithoutTheLlm()
    {
        var npc = await _world.SpawnAsync("npcs/seeker.cs", TestWorld.Hub);
        AddGoal(npc, "travel", "go to entrance hall|rest");

        Heartbeat(npc);

        Assert.Equal(TestWorld.Other, RoomOf(npc));
        Assert.Empty(_llm.Prompts);
    }

    [Fact]
    public async Task Pursuit_AdvancesACompletedStepAndPromptsForTheNext()
    {
        var npc = await _world.SpawnAsync("npcs/seeker.cs", TestWorld.Hub);
        AddGoal(npc, "travel", "go to test hub|sing a song");

        Heartbeat(npc);

        Assert.Contains("Your current plan step is: \"sing a song\"", Assert.Single(_llm.Prompts));
    }

    [Fact]
    public async Task Pursuit_WhenHurtFollowsTheSurvivalDrive()
    {
        var npc = await _world.SpawnAsync("npcs/seeker.cs", TestWorld.Hub);
        _world.State.Objects!.GetStateStore(npc)!.Set("hp", 10);
        _memory.Goals.Clear();

        Heartbeat(npc);

        Assert.Contains("Current priority: drive: survive", Assert.Single(_llm.Prompts));
        Assert.Empty(_memory.Goals);
    }

    [Fact]
    public async Task Wander_WalksToAKeyLocationAndStaysThere()
    {
        var npc = await _world.SpawnAsync("npcs/patrol.cs", TestWorld.Hub);

        Heartbeat(npc);
        Assert.Equal(TestWorld.Other, RoomOf(npc));

        Heartbeat(npc);
        Assert.Equal(TestWorld.Other, RoomOf(npc));
        Assert.True(_world.State.Objects!.GetStateStore(npc)!.Get<long>("_wander_dwell_until") > 0);
    }

    private sealed class FakeLlm : ILlmService
    {
        public List<string> Prompts { get; } = new();

        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private Task<string?> Record(string prompt)
        {
            Prompts.Add(prompt);
            return Task.FromResult<string?>(null);
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) =>
            Record(userMessage);

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) =>
            Record(userMessage);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) =>
            Record(messages[^1].content);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) =>
            Record(messages[^1].content);

        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
            Task.FromResult<float[]?>(null);
    }
}
