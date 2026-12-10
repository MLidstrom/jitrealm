using System.Text.Json;
using JitRealm.Mud.AI;
using Npgsql;
using Pgvector;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The stores against a real database. Each test uses ids of its own, so they can share it.
/// </summary>
public sealed class PostgresStoreTests(PostgresFixture database) : IClassFixture<PostgresFixture>
{
    private static string NewNpc() => $"npcs/{Guid.NewGuid():N}.cs#000001";

    private static Vector Embedding(float first) =>
        new(Enumerable.Range(0, PostgresFixture.Dimensions).Select(i => i == 0 ? first : 1f).ToArray());

    private static NpcMemoryWrite Memory(string npc, string content, DateTimeOffset? expiresAt = null, Vector? embedding = null) =>
        new(Guid.NewGuid(), npc, "alice", "Rooms/hub.cs", null, "conversation", 30, ["greeting"], content, expiresAt, embedding);

    private PostgresNpcMemoryStore MemoryStore() => new(database.DataSource, database.Settings, true);

    private Task<IReadOnlyList<NpcMemory>> RecallAsync(string npc, Vector? query = null) =>
        MemoryStore().RecallAsync(new NpcMemoryRecallQuery(npc, null, [], 10, 100, query));

    private static NpcGoal Goal(string npc, string type, int importance = GoalImportance.Default) =>
        new(npc, type, null, JsonDocument.Parse("""{"steps":1}"""), "active", importance, DateTimeOffset.UtcNow);

    [PostgresFact]
    public async Task TheSchemaCanBeAppliedAgain()
    {
        var pgvector = await PostgresMemorySchema.EnsureAsync(database.DataSource, database.Settings, CancellationToken.None);

        Assert.True(pgvector);
    }

    [PostgresFact]
    public async Task AMemoryIsReadBackAndAnExpiredOneIsNot()
    {
        var npc = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "kept"));
        await MemoryStore().AddAsync(Memory(npc, "gone", expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1)));

        var memory = Assert.Single(await RecallAsync(npc));

        Assert.Equal("kept", memory.Content);
        Assert.Equal("alice", memory.SubjectPlayer);
        Assert.Equal(["greeting"], memory.Tags);
    }

    [PostgresFact]
    public async Task MemoriesWithEmbeddingsAreRankedBySimilarity()
    {
        var npc = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "far", embedding: Embedding(-9)));
        await MemoryStore().AddAsync(Memory(npc, "near", embedding: Embedding(9)));

        var recalled = await RecallAsync(npc, Embedding(9));

        Assert.Equal("near", recalled[0].Content);
    }

    [PostgresFact]
    public async Task WorkingMemoryReturnsOnlyLiveEntriesAndCanBeCleared()
    {
        var npc = NewNpc();
        var store = new PostgresNpcWorkingMemoryStore(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        await store.AddAsync(new NpcWorkingMemoryEntry(npc, "action", "live", null, null, now, now.AddMinutes(10)));
        await store.AddAsync(new NpcWorkingMemoryEntry(npc, "action", "expired", null, null, now, now.AddMinutes(-1)));

        Assert.Equal("live", Assert.Single(await store.GetRecentAsync(npc)).Content);

        await store.ClearAsync(npc);
        Assert.Empty(await store.GetRecentAsync(npc));
    }

    [PostgresFact]
    public async Task GoalsComeInOrderOfImportanceAndCanBeChangedAndCleared()
    {
        var npc = NewNpc();
        var store = new PostgresNpcGoalStore(database.DataSource);
        await store.UpsertAsync(Goal(npc, "patrol", GoalImportance.Background));
        await store.UpsertAsync(Goal(npc, "fight", GoalImportance.Combat));
        await store.UpdateParamsAsync(npc, "fight", JsonDocument.Parse("""{"steps":2}"""));

        var goals = await store.GetAllAsync(npc);

        Assert.Equal(["fight", "patrol"], goals.Select(g => g.GoalType));
        Assert.Equal(2, goals[0].Params.RootElement.GetProperty("steps").GetInt32());

        await store.ClearAsync(npc, "fight");
        Assert.Equal("patrol", (await store.GetAsync(npc))!.GoalType);
    }

    [PostgresFact]
    public async Task ANeedIsReplacedByItsTypeAndCanBeCleared()
    {
        var npc = NewNpc();
        var store = new PostgresNpcNeedStore(database.DataSource);
        var need = new NpcNeed(npc, "hunt", NeedLevel.Primary, JsonDocument.Parse("{}"), "active", DateTimeOffset.UtcNow);
        await store.UpsertAsync(need);
        await store.UpsertAsync(need with { Level = NeedLevel.Secondary });

        Assert.Equal(NeedLevel.Secondary, Assert.Single(await store.GetAllAsync(npc)).Level);

        await store.ClearAsync(npc, "hunt");
        Assert.Empty(await store.GetAllAsync(npc));
    }

    [PostgresFact]
    public async Task AWorldFactCanBeStoredFoundByTagAndDeleted()
    {
        var key = $"place:{Guid.NewGuid():N}";
        var tag = Guid.NewGuid().ToString("N");
        var store = new PostgresWorldKnowledgeBase(database.DataSource, true, null);
        await store.UpsertAsync(new WorldKbEntry(key, JsonDocument.Parse("""{"north":"inn"}"""), [tag], "public", DateTimeOffset.UtcNow));

        var read = await store.GetAsync(key);

        Assert.Equal("inn", read!.Value.RootElement.GetProperty("north").GetString());
        Assert.Equal(key, Assert.Single(await store.SearchByTagsAsync([tag], 5)).Key);

        await store.DeleteAsync(key);
        Assert.Null(await store.GetAsync(key));
    }
}
