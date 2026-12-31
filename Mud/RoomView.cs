using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Social;

namespace JitRealm.Mud;

public enum RoomViewKind
{
    Player,
    Living,
    Thing
}

/// <summary>Someone or something in a room, under the name it is listed by.</summary>
/// <param name="Name">A player's name, "Lily", "a goblin" or "a loaf of bread".</param>
public sealed record RoomViewEntry(string Id, RoomViewKind Kind, string Name, bool IsProperName = false, string? Pose = null, bool Away = false, string? Posture = null, string? Seat = null)
{
    /// <summary>
    /// What is shown in brackets after a player's name: the pose (or else "sitting on a chair", "sitting on the ground" or "asleep"), and
    /// "away" for someone at an <c>afk</c>.
    /// </summary>
    public string? Note
    {
        get
        {
            var what = Pose ?? (Posture is not null && Seat is not null ? $"{Posture} on {Seat}" : Posture);
            return what is null ? (Away ? "away" : null) : (Away ? $"{what}, away" : what);
        }
    }
}

/// <summary>
/// What one sees of a room by looking around. The one place it is worked out, so that <c>look</c> and
/// an NPC's prompt show the same.
/// </summary>
/// <param name="Sky">Time and weather, for a room outdoors.</param>
/// <param name="Exits">The exits one can see; hidden ones are left out.</param>
public sealed record RoomView(
    string Name, string Description, string? Sky, IReadOnlyList<string> Exits, IReadOnlyList<RoomViewEntry> Present)
{
    public static RoomView Of(WorldState state, IRoom room, string viewerId)
    {
        var present = new List<RoomViewEntry>();
        foreach (var id in state.Containers.GetContents(room.Id).ToList())
        {
            // The viewer is not part of what they see
            if (id != viewerId)
                present.Add(Entry(state, room.Id, id));
        }

        return new RoomView(
            room.Name,
            room.Description,
            room.IsOutdoors ? TimeAndWeather(state) : null,
            room.Exits.Keys.Where(e => !room.HiddenExits.Contains(e)).ToList(),
            present);
    }

    /// <summary>Proper names first, then the rest with like things counted together ("two goblins").</summary>
    public static IEnumerable<string> Group(IEnumerable<(string Name, bool IsProperName)> entries)
    {
        var all = entries.ToList();
        return all.Where(e => e.IsProperName).Select(e => e.Name).Order()
            .Concat(ItemFormatter.FormatGrouped(all.Where(e => !e.IsProperName).Select(e => e.Name).ToList()));
    }

    private static RoomViewEntry Entry(WorldState state, string roomId, string id)
    {
        return state.Objects?.Get<IMudObject>(id) switch
        {
            null => new(id, RoomViewKind.Thing, id),
            IPlayer => new(id, RoomViewKind.Player,
                state.Sessions.GetByPlayerId(id)?.PlayerName ?? state.Objects.Get<IMudObject>(id)!.Name,
                IsProperName: true, Pose: PoseCommand.CurrentPose(state.CreateContext(id).State, roomId),
                Away: AwayStatus.IsAway(state.CreateContext(id).State),
                Posture: Social.Posture.Word(Social.Posture.Of(state.CreateContext(id).State, roomId)), Seat: Social.Sitting.SeatOf(state, id)),
            // Lily and Tom are listed by name, without an article
            ILiving and IHasDisplayName { ProperName: { Length: > 0 } proper } =>
                Seated(new(id, RoomViewKind.Living, proper, IsProperName: true)),
            ILiving living => Seated(new(id, RoomViewKind.Living, living.ShortDescription)),
            IItem item => new(id, RoomViewKind.Thing, item.ShortDescription),
            { } other => new(id, RoomViewKind.Thing, other.Name)
        };

        RoomViewEntry Seated(RoomViewEntry entry) => Social.Sitting.SeatOf(state, id) is { } seat
            ? entry with { Posture = Social.Posture.Word(Social.BodyPosture.Sitting), Seat = seat }
            : entry;
    }

    private static string? TimeAndWeather(WorldState state)
    {
        var parts = new List<string>();
        if (state.Daemons.Get<ITimeDaemon>("TIME_D") is { } time)
            parts.Add(time.PeriodDescription);
        if (state.Daemons.Get<IWeatherDaemon>("WEATHER_D") is { } weather)
            parts.Add(weather.WeatherDescription);

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }
}
