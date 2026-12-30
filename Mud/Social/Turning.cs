using JitRealm.Mud.Spatial;

namespace JitRealm.Mud.Social;

/// <summary>
/// Turning where one stands or sits. It is only what the scene shows: no rule of the game asks which way
/// someone faces, and the room is told nothing. Each method returns the refusal, or null.
/// </summary>
public static class Turning
{
    public const string NoPlan = "It makes no difference here which way you face.";
    public const string OnTheWay = "You have not sat down yet.";
    public const string Blocked = "You can't turn that way where you sit.";

    /// <summary>A quarter turn to the right (clockwise, seen from above) or to the left. On a seat, on to the next way one can sit.</summary>
    public static string? By(WorldState state, string id, bool right)
    {
        if (state.Positions.FacingOf(id) is not { } facing)
            return NoPlan;
        var from = Facing.Index(facing);
        for (var quarters = 1; quarters < 4; quarters++)
            if (To(state, id, Facing.All[(from + (right ? quarters : 4 - quarters)) % 4]) is var refusal && refusal != Blocked)
                return refusal;
        return Blocked;
    }

    /// <summary>Turns to "s", "w", "n" or "e".</summary>
    public static string? To(WorldState state, string id, string facing)
    {
        if (state.Positions.Get(id) is not { } at)
            return NoPlan;
        if (state.Seats.Of(id) is { } seat)
        {
            if ((seat.X, seat.Y) != (at.X, at.Y))
                return OnTheWay;
            return state.Seats.Turn(id, facing) ? null : Blocked;
        }
        state.Positions.Turn(id, facing);
        return null;
    }

    /// <summary>Turns to someone or something in the same room; on a seat, as near as one can.</summary>
    public static string? Toward(WorldState state, string id, string targetId)
    {
        if (state.Positions.Get(id) is not { } at || state.Positions.Get(targetId) is not { } target || at.RoomId != target.RoomId)
            return NoPlan;
        return Toward(state, id, at, (target.X, target.Y));
    }

    /// <summary>Turns to the nearest of the cells of something in the room.</summary>
    public static string? Toward(WorldState state, string id, IReadOnlyList<(int X, int Y)> cells) =>
        cells.Count == 0 || state.Positions.Get(id) is not { } at
            ? NoPlan
            : Toward(state, id, at, cells.MinBy(c => Math.Abs(c.X - at.X) + Math.Abs(c.Y - at.Y)));

    private static string? Toward(WorldState state, string id, Position at, (int X, int Y) target)
    {
        var (dx, dy) = (target.X - at.X, target.Y - at.Y);
        if (Facing.Toward(dx, dy) is not { } facing)
            return null;
        var refusal = To(state, id, facing);
        // Aslant there is a second best
        var other = Facing.Toward(dx, 0) == facing ? Facing.Toward(0, dy) : Facing.Toward(dx, 0);
        return refusal == Blocked && other is not null ? To(state, id, other) : refusal;
    }
}
