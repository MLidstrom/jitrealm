using JitRealm.Mud;
using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Perform a custom emote visible to everyone in the current room.
/// </summary>
public class EmoteCommand : CommandBase
{
    public override string Name => "emote";
    public override IReadOnlyList<string> Aliases => new[] { "em", ":" };
    public override string Usage => "emote <action>";
    public override string Description => "Perform a custom action visible to the room";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var action = JoinArgs(args);
        var roomId = context.GetPlayerLocation();

        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        // The one doing it reads "You emote: ...", as a free text cannot be turned into "you"
        Mentions.Perform(context, roomId, "$s", action, ownTemplate: "$N $vemote: $s");
    }
}
