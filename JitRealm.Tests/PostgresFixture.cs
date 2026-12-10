using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Npgsql;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Runs a test only when JITREALM_TEST_PG names a PostgreSQL server, with credentials that may
/// create databases and with pgvector installed.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (PostgresFixture.ServerConnectionString is null)
            Skip = $"Set {PostgresFixture.Variable} to a PostgreSQL server to run this test.";
    }
}

/// <summary>
/// A database of its own on the test server, with the real schema, dropped afterwards. The database
/// named in the variable (or in the server's own settings) is never used.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Variable = "JITREALM_TEST_PG";
    public const int Dimensions = 8;

    public static string? ServerConnectionString =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value ? value : null;

    private readonly string _database = $"jitrealm_test_{Guid.NewGuid():N}";
    private NpgsqlDataSource? _dataSource;

    public NpgsqlDataSource DataSource => _dataSource ?? throw new InvalidOperationException($"{Variable} is not set.");

    public MemorySettings Settings { get; } = new() { UsePgvector = true, EmbeddingDimensions = Dimensions };

    public async Task InitializeAsync()
    {
        // xUnit creates the fixture even when every test using it is skipped
        if (ServerConnectionString is null)
            return;

        await OnServerAsync($"CREATE DATABASE {_database}");

        var builder = new NpgsqlDataSourceBuilder(
            new NpgsqlConnectionStringBuilder(ServerConnectionString) { Database = _database }.ConnectionString);
        builder.UseVector();
        _dataSource = builder.Build();

        await PostgresMemorySchema.EnsureAsync(_dataSource, Settings, CancellationToken.None);
        // The vector type did not exist when the first connection read the type catalog
        await _dataSource.ReloadTypesAsync();
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is null)
            return;

        await _dataSource.DisposeAsync();
        await OnServerAsync($"DROP DATABASE IF EXISTS {_database} WITH (FORCE)");
    }

    private static async Task OnServerAsync(string sql)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(ServerConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(connectionString.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
