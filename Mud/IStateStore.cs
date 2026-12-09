namespace JitRealm.Mud;

/// <summary>
/// Per-instance state store, owned by the driver (not the world object instance).
/// This enables reload/migration without losing state.
/// </summary>
public interface IStateStore : IReadOnlyStateStore
{
    void Set<T>(string key, T? value);
    bool Remove(string key);
}

/// <summary>
/// The read side of a state store. This is what world code gets for other objects.
/// </summary>
public interface IReadOnlyStateStore
{
    T? Get<T>(string key);
    bool Has(string key);
    IEnumerable<string> Keys { get; }
}
