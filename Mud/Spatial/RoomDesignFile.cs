using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JitRealm.Mud.Spatial;

/// <summary>A wall as the editor knows it; see <see cref="IHasRoomDesign.Walls"/>.</summary>
public sealed record WallDoc(int X, int Y, string Side, string Near, string Far, string Opening, string Material = "")
{
    /// <summary>What the wall is built of; a wall that does not say is built of what its near face shows.</summary>
    public string Material { get; init; } = string.IsNullOrEmpty(Material) ? Near : Material;
}

/// <summary>A piece of furniture or a flat thing, by its upper left cell and the way it faces.</summary>
public sealed record ObjectDoc(string Tile, int X, int Y, string Facing);

public sealed record ExitDoc(int X, int Y, string Exit);

/// <summary>A blueprint that stands on a cell, or <c>start</c>. Without a way to face, it is worked out in the game.</summary>
public sealed record SpotDoc(int X, int Y, string Blueprint, string? Facing = null);

/// <summary>
/// A room as the room editor works on it. <see cref="Floor"/> is indexed [y][x] and holds floor
/// materials, null for no floor. <see cref="RoomExits"/> are the exits the source declares.
/// </summary>
public sealed record RoomDoc(
    int Width,
    int Height,
    string?[][] Floor,
    IReadOnlyList<WallDoc> Walls,
    IReadOnlyList<ObjectDoc> Objects,
    IReadOnlyList<ExitDoc> Exits,
    IReadOnlyList<SpotDoc> Spots,
    IReadOnlyList<string>? RoomExits = null,
    IReadOnlyList<string>? HiddenExits = null);

/// <summary>
/// Reads and writes the part of a room's source file that the room editor owns: the floor plan and
/// the design. The rest of the file is kept as it is. Only values written out in the source can be
/// read; a room that computes its plan cannot be edited.
/// </summary>
public static class RoomDesignFile
{
    public const string FloorInterface = "IHasFloorPlan";
    public const string DesignInterface = "IHasRoomDesign";

    /// <summary>The tile of a cell that has no floor.</summary>
    public const string VoidTile = "void";

    public const int DefaultSize = 15;

    private static readonly string[] Owned =
        ["FloorPlan", "Legend", "Doors", "Spots", "FlatThings", "Facings", "FloorMaterials", "FloorPaint", "Walls", "WallMaterials"];

    private const string Marker = "// The room as drawn in the room editor (tools/RoomEditor). North is up";

