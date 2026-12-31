using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Delayed and repeating calls: that they cannot stop the game loop, and let go of replaced world code.</summary>
public sealed class CallOutTests
{
    private sealed class StoppedClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task ARepeatingCallWithoutAnIntervalDoesNotStopTheGameLoop(int seconds)
    {
        var clock = new StoppedClock();
        var callOuts = new CallOutScheduler(clock);
        callOuts.ScheduleEvery("a", "Tick", TimeSpan.FromSeconds(seconds));
        clock.Now += TimeSpan.FromSeconds(10);

        var due = Task.Run(callOuts.GetDueCallouts);
        await Task.WhenAny(due, Task.Delay(TimeSpan.FromSeconds(2)));

        Assert.True(due.IsCompleted, "GetDueCallouts never returned");
        Assert.Single(await due);
        Assert.Equal(1, callOuts.Count);
    }

    [Fact]
    public void ARepeatingCallKeepsItsInterval()
    {
        var clock = new StoppedClock();
        var callOuts = new CallOutScheduler(clock);
        callOuts.ScheduleEvery("a", "Tick", TimeSpan.FromSeconds(3));

        clock.Now += TimeSpan.FromSeconds(2);
        Assert.Empty(callOuts.GetDueCallouts());
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.Single(callOuts.GetDueCallouts());
        Assert.Empty(callOuts.GetDueCallouts());
    }

    [Fact]
    public void WorldCodeThatHasBeenCalledCanBeUnloaded()
    {
        var context = CallFromAnotherContext();

        for (var i = 0; context.IsAlive && i < 20; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(context.IsAlive);
    }

    // On its own, so that nothing on the stack of the test keeps the types alive
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CallFromAnotherContext()
    {
        var context = new AssemblyLoadContext("callout-test", isCollectible: true);
        var type = context.LoadFromAssemblyPath(typeof(CallOutTarget).Assembly.Location).GetType(typeof(CallOutTarget).FullName!)!;
        var target = (IMudObject)Activator.CreateInstance(type)!;
        var callOut = new CallOutEntry { TargetId = "a", MethodName = "Tick", FireTime = DateTimeOffset.UnixEpoch };

        Assert.True(CallOutInvoker.TryInvoke(target, callOut, null!));
        Assert.Equal("ticked", target.Name);

        context.Unload();
        return new WeakReference(context);
    }
}

/// <summary>Stands in for an object of the world whose code is replaced.</summary>
public sealed class CallOutTarget : MudObjectBase
{
    private string _name = "new";

    public override string Name => _name;

    public void Tick() => _name = "ticked";
}
