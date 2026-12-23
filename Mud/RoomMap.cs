namespace JitRealm.Mud;

/// <summary>A place on the room map: x grows to the east, y to the north and z upwards.</summary>
public readonly record struct RoomPlace(int X, int Y, int Z)
{
    public override string ToString() => $"({X}, {Y}, {Z})";

    public RoomPlace Plus(RoomPlace step) => new(X + step.X, Y + step.Y, Z + step.Z);
}

/// <summary>
/// The rooms laid out on a grid, worked out from their exits (nothing is stored in the room files):
/// north is +y, east +x, up +z, and the diagonals are both. The exits of a room that are not compass
/// directions (in, out, enter, exit and the secret ones such as "crack") are portals and have no place.
/// Two rooms must not share a place, and an exit must lead where its direction says.
/// </summary>
public sealed class RoomMap
{
    private static readonly Dictionary<string, RoomPlace> Steps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["north"] = new(0, 1, 0),
        ["south"] = new(0, -1, 0),
        ["east"] = new(1, 0, 0),
        ["west"] = new(-1, 0, 0),
        ["northeast"] = new(1, 1, 0),
        ["northwest"] = new(-1, 1, 0),
        ["southeast"] = new(1, -1, 0),
        ["southwest"] = new(-1, -1, 0),
        ["up"] = new(0, 0, 1),
        ["down"] = new(0, 0, -1),
        ["ne"] = new(1, 1, 0),
        ["nw"] = new(-1, 1, 0),
        ["se"] = new(1, -1, 0),
        ["sw"] = new(-1, -1, 0),
        ["n"] = new(0, 1, 0),
        ["s"] = new(0, -1, 0),
        ["e"] = new(1, 0, 0),
        ["w"] = new(-1, 0, 0),
        ["u"] = new(0, 0, 1),
        ["d"] = new(0, 0, -1),
    };

    private readonly Dictionary<string, RoomPlace> _places = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<RoomPlace, string> _occupant = new();
    private readonly List<string> _conflicts = new();

    private RoomMap() { }

    /// <summary>The rooms that were placed, by blueprint id.</summary>
    public IReadOnlyDictionary<string, RoomPlace> Places => _places;

    /// <summary>What does not fit: rooms on the same place and exits that lead somewhere else than they say.</summary>
    public IReadOnlyList<string> Conflicts => _conflicts;

    /// <summary>The step a direction takes, or null for a portal (in, out, secret ways).</summary>
    public static RoomPlace? Step(string direction) =>
        Steps.TryGetValue(direction, out var step) ? step : null;

    /// <summary>The blueprint id of a room id: no instance number, with .cs.</summary>
    public static string Blueprint(string roomId)
    {
        var id = ObjectId.Normalize(roomId);
        var hash = id.IndexOf('#');
        if (hash > 0)
            id = id[..hash];
        return id.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? id : id + ".cs";
    }

    public string? RoomAt(RoomPlace place) => _occupant.GetValueOrDefault(place);

    /// <summary>
    /// Lay out every loaded room that can be reached from <paramref name="originRoomId"/> through
    /// exits, with that room at (0, 0, 0). <paramref name="rooms"/> returns a room by id, or null.
    /// </summary>
    public static RoomMap Build(Func<string, IRoom?> rooms, string originRoomId)
    {
        var map = new RoomMap();
        var origin = Blueprint(originRoomId);
        map.Put(origin, new RoomPlace(0, 0, 0));
        var queue = new Queue<string>();
        queue.Enqueue(origin);

        while (queue.Count > 0)
        {
            var from = queue.Dequeue();
            var room = rooms(from);
            if (room is null)
                continue;

            foreach (var (direction, target) in room.Exits)
            {
                if (Step(direction) is not { } step)
                    continue;

                var to = Blueprint(target);
                var expected = map._places[from].Plus(step);
                if (map._places.TryGetValue(to, out var actual))
                {
                    if (actual != expected)
                        map._conflicts.Add($"{from} {direction} leads to {to}, which lies at {actual}, not {expected}.");
                    continue;
                }

                if (map._occupant.TryGetValue(expected, out var other))
                    map._conflicts.Add($"{to} (reached by {direction} from {from}) would share {expected} with {other}.");

                map.Put(to, expected);
                queue.Enqueue(to);
            }
        }

        return map;
    }

    private void Put(string room, RoomPlace place)
    {
        _places[room] = place;
        _occupant.TryAdd(place, room);
    }

    /// <summary>
    /// What is wrong with an exit <paramref name="direction"/> from <paramref name="fromRoomId"/> to
    /// <paramref name="targetRoomId"/> (a room that may not exist yet), or null when it fits. Portals always fit.
    /// A room that is not on the map is not checked.
    /// </summary>
    public string? CheckExit(string fromRoomId, string direction, string targetRoomId)
    {
        if (Step(direction) is not { } step)
            return null;

        var from = Blueprint(fromRoomId);
        var to = Blueprint(targetRoomId);
        if (!_places.TryGetValue(from, out var here))
            return null;

        var expected = here.Plus(step);
        if (_places.TryGetValue(to, out var actual))
            return actual == expected ? null : $"{to} lies at {actual}, but {direction} from {from} {here} leads to {expected}.";

        return _occupant.TryGetValue(expected, out var other) && !other.Equals(to, StringComparison.OrdinalIgnoreCase)
            ? $"{expected}, {direction} of {from}, is already taken by {other}."
            : null;
    }
}
