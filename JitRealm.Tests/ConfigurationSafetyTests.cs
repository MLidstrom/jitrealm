using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public class ConfigurationSafetyTests
{
    [Fact]
    public async Task ARemoteDatabaseWithoutVerificationIsNotConnectedTo()
    {
        var settings = new MemorySettings
        {
            Enabled = true,
            ConnectionString = "Host=db.example.invalid;Database=jitrealm;Username=x;Password=y"
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => NpcMemorySystem.CreateAsync(settings));

        Assert.Contains("AllowUnverifiedRemote", error.Message);
    }

    [Fact]
    public void TheDefaultsAreValid()
    {
        Assert.Empty(new DriverSettings().Validate());
    }

    [Fact]
    public void ABadPortAndANegativeLimitAreReported()
    {
        var settings = new DriverSettings();
        settings.Server.Port = 70000;
        settings.Server.MaxConnections = -1;

        Assert.Equal(2, settings.Validate().Count);
    }

    [Fact]
    public async Task ANewAccountIsNeverAWizard()
    {
        var directory = Directory.CreateTempSubdirectory("jitrealm-wizard-").FullName;
        try
        {
            var settings = new DriverSettings();
            settings.Paths.PlayersDirectory = directory;
            var accounts = new PlayerAccountService(settings);

            await accounts.CreateAccountAsync("alice", "right-password");

            Assert.False((await accounts.LoadPlayerDataAsync("alice"))!.IsWizard);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
