using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

public class GameLoopContextShutdownTests
{
    [Fact]
    public async Task WhatFinishesAfterTheLoopHasEndedStillRuns()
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
        await Task.Run(() => context.Send(_ => sent = true, null));
        Assert.True(sent);
    }
}
