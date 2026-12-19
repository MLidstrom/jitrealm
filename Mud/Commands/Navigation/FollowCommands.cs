using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Navigation;

/// <summary>Follow another player: you walk out of a room the way they do.</summary>
public sealed class FollowCommand : CommandBase
{
    public override string Name => "follow";
    public override string Usage => "follow [<player>|off]";
    public override string Description => "Follow a player in the room: you go where they go. 'follow off' stops, 'lose' shakes off your own followers";
    public override string Category => "Navigation";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var follows = context.State.Follows;

        if (args.Length == 0)
        {
            context.Output(follows.LeaderOf(context.PlayerId) is { } leader
                ? $"You are following {NameOf(context, leader)}."
                : "You are not following anyone.");
            return Task.CompletedTask;
        }

        if (args[0].Equals("off", StringComparison.OrdinalIgnoreCase) || args[0].Equals("stop", StringComparison.OrdinalIgnoreCase))
        {
            Stop(context);
            return Task.CompletedTask;
        }

        var target = context.State.Sessions.GetByPlayerName(args[0]);
        var targetId = target?.PlayerId;

        // Someone who is not here, or who ignores you, is not told apart: you just do not see them
        if (target is null || targetId is null
            || context.State.Containers.GetContainer(targetId) != context.GetPlayerLocation()
            || IgnoreList.Blocks(context.State, targetId, context.PlayerId))
        {
            context.Output($"You don't see '{args[0]}' here.");
            return Task.CompletedTask;
        }

        var name = target.PlayerName;
        switch (follows.Start(context.PlayerId, targetId))
        {
            case FollowResult.Self:
                context.Output("You cannot follow yourself.");
                break;
            case FollowResult.Already:
                context.Output($"You are already following {name}.");
                break;
            case FollowResult.Cycle:
                context.Output($"{name} is following you, so you cannot follow them.");
                break;
            case FollowResult.TooMany:
                context.Output($"{name} has as many followers as can keep up.");
                break;
            default:
                context.Output($"You start following {name}.");
                context.CreateContext(targetId).Notify(targetId, $"{context.Session.PlayerName} starts following you.");
                break;
        }

        return Task.CompletedTask;
    }

    internal static void Stop(CommandContext context)
    {
        if (context.State.Follows.LeaderOf(context.PlayerId) is not { } leader)
        {
            context.Output("You are not following anyone.");
            return;
        }

        context.State.Follows.Stop(context.PlayerId);
        context.Output($"You stop following {NameOf(context, leader)}.");
    }

    internal static string NameOf(CommandContext context, string playerId) =>
        context.State.Sessions.GetByPlayerId(playerId)?.PlayerName ?? "someone";
}

/// <summary>Stop following.</summary>
public sealed class UnfollowCommand : CommandBase
{
    public override string Name => "unfollow";
    public override string Usage => "unfollow";
    public override string Description => "Stop following the player you follow";
    public override string Category => "Navigation";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        FollowCommand.Stop(context);
        return Task.CompletedTask;
    }
}

/// <summary>Shake off those who follow you.</summary>
public sealed class LoseCommand : CommandBase
{
    public override string Name => "lose";
    public override string Usage => "lose [<player>]";
    public override string Description => "Shake off those who follow you, or just one of them";
    public override string Category => "Navigation";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var follows = context.State.Follows;
        var me = context.Session.PlayerName ?? "Someone";

        if (args.Length == 0)
        {
            var lost = follows.LoseAll(context.PlayerId);
            if (lost.Count == 0)
            {
                context.Output("No one is following you.");
                return Task.CompletedTask;
            }

            foreach (var id in lost)
                context.CreateContext(id).Notify(id, $"You are no longer following {me}.");
            context.Output(lost.Count == 1 ? "You shake off the one who follows you." : "You shake off those who follow you.");
            return Task.CompletedTask;
        }

        var followerId = follows.FollowersOf(context.PlayerId)
            .FirstOrDefault(id => FollowCommand.NameOf(context, id).Equals(args[0], StringComparison.OrdinalIgnoreCase));
        if (followerId is null || !follows.Lose(context.PlayerId, followerId))
        {
            context.Output($"'{args[0]}' is not following you.");
            return Task.CompletedTask;
        }

        context.CreateContext(followerId).Notify(followerId, $"You are no longer following {me}.");
        context.Output($"You shake off {FollowCommand.NameOf(context, followerId)}.");
        return Task.CompletedTask;
    }
}
