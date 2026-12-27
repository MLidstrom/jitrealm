using JitRealm.Mud;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// List all online players.
/// </summary>
public class WhoCommand : CommandBase
{
    public override string Name => "who";
    public override IReadOnlyList<string> Aliases => new[] { "players", "online" };
    public override string Usage => "who";
    public override string Description => "List online players";
    public override string Category => "Social";
    public override PostureNeeds PostureNeeded => PostureNeeds.Any;

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var sessions = context.State.Sessions.GetAll();
        var connectedPlayers = sessions
            .Where(s => s.IsConnected && s.PlayerName is not null)
            .ToList();

        if (connectedPlayers.Count == 0)
        {
            context.Output("No players are online.");
            return Task.CompletedTask;
        }

        var friends = NameList.Get(context.CreateContext(context.PlayerId).State, FriendsCommand.Key);

        var mates = context.State.Parties.MatesOf(context.PlayerId);

        context.Output("=== Online Players ===");
        foreach (var session in connectedPlayers)
        {
            var wizMark = session.IsWizard ? " [Wizard]" : "";
            var playerId = session.PlayerId;
            var player = playerId is not null
                ? context.State.Objects?.Get<IPlayer>(playerId)
                : null;

            var levelStr = player is not null && context.State.AdventureEnabled ? $" (Level {player.Level})" : "";
            var roomId = playerId is not null ? context.State.Containers.GetContainer(playerId) : null;
            var room = roomId is not null ? context.State.Objects?.Get<IRoom>(roomId) : null;
            var where = room is not null ? $" - {room.Name}" : "";
            var friendMark = session.PlayerName is not null && friends.Contains(session.PlayerName.ToLowerInvariant())
                ? " [friend]" : "";
            var groupMark = playerId is not null && mates.Contains(playerId) ? " [group]" : "";
            var playerState = playerId is not null ? context.State.CreateContext(playerId).State : null;
            var awayMark = playerState is not null && AwayStatus.IsAway(playerState)
                ? $" [{AwayStatus.Describe(playerState, context.State.Clock.Now)}]" : "";
            var postureMark = playerId is not null && Posture.Word(Posture.PostureOf(context.State, playerId)) is { } postureWord
                ? $" [{postureWord}]" : "";
            context.Output($"  {session.PlayerName}{levelStr}{wizMark}{friendMark}{groupMark}{postureMark}{awayMark}{where}");
        }

        context.Output($"\nTotal: {connectedPlayers.Count} player(s) online");

        return Task.CompletedTask;
    }
}
