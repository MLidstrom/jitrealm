using JitRealm.Mud.AI;

namespace JitRealm.Mud;

/// <summary>
/// How it reads when a living changes rooms. The one moving reads that they leave; only the others
/// read that they arrive, as the one moving sees the new room instead.
/// </summary>
internal static class MovementLines
{
    /// <summary>
    /// The direction as others may see it: null through a hidden exit, which a line must not give away.
    /// </summary>
    public static string? Visible(IRoom from, string? direction) =>
        direction is null || from.HiddenExits.Contains(direction) ? null : direction;

    /// <summary>
    /// What a living in the room is told of someone who leaves or arrives by magic (no exit): the event
    /// that lets an LLM NPC notice it and react, as it does when someone walks in.
    /// </summary>
    public static RoomEvent Magic(WorldState state, string moverId, RoomEventType type) => new()
    {
        Type = type,
        ActorId = moverId,
        ActorName = Names.ForId(state, moverId, NameStyle.Definite)
    };

    public static string Leaving(string? direction) => direction is null ? "$N $vleave." : "$N $vleave $o.";

    /// <summary>"from the south", but "from below": <paramref name="from"/> is where one comes from.</summary>
    public static string ComingFrom(string? from) => from switch
    {
        null => "",
        "below" or "above" or "outside" or "inside" => $" from {from}",
        _ => $" from the {from}"
    };

    /// <summary>Say that <paramref name="moverId"/> leaves. Call before the mover is moved.</summary>
    public static void Leave(
        WorldState state, string moverId, string roomId, string template, string? thing = null,
        IReadOnlyCollection<string>? unseen = null, RoomEvent? heard = null, string? own = null) =>
        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Movement,
            RoomId = roomId,
            Template = template,
            OwnTemplate = own,
            Heard = heard,
            ActorId = moverId,
            Object = thing,
            Unseen = unseen
        });

    /// <summary>Say that <paramref name="moverId"/> has arrived. Call after the mover is moved.</summary>
    public static void Arrive(
        WorldState state, string moverId, string roomId, string template, string? targetId = null,
        IReadOnlyCollection<string>? unseen = null, RoomEvent? heard = null, string? own = null) =>
        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Movement,
            RoomId = roomId,
            Template = template,
            OwnTemplate = own,
            Heard = heard,
            ActorId = moverId,
            TargetId = targetId,
            Unseen = unseen ?? [moverId]
        });
}
