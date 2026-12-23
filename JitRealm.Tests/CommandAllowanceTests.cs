using JitRealm.Mud.Network;
using Xunit;

namespace JitRealm.Tests;

public sealed class CommandAllowanceTests
{
    [Fact]
    public void ABurstIsFollowedByASteadyRate()
    {
        long now = 1000;
        var allowance = new CommandAllowance(() => now);

        // Looking without spending, as on the ticks while a line is being typed, costs nothing
        for (var i = 0; i < 100; i++)
            Assert.True(allowance.CanRun);

        for (var i = 0; i < 20; i++)
        {
            Assert.True(allowance.CanRun);
            allowance.Spend();
        }

        Assert.False(allowance.CanRun);
        now += 200;
        Assert.True(allowance.CanRun);
    }
}
