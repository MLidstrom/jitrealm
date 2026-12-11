using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using JitRealm.Mud.Configuration;
using Npgsql;

namespace JitRealm.Mud.AI;

internal static class PostgresMemorySchema
{
    // Any fixed number will do; it only has to be the same in every process using the database
    private const long SchemaLock = 0x4A69745265616C6D;

    /// <summary>
    /// Bring the database up to date. Returns whether vector columns can be used.
    /// They cannot if they were made for another number of dimensions.
    /// Throws if a migration fails.
    /// </summary>
    public static async Task<bool> EnsureAsync(NpgsqlDataSource dataSource, MemorySettings settings, CancellationToken cancellationToken)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);

        // The server and a tool such as --seed-kb may start at the same time
        await using (var wait = new NpgsqlCommand($"SELECT pg_advisory_lock({SchemaLock});", conn) { CommandTimeout = 0 })
            await wait.ExecuteNonQueryAsync(cancellationToken);

        try
        {
            // Not a migration: it may fail, and may succeed later when pgvector has been installed
            var usePgvector = settings.UsePgvector && await TryCreateVectorExtensionAsync(conn, cancellationToken);

            await PostgresMigrations.ApplyAsync(conn, PostgresMigrations.All(settings), cancellationToken);

            if (usePgvector)
            {
                await EnsureVectorColumnsAsync(conn, settings, cancellationToken);
                usePgvector = await DimensionsMatchAsync(conn, settings, cancellationToken);
                // Connections opened before the extension existed do not know the vector type
                await dataSource.ReloadTypesAsync(cancellationToken);
            }

            return usePgvector;
        }
        finally
        {
            if (conn.State == System.Data.ConnectionState.Open)
                await PostgresMigrations.ExecAsync(conn, $"SELECT pg_advisory_unlock({SchemaLock});", CancellationToken.None);
        }
    }

    private static async Task<bool> TryCreateVectorExtensionAsync(NpgsqlConnection conn, CancellationToken cancellationToken)
    {
        try
        {
            await PostgresMigrations.ExecAsync(conn, "CREATE EXTENSION IF NOT EXISTS vector;", cancellationToken);
            return true;
        }
        catch (PostgresException ex)
        {
            // The extension may need elevated privileges or not be installed
            Log.For("Memory").LogWarning(ex, "Failed to create/verify pgvector extension");
            Log.For("Memory").LogWarning("Continuing without vector support (set Memory.UsePgvector=false to silence)");
            return false;
        }
    }

    private static async Task EnsureVectorColumnsAsync(NpgsqlConnection conn, MemorySettings settings, CancellationToken cancellationToken)
    {
        await PostgresMigrations.ExecAsync(conn, $@"
ALTER TABLE npc_memories ADD COLUMN IF NOT EXISTS embedding vector({settings.EmbeddingDimensions}) NULL;
ALTER TABLE world_kb ADD COLUMN IF NOT EXISTS embedding vector({settings.EmbeddingDimensions}) NULL;",
            cancellationToken);
    }

    /// <summary>
    /// A column keeps the size it was created with, so another embedding model needs new columns.
    /// Nothing is changed here: that would throw away the stored embeddings.
    /// </summary>
    private static async Task<bool> DimensionsMatchAsync(NpgsqlConnection conn, MemorySettings settings, CancellationToken cancellationToken)
    {
        var expected = $"vector({settings.EmbeddingDimensions})";
        var match = true;

        await using var cmd = new NpgsqlCommand(@"
SELECT attrelid::regclass::text, format_type(atttypid, atttypmod)
FROM pg_attribute
WHERE attrelid IN ('npc_memories'::regclass, 'world_kb'::regclass) AND attname = 'embedding' AND NOT attisdropped;", conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var actual = reader.GetString(1);
            if (actual == expected)
                continue;

            match = false;
            Log.For("Memory").LogError(
                "{Table}.embedding is {Actual} but Memory.EmbeddingDimensions is {Expected}. Running without semantic search. " +
                "Set the old value back, or see docs/PGVECTOR_WINDOWS.md to change the embedding model",
                reader.GetString(0), actual, settings.EmbeddingDimensions);
        }

        return match;
    }
}
