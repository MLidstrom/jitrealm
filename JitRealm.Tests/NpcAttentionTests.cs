using System.Reflection;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// A living does things of its own accord (gestures, whispers) only for someone who has shown interest:
/// one opening bid for newcomers, then only while a player has turned to it. Plan:
/// docs/plan_npc_attention_2026-12-20.md.
/// </summary>
public sealed class NpcAttentionTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _keeper = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("npcs/innkeeper.cs");
        _world.CopyFromRepo("npcs/lily.cs");
        _world.State.LlmService = new QuietLlm();
        _keeper = await _world.SpawnAsync("npcs/innkeeper.cs", TestWorld.Hub);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private async Task<string> SpawnPlayerAsync(string name = "Alice")
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private static FieldInfo Field(object o, string name)
    {
        for (var t = o.GetType(); t is not null; t = t.BaseType)
            if (t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) is { } f) return f;
        throw new InvalidOperationException(name);
    }

    private void Backdate(string npc, string field, double seconds)
    {
        var o = _world.State.Objects!.Get<IMudObject>(npc)!;
        Field(o, field).SetValue(o, DateTime.UtcNow.AddSeconds(-seconds));
    }

    /// <summary>Lets the keeper try to emote many times, each time 31 seconds after the last. Returns how many gestures it made.</summary>
    private int Gestures(string npc, int rounds = 10)
    {
        _world.State.Messages.Drain();
        var count = 0;
        for (var round = 0; round < rounds; round++)
        {
            Backdate(npc, "_lastAmbientEmoteAt", 31);
            for (var i = 0; i < 300; i++)
                ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npc)!).Heartbeat(_world.State.CreateContext(npc));
            // Every player there gets each gesture: the most any one of them got is the number of gestures
            var seen = _world.State.Messages.Drain().Where(m => m.Type == MessageType.Notice && m.ToId is not null && m.FromId == npc).ToList();
            count += seen.Count == 0 ? 0 : seen.GroupBy(m => m.ToId).Max(g => g.Count());
        }
        return count;
    }

    // What a player does that is aimed at the living, as the perception channel carries it
    private void LookAt(string player, string npc) =>
        _world.State.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = TestWorld.Hub,
            Template = "$N $vlook at $t.",
            ActorId = player,
            TargetId = npc
        });

    [Fact]
    public async Task ANewcomerGetsOneGestureAndThenSilence()
    {
        await SpawnPlayerAsync();

        Assert.Equal(1, Gestures(_keeper));
        Assert.Equal(0, Gestures(_keeper));
    }

    [Fact]
    public async Task ThePlayerTurningToTheLivingBringsTheGesturesBack()
    {
        var player = await SpawnPlayerAsync();
        Gestures(_keeper);
        Assert.Equal(0, Gestures(_keeper, 3));

        LookAt(player, _keeper);

        Assert.True(Gestures(_keeper, 3) >= 1);
    }

    [Fact]
    public async Task AttentionFadesAfterThreeMinutes()
    {
        var player = await SpawnPlayerAsync();
        Gestures(_keeper);
        LookAt(player, _keeper);
        Assert.True(Gestures(_keeper, 3) >= 1);

        Backdate(_keeper, "_lastAttentionAt", 181);

        Assert.Equal(0, Gestures(_keeper, 3));
    }

    [Fact]
    public async Task SomeoneElseDoingThingsIsNotAttention()
    {
        var alice = await SpawnPlayerAsync();
        var bob = await SpawnPlayerAsync("Bob");
        Gestures(_keeper);

        // Alice looks at Bob; the keeper is not part of it
        LookAt(alice, bob);

        Assert.Equal(0, Gestures(_keeper, 3));
    }

    [Fact]
    public async Task AnAwayOrSleepingPlayerIsNoAudience()
    {
        var away = await SpawnPlayerAsync();
        _world.State.Objects!.GetStateStore(away)!.Set("afk_since", DateTime.UtcNow.Ticks);
        Assert.Equal(0, Gestures(_keeper, 3));

        var asleep = await SpawnPlayerAsync("Bob");
        var store = _world.State.Objects.GetStateStore(asleep)!;
        store.Set("posture", "asleep");
        store.Set("posture_room", TestWorld.Hub);
        Assert.Equal(0, Gestures(_keeper, 3));

        // The one who wakes is a newcomer to the living again, after having been no audience
        store.Remove("posture");
        Assert.Equal(1, Gestures(_keeper, 3));
    }

    [Fact]
    public async Task ANewPlayerGetsAnOpeningBidEvenWhenTheFirstWasIgnored()
    {
        await SpawnPlayerAsync();
        Assert.Equal(1, Gestures(_keeper));
        Assert.Equal(0, Gestures(_keeper, 3));

        await SpawnPlayerAsync("Bob");

        Assert.Equal(1, Gestures(_keeper, 3));
    }

    [Fact]
    public async Task LilyWhispersOnlyToThoseWhoHaveTurnedToHer()
    {
        var player = await SpawnPlayerAsync();
        var lily = await _world.SpawnAsync("npcs/lily.cs", TestWorld.Hub);
        _world.State.Objects!.GetStateStore(lily)!.Set("hp", 100);
        var npc = _world.State.Objects.Get<IMudObject>(lily)!;
        var whisper = npc.GetType().GetMethod("TryWhisperToPlayer", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // The opening bid is used up on a gesture; after that she keeps her whispers to herself
        npc.GetType().GetMethod("TryAmbientEmote", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(npc, new object[] { _world.State.CreateContext(lily) });
        await Task.Delay(150);
        _world.State.Messages.Drain();
        // Her own three seconds between model calls must not be what holds the whisper back
        Backdate(lily, "_lastLlmResponseTime", 10);
        whisper.Invoke(npc, new object[] { _world.State.CreateContext(lily) });
        await Task.Delay(150);
        Assert.DoesNotContain(_world.State.Messages.Drain(), m => m.Content.Contains("whispers to you"));

        // Spoken to, she may
        Backdate(lily, "_lastLlmResponseTime", 10);
        LookAt(player, lily);
        // Looking at her also queues a reaction, which comes before any whisper: here it is let go
        Field(npc, "_pendingLlmEvent").SetValue(npc, null);
        whisper.Invoke(npc, new object[] { _world.State.CreateContext(lily) });
        await Task.Delay(150);
        Assert.Contains(_world.State.Messages.Drain(), m => m.Content.Contains("whispers to you"));
    }

    private sealed class QuietLlm : ILlmService
    {
        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        private static Task<string?> Answer() => Task.FromResult<string?>("glances about.");

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Answer();

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Answer();

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Answer();

        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Answer();

        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
