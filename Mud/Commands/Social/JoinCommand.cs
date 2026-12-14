using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Go straight to a friend. It works only when the friend has put you on their own friends list,
/// so nobody can be followed against their will. Not while fighting.
/// </summary>
public sealed class JoinCommand : CommandBase
{
    public override string Name => "join";
    public override string Usage => "join <friend>";
    public override string Description => "Go to a friend who is online and has you on their friends list";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var target = context.State.Sessions.GetByPlayerName(args[0]);
        var targetId = target?.PlayerId;
        if (target is null || targetId is null || !target.IsConnected)
        {
            context.Output($"Player '{args[0]}' is not online.");
            return;
        }

        var me = context.Session.PlayerName ?? "Someone";
        if (targetId == context.PlayerId)
        {
            context.Output("You are already with yourself.");
            return;
        }

        if (!context.IsWizard)
        {
            var theirFriends = NameList.Get(context.CreateContext(targetId).State, FriendsCommand.Key);
            if (!theirFriends.Contains(me.ToLowerInvariant()))
            {
                context.Output($"{target.PlayerName} has not added you as a friend, so you cannot join them. Ask them to use: friends add {me}");
                return;
            }

            if (context.State.Combat.IsInCombat(context.PlayerId))
            {
                context.Output("You cannot slip away in the middle of a fight.");
                return;
            }
        }

        var destId = context.State.Containers.GetContainer(targetId);
        var fromId = context.GetPlayerLocation();
        var from = context.GetCurrentRoom() ??
            (fromId is null ? null : await context.State.Objects!.LoadAsync<IRoom>(fromId, context.State));
        if (destId is null || from is null)
        {
            context.Output("You cannot find the way.");
            return;
        }

        if (destId == from.Id)
        {
            context.Output($"You are already with {target.PlayerName}.");
            return;
        }

        context.State.Messages.Enqueue(new MudMessage(context.PlayerId, null, MessageType.Emote,
            $"leaves to join {target.PlayerName}.", from.Id));

        await Movement.TravelAsync(context, from, destId, null, null);

        context.State.Messages.Enqueue(new MudMessage(context.PlayerId, null, MessageType.Emote,
            $"arrives to join {target.PlayerName}.", destId));

        await new LookCommand().ExecuteAsync(context, Array.Empty<string>());
    }
}
