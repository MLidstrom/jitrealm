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

    [Theory]
    [InlineData("127.0.0.1", true, false, true)]
    [InlineData("localhost", true, false, true)]
    [InlineData("any", true, false, false)]
    [InlineData("192.168.1.10", true, false, false)]
    [InlineData("any", true, true, true)]
    [InlineData("any", false, false, true)]
    public void TelnetOpensToOtherMachinesOnlyWhenAllowed(string bind, bool telnet, bool allowed, bool starts)
    {
        var settings = new DriverSettings();
        settings.Server.BindAddress = bind;
        settings.Server.TelnetEnabled = telnet;
        settings.Server.AllowPlaintextRemote = allowed;

        Assert.Equal(starts, settings.PlaintextRemoteError() is null);
    }

    /// <summary>Telnet sends passwords in clear text, so neither the code nor the repository's settings turn it on.</summary>
    [Fact]
    public void TelnetIsOffUnlessTurnedOn()
    {
        Assert.False(new DriverSettings().Server.TelnetEnabled);

        using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "appsettings.json")));
        Assert.False(file.RootElement.GetProperty("Server").GetProperty("TelnetEnabled").GetBoolean());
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
