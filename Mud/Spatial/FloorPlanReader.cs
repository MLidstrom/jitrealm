namespace JitRealm.Mud.Spatial;

/// <summary>A door of a floor plan: where it is and which exit it leads to.</summary>
public sealed record PlanDoor(int X, int Y, string Exit);

/// <summary>A place where a blueprint stands, or where an arrival without a door is put.</summary>
public sealed record PlanSpot(int X, int Y, string Blueprint);

/// <summary>
/// A piece of furniture or a flat thing: its upper left cell and the cells it covers as placed.
/// <paramref name="Turned"/> means that its sides are swapped against the catalogue.
/// </summary>
public sealed record PlanThing(string Tile, int X, int Y, int Width, int Depth, bool Turned);

/// <summary>A floor plan that has been read and checked.</summary>
public sealed class ReadPlan
{
    public ReadPlan(int width, int height, char[][] cells, IReadOnlyList<PlanDoor> doors,
        IReadOnlyList<PlanSpot> spots, (int X, int Y)? start,
        IReadOnlyList<PlanThing> things, IReadOnlyList<PlanThing> flatThings, bool[][] walkable,
        string?[][] ground, string? defaultFloor, string? defaultWall)
    {
        _walkable = walkable;
        Ground = ground;
        DefaultFloor = defaultFloor;
        DefaultWall = defaultWall;
        Width = width;
        Height = height;
        Cells = cells;
        Doors = doors;
        Spots = spots;
        Start = start;
        Things = things;
        FlatThings = flatThings;
    }

    private readonly bool[][] _walkable;

    /// <summary>Whether a cell is on the plan and can be stood on. A door of a hidden exit counts as wall.</summary>
    public bool IsWalkable(int x, int y) => x >= 0 && y >= 0 && y < Height && x < Width && _walkable[y][x];

    public int Width { get; }
    public int Height { get; }

    /// <summary>The floor or wall tile of each cell, indexed [y][x]; null under doors, spots and furniture.</summary>
    public string?[][] Ground { get; }

    /// <summary>The floor to draw where the plan names none, and the wall that stands in for a hidden door.</summary>
    public string? DefaultFloor { get; }
    public string? DefaultWall { get; }

    /// <summary>The characters as written, indexed [y][x].</summary>
    public char[][] Cells { get; }

    public IReadOnlyList<PlanDoor> Doors { get; }

    /// <summary>The spots that hold a blueprint (not <c>start</c>).</summary>
    public IReadOnlyList<PlanSpot> Spots { get; }

    public (int X, int Y)? Start { get; }

    /// <summary>The furniture on the plan, one entry per thing however many cells it takes.</summary>
    public IReadOnlyList<PlanThing> Things { get; }

    /// <summary>The flat things that lie under the rest, in the order they are laid.</summary>
    public IReadOnlyList<PlanThing> FlatThings { get; }
}

public sealed record FloorPlanResult(ReadPlan? Plan, IReadOnlyList<string> Errors)
{
    public bool Ok => Plan is not null;
}

/// <summary>
/// Reads and checks a floor plan (docs/plan_client2_isometric_2026-12-21.md, section 4.3). The
/// checks are about the plan alone, so they run the same way on load and in the tests. A plan with
/// any fault gives no <see cref="ReadPlan"/> at all: the room works without a scene.
/// </summary>
public static class FloorPlanReader
{
    public const int MaxSize = 32;
    public const string StartSpot = "start";

    public static FloorPlanResult Read(IHasFloorPlan room, TileCatalog tiles) =>
        Read(room.FloorPlan, room.Legend, room.Doors, room.Spots, room.Exits.Keys, room.HiddenExits, tiles,
            room.FlatThings);

