namespace JitRealm.Mud.Spatial;

/// <summary>A cell of a chair or a bench that one can sit on, and the way the furniture faces.</summary>
public sealed record Seat(string Name, int X, int Y, string Facing, bool Backrest = false);

/// <summary>
/// Who sits where. Whoever takes a seat has it from that moment, and is shown walking there. One sits facing
/// the side one came from, and gets up to that side. A seat is let go when its owner gets up or leaves the room. Kept in memory only. Game loop thread only.
/// </summary>
public sealed class SeatService
{
    private readonly WorldState _state;
    private sealed record Held(string RoomId, int X, int Y, string Facing);

    private readonly Dictionary<string, Held> _taken = new(StringComparer.OrdinalIgnoreCase);

    public SeatService(WorldState state)
    {
        _state = state;
        state.Containers.Left += (objectId, _) =>
        {
            _taken.Remove(objectId);
            // Otherwise one who comes back to the room would still count as sitting in it, on a seat or on the ground
            if (_state.Objects?.GetStateStore(objectId) is { } store && store.Get<string>(Social.Posture.StateKey) is not null)
                Social.Posture.Clear(store);
        };
    }

    /// <summary>The seats of a room, one for each cell; none for a room without a floor plan.</summary>
    public IReadOnlyList<Seat> In(string roomId)
    {
        if (_state.Positions.PlanOf(roomId) is not { } plan)
            return [];
        return plan.Things
            .Where(t => _state.FloorPlans.Tiles.Find(t.Tile) is { Seat: true })
            .SelectMany(SeatsOf)
            .ToList();
    }

    public IEnumerable<Seat> FreeIn(string roomId) => In(roomId).Where(s => !IsTaken(roomId, s));

    public bool IsTaken(string roomId, Seat seat, string? except = null) =>
        _taken.Any(t => (t.Value.RoomId, t.Value.X, t.Value.Y) == (roomId, seat.X, seat.Y) && !string.Equals(t.Key, except, StringComparison.OrdinalIgnoreCase));

    /// <summary>The seat someone has, or null. One that is no longer in the plan of the room is let go.</summary>
    public Seat? Of(string objectId)
    {
        if (!_taken.TryGetValue(objectId, out var at))
            return null;
        if (In(at.RoomId).FirstOrDefault(s => (s.X, s.Y) == (at.X, at.Y)) is { } seat)
            return seat;
        _taken.Remove(objectId);
        return null;
    }

    /// <summary>The way someone faces on the seat they have ("s", "w", "n" or "e"), or null.</summary>
    public string? FacingOf(string objectId) => Of(objectId) is null ? null : _taken[objectId].Facing;

    /// <summary>Turns someone on their seat. False for a way one cannot sit: against the back of a chair, or along a bench.</summary>
    internal bool Turn(string objectId, string facing)
    {
        if (Of(objectId) is not { } seat)
            return false;
        var held = _taken[objectId];
        var beside = Facing.Beside((seat.X, seat.Y), facing);
        if (seat.Backrest && facing == Facing.Opposite(seat.Facing) || At(held.RoomId, beside) is { } next && ReferenceEquals(next, At(held.RoomId, (seat.X, seat.Y))))
            return false;
        _taken[objectId] = held with { Facing = facing };
        return true;
    }

