using Npgsql;

namespace JitRealm.Mud.AI;

/// <summary>
/// Runs a DELETE that takes the batch size as $1 until it finds nothing more,
/// so a large backlog does not become one long transaction.
/// </summary>
internal static class PostgresBatchDelete
{
    public const int BatchSize = 5000;

    public static async Task<int> RunAsync(
        NpgsqlDataSource dataSource, string sql, CancellationToken cancellationToken, params object[] moreParameters)
    {
        var total = 0;
        int deleted;
        do
        {
            await using var cmd = dataSource.CreateCommand(sql);
            cmd.Parameters.AddWithValue(BatchSize);
            foreach (var value in moreParameters)
                cmd.Parameters.AddWithValue(value);

            deleted = await cmd.ExecuteNonQueryAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}
