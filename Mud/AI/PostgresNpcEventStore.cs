using Npgsql;

namespace JitRealm.Mud.AI;

internal sealed class PostgresNpcEventStore(NpgsqlDataSource dataSource) : INpcEventStore
{
    public async Task AddAsync(NpcEvent entry, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
INSERT INTO npc_events (npc_id, occurred_at, kind, actor_name, target_name, room_id, text)
VALUES ($1, $2, $3, $4, $5, $6, $7);
", conn);
        cmd.Parameters.AddWithValue(entry.NpcId);
        cmd.Parameters.AddWithValue(entry.OccurredAt.ToUniversalTime());
        cmd.Parameters.AddWithValue(entry.Kind);
        cmd.Parameters.AddWithValue((object?)entry.ActorName ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)entry.TargetName ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)entry.RoomId ?? DBNull.Value);
        cmd.Parameters.AddWithValue(entry.Text);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NpcEvent>> LoadRecentAsync(int perNpc, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
SELECT npc_id, occurred_at, kind, actor_name, target_name, room_id, text
FROM (
  SELECT *, row_number() OVER (PARTITION BY npc_id ORDER BY occurred_at DESC, id DESC) AS newest
  FROM npc_events
  WHERE occurred_at >= $1
) ranked
WHERE newest <= $2
ORDER BY occurred_at, id;
", conn);
        cmd.Parameters.AddWithValue(since.ToUniversalTime());
        cmd.Parameters.AddWithValue(perNpc);

        var results = new List<NpcEvent>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new NpcEvent(
                NpcId: reader.GetString(0),
                OccurredAt: reader.GetFieldValue<DateTimeOffset>(1),
                Kind: reader.GetString(2),
                ActorName: reader.IsDBNull(3) ? null : reader.GetString(3),
                TargetName: reader.IsDBNull(4) ? null : reader.GetString(4),
                RoomId: reader.IsDBNull(5) ? null : reader.GetString(5),
                Text: reader.GetString(6)));
        }

        return results;
    }

    public async Task<int> PurgeAsync(DateTimeOffset olderThan, int maxPerNpc, CancellationToken cancellationToken = default)
    {
        var deleted = 0;
        if (olderThan > DateTimeOffset.MinValue)
        {
            deleted += await PostgresBatchDelete.RunAsync(dataSource, @"
DELETE FROM npc_events
WHERE ctid IN (SELECT ctid FROM npc_events WHERE occurred_at < $2 LIMIT $1);
", cancellationToken, olderThan.ToUniversalTime());
        }

        if (maxPerNpc > 0)
        {
            await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(@"
DELETE FROM npc_events WHERE id IN (
  SELECT id FROM (
    SELECT id, row_number() OVER (PARTITION BY npc_id ORDER BY occurred_at DESC, id DESC) AS newest
    FROM npc_events
  ) ranked
  WHERE newest > $1
);", conn);
            cmd.Parameters.AddWithValue(maxPerNpc);
            deleted += await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        return deleted;
    }

    public async Task<int> ErasePlayerAsync(string playerName, CancellationToken cancellationToken = default)
    {
        // The name is put into a regular expression, so nothing but a name is let through
        if (!NpcHistory.IsPlayerName(playerName))
            return 0;

        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
DELETE FROM npc_events
WHERE lower(actor_name) = lower($1) OR lower(target_name) = lower($1) OR text ~* ('\y' || $1 || '\y');
", conn);
        cmd.Parameters.AddWithValue(playerName);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
