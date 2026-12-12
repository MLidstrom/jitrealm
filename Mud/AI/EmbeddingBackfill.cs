using Npgsql;

namespace JitRealm.Mud.AI;

/// <summary>How many rows a backfill filled in, and how many it could not.</summary>
public sealed record EmbeddingBackfillResult(int MemoriesFilled, int MemoriesFailed, int KbFilled, int KbFailed);

/// <summary>
/// Gives the memories and knowledge-base entries that were stored without an embedding (the
/// embedding model was not available at the time) one now. Run with <c>--backfill-embeddings</c>.
/// </summary>
internal static class EmbeddingBackfill
{
    private const int PageSize = 200;

    public static async Task<EmbeddingBackfillResult> RunAsync(
        NpgsqlDataSource dataSource, MemoryEmbedder embedder, Action<string> report, CancellationToken ct)
    {
        var (mf, mx) = await FillMemoriesAsync(dataSource, embedder, report, ct);
        var (kf, kx) = await FillKnowledgeAsync(dataSource, embedder, report, ct);
        return new EmbeddingBackfillResult(mf, mx, kf, kx);
    }

    private static async Task<(int Filled, int Failed)> FillMemoriesAsync(
        NpgsqlDataSource dataSource, MemoryEmbedder embedder, Action<string> report, CancellationToken ct)
    {
        int filled = 0, failed = 0;
        var last = Guid.Empty;

        while (true)
        {
            var page = new List<(Guid Id, string Content)>();
            await using (var cmd = dataSource.CreateCommand(@"
SELECT id, content FROM npc_memories
WHERE embedding IS NULL AND id > $1 AND (expires_at IS NULL OR expires_at > now())
ORDER BY id LIMIT $2;"))
            {
                cmd.Parameters.AddWithValue(last);
                cmd.Parameters.AddWithValue(PageSize);
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    page.Add((reader.GetGuid(0), reader.GetString(1)));
            }

            if (page.Count == 0)
                return (filled, failed);

            foreach (var (id, content) in page)
            {
                last = id;
                var embedding = await embedder.EmbedAsync(content, ct);
                if (embedding is null)
                {
                    failed++;
                    continue;
                }

                await using var update = dataSource.CreateCommand("UPDATE npc_memories SET embedding = $1 WHERE id = $2 AND embedding IS NULL;");
                update.Parameters.AddWithValue(embedding);
                update.Parameters.AddWithValue(id);
                filled += await update.ExecuteNonQueryAsync(ct);
            }

            report($"Memories: {filled} filled, {failed} failed so far");
        }
    }

    private static async Task<(int Filled, int Failed)> FillKnowledgeAsync(
        NpgsqlDataSource dataSource, MemoryEmbedder embedder, Action<string> report, CancellationToken ct)
    {
        int filled = 0, failed = 0;
        var last = "";

        while (true)
        {
            var page = new List<(string Key, string Text)>();
            await using (var cmd = dataSource.CreateCommand(@"
SELECT key, coalesce(summary, value::text) FROM world_kb
WHERE embedding IS NULL AND key > $1
ORDER BY key LIMIT $2;"))
            {
                cmd.Parameters.AddWithValue(last);
                cmd.Parameters.AddWithValue(PageSize);
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    page.Add((reader.GetString(0), reader.GetString(1)));
            }

            if (page.Count == 0)
                return (filled, failed);

            foreach (var (key, text) in page)
            {
                last = key;
                var embedding = string.IsNullOrWhiteSpace(text) ? null : await embedder.EmbedAsync(text, ct);
                if (embedding is null)
                {
                    failed++;
                    continue;
                }

                await using var update = dataSource.CreateCommand("UPDATE world_kb SET embedding = $1 WHERE key = $2 AND embedding IS NULL;");
                update.Parameters.AddWithValue(embedding);
                update.Parameters.AddWithValue(key);
                filled += await update.ExecuteNonQueryAsync(ct);
            }

            report($"Knowledge base: {filled} filled, {failed} failed so far");
        }
    }
}
