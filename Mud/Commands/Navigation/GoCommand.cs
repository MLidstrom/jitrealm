using JitRealm.Mud.AI;
using JitRealm.Mud.Security;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Navigation;

/// <summary>
/// Move to another room through an exit.
/// </summary>
public class GoCommand : CommandBase
{
    private static readonly string[] DirectionAliases = new[]
    {
        "north", "south", "east", "west", "up", "down",
        "n", "s", "e", "w", "u", "d",
        "northeast", "northwest", "southeast", "southwest",
        "ne", "nw", "se", "sw",
        "in", "out", "enter", "leave"
    };

    public override string Name => "go";
    public override IReadOnlyList<string> Aliases => DirectionAliases;
    public override string Usage => "go <direction>";
    public override string Description => "Move in a direction";
    public override string Category => "Navigation";
    public override PostureNeeds PostureNeeded => PostureNeeds.Standing;

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        // Get the direction - either from args or from the command name itself
        string direction;
        if (args.Length > 0)
        {
            direction = args[0].ToLowerInvariant();
        }
        else
        {
            // The command was invoked directly as a direction (e.g., "north" instead of "go north")
            var rawInput = context.RawInput.Trim().ToLowerInvariant();
            var parts = rawInput.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            direction = parts[0];

            // If invoked as "go" without args, show usage
            if (direction == "go")
            {
                context.Output("Usage: go <direction>");
                return;
            }
        }

        // Expand short directions
        await WalkAsync(context, ExpandDirection(direction));
    }

    /// <summary>
    /// Go through an exit of the current room; <paramref name="leaving"/> says how it reads to leave.
    /// Those who follow go too, <paramref name="followLevels"/> deep: the followers, and the followers of
    /// the followers. A hidden exit is not followed through.
    /// </summary>
    internal static async Task WalkAsync(CommandContext context, string direction, string? leaving = null, int followLevels = 2)
    {
        var currentRoom = context.GetCurrentRoom();
        if (currentRoom is null)
        {
            var roomId = context.GetPlayerLocation();
            if (roomId is null)
            {
                context.Output("You are nowhere.");
                return;
            }
            currentRoom = await context.State.Objects!.LoadAsync<IRoom>(roomId, context.State);
        }

        if (!currentRoom.Exits.TryGetValue(direction, out var destId))
        {
            context.Output("You can't go that way.");
            return;
        }

        if (!await Movement.TravelAsync(context, currentRoom, destId, direction, GetOppositeDirection(direction), leaving))
            return;

        // Look at the new room
        await LookCommand.ArrivalAsync(context);

        if (followLevels > 0 && !currentRoom.HiddenExits.Contains(direction))
            await FollowMovement.FollowAsync(context, currentRoom.Id, direction, followLevels);
    }

    private static string ExpandDirection(string dir)
    {
        return dir switch
        {
            "n" => "north",
            "s" => "south",
            "e" => "east",
            "w" => "west",
            "u" => "up",
            "d" => "down",
            "ne" => "northeast",
            "nw" => "northwest",
            "se" => "southeast",
            "sw" => "southwest",
            _ => dir
        };
    }

    private static string GetOppositeDirection(string dir)
    {
        return dir switch
        {
            "north" => "south",
            "south" => "north",
            "east" => "west",
            "west" => "east",
            "up" => "below",
            "down" => "above",
            "northeast" => "southwest",
            "northwest" => "southeast",
            "southeast" => "northwest",
            "southwest" => "northeast",
            "in" => "outside",
            "out" => "inside",
            "enter" => "outside",
            "leave" => "inside",
            _ => dir
        };
    }
}
