namespace JitRealm.Mud.Spatial;

/// <summary>
/// Walks livings across the floor, one step every <see cref="StepTime"/>. A new goal replaces the old
/// one. Walking is only what the scene shows: nothing in the game waits for someone to arrive.
/// Game loop thread only.
/// </summary>
public sealed class WalkService
{
    public static readonly TimeSpan StepTime = TimeSpan.FromMilliseconds(250);

    private sealed class Walk(string roomId, (int X, int Y) goal, DateTimeOffset next)
    {
        public string RoomId { get; } = roomId;
        public (int X, int Y) Goal { get; } = goal;
        public DateTimeOffset Next { get; set; } = next;
    }

    private readonly WorldState _state;
    private readonly IClock _clock;
    private readonly Dictionary<string, Walk> _walks = new(StringComparer.OrdinalIgnoreCase);

    public WalkService(WorldState state, IClock clock)
    {
        _state = state;
        _clock = clock;
        state.Containers.Left += (objectId, _) => _walks.Remove(objectId);
    }

    public bool IsWalking(string objectId) => _walks.ContainsKey(objectId);

    /// <summary>
    /// Start walking to a cell; to the nearest free one if somebody stands on it. False when the room
    /// has no plan or there is no way there.
    /// </summary>
    public bool Start(string objectId, int x, int y)
    {
        if (_state.Positions.Get(objectId) is not { } at || _state.Positions.PlanOf(at.RoomId) is not { } plan ||
            !plan.IsWalkable(x, y))
            return false;

        var goal = _state.Positions.NearestFree(objectId, at.RoomId, plan, (x, y));
        if (PathFinder.Find(plan, (at.X, at.Y), goal) is not { } path)
            return false;

        if (path.Count == 0)
            _walks.Remove(objectId);
        else
            _walks[objectId] = new Walk(at.RoomId, goal, _clock.Now + StepTime);
        return true;
    }

    /// <summary>Walk up to another in the same room: to a free cell beside it. Standing beside it already, stay.</summary>
    public bool Approach(string objectId, string targetId)
    {
        if (string.Equals(objectId, targetId, StringComparison.OrdinalIgnoreCase) ||
            _state.Positions.Get(objectId) is not { } at || _state.Positions.Get(targetId) is not { } target ||
            !string.Equals(at.RoomId, target.RoomId, StringComparison.OrdinalIgnoreCase) ||
            _state.Positions.PlanOf(at.RoomId) is not { } plan)
            return false;

        if (Beside((at.X, at.Y), target))
        {
            _walks.Remove(objectId);
            return true;
        }

        // The free cell beside the target that is the shortest walk away
        (int X, int Y)? best = null;
        var length = int.MaxValue;
        foreach (var cell in new[] { (target.X + 1, target.Y), (target.X - 1, target.Y), (target.X, target.Y + 1), (target.X, target.Y - 1) })
        {
            if (_state.Positions.IsTaken(at.RoomId, cell, objectId))
                continue;
            if (PathFinder.Find(plan, (at.X, at.Y), cell) is { } path && path.Count < length)
                (best, length) = (cell, path.Count);
        }

        // Crowded round: get as near as there is room
        return best is { } goal ? Start(objectId, goal.X, goal.Y) : Start(objectId, target.X, target.Y);
    }

    private static bool Beside((int X, int Y) cell, Position other) =>
        Math.Abs(cell.X - other.X) + Math.Abs(cell.Y - other.Y) == 1;

    /// <summary>Take the steps that are due. Call once every tick of the game loop.</summary>
    public void Tick()
    {
        if (_walks.Count == 0)
            return;

        var now = _clock.Now;
        foreach (var (objectId, walk) in _walks.ToList())
        {
            if (now < walk.Next)
                continue;

            if (_state.Positions.Get(objectId) is not { } at ||
                !string.Equals(at.RoomId, walk.RoomId, StringComparison.OrdinalIgnoreCase) ||
                _state.Positions.PlanOf(at.RoomId) is not { } plan ||
                PathFinder.Find(plan, (at.X, at.Y), walk.Goal) is not { Count: > 0 } path)
            {
                _walks.Remove(objectId);
                continue;
            }

            var next = path[0];
            if (path.Count == 1)
            {
                // Somebody may have taken the goal on the way
                _walks.Remove(objectId);
                next = _state.Positions.NearestFree(objectId, at.RoomId, plan, next);
            }

            walk.Next = now + StepTime;
            _state.Positions.Set(objectId, new Position(at.RoomId, next.X, next.Y));
        }
    }
}
