namespace JitRealm.Mud.Network.Web;

/// <summary>
/// Hashing a password costs a lot of CPU on purpose. This keeps a flood of logins from taking all of
/// it: only so many are worked on at once, and the rest are turned away after a short wait.
/// </summary>
public sealed class AuthHashGate
{
    private readonly SemaphoreSlim _slots;
    private readonly TimeSpan _wait;

    public AuthHashGate(int? slots = null, TimeSpan? wait = null)
    {
        _slots = new SemaphoreSlim(slots ?? Math.Max(2, Environment.ProcessorCount / 2));
        _wait = wait ?? TimeSpan.FromSeconds(5);
    }

    public async Task<(bool Ran, T? Result)> TryRunAsync<T>(Func<Task<T>> work)
    {
        if (!await _slots.WaitAsync(_wait))
            return (false, default);

        try
        {
            return (true, await work());
        }
        finally
        {
            _slots.Release();
        }
    }
}
