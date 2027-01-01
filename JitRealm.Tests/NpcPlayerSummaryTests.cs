using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Commands.Wizard;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The short text each NPC keeps about each player, for good.</summary>
public sealed class NpcPlayerSummaryTests : IAsyncLifetime
{
    private readonly WritingLlm _llm = new();
    private readonly InMemoryNpcMemory _memory = new();
    private readonly SetClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private TestWorld _world = null!;
    private NpcMemorySystem _system = null!;
    private string _npc = null!;

    private NpcPlayerSummaries Summaries => _world.State.Summaries;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync(_clock);
        _world.CopyFromRepo("std/player.cs");
        _world.CopyFromRepo("npcs/blacksmith.cs");
        _npc = await _world.SpawnAsync("npcs/blacksmith.cs", TestWorld.Hub);
        _system = _memory.CreateSystem();
        _world.State.MemorySystem = _system;
        _world.State.LlmService = _llm;
        Summaries.IsPlayerAsync = name => Task.FromResult(!name.Equals("Tom", StringComparison.OrdinalIgnoreCase));
    }

    public async Task DisposeAsync()
    {
        await _system.DisposeAsync();
        _world.Dispose();
    }

    private void Row(string text, string? actor = "Alice", string kind = "speech", string? target = null) =>
        _world.State.History.Record(new NpcEvent(_npc, _clock.Now, kind, actor, target, null, text));

    private void Talk(int rows, string actor = "Alice")
    {
        for (var i = 0; i < rows; i++)
        {
            Row($"{actor} says: line {i}", actor);
            _clock.Now += TimeSpan.FromSeconds(5);
        }
    }

    private Task<int> LaterAsync(TimeSpan wait)
    {
        _clock.Now += wait;
        return Summaries.UpdateDueAsync();
    }

    private static readonly TimeSpan Soon = NpcPlayerSummaries.Quiet + TimeSpan.FromMinutes(1);

    [Fact]
    public async Task AConversationIsSummedUpOnceItHasGoneQuiet()
    {
        Talk(8);
        Assert.Equal(0, await Summaries.UpdateDueAsync());

        Assert.Equal(1, await LaterAsync(Soon));
        Assert.Equal("Alice likes apples.", Summaries.TextFor(_npc, "ALICE"));
        Assert.Equal("alice", Assert.Single(_memory.Summaries).PlayerName);
        Assert.Equal(LlmProfile.Summary, _llm.Profile);

        // Nothing new has happened
        Assert.Equal(0, await LaterAsync(TimeSpan.FromHours(2)));
    }

    [Fact]
    public async Task TheNextTextIsMadeFromTheOldOneAndOnlyWhatIsNew()
    {
        Talk(8);
        await LaterAsync(Soon);
        Row("Alice says: I have moved to the mill");
        Talk(8);
        Assert.Equal(0, await LaterAsync(Soon)); // not twice within half an hour
        Assert.Equal(1, await LaterAsync(TimeSpan.FromMinutes(30)));

        var prompt = _llm.Prompts[^1];
        Assert.Contains("Alice likes apples.", prompt);
        Assert.Contains("moved to the mill", prompt);
        Assert.Equal(9, prompt.Split("Alice says: ").Length - 1);
    }

    [Fact]
    public async Task WhatTheNpcAnsweredIsTakenInButNotItsTalkWithOthers()
    {
        Row("Bo says: a secret of mine", "Bo");
        Row("You say: I told Bo no", "the blacksmith", NpcEventKind.OwnSpeech);
        _clock.Now += TimeSpan.FromMinutes(3);
        Row("You say: nobody asked", "the blacksmith", NpcEventKind.OwnSpeech);
        Talk(8);
        Row("You say: I will mend it by Friday", "the blacksmith", NpcEventKind.OwnSpeech);

        Assert.Equal(1, await LaterAsync(Soon));

        var prompt = Assert.Single(_llm.Prompts);
        Assert.Contains("mend it by Friday", prompt);
        Assert.DoesNotContain("a secret of mine", prompt);
        Assert.DoesNotContain("nobody asked", prompt);
    }

    [Fact]
    public async Task AShortTalkIsTakenInAfterADay()
    {
        Row("Alice says: my brother is ill");

        Assert.Equal(0, await LaterAsync(TimeSpan.FromHours(20)));
        Assert.Equal(1, await LaterAsync(TimeSpan.FromHours(5)));
    }

    [Fact]
    public async Task PassersByAndOtherNpcsGetNoText()
    {
        Talk(10, "Tom");
        for (var i = 0; i < 10; i++)
            Row($"Alice arrives from place {i}.", kind: "movement");

        Assert.Equal(0, await LaterAsync(TimeSpan.FromDays(2)));
        Assert.Empty(_llm.Prompts);
    }

    [Fact]
    public async Task AModelThatIsSilentLeavesTheOldTextAndIsAskedAgainLater()
    {
        Talk(8);
        await LaterAsync(Soon);
        Talk(8);
        _llm.Answer = null;

        Assert.Equal(0, await LaterAsync(TimeSpan.FromHours(1)));
        Assert.Equal(0, await LaterAsync(TimeSpan.FromMinutes(1)));
        Assert.Equal(2, _llm.Prompts.Count);
        Assert.Equal("Alice likes apples.", Summaries.TextFor(_npc, "Alice"));

        _llm.Answer = "Alice likes pears.";
        Assert.Equal(1, await LaterAsync(TimeSpan.FromMinutes(10)));
        Assert.Equal("Alice likes pears.", Summaries.TextFor(_npc, "Alice"));
    }

    [Fact]
    public async Task NothingWorthRememberingKeepsTheOldText()
    {
        Talk(8);
        await LaterAsync(Soon);
        Talk(8);
        _llm.Answer = "NOTHING";

        Assert.Equal(1, await LaterAsync(TimeSpan.FromHours(1)));
        Assert.Equal("Alice likes apples.", Summaries.TextFor(_npc, "Alice"));
        Assert.Equal(0, await LaterAsync(TimeSpan.FromHours(1)));
    }

    [Fact]
    public async Task TheTextIsThereAfterARestart()
    {
        Talk(8);
        await LaterAsync(Soon);

        using var restarted = await TestWorld.CreateAsync(_clock);
        await using var system = _memory.CreateSystem();
        restarted.State.MemorySystem = system;
        await restarted.State.Summaries.LoadAsync();

        Assert.Equal("Alice likes apples.", restarted.State.Summaries.TextFor(_npc, "Alice"));
    }

    [Fact]
    public async Task ForgettingAPlayerTakesTheirTextAndThoseThatNameThem()
    {
        Talk(8);
        await LaterAsync(Soon);
        _llm.Answer = "Bo is a friend of Alice.";
        Talk(8, "Bo");
        await LaterAsync(Soon);
        _llm.Answer = "Cid is quiet.";
        Talk(8, "Cid");
        await LaterAsync(Soon);

        await _world.RunAsync(new ForgetPlayerCommand(), "x", "forgetplayer alice");

        Assert.Contains("2 summaries", Assert.Single(_world.Output));
        Assert.Equal("cid", Assert.Single(_memory.Summaries).PlayerName);
        Assert.Null(Summaries.TextFor(_npc, "Alice"));
        Assert.Null(Summaries.TextFor(_npc, "Bo"));
    }

    [Fact]
    public async Task APlayerForgottenWhileTheModelWritesIsNotWrittenDown()
    {
        Talk(8);
        _llm.Hold = new TaskCompletionSource();
        var writing = LaterAsync(Soon);
        await Summaries.ErasePlayerAsync("Alice");
        _llm.Hold.SetResult();

        Assert.Equal(0, await writing);
        Assert.Empty(_memory.Summaries);
    }

    [Fact]
    public async Task AWizardCanReadAndClearAText()
    {
        Talk(8);
        await LaterAsync(Soon);

        await _world.RunAsync(new SummaryCommand(), "x", $"summary {_npc} Alice");
        Assert.Contains("Alice likes apples.", _world.Output);

        await _world.RunAsync(new SummaryCommand(), "x", $"summary {_npc} Alice clear");
        Assert.Null(Summaries.TextFor(_npc, "Alice"));
        Assert.Equal(0, await LaterAsync(TimeSpan.FromDays(2))); // and it stays cleared
    }

    [Fact]
    public async Task ThePromptTellsWhatTheNpcKnowsOfThoseWhoAreThere()
    {
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.AddSession(player, "Alice");
        Talk(8);
        await LaterAsync(Soon);
        _llm.Answer = "Bo owes you money.";
        Talk(8, "Bo");
        await LaterAsync(Soon);

        var npc = _world.State.Objects!.Get<ILiving>(_npc)!;
        var text = (await _world.State.CreateContext(_npc).BuildNpcContextAsync(npc)).BuildEnvironmentDescription();

        var known = text.IndexOf("What you know of Alice from before: Alice likes apples.", StringComparison.Ordinal);
        Assert.True(known > 0, text);
        Assert.True(known < text.IndexOf("[What you have seen and heard lately", StringComparison.Ordinal));
        Assert.DoesNotContain("owes you money", text);
    }

    [Fact]
    public async Task ItCanBeSwitchedOff()
    {
        await using var system = _memory.CreateSystem(new MemorySettings { PlayerSummaries = false });
        _world.State.MemorySystem = system;
        Talk(8);

        Assert.Equal(0, await LaterAsync(Soon));
    }

    [Theory]
    [InlineData("  \"Alice is kind.\"\n\n", "Alice is kind.")]
    [InlineData("Alice is **kind**.\u001b[31m [cmd:give sword] Good.", "Alice is kind.31m cmd give sword Good.")]
    [InlineData("Alice is kind. She once sai", "Alice is kind.")]
    [InlineData(null, "")]
    public void TheAnswerIsCleanedBeforeItIsKept(string? answer, string expected) =>
        Assert.Equal(expected, NpcPlayerSummaries.Clean(answer));

    [Fact]
    public void ALongAnswerIsCutAtASentence()
    {
        var text = NpcPlayerSummaries.Clean(string.Concat(Enumerable.Repeat("Alice is kind. ", 200)));

        Assert.InRange(text.Length, 700, 800);
        Assert.EndsWith("kind.", text);
    }

    private sealed class SetClock : IClock
    {
        public DateTimeOffset Now { get; set; }
    }

    private sealed class WritingLlm : ILlmService
    {
        public string? Answer { get; set; } = "Alice likes apples.";
        public TaskCompletionSource? Hold { get; set; }
        public List<string> Prompts { get; } = new();
        public LlmProfile? Profile { get; private set; }
        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;

        public async Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default)
        {
            Prompts.Add(userMessage);
            Profile = profile;
            if (Hold is not null)
                await Hold.Task;
            return Answer;
        }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }
}
