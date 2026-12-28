using System.Text.RegularExpressions;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>
/// Keeps the doors of a floor plan in step with the exits, as text in the room's source file.
/// A door in the outer row or column also opens the wall of the design that stands outside it.
/// A file without a floor plan in the standard form is returned as it is; a plan that ends up
/// faulty is reported to wizards when the room is loaded, like any other.
/// </summary>
public static class FloorPlanEditor
{
    private static readonly Regex PlanPattern = new(
        @"\bFloorPlan\s*=>\s*new\s*(?:string)?\s*\[\]\s*\{(?:\s*""(?<row>[^""\\\r\n]*)""(?:\s*,)?)+\s*\}");

    private static readonly Regex DoorsPattern = new(
        @"(?<head>\bDoors\s*=>\s*new\s*(?:Dictionary<char,\s*string>)?)\s*(?:\(\s*\))?\s*(?:\{(?<entries>[^}]*)\})?\s*;");

    private static readonly Regex EntryPattern = new(@"\[\s*'(?<key>.)'\s*\]\s*=\s*""(?<value>[^""]*)""");

    /// <summary>Gives an exit a door on the side of the plan that its direction names.</summary>
    public static string AddDoor(string content, string direction)
    {
        var plan = Plan.Read(content);
        if (plan is null || plan.Doors.Any(d => d.Value.Equals(direction, StringComparison.OrdinalIgnoreCase)))
            return content;

        var cell = Places(direction, plan.Width, plan.Height).FirstOrDefault(plan.CanHoldADoor, (-1, -1));
        var key = plan.FreeCharacter(direction);
        if (cell.Item1 < 0 || key is null)
            return content;

        var changed = content.ToCharArray();
        changed[plan.Offset(cell.Item1, cell.Item2)] = key.Value;
        var doors = plan.Doors.Append(new KeyValuePair<char, string>(key.Value, direction));
        return WithOpenings(WithDoors(new string(changed), doors), plan, [cell], "door");
    }

    /// <summary>Takes away the door of an exit and closes the gap with what surrounds it.</summary>
    public static string RemoveDoor(string content, string direction)
    {
        var plan = Plan.Read(content);
        if (plan is null)
            return content;

        var gone = plan.Doors.Where(d => d.Value.Equals(direction, StringComparison.OrdinalIgnoreCase))
            .Select(d => d.Key).ToHashSet();
        if (gone.Count == 0)
            return content;

        var changed = content.ToCharArray();
        var closed = new List<(int X, int Y)>();
        for (var y = 0; y < plan.Height; y++)
            for (var x = 0; x < plan.Rows[y].Value.Length; x++)
                if (gone.Contains(plan.Rows[y].Value[x]) && plan.Filling(x, y) is { } filling)
                {
                    changed[plan.Offset(x, y)] = filling;
                    closed.Add((x, y));
                }

        return WithOpenings(WithDoors(new string(changed), plan.Doors.Where(d => !gone.Contains(d.Key))), plan, closed, "");
    }

    // The walls of a design stand on the north or west edge of a cell, so the far side of the last
    // row and column is the edge of the cell beyond it
    private static string WithOpenings(string content, Plan plan, IEnumerable<(int X, int Y)> cells, string opening)
    {
        foreach (var (x, y) in cells)
        {
            var edges = new List<(int X, int Y, string Side)>();
            if (y == 0) edges.Add((x, 0, "n"));
            if (y == plan.Height - 1) edges.Add((x, plan.Height, "n"));
            if (x == 0) edges.Add((0, y, "w"));
            if (x == plan.Width - 1) edges.Add((plan.Width, y, "w"));
            foreach (var (wx, wy, side) in edges)
                content = Regex.Replace(content,
                    $@"(\(\s*{wx}\s*,\s*{wy}\s*,\s*""{side}""\s*,\s*""[^""]*""\s*,\s*""[^""]*""\s*,\s*"")[^""]*(""\s*\))",
                    m => m.Groups[1].Value + opening + m.Groups[2].Value);
        }
        return content;
    }

    private static string WithDoors(string content, IEnumerable<KeyValuePair<char, string>> doors)
    {
        var entries = string.Join(", ", doors.Select(d => $"['{d.Key}'] = \"{d.Value}\""));
        return DoorsPattern.Replace(content,
            m => m.Groups["head"].Value + (entries.Length == 0 ? "();" : $" {{ {entries} }};"), 1);
    }