    /// <summary>
    /// The room in a source file. A room with a floor plan but no design is turned into one:
    /// <paramref name="materialOfTile"/> names the material for a floor or wall tile, and the wall
    /// tiles become walls on the edges, with nothing behind them.
    /// </summary>
    public static (RoomDoc? Room, string? Error) Read(string source, TileCatalog tiles, Func<string, string> materialOfTile)
    {
        var type = FindRoom(source);
        if (type is null)
            return (null, "There is no room class in the file.");

        try
        {
            var exits = DictionaryKeys(type, "Exits");
            var hidden = StringList(type, "HiddenExits");
            var rows = StringList(type, "FloorPlan");

            if (rows is null || rows.Count == 0 || rows.All(string.IsNullOrEmpty))
                return (Empty(DefaultSize, DefaultSize, exits, hidden), null);

            var width = rows.Max(r => r.Length);
            var height = rows.Count;
            var legend = CharDictionary(type, "Legend");
            var doors = CharDictionary(type, "Doors");
            var spots = CharDictionary(type, "Spots");
            var paint = StringList(type, "FloorPaint");
            var materials = CharDictionary(type, "FloorMaterials");

            char At(int x, int y) => x < rows[y].Length ? rows[y][x] : ' ';
            TileInfo? TileAt(int x, int y) => legend.TryGetValue(At(x, y), out var name) ? tiles.Find(name) : null;

            var floor = new string?[height][];
            var walls = new List<WallDoc>();
            if (paint is not null)
            {
                for (var y = 0; y < height; y++)
                    floor[y] = Enumerable.Range(0, width).Select(x =>
                        y < paint.Count && x < paint[y].Length && materials.TryGetValue(paint[y][x], out var m) ? m : null).ToArray();
                var built = Tuples(type, "WallMaterials")
                    .ToDictionary(t => ((int)t[0], (int)t[1], (string)t[2]), t => (string)t[3]);
                walls.AddRange(Tuples(type, "Walls").Select(t =>
                    new WallDoc((int)t[0], (int)t[1], (string)t[2], (string)t[3], (string)t[4], (string)t[5],
                        built.GetValueOrDefault(((int)t[0], (int)t[1], (string)t[2]), ""))));
            }
            else
            {
                // A plan without a design: the most common floor goes under furniture and spots
                var common = legend.Values.Select(tiles.Find).Where(t => t?.Kind == "floor")
                    .OrderByDescending(t => rows.Sum(r => r.Count(c => legend.TryGetValue(c, out var n) && n == t!.Name)))
                    .FirstOrDefault()?.Name ?? "floor_wood";
                bool IsWall(int x, int y) => TileAt(x, y)?.Kind == "wall";
                for (var y = 0; y < height; y++)
                    floor[y] = Enumerable.Range(0, width).Select(x =>
                        IsWall(x, y) ? null
                        : materialOfTile(TileAt(x, y) is { Kind: "floor" } t ? t.Name : common)).ToArray();

                // A wall stands where floor meets a wall tile, and around a door in the outer row
                for (var y = 0; y <= height; y++)
                    for (var x = 0; x <= width; x++)
                        foreach (var side in new[] { "n", "w" })
                        {
                            if (side == "n" ? x >= width : y >= height)
                                continue;
                            var (ax, ay) = (x, y);
                            var (bx, by) = side == "n" ? (x, y - 1) : (x - 1, y);
                            var inA = ax < width && ay < height && floor[ay][ax] is not null;
                            var inB = bx >= 0 && by >= 0 && floor[by][bx] is not null;
                            if (inA == inB)
                                continue;
                            var (ox, oy) = inA ? (bx, by) : (ax, ay);
                            var (cx, cy) = inA ? (ax, ay) : (bx, by);
                            var outside = ox < 0 || oy < 0 || ox >= width || oy >= height;
                            var isDoor = outside && doors.ContainsKey(At(cx, cy));
                            if (!outside && !IsWall(ox, oy))
                                continue;
                            var tile = outside ? null : TileAt(ox, oy)?.Name;
                            var material = materialOfTile(tile ?? legend.Values.FirstOrDefault(n => tiles.Find(n)?.Kind == "wall") ?? "wall_stone");
                            walls.Add(new WallDoc(x, y, side, material, material, isDoor ? "door" : ""));
                        }
            }

            var objects = new List<ObjectDoc>();
            var taken = new HashSet<(int, int)>();
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    if (taken.Contains((x, y)) || TileAt(x, y) is not { IsThing: true } tile)
                        continue;
                    var turned = false;
                    if ((tile.Width, tile.Depth) != (1, 1))
                    {
                        // Turned when the run along the row is the depth and not the width
                        var run = 1;
                        while (x + run < width && At(x + run, y) == At(x, y))
                            run++;
                        turned = run != tile.Width;
                        var (w, d) = turned ? (tile.Depth, tile.Width) : (tile.Width, tile.Depth);
                        for (var dy = 0; dy < d; dy++)
                            for (var dx = 0; dx < w; dx++)
                                taken.Add((x + dx, y + dy));
                    }
                    objects.Add(new ObjectDoc(tile.Name, x, y, Facing.Default(tile, turned)));
                }
            objects.AddRange(Tuples(type, "FlatThings")
                .Select(t => new ObjectDoc((string)t[0], (int)t[1], (int)t[2],
                    tiles.Find((string)t[0]) is { } tile ? Facing.Default(tile, (bool)t[3]) : "s")));
            foreach (var t in Tuples(type, "Facings"))
            {
                var at = objects.FindIndex(o => o.Tile == (string)t[0] && o.X == (int)t[1] && o.Y == (int)t[2]);
                if (at >= 0 && Facing.IsValid((string)t[3]))
                    objects[at] = objects[at] with { Facing = (string)t[3] };
            }

            var spotFacings = Tuples(type, "Facings").Where(t => Facing.IsValid((string)t[3]))
                .ToDictionary(t => ((string)t[0], (int)t[1], (int)t[2]), t => (string)t[3]);
            var exitList = new List<ExitDoc>();
            var spotList = new List<SpotDoc>();
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    if (doors.TryGetValue(At(x, y), out var exit))
                        exitList.Add(new ExitDoc(x, y, exit));
                    else if (spots.TryGetValue(At(x, y), out var blueprint))
                        spotList.Add(new SpotDoc(x, y, blueprint, spotFacings.GetValueOrDefault((blueprint, x, y))));
                }

