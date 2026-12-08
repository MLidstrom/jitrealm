using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class CommandLineOptionsTests
{
    private readonly DriverSettings _settings = new();
    private readonly List<string> _warnings = new();

    [Fact]
    public void Apply_ReadsPortAndCredentials()
    {
        var (player, password) = CommandLineOptions.Apply(
            new[] { "--server", "-p", "2323", "-u", "alice", "--password", "-secret" }, _settings, _warnings.Add);

        Assert.Equal(2323, _settings.Server.Port);
        Assert.Equal("alice", player);
        Assert.Equal("-secret", password);
        Assert.Empty(_warnings);
    }

    [Theory]
    [InlineData("--port")]
    [InlineData("--player")]
    [InlineData("-pw")]
    public void Apply_WarnsAboutFlagWithoutValue(string flag)
    {
        CommandLineOptions.Apply(new[] { "--server", flag }, _settings, _warnings.Add);

        Assert.Contains(flag, Assert.Single(_warnings));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("70000")]
    public void Apply_KeepsConfiguredPortWhenValueIsInvalid(string value)
    {
        var configured = _settings.Server.Port;

        CommandLineOptions.Apply(new[] { "--port", value }, _settings, _warnings.Add);

        Assert.Equal(configured, _settings.Server.Port);
        Assert.Single(_warnings);
    }
}
