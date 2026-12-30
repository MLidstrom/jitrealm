using JitRealm.Mud.Spatial;

namespace JitRealm.Mud.Social;

/// <summary>
/// Sitting on chairs and benches, for players and other livings alike. Sitting on the floor is only a
/// <see cref="Posture"/>, and only players do it.
/// </summary>
public static class Sitting
{
    public const string NothingHere = "There is nothing to sit on here.";
    public const string Taken = "Someone is already sitting there.";

    /// <summary>Sits down on the nearest free seat that the words name ("on the chair"; none for any). Returns the refusal, or null.</summary>
    public static string? On(WorldState state, string id, string words)
    {
        if (state.Containers.GetContainer(id) is not { } roomId)
            return NothingHere;

        var name = Grammar.StripArticle(words.Trim());
        foreach (var lead in new[] { "down on ", "down in ", "down ", "on ", "in ", "at " })
        {
            if (!name.StartsWith(lead, StringComparison.OrdinalIgnoreCase)) continue;
            name = Grammar.StripArticle(name[lead.Length..].Trim());
            break;
        }

        var any = name is "" or "seat" or "down";
        var all = state.Seats.In(roomId);
        if (all.Count == 0)
            return NothingHere;
        if (!any && !all.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            return $"You can't sit on that. You can sit on: {string.Join(", ", all.Select(s => s.Name).Distinct())}.";
        // Whoever has such a seat already stays on it
        if (state.Seats.Of(id) is { } own && (any || own.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) && Posture.PostureOf(state, id) == BodyPosture.Sitting)
            return "You are already sitting.";
        return state.Seats.Nearest(id, roomId, any ? null : name) is { } seat
            ? On(state, id, roomId, seat)
            : $"Every {(any ? "seat" : name)} is taken.";
    }

    /// <summary>Sits down on the furniture on a cell. Returns the refusal, or null.</summary>
    public static string? At(WorldState state, string id, int x, int y)
    {
        if (state.Containers.GetContainer(id) is not { } roomId)
            return NothingHere;
        var seat = state.Seats.At(roomId, x, y, out var found);
        return seat is not null ? On(state, id, roomId, seat) : found ? Taken : NothingHere;
    }

    /// <summary>Sits down on a free seat. Returns the refusal, or null. The room is not <paramref name="told"/> when other words say it.</summary>
    internal static string? On(WorldState state, string id, string roomId, Seat seat, bool told = true)
    {
        var store = state.CreateContext(id).State;
        if (Posture.Refusal(Posture.Of(store, roomId), PostureNeeds.Awake) is { } asleep)
            return asleep;
        if (state.Combat.IsInCombat(id))
            return "Not while you are fighting.";

        state.Seats.Take(id, roomId, seat);
        Posture.Set(store, BodyPosture.Sitting, roomId);
        if (told)
            state.CreateContext(id).Act(id, "$N $vsit down on $o.", thing: Grammar.Indefinite(seat.Name));
        return null;
    }

    /// <summary>After a restart nobody has a seat, so no living may still count as sitting. Players are seen to when they log in.</summary>
    public static void ForgetAll(WorldState state)
    {
        foreach (var id in state.Objects?.ListInstanceIds().ToList() ?? [])
            if (state.Objects!.Get<IMudObject>(id) is ILiving && state.Seats.Of(id) is null && state.Objects.GetStateStore(id) is { } store)
                Posture.Clear(store);
    }

    /// <summary>What someone sits on, as "a chair", or null.</summary>
    public static string? SeatOf(WorldState state, string id) =>
        state.Seats.Of(id) is { } seat ? Grammar.Indefinite(seat.Name) : null;

    /// <summary>Gets someone who sits, on a seat or on the floor, to their feet to walk. One who sleeps sleeps on.</summary>
    public static bool GetUpToWalk(WorldState state, string id, bool told = true) =>
        Posture.PostureOf(state, id) == BodyPosture.Sitting && StandUp(state, id, told);

    /// <summary>Gets someone who sits to their feet, and the room sees it. False for one who already stands.</summary>
    public static bool StandUp(WorldState state, string id, bool told = true)
    {
        if (Posture.PostureOf(state, id) == BodyPosture.Standing)
            return false;
        Posture.End(state, id);
        if (told)
            state.CreateContext(id).Act(id, "$N $vstand up.");
        return true;
    }
}
