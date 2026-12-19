namespace JitRealm.Mud.Commands.Navigation;

/// <summary>
/// The followers of a player who has walked out of a room go the same way, each as if they had typed the
/// direction themselves: the same leave and arrive lines, the same look at the new room.
/// </summary>
internal static class FollowMovement
{
    /// <param name="levels">How many steps of followers go: 2 takes the followers and the followers of the followers.</param>
    public static async Task FollowAsync(CommandContext leader, string fromRoomId, string direction, int levels)
    {
        var leaderName = leader.Session.PlayerName ?? "Someone";

        foreach (var followerId in leader.State.Follows.FollowersOf(leader.PlayerId))
        {
            // Only one who is still where the leader left from; someone who has gone elsewhere stays
            if (leader.State.Containers.GetContainer(followerId) != fromRoomId)
                continue;

            var session = leader.State.Sessions.GetByPlayerId(followerId);
            if (session is null)
                continue;

            var tell = leader.CreateContext(followerId);
            if (leader.State.Combat.IsInCombat(followerId))
            {
                tell.Notify(followerId, $"{leaderName} leaves {direction}, but you cannot follow while you are fighting.");
                continue;
            }

            // What the walk would have written to the follower is sent to them as a private message
            var lines = new List<string>();
            var context = new CommandContext
            {
                State = leader.State,
                PlayerId = followerId,
                Session = session,
                Output = lines.Add,
                CreateContext = leader.CreateContext,
                RawInput = $"go {direction}"
            };

            await GoCommand.WalkAsync(context, direction, leaving: $"$N $vfollow {leaderName} $o.", followLevels: levels - 1);

            // The lines are the follower's own output, already coloured by their session's formatter: they
            // are queued (to stay in order with the leave and arrive lines) but must not be cleaned of ESC
            foreach (var line in lines)
                leader.State.Messages.Enqueue(new MudMessage(leader.PlayerId, followerId, MessageType.Notice, line, null, Formatted: true)); // room-channel: ok
        }
    }
}
