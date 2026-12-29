using JitRealm.Mud.AI;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Security;
using JitRealm.Mud.Social;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Commands.Navigation;

/// <summary>Moving the player between rooms, with the hooks and events that come with it. Used by <c>go</c> and <c>join</c>.</summary>
public static class Movement
{
    /// <summary>
    /// Leave <paramref name="from"/> and arrive in the room <paramref name="destId"/>: the leave and enter hooks,
    /// the spawns of the destination, and the departure and arrival events the livings react to.
    /// The directions are only for how it reads; null when there is no way (<c>join</c>). <paramref name="leaving"/>
    /// and <paramref name="arriving"/> replace the ordinary lines, where <c>$t</c> in the latter is
    /// <paramref name="arrivingAt"/>.
    /// </summary>
    public static async Task<bool> TravelAsync(
        CommandContext context, IRoom from, string destId, string? departureDirection, string? arrivalDirection,
        string? leaving = null, string? arriving = null, string? arrivingAt = null)
    {
        var playerName = context.Session.PlayerName ?? "Someone";

        // Load the destination before anything happens, so that a room that is missing or does not
        // compile leaves the player where they are instead of half way out of the old room
        IRoom dest;
        try
        {
            dest = await context.State.Objects!.LoadAsync<IRoom>(destId, context.State);
        }
        catch (Exception ex)
        {
            Log.For("Movement").LogWarning(ex, "Could not load {DestId} for {Player}", destId, playerName);
            context.Output("You can't go that way: the room beyond is not there (yet).");
            return false;
        }

        // Whoever sits gets up before they go
        Sitting.GetUpToWalk(context.State, context.PlayerId);

        // Call IOnLeave hook on current room
        if (from is IOnLeave onLeave)
        {
            var ctx = context.CreateContext(from.Id);
            SafeInvoker.TryInvokeHook(() => onLeave.OnLeave(ctx, context.PlayerId), $"OnLeave in {from.Id}");
        }

        // A hidden exit is not given away
        var shown = MovementLines.Visible(from, departureDirection);
        var cameFrom = shown is null ? null : arrivalDirection;
        MovementLines.Leave(context.State, context.PlayerId, from.Id,
            leaving ?? MovementLines.Leaving(shown), shown ?? departureDirection,
            heard: new RoomEvent { Type = RoomEventType.Departure, ActorId = context.PlayerId, ActorName = playerName, Direction = shown });

        // Process spawns for the destination room
        await context.State.ProcessSpawnsAsync(dest.Id, context.State.Clock);

        // Process spawns for any linked rooms (e.g., shop storage)
        if (dest is IHasLinkedRooms hasLinkedRooms)
        {
            foreach (var linkedRoomId in hasLinkedRooms.LinkedRooms)
            {
                var linkedRoom = await context.State.Objects.LoadAsync<IRoom>(linkedRoomId, context.State);
                await context.State.ProcessSpawnsAsync(linkedRoom.Id, context.State.Clock);
            }
        }

        // Move player to new room
        context.State.Containers.Move(context.PlayerId, dest.Id);

        // Call IOnEnter hook on destination room
        if (dest is IOnEnter onEnter)
        {
            var ctx = context.CreateContext(dest.Id);
            SafeInvoker.TryInvokeHook(() => onEnter.OnEnter(ctx, context.PlayerId), $"OnEnter in {dest.Id}");
        }

        Welcome(context, dest.Id);

        // At the post office the postmaster has a word about letters that are waiting
        if (dest is IPostOffice && context.State.Mail is { } mail && context.Session.PlayerName is { } me)
        {
            var waiting = await mail.UnreadAsync(me);
            if (waiting > 0)
                context.Output($"The postmaster looks up from the counter. \"{(waiting == 1 ? "One letter" : $"{waiting} letters")} for you. Type 'mail' to read {(waiting == 1 ? "it" : "them")}.\"");
        }

        MovementLines.Arrive(context.State, context.PlayerId, dest.Id,
            arriving ?? $"$N $varrive{MovementLines.ComingFrom(cameFrom)}.", arrivingAt,
            heard: new RoomEvent { Type = RoomEventType.Arrival, ActorId = context.PlayerId, ActorName = playerName, Direction = cameFrom });

        return true;
    }

    /// <summary>Let those already in the room know that the player came in, so that they can greet.</summary>
    internal static void Welcome(CommandContext context, string roomId)
    {
        foreach (var id in context.State.Containers.GetContents(roomId).ToList())
        {
            if (id != context.PlayerId && context.State.Objects?.Get<IMudObject>(id) is ILiving and IOnEnter greeter)
            {
                var ctx = context.CreateContext(id);
                SafeInvoker.TryInvokeHook(() => greeter.OnEnter(ctx, context.PlayerId), $"OnEnter in {id}");
            }
        }
    }
}