            return (new RoomDoc(width, height, floor, walls, objects, exitList, spotList, exits, hidden ?? []), null);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidCastException or ArgumentException or IndexOutOfRangeException)
        {
            return (null, $"The room cannot be edited: {e.Message}");
        }
    }

    private static RoomDoc Empty(int width, int height, IReadOnlyList<string> exits, IReadOnlyList<string>? hidden) =>
        new(width, height, Enumerable.Range(0, height).Select(_ => new string?[width]).ToArray(),
            [], [], [], [], exits, hidden ?? []);

    /// <summary>
    /// The source with the room written into it. Faults that would give the room no scene are returned
    /// instead, and nothing is changed. <paramref name="tileOfMaterial"/> names the floor tile of the
    /// catalogue that a material counts as.
    /// </summary>
    public static (string? Source, IReadOnlyList<string> Errors) Write(
        string source, RoomDoc room, TileCatalog tiles, Func<string, string> tileOfMaterial)
    {
        var type = FindRoom(source);
        if (type is null)
            return (null, ["There is no room class in the file."]);

        var errors = new List<string>();
        if (room.Width is < 3 or > FloorPlanReader.MaxSize || room.Height is < 3 or > FloorPlanReader.MaxSize ||
            room.Floor.Length != room.Height || room.Floor.Any(r => r.Length != room.Width))
            return (null, [$"A room is from 3 by 3 to {FloorPlanReader.MaxSize} by {FloorPlanReader.MaxSize} cells."]);

        var cells = new char[room.Height][];
        var legend = new SortedDictionary<char, string>();
        var doors = new SortedDictionary<char, string>();
        var spots = new SortedDictionary<char, string>();
        var used = new HashSet<char> { ' ' };

        char Take(string preferred)
        {
            var c = (preferred + "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789+*=%&$!?^~:;<>|/_-()[]{}")
                .First(c => c is not ('\'' or '"' or '\\') && !used.Contains(c));
            used.Add(c);
            return c;
        }

        var tileChars = new Dictionary<string, char>();
        char CharOfTile(string tile, string preferred)
        {
            if (!tileChars.TryGetValue(tile, out var c))
            {
                tileChars[tile] = c = Take(preferred);
                legend[c] = tile;
            }
            return c;
        }

        // The floor first, so that it gets the usual character
        for (var y = 0; y < room.Height; y++)
        {
            cells[y] = new char[room.Width];
            for (var x = 0; x < room.Width; x++)
            {
                var material = room.Floor[y][x];
                cells[y][x] = material is null ? CharOfTile(VoidTile, "_ ") : CharOfTile(tileOfMaterial(material), ".,`'");
            }
        }

        var flat = new List<(string Tile, int X, int Y, bool Turned)>();
        var facings = new List<(string Tile, int X, int Y, string Facing)>();
        var covered = new HashSet<(int, int)>();
        foreach (var thing in room.Objects)
        {
            if (tiles.Find(thing.Tile) is not { IsThing: true } tile)
            {
                errors.Add($"\"{thing.Tile}\" is not furniture in tiles.json.");
                continue;
            }
            if (!Facing.IsValid(thing.Facing))
            {
                errors.Add($"{tile.Name} must face n, e, s or w.");
                continue;
            }
            var turned = Facing.Turned(tile, thing.Facing);
            // Only a way that the plan itself does not imply is written out
            if (thing.Facing != Facing.Default(tile, turned && tile.Width != tile.Depth))
                facings.Add((thing.Tile, thing.X, thing.Y, thing.Facing));
            if (tile.IsFlat)
            {
                flat.Add((thing.Tile, thing.X, thing.Y, turned));
                continue;
            }

            var (w, d) = turned ? (tile.Depth, tile.Width) : (tile.Width, tile.Depth);
            var character = (w, d) == (1, 1) ? CharOfTile(tile.Name, tile.Name[..1]) : Take(tile.Name[..1].ToUpperInvariant());
            legend[character] = tile.Name;
            for (var y = thing.Y; y < thing.Y + d; y++)
                for (var x = thing.X; x < thing.X + w; x++)
                {
                    if (x < 0 || y < 0 || x >= room.Width || y >= room.Height)
                        errors.Add($"{tile.Name} reaches outside the room.");
                    else if (!covered.Add((x, y)))
                        errors.Add($"Two things stand at row {y + 1}, column {x + 1}.");
                    else
                        cells[y][x] = character;
                }
        }

        foreach (var exit in room.Exits)
            Mark(exit.X, exit.Y, doors, exit.Exit, exit.Exit[..1].ToUpperInvariant() + "NSEWUD");
        foreach (var spot in room.Spots)
        {
            if (spot.Facing is not null)
                facings.Add((spot.Blueprint, spot.X, spot.Y, spot.Facing));
            Mark(spot.X, spot.Y, spots, spot.Blueprint,
                spot.Blueprint == FloorPlanReader.StartSpot ? "@" : Path.GetFileName(spot.Blueprint)[..1].ToLowerInvariant());
        }

        void Mark(int x, int y, SortedDictionary<char, string> into, string value, string preferred)
        {
            if (x < 0 || y < 0 || x >= room.Width || y >= room.Height)
                errors.Add($"{value} is outside the room.");
            else if (room.Floor[y][x] is null)
                errors.Add($"{value} at row {y + 1}, column {x + 1} has no floor to stand on.");
            else if (!covered.Add((x, y)))
                errors.Add($"Two things stand at row {y + 1}, column {x + 1}.");
            else
            {
                var c = Take(preferred);
                into[c] = value;
                cells[y][x] = c;
            }
        }

        if (errors.Count > 0)
            return (null, errors);

        var materialChars = new Dictionary<string, char>(StringComparer.Ordinal);
        foreach (var material in room.Floor.SelectMany(r => r).OfType<string>().Distinct().Order(StringComparer.Ordinal))
            materialChars[material] = (char)('a' + materialChars.Count);
        if (materialChars.Count > 26)
            return (null, ["A room can have at most 26 floor materials."]);

        var rows = cells.Select(r => new string(r)).ToList();
        var paint = room.Floor.Select(r => new string(r.Select(m => m is null ? ' ' : materialChars[m]).ToArray())).ToList();
        var walls = room.Walls.OrderBy(w => w.Y).ThenBy(w => w.X).ThenBy(w => w.Side, StringComparer.Ordinal).ToList();

        // In an order that does not depend on the one the things came in, so that saving twice gives the same file
        facings = facings.OrderBy(f => f.Y).ThenBy(f => f.X).ThenBy(f => f.Tile, StringComparer.Ordinal).ToList();

        var exitNames = DictionaryKeys(type, "Exits");
        var hidden = StringList(type, "HiddenExits") ?? [];
        var check = FloorPlanReader.Read(rows, legend, doors, spots, exitNames,
            new HashSet<string>(hidden, StringComparer.OrdinalIgnoreCase), tiles, flat,
            new DesignSource(materialChars.ToDictionary(m => m.Value, m => m.Key), paint,
                walls.Select(w => (w.X, w.Y, w.Side, w.Near, w.Far, w.Opening)).ToList(),
                walls.Select(w => (w.X, w.Y, w.Side, w.Material)).ToList()), facings);
        if (!check.Ok)
            return (null, check.Errors);

        var newLine = source.Contains("\r\n") ? "\r\n" : "\n";
        var block = Block(rows, legend, doors, spots, flat, facings,
            materialChars.OrderBy(m => m.Value).ToList(), paint, walls, newLine);
        return (Splice(source, type, block, newLine), []);
    }

    private static string Block(
        List<string> rows, IDictionary<char, string> legend, IDictionary<char, string> doors, IDictionary<char, string> spots,
        List<(string Tile, int X, int Y, bool Turned)> flat, List<(string Tile, int X, int Y, string Facing)> facings,
        List<KeyValuePair<string, char>> materials,
        List<string> paint, List<WallDoc> walls, string newLine)
    {
        var text = new StringBuilder();
        void Line(string line = "") => text.Append(line).Append(newLine);
        static string Q(string value) => SymbolDisplay.FormatLiteral(value, quote: true);
        static string C(char value) => SymbolDisplay.FormatLiteral(value, quote: true);

        void Rows(string name, List<string> lines)
        {
            Line($"    public IReadOnlyList<string> {name} => new[]");
            Line("    {");
            foreach (var row in lines)
                Line($"        {Q(row)},");
            Line("    };");
            Line();
        }

        void Dictionary(string name, IEnumerable<KeyValuePair<char, string>> entries)
        {
            var list = entries.ToList();
            if (list.Count == 0)
            {
                Line($"    public IReadOnlyDictionary<char, string> {name} => new Dictionary<char, string>();");
            }
            else
            {
                Line($"    public IReadOnlyDictionary<char, string> {name} => new Dictionary<char, string>");
                Line("    {");
                foreach (var (c, value) in list)
                    Line($"        [{C(c)}] = {Q(value)},");
                Line("    };");
            }
            Line();
        }

        Line($"    {Marker}");
        Rows("FloorPlan", rows);
        Dictionary("Legend", legend);
        Dictionary("Doors", doors);
        Dictionary("Spots", spots);

        if (flat.Count > 0)
        {
            Line("    public IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => new[]");
            Line("    {");
            foreach (var (tile, x, y, turned) in flat)
                Line($"        ({Q(tile)}, {x}, {y}, {(turned ? "true" : "false")}),");
            Line("    };");
            Line();
        }

        if (facings.Count > 0)
        {
            Line("    public IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => new[]");
            Line("    {");
            foreach (var (tile, x, y, facing) in facings)
                Line($"        ({Q(tile)}, {x}, {y}, {Q(facing)}),");
            Line("    };");
            Line();
        }

        Dictionary("FloorMaterials", materials.Select(m => new KeyValuePair<char, string>(m.Value, m.Key)));
        Rows("FloorPaint", paint);

        const string wallType = "IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)>";
        if (walls.Count == 0)
        {
            Line($"    public {wallType} Walls => [];");
        }
        else
        {
            Line($"    public {wallType} Walls => new[]");
            Line("    {");
            foreach (var w in walls)
                Line($"        ({w.X}, {w.Y}, {Q(w.Side)}, {Q(w.Near)}, {Q(w.Far)}, {Q(w.Opening)}),");
            Line("    };");
        }

        var covered = walls.Where(w => w.Material != w.Near).ToList();
        if (covered.Count > 0)
        {
            Line();
            Line("    public IReadOnlyList<(int X, int Y, string Side, string Material)> WallMaterials => new[]");
            Line("    {");
            foreach (var w in covered)
                Line($"        ({w.X}, {w.Y}, {Q(w.Side)}, {Q(w.Material)}),");
            Line("    };");
        }

        return text.ToString();
    }

    // Takes the owned properties out, puts the block where the first of them was and names the interface
    private static string Splice(string source, ClassDeclarationSyntax type, string block, string newLine)
    {
        var owned = type.Members.OfType<PropertyDeclarationSyntax>()
            .Where(p => Owned.Contains(p.Identifier.Text)).ToList();
        var edits = new List<(int Start, int Length, string Text)>();

        for (var i = 0; i < owned.Count; i++)
        {
            var span = owned[i].FullSpan;
            edits.Add((span.Start, span.Length, i == 0 ? newLine + block : ""));
        }
        if (owned.Count == 0)
        {
            var at = source.IndexOf('\n', type.OpenBraceToken.Span.End);
            edits.Add((at < 0 ? type.OpenBraceToken.Span.End : at + 1, 0, block + newLine));
        }

        var bases = type.BaseList!.Types;
        if (!bases.Any(b => b.Type.ToString() == DesignInterface))
        {
            var floor = bases.FirstOrDefault(b => b.Type.ToString() == FloorInterface);
            edits.Add(floor is null
                ? (bases.Last().Span.End, 0, $", {DesignInterface}")
                : (floor.Span.Start, floor.Span.Length, DesignInterface));
        }

        var text = new StringBuilder(source);
        foreach (var (start, length, replacement) in edits.OrderByDescending(e => e.Start))
            text.Remove(start, length).Insert(start, replacement);
        return text.ToString();
    }

    // The room class: the one with a plan, else the first that has a base class
    private static ClassDeclarationSyntax? FindRoom(string source)
    {
        var classes = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<ClassDeclarationSyntax>().Where(c => c.BaseList is not null).ToList();
        return classes.FirstOrDefault(c => c.BaseList!.Types.Any(b => b.Type.ToString() is FloorInterface or DesignInterface))
            ?? classes.FirstOrDefault(c => c.BaseList!.Types.Any(b => b.Type.ToString().EndsWith("RoomBase", StringComparison.Ordinal)));
    }

    private static ExpressionSyntax? Value(ClassDeclarationSyntax type, string name)
    {
        var property = type.Members.OfType<PropertyDeclarationSyntax>().FirstOrDefault(p => p.Identifier.Text == name);
        if (property is null)
            return null;
        return property.ExpressionBody?.Expression ?? property.Initializer?.Value
            ?? throw new NotSupportedException($"{name} is computed; write it out as a list.");
    }

    // The items of an array, a collection expression or an initializer
    private static IEnumerable<ExpressionSyntax> Items(ExpressionSyntax value, string name) => value switch
    {
        ImplicitArrayCreationExpressionSyntax a => a.Initializer.Expressions,
        ArrayCreationExpressionSyntax { Initializer: { } i } => i.Expressions,
        CollectionExpressionSyntax c => c.Elements.Select(e =>
            (e as ExpressionElementSyntax)?.Expression ?? throw new NotSupportedException($"{name} is computed.")),
        BaseObjectCreationExpressionSyntax o => o.Initializer?.Expressions ?? Enumerable.Empty<ExpressionSyntax>(),
        _ => throw new NotSupportedException($"{name} is computed; write it out as a list.")
    };

    private static object Literal(ExpressionSyntax e) => e switch
    {
        LiteralExpressionSyntax l when l.Token.Value is { } v => v,
        _ => throw new NotSupportedException($"\"{e}\" is not a written-out value.")
    };

    private static List<string>? StringList(ClassDeclarationSyntax type, string name) =>
        Value(type, name) is { } value ? Items(value, name).Select(e => (string)Literal(e)).ToList() : null;

    private static IEnumerable<(ExpressionSyntax Key, ExpressionSyntax Value)> Pairs(ClassDeclarationSyntax type, string name)
    {
        if (Value(type, name) is not { } value)
            yield break;
        foreach (var item in Items(value, name))
        {
            yield return item switch
            {
                AssignmentExpressionSyntax { Left: ImplicitElementAccessSyntax key } a =>
                    (key.ArgumentList.Arguments[0].Expression, a.Right),
                InitializerExpressionSyntax { Expressions.Count: 2 } pair => (pair.Expressions[0], pair.Expressions[1]),
                _ => throw new NotSupportedException($"{name} is computed; write it out entry by entry.")
            };
        }
    }

    private static Dictionary<char, string> CharDictionary(ClassDeclarationSyntax type, string name) =>
        Pairs(type, name).ToDictionary(p => (char)Literal(p.Key), p => (string)Literal(p.Value));

    private static List<string> DictionaryKeys(ClassDeclarationSyntax type, string name)
    {
        try
        {
            return Pairs(type, name).Select(p => (string)Literal(p.Key)).ToList();
        }
        catch (NotSupportedException)
        {
            return [];
        }
    }

    private static List<object[]> Tuples(ClassDeclarationSyntax type, string name) =>
        Value(type, name) is { } value
            ? Items(value, name).Select(e => e is TupleExpressionSyntax t
                ? t.Arguments.Select(a => Literal(a.Expression)).ToArray()
                : throw new NotSupportedException($"{name} must be written out as tuples.")).ToList()
            : [];
}
