namespace JitRealm.Mud.Spatial;

/// <summary>Paths over the walkable cells of a floor plan, in four directions.</summary>
public static class PathFinder
{
    private static readonly (int X, int Y)[] Steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>
    /// The shortest path between two cells, without the first one. Empty when they are the same, null
    /// when there is no way. Others standing on a cell do not stop anyone from passing.
    /// </summary>
    public static IReadOnlyList<(int X, int Y)>? Find(ReadPlan plan, (int X, int Y) from, (int X, int Y) to)
    {
        if (!plan.IsWalkable(from.X, from.Y) || !plan.IsWalkable(to.X, to.Y))
            return null;

        var cameFrom = new Dictionary<(int X, int Y), (int X, int Y)> { [from] = from };
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue(from);
        while (queue.Count > 0 && !cameFrom.ContainsKey(to))
        {
            var cell = queue.Dequeue();
            foreach (var next in Neighbours(plan, cell))
            {
                if (cameFrom.TryAdd(next, cell))
                    queue.Enqueue(next);
            }
        }

        if (!cameFrom.ContainsKey(to))
            return null;

        var path = new List<(int X, int Y)>();
        for (var cell = to; cell != from; cell = cameFrom[cell])
            path.Add(cell);
        path.Reverse();
        return path;
    }

    /// <summary>
    /// The first cell that will do, going outwards from a cell over walkable ground. The cell itself
    /// counts. Null when none will.
    /// </summary>
    public static (int X, int Y)? Nearest(ReadPlan plan, (int X, int Y) from, Func<(int X, int Y), bool> accept)
    {
        var seen = new HashSet<(int X, int Y)> { from };
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            if (plan.IsWalkable(cell.X, cell.Y) && accept(cell))
                return cell;

            // The first cell may have become a wall, so it is left in any direction
            foreach (var (dx, dy) in Steps)
            {
                var next = (X: cell.X + dx, Y: cell.Y + dy);
                if (next.X >= 0 && next.Y >= 0 && next.X < plan.Width && next.Y < plan.Height &&
                    !plan.HasWallBetween(cell, next) &&
                    (plan.IsWalkable(next.X, next.Y) || !plan.IsWalkable(from.X, from.Y)) && seen.Add(next))
                    queue.Enqueue(next);
            }
        }

        return null;
    }

    private static IEnumerable<(int X, int Y)> Neighbours(ReadPlan plan, (int X, int Y) cell)
    {
        foreach (var (dx, dy) in Steps)
        {
            if (plan.CanStep(cell, (cell.X + dx, cell.Y + dy)))
                yield return (cell.X + dx, cell.Y + dy);
        }
    }
}
