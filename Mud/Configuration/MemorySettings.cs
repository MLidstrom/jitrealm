using Npgsql;

namespace JitRealm.Mud.Configuration;

/// <summary>
/// Configuration for persistent NPC goals/memory and shared world knowledge base.
/// Backed by PostgreSQL (optionally with pgvector enabled).
/// </summary>
public sealed class MemorySettings
{
    /// <summary>
    /// Enable the memory system. When disabled, NPCs will not persist long-term memory or goals.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// PostgreSQL connection string for memory storage.
    /// Example: "Host=localhost;Port=5432;Username=jitrealm;Password=...;Database=jitrealm"
    /// If empty, will be built from environment variables (JITREALM_PG_HOST, etc.)
    /// </summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>
    /// Gets the effective connection string, building from environment variables if not explicitly set.
    /// </summary>
    public string GetEffectiveConnectionString()
    {
        if (!string.IsNullOrWhiteSpace(ConnectionString))
            return ConnectionString;

        // Build from environment variables
        var host = Environment.GetEnvironmentVariable("JITREALM_PG_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("JITREALM_PG_PORT") ?? "5432";
        var database = Environment.GetEnvironmentVariable("JITREALM_PG_DATABASE") ?? "jitrealm";
        var user = Environment.GetEnvironmentVariable("JITREALM_PG_USER");
        var password = Environment.GetEnvironmentVariable("JITREALM_PG_PASSWORD");

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
            return ""; // Cannot build connection string without credentials

        // The builder quotes values, so a password may hold ';' and quotes
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Database = database,
            Username = user,
            Password = password
        };
        builder["Port"] = port;

        // A database on another machine should be reached with VerifyFull
        var sslMode = Environment.GetEnvironmentVariable("JITREALM_PG_SSLMODE");
        if (!string.IsNullOrWhiteSpace(sslMode))
            builder["SSL Mode"] = sslMode;

        return builder.ToString();
    }

    /// <summary>
    /// Allow a database on another machine without VerifyFull, where the server is not checked
    /// and the connection may be unencrypted. Off: the memory system does not start then.
    /// </summary>
    public bool AllowUnverifiedRemote { get; set; }

    /// <summary>
    /// If true, the driver will attempt to create/use the pgvector extension and store embeddings.
    /// </summary>
    public bool UsePgvector { get; set; } = true;

    /// <summary>
    /// Embedding vector dimensions (must match the embedding model you use).
    /// </summary>
    public int EmbeddingDimensions { get; set; } = 1024;

    /// <summary>
    /// Maximum items kept in the in-process write queue before backpressure/drops occur.
    /// </summary>
    public int MaxWriteQueue { get; set; } = 10000;

    /// <summary>
    /// Maximum number of memory writes per second per process (soft cap).
    /// </summary>
    public int MaxWritesPerSecond { get; set; } = 200;

    /// <summary>
    /// Maximum number of candidate memories to fetch before reranking (for hybrid retrieval).
    /// </summary>
    public int CandidateLimit { get; set; } = 500;

    /// <summary>
    /// Default maximum memories returned per retrieval.
    /// </summary>
    public int DefaultMemoryTopK { get; set; } = 10;

    /// <summary>
    /// Default maximum KB facts returned per retrieval.
    /// </summary>
    public int DefaultKbTopK { get; set; } = 5;

    /// <summary>
    /// Minutes between removals of expired and surplus memories. 0 turns the removal off.
    /// </summary>
    public int PurgeIntervalMinutes { get; set; } = 60;

    /// <summary>
    /// Most long-term memories kept per NPC; the least important and oldest go first. 0 means no limit.
    /// </summary>
    public int MaxMemoriesPerNpc { get; set; } = 1000;

    /// <summary>
    /// How memories and knowledge-base entries are ranked when an NPC recalls them.
    /// </summary>
    public RecallSettings Recall { get; set; } = new();

    /// <summary>
    /// How long each kind of memory is kept.
    /// </summary>
    public MemoryRetentionSettings Retention { get; set; } = new();

    /// <summary>History rows kept per NPC in the database (0 = no limit).</summary>
    public int MaxEventsPerNpc { get; set; } = 2000;

    /// <summary>Let the model keep a short text per NPC and player, which is never purged.</summary>
    public bool PlayerSummaries { get; set; } = true;

    /// <summary>History rows about the player before the text is rewritten; fewer are taken in after a day.</summary>
    public int SummaryMinRows { get; set; } = 8;

    /// <summary>Least time between two rewrites of the same text.</summary>
    public int SummaryMinIntervalMinutes { get; set; } = 30;
}

/// <summary>
/// Ranking of recalled memories and knowledge: a score of similarity to the question, importance
/// and freshness. Entries whose similarity is below <see cref="MinSimilarity"/> are left out.
/// </summary>
public sealed class RecallSettings
{
    /// <summary>Weight of the cosine similarity between the question and the entry (0-1).</summary>
    public double SimilarityWeight { get; set; } = 0.6;

    /// <summary>Weight of a memory's importance (0-100 scaled to 0-1). Not used for knowledge-base entries.</summary>
    public double ImportanceWeight { get; set; } = 0.25;

    /// <summary>Weight of freshness: 1 for new, 0.5 at <see cref="RecencyHalfLifeDays"/>, falling off after that.</summary>
    public double RecencyWeight { get; set; } = 0.15;

    /// <summary>
    /// Lowest cosine similarity an entry with an embedding needs. Measured with mxbai-embed-large:
    /// related text 0.68-0.77, loosely related 0.46-0.55, unrelated 0.32-0.51 (the higher values
    /// share a name with the question), so 0.45 drops the clearly unrelated.
    /// Each model has its own scale: nomic-embed-text gives higher values and needs 0.50.
    /// </summary>
    public double MinSimilarity { get; set; } = 0.45;

    /// <summary>Days until freshness has fallen to half.</summary>
    public double RecencyHalfLifeDays { get; set; } = 30;

    /// <summary>Added to a knowledge-base entry's score when it carries one of the wanted tags.</summary>
    public double TagBoost { get; set; } = 0.1;

    /// <summary>Weights as a number SQL can read; a bad setting cannot reach the query as text.</summary>
    internal static string Num(double v) =>
        (double.IsFinite(v) ? v : 0).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
}


