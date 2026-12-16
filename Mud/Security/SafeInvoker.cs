using System.Collections.Concurrent;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Security;

/// <summary>
/// Provides timeout-protected invocation of world code methods.
/// Note: .NET cannot forcibly abort managed threads, so timeouts
/// throw exceptions but runaway code may still consume the thread
/// until the method returns.
/// </summary>
public static class SafeInvoker
{
    /// <summary>
    /// Timeouts in effect. Set once at startup from configuration.
    /// </summary>
    public static SecurityPolicy Policy { get; set; } = SecurityPolicy.Default;

    /// <summary>
    /// After this many timeouts a hook is not run again until world code is reloaded. Each
    /// timeout can leave a thread running for good, so they must not be allowed to pile up.
    /// </summary>
    public const int MaxTimeouts = 3;

    // Keyed by the context, which names both the hook and the object
    private static readonly ConcurrentDictionary<string, int> Timeouts = new();
    private static readonly ConcurrentDictionary<string, Task> StillRunning = new();

    /// <summary>The hooks that are no longer run.</summary>
    public static IReadOnlyList<string> Quarantined =>
        Timeouts.Where(t => t.Value >= MaxTimeouts).Select(t => t.Key).Order().ToList();

    /// <summary>Give every hook a new chance, for example after its code has been changed.</summary>
    public static void ResetQuarantine()
    {
        Timeouts.Clear();
        StillRunning.Clear();
    }

    /// <summary>
    /// Invokes an action with a timeout.
    /// </summary>
    /// <param name="action">The action to invoke.</param>
    /// <param name="timeout">Maximum time to wait for completion.</param>
    /// <param name="context">Description for error messages.</param>
    /// <returns>True if completed within timeout, false if timed out.</returns>
    public static bool TryInvokeWithTimeout(Action action, TimeSpan timeout, string context)
    {
        if (Timeouts.GetValueOrDefault(context) >= MaxTimeouts)
            return false;

        // A call that has not come back yet is not started again beside itself
        if (StillRunning.TryGetValue(context, out var previous))
        {
            if (!previous.IsCompleted)
                return false;
            StillRunning.TryRemove(context, out _);
        }

        try
        {
            var task = Task.Run(action);

            if (task.Wait(timeout))
            {
                // Check for exceptions that occurred during execution
                if (task.IsFaulted && task.Exception is not null)
                {
                    var inner = task.Exception.InnerException ?? task.Exception;
                    Log.For("WorldCode").LogError(inner, "{Context} failed", context);
                    return false;
                }
                return true;
            }

            // Timeout occurred
            StillRunning[context] = task;
            if (Timeouts.AddOrUpdate(context, 1, (_, count) => count + 1) == MaxTimeouts)
                Log.For("WorldCode").LogError("{Context}: timed out {Count} times and is not run again until world code is reloaded", context, MaxTimeouts);
            Log.For("WorldCode").LogWarning("{Context}: timeout after {Seconds:F1}s - execution may continue in background", context, timeout.TotalSeconds);
            return false;
        }
        catch (AggregateException ae)
        {
            var inner = ae.InnerException ?? ae;
            Log.For("WorldCode").LogError(inner, "{Context} failed", context);
            return false;
        }
        catch (Exception ex)
        {
            Log.For("WorldCode").LogError(ex, "{Context} failed", context);
            return false;
        }
    }

    /// <summary>
    /// Invokes an action with the default hook timeout from SecurityPolicy.
    /// </summary>
    public static bool TryInvokeHook(Action action, string context)
    {
        return TryInvokeWithTimeout(action, Policy.HookTimeout, context);
    }

    /// <summary>
    /// Invokes an action with the default callout timeout from SecurityPolicy.
    /// </summary>
    public static bool TryInvokeCallout(Action action, string context)
    {
        return TryInvokeWithTimeout(action, Policy.CalloutTimeout, context);
    }

    /// <summary>
    /// Invokes an action with the default heartbeat timeout from SecurityPolicy.
    /// </summary>
    public static bool TryInvokeHeartbeat(Action action, string context)
    {
        return TryInvokeWithTimeout(action, Policy.HeartbeatTimeout, context);
    }
}
