using System.Threading.Channels;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pgvector;
using Pgvector.Npgsql;

namespace JitRealm.Mud.AI;

/// <summary>
/// Driver-owned persistent memory/goals system backed by PostgreSQL (optionally with pgvector).
/// This is not exposed through IMudContext to world code; it is consumed by driver systems.
/// </summary>
public sealed class NpcMemorySystem : IAsyncDisposable
{
    private readonly MemorySettings _settings;
    private readonly NpgsqlDataSource? _dataSource;
    private readonly MemoryEmbedder? _embedder;

    public INpcMemoryStore NpcMemory { get; }
    public IWorldKnowledgeBase WorldKnowledge { get; }
    public INpcGoalStore Goals { get; }
    public INpcNeedStore Needs { get; }
    public INpcEventStore Events { get; }
    public INpcSummaryStore Summaries { get; }

    internal MemorySettings Settings => _settings;
    public int DefaultMemoryTopK => _settings.DefaultMemoryTopK;
    public int DefaultKbTopK => _settings.DefaultKbTopK;
    public int CandidateLimit => _settings.CandidateLimit;
    public MemoryRetentionSettings Retention => _settings.Retention;

    private readonly Channel<NpcMemoryWrite> _writeQueue;
    private readonly Channel<NpcEvent> _eventQueue;
    private long _eventsQueued;
    private long _eventsWritten;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _writerTask;
    private readonly Task _eventWriterTask;
    private Task? _purgeTask;

    /// <summary>How long shutdown waits for queued writes to reach the database.</summary>
    internal TimeSpan ShutdownDrainTimeout { get; set; } = TimeSpan.FromSeconds(5);

    private NpcMemorySystem(
        MemorySettings settings,
        NpgsqlDataSource? dataSource,
        MemoryEmbedder? embedder,
        INpcMemoryStore npcMemory,
        IWorldKnowledgeBase worldKnowledge,
        INpcGoalStore goals,
        INpcNeedStore needs,
        INpcEventStore events,
        INpcSummaryStore summaries)
    {
        _settings = settings;
        _dataSource = dataSource;
        _embedder = embedder;

        NpcMemory = npcMemory;
        WorldKnowledge = worldKnowledge;
        Goals = goals;
        Needs = needs;
        Events = events;
        Summaries = summaries;

        _writeQueue = Channel.CreateBounded<NpcMemoryWrite>(new BoundedChannelOptions(Math.Max(100, _settings.MaxWriteQueue))
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        _writerTask = Task.Run(() => MemoryWriterLoopAsync(_cts.Token));

        _eventQueue = Channel.CreateBounded<NpcEvent>(new BoundedChannelOptions(Math.Max(100, _settings.MaxWriteQueue))
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        }, _ => Interlocked.Increment(ref _eventsWritten));

        _eventWriterTask = Task.Run(() => EventWriterLoopAsync(_cts.Token));
    }

    /// <summary>
    /// A memory system on top of other stores than PostgreSQL, used by the tests.
    /// </summary>
    internal static NpcMemorySystem WithStores(
        INpcMemoryStore npcMemory,
        IWorldKnowledgeBase worldKnowledge,
        INpcGoalStore goals,
        INpcNeedStore needs,
        INpcEventStore events,
        INpcSummaryStore summaries,
        MemorySettings? settings = null) =>
        new(settings ?? new MemorySettings(), null, null, npcMemory, worldKnowledge, goals, needs, events, summaries);

    public static async Task<NpcMemorySystem> CreateAsync(MemorySettings settings, ILlmService? llmService = null, CancellationToken cancellationToken = default)
    {
        if (!settings.Enabled)
            throw new InvalidOperationException("Memory system is disabled.");

        var connectionString = settings.GetEffectiveConnectionString();
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Memory.ConnectionString must be set or JITREALM_PG_* environment variables must be configured when Memory.Enabled is true.");

        // Log connection info (masked password)
        var maskedConnStr = MaskPassword(connectionString);
        Log.For("Memory").LogInformation("Connecting to: {ConnectionString}", maskedConnStr);
        if (UnverifiedConnectionWarning(connectionString) is { } warning)
        {
            if (!settings.AllowUnverifiedRemote)
                throw new InvalidOperationException($"{warning} To connect anyway, set Memory.AllowUnverifiedRemote=true.");
            Log.For("Memory").LogWarning("{Warning}", warning);
        }

        // Try to create database if it doesn't exist
        await EnsureDatabaseExistsAsync(connectionString, cancellationToken);

        // NpgsqlDataSource enables pooling and is the recommended modern approach.
        var builder = new NpgsqlDataSourceBuilder(connectionString);

        // Register pgvector type mappings (safe even if extension isn't installed yet).
        if (settings.UsePgvector)
            builder.UseVector();

        var dataSource = builder.Build();

        // Ensure schema exists (idempotent).
        Log.For("Memory").LogInformation("Creating tables if needed");
        var pgvectorEnabled = await PostgresMemorySchema.EnsureAsync(dataSource, settings, cancellationToken);
        Log.For("Memory").LogInformation("Schema ready (pgvector: {Pgvector})", pgvectorEnabled ? "enabled" : "disabled");

        var embedder = pgvectorEnabled && llmService?.IsEmbeddingEnabled == true
            ? new MemoryEmbedder(llmService, settings.EmbeddingDimensions)
            : null;

        return new NpcMemorySystem(
            settings,
            dataSource,
            embedder,
            new PostgresNpcMemoryStore(dataSource, settings, pgvectorEnabled),
            new PostgresWorldKnowledgeBase(dataSource, pgvectorEnabled, embedder, settings.Recall),
            new PostgresNpcGoalStore(dataSource),
            new PostgresNpcNeedStore(dataSource),
            new PostgresNpcEventStore(dataSource),
            new PostgresNpcSummaryStore(dataSource));
    }