    public static FloorPlanResult Read(
        IReadOnlyList<string> rows,
        IReadOnlyDictionary<char, string> legend,
        IReadOnlyDictionary<char, string> doors,
        IReadOnlyDictionary<char, string> spots,
        IEnumerable<string> exits,
        IReadOnlySet<string> hiddenExits,
        TileCatalog tiles,
        IReadOnlyList<(string Tile, int X, int Y, bool Turned)>? flat = null)
    {
        var errors = new List<string>();

        if (rows.Count == 0 || rows.All(string.IsNullOrEmpty))
            return Fail("The floor plan is empty.");

        var width = rows[0].Length;
        var height = rows.Count;
        if (width > MaxSize || height > MaxSize)
            errors.Add($"The floor plan is {width} by {height}; the most is {MaxSize} by {MaxSize}.");
        for (var y = 0; y < rows.Count; y++)
            if (rows[y].Length != width)
                errors.Add($"Row {y + 1} has {rows[y].Length} characters, but row 1 has {width}.");

        // A character may mean one thing only
        foreach (var c in legend.Keys.Intersect(doors.Keys).Union(legend.Keys.Intersect(spots.Keys)).Union(doors.Keys.Intersect(spots.Keys)))
            errors.Add($"'{c}' is used in more than one of Legend, Doors and Spots.");

        foreach (var (c, name) in legend)
            if (tiles.Find(name) is null)
                errors.Add($"Legend '{c}' names \"{name}\", which is not in tiles.json.");

        var exitSet = new HashSet<string>(exits, StringComparer.OrdinalIgnoreCase);
        foreach (var (c, exit) in doors)
            if (!exitSet.Contains(exit))
                errors.Add($"Door '{c}' leads to \"{exit}\", but the room has no such exit.");

        var startCount = spots.Count(s => s.Value == StartSpot);
        if (startCount > 1)
            errors.Add("More than one spot is the start.");

        // What is on the plan
        var cells = new char[height][];
        var doorList = new List<PlanDoor>();
        var spotList = new List<PlanSpot>();
        (int X, int Y)? start = null;
        for (var y = 0; y < rows.Count; y++)
        {
            cells[y] = rows[y].ToCharArray();
            for (var x = 0; x < rows[y].Length; x++)
            {
                var c = rows[y][x];
                if (doors.TryGetValue(c, out var exit))
                    doorList.Add(new PlanDoor(x, y, exit));
                else if (spots.TryGetValue(c, out var blueprint))
                {
                    if (blueprint == StartSpot)
                        start ??= (x, y);
                    else
                        spotList.Add(new PlanSpot(x, y, blueprint));
                }
                else if (!legend.ContainsKey(c))
                    errors.Add($"Row {y + 1}, column {x + 1}: '{c}' is not in Legend, Doors or Spots.");
            }
        }

        var things = ReadThings(rows, legend, tiles, errors);
        var flatThings = ReadFlat(rows, legend, tiles, flat ?? [], errors);

        // Every visible exit has a door
        var doorExits = new HashSet<string>(doors.Values, StringComparer.OrdinalIgnoreCase);
        foreach (var exit in exitSet.Where(e => !hiddenExits.Contains(e) && !doorExits.Contains(e)))
            errors.Add($"The exit \"{exit}\" is shown but has no door on the plan.");

        // A door that is declared must be on the plan
        foreach (var (c, exit) in doors)
            if (!rows.Any(r => r.Contains(c)))
                errors.Add($"Door '{c}' (\"{exit}\") does not appear on the plan.");

        if (errors.Count == 0)
        {
            var reached = Reach(cells, width, height, legend, tiles, start ?? (doorList.Count > 0 ? (doorList[0].X, doorList[0].Y) : null));
            var from = start is not null ? "the start" : "the first door";
            foreach (var d in doorList)
                if (!reached.Contains((d.X, d.Y)))
                    errors.Add($"The door to \"{d.Exit}\" at row {d.Y + 1}, column {d.X + 1} cannot be reached from {from}.");
            foreach (var s in spotList)
                if (!reached.Contains((s.X, s.Y)))
                    errors.Add($"{s.Blueprint} at row {s.Y + 1}, column {s.X + 1} cannot be reached from {from}.");
        }

        if (errors.Count > 0)
            return new FloorPlanResult(null, errors);

        var ground = cells.Select(row => row.Select(c =>
            legend.TryGetValue(c, out var name) && tiles.Find(name) is { Kind: "floor" or "wall" } ? name : null)
            .ToArray()).ToArray();

        return new FloorPlanResult(new ReadPlan(width, height, cells, doorList, spotList, start, things, flatThings,
            Walkable(cells, legend, doors, hiddenExits, tiles), ground,
            MostUsed(ground, "floor", tiles), MostUsed(ground, "wall", tiles)), errors);

        FloorPlanResult Fail(string message) => new(null, [message]);
    }

    /// <summary>
    /// The furniture on the plan. A thing of one cell is one per character. For a larger thing each
    /// connected area of one character is one thing and must be exactly its size, either way round.
    /// </summary>
    private static List<PlanThing> ReadThings(IReadOnlyList<string> rows,
        IReadOnlyDictionary<char, string> legend, TileCatalog tiles, List<string> errors)
    {
        var things = new List<PlanThing>();

        foreach (var (c, name) in legend)
            if (tiles.Find(name) is { IsFlat: true } && rows.Any(r => r.Contains(c)))
                errors.Add($"Legend '{c}' puts \"{name}\" on the plan, but it is flat: list it in FlatThings.");

        var taken = new HashSet<(int, int)>();
        for (var y = 0; y < rows.Count; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                var c = rows[y][x];
                if (taken.Contains((x, y)) || !legend.TryGetValue(c, out var name) ||
                    tiles.Find(name) is not { IsThing: true, IsFlat: false } tile)
                    continue;

                if ((tile.Width, tile.Depth) == (1, 1))
                {
                    things.Add(new PlanThing(name, x, y, 1, 1, false));
                    continue;
                }

                var area = Area(rows, x, y, taken);
                var left = area.Min(p => p.X);
                var top = area.Min(p => p.Y);
                var width = area.Max(p => p.X) - left + 1;
                var depth = area.Max(p => p.Y) - top + 1;
                var asListed = (width, depth) == (tile.Width, tile.Depth);
                var turned = !asListed && (width, depth) == (tile.Depth, tile.Width);
                if (area.Count != width * depth || !(asListed || turned))
                {
                    errors.Add($"\"{name}\" ('{c}') at row {y + 1}, column {x + 1} must fill {tile.Width} by {tile.Depth} cells " +
                        "(or turned). Two of them side by side need a character each.");
                    continue;
                }

                things.Add(new PlanThing(name, left, top, width, depth, turned));
            }
        }

