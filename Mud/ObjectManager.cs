using System.Reflection;
using System.Text.Json;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// Manages runtime compilation and loading of world objects.
/// Separates blueprints (compiled code) from instances (runtime objects with state).
/// </summary>
public sealed partial class ObjectManager
{
    private readonly string _worldRoot;
    private readonly IClock _clock;
    private readonly bool _forceGcOnUnload;
    private readonly int _forceGcEveryNUnloads;
    private int _unloadCounter;

    // Blueprint cache: blueprintPath -> handle
    private readonly SemaphoreSlim _compileGate = new(1, 1);
    private readonly Dictionary<string, BlueprintHandle> _blueprints =
        new(StringComparer.OrdinalIgnoreCase);

    // Instance registry: instanceId -> handle
    private readonly Dictionary<string, InstanceHandle> _instances =
        new(StringComparer.OrdinalIgnoreCase);

    public ObjectManager(string worldRoot, IClock? clock = null, bool forceGcOnUnload = false, int forceGcEveryNUnloads = 25)
    {
        _worldRoot = worldRoot;
        _clock = clock ?? new SystemClock();
        _forceGcOnUnload = forceGcOnUnload;
        _forceGcEveryNUnloads = forceGcEveryNUnloads <= 0 ? 25 : forceGcEveryNUnloads;
    }

    /// <summary>
    /// The root directory for world files.
    /// </summary>
    public string WorldRoot => _worldRoot;

    // === Public API ===

    public IEnumerable<string> ListBlueprintIds() => _blueprints.Keys.OrderBy(x => x);
    public IEnumerable<string> ListInstanceIds() => _instances.Keys.OrderBy(x => x);

    /// <summary>
    /// Get all loaded IDs (both blueprints acting as singletons and instances).
    /// For backward compatibility with existing code.
    /// </summary>
    public IEnumerable<string> ListLoadedIds() => _instances.Keys.OrderBy(x => x);

    /// <summary>
    /// Number of loaded blueprints (no enumeration/sorting).
    /// </summary>
    public int BlueprintCount => _blueprints.Count;

    /// <summary>
    /// Number of loaded instances (no enumeration/sorting).
    /// </summary>
    public int InstanceCount => _instances.Count;

    /// <summary>
    /// Enumerate instance IDs without sorting (useful for hot paths).
    /// </summary>
    public IEnumerable<string> EnumerateInstanceIds() => _instances.Keys;

    /// <summary>
    /// Get an existing instance by ID.
    /// Returns null if not found.
    /// </summary>
    public T? Get<T>(string id) where T : class, IMudObject
    {
        id = ObjectId.Normalize(id);
        return _instances.TryGetValue(id, out var handle) ? handle.Instance as T : null;
    }

    /// <summary>
    /// Get the state store for an instance by ID.
    /// Returns null if instance not found.
    /// </summary>
    public IStateStore? GetStateStore(string id)
    {
        id = ObjectId.Normalize(id);
        return _instances.TryGetValue(id, out var handle) ? handle.State : null;
    }

    /// <summary>
    /// Load a blueprint and create a singleton instance (legacy behavior).
    /// If already loaded, returns existing instance.
    /// The instance ID matches the blueprint ID.
    /// </summary>
    public async Task<T> LoadAsync<T>(string blueprintId, WorldState state) where T : class, IMudObject
    {
        blueprintId = ObjectId.Normalize(blueprintId);

        // If instance exists with this exact ID, return it
        if (_instances.TryGetValue(blueprintId, out var existing))
        {
            return existing.Instance as T
                ?? throw new InvalidOperationException($"Instance {blueprintId} is not {typeof(T).Name}");
        }

        // Ensure blueprint is compiled
        var blueprint = await EnsureBlueprintAsync(blueprintId);

        // Create singleton instance (legacy mode - ID matches blueprint)
        var instance = await CreateInstanceInternalAsync(blueprint, blueprintId, state);

        return instance.Instance as T
            ?? throw new InvalidOperationException($"Instance {blueprintId} is not {typeof(T).Name}");
    }

