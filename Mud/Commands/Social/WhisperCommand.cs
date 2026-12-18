using JitRealm.Mud;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Send a private message to another player, wherever they are. <c>tell</c> speaks to one person in the room.
/// </summary>
public class WhisperCommand : CommandBase
{
    public override string Name => "whisper";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "whisper <player> <message>";
    public override string Description => "Send a private message to a player";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 2)) return Task.CompletedTask;

        var targetName = args[0];
        var message = JoinArgs(args, 1);

        // Find the target player by name
        var targetSession = context.State.Sessions.GetByPlayerName(targetName);
        if (targetSession is null)
        {
            context.Output($"Player '{targetName}' is not online.");
            return Task.CompletedTask;
        }

        if (targetSession.PlayerId is not { } targetPlayerId)
        {
            context.Output($"Player '{targetName}' is not available.");
            return Task.CompletedTask;
        }

        // Send private message
        context.State.Messages.Enqueue(new MudMessage(
            context.PlayerId,
            targetPlayerId,
            MessageType.Notice,
            $"{context.Session.PlayerName ?? "Someone"} whispers to you: {message}",
            null
        ));

        context.Output($"You whisper to {targetSession.PlayerName}: {message}");
        if (AwayStatus.NoticeFor(context.State, targetPlayerId, context.PlayerId) is { } away)
            context.Output(away);

        if (context.GetPlayerLocation() is { } roomId)
        {
            context.State.Notifier.Publish(new Happening
            {
                Kind = HappeningKind.Action,
                RoomId = roomId,
                Template = "$N $vwhisper something to $o.",
                ActorId = context.PlayerId,
                Object = targetSession.PlayerName,
                Unseen = [context.PlayerId, targetPlayerId]
            });
        }
        return Task.CompletedTask;
    }
}
