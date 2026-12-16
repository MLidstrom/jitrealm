using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Say something to one person in the room. The others hear who it is for ("Mats tells Lily: ..."), and
/// a creature that is told something answers, whether or not it is alone with the speaker.
/// <c>whisper</c> is the private message to a player anywhere.
/// </summary>
public class TellCommand : CommandBase
{
    public override string Name => "tell";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "tell <person> <message>";
    public override string Description => "Say something to one person in the room";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 2)) return;

        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        var targetId = LivingFinder.InRoom(context.State, roomId, args[0], excludeId: context.PlayerId);
        var target = targetId is null ? null : context.State.Objects?.Get<ILiving>(targetId);
        if (targetId is null || target is null)
        {
            context.Output($"You don't see '{args[0]}' here.");
            return;
        }

        var message = JoinArgs(args, 1);
        var speaker = context.Session.PlayerName ?? "Someone";
        var targetName = Names.For(target, NameStyle.Definite);

        context.Output($"You tell {targetName}: {message}");

        // The one told hears it as meant for them; the other players in the room hear who it is for
        var ignoredByTarget = IgnoreList.Blocks(context.State, targetId, context.PlayerId);
        if (target is IPlayer && !ignoredByTarget)
            context.State.Messages.Enqueue(new MudMessage(context.PlayerId, targetId, MessageType.Tell, message, roomId));

        foreach (var other in context.State.Sessions.GetSessionsInRoom(roomId, context.State.Containers.GetContainer))
        {
            if (other.PlayerId is not { } otherId || otherId == context.PlayerId || otherId == targetId)
                continue;
            if (IgnoreList.Blocks(context.State, otherId, context.PlayerId))
                continue;

            context.State.Messages.Enqueue(new MudMessage(
                context.PlayerId, otherId, MessageType.Notice, $"{speaker} tells {targetName}: {message}", roomId));
        }

        await context.TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Speech,
            ActorId = context.PlayerId,
            ActorName = speaker,
            Message = message,
            Target = targetName,
            TargetId = targetId
        }, roomId);
    }
}
