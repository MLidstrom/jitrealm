using JitRealm.Mud;
using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Shout a message that can be heard in adjacent rooms.
/// </summary>
public class ShoutCommand : CommandBase
{
    public override string Name => "shout";
    public override IReadOnlyList<string> Aliases => new[] { "yell" };
    public override string Usage => "shout <message>";
    public override string Description => "Shout a message to adjacent rooms";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var message = JoinArgs(args);
        var playerName = context.Session.PlayerName ?? "Someone";
        var roomId = context.GetPlayerLocation();

        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        Shout(context, roomId, "$N $vshout: $s", message,
            new RoomEvent { Type = RoomEventType.Speech, ActorId = context.PlayerId, ActorName = playerName, Message = message });

        // Those in the adjacent rooms hear it too
        var currentRoom = context.GetCurrentRoom();
        if (currentRoom is not null)
        {
            foreach (var exit in currentRoom.Exits)
                Shout(context, exit.Value, "$N $vshout from nearby: $s", message);
        }
    }

    private static void Shout(CommandContext context, string roomId, string template, string message, RoomEvent? heard = null) =>
        context.State.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Speech,
            RoomId = roomId,
            Template = template,
            Heard = heard,
            ActorId = context.PlayerId,
            Text = message
        });
}
