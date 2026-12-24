namespace JitRealm.Mud.Spatial;

/// <summary>A door of a floor plan: where it is and which exit it leads to.</summary>
public sealed record PlanDoor(int X, int Y, string Exit);

/// <summary>A place where a blueprint stands, or where an arrival without a door is put.</summary>
public sealed record PlanSpot(int X, int Y, string Blueprint);

/// <summary>A floor plan that has been read and checked.</summary>
public sealed class ReadPlan
{
    public ReadPlan(int width, int height, char[][] cells, IReadOnlyList<PlanDoor> doors,
        IReadOnlyList<PlanSpot> spots, (int X, int Y)? start)
    {
        Width = width;
        Height = height;
        Cells = cells;
        Doors = doors;
        Spots = spots;
        Start = start;
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>The characters as written, indexed [y][x].</summary>
    public char[][] Cells { get; }

    public IReadOnlyList<PlanDoor> Doors { get; }

    /// <summary>The spots that hold a blueprint (not <c>start</c>).</summary>
    public IReadOnlyList<PlanSpot> Spots { get; }

    public (int X, int Y)? Start { get; }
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
        Read(room.FloorPlan, room.Legend, room.Doors, room.Spots, room.Exits.Keys, room.HiddenExits, tiles);

    public static FloorPlanResult Read(
        IReadOnlyList<string> rows,
        IReadOnlyDictionary<char, string> legend,
        IReadOnlyDictionary<char, string> doors,
        IReadOnlyDictionary<char, string> spots,
        IEnumerable<string> exits,
        IReadOnlySet<string> hiddenExits,
        TileCatalog tiles)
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

        return errors.Count > 0
            ? new FloorPlanResult(null, errors)
            : new FloorPlanResult(new ReadPlan(width, height, cells, doorList, spotList, start), errors);

        FloorPlanResult Fail(string message) => new(null, [message]);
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
