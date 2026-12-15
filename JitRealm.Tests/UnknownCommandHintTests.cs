using Xunit;

namespace JitRealm.Tests;

public sealed class UnknownCommandHintTests
{
    [Theory]
    [InlineData("mail", "post office")]
    [InlineData("fame", "hall of fame")]
    [InlineData("hall", "hall of fame")]
    public void APlaceBoundCommandSaysWhereItWorks(string command, string expected) =>
        Assert.Contains(expected, JitRealm.Mud.LocalCommandDispatcher.UnknownCommandMessage(command));

    [Fact]
    public void AnythingElseIsUnknown() =>
        Assert.StartsWith("Unknown command", JitRealm.Mud.LocalCommandDispatcher.UnknownCommandMessage("flibble"));
}
