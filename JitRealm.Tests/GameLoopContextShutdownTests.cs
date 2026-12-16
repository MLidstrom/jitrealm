using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public class GameLoopContextShutdownTests
{
    [Fact]
    public void WhatFinishesAfterTheLoopHasEndedStillRuns()
    {
        SynchronizationContext? context = null;
        GameLoopContext.Run(() =>
        {
            context = SynchronizationContext.Current;
            return Task.CompletedTask;
        });

        using var posted = new ManualResetEventSlim();
        context!.Post(_ => posted.Set(), null);
        Assert.True(posted.Wait(TimeSpan.FromSeconds(5)));

        var sent = false;
        Task.Run(() => context.Send(_ => sent = true, null)).GetAwaiter().GetResult();
        Assert.True(sent);
    }
}
