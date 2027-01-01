using Npgsql;

namespace JitRealm.Mud.AI;

internal sealed record PostgresMigration(int Version, string Sql);

/// <summary>
/// Numbered schema changes, each run once and recorded in schema_version.
/// A change that has been released is never edited: add a new one with the next number.
/// </summary>
internal static class PostgresMigrations
{
    public static IReadOnlyList<PostgresMigration> All(JitRealm.Mud.Configuration.MemorySettings settings) =>
    [
        new(1, BaseSchema),
        new(2, ExpireOldMemories(settings.Retention)),
        new(3, ValueConstraints),
        new(4, DropVectorIndexes),
        new(5, NpcEvents),
        new(6, DropWorkingMemory),
        new(7, NpcPlayerSummaries)
    ];

    /// <summary>
    /// Run the migrations that have not been run, each in a transaction of its own together with its
    /// row in schema_version. The caller keeps other processes out. Returns how many ran.
    /// </summary>
    public static async Task<int> ApplyAsync(
        NpgsqlConnection conn, IReadOnlyList<PostgresMigration> migrations, CancellationToken cancellationToken)
    {
        await ExecAsync(conn, @"
CREATE TABLE IF NOT EXISTS schema_version (
  version    int PRIMARY KEY,
  applied_at timestamptz NOT NULL DEFAULT now()
);", cancellationToken);

        var applied = new HashSet<int>();
        await using (var cmd = new NpgsqlCommand("SELECT version FROM schema_version;", conn))
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
                applied.Add(reader.GetInt32(0));
        }

        var count = 0;
        foreach (var migration in migrations.OrderBy(m => m.Version))
        {
            if (applied.Contains(migration.Version))
                continue;

            try
            {
                // Rolled back by disposal if anything below throws
                await using var transaction = await conn.BeginTransactionAsync(cancellationToken);
                await ExecAsync(conn, migration.Sql, cancellationToken);
                await ExecAsync(conn, $"INSERT INTO schema_version (version) VALUES ({migration.Version});", cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new InvalidOperationException($"Database migration {migration.Version} failed: {ex.Message}", ex);
            }

            count++;
        }

        return count;
    }

    internal static async Task ExecAsync(NpgsqlConnection conn, string sql, CancellationToken cancellationToken)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>What each NPC has seen, heard and done (NpcHistory).</summary>
    private const string NpcEvents = @"
CREATE TABLE IF NOT EXISTS npc_events (
  id          bigserial PRIMARY KEY,
  npc_id      text NOT NULL,
  occurred_at timestamptz NOT NULL,
  kind        text NOT NULL,
  actor_name  text NULL,
  target_name text NULL,
  room_id     text NULL,
  text        text NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_npc_events_npc_occurred ON npc_events (npc_id, occurred_at);
CREATE INDEX IF NOT EXISTS idx_npc_events_occurred ON npc_events (occurred_at);
";

    /// <summary>What each NPC knows and thinks of each player (NpcPlayerSummaries). Never purged.</summary>
    private const string NpcPlayerSummaries = @"
CREATE TABLE IF NOT EXISTS npc_player_summaries (
  npc_id       text NOT NULL,
  player_name  text NOT NULL,
  summary      text NOT NULL CHECK (char_length(summary) <= 1000),
  covers_until timestamptz NOT NULL,
  updated_at   timestamptz NOT NULL,
  PRIMARY KEY (npc_id, player_name)
);
";

    /// <summary>The ten-minute working memory is replaced by npc_events.</summary>
    private const string DropWorkingMemory = @"
DROP TABLE IF EXISTS npc_working_memory;
";

    /// <summary>
    /// Vector search is exact. The index on memories was never used, as they are picked by NPC and
    /// age before being ranked, and made every new memory slower to save. The one on the knowledge
    /// base was built on an empty table, and once the database chose it, searches missed most of the
    /// nearest entries.
    /// </summary>
    private const string DropVectorIndexes = @"
DROP INDEX IF EXISTS idx_npc_memories_embedding_hnsw;
DROP INDEX IF EXISTS idx_world_kb_embedding_cosine;
";

    /// <summary>
    /// Let the database refuse values the game cannot use. Numbers outside the range are moved
    /// into it first; an unknown visibility stops the migration, as changing it could reveal a fact.
    /// </summary>
    private const string ValueConstraints = @"
UPDATE npc_needs SET level = least(greatest(level, 1), 5) WHERE level NOT BETWEEN 1 AND 5;
UPDATE npc_goals SET importance = least(greatest(importance, 1), 100) WHERE importance NOT BETWEEN 1 AND 100;

ALTER TABLE npc_needs DROP CONSTRAINT IF EXISTS ck_npc_needs_level;
ALTER TABLE npc_needs ADD CONSTRAINT ck_npc_needs_level CHECK (level BETWEEN 1 AND 5);

ALTER TABLE npc_goals DROP CONSTRAINT IF EXISTS ck_npc_goals_importance;
ALTER TABLE npc_goals ADD CONSTRAINT ck_npc_goals_importance CHECK (importance BETWEEN 1 AND 100);

ALTER TABLE world_kb DROP CONSTRAINT IF EXISTS ck_world_kb_visibility;
ALTER TABLE world_kb ADD CONSTRAINT ck_world_kb_visibility CHECK (visibility IN ('public', 'system', 'npc'));
";

    /// <summary>
    /// Memories written before their kind had a limit. Kinds set to 0 are kept forever.
    /// </summary>
    private static string ExpireOldMemories(JitRealm.Mud.Configuration.MemoryRetentionSettings retention)
    {
        static string Expire(string kind, int days) => $@"
UPDATE npc_memories SET expires_at = created_at + make_interval(days => {days})
WHERE kind = '{kind}' AND expires_at IS NULL AND {days} > 0;";

        return Expire("combat", retention.CombatDays)
            + Expire("witnessed_death", retention.WitnessedDeathDays)
            + Expire("gift_received", retention.GiftReceivedDays);
    }

    /// <summary>
    /// The schema as it was when migrations were introduced. Written so that it also brings
    /// databases from before that up to date. The vector columns are added outside the migrations.
    /// </summary>
    private const string BaseSchema = @"
CREATE TABLE IF NOT EXISTS npc_goals (
  npc_id        text NOT NULL,
  goal_type     text NOT NULL,
  target_player text NULL,
  params        jsonb NOT NULL DEFAULT '{}'::jsonb,
  status        text NOT NULL DEFAULT 'active',
  importance    int NOT NULL DEFAULT 50,
  updated_at    timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (npc_id, goal_type)
);
ALTER TABLE npc_goals ADD COLUMN IF NOT EXISTS importance int NOT NULL DEFAULT 50;
ALTER TABLE npc_goals ADD COLUMN IF NOT EXISTS goal_type text NOT NULL DEFAULT 'default';

-- The first version had one goal per NPC
DO $$
BEGIN
  IF (SELECT array_length(conkey, 1) FROM pg_constraint
      WHERE conname = 'npc_goals_pkey' AND conrelid = 'npc_goals'::regclass) = 1 THEN
    ALTER TABLE npc_goals DROP CONSTRAINT npc_goals_pkey;
    ALTER TABLE npc_goals ADD PRIMARY KEY (npc_id, goal_type);
  END IF;
END$$;

CREATE INDEX IF NOT EXISTS idx_npc_goals_target_player ON npc_goals (target_player);
CREATE INDEX IF NOT EXISTS idx_npc_goals_npc_importance ON npc_goals (npc_id, importance ASC);

CREATE TABLE IF NOT EXISTS npc_needs (
  npc_id     text NOT NULL,
  need_type  text NOT NULL,
  level      int  NOT NULL DEFAULT 1,
  params     jsonb NOT NULL DEFAULT '{}'::jsonb,
  status     text NOT NULL DEFAULT 'active',
  updated_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (npc_id, need_type)
);
CREATE INDEX IF NOT EXISTS idx_npc_needs_npc_level ON npc_needs (npc_id, level ASC);

-- survive used to be a goal; it is a need
INSERT INTO npc_needs (npc_id, need_type, level, params, status, updated_at)
SELECT npc_id, 'survive', 1, params, status, now()
FROM npc_goals
WHERE goal_type = 'survive'
ON CONFLICT (npc_id, need_type) DO NOTHING;
DELETE FROM npc_goals WHERE goal_type = 'survive';

CREATE TABLE IF NOT EXISTS npc_working_memory (
  id         bigserial PRIMARY KEY,
  npc_id     text NOT NULL,
  event_type text NOT NULL,
  content    text NOT NULL,
  actor_name text NULL,
  room_id    text NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  expires_at timestamptz NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_npc_working_memory_npc_created ON npc_working_memory (npc_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_npc_working_memory_expires_at ON npc_working_memory (expires_at);

-- The id is a GUID made by the application, so pgcrypto/uuid-ossp are not needed
CREATE TABLE IF NOT EXISTS npc_memories (
  id             uuid PRIMARY KEY,
  npc_id         text NOT NULL,
  subject_player text NULL,
  room_id        text NULL,
  area_id        text NULL,
  kind           text NOT NULL,
  importance     int  NOT NULL DEFAULT 50 CHECK (importance BETWEEN 0 AND 100),
  tags           text[] NOT NULL DEFAULT ARRAY[]::text[],
  content        text NOT NULL,
  created_at     timestamptz NOT NULL DEFAULT now(),
  expires_at     timestamptz NULL
);
CREATE INDEX IF NOT EXISTS idx_npc_memories_npc_created ON npc_memories (npc_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_npc_memories_npc_subject_created ON npc_memories (npc_id, subject_player, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_npc_memories_expires ON npc_memories (npc_id, expires_at);
CREATE INDEX IF NOT EXISTS idx_npc_memories_expires_at ON npc_memories (expires_at) WHERE expires_at IS NOT NULL;
CREATE INDEX IF NOT EXISTS idx_npc_memories_tags_gin ON npc_memories USING GIN (tags);

CREATE TABLE IF NOT EXISTS world_kb (
  key         text PRIMARY KEY,
  value       jsonb NOT NULL,
  tags        text[] NOT NULL DEFAULT ARRAY[]::text[],
  visibility  text NOT NULL DEFAULT 'public',
  updated_at  timestamptz NOT NULL DEFAULT now()
);
ALTER TABLE world_kb ADD COLUMN IF NOT EXISTS npc_ids text[] NULL;
ALTER TABLE world_kb ADD COLUMN IF NOT EXISTS summary text NULL;
CREATE INDEX IF NOT EXISTS idx_world_kb_tags_gin ON world_kb USING GIN (tags);
CREATE INDEX IF NOT EXISTS idx_world_kb_npc_ids_gin ON world_kb USING GIN (npc_ids);
";
}
