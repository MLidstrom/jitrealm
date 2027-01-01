using System.Text.Json;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;

namespace JitRealm.Tests;

/// <summary>
/// Goals, needs and history rows kept in lists; the other memory stores are always empty.
/// </summary>
internal class InMemoryNpcMemory :
    INpcMemoryStore, IWorldKnowledgeBase, INpcGoalStore, INpcNeedStore, INpcEventStore, INpcSummaryStore
{
    public List<NpcGoal> Goals { get; } = new();
    public List<NpcNeed> Needs { get; } = new();
    public List<NpcEvent> Events { get; } = new();
    public List<NpcPlayerSummary> Summaries { get; } = new();

    /// <summary>Completes with the limit when the memory system trims.</summary>
    public TaskCompletionSource<int> Trimmed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public NpcMemorySystem CreateSystem(MemorySettings? settings = null) =>
        NpcMemorySystem.WithStores(this, this, this, this, this, this, settings);

    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);

    public Task<int> TrimPerNpcAsync(int maxPerNpc, CancellationToken cancellationToken = default)
    {
        Trimmed.TrySetResult(maxPerNpc);
        return Task.FromResult(0);
    }

    private IEnumerable<NpcGoal> GoalsFor(string npcId) =>
        Goals.Where(g => g.NpcId == npcId).OrderBy(g => g.Importance).ThenByDescending(g => g.UpdatedAt).ThenBy(g => g.GoalType, StringComparer.Ordinal);

    // === goals ===

    public Task UpsertAsync(NpcGoal goal, CancellationToken cancellationToken = default)
    {
        Goals.RemoveAll(g => g.NpcId == goal.NpcId && g.GoalType == goal.GoalType);
        Goals.Add(goal);
        return Task.CompletedTask;
    }

    Task<NpcGoal?> INpcGoalStore.GetAsync(string npcId, CancellationToken cancellationToken) =>
        Task.FromResult(GoalsFor(npcId).FirstOrDefault());

    Task<IReadOnlyList<NpcGoal>> INpcGoalStore.GetAllAsync(string npcId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NpcGoal>>(GoalsFor(npcId).ToList());

    public Task UpdateParamsAsync(string npcId, string goalType, JsonElement newParams, CancellationToken cancellationToken = default)
    {
        var index = Goals.FindIndex(g => g.NpcId == npcId && g.GoalType == goalType);
        if (index >= 0)
            Goals[index] = Goals[index] with { Params = newParams };
        return Task.CompletedTask;
    }

    public Task<JsonElement?> ModifyParamsAsync(
        string npcId, string goalType, Func<JsonElement, JsonElement?> modify, CancellationToken cancellationToken = default)
    {
        var index = Goals.FindIndex(g => g.NpcId == npcId && g.GoalType == goalType);
        if (index < 0)
            return Task.FromResult<JsonElement?>(null);

        var changed = modify(Goals[index].Params);
        if (changed is { } newParams)
            Goals[index] = Goals[index] with { Params = newParams };
        return Task.FromResult(changed);
    }

    Task INpcGoalStore.ClearAsync(string npcId, string goalType, CancellationToken cancellationToken)
    {
        Goals.RemoveAll(g => g.NpcId == npcId && g.GoalType == goalType);
        return Task.CompletedTask;
    }

    public Task ClearAllAsync(string npcId, bool preserveSurvival = true, CancellationToken cancellationToken = default)
    {
        Goals.RemoveAll(g => g.NpcId == npcId && !(preserveSurvival && g.GoalType == "survive"));
        return Task.CompletedTask;
    }

    // === needs ===

    public Task UpsertAsync(NpcNeed need, CancellationToken cancellationToken = default)
    {
        Needs.RemoveAll(n => n.NpcId == need.NpcId && n.NeedType == need.NeedType);
        Needs.Add(need);
        return Task.CompletedTask;
    }

    Task<IReadOnlyList<NpcNeed>> INpcNeedStore.GetAllAsync(string npcId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NpcNeed>>(Needs.Where(n => n.NpcId == npcId).OrderBy(n => n.Level).ThenBy(n => n.NeedType, StringComparer.Ordinal).ToList());

    Task INpcNeedStore.ClearAsync(string npcId, string needType, CancellationToken cancellationToken)
    {
        Needs.RemoveAll(n => n.NpcId == npcId && n.NeedType == needType);
        return Task.CompletedTask;
    }

    // === memories and knowledge base ===

    public virtual Task AddAsync(NpcMemoryWrite write, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<IReadOnlyList<NpcMemory>> RecallAsync(NpcMemoryRecallQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NpcMemory>>(Array.Empty<NpcMemory>());

    public Task UpsertAsync(WorldKbEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<WorldKbEntry?> IWorldKnowledgeBase.GetAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult<WorldKbEntry?>(null);

    public Task<IReadOnlyList<WorldKbEntry>> SearchByTagsAsync(IReadOnlyList<string> tags, int topK, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WorldKbEntry>>(Array.Empty<WorldKbEntry>());

    public Task<IReadOnlyList<WorldKbEntry>> SearchAsync(WorldKbSearchQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WorldKbEntry>>(Array.Empty<WorldKbEntry>());

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;

    // === summaries ===

    public Task<IReadOnlyList<NpcPlayerSummary>> LoadSummariesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NpcPlayerSummary>>(Summaries.ToList());

    public Task UpsertAsync(NpcPlayerSummary summary, CancellationToken cancellationToken = default)
    {
        Summaries.RemoveAll(s => s.NpcId == summary.NpcId && s.PlayerName == summary.PlayerName);
        Summaries.Add(summary);
        return Task.CompletedTask;
    }

    public Task<int> EraseSummariesAsync(string playerName, CancellationToken cancellationToken = default)
    {
        var mention = NpcHistory.NameMention(playerName);
        return Task.FromResult(Summaries.RemoveAll(s =>
            s.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase) || mention.IsMatch(s.Text)));
    }

    // === history ===

    public virtual Task AddAsync(NpcEvent entry, CancellationToken cancellationToken = default)
    {
        lock (Events)
            Events.Add(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<NpcEvent>> LoadRecentAsync(int perNpc, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        lock (Events)
            return Task.FromResult<IReadOnlyList<NpcEvent>>(Events
                .Where(e => e.OccurredAt >= since)
                .GroupBy(e => e.NpcId)
                .SelectMany(g => g.OrderBy(e => e.OccurredAt).TakeLast(perNpc))
                .ToList());
    }

    public Task<int> PurgeAsync(DateTimeOffset olderThan, int maxPerNpc, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> ErasePlayerAsync(string playerName, CancellationToken cancellationToken = default)
    {
        var mention = NpcHistory.NameMention(playerName);
        lock (Events)
            return Task.FromResult(Events.RemoveAll(e => NpcHistory.IsAbout(e, playerName, mention)));
    }
}
