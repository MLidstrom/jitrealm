using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Each test starts from an empty database.
/// </summary>
public sealed class PostgresMigrationTests
{
    private static readonly MemorySettings Settings = new() { UsePgvector = true, EmbeddingDimensions = PostgresFixture.Dimensions };

    private static readonly int Latest = PostgresMigrations.All(Settings).Max(m => m.Version);

    private static Task<bool> EnsureAsync(PostgresTestDatabase database) =>
        PostgresMemorySchema.EnsureAsync(database.DataSource, Settings, CancellationToken.None);

    private static Task<string> VersionsAsync(PostgresTestDatabase database) =>
        database.ScalarAsync<string>("SELECT string_agg(version::text, ',' ORDER BY version) FROM schema_version;");

    private static string AllVersions => string.Join(",", Enumerable.Range(1, Latest));

    [PostgresFact]
    public async Task AnEmptyDatabaseGetsEveryMigrationOnce()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();

        Assert.True(await EnsureAsync(database));
        Assert.Equal(AllVersions, await VersionsAsync(database));

        await using var connection = await database.DataSource.OpenConnectionAsync();
        Assert.Equal(0, await PostgresMigrations.ApplyAsync(connection, PostgresMigrations.All(Settings), CancellationToken.None));
    }

    [PostgresFact]
    public async Task ADatabaseFromBeforeMigrationsKeepsItsRows()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        await EnsureAsync(database);
        await database.ExecuteAsync(@"
DROP TABLE schema_version;
INSERT INTO npc_memories (id, npc_id, kind, content, created_at)
VALUES (gen_random_uuid(), 'a', 'combat', 'old fight', '2026-01-01Z'),
       (gen_random_uuid(), 'a', 'lore', 'never expires', '2026-01-01Z');
INSERT INTO npc_goals (npc_id, goal_type) VALUES ('a', 'patrol');");

        await EnsureAsync(database);

        Assert.Equal(AllVersions, await VersionsAsync(database));
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM npc_memories;"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM npc_goals;"));
        Assert.Equal(90, await database.ScalarAsync<int>(
            "SELECT (extract(epoch FROM expires_at - created_at) / 86400)::int FROM npc_memories WHERE kind = 'combat';"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM npc_memories WHERE expires_at IS NULL;"));
    }

    [PostgresFact]
    public async Task TheFirstGoalTableIsBroughtUpToDate()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        await database.ExecuteAsync(@"
CREATE TABLE npc_goals (
  npc_id text PRIMARY KEY,
  target_player text NULL,
  params jsonb NOT NULL DEFAULT '{}'::jsonb,
  status text NOT NULL DEFAULT 'active',
  updated_at timestamptz NOT NULL DEFAULT now());
INSERT INTO npc_goals (npc_id) VALUES ('a');");

        await EnsureAsync(database);

        await database.ExecuteAsync("INSERT INTO npc_goals (npc_id, goal_type, importance) VALUES ('a', 'second', 10);");
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM npc_goals WHERE npc_id = 'a';"));
    }

    [PostgresFact]
    public async Task AFailingMigrationIsRolledBackAndReported()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        await using var connection = await database.DataSource.OpenConnectionAsync();
        PostgresMigration[] migrations =
        [
            new(1, "CREATE TABLE whole (x int);"),
            new(2, "CREATE TABLE half (x int); SELECT nothing_like_this();"),
            new(3, "CREATE TABLE never (x int);")
        ];

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => PostgresMigrations.ApplyAsync(connection, migrations, CancellationToken.None));

        Assert.StartsWith("Database migration 2 failed", error.Message);
        Assert.Equal("1", await VersionsAsync(database));
        Assert.Equal("whole", await database.ScalarAsync<string>(
            "SELECT string_agg(tablename, ',') FROM pg_tables WHERE tablename IN ('whole', 'half', 'never');"));
    }

    [PostgresFact]
    public async Task TwoProcessesStartingAtOnceDoNotCollide()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => EnsureAsync(database)));

        Assert.Equal(AllVersions, await VersionsAsync(database));
    }

    [PostgresFact]
    public async Task AnotherEmbeddingSizeTurnsVectorsOffAndMemoriesAreStillSaved()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        await EnsureAsync(database);
        var changed = new MemorySettings { UsePgvector = true, EmbeddingDimensions = PostgresFixture.Dimensions * 2 };

        var usable = await PostgresMemorySchema.EnsureAsync(database.DataSource, changed, CancellationToken.None);

        Assert.False(usable);
        await new PostgresNpcMemoryStore(database.DataSource, changed, usable).AddAsync(
            new NpcMemoryWrite(Guid.NewGuid(), "a", null, null, null, "conversation", 30, [], "hello", null, null));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM npc_memories;"));
    }
}
