using System.Text.Json;
using System.Text.RegularExpressions;

namespace JitRealm.Mud;

/// <summary>A garment: where it is worn, how many colours it takes (0 to 2) and what it is called, with {0} and {1} for the colours.</summary>
public sealed record GarmentInfo(string Slot, int Colours, string Text);

/// <summary>
/// <c>World/data/looks.json</c>: the parts and colours a person can be made of, each with its words in text.
/// The pictures of the same names are in <c>web/static/assets/figures/figures.json</c>; a test compares the two.
/// </summary>
public sealed partial record LookCatalog(
    string Default,
    IReadOnlyDictionary<string, string> Bodies,
    IReadOnlyDictionary<string, string> Skin,
    IReadOnlyDictionary<string, string> Faces,
    IReadOnlyDictionary<string, string> Hair,
    IReadOnlyDictionary<string, string> HairColours,
    IReadOnlyDictionary<string, string> Beards,
    IReadOnlyDictionary<string, string> Glasses,
    IReadOnlyDictionary<string, GarmentInfo> Clothes,
    IReadOnlyDictionary<string, string> Colours)
{
    /// <summary>What a person is made of, in the order of the line. Other clothes are items.</summary>
    public static readonly string[] Keys = ["body", "skin", "face", "hair", "beard", "glasses", "top", "bottom", "feet"];

    /// <summary>Where only items are worn; they stand last in the line.</summary>
    public static readonly string[] ItemKeys = ["front", "back", "waist", "neck", "head"];

    /// <summary>The longest line there can be, with something worn in every place. Keeps a full room within one message.</summary>
    public const int MaxLine = 270;

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, AllowTrailingCommas = true };

    [GeneratedRegex("^[a-z0-9_]{1,20}$")]
    private static partial Regex NameForm();

    /// <summary>The names that can be chosen for a key, without colours.</summary>
    public IEnumerable<string> Choices(string key) => key switch
    {
        "body" => Bodies.Keys,
        "skin" => Skin.Keys,
        "face" => Faces.Keys,
        "hair" => Hair.Keys,
        "beard" => Beards.Keys,
        "glasses" => Glasses.Keys,
        _ => Clothes.Where(c => c.Value.Slot == key).Select(c => c.Key)
    };

    /// <summary>The colours that can be chosen for a key, and how many a choice there takes.</summary>
    public (IEnumerable<string> Names, int Count) ColoursOf(string key, string choice) => key switch
    {
        "hair" => (HairColours.Keys, 1),
        "body" or "skin" or "face" or "beard" or "glasses" => ([], 0),
        _ => (Colours.Keys, Clothes.GetValueOrDefault(choice)?.Colours ?? 0)
    };

    /// <summary>Whether a value such as <c>tunic/red/linen</c> can stand after a key.</summary>
    public bool Allows(string key, string value)
    {
        return Keys.Contains(key) && Choices(key).Contains(value.Split('/')[0]) && HasItsColours(key, value);
    }

    /// <summary>The key that a worn garment such as <c>straw_hat/straw/red</c> stands after, or null when it is not in the list.</summary>
    public string? KeyOf(string worn) =>
        Clothes.GetValueOrDefault(worn.Split('/')[0])?.Slot is { } key && (Keys.Contains(key) || ItemKeys.Contains(key)) && HasItsColours(key, worn)
            ? key
            : null;

    /// <summary>A garment and its colours in words: "blue tunic with linen sleeves".</summary>
    public string WordsFor(string garment)
    {
        var parts = garment.Split('/');
        var text = Clothes[parts[0]].Text;
        for (var i = 1; i < parts.Length; i++)
            text = text.Replace($"{{{i - 1}}}", Colours[parts[i]]);
        return text;
    }

    private bool HasItsColours(string key, string value)
    {
        var parts = value.Split('/');
        var (names, count) = ColoursOf(key, parts[0]);
        return parts.Length == count + 1 && parts.Skip(1).All(names.Contains);
    }

    /// <summary>Read the file. One that is missing or damaged gives an error, never half a catalogue.</summary>
    public static (LookCatalog? Catalog, string? Error) Load(string path)
    {
        try
        {
            return Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"Cannot read looks.json: {e.Message}");
        }
    }

    public static (LookCatalog? Catalog, string? Error) Parse(string json)
    {
        LookCatalog? read;
        try
        {
            read = JsonSerializer.Deserialize<LookCatalog>(json, Options);
        }
        catch (JsonException e)
        {
            return (null, $"looks.json is not valid: {e.Message}");
        }

        IReadOnlyDictionary<string, string>?[] lists =
            [read?.Bodies, read?.Skin, read?.Faces, read?.Hair, read?.HairColours, read?.Beards, read?.Glasses, read?.Colours];
        if (read?.Default is null || read.Clothes is null || lists.Any(l => l is null))
            return (null, "looks.json must have default, bodies, skin, faces, hair, hairColours, beards, glasses, clothes and colours.");
        if (lists.SelectMany(l => l!.Keys).Concat(read.Clothes.Keys).FirstOrDefault(n => !NameForm().IsMatch(n)) is { } name)
            return (null, $"looks.json: \"{name}\" must be at most 20 small letters, digits and underscores.");
        if (read.Clothes.FirstOrDefault(c => c.Value is not { Slot: not null, Text: not null, Colours: >= 0 and <= 2 }) is { Key: { } garment })
            return (null, $"looks.json: \"{garment}\" must have a slot, 0 to 2 colours and a text.");

        // Everything else falls back on the default, so it has to be whole
        var (person, faults) = Appearance.Read(read.Default, null, read);
        if (faults.Count > 0 || person.Count != Keys.Length)
            return (null, $"looks.json: the default must have a known value for each of {string.Join(", ", Keys)}.");
        return (read, null);
    }
}