    /// <summary>
    /// Whether what a blueprint makes belongs to the adventure layer, without making one.
    /// </summary>
    public async Task<bool> IsAdventureOnlyAsync(string blueprintId)
    {
        var blueprint = await EnsureBlueprintAsync(ObjectId.Normalize(blueprintId));
        return typeof(IAdventureOnly).IsAssignableFrom(blueprint.ObjectType);
    }

    /// <summary>
    /// Clone a blueprint to create a new instance with unique ID.
    /// </summary>
    public async Task<T> CloneAsync<T>(string blueprintId, WorldState state) where T : class, IMudObject
    {
        blueprintId = ObjectId.Normalize(blueprintId);

        var blueprint = await EnsureBlueprintAsync(blueprintId);
        var cloneNum = blueprint.GetNextCloneNumber();
        var instanceId = new ObjectId(blueprintId, cloneNum).ToString();

        var instance = await CreateInstanceInternalAsync(blueprint, instanceId, state);

        return instance.Instance as T
            ?? throw new InvalidOperationException($"Instance {instanceId} is not {typeof(T).Name}");
    }

    /// <summary>
    /// Reload an object by its instance ID. For backward compatibility.
    /// </summary>
    public async Task<T> ReloadAsync<T>(string id, WorldState state) where T : class, IMudObject
    {
        id = ObjectId.Normalize(id);

        // Find the blueprint for this instance
        if (_instances.TryGetValue(id, out var handle))
        {
            await ReloadBlueprintAsync(handle.Blueprint.BlueprintId, state);
            Security.SafeInvoker.ResetQuarantine();
            return Get<T>(id) ?? throw new InvalidOperationException($"Instance {id} not found after reload");
        }

        // Maybe it's a blueprint ID used as singleton - try unload/load
        await UnloadAsync(id, state);
        return await LoadAsync<T>(id, state);
    }

