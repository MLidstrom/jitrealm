using System.Runtime.CompilerServices;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Spatial;

/// <summary>
/// The floor plans of the loaded rooms. A room is checked when it is loaded or reloaded; a plan with
/// a fault gives the room no scene (it works as before) and the fault is kept for the wizards, who
/// hear it at the next tick. Used by the game loop thread only.
/// </summary>
public sealed class FloorPlans
{
    /// <summary>Where the tile catalogue is, relative to the world folder.</summary>
    public const string CatalogFile = "data/tiles.json";

    // A reload makes a new object, so the old result goes away with the old one
    private ConditionalWeakTable<IRoom, FloorPlanResult> _read = new();
    private readonly List<string> _reports = new();
    private readonly Func<string?> _worldRoot;
    private TileCatalog? _tiles;

    public FloorPlans(Func<string?> worldRoot) => _worldRoot = worldRoot;

    /// <summary>The tile catalogue, read the first time a room needs it.</summary>
    public TileCatalog Tiles
    {
        get
        {
            if (_tiles is null)
            {
                var (catalog, error) = ReadCatalog();
                if (catalog is null)
                    Report($"[World] No floor plans can be used. {error}");
                _tiles = catalog ?? TileCatalog.Empty;
            }
            return _tiles;
        }
    }

    /// <summary>The plan of a room, or null when it has none or has a faulty one.</summary>
    public ReadPlan? Get(IRoom room) => Check(room)?.Plan;

    /// <summary>
    /// Read and check the plan of a room, once per object. Returns null for a room without a plan.
    /// </summary>
    public FloorPlanResult? Check(IMudObject obj)
    {
        if (obj is not IHasFloorPlan room)
            return null;
        if (_read.TryGetValue(room, out var known))
            return known;

        var tiles = Tiles;
        FloorPlanResult result;
        try
        {
            result = FloorPlanReader.Read(room, tiles);
        }
        catch (Exception ex)
        {
            // The properties are world code and may throw
            result = new FloorPlanResult(null, [$"Reading the plan failed: {ex.Message}"]);
        }

        _read.AddOrUpdate(room, result);
        if (!result.Ok)
            Report($"[World] No scene for {room.Id}: {string.Join(" ", result.Errors)}");
        return result;
    }

    /// <summary>
    /// Read the catalogue again after it has changed, and check the given rooms against it. A file that
    /// cannot be read leaves the old catalogue in use; the error is returned.
    /// </summary>
    public string? ReloadTiles(IEnumerable<IMudObject> loaded)
    {
        var (catalog, error) = ReadCatalog();
        if (catalog is null)
            return error;

        _tiles = catalog;
        _read = new();
        foreach (var obj in loaded)
            Check(obj);
        return null;
    }

    /// <summary>The faults found since the last call, for the wizards who are in.</summary>
    public IReadOnlyList<string> TakeReports()
    {
        if (_reports.Count == 0)
            return [];
        var taken = _reports.ToList();
        _reports.Clear();
        return taken;
    }

    private void Report(string message)
    {
        Log.For("World").LogWarning("{Fault}", message);
        _reports.Add(message);
    }

    private (TileCatalog?, string?) ReadCatalog() =>
        _worldRoot() is { } root
            ? TileCatalog.Load(Path.Combine(root, "data", "tiles.json"))
            : (null, "There is no world folder.");
}
