using System.Text.Json;

namespace JitRealm.Mud.Spatial;

/// <summary>A light that a tile gives: colour as #rrggbb, radius in tiles, flicker 0 to 1.</summary>
public sealed record TileLight(string Color, double Radius, double Flicker);

/// <summary>
/// One entry of <c>World/data/tiles.json</c>. The server reads <see cref="Walkable"/> and the size;
/// the client reads the rest (which sprite to draw, how tall it is, what light it gives).
/// <see cref="Height"/> is counted in tile sides: a chair or a table is 1, a wall or a wardrobe 2.
/// A thing of height 0 is flat: it can be walked over and things can stand on it.
/// One can sit on a <see cref="Seat"/>, one person to a cell; from behind only if it has no <see cref="Backrest"/>.
/// <see cref="Width"/> (along x) and <see cref="Depth"/> (along y) are the cells it takes up.
/// </summary>
public sealed record TileInfo(
    string Name,
    string Kind,
    string Material,
    string Sprite,
    bool Walkable,
    int Height,
    TileLight? Light,
    int Width = 1,
    int Depth = 1,
    string Facing = "s",
    bool Seat = false,
    bool Backrest = false)
{
    /// <summary>Furniture and the like, as opposed to floor and wall.</summary>
    public bool IsThing => Kind is "object" or "decal";

    public bool IsFlat => IsThing && Height == 0;
}

/// <summary>The tiles a floor plan may use, by name.</summary>
public sealed class TileCatalog
{
    public static readonly string[] Kinds = ["floor", "wall", "object", "decal"];

    /// <summary>The longest side a thing can have, in cells.</summary>
    public const int MaxThingSize = 8;

    private readonly Dictionary<string, TileInfo> _tiles;

    public TileCatalog(IEnumerable<TileInfo> tiles) =>
        _tiles = tiles.ToDictionary(t => t.Name, StringComparer.Ordinal);

    public static TileCatalog Empty { get; } = new([]);

    public IReadOnlyCollection<TileInfo> All => _tiles.Values;

    public TileInfo? Find(string name) => _tiles.GetValueOrDefault(name);

    /// <summary>Read a catalogue file. A file that is missing or damaged gives an error, never a half catalogue.</summary>
    public static (TileCatalog? Catalog, string? Error) Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"Cannot read {Path.GetFileName(path)}: {e.Message}");
        }

        return Parse(json);
    }

    public static (TileCatalog? Catalog, string? Error) Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("tiles", out var tiles) ||
                tiles.ValueKind != JsonValueKind.Object)
                return (null, "tiles.json must be an object with a \"tiles\" object.");

            var list = new List<TileInfo>();
            foreach (var entry in tiles.EnumerateObject())
            {
                var (tile, error) = ReadTile(entry.Name, entry.Value);
                if (tile is null)
                    return (null, $"Tile \"{entry.Name}\": {error}");
                list.Add(tile);
            }

            return (new TileCatalog(list), null);
        }
        catch (JsonException e)
        {
            return (null, $"tiles.json is not valid JSON: {e.Message}");
        }
    }

    private static (TileInfo?, string?) ReadTile(string name, JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object)
            return (null, "must be an object.");

        var kind = Text(e, "kind");
        if (kind is null || !Kinds.Contains(kind))
            return (null, $"\"kind\" must be one of {string.Join(", ", Kinds)}.");

        var sprite = Text(e, "sprite");
        if (string.IsNullOrWhiteSpace(sprite))
            return (null, "\"sprite\" is missing.");

        if (!e.TryGetProperty("walkable", out var walkable) ||
            walkable.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return (null, "\"walkable\" must be true or false.");

        var height = 0;
        if (e.TryGetProperty("height", out var h) && !(h.TryGetInt32(out height) && height is >= 0 and <= 16))
            return (null, "\"height\" must be a whole number from 0 to 16.");

        TileLight? light = null;
        if (e.TryGetProperty("light", out var l))
        {
            var color = Text(l, "color");
            if (color is null || !IsColor(color))
                return (null, "\"light.color\" must look like #rrggbb.");
            if (!l.TryGetProperty("radius", out var r) || !r.TryGetDouble(out var radius) || radius is <= 0 or > 16)
                return (null, "\"light.radius\" must be a number above 0 and at most 16.");
            var flicker = 0.0;
            if (l.TryGetProperty("flicker", out var f) && !(f.TryGetDouble(out flicker) && flicker is >= 0 and <= 1))
                return (null, "\"light.flicker\" must be a number from 0 to 1.");
            light = new TileLight(color, radius, flicker);
        }

        var (width, depth) = (1, 1);
        if (e.TryGetProperty("size", out var size))
        {
            if (size.ValueKind != JsonValueKind.Array || size.GetArrayLength() != 2 ||
                !ReadSide(size[0], out width) || !ReadSide(size[1], out depth))
                return (null, $"\"size\" must be two whole numbers from 1 to {MaxThingSize}.");
        }

        var facing = Text(e, "facing") ?? "s";
        if (!Spatial.Facing.IsValid(facing))
            return (null, "\"facing\" must be \"n\", \"e\", \"s\" or \"w\".");

        var seat = false;
        if (e.TryGetProperty("seat", out var s))
        {
            if (s.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return (null, "\"seat\" must be true or false.");
            seat = s.GetBoolean();
        }
        var backrest = e.TryGetProperty("backrest", out var b) && b.ValueKind == JsonValueKind.True;

        var tile = new TileInfo(name, kind, Text(e, "material") ?? "", sprite, walkable.GetBoolean(), height, light, width, depth, facing, seat, backrest);
        if (seat && (!tile.IsThing || tile.IsFlat))
            return (null, "only an object with a height can be a \"seat\".");
        if (!tile.IsThing && (width, depth) != (1, 1))
            return (null, "only an object can have a \"size\" larger than one cell.");
        if (tile.IsThing && tile.Walkable != (height == 0))
            return (null, "\"walkable\" must be true for an object of height 0 and false for a taller one.");

        return (tile, null);
    }

    private static bool ReadSide(JsonElement e, out int side)
    {
        side = 0;
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out side) && side is >= 1 and <= MaxThingSize;
    }

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool IsColor(string s) =>
        s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);
}