    /// <summary>
    /// Destruct (remove) an instance.
    /// </summary>
    public Task DestructAsync(string instanceId, WorldState state)
    {
        Destruct(instanceId, state);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Destruct an instance. Synchronous, for use from the world code API.
    /// </summary>
    public void Destruct(string instanceId, WorldState state)
    {
        instanceId = ObjectId.Normalize(instanceId);

        if (!_instances.TryGetValue(instanceId, out var handle))
            return;

        // Cancel scheduled callouts
        state.CallOuts.CancelAllForTarget(instanceId);

        // Unregister heartbeat if applicable
        state.Heartbeats.Unregister(instanceId);

        _instances.Remove(instanceId);
        handle.Blueprint.InstanceCount--;
    }

    /// <summary>
    /// Unload a blueprint and all its instances.
    /// For backward compatibility, also works with instance IDs.
    /// </summary>
    public Task UnloadAsync(string id, WorldState state)
    {
        id = ObjectId.Normalize(id);

        // Check if it's an instance first
        if (_instances.TryGetValue(id, out var instHandle))
        {
            var blueprintId = instHandle.Blueprint.BlueprintId;
            return UnloadBlueprintAsync(blueprintId, state);
        }

        // Otherwise treat as blueprint ID
        return UnloadBlueprintAsync(id, state);
    }

    /// <summary>
    /// Unload a blueprint and all its instances.
    /// </summary>
    public Task UnloadBlueprintAsync(string blueprintId, WorldState state)
    {
        blueprintId = ObjectId.Normalize(blueprintId);

        if (!_blueprints.TryGetValue(blueprintId, out var blueprint))
            return Task.CompletedTask;

        // Remove all instances of this blueprint
        var toRemove = _instances
            .Where(kv => kv.Value.Blueprint == blueprint)
            .Select(kv => kv.Key)
            .ToList();

        foreach (var id in toRemove)
        {
            // Cancel scheduled callouts
            state.CallOuts.CancelAllForTarget(id);

            // Unregister heartbeat if applicable
            state.Heartbeats.Unregister(id);
            _instances.Remove(id);
        }

        // Remove blueprint and unload ALC
        _blueprints.Remove(blueprintId);
        blueprint.Alc?.Unload();
        MaybeTriggerGC();

        return Task.CompletedTask;
    }

    /// <summary>
    /// Get statistics about an object (blueprint or instance).
    /// </summary>
    public ObjectStats? GetStats(string id)
    {
        id = ObjectId.Normalize(id);

        // Check if it's an instance
        if (_instances.TryGetValue(id, out var inst))
        {
            return new ObjectStats
            {
                Id = id,
                IsBlueprint = false,
                BlueprintId = inst.Blueprint.BlueprintId,
                TypeName = inst.Instance.GetType().FullName ?? "Unknown",
                CreatedAt = inst.CreatedAt,
                StateKeys = inst.State.Keys.ToArray()
            };
        }

        // Check if it's a blueprint
        if (_blueprints.TryGetValue(id, out var bp))
        {
            return new ObjectStats
            {
                Id = id,
                IsBlueprint = true,
                BlueprintId = bp.BlueprintId,
                TypeName = bp.ObjectType.FullName ?? "Unknown",
                SourceMtime = bp.SourceMtime,
                InstanceCount = bp.InstanceCount
            };
        }

        return null;
    }

    /// <summary>
    /// Count how many instances exist for a given blueprint.
    /// This is O(N) but avoids sorting and avoids string prefix heuristics.
    /// </summary>
    public int CountInstancesForBlueprint(string blueprintId)
    {
        blueprintId = ObjectId.Normalize(blueprintId);
        if (!blueprintId.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            blueprintId += ".cs";

        int count = 0;
        foreach (var inst in _instances.Values)
        {
            if (inst.Blueprint.BlueprintId.Equals(blueprintId, StringComparison.OrdinalIgnoreCase))
                count++;
        }
        return count;
    }

    // === Persistence Methods ===

    /// <summary>
    /// Export all instances for persistence.
    /// </summary>
    public List<InstanceSaveData> ExportInstances()
    {
        var result = new List<InstanceSaveData>();
        foreach (var kvp in _instances)
        {
            var handle = kvp.Value;
            var stateDict = handle.State is DictionaryStateStore dss
                ? dss.ToJsonDictionary()
                : null;

            result.Add(new InstanceSaveData
            {
                InstanceId = kvp.Key,
                BlueprintId = handle.Blueprint.BlueprintId,
                CreatedAt = handle.CreatedAt,
                State = stateDict
            });
        }
        return result;
    }

    /// <summary>
    /// Restore instances from saved data.
    /// Re-compiles blueprints and re-creates instances with saved state.
    /// Returns how many could not be restored.
    /// </summary>
    public async Task<int> RestoreInstancesAsync(List<InstanceSaveData>? instances, WorldState state)
    {
        if (instances is null || instances.Count == 0)
            return 0;

        var failed = 0;
        foreach (var saved in instances)
        {
            try
            {
                // Ensure blueprint is compiled
                var blueprint = await EnsureBlueprintAsync(saved.BlueprintId);

                // Create object instance
                var instance = CreateObjectInstance(blueprint, saved.InstanceId);

                // Restore state
                var stateStore = new DictionaryStateStore();
                stateStore.FromJsonDictionary(saved.State);

                var ctx = new MudContext(state, _clock)
                {
                    State = stateStore,
                    CurrentObjectId = saved.InstanceId,
                    RoomId = saved.InstanceId
                };

                // Call lifecycle hooks (OnLoad for restored instances)
                if (instance is IOnLoad onLoad)
                {
                    onLoad.OnLoad(ctx);
                }
                else
                {
                    instance.Create(state);
                }

                state.FloorPlans.Check(instance);

                var handle = new InstanceHandle
                {
                    Id = ObjectId.Parse(saved.InstanceId),
                    Blueprint = blueprint,
                    Instance = instance,
                    State = stateStore,
                    CreatedAt = saved.CreatedAt
                };

                if (handle.Id.CloneNumber is { } cloneNumber)
                    blueprint.Reserve(cloneNumber);

                blueprint.InstanceCount++;
                _instances[saved.InstanceId] = handle;

                // Register for heartbeat if applicable
                if (instance is IHeartbeat heartbeat)
                {
                    state.Heartbeats.Register(saved.InstanceId, heartbeat.HeartbeatInterval);
                }
            }
            catch (Exception ex)
            {
                // Log but continue with other instances
                Log.For("Objects").LogError(ex, "Failed to restore {InstanceId}", saved.InstanceId);
                failed++;
            }
        }

        return failed;
    }

    /// <summary>
    /// Clear all instances and blueprints (for fresh restore).
    /// </summary>
    public void ClearAll(WorldState state)
    {
        // Clear all callouts and heartbeats
        foreach (var id in _instances.Keys.ToList())
        {
            state.CallOuts.CancelAllForTarget(id);
            state.Heartbeats.Unregister(id);
        }

        _instances.Clear();

        // Unload all blueprints
        foreach (var bp in _blueprints.Values)
        {
            bp.Alc?.Unload();
        }
        _blueprints.Clear();

        MaybeTriggerGC();
    }

    // === Internal Methods ===

    private async Task<BlueprintHandle> EnsureBlueprintAsync(string blueprintId)
    {
        if (_blueprints.TryGetValue(blueprintId, out var existing))
            return existing;

        // World code can ask for a blueprint twice before the first compile is done. Two handles
        // would count clones separately and hand out the same instance ID.
        await _compileGate.WaitAsync();
        try
        {
            if (_blueprints.TryGetValue(blueprintId, out existing))
                return existing;

            var blueprint = await WorldCompiler.CompileBlueprintAsync(_worldRoot, blueprintId, await EnsureStdAsync());
            _blueprints[blueprintId] = blueprint;
            return blueprint;
        }
        finally
        {
            _compileGate.Release();
        }
    }

    private Task<InstanceHandle> CreateInstanceInternalAsync(
        BlueprintHandle blueprint,
        string instanceId,
        WorldState state)
    {
        var instance = CreateObjectInstance(blueprint, instanceId);
        var stateStore = new DictionaryStateStore();

        var ctx = new MudContext(state, _clock)
        {
            State = stateStore,
            CurrentObjectId = instanceId,
            RoomId = instanceId // For rooms, their own ID is the room ID
        };

        // Call lifecycle hooks
        if (instance is IOnLoad onLoad)
        {
            onLoad.OnLoad(ctx);
        }
        else
        {
            // Legacy Create method
            instance.Create(state);
        }

        state.FloorPlans.Check(instance);

        var handle = new InstanceHandle
        {
            Id = ObjectId.Parse(instanceId),
            Blueprint = blueprint,
            Instance = instance,
            State = stateStore,
            CreatedAt = _clock.Now
        };

        blueprint.InstanceCount++;
        _instances[instanceId] = handle;

        // Register for heartbeat if applicable
        if (instance is IHeartbeat heartbeat)
        {
            state.Heartbeats.Register(instanceId, heartbeat.HeartbeatInterval);
        }

        return Task.FromResult(handle);
    }

    private IMudObject CreateObjectInstance(BlueprintHandle blueprint, string instanceId)
    {
        var obj = Activator.CreateInstance(blueprint.ObjectType) as IMudObject
            ?? throw new InvalidOperationException($"Failed to instantiate {blueprint.ObjectType.FullName}");

        // If using MudObjectBase, driver assigns the ID
        if (obj is MudObjectBase mob)
        {
            mob.Id = instanceId;
        }
        // Otherwise, object defines its own ID (legacy)

        return obj;
    }

    private void MaybeTriggerGC()
    {
        if (!_forceGcOnUnload)
            return;

        var n = _forceGcEveryNUnloads;
        if (n <= 0) n = 25;

        if (Interlocked.Increment(ref _unloadCounter) % n != 0)
            return;

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
