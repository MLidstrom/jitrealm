using Npgsql;

namespace JitRealm.Mud.AI;

internal sealed class PostgresNpcSummaryStore(NpgsqlDataSource dataSource) : INpcSummaryStore
{
    public async Task<IReadOnlyList<NpcPlayerSummary>> LoadSummariesAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(
            "SELECT npc_id, player_name, summary, covers_until, updated_at FROM npc_player_summaries;", conn);

        var results = new List<NpcPlayerSummary>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new NpcPlayerSummary(
                NpcId: reader.GetString(0),
                PlayerName: reader.GetString(1),
                Text: reader.GetString(2),
                CoversUntil: reader.GetFieldValue<DateTimeOffset>(3),
                UpdatedAt: reader.GetFieldValue<DateTimeOffset>(4)));
        }

        return results;
    }

    public async Task UpsertAsync(NpcPlayerSummary summary, CancellationToken cancellationToken = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
INSERT INTO npc_player_summaries (npc_id, player_name, summary, covers_until, updated_at)
VALUES ($1, lower($2), $3, $4, $5)
ON CONFLICT (npc_id, player_name) DO UPDATE
SET summary = EXCLUDED.summary,
    covers_until = EXCLUDED.covers_until,
    updated_at = EXCLUDED.updated_at;
", conn);
        cmd.Parameters.AddWithValue(summary.NpcId);
        cmd.Parameters.AddWithValue(summary.PlayerName);
        cmd.Parameters.AddWithValue(summary.Text);
        cmd.Parameters.AddWithValue(summary.CoversUntil.ToUniversalTime());
        cmd.Parameters.AddWithValue(summary.UpdatedAt.ToUniversalTime());
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> EraseSummariesAsync(string playerName, CancellationToken cancellationToken = default)
    {
        // The name is put into a regular expression, so nothing but a name is let through
        if (!NpcHistory.IsPlayerName(playerName))
            return 0;

        await using var conn = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(@"
DELETE FROM npc_player_summaries
WHERE player_name = lower($1) OR summary ~* ('\y' || $1 || '\y');
", conn);
        cmd.Parameters.AddWithValue(playerName);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
