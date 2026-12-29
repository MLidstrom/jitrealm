using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// How people look. The one place where the line sent to the graphical client is made. Used by the game
/// loop thread only.
/// </summary>
public sealed class Looks
{
    /// <summary>Where the list of parts is, relative to the world folder.</summary>
    public const string CatalogFile = "data/looks.json";

    // Lines already checked. A scene is made several times a second, and few of them ever differ
    private const int MaxKnown = 1000;
    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _known = new(StringComparer.Ordinal);
    private readonly Func<string?> _worldRoot;
    private LookCatalog? _catalog;
    private bool _tried;

    public Looks(Func<string?> worldRoot) => _worldRoot = worldRoot;

    /// <summary>The parts there are, or null when the list cannot be read: people are then drawn in plain shapes.</summary>
    public LookCatalog? Catalog
    {
        get
        {
            if (!_tried && Reload() is { } error)
                Log.For("World").LogWarning("People have no looks. {Error}", error);
            return _catalog;
        }
    }

    /// <summary>Read the list again. One that cannot be read leaves the old one in use; the error is returned.</summary>
    public string? Reload()
    {
        _tried = true;
        var (catalog, error) = _worldRoot() is { } root
            ? LookCatalog.Load(Path.Combine(root, "data", "looks.json"))
            : (null, "There is no world folder.");
        if (catalog is null)
            return error;
        _catalog = catalog;
        _known.Clear();
        return null;
    }

    /// <summary>What a person is made of, or null for one that is not put together from parts.</summary>
    public IReadOnlyDictionary<string, string>? PersonOf(IMudObject? obj) =>
        obj is IHasAppearance has && Catalog is { } catalog ? Person(has.Appearance ?? "", has.Id, catalog) : null;

    /// <summary>The line for the client, or null.</summary>
    public string? Of(IMudObject? obj) => PersonOf(obj) is { } person ? Appearance.Write(person) : null;

    private IReadOnlyDictionary<string, string> Person(string line, string id, LookCatalog catalog)
    {
        if (_known.TryGetValue(line, out var known))
            return known;
        if (_known.Count >= MaxKnown)
            _known.Clear();

        var standard = Appearance.Read(catalog.Default, null, catalog).Person;
        var (person, faults) = Appearance.Read(line, standard, catalog);
        if (faults.Count > 0)
            Log.For("World").LogWarning("The appearance of {Id} has parts that are not in looks.json: {Faults}", id, string.Join(", ", faults));
        return _known[line] = person;
    }
}
