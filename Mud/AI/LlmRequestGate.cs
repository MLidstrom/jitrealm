namespace JitRealm.Mud.AI;

/// <summary>
/// Lets only a few requests reach the model at once. The others wait in line, and when the line
/// is full the one that has waited longest is turned away.
/// </summary>
internal sealed class LlmRequestGate(int maxConcurrent, int maxWaiting)
{
    private readonly object _lock = new();
    private readonly LinkedList<TaskCompletionSource<bool>> _waiting = new();
    private int _running;

    /// <summary>True when the caller may go ahead, and must then call <see cref="Leave"/>.</summary>
    public Task<bool> EnterAsync()
    {
        if (maxConcurrent <= 0)
            return Task.FromResult(true);

        TaskCompletionSource<bool>? dropped = null;
        TaskCompletionSource<bool> turn;
        lock (_lock)
        {
            if (_running < maxConcurrent)
            {
                _running++;
                return Task.FromResult(true);
            }

            turn = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waiting.AddLast(turn);
            if (_waiting.Count > Math.Max(0, maxWaiting))
            {
                dropped = _waiting.First!.Value;
                _waiting.RemoveFirst();
            }
        }

        dropped?.SetResult(false);
        return turn.Task;
    }

    public void Leave()
    {
        if (maxConcurrent <= 0)
            return;

        TaskCompletionSource<bool>? next = null;
        lock (_lock)
        {
            if (_waiting.First is { } first)
            {
                next = first.Value;
                _waiting.RemoveFirst();
            }
            else
            {
                _running--;
            }
        }

        next?.SetResult(true);
    }
}
