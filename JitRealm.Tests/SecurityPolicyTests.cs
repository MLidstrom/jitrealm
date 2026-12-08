using JitRealm.Mud.Configuration;
using JitRealm.Mud.Security;
using Xunit;

namespace JitRealm.Tests;

public sealed class SecurityPolicyTests
{
    [Fact]
    public void From_UsesConfiguredTimeouts()
    {
        var policy = SecurityPolicy.From(new SecuritySettings
        {
            HookTimeoutMs = 100,
            CallOutTimeoutMs = 200,
            HeartbeatTimeoutMs = 300
        });

        Assert.Equal(TimeSpan.FromMilliseconds(100), policy.HookTimeout);
        Assert.Equal(TimeSpan.FromMilliseconds(200), policy.CalloutTimeout);
        Assert.Equal(TimeSpan.FromMilliseconds(300), policy.HeartbeatTimeout);
    }

    [Fact]
    public void From_DefaultSettingsMatchDefaultPolicy()
    {
        var policy = SecurityPolicy.From(new SecuritySettings());

        Assert.Equal(SecurityPolicy.Default.HookTimeout, policy.HookTimeout);
        Assert.Equal(SecurityPolicy.Default.CalloutTimeout, policy.CalloutTimeout);
        Assert.Equal(SecurityPolicy.Default.HeartbeatTimeout, policy.HeartbeatTimeout);
    }

    [Fact]
    public void From_IgnoresNonPositiveValues()
    {
        var policy = SecurityPolicy.From(new SecuritySettings { HookTimeoutMs = 0 });

        Assert.Equal(SecurityPolicy.Default.HookTimeout, policy.HookTimeout);
    }

    // Only the heartbeat timeout is changed: no other test invokes heartbeats.
    [Fact]
    public void SafeInvoker_UsesAssignedPolicy()
    {
        var original = SafeInvoker.Policy;
        using var release = new ManualResetEventSlim();
        try
        {
            SafeInvoker.Policy = new SecurityPolicy { HeartbeatTimeout = TimeSpan.FromMilliseconds(50) };

            Assert.False(SafeInvoker.TryInvokeHeartbeat(() => release.Wait(TimeSpan.FromSeconds(2)), "test"));
        }
        finally
        {
            release.Set();
            SafeInvoker.Policy = original;
        }
    }
}
