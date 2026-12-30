namespace JitRealm.Mud.Spatial;

/// <summary>A door of a floor plan: where it is and which exit it leads to.</summary>
public sealed record PlanDoor(int X, int Y, string Exit);

/// <summary>A place where a blueprint stands, or where an arrival without a door is put.</summary>
public sealed record PlanSpot(int X, int Y, string Blueprint, string? Facing = null);

/// <summary>
/// A piece of furniture or a flat thing: its upper left cell and the cells it covers as placed.
/// <paramref name="Turned"/> means that its sides are swapped against the catalogue.
/// </summary>
public sealed record PlanThing(string Tile, int X, int Y, int Width, int Depth, bool Turned, string Facing = "s");

/// <summary>A wall on the north ('n') or west ('w') edge of a cell; see <see cref="IHasRoomDesign"/>.</summary>
public sealed record PlanWall(int X, int Y, char Side, string Near, string Far, string Opening, string Material);

/// <summary>
/// The floor materials, indexed [y][x] (null for no floor), and the walls of a room built in the
/// editor. <see cref="Blocked"/> holds the edges that cannot be walked through.
/// </summary>
public sealed record PlanDesign(
    string?[][] Floor, IReadOnlyList<PlanWall> Walls, IReadOnlySet<(int X, int Y, char Side)> Blocked)
{
    /// <summary>Whether a wall stands between two cells that are next to each other.</summary>
    public static bool Between(IReadOnlySet<(int X, int Y, char Side)> walls, (int X, int Y) a, (int X, int Y) b) =>
        walls.Contains(a.X == b.X ? (a.X, Math.Max(a.Y, b.Y), 'n') : (Math.Max(a.X, b.X), a.Y, 'w'));
}

/// <summary>What a room that is built in the editor says about its floor and walls.</summary>
public sealed record DesignSource(
    IReadOnlyDictionary<char, string> Materials,
    IReadOnlyList<string> Paint,
    IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls,
    IReadOnlyList<(int X, int Y, string Side, string Material)>? WallMaterials = null);

