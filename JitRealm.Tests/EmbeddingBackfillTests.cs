using System.Text.Json;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Pgvector;
using Xunit;

namespace JitRealm.Tests;

public sealed class EmbeddingBackfillTests(PostgresFixture database) : IClassFixture<PostgresFixture>
{
    /// <summary>A model with eight numbers per embedding that fails on text containing "broken".</summary>
    private sealed class Model : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (body.Contains("broken"))
                return new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError);

            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"embeddings\":[[1,2,3,4,5,6,7,8]]}")
            };
        }
    }

    private static MemoryEmbedder Embedder() =>
        new(new OllamaLlmService(new LlmSettings { Enabled = true, EmbeddingModel = "m" }, new Model()), PostgresFixture.Dimensions);

    private async Task<long> CountNullAsync(string table, string where)
    {
        await using var cmd = database.DataSource.CreateCommand($"SELECT count(*) FROM {table} WHERE embedding IS NULL AND {where};");
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [PostgresFact]
    public async Task RowsStoredWithoutAnEmbeddingGetOne_AndRowsThatCannotBeEmbeddedAreLeftAlone()
    {
        var npc = $"npcs/{Guid.NewGuid():N}.cs#000001";
        var memories = new PostgresNpcMemoryStore(database.DataSource, database.Settings, true);
        foreach (var text in new[] { "met a traveller", "another thing", "broken text" })
            await memories.AddAsync(new NpcMemoryWrite(Guid.NewGuid(), npc, "alice", null, null, "conversation", 30, [], text, null, null));
        await memories.AddAsync(new NpcMemoryWrite(Guid.NewGuid(), npc, "alice", null, null, "conversation", 30, [], "has one", null,
            new Vector(new float[PostgresFixture.Dimensions])));

        var key = $"fact:{Guid.NewGuid():N}";
        var kb = new PostgresWorldKnowledgeBase(database.DataSource, true, null);
        await kb.UpsertAsync(new WorldKbEntry(key, JsonElement.Parse("""{"a":1}"""), [], "public", DateTimeOffset.UtcNow, Summary: "a fact"));

        var result = await EmbeddingBackfill.RunAsync(database.DataSource, Embedder(), _ => { }, CancellationToken.None);

        Assert.True(result.MemoriesFilled >= 2);
        Assert.True(result.MemoriesFailed >= 1);
        Assert.True(result.KbFilled >= 1);
        Assert.Equal(1, await CountNullAsync("npc_memories", $"npc_id = '{npc}'"));   // only "broken text"
        Assert.Equal(0, await CountNullAsync("world_kb", $"key = '{key}'"));

        // A second run has nothing left to fill for these rows
        var again = await EmbeddingBackfill.RunAsync(database.DataSource, Embedder(), _ => { }, CancellationToken.None);
        Assert.Equal(1, await CountNullAsync("npc_memories", $"npc_id = '{npc}'"));
        Assert.True(again.MemoriesFailed >= 1);
    }
}
