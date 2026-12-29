using System.Collections.Concurrent;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// Notices changed source files under World/. File events arrive on other threads, so they are only
/// collected here; the game loop applies them between ticks with <see cref="ApplyAsync"/>.
/// </summary>
public sealed class WorldWatcher : IDisposable
{
    /// <summary>How long the files must be left alone, so a save is not read half-written.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300);

    private readonly string _root;
    private readonly FileSystemWatcher _watcher;
    private readonly ConcurrentDictionary<string, byte> _changed = new(StringComparer.OrdinalIgnoreCase);
    private long _lastEventTicks;
    private volatile bool _overflowed;
    private volatile bool _tilesChanged;
    private volatile bool _looksChanged;

    public WorldWatcher(string worldRoot)
    {
        _root = Path.GetFullPath(worldRoot);
        _watcher = new FileSystemWatcher(_root, "*.cs")
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            InternalBufferSize = 64 * 1024
        };
        _watcher.Filters.Add(Path.GetFileName(Spatial.FloorPlans.CatalogFile));
        _watcher.Filters.Add(Path.GetFileName(Looks.CatalogFile));
        _watcher.Changed += (_, e) => Note(e.FullPath);
        _watcher.Created += (_, e) => Note(e.FullPath);
        _watcher.Deleted += (_, e) => Note(e.FullPath);
        // Many editors save by writing a temporary file and renaming it over the old one
        _watcher.Renamed += (_, e) => { Note(e.OldFullPath); Note(e.FullPath); };
        _watcher.Error += (_, e) =>
        {
            Log.For("World").LogWarning(e.GetException(), "File events were lost; checking all loaded files");
            _overflowed = true;
            Interlocked.Exchange(ref _lastEventTicks, DateTime.UtcNow.Ticks);
        };
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>
    /// Reload what has changed. Returns null while there is nothing to do.
    /// </summary>
    public async Task<WorldReloadResult?> ApplyAsync(WorldState state)
    {
        if (_changed.IsEmpty && !_overflowed && !_tilesChanged && !_looksChanged)
            return null;
        if (DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastEventTicks) < Quiet.Ticks)
            return null;

        var ids = _changed.Keys.ToList();
        foreach (var id in ids)
            _changed.TryRemove(id, out _);
        var tilesChanged = _tilesChanged || _overflowed;
        _tilesChanged = false;
        var looksChanged = _looksChanged || _overflowed;
        _looksChanged = false;
        if (_overflowed)
        {
            _overflowed = false;
            ids.AddRange(state.Objects!.ListBlueprintIds());
        }

        var result = await state.Objects!.ApplySourceChangesAsync(ids, state);

        // A daemon that is new has nobody to ask for it, so it is started here
        foreach (var id in ids.Where(id => id.StartsWith("daemons/", StringComparison.OrdinalIgnoreCase)))
        {
            if (state.Objects.Get<IMudObject>(id) is null && File.Exists(Path.Combine(_root, id)))
            {
                if (await state.LoadDaemonAsync(id))
                    result.Reloaded.Add(id);
                else
                    result.Errors.Add($"Could not start {id}; see the server log.");
            }
        }

        var codeReloaded = result.Reloaded.Count > 0;

        if (tilesChanged && File.Exists(Path.Combine(_root, Spatial.FloorPlans.CatalogFile)))
        {
            var loaded = state.Objects.ListInstanceIds()
                .Select(id => state.Objects.Get<IMudObject>(id))
                .OfType<IMudObject>()
                .ToList();
            if (state.FloorPlans.ReloadTiles(loaded) is { } tileError)
                result.Errors.Add(tileError);
            else
                result.Reloaded.Add(Spatial.FloorPlans.CatalogFile);
        }

        if (looksChanged && File.Exists(Path.Combine(_root, Looks.CatalogFile)))
        {
            if (state.Looks.Reload() is { } lookError)
                result.Errors.Add(lookError);
            else
                result.Reloaded.Add(Looks.CatalogFile);
        }

        foreach (var error in result.Errors)
            Log.For("World").LogWarning("Not reloaded: {Error}", error);
        if (codeReloaded)
            Security.SafeInvoker.ResetQuarantine();

        if (result.Reloaded.Count > 0)
            Log.For("World").LogInformation("Reloaded {Files}", string.Join(", ", result.Reloaded));

        return result;
    }

    private void Note(string path)
    {
        var relative = Path.GetRelativePath(_root, path).Replace('\\', '/');
        if (relative.Equals(Spatial.FloorPlans.CatalogFile, StringComparison.OrdinalIgnoreCase))
            _tilesChanged = true;
        else if (relative.Equals(Looks.CatalogFile, StringComparison.OrdinalIgnoreCase))
            _looksChanged = true;
        else if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            _changed[relative] = 0;
        else
            return;

        Interlocked.Exchange(ref _lastEventTicks, DateTime.UtcNow.Ticks);
    }

    /// <summary>What wizards are told about a reload; players see nothing but the changed world.</summary>
    public static IEnumerable<string> Describe(WorldReloadResult result)
    {
        if (result.Reloaded.Count > 0)
            yield return $"[World] Reloaded {string.Join(", ", result.Reloaded)}";
        foreach (var error in result.Errors)
            yield return $"[World] Not reloaded, the old version is still running. {error}";
    }

    public void Dispose() => _watcher.Dispose();
}
