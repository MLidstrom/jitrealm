using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>A list of friends with where they are. Friends need not be online when they are added.</summary>
public sealed class FriendsCommand : CommandBase
{
    public const string Key = "friends";

    public override string Name => "friends";
    public override IReadOnlyList<string> Aliases => new[] { "friend" };
    public override string Usage => "friends [add <player>|remove <player>]";
    public override string Description => "Show which of your friends are online and where, or add or remove one";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;

        if (args.Length == 0)
        {
            Show(context, state);
            return Task.CompletedTask;
        }

        var verb = args[0].ToLowerInvariant();
        if ((verb != "add" && verb != "remove") || args.Length < 2)
        {
            context.Output($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        var name = args[1];
        if (verb == "add")
        {
            var online = context.State.Sessions.GetByPlayerName(name)?.PlayerName;
            name = online ?? name;
            if (!NameList.IsValidName(name))
                context.Output("A player name has 3 to 20 letters and digits.");
            else if (name.Equals(context.Session.PlayerName, StringComparison.OrdinalIgnoreCase))
                context.Output("You are your own friend already.");
            else
                context.Output(NameList.Add(state, Key, name)
                    ? $"{name} is now on your friends list."
                    : $"{name} is already on your friends list, or the list is full.");
        }
        else
        {
            context.Output(NameList.Remove(state, Key, name)
                ? $"{name} is no longer on your friends list."
                : $"{name} is not on your friends list.");
        }
        return Task.CompletedTask;
    }

    private static void Show(CommandContext context, IReadOnlyStateStore state)
    {
        var friends = NameList.Get(state, Key);
        if (friends.Count == 0)
        {
            context.Output("Your friends list is empty. Add someone with: friends add <player>");
            return;
        }

        context.Output("=== Friends ===");
        foreach (var friend in friends.OrderBy(f => f))
        {
            var session = context.State.Sessions.GetByPlayerName(friend);
            if (session is null || !session.IsConnected || session.PlayerId is null)
            {
                context.Output($"  {friend} (offline)");
                continue;
            }

            var roomId = context.State.Containers.GetContainer(session.PlayerId);
            var room = roomId is null ? null : context.State.Objects?.Get<IRoom>(roomId);
            context.Output($"  {session.PlayerName} - {room?.Name ?? "somewhere"}");
        }
    }
}