    // Where a door for a direction is best put: the middle of its side first, then outwards from
    // there, and at last any cell along the edge
    private static IEnumerable<(int X, int Y)> Places(string direction, int width, int height)
    {
        var (side, at) = direction.ToLowerInvariant() switch
        {
            "north" => ('n', 0.5),
            "south" => ('s', 0.5),
            "east" => ('e', 0.5),
            "west" => ('w', 0.5),
            "northeast" => ('n', 0.8),
            "northwest" => ('n', 0.2),
            "southeast" => ('s', 0.8),
            "southwest" => ('s', 0.2),
            "up" => ('n', 0.25),
            "down" => ('s', 0.25),
            "out" or "exit" => ('s', 0.75),
            _ => ('n', 0.75),
        };

        IEnumerable<(int, int)> Along(char which, double share)
        {
            var length = which is 'n' or 's' ? width : height;
            var from = (int)(share * (length - 1));
            return Enumerable.Range(0, length)
                .OrderBy(i => Math.Abs(i - from))
                // Not in a corner, where a door leads nowhere
                .Where(i => i > 0 && i < length - 1)
                .Select(i => which switch
                {
                    'n' => (i, 0),
                    's' => (i, height - 1),
                    'e' => (width - 1, i),
                    _ => (0, i),
                });
        }

        return Along(side, at).Concat("nesw".Where(c => c != side).SelectMany(c => Along(c, 0.5)));
    }

    private sealed class Plan
    {
        public required IReadOnlyList<Capture> Rows { get; init; }
        public required Dictionary<char, string> Legend { get; init; }
        public required Dictionary<char, string> Spots { get; init; }
        public required List<KeyValuePair<char, string>> Doors { get; init; }

        public int Width => Rows[0].Value.Length;
        public int Height => Rows.Count;

        public static Plan? Read(string content)
        {
            var rows = PlanPattern.Match(content);
            var doors = DoorsPattern.Match(content);
            if (!rows.Success || !doors.Success)
                return null;

            var plan = new Plan
            {
                Rows = rows.Groups["row"].Captures.ToList(),
                Legend = Entries(content, "Legend"),
                Spots = Entries(content, "Spots"),
                Doors = EntryPattern.Matches(doors.Groups["entries"].Value)
                    .Select(m => new KeyValuePair<char, string>(m.Groups["key"].Value[0], m.Groups["value"].Value))
                    .ToList(),
            };
            return plan.Rows.All(r => r.Value.Length == plan.Width) && plan.Width > 2 && plan.Height > 2 ? plan : null;
        }

        private static Dictionary<char, string> Entries(string content, string property)
        {
            var block = Regex.Match(content, $@"\b{property}\s*=>\s*new[^{{;]*\{{(?<entries>[^}}]*)\}}");
            return EntryPattern.Matches(block.Groups["entries"].Value)
                .GroupBy(m => m.Groups["key"].Value[0])
                .ToDictionary(g => g.Key, g => g.Last().Groups["value"].Value);
        }

        public int Offset(int x, int y) => Rows[y].Index + x;

        private char At(int x, int y) => Rows[y].Value[x];

        private bool Is(char c, string kind) => Legend.TryGetValue(c, out var tile) && tile.StartsWith(kind, StringComparison.Ordinal);

        /// <summary>A wall or a floor at the edge, with room to stand inside it.</summary>
        public bool CanHoldADoor((int X, int Y) cell)
        {
            var c = At(cell.X, cell.Y);
            if (!Is(c, "floor_") && !Is(c, "wall_"))
                return false;

            var inside = At(Math.Clamp(cell.X, 1, Width - 2), Math.Clamp(cell.Y, 1, Height - 2));
            return Is(inside, "floor_") || Spots.ContainsKey(inside);
        }

        public char? FreeCharacter(string direction)
        {
            var used = Legend.Keys.Concat(Spots.Keys).Concat(Doors.Select(d => d.Key))
                .Concat(Rows.SelectMany(r => r.Value)).ToHashSet();
            var candidates = char.ToUpperInvariant(direction[0]) + "NSEWUDQRJKMVXZ123456789";
            return candidates.Where(c => !used.Contains(c)).Select(c => (char?)c).FirstOrDefault();
        }

        /// <summary>The wall or floor most common along the edge the cell is on, or else beside it.</summary>
        public char? Filling(int x, int y)
        {
            IEnumerable<char> around =
                y == 0 || y == Height - 1 ? Rows[y].Value
                : x == 0 || x == Width - 1 ? Rows.Select(r => r.Value[x])
                : [At(x - 1, y), At(x + 1, y), At(x, y - 1), At(x, y + 1)];

            return around.Where(c => Is(c, "floor_") || Is(c, "wall_"))
                .GroupBy(c => c)
                .OrderByDescending(g => g.Count())
                .Select(g => (char?)g.Key)
                .FirstOrDefault() ?? Legend.Keys.Where(c => Is(c, "floor_")).Select(c => (char?)c).FirstOrDefault();
        }
    }
}
