using System.Collections.Concurrent;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// Runs the game loop and everything it starts on one thread. Without it, the code that
/// continues after an <c>await</c> in an NPC's heartbeat (LLM answers, commands, coins) runs on a
/// thread-pool thread at the same time as the loop, and the world's registries (containers,
/// objects, heartbeats) are not built for that. With it, every continuation is posted back
/// here and runs between the loop's own steps, one at a time.
/// </summary>
public sealed class GameLoopContext : SynchronizationContext
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();
    private readonly int _threadId = Environment.CurrentManagedThreadId;

    private GameLoopContext()
    {
    }

    /// <summary>Whether the calling thread is the one running this context.</summary>
    public bool IsOnLoopThread => Environment.CurrentManagedThreadId == _threadId;

    public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

    public override void Send(SendOrPostCallback d, object? state)
    {
        if (IsOnLoopThread)
        {
            d(state);
            return;
        }

        using var done = new ManualResetEventSlim();
        Exception? failure = null;
        _queue.Add((_ =>
        {
            try { d(state); }
            catch (Exception ex) { failure = ex; }
            finally { done.Set(); }
        }, null));
        done.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The call failed on the game loop thread.", failure);
    }

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>
    /// Run <paramref name="main"/> on the calling thread, which also runs everything that
    /// continues from it, until <paramref name="main"/> is done and nothing is left to run.
    /// With <paramref name="enabled"/> false it simply waits for <paramref name="main"/>.
    /// </summary>
    public static void Run(Func<Task> main, bool enabled = true)
    {
        if (!enabled)
        {
            main().GetAwaiter().GetResult();
            return;
        }

        var previous = Current;
        var context = new GameLoopContext();
        SetSynchronizationContext(context);
        try
        {
            var task = main();
            task.ContinueWith(_ => context._queue.CompleteAdding(), TaskScheduler.Default);
            context.Pump();
            task.GetAwaiter().GetResult();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    private void Pump()
    {
        foreach (var (callback, state) in _queue.GetConsumingEnumerable())
        {
            try
            {
                callback(state);
            }
            catch (Exception ex)
            {
                // An async void method that throws ends here: log it, and the game goes on
                Log.For("GameLoop").LogError(ex, "A continuation on the game loop failed");
            }
        }
    }
}
