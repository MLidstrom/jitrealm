using System.Text.Json.Serialization;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;

namespace JitRealm.Mud.Network.Web;

/// <summary>A tile the scene uses. <see cref="Height"/> is in tile sides; 0 lies flat. <see cref="Seat"/> is left out unless one can sit on it.</summary>
public sealed record SceneTile(string Name, string Kind, string Sprite, int Height, bool Walkable, bool? Seat = null);

public sealed record SceneDoor(int X, int Y, string Exit);

/// <summary>A light: its place in cells (the middle of what gives it), colour, radius and flicker.</summary>
public sealed record SceneLight(double X, double Y, string Color, double Radius, double Flicker);

/// <summary>
/// A player, a living or a thing on the floor. <see cref="Attackable"/> is true for a living the player
/// may attack (<see cref="CombatRules"/>) and left out otherwise. <see cref="Look"/> is the line that a person
/// is put together from (<see cref="Looks"/>); it is text, so that two of the same are equal.
/// <see cref="Facing"/> is the way a player or a living faces (0 south, 1 west, 2 north, 3 east).
/// </summary>
public sealed record SceneEntity(string Id, string Kind, string Name, string Sprite, int X, int Y, string? Posture, bool? Attackable = null, string? Look = null, int? Facing = null, bool? OnGround = null);

public sealed record SceneMove(string Id, int X, int Y, int? Facing = null);

/// <summary>The cells, each [x, y], that one who has left walks over to the door.</summary>
public sealed record SceneLeave(string Id, IReadOnlyList<int[]> Path);

/// <summary>
/// The floor and walls of a room built in the editor. <see cref="Floor"/> holds an index into
/// <see cref="Materials"/> for each cell, -1 for none. <see cref="Walls"/> are
/// [x, y, side (0 north, 1 west), near, far, opening (0 none, 1 door, 2 window)].
/// </summary>
public sealed record SceneDesign(IReadOnlyList<string> Materials, IReadOnlyList<int[]> Floor, IReadOnlyList<int[]> Walls);

/// <summary>
/// A room as the client draws it. <see cref="Cells"/> holds an index into <see cref="Tiles"/> for the
/// floor or wall of each cell, -1 for none. <see cref="Things"/> and <see cref="Flat"/> are
/// [tile, x, y, width, depth, facing (0 south, 1 west, 2 north, 3 east)], short so that a full room fits in one message.
/// <see cref="You"/> is the id of the player's own figure.
/// </summary>
public sealed record Scene(
    string Room,
    int Width,
    int Height,
    IReadOnlyList<SceneTile> Tiles,
    IReadOnlyList<int[]> Cells,
    IReadOnlyList<int[]> Things,
    IReadOnlyList<int[]> Flat,
    IReadOnlyList<SceneDoor> Doors,
    IReadOnlyList<SceneLight> Lights,
    bool Outdoors,
    string? Sky,
    double Ambient,
    string You,
    IReadOnlyList<SceneEntity> Entities,
    string Weather = SceneBuilder.ClearWeather,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SceneDesign? Design = null);

/// <summary>What a client has been told, to find out what has changed.</summary>
public sealed record SceneSnapshot(
    string RoomId,
    string RoomName,
    ReadPlan Plan,
    IReadOnlyList<SceneDoor> Doors,
    bool Outdoors,
    string? Sky,
    double Ambient,
    string You,
    IReadOnlyList<SceneEntity> Entities,
    string Weather = SceneBuilder.ClearWeather)
{
    /// <summary>Whether only the things in the room can differ; else the whole scene is sent again.</summary>
    public bool SameRoomAs(SceneSnapshot other) =>
        RoomId == other.RoomId && RoomName == other.RoomName && ReferenceEquals(Plan, other.Plan) &&
        Doors.SequenceEqual(other.Doors);
}

/// <summary>
/// Builds the scene around a player. Called on the game loop only. Who and what is shown comes from
/// <see cref="RoomView"/>, and nothing is said of a hidden exit: its door is sent as wall.
/// </summary>
public static class SceneBuilder
{
    // Bounds that keep a whole scene within a message of 64 KB
    public const int MaxEntities = 120;
    public const int MaxFlat = 256;
    public const int MaxLights = 64;
    public const int MaxNameLength = 60;
    public const int MaxWalls = 1024;
    /// <summary>Characters of looks in all: some 140 ordinary people. Those after that are drawn in plain shapes.</summary>
    public const int MaxLookText = 18_000;

