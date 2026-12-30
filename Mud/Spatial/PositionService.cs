using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Spatial;

/// <summary>Where on the floor plan of its room something is.</summary>
public sealed record Position(string RoomId, int X, int Y);

/// <summary>
/// Where the things in a room with a floor plan are. It follows the containers: whoever arrives is put
/// at the door they came through with their back to it, or at their spot, or at the start. An NPC that comes through a door
/// then walks in to its spot, or to a place a few steps in. Kept in memory only; after a restart or a
/// reload a position is worked out when it is first asked for. Game loop thread only.
/// Livings do not share a cell; items block nobody.
/// </summary>
public sealed class PositionService
{
    private readonly WorldState _state;
    private readonly Dictionary<string, Position> _positions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _facings = new(StringComparer.OrdinalIgnoreCase);

    public PositionService(WorldState state)
    {
        _state = state;
        state.Containers.Left += (objectId, _) =>
        {
            _positions.Remove(objectId);
            _facings.Remove(objectId);
        };
        state.Containers.Moved += OnMoved;
    }

    /// <summary>Where an object is, or null when it is not in a room that has a floor plan.</summary>
    public Position? Get(string objectId)
    {
        if (_state.Containers.GetContainer(objectId) is not { } roomId || PlanOf(roomId) is not { } plan)
            return null;

        if (_positions.TryGetValue(objectId, out var known) && Same(known.RoomId, roomId))
        {
            if (plan.IsWalkable(known.X, known.Y) || _state.Seats.Of(objectId) is { } seat && (seat.X, seat.Y) == (known.X, known.Y))
                return known;

            // A changed plan has put a wall or a table where this one stood, or it has got up from a chair
            return Put(objectId, roomId, plan, (Math.Min(known.X, plan.Width - 1), Math.Min(known.Y, plan.Height - 1)));
        }

        return Place(objectId, null, roomId, plan);
    }

    /// <summary>Move something within its room. The cell must be walkable, or the seat it has.</summary>
    internal void Set(string objectId, Position position)
    {
        // One faces the way one goes
        if (_positions.TryGetValue(objectId, out var from) && Same(from.RoomId, position.RoomId) &&
            Facing.Toward(position.X - from.X, position.Y - from.Y) is { } way)
            _facings[objectId] = way;
        _positions[objectId] = position;
    }

    /// <summary>
    /// The way someone faces, "s", "w", "n" or "e": as they sit, or the way they last came in, went or turned.
    /// An NPC that has done none of that faces as its spot says, else <see cref="ReadPlan.WayToStand"/>. Null
    /// where there is no floor plan.
    /// </summary>
    public string? FacingOf(string objectId)
    {
        if (Get(objectId) is not { } at)
            return null;
        if (_state.Seats.Of(objectId) is { } seat && (seat.X, seat.Y) == (at.X, at.Y))
            return _state.Seats.FacingOf(objectId);
        if (_facings.TryGetValue(objectId, out var way))
            return way;
        if (_state.Objects?.Get<IMudObject>(objectId) is IPlayer || PlanOf(at.RoomId) is not { } plan)
            return "e";
        return SpotsFor(objectId, plan).FirstOrDefault(s => (s.X, s.Y) == (at.X, at.Y))?.Facing ?? plan.WayToStand(at.X, at.Y);
    }

    // Back on its spot an NPC stands as it did when it was put there
    private void Settle(string objectId)
    {
        if (Get(objectId) is { } at && PlanOf(at.RoomId) is { } plan && SpotsFor(objectId, plan).Any(s => (s.X, s.Y) == (at.X, at.Y)))
            _facings.Remove(objectId);
    }

    /// <summary>Turns someone who stands. The next step turns them again.</summary>
    internal void Turn(string objectId, string facing) => _facings[objectId] = facing;

    /// <summary>The walkable cell nearest to one where no other living stands.</summary>
    internal (int X, int Y) NearestFree(string objectId, string roomId, ReadPlan plan, (int X, int Y) from) =>
        PathFinder.Nearest(plan, from, cell => !IsTaken(roomId, cell, objectId))
        ?? PathFinder.Nearest(plan, from, _ => true)
        ?? from;

    /// <summary>Whether a living other than this one stands on a cell.</summary>
    internal bool IsTaken(string roomId, (int X, int Y) cell, string except)
    {
        foreach (var id in _state.Containers.GetContents(roomId))
        {
            if (!Same(id, except) && _positions.TryGetValue(id, out var other) && Same(other.RoomId, roomId) &&
                (other.X, other.Y) == cell && _state.Objects?.Get<IMudObject>(id) is ILiving)
                return true;
        }

        return false;
    }

    /// <summary>The checked plan of a room that is loaded, or null.</summary>
    internal ReadPlan? PlanOf(string roomId) =>
        _state.Objects?.Get<IRoom>(roomId) is { } room ? _state.FloorPlans.Get(room) : null;

