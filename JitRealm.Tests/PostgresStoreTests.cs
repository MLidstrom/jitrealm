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

    private static NpcMemoryWrite Memory(string npc, string content, DateTimeOffset? expiresAt = null, Vector? embedding = null, int importance = 30) =>
        new(Guid.NewGuid(), npc, "alice", "Rooms/hub.cs", null, "conversation", importance, ["greeting"], content, expiresAt, embedding);

    private PostgresNpcMemoryStore MemoryStore() => new(database.DataSource, database.Settings, true);

    private Task<IReadOnlyList<NpcMemory>> RecallAsync(string npc, Vector? query = null) =>
        MemoryStore().RecallAsync(new NpcMemoryRecallQuery(npc, null, [], 10, 100, query));

    private static NpcGoal Goal(string npc, string type, int importance = GoalImportance.Default) =>
        new(npc, type, null, JsonElement.Parse("""{"steps":1}"""), "active", importance, DateTimeOffset.UtcNow);

    [PostgresFact]
    public async Task ChangesToTheSameGoalAtTheSameTimeAreAllKept()
    {
        var npc = NewNpc();
        var goals = new PostgresNpcGoalStore(database.DataSource);
        await goals.UpsertAsync(Goal(npc, "count") with { Params = JsonElement.Parse("""{"n":0}""") });

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => goals.ModifyParamsAsync(npc, "count", current =>
            JsonElement.Parse($$"""{"n":{{current.GetProperty("n").GetInt32() + 1}}}"""))));

        var goal = Assert.Single(await goals.GetAllAsync(npc));
        Assert.Equal(20, goal.Params.GetProperty("n").GetInt32());
    }

    [PostgresFact]
    public async Task ChangingAGoalThatIsNotThereOrReturningNothingChangesNothing()
    {
        var npc = NewNpc();
        var goals = new PostgresNpcGoalStore(database.DataSource);
        await goals.UpsertAsync(Goal(npc, "keep"));

        Assert.Null(await goals.ModifyParamsAsync(npc, "missing", _ => JsonElement.Parse("{}")));
        Assert.Null(await goals.ModifyParamsAsync(npc, "keep", _ => null));

        Assert.Equal(1, Assert.Single(await goals.GetAllAsync(npc)).Params.GetProperty("steps").GetInt32());
    }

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
    public async Task AMemoryTooFarFromTheQuestionIsLeftOut()
    {
        var npc = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "far", embedding: Embedding(-9), importance: 100));
        await MemoryStore().AddAsync(Memory(npc, "near", embedding: Embedding(9)));

        var recalled = await RecallAsync(npc, Embedding(9));

        Assert.Equal("near", Assert.Single(recalled).Content);
    }

    [PostgresFact]
    public async Task ImportanceCountsWhenTwoMemoriesAreAboutAsClose()
    {
        var npc = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "trivial", embedding: Embedding(9), importance: 0));
        await MemoryStore().AddAsync(Memory(npc, "important", embedding: Embedding(8), importance: 100));

        var recalled = await RecallAsync(npc, Embedding(9));

        Assert.Equal(["important", "trivial"], recalled.Select(m => m.Content));
    }

    [PostgresFact]
    public async Task AMemoryWithoutAnEmbeddingIsStillRecalledInSemanticMode()
    {
        var npc = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "no embedding", importance: 90));
        await MemoryStore().AddAsync(Memory(npc, "near", embedding: Embedding(9)));

        var recalled = await RecallAsync(npc, Embedding(9));

        Assert.Contains(recalled, m => m.Content == "no embedding");
        Assert.Contains(recalled, m => m.Content == "near");
    }

    [PostgresFact]
    public async Task KnowledgeIsFoundByMeaningWithoutTheRoomsTags_AndFarEntriesAreLeftOut()
    {
        var store = new PostgresWorldKnowledgeBase(database.DataSource, true, null);
        var near = $"near:{Guid.NewGuid():N}";
        var far = $"far:{Guid.NewGuid():N}";
        var plain = $"plain:{Guid.NewGuid():N}";
        await store.UpsertAsync(new WorldKbEntry(near, JsonElement.Parse("{}"), ["lore"], "public", DateTimeOffset.UtcNow, Embedding: Embedding(9)));
        await store.UpsertAsync(new WorldKbEntry(far, JsonElement.Parse("{}"), ["room"], "public", DateTimeOffset.UtcNow, Embedding: Embedding(-9)));
        await store.UpsertAsync(new WorldKbEntry(plain, JsonElement.Parse("{}"), [], "public", DateTimeOffset.UtcNow));

        var found = (await store.SearchAsync(new WorldKbSearchQuery(null, ["room"], null, 50, Embedding(9)))).Select(e => e.Key).ToList();

        Assert.Contains(near, found);       // no tag in common, but close in meaning
        Assert.Contains(plain, found);      // no embedding: still there, ranked low
        Assert.DoesNotContain(far, found);  // tagged for the room, but far from the question
        Assert.True(found.IndexOf(near) < found.IndexOf(plain));
    }

    [PostgresFact]
    public async Task GoalsAndNeedsWithTheSameValueComeInAStableOrder()
    {
        var npc = NewNpc();
        var goals = new PostgresNpcGoalStore(database.DataSource);
        var needs = new PostgresNpcNeedStore(database.DataSource);
        foreach (var t in new[] { "c", "a", "b" })
        {
            await goals.UpsertAsync(Goal(npc, t) with { UpdatedAt = DateTimeOffset.UtcNow });
            await needs.UpsertAsync(new NpcNeed(npc, t, NeedLevel.Secondary, JsonElement.Parse("{}"), "active", DateTimeOffset.UtcNow));
        }

        Assert.Equal(["a", "b", "c"], (await needs.GetAllAsync(npc)).Select(n => n.NeedType));
        var first = (await goals.GetAllAsync(npc)).Select(g => g.GoalType).ToList();
        Assert.Equal(first, (await goals.GetAllAsync(npc)).Select(g => g.GoalType));
    }

    [PostgresFact]
    public async Task HistoryIsLoadedNewestPerNpcAndPurgedByAgeAndCount()
    {
        var npc = NewNpc();
        var store = new PostgresNpcEventStore(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        await store.AddAsync(new NpcEvent(npc, now.AddDays(-8), "speech", "Mats", null, null, "old"));
        foreach (var i in new[] { 1, 2, 3 })
            await store.AddAsync(new NpcEvent(npc, now.AddMinutes(i - 10), "speech", "Mats", null, "Rooms/start.cs", $"line {i}"));

        var loaded = await store.LoadRecentAsync(2, now.AddDays(-7));
        Assert.Equal(["line 2", "line 3"], loaded.Where(e => e.NpcId == npc).Select(e => e.Text));

        await store.PurgeAsync(now.AddDays(-7), 2);
        Assert.Equal(2, await CountAsync("npc_events", npc));
    }

    [PostgresFact]
    public async Task ErasingAPlayerTakesTheRowsWhereTheyActOrAreNamed()
    {
        var npc = NewNpc();
        var name = "Zed" + Guid.NewGuid().ToString("N")[..8];
        var store = new PostgresNpcEventStore(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        await store.AddAsync(new NpcEvent(npc, now, "speech", name, null, null, $"{name} says: hi"));
        await store.AddAsync(new NpcEvent(npc, now, "action", "Eve", name, null, "Eve waves."));
        await store.AddAsync(new NpcEvent(npc, now, "speech", "Eve", null, null, $"Eve says: where is {name.ToLowerInvariant()}?"));
        await store.AddAsync(new NpcEvent(npc, now, "speech", "Eve", null, null, $"Eve says: {name}son is here"));

        Assert.Equal(3, await store.ErasePlayerAsync(name));
        Assert.Equal(1, await CountAsync("npc_events", npc));
    }

    [PostgresFact]
    public async Task ErasingAPlayerTakesTheMemoriesOfThemAndThoseThatNameThem()
    {
        var npc = NewNpc();
        var name = "Zed" + Guid.NewGuid().ToString("N")[..8];
        await MemoryStore().AddAsync(Memory(npc, "likes apples") with { SubjectPlayer = name });
        await MemoryStore().AddAsync(Memory(npc, $"Alice is a friend of {name}."));
        await MemoryStore().AddAsync(Memory(npc, $"Alice knows {name}son."));

        Assert.Equal(2, await MemoryStore().ErasePlayerAsync(name));
        Assert.Equal(1, await CountAsync("npc_memories", npc));
    }

    [PostgresFact]
    public async Task ASummaryIsReplacedAndErasedWithThePlayer()
    {
        var npc = NewNpc();
        var name = "Zed" + Guid.NewGuid().ToString("N")[..8];
        var store = new PostgresNpcSummaryStore(database.DataSource);
        var now = DateTimeOffset.UtcNow;
        await store.UpsertAsync(new NpcPlayerSummary(npc, name, "first", now.AddHours(-1), now));
        await store.UpsertAsync(new NpcPlayerSummary(npc, name.ToLowerInvariant(), "second", now, now));
        await store.UpsertAsync(new NpcPlayerSummary(npc, "eve", $"Eve knows {name}.", now, now));
        await store.UpsertAsync(new NpcPlayerSummary(npc, "bo", $"Bo knows {name}son.", now, now));

        var kept = (await store.LoadSummariesAsync()).Single(s => s.NpcId == npc && s.PlayerName == name.ToLowerInvariant());
        Assert.Equal("second", kept.Text);
        Assert.Equal(now, kept.CoversUntil, TimeSpan.FromMilliseconds(1));

        Assert.Equal(2, await store.EraseSummariesAsync(name));
        Assert.Equal(1, await CountAsync("npc_player_summaries", npc));
    }

    [PostgresFact]
    public async Task GoalsComeInOrderOfImportanceAndCanBeChangedAndCleared()
    {
        var npc = NewNpc();
        var store = new PostgresNpcGoalStore(database.DataSource);
        await store.UpsertAsync(Goal(npc, "patrol", GoalImportance.Background));
        await store.UpsertAsync(Goal(npc, "fight", GoalImportance.Combat));
        await store.UpdateParamsAsync(npc, "fight", JsonElement.Parse("""{"steps":2}"""));

        var goals = await store.GetAllAsync(npc);

        Assert.Equal(["fight", "patrol"], goals.Select(g => g.GoalType));
        Assert.Equal(2, goals[0].Params.GetProperty("steps").GetInt32());

        await store.ClearAsync(npc, "fight");
        Assert.Equal("patrol", (await store.GetAsync(npc))!.GoalType);
    }

    [PostgresFact]
    public async Task ANeedIsReplacedByItsTypeAndCanBeCleared()
    {
        var npc = NewNpc();
        var store = new PostgresNpcNeedStore(database.DataSource);
        var need = new NpcNeed(npc, "hunt", NeedLevel.Primary, JsonElement.Parse("{}"), "active", DateTimeOffset.UtcNow);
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
        await store.UpsertAsync(new WorldKbEntry(key, JsonElement.Parse("""{"north":"inn"}"""), [tag], "public", DateTimeOffset.UtcNow));

        var read = await store.GetAsync(key);

        Assert.Equal("inn", read!.Value.GetProperty("north").GetString());
        Assert.Equal(key, Assert.Single(await store.SearchByTagsAsync([tag], 5)).Key);

        await store.DeleteAsync(key);
        Assert.Null(await store.GetAsync(key));
    }

    private async Task<long> CountAsync(string table, string npc)
    {
        await using var cmd = database.DataSource.CreateCommand($"SELECT count(*) FROM {table} WHERE npc_id = $1;");
        cmd.Parameters.AddWithValue(npc);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [PostgresFact]
    public async Task PurgingDeletesExpiredMemoriesAndKeepsTheRest()
    {
        var npc = NewNpc();
        var now = DateTimeOffset.UtcNow;
        await MemoryStore().AddAsync(Memory(npc, "forever"));
        await MemoryStore().AddAsync(Memory(npc, "later", expiresAt: now.AddDays(1)));
        await MemoryStore().AddAsync(Memory(npc, "gone", expiresAt: now.AddMinutes(-1)));

        Assert.True(await MemoryStore().PurgeExpiredAsync() >= 1);

        Assert.Equal(2, await CountAsync("npc_memories", npc));
    }

    [PostgresFact]
    public async Task PurgingContinuesPastOneBatch()
    {
        var npc = NewNpc();
        var rows = PostgresBatchDelete.BatchSize + 10;
        await using (var cmd = database.DataSource.CreateCommand(@"
INSERT INTO npc_events (npc_id, occurred_at, kind, text)
SELECT $1, now() - interval '30 days', 'speech', 'old' FROM generate_series(1, $2);"))
        {
            cmd.Parameters.AddWithValue(npc);
            cmd.Parameters.AddWithValue(rows);
            await cmd.ExecuteNonQueryAsync();
        }

        var deleted = await new PostgresNpcEventStore(database.DataSource)
            .PurgeAsync(DateTimeOffset.UtcNow.AddDays(-7), 0);

        Assert.True(deleted >= rows);
        Assert.Equal(0, await CountAsync("npc_events", npc));
    }

    [PostgresFact]
    public async Task TrimmingKeepsTheMostImportantAndThenTheNewest()
    {
        var npc = NewNpc();
        var other = NewNpc();
        await MemoryStore().AddAsync(Memory(npc, "old chat"));
        await MemoryStore().AddAsync(Memory(npc, "attack") with { Importance = 80 });
        await MemoryStore().AddAsync(Memory(npc, "new chat"));
        await MemoryStore().AddAsync(Memory(other, "only one"));

        await MemoryStore().TrimPerNpcAsync(2);

        Assert.Equal(["attack", "new chat"], (await RecallAsync(npc)).Select(m => m.Content).Order());
        Assert.Equal(1, await CountAsync("npc_memories", other));
    }

    [PostgresFact]
    public async Task NumbersOutsideTheRangeAreStoredAsTheNearestAllowed()
    {
        var npc = NewNpc();
        var goals = new PostgresNpcGoalStore(database.DataSource);
        var needs = new PostgresNpcNeedStore(database.DataSource);
        await goals.UpsertAsync(Goal(npc, "eager", 0));
        await goals.UpsertAsync(Goal(npc, "lazy", 500));
        await needs.UpsertAsync(new NpcNeed(npc, "hunt", 9, JsonElement.Parse("{}"), "active", DateTimeOffset.UtcNow));

        Assert.Equal([GoalImportance.Min, GoalImportance.Max], (await goals.GetAllAsync(npc)).Select(g => g.Importance));
        Assert.Equal(NeedLevel.Max, Assert.Single(await needs.GetAllAsync(npc)).Level);
    }

    [PostgresTheory]
    [InlineData("INSERT INTO npc_needs (npc_id, need_type, level) VALUES ('x', 'x', 0)", "ck_npc_needs_level")]
    [InlineData("INSERT INTO npc_needs (npc_id, need_type, level) VALUES ('x', 'x', 6)", "ck_npc_needs_level")]
    [InlineData("INSERT INTO npc_goals (npc_id, goal_type, importance) VALUES ('x', 'x', 101)", "ck_npc_goals_importance")]
    [InlineData("INSERT INTO world_kb (key, value, visibility) VALUES ('x', '{}', 'secret')", "ck_world_kb_visibility")]
    public async Task TheDatabaseRefusesValuesTheGameCannotUse(string sql, string constraint)
    {
        await using var cmd = database.DataSource.CreateCommand(sql);

        var error = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());

        Assert.Equal(constraint, error.ConstraintName);
    }

    [PostgresFact]
    public async Task APlanSurvivesTheDatabaseTogetherWithOtherParams()
    {
        var npc = NewNpc();
        var store = new PostgresNpcGoalStore(database.DataSource);
        var plan = GoalPlan.FromSteps("greet|sell");
        await store.UpsertAsync(Goal(npc, "trade") with { Params = plan.ToParams(JsonElement.Parse("""{"shop":"inn"}""")) });

        var read = (await store.GetAsync(npc))!.Params;

        Assert.Equal(["greet", "sell"], GoalPlan.FromParams(read).Steps);
        Assert.Equal("inn", read.GetProperty("shop").GetString());
    }
}