    /// <summary>The free seat that is the shortest way off, of a kind ("chair") or of any.</summary>
    public Seat? Nearest(string objectId, string roomId, string? name = null) =>
        FreeIn(roomId)
            .Where(s => name is null || string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
            .MinBy(s => WayTo(objectId, s)?.Length ?? int.MaxValue);

    /// <summary>
    /// The free seat of the furniture on a cell: that very cell, or else another cell of the same bench.
    /// <paramref name="found"/> says whether there is anything to sit on there.
    /// </summary>
    public Seat? At(string roomId, int x, int y, out bool found)
    {
        found = false;
        var thing = At(roomId, (x, y));
        if (thing is null)
            return null;
        found = true;
        return SeatsOf(thing)
            .Where(s => !IsTaken(roomId, s))
            .MinBy(s => Math.Abs(s.X - x) + Math.Abs(s.Y - y));
    }

    /// <summary>Gives someone a free seat in the room they are in, and has them walk to it.</summary>
    internal void Take(string objectId, string roomId, Seat seat)
    {
        Leave(objectId);
        var way = WayTo(objectId, seat);
        _taken[objectId] = new Held(roomId, seat.X, seat.Y, way?.Facing ?? seat.Facing);
        // Where one stands decides nothing: with no way there, one is simply on it
        if (way is null)
            _state.Positions.Set(objectId, new Position(roomId, seat.X, seat.Y));
        else
            _state.Walks.StartToSeat(objectId, way.Value.From, (seat.X, seat.Y));
    }

    /// <summary>Lets go of the seat and steps down to the side one faced, or beside it when that is taken.</summary>
    internal void Leave(string objectId)
    {
        if (!_taken.TryGetValue(objectId, out var held))
            return;
        var at = _state.Positions.Get(objectId);
        var backrest = Of(objectId) is { Backrest: true } seat ? Facing.Opposite(seat.Facing) : null;
        _taken.Remove(objectId);
        _state.Walks.Stop(objectId);

        // One who is still on the way there stays where they are
        if (at is not null && (at.X, at.Y) == (held.X, held.Y) && _state.Positions.PlanOf(at.RoomId) is { } plan)
        {
            foreach (var side in Facing.All.OrderByDescending(f => f == held.Facing).ThenBy(f => f == backrest))
            {
                var cell = Facing.Beside((held.X, held.Y), side);
                if (!plan.IsWalkable(cell.X, cell.Y) || plan.HasWallBetween((held.X, held.Y), cell) || _state.Positions.IsTaken(at.RoomId, cell, objectId))
                    continue;
                _state.Positions.Set(objectId, new Position(at.RoomId, cell.X, cell.Y));
                return;
            }
        }

        // Asking puts whoever is on furniture on the nearest free floor
        _state.Positions.Get(objectId);
    }

    // The cell beside a seat to climb it from, on which side of the seat that is, and how far away
    private (int Length, (int X, int Y) From, string Facing)? WayTo(string objectId, Seat seat)
    {
        if (_state.Positions.Get(objectId) is not { } at || _state.Positions.PlanOf(at.RoomId) is not { } plan)
            return null;

        (int, (int, int), string)? best = null;
        var length = int.MaxValue;
        // The front comes first, for one who has as far to every side
        foreach (var side in Facing.All.OrderByDescending(f => f == seat.Facing))
        {
            if (seat.Backrest && side == Facing.Opposite(seat.Facing))
                continue;
            var cell = Facing.Beside((seat.X, seat.Y), side);
            if (plan.IsWalkable(cell.X, cell.Y) && !plan.HasWallBetween(cell, (seat.X, seat.Y))
                && PathFinder.Find(plan, (at.X, at.Y), cell) is { } path && path.Count < length)
                (best, length) = ((path.Count, cell, side), path.Count);
        }
        return best;
    }

    // The chair or bench on a cell
    private PlanThing? At(string roomId, (int X, int Y) cell) =>
        _state.Positions.PlanOf(roomId)?.Things.FirstOrDefault(t =>
            cell.X >= t.X && cell.X < t.X + t.Width && cell.Y >= t.Y && cell.Y < t.Y + t.Depth && _state.FloorPlans.Tiles.Find(t.Tile) is { Seat: true });

    private IEnumerable<Seat> SeatsOf(PlanThing thing)
    {
        var backrest = _state.FloorPlans.Tiles.Find(thing.Tile)?.Backrest ?? false;
        for (var y = thing.Y; y < thing.Y + thing.Depth; y++)
            for (var x = thing.X; x < thing.X + thing.Width; x++)
                yield return new Seat(thing.Tile.Replace('_', ' '), x, y, thing.Facing, backrest);
    }
}