    /// <summary>The connection string as it may be logged.</summary>
    internal static string MaskPassword(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (!string.IsNullOrEmpty(builder.Password))
            builder.Password = "***";
        return builder.ToString();
    }

    /// <summary>
    /// A warning when the database is on another machine and the connection does not check who
    /// answers. Below VerifyFull, Npgsql accepts any certificate or none.
    /// </summary>
    internal static string? UnverifiedConnectionWarning(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var hosts = (builder.Host ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (builder.SslMode == SslMode.VerifyFull || hosts.All(IsThisMachine))
            return null;

        return $"The database is not on this machine and SSL Mode is {builder.SslMode}, which does not verify the server. " +
               "Set JITREALM_PG_SSLMODE=VerifyFull (or SSL Mode in Memory.ConnectionString).";
    }

    // A path is a Unix socket
    private static bool IsThisMachine(string host) =>
        host.StartsWith('/')
        || host.Split(':')[0].Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || System.Net.IPAddress.TryParse(host, out var address) && System.Net.IPAddress.IsLoopback(address);

    private static async Task EnsureDatabaseExistsAsync(string connectionString, CancellationToken cancellationToken)
    {
        // Parse connection string to extract database name
        var connBuilder = new NpgsqlConnectionStringBuilder(connectionString);
        var targetDatabase = connBuilder.Database;

        if (string.IsNullOrWhiteSpace(targetDatabase))
            return; // No database specified, let normal connection fail

        // Connect to 'postgres' database to check/create target database
        connBuilder.Database = "postgres";
        var adminConnStr = connBuilder.ToString();

        try
        {
            await using var conn = new NpgsqlConnection(adminConnStr);
            await conn.OpenAsync(cancellationToken);

            // Check if database exists
            await using var checkCmd = new NpgsqlCommand(
                "SELECT 1 FROM pg_database WHERE datname = @db",
                conn);
            checkCmd.Parameters.AddWithValue("db", targetDatabase);

            var exists = await checkCmd.ExecuteScalarAsync(cancellationToken);
            if (exists is null)
            {
                Log.For("Memory").LogInformation("Database '{Database}' does not exist. Creating", targetDatabase);
                // CREATE DATABASE cannot be parameterized, but we control the name
                await using var createCmd = new NpgsqlCommand(
                    $"CREATE DATABASE \"{targetDatabase.Replace("\"", "\"\"")}\"",
                    conn);
                await createCmd.ExecuteNonQueryAsync(cancellationToken);
                Log.For("Memory").LogInformation("Database '{Database}' created", targetDatabase);
            }
        }
        catch (Exception ex)
        {
            Log.For("Memory").LogWarning(ex, "Could not verify/create database");
            // Continue anyway - the main connection will fail with a clearer error if DB doesn't exist
        }
    }

    /// <summary>
    /// Enqueue a memory write to be persisted asynchronously.
    /// Uses a bounded queue (DropOldest) to protect the game loop.
    /// </summary>
    public bool TryEnqueueMemoryWrite(NpcMemoryWrite write) =>
        _writeQueue.Writer.TryWrite(write);

    /// <summary>
    /// Enqueue a history row to be persisted asynchronously.
    /// Uses a bounded queue (DropOldest) to protect the game loop.
    /// </summary>
    public bool TryEnqueueEvent(NpcEvent entry)
    {
        Interlocked.Increment(ref _eventsQueued);
        if (_eventQueue.Writer.TryWrite(entry))
            return true;

        Interlocked.Increment(ref _eventsWritten);
        return false;
    }

    /// <summary>Wait until what is queued now has been written, at most for the shutdown timeout.</summary>
    public async Task FlushEventsAsync(CancellationToken cancellationToken = default)
    {
        var target = Interlocked.Read(ref _eventsQueued);
        var deadline = DateTime.UtcNow + ShutdownDrainTimeout;
        while (Interlocked.Read(ref _eventsWritten) < target && DateTime.UtcNow < deadline)
            await Task.Delay(20, cancellationToken);
    }

    /// <summary>Size and row counts of the database, or null without one.</summary>
    public async Task<DatabaseUsage?> GetDatabaseUsageAsync(CancellationToken cancellationToken = default) =>
        _dataSource is null ? null : await PostgresUsage.ReadAsync(_dataSource, cancellationToken);

    /// <summary>
    /// Generate an embedding vector for query text (for semantic recall).
    /// Returns null if embeddings are not enabled/available.
    /// </summary>
    public Task<Vector?> EmbedQueryAsync(string text, CancellationToken cancellationToken = default) =>
        _embedder?.EmbedAsync(text, cancellationToken) ?? Task.FromResult<Vector?>(null);

    /// <summary>
    /// Embed the memories and knowledge-base entries that were stored without an embedding.
    /// Returns null if embeddings are not available (no pgvector or no embedding model).
    /// </summary>
    public Task<EmbeddingBackfillResult>? BackfillEmbeddingsAsync(Action<string> report, CancellationToken cancellationToken = default) =>
        _dataSource is null || _embedder is null
            ? null
            : EmbeddingBackfill.RunAsync(_dataSource, _embedder, report, cancellationToken);

    /// <summary>
    /// Whether semantic embedding search is available.
    /// </summary>
    public bool IsSemanticSearchEnabled => _embedder is not null;

    /// <summary>
    /// Remove expired and surplus memories now and then once per interval, until disposed.
    /// Called when the game starts; one-off tools such as --seed-kb do not delete anything.
    /// </summary>
    public void StartPurging()
    {
        if (_purgeTask is not null || _settings.PurgeIntervalMinutes <= 0)
            return;

        // PeriodicTimer has an upper limit; a week is more than any sensible interval.
        var interval = TimeSpan.FromMinutes(Math.Min(_settings.PurgeIntervalMinutes, 7 * 24 * 60));
        _purgeTask = Task.Run(() => PurgeLoopAsync(interval, _cts.Token));
    }

    internal bool IsPurging => _purgeTask is not null;

    private async Task PurgeLoopAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                try
                {
                    await PurgeOnceAsync(cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log.For("Memory").LogError(ex, "Purge failed");
                }
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down
        }
    }

    private async Task PurgeOnceAsync(CancellationToken cancellationToken)
    {
        var days = _settings.Retention.EventDays;
        var events = await Events.PurgeAsync(
            days > 0 ? DateTimeOffset.UtcNow.AddDays(-days) : DateTimeOffset.MinValue,
            _settings.MaxEventsPerNpc, cancellationToken);
        var expired = await NpcMemory.PurgeExpiredAsync(cancellationToken);
        var surplus = _settings.MaxMemoriesPerNpc > 0
            ? await NpcMemory.TrimPerNpcAsync(_settings.MaxMemoriesPerNpc, cancellationToken)
            : 0;

        if (events + expired + surplus > 0)
        {
            Log.For("Memory").LogInformation(
                "Purged {Events} history rows, {Expired} expired memories and {Surplus} over the per-NPC limit",
                events, expired, surplus);
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            // Let the writers finish what is queued before they are told to stop
            _writeQueue.Writer.TryComplete();
            _eventQueue.Writer.TryComplete();
            var drained = Task.WhenAll(_writerTask, _eventWriterTask);
            await Task.WhenAny(drained, Task.Delay(ShutdownDrainTimeout));

            _cts.Cancel();
            await drained;
            if (_purgeTask is not null)
                await _purgeTask;
        }
        catch
        {
            // Ignore background worker exceptions on shutdown
        }
        finally
        {
            _cts.Dispose();
        }

        if (_dataSource is not null)
            await _dataSource.DisposeAsync();
    }

    private async Task MemoryWriterLoopAsync(CancellationToken cancellationToken)
    {
        // Soft rate-limit per process to avoid hammering Postgres.
        var maxWritesPerSecond = Math.Max(1, _settings.MaxWritesPerSecond);
        var minDelayMs = (int)Math.Max(0, 1000.0 / maxWritesPerSecond);

        while (!cancellationToken.IsCancellationRequested)
        {
            NpcMemoryWrite write;
            try
            {
                write = await _writeQueue.Reader.ReadAsync(cancellationToken);
            }
            catch
            {
                break;
            }

            try
            {
                if (_embedder is not null && write.Embedding is null)
                    write = write with { Embedding = await _embedder.EmbedAsync(write.Content, cancellationToken) };

                await NpcMemory.AddAsync(write, cancellationToken);
            }
            catch (Exception ex)
            {
                Log.For("Memory").LogError(ex, "Write failed");
            }

            if (minDelayMs > 0)
            {
                try
                {
                    await Task.Delay(minDelayMs, cancellationToken);
                }
                catch
                {
                    break;
                }
            }
        }
    }

    private async Task EventWriterLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NpcEvent entry;
            try
            {
                entry = await _eventQueue.Reader.ReadAsync(cancellationToken);
            }
            catch
            {
                break;
            }

            try
            {
                await Events.AddAsync(entry, cancellationToken);
            }
            catch (Exception ex)
            {
                Log.For("Memory").LogError(ex, "History write failed");
            }
            finally
            {
                Interlocked.Increment(ref _eventsWritten);
            }
        }
    }
}
