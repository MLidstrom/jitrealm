using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Xunit;

namespace JitRealm.Tests;

public sealed class UsageTests
{
    [Fact]
    public async Task UsageIsMeasuredAndWrittenToTheLog()
    {
        var root = Directory.CreateTempSubdirectory("jitrealm-usage-").FullName;
        try
        {
            using var world = await TestWorld.CreateAsync();
            var settings = new DriverSettings();
            settings.Paths.SaveDirectory = Path.Combine(root, "save");
            settings.Paths.PlayersDirectory = Path.Combine(root, "players");
            Directory.CreateDirectory(settings.Paths.PlayersDirectory);
            File.WriteAllText(Path.Combine(settings.Paths.PlayersDirectory, "a.json"), new string('x', 2048));
            world.State.History.Record(new NpcEvent("npcs/a.cs#000001", world.State.Clock.Now, "speech", null, null, null, "hi"));
            var report = new UsageReport(world.State, settings, root);

            var usage = await report.MeasureAsync();
            await report.WriteLogAsync();

            Assert.Equal(2048, usage.PlayerBytes);
            Assert.Equal(1, usage.HistoryRows);
            Assert.True(usage.WorkingSetBytes > 0);
            Assert.Null(usage.Database);
            Assert.Contains("Database: not in use", UsageReport.Describe(usage));
            Assert.Contains("players=2kB", File.ReadAllText(report.LogPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ALlmLogOverItsLimitIsStartedOver()
    {
        var root = Directory.CreateTempSubdirectory("jitrealm-llmlog-").FullName;
        try
        {
            var path = Path.Combine(root, "llm.log");
            using (var logger = new LlmDebugLogger(new LlmSettings { DebugEnabled = true, DebugLogPath = path, DebugMaxMegabytes = 1 }))
            {
                for (var i = 0; i < 1100; i++)
                    logger.Log(new string('x', 1024));
            }

            Assert.True(new FileInfo(path + ".1").Length > 1024 * 1024);
            Assert.True(new FileInfo(path).Length < 1024 * 1024);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [PostgresFact]
    public async Task TheDatabaseIsMeasuredTableByTable()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        await database.ExecuteAsync("CREATE TABLE things (id int); INSERT INTO things VALUES (1), (2);");

        var usage = await PostgresUsage.ReadAsync(database.DataSource, CancellationToken.None);

        Assert.True(usage.Bytes > 0);
        Assert.Equal(2, Assert.Single(usage.Tables).Rows);
        Assert.Null(usage.MemoriesWithoutEmbedding);
    }
}