/// <summary>A floor plan that has been read and checked.</summary>
public sealed class ReadPlan
{
    public ReadPlan(int width, int height, char[][] cells, IReadOnlyList<PlanDoor> doors,
        IReadOnlyList<PlanSpot> spots, (int X, int Y)? start,
        IReadOnlyList<PlanThing> things, IReadOnlyList<PlanThing> flatThings, bool[][] walkable,
        string?[][] ground, string? defaultFloor, string? defaultWall, PlanDesign? design = null)
    {
        Design = design;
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

    /// <summary>
    /// The walls as a player may see them: a door beside the cell of a hidden exit is a plain wall.
    /// </summary>
    public IEnumerable<PlanWall> ShownWalls(IReadOnlySet<string> hiddenExits)
    {
        var hidden = Doors.Where(d => hiddenExits.Contains(d.Exit)).Select(d => (d.X, d.Y)).ToHashSet();
        return (Design?.Walls ?? []).Select(w =>
            w.Opening == "door" && (hidden.Contains((w.X, w.Y)) || hidden.Contains(w.Side == 'n' ? (w.X, w.Y - 1) : (w.X - 1, w.Y)))
                ? w with { Opening = "" }
                : w);
    }

    /// <summary>Floor materials and walls, for a room built in the editor.</summary>
    public PlanDesign? Design { get; }

    /// <summary>Whether one can step from a cell to the one next to it: walkable, with no wall between.</summary>
    public bool CanStep((int X, int Y) from, (int X, int Y) to) =>
        IsWalkable(to.X, to.Y) && !HasWallBetween(from, to);

    public bool HasWallBetween((int X, int Y) a, (int X, int Y) b) =>
        Design is not null && PlanDesign.Between(Design.Blocked, a, b);

    /// <summary>The floor or wall tile of each cell, indexed [y][x]; null under doors, spots and furniture.</summary>
    public string?[][] Ground { get; }

    /// <summary>The floor to draw where the plan names none, and the wall that stands in for a hidden door.</summary>
    public string? DefaultFloor { get; }
    public string? DefaultWall { get; }

    /// <summary>The characters as written, indexed [y][x].</summary>
    public char[][] Cells { get; }

    public IReadOnlyList<PlanDoor> Doors { get; }

    /// <summary>
    /// The way one faces coming in by a door, with one's back to it. The wall the door stands in says so;
    /// without one, the side of the cell that leads nowhere. By stairs in the middle of the floor one
    /// faces the middle of the room.
    /// </summary>
    public string WayIn(PlanDoor door)
    {
        var at = (door.X, door.Y);
        var side = Facing.All.FirstOrDefault(f => HasDoorOn(at, f))
            ?? Facing.All
                .Where(f => !CanStep(at, Facing.Beside(at, f)) && CanStep(at, Facing.Beside(at, Facing.Opposite(f))))
                .OrderByDescending(f => door.Exit.StartsWith(f, StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
        return side is not null
            ? Facing.Opposite(side)
            : Facing.Toward(Width / 2 - door.X, Height / 2 - door.Y) ?? "s";
    }

    /// <summary>
    /// The way an NPC faces that stands where it was put: to the door, so that it sees who comes in. Where
    /// several doors can be seen, or none, it faces the middle of the room.
    /// </summary>
    public string WayToStand(int x, int y)
    {
        var doors = Doors.Where(d => IsWalkable(d.X, d.Y)).ToList();
        return (doors.Count == 1 ? Facing.Toward(doors[0].X - x, doors[0].Y - y) : null)
            ?? Facing.Toward(Width / 2 - x, Height / 2 - y)
            ?? "s";
    }

    // A wall is kept with the cell south or east of it
    private bool HasDoorOn((int X, int Y) cell, string side)
    {
        var (x, y) = side is "s" or "e" ? Facing.Beside(cell, side) : cell;
        var wall = side is "n" or "s" ? 'n' : 'w';
        return Design?.Walls.Any(w => w.Opening == "door" && w.X == x && w.Y == y && w.Side == wall) == true;
    }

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
            room.FlatThings, room is IHasRoomDesign design
                ? new DesignSource(design.FloorMaterials, design.FloorPaint, design.Walls, design.WallMaterials)
                : null,
            room.Facings);

    public static FloorPlanResult Read(
        IReadOnlyList<string> rows,
        IReadOnlyDictionary<char, string> legend,
        IReadOnlyDictionary<char, string> doors,
        IReadOnlyDictionary<char, string> spots,
        IEnumerable<string> exits,
        IReadOnlySet<string> hiddenExits,
        TileCatalog tiles,
        IReadOnlyList<(string Tile, int X, int Y, bool Turned)>? flat = null,
        DesignSource? source = null,
        IReadOnlyList<(string Tile, int X, int Y, string Facing)>? facings = null)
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
        ReadFacings(things, flatThings, spotList, tiles, facings ?? [], errors);

        var design = source is null ? null : ReadDesign(source, width, height, things, errors);
        var walls = design?.Blocked ?? new HashSet<(int X, int Y, char Side)>();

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
            var reached = Reach(cells, width, height, legend, tiles, walls, start ?? (doorList.Count > 0 ? (doorList[0].X, doorList[0].Y) : null));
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

        var walkable = Walkable(cells, legend, doors, hiddenExits, tiles);
        var from0 = start ?? (doorList.Count > 0 ? (doorList[0].X, doorList[0].Y) : null);
        if (walls.Count > 0 && from0 is not null)
        {
            // Nobody is put in a space that is walled in
            var open = Reach(cells, width, height, legend, tiles, walls, from0);
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    walkable[y][x] &= open.Contains((x, y));
        }

        return new FloorPlanResult(new ReadPlan(width, height, cells, doorList, spotList, start, things, flatThings,
            walkable, ground,
            MostUsed(ground, "floor", tiles), MostUsed(ground, "wall", tiles), design), errors);

        FloorPlanResult Fail(string message) => new(null, [message]);
    }

    /// <summary>The floor materials and the walls, checked against the size of the plan.</summary>
    private static PlanDesign ReadDesign(DesignSource source, int width, int height,
        IReadOnlyList<PlanThing> things, List<string> errors)
    {
        var floor = new string?[height][];
        if (source.Paint.Count != height || source.Paint.Any(row => row.Length != width))
            errors.Add($"FloorPaint must be {width} by {height}, like the plan.");

        for (var y = 0; y < height; y++)
        {
            floor[y] = new string?[width];
            for (var x = 0; x < width && y < source.Paint.Count && x < source.Paint[y].Length; x++)
            {
                var c = source.Paint[y][x];
                if (c == ' ')
                    continue;
                if (source.Materials.TryGetValue(c, out var material))
                    floor[y][x] = material;
                else
                    errors.Add($"FloorPaint row {y + 1}, column {x + 1}: '{c}' is not in FloorMaterials.");
            }
        }

        var built = new Dictionary<(int, int, string), string>();
        foreach (var (x, y, side, material) in source.WallMaterials ?? [])
            built[(x, y, side)] = material;

        var walls = new List<PlanWall>();
        var blocked = new HashSet<(int X, int Y, char Side)>();
        var seen = new HashSet<(int, int, char)>();
        foreach (var (x, y, side, near, far, opening) in source.Walls)
        {
            var at = $"Wall {side} of column {x + 1}, row {y + 1}";
            if (side is not ("n" or "w"))
            {
                errors.Add($"{at}: the side must be \"n\" or \"w\".");
                continue;
            }
            if (x < 0 || y < 0 || x > (side == "w" ? width : width - 1) || y > (side == "n" ? height : height - 1))
            {
                errors.Add($"{at} is outside the plan.");
                continue;
            }
            if (opening is not ("" or "door" or "window"))
                errors.Add($"{at}: the opening must be \"\", \"door\" or \"window\".");
            if (!seen.Add((x, y, side[0])))
            {
                errors.Add($"{at} is listed twice.");
                continue;
            }

            walls.Add(new PlanWall(x, y, side[0], near, far, opening, built.GetValueOrDefault((x, y, side), near)));
            if (opening != "door")
                blocked.Add((x, y, side[0]));
        }

        foreach (var t in things)
        {
            var through =
                Enumerable.Range(t.X + 1, t.Width - 1).Any(x => Enumerable.Range(t.Y, t.Depth).Any(y => blocked.Contains((x, y, 'w')))) ||
                Enumerable.Range(t.Y + 1, t.Depth - 1).Any(y => Enumerable.Range(t.X, t.Width).Any(x => blocked.Contains((x, y, 'n'))));
            if (through)
                errors.Add($"A wall goes through \"{t.Tile}\" at row {t.Y + 1}, column {t.X + 1}.");
        }

        return new PlanDesign(floor, walls, blocked);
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

    /// <summary>
    /// Gives every thing the way it faces: what is listed for its tile and upper left cell, else what
    /// its place on the plan implies. A listed way must agree with the cells the thing takes up.
    /// A spot is listed by its blueprint; one that is not keeps null.
    /// </summary>
    private static void ReadFacings(List<PlanThing> things, List<PlanThing> flatThings, List<PlanSpot> spots, TileCatalog tiles,
        IReadOnlyList<(string Tile, int X, int Y, string Facing)> facings, List<string> errors)
    {
        var listed = new Dictionary<(string, int, int), string>();
        foreach (var (name, x, y, facing) in facings)
        {
            var at = $"\"{name}\" at row {y + 1}, column {x + 1}";
            if (!Facing.IsValid(facing))
                errors.Add($"{at} must face \"n\", \"e\", \"s\" or \"w\".");
            else if (spots.FindIndex(s => (s.Blueprint, s.X, s.Y) == (name, x, y)) is >= 0 and var spot)
                spots[spot] = spots[spot] with { Facing = facing };
            else if (!things.Concat(flatThings).Any(t => (t.Tile, t.X, t.Y) == (name, x, y)))
                errors.Add($"Facings lists {at}, but no such thing stands there.");
            else
                listed[(name, x, y)] = facing;
        }

        foreach (var list in new[] { things, flatThings })
            for (var i = 0; i < list.Count; i++)
            {
                var thing = list[i];
                var tile = tiles.Find(thing.Tile)!;
                if (!listed.TryGetValue((thing.Tile, thing.X, thing.Y), out var facing))
                    facing = Facing.Default(tile, thing.Turned);
                else if (tile.Width != tile.Depth && Facing.Turned(tile, facing) != thing.Turned)
                    errors.Add($"\"{thing.Tile}\" at row {thing.Y + 1}, column {thing.X + 1} cannot face \"{facing}\": the cells it takes up run the other way.");
                list[i] = thing with { Facing = facing };
            }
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
        IReadOnlyDictionary<char, string> legend, TileCatalog tiles,
        IReadOnlySet<(int X, int Y, char Side)> walls, (int X, int Y)? from)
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
                if (nx < 0 || ny < 0 || nx >= width || ny >= height || !Walkable(nx, ny) ||
                    PlanDesign.Between(walls, (x, y), (nx, ny)) || !seen.Add((nx, ny)))
                    continue;
                queue.Enqueue((nx, ny));
            }
        }

        return seen;
    }
}
