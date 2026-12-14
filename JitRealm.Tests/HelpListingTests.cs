using JitRealm.Mud.Commands;
using Xunit;

namespace JitRealm.Tests;

public sealed class HelpListingTests
{
    [Theory]
    [InlineData("quit")]
    [InlineData("password")]
    [InlineData("sshkey")]
    [InlineData("desc")]
    [InlineData("title")]
    [InlineData("bio")]
    [InlineData("profile")]
    [InlineData("ignore")]
    [InlineData("unignore")]
    [InlineData("pose")]
    [InlineData("report")]
    [InlineData("friends")]
    [InlineData("join")]
    [InlineData("guide")]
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

    [Fact]
    public async Task HelpSocialExplainsTheSocialCommandsAndTheGeneralHelpPointsToIt()
    {
        var world = await TestWorld.CreateAsync();
        try
        {
            var help = new JitRealm.Mud.Commands.Utility.HelpCommand(CommandFactory.CreateRegistry());

            await world.RunAsync(help, "player", "help social");
            Assert.Contains(world.Output, text => text.Contains("friends") && text.Contains("ignore") && text.Contains("pose"));

            world.Output.Clear();
            await world.RunAsync(help, "player", "help");
            Assert.Contains(world.Output, text => text.Contains("help social"));
        }
        finally
        {
            world.Dispose();
        }
    }

    [Fact]
    public async Task TheGuideTellsANewcomerTheFirstSteps()
    {
        var world = await TestWorld.CreateAsync();
        try
        {
            await world.RunAsync(new JitRealm.Mud.Commands.Utility.GuideCommand(), "player", "guide");

            Assert.Contains(world.Output, text => text.Contains("village square") && text.Contains("help social"));
        }
        finally
        {
            world.Dispose();
        }
    }

    [Fact]
    public void OnlyAPlayerWithNoSavedPlayTimeIsWelcomedAndOnlyOnce()
    {
        var fresh = new JitRealm.Mud.DictionaryStateStore();
        Assert.True(JitRealm.Mud.Social.Newcomer.ShouldWelcome(fresh));
        Assert.False(JitRealm.Mud.Social.Newcomer.ShouldWelcome(fresh));

        var veteran = new JitRealm.Mud.DictionaryStateStore();
        veteran.Set("total_playtime", TimeSpan.FromHours(3).Ticks);
        Assert.False(JitRealm.Mud.Social.Newcomer.ShouldWelcome(veteran));
    }
}
