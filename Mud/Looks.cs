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
    private readonly HashSet<string> _refused = new(StringComparer.Ordinal);
    private readonly Func<string?> _worldRoot;
    private readonly Func<string, IEnumerable<IWornLook>> _worn;
    private LookCatalog? _catalog;
    private bool _tried;

    /// <param name="worldRoot">The world folder.</param>
    /// <param name="worn">What someone, given by id, is wearing.</param>
    public Looks(Func<string?> worldRoot, Func<string, IEnumerable<IWornLook>> worn)
    {
        _worldRoot = worldRoot;
        _worn = worn;
    }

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
        _refused.Clear();
        return null;
    }

    /// <summary>What a person is made of, without the items they wear, or null for one that is not put together from parts.</summary>
    public IReadOnlyDictionary<string, string>? PersonOf(IMudObject? obj) =>
        obj is IHasAppearance has && Catalog is { } catalog ? Person(has.Appearance ?? "", has.Id, catalog) : null;

    /// <summary>The line for the client, with what is worn over the plain clothes, or null.</summary>
    public string? Of(IMudObject? obj)
    {
        if (PersonOf(obj) is not { } person)
            return null;
        var dressed = new Dictionary<string, string>(person);
        foreach (var (key, item) in WornBy(obj!.Id))
            dressed[key] = item.WornLook;
        return Appearance.Write(dressed);
    }

    /// <summary>The items someone wears that are seen on the figure, each with its key in the line.</summary>
    public IEnumerable<(string Key, IWornLook Item)> WornBy(string id)
    {
        if (Catalog is not { } catalog)
            yield break;
        foreach (var item in _worn(id))
        {
            if (catalog.KeyOf(item.WornLook) is { } key)
                yield return (key, item);
            else if (_refused.Add(item.WornLook))
                Log.For("World").LogWarning("{Id} is not drawn on its wearer: \"{Look}\" is not in looks.json", item.Id, item.WornLook);
        }
    }

    /// <summary>
    /// The body in words: "a man with tanned skin, short brown hair and a full beard". Only words of
    /// looks.json, so it can stand in a prompt. Null for one that is not put together from parts.
    /// </summary>
    public string? Describe(IMudObject? obj)
    {
        if (PersonOf(obj) is not { } person || Catalog is not { } catalog)
            return null;
        var hair = person["hair"].Split('/');
        var traits = new[]
        {
            catalog.Faces[person["face"]],
            catalog.Skin[person["skin"]],
            catalog.Hair[hair[0]].Replace("{0}", hair.Length > 1 ? catalog.HairColours[hair[1]] : ""),
            catalog.Beards[person["beard"]],
            catalog.Glasses[person["glasses"]]
        }.Where(t => t.Length > 0).ToList();
        var body = Grammar.Indefinite(catalog.Bodies[person["body"]]);
        return traits.Count == 0 ? body : $"{body} with {Grammar.JoinList(traits)}";
    }

    /// <summary>
    /// What someone has on, from top to toe, the plain clothes that show included, and what they hold in their hands.
    /// </summary>
    public (IReadOnlyList<string> Wearing, IReadOnlyList<string> Holding) Worn(WorldState state, IMudObject obj)
    {
        var equipped = state.Equipment.GetAllEquipped(obj.Id);
        var hidden = WornBy(obj.Id).Select(w => w.Key).ToHashSet();
        var person = PersonOf(obj);
        var wearing = new List<string>();
        var holding = new List<string>();
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            var key = slot switch { EquipmentSlot.Body => "top", EquipmentSlot.Legs => "bottom", EquipmentSlot.Feet => "feet", _ => null };
            if (key is not null && person is not null && !hidden.Contains(key))
                wearing.Add(Grammar.Indefinite(Catalog!.WordsFor(person[key])));
            if (equipped.TryGetValue(slot, out var id) && state.Objects?.Get<IItem>(id) is { } item)
                (slot is EquipmentSlot.MainHand or EquipmentSlot.OffHand ? holding : wearing).Add(Names.For(item, NameStyle.Indefinite));
        }
        return (wearing, holding);
    }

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
