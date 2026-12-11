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
/// <see cref="PostgresFactAttribute"/> for tests with several cases.
/// </summary>
public sealed class PostgresTheoryAttribute : TheoryAttribute
{
    public PostgresTheoryAttribute()
    {
        if (PostgresFixture.ServerConnectionString is null)
            Skip = $"Set {PostgresFixture.Variable} to a PostgreSQL server to run this test.";
    }
}

/// <summary>
/// An empty database of its own on the test server, dropped afterwards. The database
/// named in the variable (or in the server's own settings) is never used.
/// </summary>
internal sealed class PostgresTestDatabase : IAsyncDisposable
{
    private readonly string _name;

    private PostgresTestDatabase(string name, NpgsqlDataSource dataSource)
    {
        _name = name;
        DataSource = dataSource;
    }

    public NpgsqlDataSource DataSource { get; }

    public static async Task<PostgresTestDatabase> CreateAsync()
    {
        var name = $"jitrealm_test_{Guid.NewGuid():N}";
        await OnServerAsync($"CREATE DATABASE {name}");

        var builder = new NpgsqlDataSourceBuilder(
            new NpgsqlConnectionStringBuilder(PostgresFixture.ServerConnectionString) { Database = name }.ConnectionString);
        builder.UseVector();
        return new PostgresTestDatabase(name, builder.Build());
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await OnServerAsync($"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");
    }

    private static async Task OnServerAsync(string sql)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(PostgresFixture.ServerConnectionString) { Database = "postgres" };
        await using var connection = new NpgsqlConnection(connectionString.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>
/// One database with the real schema, shared by the tests of a class.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Variable = "JITREALM_TEST_PG";
    public const int Dimensions = 8;

    public static string? ServerConnectionString =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } value ? value : null;

    private PostgresTestDatabase? _database;

    public NpgsqlDataSource DataSource =>
        _database?.DataSource ?? throw new InvalidOperationException($"{Variable} is not set.");

    public MemorySettings Settings { get; } = new() { UsePgvector = true, EmbeddingDimensions = Dimensions };

    public async Task InitializeAsync()
    {
        // xUnit creates the fixture even when every test using it is skipped
        if (ServerConnectionString is null)
            return;

        _database = await PostgresTestDatabase.CreateAsync();
        await PostgresMemorySchema.EnsureAsync(DataSource, Settings, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        if (_database is not null)
            await _database.DisposeAsync();
    }
}
