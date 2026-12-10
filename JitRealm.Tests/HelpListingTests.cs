using JitRealm.Mud.Commands;
using Xunit;

namespace JitRealm.Tests;

public sealed class HelpListingTests
{
    [Theory]
    [InlineData("quit")]
    [InlineData("password")]
    [InlineData("sshkey")]
    public void CommandsHandledByTheServerAreListedInHelp(string name)
    {
        var registry = CommandFactory.CreateRegistry();

        Assert.Contains($"  {name}", registry.GetHelpSummary(isWizard: false));
        Assert.NotNull(registry.GetCommandHelp(name));
    }

    [Theory]
    [InlineData("exit")]
    [InlineData("q")]
    public void TheAliasesOfQuitFindItsHelp(string alias)
    {
        Assert.Contains("quit", CommandFactory.CreateRegistry().GetCommandHelp(alias));
    }

    [Fact]
    public void TheyAreNeverLookedUpForExecution()
    {
        // The server handles them before the registry; the registry must not take them over.
        var registry = CommandFactory.CreateRegistry();

        Assert.Null(registry.GetCommand("quit"));
        Assert.Null(registry.GetCommand("password"));
        Assert.Null(registry.GetCommand("sshkey"));
    }
}
