using JitRealm.Mud;
using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Say a message to everyone in the current room.
/// </summary>
public class SayCommand : CommandBase
{
    public override string Name => "say";
    public override IReadOnlyList<string> Aliases => new[] { "'" };
    public override string Usage => "say <message>";
    public override string Description => "Say something to everyone in the room";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var message = JoinArgs(args);
        var roomId = context.GetPlayerLocation();

        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        var playerName = context.Session.PlayerName ?? "Someone";

        context.State.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Speech,
            RoomId = roomId,
            Heard = new RoomEvent
            {
                Type = RoomEventType.Speech,
                ActorId = context.PlayerId,
                ActorName = playerName,
                Message = message
            },
            Template = "$N $vsay: $s",
            ActorId = context.PlayerId,
            Text = message
        });
    }
}
