namespace JitRealm.Mud.Security;

/// <summary>
/// A read-only view of another object's state. World code gets this instead of the
/// store itself, so it cannot be cast back to <see cref="IStateStore"/> and written to.
/// </summary>
internal sealed class ReadOnlyStateStore(IStateStore inner) : IReadOnlyStateStore
{
    public T? Get<T>(string key) => inner.Get<T>(key);

    public bool Has(string key) => inner.Has(key);

    public IEnumerable<string> Keys => inner.Keys;
}
