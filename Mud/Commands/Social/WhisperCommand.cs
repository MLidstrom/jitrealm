using JitRealm.Mud;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Send a private message to another player, wherever they are. <c>tell</c> speaks to one person in the room.
/// </summary>
public class WhisperCommand : CommandBase
{
    /// <summary>State key (in the receiver's state) for who last told them something; <c>reply</c> answers that player.</summary>
    public const string LastTellKey = "last_tell_from";

    public override string Name => "whisper";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "whisper <player> <message>";
    public override string Description => "Send a private message to a player";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 2)) return Task.CompletedTask;

        Send(context, args[0], JoinArgs(args, 1));
        return Task.CompletedTask;
    }

    /// <summary>Tell one player something in private. Used by <c>whisper</c> and <c>reply</c>.</summary>
    public static void Send(CommandContext context, string targetName, string message)
    {

        // Find the target player by name
        var targetSession = context.State.Sessions.GetByPlayerName(targetName);
        if (targetSession is null)
        {
            context.Output($"Player '{targetName}' is not online.");
            return;
        }

        var targetPlayerId = targetSession.PlayerId;
        if (targetPlayerId is null)
        {
            context.Output($"Player '{targetName}' is not available.");
            return;
        }

        var playerName = context.GetPlayer()?.Name ?? "Someone";

        // Send private message
        context.State.Messages.Enqueue(new MudMessage(
            context.PlayerId,
            targetPlayerId,
            MessageType.Tell,
            message,
            null
        ));

        // Remember who spoke, for reply. Not when the receiver ignores them: that is not told either
        if (!IgnoreList.Blocks(context.State, targetPlayerId, context.PlayerId))
            context.CreateContext(targetPlayerId).State.Set(LastTellKey, context.GetPlayer()?.Name ?? playerName);

        context.Output($"You whisper to {targetSession.PlayerName}: {message}");
    }
}