    /// <summary>What the player would see now, or null when the room has no scene.</summary>
    public static SceneSnapshot? Capture(WorldState state, string playerId)
    {
        if (state.Containers.GetContainer(playerId) is not { } roomId
            || state.Objects!.Get<IRoom>(roomId) is not { } room
            || room is IQuietRoom
            || state.Positions.PlanOf(roomId) is not { } plan)
            return null;

        var view = RoomView.Of(state, room, playerId);
        var entities = new List<SceneEntity>(view.Present.Count + 1);
        var lookText = 0;
        var session = state.Sessions.GetByPlayerId(playerId);
        Add(playerId, "player", session?.PlayerName ?? playerId,
            Posture.Word(Posture.Of(state.CreateContext(playerId).State, roomId)));

        // Those who matter most first, should there be too many
        foreach (var entry in view.Present.OrderBy(e => e.Kind).ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            if (entities.Count >= MaxEntities)
                break;
            Add(entry.Id, entry.Kind.ToString().ToLowerInvariant(), entry.Name, entry.Posture);
        }

        var doors = plan.Doors
            .Where(d => room.Exits.ContainsKey(d.Exit) && !room.HiddenExits.Contains(d.Exit))
            .Select(d => new SceneDoor(d.X, d.Y, d.Exit))
            .ToList();

        return new SceneSnapshot(roomId, view.Name, plan, doors, room.IsOutdoors, view.Sky, Ambient(state), playerId, entities,
            room.IsOutdoors ? Weather(state) : ClearWeather);

        void Add(string id, string kind, string name, string? posture)
        {
            if (state.Positions.Get(id) is not { } at)
                return;

            var obj = state.Objects!.Get<IMudObject>(id);
            var sprite = obj is IHasSprite { SpriteKey: { Length: > 0 } key } ? key : kind;
            bool? attackable = kind == "living" && state.Objects!.Get<ILiving>(id) is not null
                && CombatRules.RefusalReason(state, playerId, id) is null ? true : null;
            var look = state.Looks.Of(obj);
            if (look is not null && (lookText += look.Length) > MaxLookText)
                look = null;
            entities.Add(new SceneEntity(id, kind, Short(name), Short(sprite), at.X, at.Y, posture, attackable, look,
                obj is ILiving && state.Positions.FacingOf(id) is { } facing ? Spatial.Facing.Index(facing) : null,
                posture is not null && state.Seats.Of(id) is null ? true : null));
        }
    }

    /// <summary>The whole scene of a snapshot.</summary>
    public static Scene Build(WorldState state, SceneSnapshot snapshot)
    {
        var plan = snapshot.Plan;
        var catalog = state.FloorPlans.Tiles;
        var tiles = new List<SceneTile>();
        var lit = new List<TileLight?>();
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);

        int Index(string? name)
        {
            if (name is null || catalog.Find(name) is not { } tile)
                return -1;
            if (!indices.TryGetValue(name, out var index))
            {
                indices[name] = index = tiles.Count;
                tiles.Add(new SceneTile(tile.Name, tile.Kind, tile.Sprite, tile.Height, tile.Walkable, tile.Seat ? true : null));
                lit.Add(tile.Light);
            }
            return index;
        }

        var shown = snapshot.Doors.Select(d => (d.X, d.Y)).ToHashSet();
        var hidden = plan.Doors.Select(d => (d.X, d.Y)).Where(d => !shown.Contains(d)).ToHashSet();
        var cells = new int[plan.Height][];
        for (var y = 0; y < plan.Height; y++)
        {
            cells[y] = new int[plan.Width];
            for (var x = 0; x < plan.Width; x++)
                cells[y][x] = Index(hidden.Contains((x, y)) ? plan.DefaultWall : plan.Ground[y][x] ?? plan.DefaultFloor);
        }

        var lights = new List<SceneLight>();
        List<int[]> Placed(IEnumerable<PlanThing> things)
        {
            var placed = new List<int[]>();
            foreach (var t in things)
            {
                var index = Index(t.Tile);
                if (index < 0)
                    continue;
                placed.Add([index, t.X, t.Y, t.Width, t.Depth, Spatial.Facing.Index(t.Facing)]);
                if (lit[index] is { } light && lights.Count < MaxLights)
                    lights.Add(new SceneLight(t.X + (t.Width - 1) / 2.0, t.Y + (t.Depth - 1) / 2.0, light.Color, light.Radius, light.Flicker));
            }
            return placed;
        }

        var furniture = Placed(plan.Things);
        var flat = Placed(plan.FlatThings.Take(MaxFlat));

