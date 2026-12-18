using Npgsql;

namespace JitRealm.Mud.AI;

public sealed record TableUsage(string Name, long Bytes, long Rows);

/// <summary>How much the database holds. The missing counts are null without vector columns.</summary>
public sealed record DatabaseUsage(
    string Name,
    long Bytes,
    IReadOnlyList<TableUsage> Tables,
    long? MemoriesWithoutEmbedding,
    long? KnowledgeWithoutEmbedding);

internal static class PostgresUsage
{
    public static async Task<DatabaseUsage> ReadAsync(NpgsqlDataSource dataSource, CancellationToken cancellationToken)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);

        string name;
        long bytes;
        await using (var cmd = new NpgsqlCommand("SELECT current_database(), pg_database_size(current_database());", conn))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            name = reader.GetString(0);
            bytes = reader.GetInt64(1);
        }

        var sizes = new List<(string Table, string Quoted, long Bytes)>();
        await using (var cmd = new NpgsqlCommand(@"
SELECT c.relname, quote_ident(c.relname), pg_total_relation_size(c.oid)
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE c.relkind = 'r' AND n.nspname = current_schema()
ORDER BY 3 DESC;", conn))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                sizes.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2)));
        }

        // Counted, since the database's own estimate is wrong for small tables
        var tables = new List<TableUsage>();
        foreach (var (table, quoted, size) in sizes)
            tables.Add(new TableUsage(table, size, await CountAsync(conn, $"SELECT count(*) FROM {quoted};", cancellationToken)));

        return new DatabaseUsage(
            name, bytes, tables,
            await MissingAsync(conn, "npc_memories", cancellationToken),
            await MissingAsync(conn, "world_kb", cancellationToken));
    }

    private static async Task<long?> MissingAsync(NpgsqlConnection conn, string table, CancellationToken cancellationToken)
    {
        await using var exists = new NpgsqlCommand(@"
SELECT 1 FROM information_schema.columns
WHERE table_schema = current_schema() AND table_name = $1 AND column_name = 'embedding';", conn);
        exists.Parameters.AddWithValue(table);
        if (await exists.ExecuteScalarAsync(cancellationToken) is null)
            return null;

        return await CountAsync(conn, $"SELECT count(*) FROM {table} WHERE embedding IS NULL;", cancellationToken);
    }

    private static async Task<long> CountAsync(NpgsqlConnection conn, string sql, CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (long)(await cmd.ExecuteScalarAsync(cancellationToken))!;
    }
}
