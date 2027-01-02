using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The keepers of Millbrook and the hollow: they answer with the model, and know only what is true.</summary>
public sealed class VillagerPromptTests : IAsyncLifetime
{
    private readonly RecordingLlm _llm = new();
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.State.LlmService = _llm;
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> SpawnAsync(string blueprint, string roomId = TestWorld.Hub)
    {
        _world.CopyFromRepo(blueprint);
        return await _world.SpawnAsync(blueprint, roomId);
    }

    private string PromptOf(string id) => ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(id)!).SystemPrompt;

    private void Heartbeat(string id) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(id)!).Heartbeat(_world.State.CreateContext(id));

    [Theory]
    [InlineData("npcs/shopkeeper.cs", "Barnaby Thimblewick")]
    [InlineData("npcs/blacksmith.cs", "Greta Ironhand")]
    [InlineData("npcs/postmaster.cs", "Cornelius Inksworth")]
    [InlineData("npcs/hollow_keeper.cs", "Maren")]
    public async Task TheyAnswerWhoeverSpeaksToThem(string blueprint, string name)
    {
        var npc = await SpawnAsync(blueprint);
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(player, "Alice");

        await ((ILlmNpc)_world.State.Objects!.Get<IMudObject>(npc)!).OnRoomEventAsync(
            new RoomEvent { Type = RoomEventType.Speech, ActorId = player, ActorName = "Alice", Message = "How are you today?" },
            _world.State.CreateContext(npc));
        Heartbeat(npc);
        await Task.Delay(200);

        Assert.Contains($"You are {name}", Assert.Single(_llm.SystemPrompts));
        Assert.Contains(_world.State.Messages.Drain(), m => m.FromId == npc && m.ToId == player && m.Content.Contains("Well enough."));
    }

    [Fact]
    public async Task BarnabyKnowsWhatHisSignSays()
    {
        const string storage = "Rooms/shop_storage.cs";
        foreach (var file in new[] { storage, "Items/shirt.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(storage, _world.State);
        await SpawnAsync("Items/shop_sign.cs");
        var barnaby = await SpawnAsync("npcs/shopkeeper.cs");
        Assert.Contains("(Out of stock)", PromptOf(barnaby));

        await _world.SpawnAsync("Items/shirt.cs", storage);

        Assert.Contains("shirt", PromptOf(barnaby));
        Assert.DoesNotContain("(Out of stock)", PromptOf(barnaby));
    }

    [Fact]
    public async Task GretaOffersOnlyWhatIsInHerStockroom()
    {
        const string storage = "Rooms/blacksmith_storage.cs";
        foreach (var file in new[] { storage, "Items/iron_sword.cs" })
            _world.CopyFromRepo(file);
        var greta = await SpawnAsync("npcs/blacksmith.cs");
        Assert.Contains("nothing finished for sale", PromptOf(greta));

        await _world.State.Objects!.LoadAsync<IRoom>(storage, _world.State);
        await _world.SpawnAsync("Items/iron_sword.cs", storage);

        Assert.Contains("nothing else: an iron sword.", PromptOf(greta));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MarenSpeaksOfTheGnawerOnlyWhenThereIsOne(bool adventure)
    {
        _world.State.AdventureEnabled = adventure;
        var maren = await SpawnAsync("npcs/hollow_keeper.cs");
        var npc = _world.State.Objects!.Get<IMudObject>(maren)!;
        var greeting = (string)npc.GetType().GetMethod("GetGreeting")!.Invoke(npc, new object?[] { null })!;

        Assert.Equal(adventure, PromptOf(maren).Contains("quest take gnawer"));
        Assert.Equal(adventure, greeting.Contains("quest take gnawer"));
    }

    /// <summary>Reading one's mail is only a turn to the counter: there is nothing for the model to react to or remember.</summary>
    [Fact]
    public async Task ATurnWithoutAWordIsNotAnEvent()
    {
        _world.Write("npcs/listener.cs", """
            using System.Threading.Tasks;
            using JitRealm.Mud;
            using JitRealm.Mud.AI;
            public sealed class Listener : LivingBase, ILlmNpc
            {
                public override string Name => "listener";
                public NpcCapabilities Capabilities => NpcCapabilities.Humanoid;
                public string SystemPrompt => "x";
                public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
                {
                    ctx.State.Set("heard", ctx.State.Get<int>("heard") + 1);
                    return Task.CompletedTask;
                }
            }
            """);
        var npc = await _world.SpawnAsync("npcs/listener.cs", TestWorld.Hub);
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(player, "Alice");
        void Publish(string template) => _world.State.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = TestWorld.Hub,
            Template = template,
            ActorId = player,
            TargetId = npc
        });
        int Heard() => _world.State.CreateContext(npc).State.Get<int>("heard");

        Publish("");
        Assert.Equal(0, Heard());
        Publish("$N $vnod to $T.");
        Assert.Equal(1, Heard());
    }

    private sealed class RecordingLlm : ILlmService
    {
        public List<string> SystemPrompts { get; } = new();
        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private Task<string?> Answer(string systemPrompt)
        {
            SystemPrompts.Add(systemPrompt);
            return Task.FromResult<string?>("\"Well enough.\"");
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Answer(systemPrompt);

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(systemPrompt);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Answer(systemPrompt);

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Answer(systemPrompt);

        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
