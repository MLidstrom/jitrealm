using Npgsql;

namespace JitRealm.Mud.AI;

internal sealed class PostgresNpcWorkingMemoryStore : INpcWorkingMemoryStore
{
    private readonly NpgsqlDataSource _dataSource;

    public PostgresNpcWorkingMemoryStore(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task AddAsync(NpcWorkingMemoryEntry entry, CancellationToken cancellationToken = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
INSERT INTO npc_working_memory (npc_id, event_type, content, actor_name, room_id, created_at, expires_at)
VALUES ($1, $2, $3, $4, $5, $6, $7);
", conn);

        cmd.Parameters.AddWithValue(entry.NpcId);
        cmd.Parameters.AddWithValue(entry.EventType);
        cmd.Parameters.AddWithValue(entry.Content);
        cmd.Parameters.AddWithValue((object?)entry.ActorName ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)entry.RoomId ?? DBNull.Value);
        cmd.Parameters.AddWithValue(entry.CreatedAt);
        cmd.Parameters.AddWithValue(entry.ExpiresAt);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NpcWorkingMemoryEntry>> GetRecentAsync(string npcId, int limit = 10, CancellationToken cancellationToken = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
SELECT npc_id, event_type, content, actor_name, room_id, created_at, expires_at
FROM npc_working_memory
WHERE npc_id = $1 AND expires_at > now()
ORDER BY created_at DESC
LIMIT $2;
", conn);
        cmd.Parameters.AddWithValue(npcId);
        cmd.Parameters.AddWithValue(limit);

        var results = new List<NpcWorkingMemoryEntry>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new NpcWorkingMemoryEntry(
                NpcId: reader.GetString(0),
                EventType: reader.GetString(1),
                Content: reader.GetString(2),
                ActorName: reader.IsDBNull(3) ? null : reader.GetString(3),
                RoomId: reader.IsDBNull(4) ? null : reader.GetString(4),
                CreatedAt: reader.GetFieldValue<DateTimeOffset>(5),
                ExpiresAt: reader.GetFieldValue<DateTimeOffset>(6)));
        }

        return results;
    }

    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default) =>
        PostgresBatchDelete.RunAsync(_dataSource, @"
DELETE FROM npc_working_memory
WHERE ctid IN (SELECT ctid FROM npc_working_memory WHERE expires_at <= now() LIMIT $1);
", cancellationToken);

    public async Task ClearAsync(string npcId, CancellationToken cancellationToken = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(
            "DELETE FROM npc_working_memory WHERE npc_id = $1;", conn);
        cmd.Parameters.AddWithValue(npcId);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
