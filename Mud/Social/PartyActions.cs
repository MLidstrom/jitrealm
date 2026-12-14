namespace JitRealm.Mud.Social;

/// <summary>The <c>group</c> and <c>gt</c> commands, and what the server does when a grouped player goes.</summary>
public static class PartyActions
{
    public static async Task RunGroupAsync(WorldState state, string playerId, string[] args, Action<string> output)
    {
        var verb = args.Length == 0 ? "list" : args[0].ToLowerInvariant();
        var me = NameOf(state, playerId);
        switch (verb)
        {
            case "list":
                List(state, playerId, output);
                break;
            case "invite":
                Invite(state, playerId, me, args.Skip(1).ToArray(), output);
                break;
            case "accept":
                Accept(state, playerId, me, output);
                break;
            case "decline":
                Decline(state, playerId, me, output);
                break;
            case "leave":
                if (state.Parties.PartyOf(playerId) is null) output("You are not in a group.");
                else
                {
                    Left(state, playerId, me, $"{me} leaves the group.");
                    output("You leave the group.");
                }
                break;
            case "kick":
                Kick(state, playerId, args.Skip(1).ToArray(), output);
                break;
            default:
                output("Usage: group | group invite <player> | group accept | group decline | group leave | group kick <player>");
                break;
        }
        await Task.CompletedTask;
    }

    public static void RunTell(WorldState state, string playerId, string[] args, Action<string> output)
    {
        if (state.Parties.PartyOf(playerId) is not { } party)
        {
            output("You are not in a group. Start one with: group invite <player>");
            return;
        }

        var text = PlayerProfile.Clean(string.Join(' ', args), 300);
        if (text is null)
        {
            output("Usage: gt <message>");
            return;
        }

        var line = $"[Group] {NameOf(state, playerId)}: {text}";
        output(line);
        foreach (var mate in party.Members.Where(m => m != playerId && !IgnoreList.Blocks(state, m, playerId)))
            Tell(state, playerId, mate, line);
    }

    /// <summary>A player is gone (logged out): they leave their group and the others are told.</summary>
    public static void PlayerGone(WorldState state, string playerId, string name)
    {
        if (state.Parties.PartyOf(playerId) is not null)
            Left(state, playerId, name, $"{name} has left the group.");
        else
            state.Parties.Leave(playerId);
    }

    private static void List(WorldState state, string playerId, Action<string> output)
    {
        if (state.Parties.PartyOf(playerId) is not { } party)
        {
            output("You are not in a group. Start one with: group invite <player>");
            return;
        }

        output("=== Group ===");
        foreach (var member in party.Members)
        {
            var roomId = state.Containers.GetContainer(member);
            var room = roomId is null ? null : state.Objects?.Get<IRoom>(roomId);
            var hp = state.Objects?.Get<IPlayer>(member) is { } p ? $" HP {p.HP}/{p.MaxHP}" : "";
            output($"  {NameOf(state, member)}{(member == party.LeaderId ? " (leader)" : "")}{hp} - {room?.Name ?? "somewhere"}");
        }
    }

    private static void Invite(WorldState state, string playerId, string me, string[] args, Action<string> output)
    {
        if (args.Length == 0)
        {
            output("Usage: group invite <player>");
            return;
        }

        var target = state.Sessions.GetByPlayerName(args[0]);
        if (target?.PlayerId is not { } targetId || !target.IsConnected)
        {
            output($"Player '{args[0]}' is not online.");
            return;
        }

        // Someone who ignores the inviter is not told about it (the inviter sees the same answer)
        if (IgnoreList.Blocks(state, targetId, playerId))
        {
            output($"You invite {target.PlayerName} to your group.");
            return;
        }

        if (!state.Parties.Invite(playerId, targetId, DateTime.UtcNow, out var problem))
        {
            output(problem!);
            return;
        }

        Tell(state, playerId, targetId, $"{me} invites you to join their group. Type: group accept (or group decline)");
        output($"You invite {target.PlayerName} to your group.");
    }

    private static void Accept(WorldState state, string playerId, string me, Action<string> output)
    {
        var problem = state.Parties.Accept(playerId, DateTime.UtcNow, out var party);
        if (problem is not null || party is null)
        {
            output(problem ?? "You have no invitation to a group.");
            return;
        }

        output($"You join the group of {NameOf(state, party.LeaderId)}.");
        foreach (var mate in party.Members.Where(m => m != playerId))
            Tell(state, playerId, mate, $"{me} joins the group.");
    }

    private static void Decline(WorldState state, string playerId, string me, Action<string> output)
    {
        var inviter = state.Parties.Decline(playerId, DateTime.UtcNow);
        if (inviter is null)
        {
            output("You have no invitation to a group.");
            return;
        }

        output("You decline the invitation.");
        Tell(state, playerId, inviter, $"{me} declines your invitation.");
    }

    private static void Kick(WorldState state, string playerId, string[] args, Action<string> output)
    {
        if (state.Parties.PartyOf(playerId) is not { } party)
        {
            output("You are not in a group.");
            return;
        }

        if (party.LeaderId != playerId)
        {
            output("Only the leader of the group can remove someone.");
            return;
        }

        var target = args.Length == 0 ? null : state.Sessions.GetByPlayerName(args[0]);
        if (target?.PlayerId is not { } targetId || !party.Members.Contains(targetId) || targetId == playerId)
        {
            output(args.Length == 0 ? "Usage: group kick <player>" : $"'{args[0]}' is not in your group, or is you. Use group leave to go yourself.");
            return;
        }

        Tell(state, playerId, targetId, "You are removed from the group.");
        Left(state, targetId, NameOf(state, targetId), $"{NameOf(state, targetId)} is removed from the group.");
        output($"You remove {NameOf(state, targetId)} from the group.");
    }

    /// <summary>Take the player out and tell the ones who stay.</summary>
    private static void Left(WorldState state, string playerId, string name, string message)
    {
        var party = state.Parties.PartyOf(playerId);
        var stay = party?.Members.Where(m => m != playerId).ToList() ?? new List<string>();
        state.Parties.Leave(playerId);

        foreach (var mate in stay)
            Tell(state, playerId, mate, message);
        if (stay.Count == 1)
            Tell(state, playerId, stay[0], "The group is no more.");
    }

    private static string NameOf(WorldState state, string playerId) =>
        state.Sessions.GetByPlayerId(playerId)?.PlayerName ?? state.Objects?.Get<IPlayer>(playerId)?.PlayerName ?? "Someone";

    private static void Tell(WorldState state, string fromId, string toId, string text) =>
        state.Messages.Enqueue(new MudMessage(fromId, toId, MessageType.Notice, text, null));
}