        return new Scene(snapshot.RoomName, plan.Width, plan.Height, tiles, cells, furniture, flat, snapshot.Doors,
            lights, snapshot.Outdoors, snapshot.Sky, snapshot.Ambient, snapshot.You, snapshot.Entities,
            snapshot.Weather, Design(plan, plan.ShownWalls(
                plan.Doors.Where(d => !shown.Contains((d.X, d.Y))).Select(d => d.Exit).ToHashSet())));
    }

    private static SceneDesign? Design(ReadPlan plan, IEnumerable<PlanWall> shownWalls)
    {
        if (plan.Design is not { } design)
            return null;

        var materials = new List<string>();
        int Index(string? name)
        {
            if (string.IsNullOrEmpty(name))
                return -1;
            var index = materials.IndexOf(name);
            if (index < 0)
            {
                materials.Add(Short(name));
                index = materials.Count - 1;
            }
            return index;
        }

        var floor = design.Floor.Select(row => row.Select(Index).ToArray()).ToList();
        var walls = shownWalls.Take(MaxWalls).Select(w => new[]
        {
            w.X, w.Y, w.Side == 'n' ? 0 : 1, Index(w.Near), Index(w.Far),
            w.Opening switch { "door" => 1, "window" => 2, _ => 0 }, Index(w.Material)
        }).ToList();
        return new SceneDesign(materials, floor, walls);
    }

    /// <summary>What has changed between two snapshots of the same room, or null when nothing has.</summary>
    public static SceneUpdateMessage? Diff(SceneSnapshot before, SceneSnapshot after)
    {
        var old = before.Entities.ToDictionary(e => e.Id);
        var entered = new List<SceneEntity>();
        var moved = new List<SceneMove>();
        var changed = new List<SceneEntity>();
        foreach (var entity in after.Entities)
        {
            if (!old.Remove(entity.Id, out var was))
                entered.Add(entity);
            else if (was with { X = entity.X, Y = entity.Y, Facing = entity.Facing } != entity)
                changed.Add(entity);
            else if (was != entity)
                moved.Add(new SceneMove(entity.Id, entity.X, entity.Y, entity.Facing));
        }

        var left = old.Keys.ToList();
        var sky = before.Sky == after.Sky ? null : after.Sky;
        double? ambient = before.Ambient == after.Ambient ? null : after.Ambient;
        var weather = before.Weather == after.Weather ? null : after.Weather;
        if (entered.Count + left.Count + moved.Count + changed.Count == 0 && sky is null && ambient is null && weather is null)
            return null;

        static IReadOnlyList<T>? Any<T>(List<T> list) => list.Count > 0 ? list : null;
        return new SceneUpdateMessage(Any(entered), Any(left), Any(moved), Any(changed), sky, ambient, Weather: weather);
    }

    /// <summary>
    /// Adds the way to the door for each living that has left by an exit the player sees. Whoever left
    /// some other way, or by a hidden exit, just vanishes.
    /// </summary>
    public static SceneUpdateMessage WithWaysOut(WorldState state, SceneSnapshot before, SceneUpdateMessage update)
    {
        if (update.Left is null || state.Objects!.Get<IRoom>(before.RoomId) is not { } room)
            return update;

        var leaving = new List<SceneLeave>();
        foreach (var id in update.Left)
        {
            if (before.Entities.FirstOrDefault(e => e.Id == id) is not { Kind: not "thing" } entity
                || state.Containers.GetContainer(id) is not { } destination)
                continue;

            var to = PositionService.RoomKey(destination);
            var door = before.Doors.FirstOrDefault(d => room.Exits.TryGetValue(d.Exit, out var target)
                && string.Equals(PositionService.RoomKey(target), to, StringComparison.OrdinalIgnoreCase));
            if (door is not null && WayOut(before.Plan, (entity.X, entity.Y), (door.X, door.Y)) is { Count: > 0 } path)
                leaving.Add(new SceneLeave(id, path.Select(c => new[] { c.X, c.Y }).ToList()));
        }

        return leaving.Count > 0 ? update with { Leaving = leaving } : update;
    }

    // Whoever sat on a chair first steps down beside it
    private static IReadOnlyList<(int X, int Y)>? WayOut(ReadPlan plan, (int X, int Y) from, (int X, int Y) door)
    {
        if (plan.IsWalkable(from.X, from.Y))
            return PathFinder.Find(plan, from, door);
        return PathFinder.Nearest(plan, from, _ => true) is { } floor && PathFinder.Find(plan, floor, door) is { } path ? [floor, .. path] : null;
    }

    /// <summary>
    /// The daylight, 0.25 at night and 1 by day, rising from 5 to 7 and falling from 18 to 22. In steps
    /// of 0.05, so that the clock does not give a message every few seconds. Full without a time daemon.
    /// </summary>
    public static double Ambient(int hour, int minute)
    {
        const double night = 0.25;
        var time = hour + minute / 60.0;
        var light = time switch
        {
            < 5 => night,
            < 7 => night + (1 - night) * (time - 5) / 2,
            < 18 => 1,
            < 22 => 1 - (1 - night) * (time - 18) / 4,
            _ => night
        };
        return Math.Round(Math.Round(light * 20) / 20, 2);
    }

    private static double Ambient(WorldState state) =>
        state.Daemons.Get<ITimeDaemon>("TIME_D") is { } time ? Ambient(time.Hour, time.Minute) : 1;

    public const string ClearWeather = "clear";

    // What the client draws over a room outdoors: rain, or else fog where one cannot see far
    private static string Weather(WorldState state) =>
        state.Daemons.Get<IWeatherDaemon>("WEATHER_D") switch
        {
            { IsRaining: true } => "rain",
            { IsLowVisibility: true } => "fog",
            _ => ClearWeather
        };

    private static string Short(string text) => text.Length <= MaxNameLength ? text : text[..MaxNameLength];
}
