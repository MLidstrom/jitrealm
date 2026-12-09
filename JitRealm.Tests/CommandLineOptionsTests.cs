using System.Net;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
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

    [Fact]
    public void Apply_ReadsBindAddress()
    {
        CommandLineOptions.Apply(new[] { "--server", "-b", "any" }, _settings, _warnings.Add);

        Assert.Equal("any", _settings.Server.BindAddress);
    }

    [Fact]
    public void BindAddress_DefaultsToThisMachineOnly()
    {
        Assert.Equal(IPAddress.Loopback, TelnetServer.ParseBindAddress(_settings.Server.BindAddress, _warnings.Add));
        Assert.Empty(_warnings);
    }

    [Theory]
    [InlineData("any", "0.0.0.0")]
    [InlineData("*", "0.0.0.0")]
    [InlineData("localhost", "127.0.0.1")]
    [InlineData("192.168.1.5", "192.168.1.5")]
    [InlineData("::1", "::1")]
    public void BindAddress_UnderstandsAddressesAndKeywords(string text, string expected)
    {
        Assert.Equal(IPAddress.Parse(expected), TelnetServer.ParseBindAddress(text, _warnings.Add));
        Assert.Empty(_warnings);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("")]
    public void BindAddress_FallsBackToThisMachineOnWarning(string text)
    {
        Assert.Equal(IPAddress.Loopback, TelnetServer.ParseBindAddress(text, _warnings.Add));
        Assert.Single(_warnings);
    }

    [Fact]
    public void PlaintextWarning_IsSilentOnThisMachine()
    {
        Assert.Null(TelnetServer.PlaintextWarning(IPAddress.Loopback));
        Assert.Null(TelnetServer.PlaintextWarning(IPAddress.IPv6Loopback));
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("192.168.1.10")]
    public void PlaintextWarning_NamesClearTextWhenReachableFromOutside(string address)
    {
        var warning = TelnetServer.PlaintextWarning(IPAddress.Parse(address));

        Assert.NotNull(warning);
        Assert.Contains("clear text", warning);
    }
}
