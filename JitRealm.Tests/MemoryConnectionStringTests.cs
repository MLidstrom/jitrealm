using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Npgsql;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The connection string built from JITREALM_PG_*. No other test reads those variables.
/// </summary>
public sealed class MemoryConnectionStringTests : IDisposable
{
    private const string Awkward = "p;ass=w'ord\"; Host=elsewhere";

    private readonly Dictionary<string, string?> _before = new();

    [Fact]
    public void APasswordWithSemicolonsAndQuotesArrivesUnchanged()
    {
        Set("JITREALM_PG_HOST", "db.example");
        Set("JITREALM_PG_PORT", "6543");
        Set("JITREALM_PG_DATABASE", "realm");
        Set("JITREALM_PG_USER", "mud");
        Set("JITREALM_PG_PASSWORD", Awkward);

        var read = new NpgsqlConnectionStringBuilder(new MemorySettings().GetEffectiveConnectionString());

        Assert.Equal(("db.example", 6543, "realm", "mud", Awkward), (read.Host, read.Port, read.Database, read.Username, read.Password));
    }

    [Fact]
    public void TheLoggedStringShowsNoPartOfThePassword()
    {
        var connectionString = new NpgsqlConnectionStringBuilder { Host = "db.example", Password = Awkward }.ToString();

        var logged = NpcMemorySystem.MaskPassword(connectionString);

        Assert.DoesNotContain("p;ass", logged);
        Assert.DoesNotContain("elsewhere", logged);
        Assert.Contains("db.example", logged);
    }

    public void Dispose()
    {
        foreach (var (name, value) in _before)
            Environment.SetEnvironmentVariable(name, value);
    }

    private void Set(string name, string value)
    {
        _before.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }
}
