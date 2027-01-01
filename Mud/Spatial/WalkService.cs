namespace JitRealm.Mud.Spatial;

/// <summary>
/// Walks livings across the floor, one step every <see cref="StepTime"/>. A new goal replaces the old
/// one. Walking is only what the scene shows: nothing in the game waits for someone to arrive.
/// Game loop thread only.
/// </summary>
public sealed class WalkService
{
    public static readonly TimeSpan StepTime = TimeSpan.FromMilliseconds(250);

    private sealed class Walk(string roomId, (int X, int Y) goal, DateTimeOffset next, Action? arrived, bool exact, (int X, int Y)? seat = null)
    {
        public string RoomId { get; } = roomId;
        public (int X, int Y) Goal { get; } = goal;
        public DateTimeOffset Next { get; set; } = next;
        public Action? Arrived { get; } = arrived;
        public bool Exact { get; } = exact;

        /// <summary>The seat to climb from the goal, which is a cell beside it.</summary>
        public (int X, int Y)? Seat { get; } = seat;
    }

    private readonly WorldState _state;
    private readonly IClock _clock;
    private readonly Dictionary<string, Walk> _walks = new(StringComparer.OrdinalIgnoreCase);

    // When those who have just arrived may take a step again
    private readonly Dictionary<string, DateTimeOffset> _rested = new(StringComparer.OrdinalIgnoreCase);

    public WalkService(WorldState state, IClock clock)
    {
        _state = state;
        _clock = clock;
        state.Containers.Left += (objectId, _) =>
        {
            _walks.Remove(objectId);
            _rested.Remove(objectId);
        };
    }

    public bool IsWalking(string objectId) => _walks.ContainsKey(objectId);

    /// <summary>
    /// Start walking to a cell; to the nearest free one if somebody stands on it. False when the room
    /// has no plan or there is no way there. <paramref name="arrived"/> is called on the game loop when
    /// the goal is reached, unless another goal or a change of room comes first. An
    /// <paramref name="exact"/> goal is the cell itself, whoever stands there (a door). Whoever sits stays there.
    /// </summary>
    public bool Start(string objectId, int x, int y, Action? arrived = null, bool exact = false)
    {
        if (Sits(objectId) ||
            _state.Positions.Get(objectId) is not { } at || _state.Positions.PlanOf(at.RoomId) is not { } plan ||
            !plan.IsWalkable(x, y))
            return false;

        var goal = exact ? (x, y) : _state.Positions.NearestFree(objectId, at.RoomId, plan, (x, y));
        if (PathFinder.Find(plan, (at.X, at.Y), goal) is not { } path)
            return false;

        if (path.Count == 0)
        {
            _walks.Remove(objectId);
            arrived?.Invoke();
        }
        else
        {
            _walks[objectId] = new Walk(at.RoomId, goal, NextStep(objectId), arrived, exact);
        }
        return true;
    }

    /// <summary>Walk to a cell beside a seat, and from there onto it.</summary>
    internal void StartToSeat(string objectId, (int X, int Y) beside, (int X, int Y) seat)
    {
        if (_state.Positions.Get(objectId) is not { } at)
            return;
        _walks[objectId] = new Walk(at.RoomId, beside, NextStep(objectId), null, exact: true, seat);
    }

    // A new goal does not put off the next step, or a held key would keep one standing still. Nor does one that
    // comes just after the last was reached: the steps of a held key are as even as those of a long walk
    private DateTimeOffset NextStep(string objectId)
    {
        if (_walks.TryGetValue(objectId, out var old))
            return old.Next;
        var now = _clock.Now;
        return _rested.TryGetValue(objectId, out var rested) && rested > now ? rested : now + StepTime;
    }

    // On a seat, or on the way to it, or on the ground
    private bool Sits(string objectId) =>
        _state.Seats.Of(objectId) is not null || Social.Posture.PostureOf(_state, objectId) == Social.BodyPosture.Sitting;

    internal void Stop(string objectId) => _walks.Remove(objectId);

    /// <summary>Walk up to another in the same room, to a free cell beside it, and turn to it. Standing beside it already, or sitting, only turn.</summary>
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
            Turn();
            return true;
        }
        if (Sits(objectId))
        {
            Turn();
            return false;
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
        return best is { } goal ? Start(objectId, goal.X, goal.Y, Turn) : Start(objectId, target.X, target.Y, Turn);

        void Turn() => Social.Turning.Toward(_state, objectId, targetId);
    }

    /// <summary>Walk up to something in the room, to the free cell beside it that is the shortest walk away, and turn to it.</summary>
    public bool ApproachThing(string objectId, IReadOnlyList<(int X, int Y)> cells)
    {
        if (cells.Count == 0 || _state.Positions.Get(objectId) is not { } at || _state.Positions.PlanOf(at.RoomId) is not { } plan)
            return false;

        (int X, int Y)? best = null;
        var length = int.MaxValue;
        foreach (var cell in cells.SelectMany(c => Facing.All.Select(f => (Of: c, At: Facing.Beside(c, f))))
                     .Where(c => !cells.Contains(c.At) && !plan.HasWallBetween(c.Of, c.At)).Select(c => c.At).Distinct())
        {
            if (cell != (at.X, at.Y) && _state.Positions.IsTaken(at.RoomId, cell, objectId))
                continue;
            if (PathFinder.Find(plan, (at.X, at.Y), cell) is { } path && path.Count < length)
                (best, length) = (cell, path.Count);
        }
        return best is { } goal && Start(objectId, goal.X, goal.Y, () => Social.Turning.Toward(_state, objectId, cells));
    }

    private static bool Beside((int X, int Y) cell, Position other) =>
        Math.Abs(cell.X - other.X) + Math.Abs(cell.Y - other.Y) == 1;

    private static IReadOnlyList<(int X, int Y)>? Ahead(ReadPlan plan, (int X, int Y) at, Walk walk)
    {
        var path = PathFinder.Find(plan, at, walk.Goal);
        return walk.Seat is { } seat && path is not null ? [.. path, seat] : path;
    }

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
                Ahead(plan, (at.X, at.Y), walk) is not { Count: > 0 } path)
            {
                _walks.Remove(objectId);
                continue;
            }

            var next = path[0];
            if (path.Count == 1)
            {
                // Somebody may have taken the goal on the way
                _walks.Remove(objectId);
                if (!walk.Exact)
                    next = _state.Positions.NearestFree(objectId, at.RoomId, plan, next);
            }

            // From when the step was due, not from when the loop came round to it, or every step would be a little late
            var following = walk.Next + StepTime;
            walk.Next = _rested[objectId] = following > now ? following : now + StepTime;
            _state.Positions.Set(objectId, new Position(at.RoomId, next.X, next.Y));
            if (path.Count == 1)
                walk.Arrived?.Invoke();
        }
    }
}
