using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Do something that lasts: the room sees it as an emote, and it stays in the room listing
/// (<c>You see: Alice (sitting by the fire)</c>) until the player clears it or leaves the room.
/// </summary>
public sealed class PoseCommand : CommandBase
{
    public const string TextKey = "pose";
    public const string RoomKey = "pose_room";
    public const int MaxLength = 80;

    public override string Name => "pose";
    public override string Usage => "pose [<text>|clear]";
    public override string Description => "Take a pose that others see in the room listing, e.g. pose sits by the fire";
    public override string Category => "Social";

    /// <summary>The pose to show next to a player in the room they are in, or null.</summary>
    public static string? CurrentPose(IReadOnlyStateStore state, string? roomId)
    {
        var text = state.Get<string>(TextKey);
        return text is not null && roomId is not null && state.Get<string>(RoomKey) == roomId ? text : null;
    }

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;
        var roomId = context.GetPlayerLocation();
        var text = JoinArgs(args).Trim();

        if (text.Length == 0)
        {
            var current = CurrentPose(state, roomId);
            context.Output(current is null ? $"You have no pose. Set one with: {Usage}" : $"Your pose: {current}");
            return;
        }

        if (text.Equals("clear", StringComparison.OrdinalIgnoreCase))
        {
            state.Remove(TextKey);
            state.Remove(RoomKey);
            context.Output("You drop your pose.");
            return;
        }

        var cleaned = PlayerProfile.Clean(text, MaxLength);
        if (cleaned is null || roomId is null)
        {
            context.Output(roomId is null ? "You're not in a room." : $"Usage: {Usage}");
            return;
        }

        state.Set(TextKey, cleaned);
        state.Set(RoomKey, roomId);

        // The room sees it like an emote, and the livings there can react
        context.Output($"{context.Session.PlayerName} {cleaned}");
        await Mentions.PerformAsync(context, roomId, cleaned);
    }
}