    private void OnMoved(string objectId, string? from, string to)
    {
        try
        {
            if (PlanOf(to) is not { } plan)
                return;

            // Players walk themselves; an NPC is shown coming in through the door and going on
            if (from is not null && _state.Objects?.Get<IMudObject>(objectId) is ILiving and not IPlayer
                && DoorBack(from, to, plan) is { } door)
            {
                var at = PutAtDoor(objectId, to, plan, door);
                if (PlaceOfItsOwn(objectId, to, plan, (at.X, at.Y)) is { } goal)
                    _state.Walks.Start(objectId, goal.X, goal.Y, () => Settle(objectId));
                return;
            }

            Place(objectId, from, to, plan);
        }
        catch (Exception ex)
        {
            // Rooms are world code; a fault there must not stop the move
            Log.For("World").LogWarning(ex, "Could not place {Object} in {Room}", objectId, to);
        }
    }

    private Position Place(string objectId, string? from, string roomId, ReadPlan plan)
    {
        var isLiving = _state.Objects?.Get<IMudObject>(objectId) is ILiving;

        // What a living in the room puts down or drops lands where it stands
        if (!isLiving && from is not null && _positions.TryGetValue(from, out var holder) && Same(holder.RoomId, roomId))
            return plan.IsWalkable(holder.X, holder.Y) ? _positions[objectId] = holder : Put(objectId, roomId, plan, (holder.X, holder.Y));

        var spots = SpotsFor(objectId, plan);
        if (spots.Count > 0)
        {
            var spot = spots.Find(s => !IsTaken(roomId, (s.X, s.Y), objectId)) ?? spots[0];
            return Put(objectId, roomId, plan, (spot.X, spot.Y));
        }

        return PutAtDoor(objectId, roomId, plan, Entrance(from, roomId, plan));
    }

    // Whoever comes in by a door has their back to it, also when others stand there and they end up beside it
    private Position PutAtDoor(string objectId, string roomId, ReadPlan plan, (int X, int Y) cell)
    {
        if (plan.Doors.FirstOrDefault(d => (d.X, d.Y) == cell) is { } door)
            _facings[objectId] = plan.WayIn(door);
        return Put(objectId, roomId, plan, cell);
    }

    private Position Put(string objectId, string roomId, ReadPlan plan, (int X, int Y) cell)
    {
        var at = _state.Objects?.Get<IMudObject>(objectId) is ILiving
            ? NearestFree(objectId, roomId, plan, cell)
            : PathFinder.Nearest(plan, cell, _ => true) ?? cell;
        return _positions[objectId] = new Position(roomId, at.X, at.Y);
    }

    private static List<PlanSpot> SpotsFor(string objectId, ReadPlan plan)
    {
        var blueprint = ObjectId.Parse(objectId).BlueprintPath;
        return plan.Spots
            .Where(s => Same(RoomKey(s.Blueprint), RoomKey(blueprint)))
            .ToList();
    }

    // Its spot, or else a cell a few steps in from the door and clear of all doors
    private (int X, int Y)? PlaceOfItsOwn(string objectId, string roomId, ReadPlan plan, (int X, int Y) door)
    {
        var spots = SpotsFor(objectId, plan);
        if (spots.Count > 0)
        {
            var spot = spots.Find(s => !IsTaken(roomId, (s.X, s.Y), objectId)) ?? spots[0];
            return (spot.X, spot.Y);
        }

        var places = new List<(int X, int Y)>();
        for (var y = 0; y < plan.Height; y++)
            for (var x = 0; x < plan.Width; x++)
            {
                var steps = Math.Abs(x - door.X) + Math.Abs(y - door.Y);
                if (steps is >= 2 and <= 6 && plan.IsWalkable(x, y) && !IsTaken(roomId, (x, y), objectId)
                    && plan.Doors.All(d => Math.Abs(x - d.X) + Math.Abs(y - d.Y) > 1)
                    && PathFinder.Find(plan, door, (x, y)) is { Count: <= 8 })
                    places.Add((x, y));
            }

        return places.Count > 0 ? places[Random.Shared.Next(places.Count)] : null;
    }

    // The door that leads back to a room, or null. A hidden exit has none
    private (int X, int Y)? DoorBack(string from, string roomId, ReadPlan plan)
    {
        var room = _state.Objects!.Get<IRoom>(roomId)!;
        foreach (var door in plan.Doors)
        {
            if (!room.HiddenExits.Contains(door.Exit) && room.Exits.TryGetValue(door.Exit, out var target)
                && Same(RoomKey(target), RoomKey(from)))
                return (door.X, door.Y);
        }

        return null;
    }

    // The door that leads back to where one came from, else the start, else the first door
    private (int X, int Y) Entrance(string? from, string roomId, ReadPlan plan)
    {
        var room = _state.Objects!.Get<IRoom>(roomId)!;
        var doors = plan.Doors.Where(d => !room.HiddenExits.Contains(d.Exit)).ToList();

        if (from is not null && DoorBack(from, roomId, plan) is { } back)
            return back;

        if (plan.Start is { } start)
            return start;
        if (doors.Count > 0)
            return (doors[0].X, doors[0].Y);

        for (var y = 0; y < plan.Height; y++)
            for (var x = 0; x < plan.Width; x++)
                if (plan.IsWalkable(x, y))
                    return (x, y);
        return (0, 0);
    }

    // "Rooms/start" and "rooms/start.cs" name the same room
    internal static string RoomKey(string id)
    {
        var path = ObjectId.Normalize(id);
        return path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? path[..^3] : path;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
