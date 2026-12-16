using JitRealm.Mud.Security;
using Xunit;

namespace JitRealm.Tests;

public class HookQuarantineTests
{
    [Fact]
    public void AHookThatKeepsTimingOutIsNotRunAgain()
    {
        const string context = "Heartbeat in quarantine-test";
        var timeout = TimeSpan.FromMilliseconds(20);
        var started = 0;

        for (var i = 0; i < SafeInvoker.MaxTimeouts + 2; i++)
        {
            using var release = new ManualResetEventSlim();
            using var done = new ManualResetEventSlim();
            var before = started;
            Assert.False(SafeInvoker.TryInvokeWithTimeout(() =>
            {
                Interlocked.Increment(ref started);
                release.Wait(TimeSpan.FromSeconds(10));
                done.Set();
            }, timeout, context));
            release.Set();
            if (i < SafeInvoker.MaxTimeouts)
            {
                Assert.True(done.Wait(TimeSpan.FromSeconds(10)));
                Thread.Sleep(50); // let the task itself finish, or the next call is skipped
            }
        }

        Assert.Equal(SafeInvoker.MaxTimeouts, started);
        Assert.Contains(context, SafeInvoker.Quarantined);
    }
}