        return things;
    }

    /// <summary>The cells joined to a first one, in four directions, that hold the same character.</summary>
    private static List<(int X, int Y)> Area(IReadOnlyList<string> rows, int x, int y, HashSet<(int, int)> taken)
    {
        var c = rows[y][x];
        var area = new List<(int X, int Y)>();
        var queue = new Queue<(int X, int Y)>();
        taken.Add((x, y));
        queue.Enqueue((x, y));
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            area.Add(cell);
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var nx = cell.X + dx;
                var ny = cell.Y + dy;
                if (ny < 0 || ny >= rows.Count || nx < 0 || nx >= rows[ny].Length || rows[ny][nx] != c || !taken.Add((nx, ny)))
                    continue;
                queue.Enqueue((nx, ny));
            }
        }

        return area;
    }

    /// <summary>The flat things: each must be flat, lie wholly on the plan and not on a wall.</summary>
    private static List<PlanThing> ReadFlat(IReadOnlyList<string> rows, IReadOnlyDictionary<char, string> legend,
        TileCatalog tiles, IReadOnlyList<(string Tile, int X, int Y, bool Turned)> flat, List<string> errors)
    {
        var things = new List<PlanThing>();
        foreach (var (name, x, y, turned) in flat)
        {
            var at = $"Flat thing \"{name}\" at row {y + 1}, column {x + 1}";
            var tile = name is null ? null : tiles.Find(name);
            if (tile is null)
            {
                errors.Add($"{at} is not in tiles.json.");
                continue;
            }
            if (!tile.IsFlat)
            {
                errors.Add($"{at} is not flat (an object of height 0): put it on the plan instead.");
                continue;
            }

            var width = turned ? tile.Depth : tile.Width;
            var depth = turned ? tile.Width : tile.Depth;
            if (x < 0 || y < 0 || y + depth > rows.Count ||
                Enumerable.Range(y, depth).Any(row => x + width > rows[row].Length))
            {
                errors.Add($"{at} reaches outside the plan.");
                continue;
            }

            var onWall = Enumerable.Range(y, depth).Any(row => Enumerable.Range(x, width).Any(col =>
                legend.TryGetValue(rows[row][col], out var under) && tiles.Find(under)?.Kind == "wall"));
            if (onWall)
            {
                errors.Add($"{at} lies on a wall.");
                continue;
            }

            things.Add(new PlanThing(name!, x, y, width, depth, turned && tile.Width != tile.Depth));
        }

        return things;
    }

    // The most common tile of a kind on the plan, else the first one the catalogue has
    private static string? MostUsed(string?[][] ground, string kind, TileCatalog tiles) =>
        ground.SelectMany(row => row)
            .Where(name => name is not null && tiles.Find(name)!.Kind == kind)
            .GroupBy(name => name)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key)
            .FirstOrDefault()
        ?? tiles.All.Where(t => t.Kind == kind).Select(t => t.Name).Order(StringComparer.Ordinal).FirstOrDefault();

    private static bool[][] Walkable(char[][] cells, IReadOnlyDictionary<char, string> legend,
        IReadOnlyDictionary<char, string> doors, IReadOnlySet<string> hiddenExits, TileCatalog tiles)
    {
        var hidden = new HashSet<string>(hiddenExits, StringComparer.OrdinalIgnoreCase);
        return cells.Select(row => row.Select(c =>
            doors.TryGetValue(c, out var exit) ? !hidden.Contains(exit)
            : !legend.TryGetValue(c, out var name) || tiles.Find(name)?.Walkable == true).ToArray()).ToArray();
    }

    /// <summary>Which cells can be walked to from a first cell, in four directions. Doors and spots can be walked on.</summary>
    private static HashSet<(int X, int Y)> Reach(char[][] cells, int width, int height,
        IReadOnlyDictionary<char, string> legend, TileCatalog tiles, (int X, int Y)? from)
    {
        var seen = new HashSet<(int, int)>();
        if (from is not { } first)
            return seen;

        bool Walkable(int x, int y) =>
            !legend.TryGetValue(cells[y][x], out var name) || tiles.Find(name)?.Walkable == true;

        var queue = new Queue<(int X, int Y)>();
        seen.Add(first);
        queue.Enqueue(first);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var nx = x + dx;
                var ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height || !Walkable(nx, ny) || !seen.Add((nx, ny)))
                    continue;
                queue.Enqueue((nx, ny));
            }
        }

        return seen;
    }
}
