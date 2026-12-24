using System.Reflection;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>What a reload of changed source files did.</summary>
public sealed class WorldReloadResult
{
    public List<string> Reloaded { get; } = new();
    public List<string> Errors { get; } = new();
}

public sealed partial class ObjectManager
{
    private StdLibrary? _std;
    private bool _stdLoaded;

    /// <summary>
    /// Reload a blueprint, updating all instances that use it. State is preserved via IStateStore.
    /// A blueprint in std/ rebuilds the base classes and everything that is loaded.
    /// Throws if the source does not compile; the old version then keeps running.
    /// </summary>
    public async Task ReloadBlueprintAsync(string blueprintId, WorldState state)
    {
        blueprintId = ObjectId.Normalize(blueprintId);

        if (StdLibrary.Contains(blueprintId))
        {
            await ReloadStdAsync(state);
            return;
        }

        if (!_blueprints.ContainsKey(blueprintId))
            return; // Not loaded, nothing to reload

        var replacement = await WorldCompiler.CompileBlueprintAsync(_worldRoot, blueprintId, await EnsureStdAsync());
        await SwapAsync([replacement], state);
    }

    /// <summary>
    /// Bring the running world up to date with the source files. Only what has really changed is
    /// rebuilt, and nothing is replaced by a version that does not compile.
    /// </summary>
    /// <param name="changedIds">Blueprint IDs of the files that were touched.</param>
    public async Task<WorldReloadResult> ApplySourceChangesAsync(IEnumerable<string> changedIds, WorldState state)
    {
        var result = new WorldReloadResult();
        var ids = changedIds.Select(id => ObjectId.Normalize(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // The base classes are checked on every change: if a new version of them was refused because
        // a blueprint did not fit, fixing that blueprint has to bring in both.
        if (_stdLoaded)
        {
            try
            {
                var files = await WorldCompiler.ReadStdAsync(_worldRoot);
                if (files.Count > 0 && WorldCompiler.Hash(files) != _std?.SourceHash)
                {
                    result.Reloaded.AddRange(await ReloadStdAsync(state));
                    return result;
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add(ex.Message);
                // Blueprints that changed can still be reloaded against the running base classes
            }
        }

        foreach (var id in ids.Where(id => !StdLibrary.Contains(id)))
        {
            try
            {
                var path = Path.Combine(_worldRoot, id.Replace('/', Path.DirectorySeparatorChar));
                if (!_blueprints.TryGetValue(id, out var loaded) || !File.Exists(path))
                    continue; // new files compile on first use; deleted ones keep running

                if (WorldCompiler.Hash(await File.ReadAllTextAsync(path)) == loaded.SourceHash)
                    continue;

                await ReloadBlueprintAsync(id, state);
                result.Reloaded.Add(loaded.BlueprintId);
            }
            catch (Exception ex)
            {
                result.Errors.Add(ex.Message);
            }
        }

        return result;
    }

    private async Task<StdLibrary?> EnsureStdAsync()
    {
        if (!_stdLoaded)
        {
            _std = await WorldCompiler.CompileStdAsync(_worldRoot);
            _stdLoaded = true;
        }
        return _std;
    }

    /// <summary>
    /// New base classes and every loaded blueprint against them, or nothing at all.
    /// </summary>
    private async Task<List<string>> ReloadStdAsync(WorldState state)
    {
        var std = await WorldCompiler.CompileStdAsync(_worldRoot);

        var replacements = new List<BlueprintHandle>();
        foreach (var blueprintId in _blueprints.Keys.ToList())
            replacements.Add(await WorldCompiler.CompileBlueprintAsync(_worldRoot, blueprintId, std));

        var old = _std;
        await SwapAsync(replacements, state, () =>
        {
            _std = std;
            _stdLoaded = true;
        });
        old?.Alc.Unload();

        return [StdLibrary.Folder, .. replacements.Select(r => r.BlueprintId)];
    }

    /// <summary>
    /// Put new blueprint versions in place. Every new object is constructed before the first one is
    /// replaced, so a constructor that throws leaves the world as it was.
    /// </summary>
    private async Task SwapAsync(IReadOnlyList<BlueprintHandle> replacements, WorldState state, Action? commit = null)
    {
        var swaps = new List<(InstanceHandle Old, BlueprintHandle Blueprint, IMudObject Instance)>();
        foreach (var blueprint in replacements)
        {
            var previous = _blueprints[blueprint.BlueprintId];
            foreach (var handle in _instances.Values.Where(i => i.Blueprint == previous))
            {
                var instance = CreateObjectInstance(blueprint, handle.Id.ToString());
                CarryOver(handle.Instance, instance);
                swaps.Add((handle, blueprint, instance));
            }
        }

        commit?.Invoke();

        var retired = new List<BlueprintHandle>();
        foreach (var blueprint in replacements)
        {
            var previous = _blueprints[blueprint.BlueprintId];
            blueprint.ContinueFrom(previous);
            _blueprints[blueprint.BlueprintId] = blueprint;
            retired.Add(previous);
        }

        // All instances are registered before any hook runs, so hooks see only new objects
        foreach (var (old, blueprint, instance) in swaps)
        {
            _instances[old.Id.ToString()] = new InstanceHandle
            {
                Id = old.Id,
                Blueprint = blueprint,
                Instance = instance,
                State = old.State,
                CreatedAt = old.CreatedAt
            };
        }

        foreach (var (old, _, instance) in swaps)
            Start(old, instance, state);

        foreach (var blueprint in retired)
            blueprint.Alc?.Unload();
        MaybeTriggerGC();

        // A room that now declares more spawns gets them at once
        foreach (var (old, _, instance) in swaps)
        {
            if (instance is ISpawner && instance is IRoom)
                await state.ProcessSpawnsAsync(old.Id.ToString(), _clock);
        }
    }

    private void Start(InstanceHandle old, IMudObject instance, WorldState state)
    {
        var instanceId = old.Id.ToString();
        var ctx = new MudContext(state, _clock, state.LlmService)
        {
            State = old.State,
            CurrentObjectId = instanceId,
            RoomId = state.Containers.GetContainer(instanceId) ?? instanceId
        };

        try
        {
            if (instance is IOnReload onReload)
                onReload.OnReload(ctx, old.Instance.GetType().FullName ?? "Unknown");
            else if (instance is IOnLoad onLoad)
                onLoad.OnLoad(ctx);
            else
                instance.Create(state);

            if (instance is IDaemon daemon && old.Instance is IDaemon previous
                && state.Daemons.GetInstanceId(previous.DaemonId) == instanceId)
            {
                state.Daemons.Unregister(previous.DaemonId);
                state.Daemons.Register(daemon, instanceId);
                daemon.Initialize(ctx);
            }
        }
        catch (Exception ex)
        {
            Log.For("Objects").LogError(ex, "Reload hook failed for {InstanceId}", instanceId);
        }

        state.FloorPlans.Check(instance);

        state.Heartbeats.Unregister(instanceId);
        if (instance is IHeartbeat heartbeat)
            state.Heartbeats.Register(instanceId, heartbeat.HeartbeatInterval);
    }

    /// <summary>Copy the fields marked [KeepOnReload] to the new version of an object.</summary>
    private static void CarryOver(IMudObject from, IMudObject to)
    {
        const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        for (var type = from.GetType(); type is not null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(Declared))
            {
                if (!field.IsDefined(typeof(KeepOnReloadAttribute)))
                    continue;

                var targetType = to.GetType();
                while (targetType is not null && targetType.FullName != type.FullName)
                    targetType = targetType.BaseType;

                var target = targetType?.GetField(field.Name, Declared);
                if (target is null)
                    continue;

                var value = field.GetValue(from);
                if (value is Enum && target.FieldType.IsEnum)
                    target.SetValue(to, Enum.ToObject(target.FieldType, value)); // the enum is a new type too
                else if (value is not null && target.FieldType.IsInstanceOfType(value))
                    target.SetValue(to, value);
            }
        }
    }
}
