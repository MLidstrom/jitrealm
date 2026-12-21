using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The game loop thread: what an NPC's async code does after it has waited must happen on the
/// loop's own thread, one piece at a time.
/// </summary>
public sealed class GameLoopContextTests
{
    // Runs on its own thread, as the server does, so that the test thread is not the loop thread
    private static void RunOnLoopThread(Func<int, Task> main, bool enabled = true)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { GameLoopContext.Run(() => main(Environment.CurrentManagedThreadId), enabled); }
            catch (Exception ex) { failure = ex; }
        });
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "the loop did not finish");
        if (failure is not null)
            throw new Xunit.Sdk.XunitException("The loop failed: " + failure);
    }

    [Fact]
    public void ContinuationsAfterAWaitRunOnTheLoopThread()
    {
        var threads = new List<int>();

        RunOnLoopThread(async loop =>
        {
            threads.Add(Environment.CurrentManagedThreadId);
            await Task.Run(() => Thread.Sleep(20)); // the work itself is on the pool
            threads.Add(Environment.CurrentManagedThreadId);
            await Task.Delay(20);
            threads.Add(Environment.CurrentManagedThreadId);
            Assert.All(threads, id => Assert.Equal(loop, id));
        });

        Assert.Equal(3, threads.Count);
    }

    [Fact]
    public void AnAsyncVoidMethodContinuesOnTheLoopThreadAndItsFailureDoesNotEndTheLoop()
    {
        var seen = new List<int>();
        var done = new TaskCompletionSource();
        var failed = new TaskCompletionSource();

        async void Npc(Func<Task> wait, bool fail)
        {
            await wait();
            seen.Add(Environment.CurrentManagedThreadId);
            if (fail)
            {
                failed.TrySetResult();
                throw new InvalidOperationException("an NPC went wrong");
            }
            done.TrySetResult();
        }

        RunOnLoopThread(async loop =>
        {
            Npc(() => Task.Delay(10), fail: true);
            Npc(() => Task.Run(() => Thread.Sleep(30)), fail: false);
            await done.Task;
            await failed.Task;
            await Task.Delay(50); // the failure is posted back just after it is thrown
            Assert.All(seen, id => Assert.Equal(loop, id));
        });

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void ManyNpcsChangingAPlainDictionaryAfterAWaitDoNotCollide()
    {
        // The world's registries are plain dictionaries, like this one
        var world = new Dictionary<string, string>();
        var finished = 0;

        async void Npc(int number)
        {
            for (var step = 0; step < 50; step++)
            {
                await Task.Run(() => Thread.SpinWait(200));
                world[$"npc{number}-{step}"] = "moved";
                world.Remove($"npc{number}-{step - 1}");
            }
            finished++;
        }

        RunOnLoopThread(async _ =>
        {
            for (var i = 0; i < 100; i++) Npc(i);
            while (finished < 100) await Task.Delay(10);
        });

        Assert.Equal(100, finished);
        Assert.Equal(100, world.Count); // the last step of every NPC
    }

    [Fact]
    public void WorkRunsInTheOrderItWasPosted()
    {
        var order = new List<int>();

        RunOnLoopThread(async _ =>
        {
            var tasks = Enumerable.Range(0, 20).Select(async i =>
            {
                await Task.Yield();
                order.Add(i);
            }).ToList();
            await Task.WhenAll(tasks);
        });

        Assert.Equal(Enumerable.Range(0, 20), order);
    }

    [Fact]
    public void WhenTurnedOffTheWorkJustRuns()
    {
        var ran = false;

        RunOnLoopThread(async _ =>
        {
            await Task.Delay(10);
            ran = true;
        }, enabled: false);

        Assert.True(ran);
    }

    [Fact]
    public void AFailureInTheMainWorkIsReported()
    {
        var ex = Assert.Throws<Xunit.Sdk.XunitException>(() =>
            RunOnLoopThread(_ => throw new InvalidOperationException("boom")));
        Assert.Contains("boom", ex.Message);
    }
}
